using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// A neighbor. The owner drives movement locally (client-authoritative through NetworkTransform,
    /// fine for a casual friend game), looks at stations and family members, and sends small
    /// ServerRpcs for everything that changes game state. The host validates and applies them in
    /// GameState / FamilySystem.
    /// Controls: WASD move, Shift sprint, C crouch, Space jump, mouse look, E use (hold for pump/vent),
    /// 1/2/3 at your workbench to arm a missile, F tackle, hold+release left mouse for the slingshot,
    /// Tab scoreboard, Esc frees the cursor.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : NetworkBehaviour
    {
        public static readonly List<PlayerController> All = new List<PlayerController>();
        public static PlayerController Local { get; private set; }
        public static string PendingName = "Neighbor";

        public readonly SyncVar<int> HouseId = new SyncVar<int>();
        public readonly SyncVar<string> PlayerName = new SyncVar<string>();
        public readonly SyncVar<double> KnockedUntil = new SyncVar<double>();
        public readonly SyncVar<int> CarryIndex = new SyncVar<int>();

        public string DisplayName => string.IsNullOrEmpty(PlayerName.Value) ? "Neighbor" : PlayerName.Value;
        public string Prompt { get; private set; }
        public Camera Cam { get; private set; }
        public LocalSlingshot Slingshot { get; private set; }

        private CharacterController _cc;
        private Transform _visual, _head;
        private Renderer _bodyRenderer;
        private float _pitch, _vy, _lungeTime, _tackleCooldown, _holdSendTimer;
        private bool _crouched, _tackleSent;
        private Interactable _focusStation;
        private FamilyTag _focusFamily;
        private float _shake;

        public bool IsKnocked(double now) => now < KnockedUntil.Value;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.height = 1.8f;
            _cc.radius = 0.35f;
            _cc.center = new Vector3(0f, 0.9f, 0f);

            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            GameObject body = Greybox.Prim(PrimitiveType.Capsule, _visual, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.85f, 0.7f), Color.white, false, 0f);
            _bodyRenderer = body.GetComponent<Renderer>();
            Greybox.Ball(_visual, "Head", new Vector3(0f, 1.75f, 0f), 0.45f, new Color(0.96f, 0.82f, 0.7f), false);
            Greybox.Box(_visual, "Hat", new Vector3(0f, 2.0f, 0f), new Vector3(0.5f, 0.12f, 0.5f), new Color(0.2f, 0.2f, 0.25f), false);
            Greybox.Box(_visual, "Nose", new Vector3(0f, 1.75f, 0.25f), new Vector3(0.1f, 0.1f, 0.15f), new Color(0.9f, 0.6f, 0.5f), false);

            HouseId.OnChange += OnHouseChanged;
        }

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            if (!All.Contains(this)) All.Add(this);
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();
            All.Remove(this);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            CarryIndex.Value = -1;
            PlayerName.Value = "Neighbor " + OwnerId;
            HouseId.Value = GameState.Instance != null ? GameState.Instance.ServerAssignHouse(OwnerId, PlayerName.Value) : -1;
            ServerRespawn(false, false); // spawn data carries the position; no RPC needed yet
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            GameState gs = GameState.Instance;
            if (gs == null) return;
            gs.Family.ServerReleaseCarrier(this);
            gs.ServerReleaseHouse(HouseId.Value);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            OnHouseChanged(-1, HouseId.Value, false);
            if (!IsOwner) return;

            Local = this;
            CmdSetName(PendingName);

            _head = new GameObject("Head").transform;
            _head.SetParent(transform, false);
            _head.localPosition = new Vector3(0f, 1.62f, 0f);
            Cam = _head.gameObject.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.62f, 0.80f, 0.92f);
            Cam.nearClipPlane = 0.05f;
            Cam.fieldOfView = 75f;
            _head.gameObject.AddComponent<AudioListener>();
            if (MapBuilder.Instance != null) MapBuilder.Instance.SetOverviewActive(false);

            // First person: keep our own body for shadows only.
            foreach (Renderer r in _visual.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

            Slingshot = gameObject.AddComponent<LocalSlingshot>();
            Slingshot.Init(this);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

#if MA_VIVOX
            VoiceChat.Join(this);
#endif
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (!IsOwner) return;
            Local = null;
            if (MapBuilder.Instance != null) MapBuilder.Instance.SetOverviewActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
#if MA_VIVOX
            VoiceChat.Leave();
#endif
        }

        private void OnHouseChanged(int prev, int next, bool asServer)
        {
            if (asServer && !IsClientInitialized) return;
            Color c = next >= 0 && next < GameConfig.HouseColors.Length ? GameConfig.HouseColors[next] : Color.white;
            if (_bodyRenderer != null) _bodyRenderer.sharedMaterial = Greybox.Mat(c);
        }

        // ------------------------------------------------------------------ owner update

        private void Update()
        {
            double now = NetClock.Now;
            bool knocked = IsKnocked(now);

            // Everyone: tip the body over while knocked down ("ragdoll" for the greybox).
            Quaternion want = knocked ? Quaternion.Euler(-85f, 0f, 0f) : Quaternion.identity;
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, want, 1f - Mathf.Exp(-Time.deltaTime * 12f));
            _visual.localPosition = knocked ? new Vector3(0f, 0.35f, 0f) : Vector3.zero;

            if (!IsOwner) return;

            if (InputShim.Down(K.Escape))
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
            }
            else if (Cursor.lockState != CursorLockMode.Locked && InputShim.MouseDown && !Hud.WantsMouse)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            bool hasControl = Cursor.lockState == CursorLockMode.Locked;

            Look(hasControl && !knocked);
            Move(hasControl && !knocked);
            UpdateFocus();
            if (hasControl && !knocked) HandleActions();
            else Prompt = knocked ? "You're seeing stars..." : "Click to play";

            // Knocked: camera drops to the lawn. Blast shake.
            Vector3 headPos = knocked ? new Vector3(0f, 0.4f, 0f) : new Vector3(0f, _crouched ? 1.0f : 1.62f, 0f);
            _head.localPosition = Vector3.Lerp(_head.localPosition, headPos, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            if (_shake > 0f)
            {
                _shake = Mathf.Max(0f, _shake - Time.deltaTime);
                _head.localPosition += Random.insideUnitSphere * _shake * 0.4f;
            }
        }

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        private void Look(bool enabled)
        {
            if (!enabled) return;
            Vector2 d = InputShim.Look * Settings.MouseSensitivity;
            transform.Rotate(0f, d.x, 0f, Space.World);
            _pitch = Mathf.Clamp(_pitch - d.y, -85f, 85f);
            _head.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void Move(bool enabled)
        {
            Vector2 input = enabled ? InputShim.Move : Vector2.zero;
            _crouched = enabled && InputShim.Held(K.C);
            _cc.height = _crouched ? 1.1f : 1.8f;
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);

            float speed = _crouched ? GameConfig.CrouchSpeed : (InputShim.Held(K.Shift) ? GameConfig.SprintSpeed : GameConfig.WalkSpeed);
            if (CarryIndex.Value >= 0) speed *= GameConfig.CarrySpeedMultiplier;
            Vector3 v = (transform.right * input.x + transform.forward * input.y) * speed;

            if (_lungeTime > 0f)
            {
                _lungeTime -= Time.deltaTime;
                v = transform.forward * 11f;
                TryTackleHit();
            }

            if (_cc.isGrounded)
            {
                _vy = -1f;
                if (enabled && InputShim.Down(K.Space) && !_crouched) _vy = 5f;
            }
            else _vy -= 18f * Time.deltaTime;
            v.y = _vy;
            _cc.Move(v * Time.deltaTime);

            if (transform.position.y < -20f) Teleport(Vector3.up * 2f, transform.rotation); // fell out of the world
        }

        // ------------------------------------------------------------------ looking at things

        private void UpdateFocus()
        {
            _focusStation = null;
            _focusFamily = null;
            Ray ray = new Ray(_head.position, _head.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, GameConfig.InteractRange, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                _focusStation = hit.collider.GetComponent<Interactable>();
                _focusFamily = hit.collider.GetComponent<FamilyTag>();
                if (_focusFamily != null && CarryIndex.Value >= 0 && _focusFamily.Index == CarryIndex.Value) { _focusFamily = null; continue; }
                break; // first solid thing blocks the view
            }
            Prompt = BuildPrompt();
        }

        private string BuildPrompt()
        {
            GameState gs = GameState.Instance;
            if (gs == null) return "";
            if (CarryIndex.Value >= 0) return "E: put them down (drop by your open basement hatch to stash them)";
            if (_focusFamily != null) return "E: pick up this family member";
            if (_focusStation == null) return "";

            int house = _focusStation.House;
            HouseState h = gs.Houses[house];
            bool mine = house == HouseId.Value;
            double now = NetClock.Now;
            string name = GameConfig.HouseNames[house];
            float remaining = h.Remaining(now);
            bool ritual = h.RitualTier != 0;

            switch (_focusStation.Kind)
            {
                case Station.Workbench:
                    if (!mine) return ritual ? "E: sabotage their launch!" : $"{name}'s workbench";
                    if (h.Flattened) return "Your house is a crater.";
                    if (ritual) return $"{GameConfig.TierNames[h.RitualTier]} armed. Finish the ritual!";
                    return $"[1] Lawn Dart x{h.Stock1}   [2] Suburbanite x{h.Stock2}   [3] MEGATON x{h.Stock3}   (aimed at {GameConfig.HouseNames[h.AimTarget]})";
                case Station.Globe:
                    return mine ? $"E: crank the globe (aimed at {GameConfig.HouseNames[h.AimTarget]}{(h.AimJitter > 0 ? ", knocked off target!" : "")})"
                                : $"E: nudge {name}'s globe off target";
                case Station.LaunchPad:
                    if (!mine) return ritual ? "E: stomp the fuse!" : $"{name}'s launch pad";
                    if (h.RitualTier == 1 && (h.Steps & Step.FuseLit) == 0) return "E: strike a match and light the fuse! Then RUN.";
                    if (h.RitualTier == 1) return $"Fuse burning... {remaining:0.0}s";
                    return "Launch pad. Arm a missile at the workbench (1/2/3).";
                case Station.ControlPanel:
                    if (!mine) return ritual ? "E: pull the plug!" : $"{name}'s control panel";
                    if (h.RitualTier != 2) return "Control panel (Tier 2 Suburbanite)";
                    if (h.Paused) return $"STEAM! Interrupted... {remaining:0.0}s left";
                    if ((h.Steps & Step.Pumped) == 0) return $"Hold E: pump the fuel lever ({h.StepProgress * 100f:0}%)  countdown {remaining:0.0}s";
                    return remaining > 0f ? $"Fuel pumped. Countdown {remaining:0.0}s..." : "E: FLIP THE LAUNCH SWITCH!";
                case Station.CoolantValve:
                    if (!mine) return ritual ? "E: jam their coolant valve!" : $"{name}'s coolant valve";
                    if (h.RitualTier != 3) return "Coolant valve (Megaton only)";
                    if ((h.Steps & Step.KeyTurned) == 0) return "Turn the launch key first (red console inside)";
                    if ((h.Steps & Step.Vented) == 0) return $"Hold E: vent the coolant ({h.StepProgress * 100f:0}%)";
                    return "Coolant vented. Get to the lever!";
                case Station.Lever:
                    if (!mine) return ritual ? "E: yank their key out!" : $"{name}'s big red lever";
                    if (h.RitualTier != 3) return "The big red lever (Megaton only)";
                    if ((h.Steps & Step.KeyTurned) == 0) return "E: turn the launch key";
                    if ((h.Steps & Step.Vented) == 0) return $"Now vent the coolant valve outside! ({remaining:0.0}s)";
                    return remaining > 0f ? $"Countdown {remaining:0.0}s... defend the garage!" : "E: PULL THE BIG RED LEVER!";
                case Station.AmmoBucket:
                    return mine ? $"E: refill slingshot pellets ({Slingshot?.Pellets ?? 0}/{GameConfig.PouchSize})" : $"{name}'s pellet bucket";
                case Station.DinnerBell:
                    return mine ? "E: ring the dinner bell (family heads for the basement)" : $"{name}'s dinner bell";
                case Station.Hatch:
                    string state = h.HatchOpen ? "open" : h.HatchLatched ? "shut and LATCHED" : "shut, not latched";
                    string next = h.HatchOpen ? "close it" : h.HatchLatched ? "unlatch and open" : "latch it";
                    return $"{name} basement hatch ({state}). E: {next}";
            }
            return "";
        }

        private void HandleActions()
        {
            if (InputShim.Down(K.E))
            {
                if (CarryIndex.Value >= 0) CmdDrop();
                else if (_focusFamily != null) CmdCarry(_focusFamily.Index);
                else if (_focusStation != null) CmdPress(_focusStation.House, _focusStation.Kind);
            }

            if (InputShim.Held(K.E) && _focusStation != null &&
                (_focusStation.Kind == Station.ControlPanel || _focusStation.Kind == Station.CoolantValve))
            {
                _holdSendTimer -= Time.deltaTime;
                if (_holdSendTimer <= 0f)
                {
                    _holdSendTimer = 0.1f;
                    CmdHold(_focusStation.House, _focusStation.Kind, 0.1f);
                }
            }

            if (_focusStation != null && _focusStation.Kind == Station.Workbench && _focusStation.House == HouseId.Value)
            {
                if (InputShim.Down(K.One)) CmdArm(1);
                if (InputShim.Down(K.Two)) CmdArm(2);
                if (InputShim.Down(K.Three)) CmdArm(3);
            }

            _tackleCooldown -= Time.deltaTime;
            if (InputShim.Down(K.F) && _tackleCooldown <= 0f && _cc.isGrounded)
            {
                _tackleCooldown = GameConfig.TackleCooldown;
                _lungeTime = 0.3f;
                _tackleSent = false;
            }
        }

        private void TryTackleHit()
        {
            if (_tackleSent) return;
            foreach (PlayerController other in All)
            {
                if (other == this) continue;
                Vector3 d = other.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > GameConfig.TackleRange) continue;
                if (Vector3.Dot(d.normalized, transform.forward) < 0.4f) continue;
                _tackleSent = true;
                _lungeTime = 0f;
                CmdTackle(other.NetworkObject);
                return;
            }
        }

        // ------------------------------------------------------------------ RPCs (owner -> host)

        [ServerRpc]
        private void CmdSetName(string n)
        {
            n = string.IsNullOrWhiteSpace(n) ? "Neighbor" : n.Trim();
            if (n.Length > 20) n = n.Substring(0, 20);
            PlayerName.Value = n;
            GameState.Instance?.ServerRenameOwner(HouseId.Value, n);
        }

        [ServerRpc]
        private void CmdPress(int house, Station kind) => GameState.Instance?.ServerPress(this, house, kind);

        [ServerRpc]
        private void CmdHold(int house, Station kind, float dt) => GameState.Instance?.ServerHold(this, house, kind, dt);

        [ServerRpc]
        private void CmdArm(int tier) => GameState.Instance?.ServerArm(this, tier);

        [ServerRpc]
        private void CmdCarry(int index) => GameState.Instance?.Family.ServerToggleCarry(this, index);

        [ServerRpc]
        private void CmdDrop() => GameState.Instance?.Family.ServerDrop(this);

        [ServerRpc]
        private void CmdTackle(NetworkObject target)
        {
            if (target == null) return;
            PlayerController victim = target.GetComponent<PlayerController>();
            GameState.Instance?.ServerTackle(this, victim);
        }

        [ServerRpc]
        public void CmdFirePellet(Vector3 origin, Vector3 velocity) => RpcPellet(origin, velocity);

        [ServerRpc]
        public void CmdPelletHit(int missileId, int damage) => GameState.Instance?.ServerPelletHit(this, missileId, damage);

        [ServerRpc(RequireOwnership = false)]
        public void CmdStartRound(NetworkConnection caller = null)
        {
            // Only the host's own client may start rounds.
            if (caller == null || !caller.IsLocalClient) return;
            GameState.Instance?.ServerStartRound();
        }

        // ------------------------------------------------------------------ RPCs (host -> clients)

        [ObserversRpc(ExcludeOwner = true)]
        private void RpcPellet(Vector3 origin, Vector3 velocity) => LocalSlingshot.SpawnCosmetic(origin, velocity);

        [TargetRpc]
        public void TargetRefill(NetworkConnection conn)
        {
            if (Slingshot != null) Slingshot.Refill();
        }

        [TargetRpc]
        private void TargetTeleport(NetworkConnection conn, Vector3 pos, float yaw) => Teleport(pos, Quaternion.Euler(0f, yaw, 0f));

        private void Teleport(Vector3 pos, Quaternion rot)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            _cc.enabled = true;
            _vy = 0f;
        }

        // ------------------------------------------------------------------ server helpers

        [Server]
        public void ServerSetCarry(int index) => CarryIndex.Value = index;

        [Server]
        public void ServerKnock(float seconds)
        {
            KnockedUntil.Value = NetClock.Now + seconds;
            GameState.Instance?.Family.ServerReleaseCarrier(this);
        }

        /// <summary>Put the player on their porch. If they died, a relative takes over (costs 1 population).</summary>
        [Server]
        public void ServerRespawn(bool died, bool sendToOwner = true)
        {
            GameState gs = GameState.Instance;
            MapBuilder map = MapBuilder.Instance;
            if (map == null) return;

            Vector3 pos;
            float yaw;
            int house = HouseId.Value;
            if (house >= 0)
            {
                HouseRig rig = map.Houses[house];
                pos = rig.Porch.position + Vector3.up * 0.2f;
                yaw = rig.transform.eulerAngles.y;
            }
            else
            {
                pos = new Vector3(0f, 0.5f, -8f);
                yaw = 0f;
            }

            if (died && gs != null)
            {
                gs.Family.ServerReleaseCarrier(this);
                string relative = gs.ServerSpendRelative(house);
                gs.Announce(relative != null
                    ? $"{DisplayName} was vaporized. {relative} pulls up in the station wagon to take over."
                    : $"{DisplayName} was vaporized, and there's nobody left to take over...");
                KnockedUntil.Value = NetClock.Now + GameConfig.BlastKnockdownSeconds;
            }

            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (sendToOwner && Owner != null && Owner.IsValid)
            {
                TargetTeleport(Owner, pos, yaw);
                TargetRefill(Owner);
            }
        }
    }

    /// <summary>Local player settings. Mouse sensitivity is adjustable from the pause screen.</summary>
    public static class Settings
    {
        public static float MouseSensitivity = 2f;
    }
}
