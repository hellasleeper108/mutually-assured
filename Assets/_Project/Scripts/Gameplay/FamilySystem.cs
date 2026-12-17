using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// The 10 family members of each active house. The host simulates them (wander the yard,
    /// shuffle to the basement on the dinner bell, get bored and wander back out, ride on a
    /// player's shoulder when carried) and broadcasts a compact position snapshot 5 times a
    /// second. Clients lerp capsules toward the snapshot. Each house has two stragglers:
    /// Grandpa (slow) and the dog-chasing kid (runs off when the bell rings), who need carrying.
    /// </summary>
    public class FamilySystem : NetworkBehaviour
    {
        private const byte RoleNormal = 0, RoleGrandpa = 1, RoleKid = 2;

        // ---- server simulation ----
        private int _count;
        private Vector3[] _pos;
        private FamilyMode[] _mode;
        private int[] _house;
        private byte[] _role;
        private Vector3[] _goal;
        private float[] _timer;
        private PlayerController[] _carrier;
        private float _snapshotTimer;
        private bool _ready;

        // ---- client views ----
        private readonly List<Transform> _views = new List<Transform>();
        private Vector3[] _viewTarget;
        private byte[] _viewMode;
        private readonly List<byte> _viewLastMode = new List<byte>();

        private static MapBuilder Map => MapBuilder.Instance;

        private void Allocate()
        {
            if (_ready) return;
            _count = GameConfig.ActiveHousesFor4.Length * GameConfig.FamilyPerHouse;
            _pos = new Vector3[_count];
            _mode = new FamilyMode[_count];
            _house = new int[_count];
            _role = new byte[_count];
            _goal = new Vector3[_count];
            _timer = new float[_count];
            _carrier = new PlayerController[_count];
            for (int i = 0; i < _count; i++)
            {
                _house[i] = GameConfig.ActiveHousesFor4[i / GameConfig.FamilyPerHouse];
                int k = i % GameConfig.FamilyPerHouse;
                _role[i] = k == 0 ? RoleGrandpa : k == 1 ? RoleKid : RoleNormal;
            }
            _ready = true;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            Allocate();
            ServerResetAll();
        }

        // ------------------------------------------------------------------ server API

        [Server]
        public void ServerResetAll()
        {
            Allocate();
            for (int i = 0; i < _count; i++)
            {
                _mode[i] = FamilyMode.Wander;
                _pos[i] = RandomYardPoint(_house[i]);
                _goal[i] = RandomYardPoint(_house[i]);
                _timer[i] = Random.Range(0f, 3f);
                if (_carrier[i] != null) _carrier[i].ServerSetCarry(-1);
                _carrier[i] = null;
            }
            PushPopulations();
        }

        [Server]
        public void ServerHerd(int house)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_house[i] != house) continue;
                if (_mode[i] != FamilyMode.Wander && _mode[i] != FamilyMode.Flee) continue;
                if (_role[i] == RoleKid)
                {
                    _mode[i] = FamilyMode.Flee; // off chasing the dog
                    _timer[i] = 12f;
                    _goal[i] = RandomYardPoint(house, true);
                }
                else
                {
                    _mode[i] = FamilyMode.Herd;
                }
            }
        }

        [Server]
        public void ServerToggleCarry(PlayerController p, int index)
        {
            if (p.CarryIndex.Value >= 0) { ServerDrop(p); return; }
            if (index < 0 || index >= _count) return;
            if (_mode[index] == FamilyMode.Dead || _mode[index] == FamilyMode.Basement || _mode[index] == FamilyMode.Carried) return;
            if ((p.transform.position - _pos[index]).sqrMagnitude > 4f * 4f) return;
            _mode[index] = FamilyMode.Carried;
            _carrier[index] = p;
            p.ServerSetCarry(index);
        }

        [Server]
        public void ServerDrop(PlayerController p)
        {
            int i = p.CarryIndex.Value;
            p.ServerSetCarry(-1);
            if (i < 0 || i >= _count || _carrier[i] != p) return;
            _carrier[i] = null;
            Vector3 drop = p.transform.position + p.transform.forward * 0.8f;
            drop.y = 0f;
            _pos[i] = drop;

            GameState gs = GameState.Instance;
            HouseRig rig = Map.Houses[_house[i]];
            bool nearHatch = (rig.Hatch.position - drop).sqrMagnitude < 3.2f * 3.2f;
            if (nearHatch && gs != null && gs.Houses[_house[i]].HatchOpen)
            {
                _mode[i] = FamilyMode.Basement;
                _timer[i] = GameConfig.BasementBoredSeconds;
            }
            else
            {
                _mode[i] = FamilyMode.Wander;
                _timer[i] = 1.5f;
                _goal[i] = drop;
            }
        }

        /// <summary>
        /// Blast damage. Kills exposed family inside the radius, nearest first, up to maxKills.
        /// A Megaton also breaches any basement in range whose hatch isn't shut and latched.
        /// Returns the number killed.
        /// </summary>
        [Server]
        public int ServerBlast(Vector3 pos, float radius, int maxKills, bool megaton)
        {
            GameState gs = GameState.Instance;
            List<int> victims = new List<int>();
            float r2 = radius * radius;
            for (int i = 0; i < _count; i++)
            {
                if (_mode[i] == FamilyMode.Dead) continue;
                if (_mode[i] == FamilyMode.Basement)
                {
                    if (!megaton) continue;
                    HouseState hs = gs.Houses[_house[i]];
                    bool sealedTight = !hs.HatchOpen && hs.HatchLatched;
                    Vector3 basement = Map.Houses[_house[i]].BasementPoint.position;
                    basement.y = 0f;
                    if (sealedTight || (basement - pos).sqrMagnitude > r2) continue;
                    victims.Add(i);
                    continue;
                }
                if ((_pos[i] - pos).sqrMagnitude <= r2) victims.Add(i);
            }
            victims.Sort((a, b) => (_pos[a] - pos).sqrMagnitude.CompareTo((_pos[b] - pos).sqrMagnitude));
            int killed = 0;
            foreach (int i in victims)
            {
                if (killed >= maxKills) break;
                Kill(i);
                killed++;
            }
            if (killed > 0) PushPopulations();
            return killed;
        }

        /// <summary>Relative respawn: one family member takes over for the fallen player.</summary>
        [Server]
        public bool ServerKillOne(int house)
        {
            int pick = -1;
            for (int i = 0; i < _count; i++)
            {
                if (_house[i] != house || _mode[i] == FamilyMode.Dead) continue;
                pick = i;
                if (_mode[i] != FamilyMode.Basement) break; // prefer someone already outside
            }
            if (pick < 0) return false;
            Kill(pick);
            PushPopulations();
            return true;
        }

        [Server]
        public void ServerReleaseCarrier(PlayerController p)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_carrier[i] != p) continue;
                _carrier[i] = null;
                _mode[i] = FamilyMode.Wander;
                _pos[i].y = 0f;
                _timer[i] = 1.5f;
            }
            p.ServerSetCarry(-1);
        }

        private void Kill(int i)
        {
            if (_carrier[i] != null) _carrier[i].ServerSetCarry(-1);
            _carrier[i] = null;
            _mode[i] = FamilyMode.Dead;
            if (_pos[i].y < 0f) _pos[i] = Map.Houses[_house[i]].Hatch.position; // breached basement: show them at the hatch
            _pos[i].y = 0f;
        }

        private void PushPopulations()
        {
            GameState gs = GameState.Instance;
            if (gs == null) return;
            foreach (int house in GameConfig.ActiveHousesFor4)
            {
                int alive = 0;
                for (int i = 0; i < _count; i++)
                    if (_house[i] == house && _mode[i] != FamilyMode.Dead) alive++;
                gs.ServerSetPopulation(house, alive);
            }
        }

        // ------------------------------------------------------------------ server simulation

        private void Update()
        {
            if (IsServerInitialized && _ready) ServerSimulate(Time.deltaTime);
            if (IsClientInitialized) ClientRender();
        }

        private void ServerSimulate(float dt)
        {
            GameState gs = GameState.Instance;
            if (gs == null || Map == null) return;

            for (int i = 0; i < _count; i++)
            {
                int house = _house[i];
                HouseRig rig = Map.Houses[house];
                HouseState hs = gs.Houses[house];
                float speed = _role[i] == RoleGrandpa ? GameConfig.GrandpaSpeed : GameConfig.FamilyWalkSpeed;

                switch (_mode[i])
                {
                    case FamilyMode.Wander:
                        _timer[i] -= dt;
                        if (_timer[i] <= 0f && MoveToward(i, _goal[i], speed, dt))
                        {
                            _goal[i] = RandomYardPoint(house);
                            _timer[i] = Random.Range(1f, 4f);
                        }
                        break;

                    case FamilyMode.Flee:
                        _timer[i] -= dt;
                        if (MoveToward(i, _goal[i], GameConfig.KidRunSpeed, dt)) _goal[i] = RandomYardPoint(house, true);
                        if (_timer[i] <= 0f) { _mode[i] = FamilyMode.Wander; _timer[i] = 1f; }
                        break;

                    case FamilyMode.Herd:
                        Vector3 hatch = rig.Hatch.position;
                        hatch.y = 0f;
                        if (MoveToward(i, hatch, speed * 1.2f, dt, 1.2f) && hs.HatchOpen)
                        {
                            _mode[i] = FamilyMode.Basement;
                            _timer[i] = GameConfig.BasementBoredSeconds + Random.Range(-8f, 8f);
                        }
                        break;

                    case FamilyMode.Basement:
                        _pos[i] = rig.BasementPoint.position;
                        _timer[i] -= dt;
                        if (_timer[i] <= 0f)
                        {
                            if (hs.HatchOpen)
                            {
                                // Bored. Back out to the yard.
                                _mode[i] = FamilyMode.Wander;
                                Vector3 p = rig.Hatch.position;
                                p.y = 0f;
                                _pos[i] = p;
                                _goal[i] = RandomYardPoint(house);
                                _timer[i] = 0f;
                            }
                            else _timer[i] = 5f;
                        }
                        break;

                    case FamilyMode.Carried:
                        PlayerController c = _carrier[i];
                        if (c == null) { _mode[i] = FamilyMode.Wander; _pos[i].y = 0f; break; }
                        _pos[i] = c.transform.position + c.transform.forward * 0.5f + Vector3.up * 1.3f;
                        break;
                }
            }

            _snapshotTimer -= dt;
            if (_snapshotTimer <= 0f)
            {
                _snapshotTimer = GameConfig.FamilySnapshotInterval;
                byte[] modes = new byte[_count];
                for (int i = 0; i < _count; i++) modes[i] = (byte)_mode[i];
                RpcSnapshot(_pos, modes);
            }
        }

        /// <summary>Returns true when arrived.</summary>
        private bool MoveToward(int i, Vector3 goal, float speed, float dt, float arriveDist = 0.3f)
        {
            Vector3 d = goal - _pos[i];
            d.y = 0f;
            float dist = d.magnitude;
            if (dist <= arriveDist) return true;
            _pos[i] += d / dist * Mathf.Min(dist, speed * dt);
            _pos[i].y = 0f;
            return false;
        }

        private static Vector3 RandomYardPoint(int house, bool wide = false)
        {
            HouseRig rig = Map.Houses[house];
            Vector3 local;
            if (wide)
                local = new Vector3(Random.Range(-12f, 12f), 0f, Random.Range(-15f, 12f));
            else if (Random.value < 0.5f)
                local = new Vector3(Random.Range(-8f, 1.5f), 0f, Random.Range(6.5f, 11f)); // front lawn
            else
                local = new Vector3(Random.Range(-9f, 8f), 0f, Random.Range(-13f, -5f)); // backyard
            Vector3 w = rig.transform.TransformPoint(local);
            w.y = 0f;
            return w;
        }

        // ------------------------------------------------------------------ client rendering

        [ObserversRpc]
        private void RpcSnapshot(Vector3[] positions, byte[] modes)
        {
            _viewTarget = positions;
            _viewMode = modes;
            EnsureViews(positions.Length);
        }

        private void EnsureViews(int n)
        {
            while (_views.Count < n)
            {
                int i = _views.Count;
                int house = GameConfig.ActiveHousesFor4[Mathf.Min(i / GameConfig.FamilyPerHouse, GameConfig.ActiveHousesFor4.Length - 1)];
                int k = i % GameConfig.FamilyPerHouse;
                Color c = Greybox.Darken(GameConfig.HouseColors[house], 0.8f);
                float height = k == 1 ? 0.7f : k == 0 ? 1.0f : Random.Range(0.75f, 1.1f);

                GameObject root = new GameObject($"Family_{GameConfig.HouseNames[house]}_{k}");
                GameObject body = Greybox.Prim(PrimitiveType.Capsule, root.transform, "Body", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.45f, height * 0.5f, 0.45f), c, true, 0f);
                body.GetComponent<Collider>().isTrigger = true;
                body.AddComponent<FamilyTag>().Index = i;
                Greybox.Ball(root.transform, "Head", new Vector3(0f, height + 0.15f, 0f), 0.35f, new Color(0.96f, 0.82f, 0.7f), false);
                if (k == 0) Greybox.Box(root.transform, "GrandpaHat", new Vector3(0f, height + 0.35f, 0f), new Vector3(0.4f, 0.1f, 0.4f), new Color(0.3f, 0.25f, 0.2f), false);
                if (k == 1) Greybox.Cyl(root.transform, "Propeller", new Vector3(0f, height + 0.38f, 0f), new Vector3(0.5f, 0.02f, 0.08f), new Color(0.9f, 0.2f, 0.2f), false);
                root.transform.position = Vector3.down * 50f;
                _views.Add(root.transform);
                _viewLastMode.Add((byte)FamilyMode.Wander);
            }
        }

        private void ClientRender()
        {
            if (_viewTarget == null) return;
            float k = 1f - Mathf.Exp(-Time.deltaTime * 8f);
            for (int i = 0; i < _views.Count && i < _viewTarget.Length; i++)
            {
                Transform v = _views[i];
                FamilyMode mode = (FamilyMode)_viewMode[i];
                bool show = mode != FamilyMode.Basement;
                if (v.gameObject.activeSelf != show) v.gameObject.SetActive(show);
                if (!show) continue;

                Vector3 target = _viewTarget[i];
                if ((v.position - target).sqrMagnitude > 25f) v.position = target;
                else v.position = Vector3.Lerp(v.position, target, k);

                Quaternion want = mode == FamilyMode.Dead ? Quaternion.Euler(90f, 0f, 0f)
                    : mode == FamilyMode.Carried ? Quaternion.Euler(0f, 0f, 80f)
                    : Quaternion.identity;
                v.rotation = Quaternion.Slerp(v.rotation, want, k);
                if (_viewLastMode[i] != (byte)mode)
                {
                    bool wasDead = _viewLastMode[i] == (byte)FamilyMode.Dead;
                    _viewLastMode[i] = (byte)mode;
                    if (wasDead || mode == FamilyMode.Dead)
                    {
                        Transform body = v.Find("Body");
                        int house = GameConfig.ActiveHousesFor4[Mathf.Min(i / GameConfig.FamilyPerHouse, GameConfig.ActiveHousesFor4.Length - 1)];
                        Color alive = Greybox.Darken(GameConfig.HouseColors[house], 0.8f);
                        if (body != null) Greybox.Recolor(body.gameObject, mode == FamilyMode.Dead ? new Color(0.25f, 0.25f, 0.25f) : alive);
                    }
                }
            }
        }

        public Vector3 ViewPosition(int i) => i >= 0 && i < _views.Count ? _views[i].position : Vector3.zero;
    }
}
