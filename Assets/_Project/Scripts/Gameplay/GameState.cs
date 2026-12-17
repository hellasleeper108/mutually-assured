using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// The host-authoritative heart of the first playable. One instance is spawned by the host.
    /// It owns house state (rituals, aim, hatch, stock, population), missiles in flight,
    /// the Nuclear Winter meter and the round timer. Clients only read the synced state and
    /// render it; every change happens in the Server* methods, which PlayerController's
    /// ServerRpcs call on the host.
    /// </summary>
    public class GameState : NetworkBehaviour
    {
        public static GameState Instance { get; private set; }

        public readonly SyncList<HouseState> Houses = new SyncList<HouseState>();
        public readonly SyncList<MissileState> Missiles = new SyncList<MissileState>();
        public readonly SyncVar<RoundPhase> Phase = new SyncVar<RoundPhase>();
        public readonly SyncVar<double> RoundEndsAt = new SyncVar<double>();
        public readonly SyncVar<int> Round = new SyncVar<int>();
        public readonly SyncVar<float> Winter = new SyncVar<float>();
        public readonly SyncVar<bool> NuclearWinter = new SyncVar<bool>();
        public readonly SyncVar<string> SessionCode = new SyncVar<string>();

        private FamilySystem _family;
        private MissileRenderer _renderer;
        private int _nextMissileId = 1;
        private float _holdLogTimer;

        private static readonly string[] Relatives = { "Uncle Bob", "Aunt Linda", "Cousin Timmy", "Grandma June", "Cousin Earl", "Aunt Peggy", "Uncle Walt", "Little Suzie", "Cousin Dot" };

        public FamilySystem Family => _family != null ? _family : (_family = GetComponent<FamilySystem>());

        // ------------------------------------------------------------------ lifecycle

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            Instance = this;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            Houses.Clear();
            for (int i = 0; i < GameConfig.HouseCount; i++)
                Houses.Add(FreshHouse(i, -1, ""));
            Phase.Value = RoundPhase.Lobby;
            Round.Value = 0;
            Winter.Value = 0f;
            SessionCode.Value = Random.Range(100000, 999999).ToString();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (_renderer == null) _renderer = gameObject.AddComponent<MissileRenderer>();
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            NetClock.Advance(TimeManager);
            double now = NetClock.Now;

            if (IsServerInitialized) ServerTick(now);

            // Visuals on every machine (host included).
            MapBuilder map = MapBuilder.Instance;
            if (map == null || map.Houses == null) return;
            for (int i = 0; i < Houses.Count && i < map.Houses.Length; i++)
            {
                HouseState h = Houses[i];
                map.Houses[i].ApplyState(h, now, AimPoint(i));
            }
        }

        // ------------------------------------------------------------------ queries

        public Vector3 AimPoint(int house)
        {
            MapBuilder map = MapBuilder.Instance;
            HouseState h = Houses[house];
            int t = Mathf.Clamp(h.AimTarget, 0, GameConfig.HouseCount - 1);
            Vector3 p = map.Houses[t].YardCenter.position;
            if (h.AimJitter > 0f)
                p += new Vector3(Mathf.Cos(h.AimJitterAngle), 0f, Mathf.Sin(h.AimJitterAngle)) * h.AimJitter;
            return p;
        }

        public int HouseOf(int clientId)
        {
            for (int i = 0; i < Houses.Count; i++)
                if (Houses[i].Active && Houses[i].OwnerClientId == clientId) return i;
            return -1;
        }

        public int Score(int house)
        {
            if (NuclearWinter.Value) return 0;
            return Houses[house].Population * GameConfig.PointsPerSurvivor;
        }

        public float TimeLeft => Phase.Value == RoundPhase.Playing ? Mathf.Max(0f, (float)(RoundEndsAt.Value - NetClock.Now)) : 0f;

        // ------------------------------------------------------------------ server: houses and players

        private HouseState FreshHouse(int i, int owner, string ownerName)
        {
            bool active = MapBuilder.IsActiveHouse(i);
            return new HouseState
            {
                Active = active,
                OwnerClientId = owner,
                OwnerName = ownerName,
                Population = active ? GameConfig.FamilyPerHouse : 0,
                AimTarget = NextTarget(i, i),
                HatchOpen = true,
                Stock1 = (byte)GameConfig.StockTier1,
                Stock2 = (byte)GameConfig.StockTier2,
                Stock3 = (byte)GameConfig.StockTier3,
            };
        }

        /// <summary>Next active house clockwise from 'from', skipping 'self'.</summary>
        private static int NextTarget(int self, int from)
        {
            for (int step = 1; step <= GameConfig.HouseCount; step++)
            {
                int i = (from + step) % GameConfig.HouseCount;
                if (i != self && MapBuilder.IsActiveHouse(i)) return i;
            }
            return (self + 1) % GameConfig.HouseCount;
        }

        [Server]
        public int ServerAssignHouse(int clientId, string playerName)
        {
            int existing = HouseOf(clientId);
            if (existing >= 0) return existing;
            foreach (int i in GameConfig.ActiveHousesFor4)
            {
                HouseState h = Houses[i];
                if (h.OwnerClientId >= 0) continue;
                h.OwnerClientId = clientId;
                h.OwnerName = playerName;
                Houses[i] = h;
                Announce($"{playerName} moved into the {GameConfig.HouseNames[i]} house.");
                return i;
            }
            return -1; // street is full: spectate
        }

        [Server]
        public void ServerRenameOwner(int house, string playerName)
        {
            if (house < 0 || house >= Houses.Count) return;
            HouseState h = Houses[house];
            h.OwnerName = playerName;
            Houses[house] = h;
        }

        [Server]
        public void ServerReleaseHouse(int house)
        {
            if (house < 0 || house >= Houses.Count) return;
            HouseState h = Houses[house];
            h.OwnerClientId = -1;
            h.OwnerName = "";
            h.RitualTier = 0;
            Houses[house] = h;
        }

        [Server]
        public void ServerSetPopulation(int house, int population)
        {
            if (house < 0 || house >= Houses.Count) return;
            HouseState h = Houses[house];
            if (h.Population == population) return;
            h.Population = population;
            Houses[house] = h;
        }

        // ------------------------------------------------------------------ server: round flow

        [Server]
        public void ServerStartRound()
        {
            double now = NetClock.Now;
            Round.Value = Phase.Value == RoundPhase.Lobby || Round.Value >= GameConfig.RoundsPerSession ? 1 : Round.Value + 1;
            Winter.Value = 0f;
            NuclearWinter.Value = false;
            Missiles.Clear();
            for (int i = 0; i < Houses.Count; i++)
            {
                HouseState old = Houses[i];
                Houses[i] = FreshHouse(i, old.OwnerClientId, old.OwnerName);
            }
            Family.ServerResetAll();
            foreach (PlayerController p in PlayerController.All)
                p.ServerRespawn(false);
            RoundEndsAt.Value = now + GameConfig.RoundSeconds;
            Phase.Value = RoundPhase.Playing;
            RpcRoundStarted(Round.Value);
        }

        [Server]
        private void ServerEndRound(bool nuclearWinter)
        {
            if (Phase.Value != RoundPhase.Playing) return;
            NuclearWinter.Value = nuclearWinter;
            Phase.Value = RoundPhase.RoundOver;
            Missiles.Clear();
            for (int i = 0; i < Houses.Count; i++)
            {
                HouseState h = Houses[i];
                ClearRitual(ref h);
                Houses[i] = h;
            }
            Announce(nuclearWinter ? "NUCLEAR WINTER. Everybody loses." : "Time! The HOA has called the round.");
        }

        private void ServerTick(double now)
        {
            if (Phase.Value != RoundPhase.Playing) return;

            for (int i = 0; i < Houses.Count; i++)
            {
                HouseState h = Houses[i];
                if (h.RitualTier == 0) continue;
                bool changed = false;

                if (h.Paused && now >= h.PausedUntil)
                {
                    h.Paused = false;
                    h.CountdownEndsAt = now + h.PausedRemaining;
                    changed = true;
                }

                // Tier 1 fires itself when the fuse burns down.
                if (h.RitualTier == 1 && (h.Steps & Step.FuseLit) != 0 && !h.Paused && h.Remaining(now) <= 0f)
                {
                    Houses[i] = h;
                    Fire(i);
                    continue;
                }

                if (changed) Houses[i] = h;
            }

            for (int i = Missiles.Count - 1; i >= 0; i--)
            {
                MissileState m = Missiles[i];
                if (MissileMath.Progress(m, now) >= 1f)
                {
                    Missiles.RemoveAt(i);
                    Detonate(m);
                    if (Phase.Value != RoundPhase.Playing) return;
                }
            }

            if (now >= RoundEndsAt.Value) ServerEndRound(false);
        }

        // ------------------------------------------------------------------ server: stations and rituals

        /// <summary>A tap on a station (E pressed once).</summary>
        [Server]
        public void ServerPress(PlayerController p, int house, Station kind)
        {
            if (house < 0 || house >= Houses.Count || !Houses[house].Active) return;
            if (!InRange(p, house, kind)) return;
            HouseState h = Houses[house];
            bool owner = p.HouseId.Value == house;
            double now = NetClock.Now;
            MapBuilder map = MapBuilder.Instance;

            switch (kind)
            {
                case Station.Globe:
                    if (owner)
                    {
                        h.AimTarget = NextTarget(house, h.AimTarget);
                        h.AimJitter = 0f;
                    }
                    else
                    {
                        // Somebody else cranked your globe: it drifts off target until you re-aim.
                        h.AimJitter = Mathf.Min(h.AimJitter + Random.Range(5f, 9f), 18f);
                        h.AimJitterAngle = Random.Range(0f, Mathf.PI * 2f);
                    }
                    Houses[house] = h;
                    RpcSound(SoundId.Crank, map.Houses[house].StationPos(Station.Globe));
                    return;

                case Station.Hatch:
                    if (h.HatchOpen) { h.HatchOpen = false; h.HatchLatched = false; }
                    else if (!h.HatchLatched) { h.HatchLatched = true; }
                    else { h.HatchOpen = true; h.HatchLatched = false; }
                    Houses[house] = h;
                    RpcSound(SoundId.Thud, map.Houses[house].StationPos(Station.Hatch));
                    return;

                case Station.AmmoBucket:
                    if (owner) p.TargetRefill(p.Owner);
                    return;

                case Station.DinnerBell:
                    if (!owner) return;
                    Family.ServerHerd(house);
                    RpcSound(SoundId.Bell, map.Houses[house].StationPos(Station.DinnerBell));
                    return;
            }

            if (Phase.Value != RoundPhase.Playing || h.RitualTier == 0) return;

            if (!owner)
            {
                // Any neighbor touching your launch gear mid-ritual pulls the plug: countdown pauses and vents steam.
                ServerInterrupt(house, $"{p.DisplayName} sabotaged the {GameConfig.HouseNames[house]} launch!");
                return;
            }
            if (h.Paused) return;

            switch (kind)
            {
                case Station.LaunchPad when h.RitualTier == 1 && (h.Steps & Step.FuseLit) == 0:
                    h.Steps |= Step.FuseLit;
                    h.CountdownRunning = true;
                    h.CountdownEndsAt = now + GameConfig.RitualSeconds[1];
                    Houses[house] = h;
                    RpcSound(SoundId.Fuse, map.Houses[house].StationPos(Station.LaunchPad));
                    break;

                case Station.ControlPanel when h.RitualTier == 2 && (h.Steps & Step.Pumped) != 0 && h.Remaining(now) <= 0f:
                    Fire(house);
                    break;

                case Station.Lever when h.RitualTier == 3 && (h.Steps & Step.KeyTurned) == 0:
                    h.Steps |= Step.KeyTurned;
                    Houses[house] = h;
                    RpcSound(SoundId.Crank, map.Houses[house].StationPos(Station.Lever));
                    break;

                case Station.Lever when h.RitualTier == 3 && (h.Steps & Step.Vented) != 0 && h.Remaining(now) <= 0f:
                    Fire(house);
                    break;
            }
        }

        /// <summary>Holding E on a station; called about 10 times a second while held.</summary>
        [Server]
        public void ServerHold(PlayerController p, int house, Station kind, float dt)
        {
            if (Phase.Value != RoundPhase.Playing) return;
            if (house < 0 || house >= Houses.Count || p.HouseId.Value != house) return;
            if (!InRange(p, house, kind)) return;
            HouseState h = Houses[house];
            if (h.Paused || h.RitualTier == 0) return;
            dt = Mathf.Clamp(dt, 0f, 0.2f);

            byte step = 0;
            if (kind == Station.ControlPanel && h.RitualTier == 2 && (h.Steps & Step.Pumped) == 0) step = Step.Pumped;
            if (kind == Station.CoolantValve && h.RitualTier == 3 && (h.Steps & Step.KeyTurned) != 0 && (h.Steps & Step.Vented) == 0) step = Step.Vented;
            if (step == 0) return;

            h.StepProgress += dt / GameConfig.HoldStepSeconds;
            if (h.StepProgress >= 1f)
            {
                h.StepProgress = 0f;
                h.Steps |= step;
            }
            Houses[house] = h;
        }

        [Server]
        public void ServerArm(PlayerController p, int tier)
        {
            int house = p.HouseId.Value;
            if (Phase.Value != RoundPhase.Playing || house < 0 || tier < 1 || tier > 3) return;
            if (!InRange(p, house, Station.Workbench)) return;
            HouseState h = Houses[house];
            if (h.Flattened || h.RitualTier != 0 || h.Stock(tier) <= 0) return;

            double now = NetClock.Now;
            ClearRitual(ref h);
            h.RitualTier = (byte)tier;
            if (tier >= 2)
            {
                h.CountdownRunning = true;
                h.CountdownEndsAt = now + GameConfig.RitualSeconds[tier];
            }
            Houses[house] = h;

            if (tier == 3) Announce($"AIR RAID! {p.DisplayName} is arming a MEGATON at the {GameConfig.HouseNames[house]} house! Dogpile!");
            else if (tier == 2) Announce($"The {GameConfig.HouseNames[house]} garage door is grinding open...");
        }

        [Server]
        public void ServerInterrupt(int house, string why)
        {
            HouseState h = Houses[house];
            if (h.RitualTier == 0) return;
            double now = NetClock.Now;
            if (!h.CountdownRunning && !h.Paused)
            {
                // Tier 1 before the fuse is lit: just knock the missile over (cancel).
                if (h.RitualTier == 1) { ClearRitual(ref h); Houses[house] = h; Announce(why); }
                return;
            }
            if (!h.Paused) h.PausedRemaining = h.Remaining(now);
            h.Paused = true;
            h.PausedUntil = now + GameConfig.InterruptPauseSeconds;
            h.StepProgress = 0f;
            Houses[house] = h;
            Announce(why);
        }

        private static void ClearRitual(ref HouseState h)
        {
            h.RitualTier = 0;
            h.Steps = 0;
            h.StepProgress = 0f;
            h.CountdownRunning = false;
            h.CountdownEndsAt = 0;
            h.Paused = false;
            h.PausedRemaining = 0f;
            h.PausedUntil = 0;
        }

        private bool InRange(PlayerController p, int house, Station kind)
        {
            MapBuilder map = MapBuilder.Instance;
            if (map == null) return false;
            float max = GameConfig.InteractRange + 1.5f; // generous: favor the player
            return (p.transform.position - map.Houses[house].StationPos(kind)).sqrMagnitude <= max * max;
        }

        // ------------------------------------------------------------------ server: missiles

        [Server]
        private void Fire(int house)
        {
            HouseState h = Houses[house];
            int tier = h.RitualTier;
            if (tier == 0) return;
            MapBuilder map = MapBuilder.Instance;

            MissileState m = new MissileState
            {
                Id = _nextMissileId++,
                Tier = (byte)tier,
                FromHouse = (byte)house,
                ToHouse = (byte)h.AimTarget,
                Start = map.Houses[house].LaunchPoint(tier),
                Target = AimPoint(house),
                ArcHeight = GameConfig.ArcHeight[tier],
                Duration = GameConfig.FlightSeconds[tier] * GameConfig.MissileSpeedFactor(tier),
                LaunchTime = NetClock.Now,
                Hp = GameConfig.MissileHp[tier],
            };
            Missiles.Add(m);

            if (tier == 1) h.Stock1--; else if (tier == 2) h.Stock2--; else h.Stock3--;
            ClearRitual(ref h);
            Houses[house] = h;

            RpcSound(SoundId.Launch, m.Start);
            Announce($"{GameConfig.HouseNames[house]} launched a {GameConfig.TierNames[tier]} at {GameConfig.HouseNames[m.ToHouse]}! Impact in {m.Duration:0}s.");
        }

        [Server]
        public void ServerPelletHit(PlayerController shooter, int missileId, int damage)
        {
            for (int i = 0; i < Missiles.Count; i++)
            {
                MissileState m = Missiles[i];
                if (m.Id != missileId) continue;
                // Favor the shooter: we trust the client's swept cast, only sanity-check range.
                Vector3 pos = MissileMath.Position(m, NetClock.Now);
                if ((pos - shooter.transform.position).sqrMagnitude > 140f * 140f) return;

                m.Hp -= Mathf.Max(1, damage);
                if (m.Hp > 0)
                {
                    Missiles[i] = m;
                    return;
                }
                Missiles.RemoveAt(i);
                RpcKapow(pos, m.Tier);
                Announce($"{shooter.DisplayName} shot down a {GameConfig.TierNames[m.Tier]}!");
                if (m.Tier == 3)
                {
                    // A Megaton can't be fully defused: Winter still rises (capped below 100) and fallout drops here.
                    Winter.Value = Mathf.Min(GameConfig.WinterShotDownCap, Winter.Value + GameConfig.WinterAdd[3]);
                    int kills = Family.ServerBlast(pos, GameConfig.FalloutRadius, 99, false);
                    CreditKills(m.FromHouse, kills);
                    KillPlayersNear(pos, GameConfig.FalloutRadius * 0.6f);
                }
                return;
            }
        }

        [Server]
        private void Detonate(MissileState m)
        {
            int tier = m.Tier;
            Vector3 pos = m.Target;
            RpcExplosion(pos, (byte)tier);

            bool megaton = tier == 3;
            int kills = Family.ServerBlast(pos, GameConfig.BlastRadius[tier], GameConfig.MaxKills[tier], megaton);
            CreditKills(m.FromHouse, kills);
            KillPlayersNear(pos, GameConfig.BlastRadius[tier]);

            if (megaton)
            {
                HouseState target = Houses[m.ToHouse];
                target.Flattened = true;
                ClearRitual(ref target);
                Houses[m.ToHouse] = target;

                if (Winter.Value >= GameConfig.WinterSoftCap)
                {
                    Winter.Value = 100f;
                    ServerEndRound(true);
                    return;
                }
                Winter.Value = Mathf.Min(GameConfig.WinterShotDownCap, Winter.Value + GameConfig.WinterAdd[3]);
            }
            else if (Winter.Value < GameConfig.WinterSoftCap)
            {
                Winter.Value = Mathf.Min(GameConfig.WinterSoftCap, Winter.Value + GameConfig.WinterAdd[tier]);
            }

            Announce(kills > 0
                ? $"Direct hit on {GameConfig.HouseNames[m.ToHouse]}: {kills} family member{(kills == 1 ? "" : "s")} lost."
                : $"The {GameConfig.TierNames[tier]} hit {GameConfig.HouseNames[m.ToHouse]}'s lawn. Nobody home!");
        }

        private void CreditKills(int fromHouse, int kills)
        {
            if (kills <= 0 || fromHouse < 0 || fromHouse >= Houses.Count) return;
            HouseState h = Houses[fromHouse];
            h.Kills += kills;
            Houses[fromHouse] = h;
        }

        private void KillPlayersNear(Vector3 pos, float radius)
        {
            float r2 = radius * radius;
            foreach (PlayerController p in PlayerController.All)
            {
                if ((p.transform.position - pos).sqrMagnitude > r2) continue;
                p.ServerRespawn(true);
            }
        }

        /// <summary>Relative respawn: costs one family member while any are left.</summary>
        [Server]
        public string ServerSpendRelative(int house)
        {
            if (house < 0) return null;
            if (!Family.ServerKillOne(house)) return null;
            return Relatives[Random.Range(0, Relatives.Length)];
        }

        // ------------------------------------------------------------------ server: tackles

        [Server]
        public void ServerTackle(PlayerController attacker, PlayerController victim)
        {
            if (attacker == null || victim == null || attacker == victim) return;
            double now = NetClock.Now;
            if (attacker.IsKnocked(now) || victim.IsKnocked(now)) return;
            float max = GameConfig.TackleRange + 1.5f;
            if ((attacker.transform.position - victim.transform.position).sqrMagnitude > max * max) return;

            attacker.ServerKnock(GameConfig.KnockdownSeconds * 0.6f);
            victim.ServerKnock(GameConfig.KnockdownSeconds);
            RpcSound(SoundId.Thud, victim.transform.position);

            int vh = victim.HouseId.Value;
            if (vh >= 0 && Houses[vh].RitualTier != 0)
            {
                MapBuilder map = MapBuilder.Instance;
                float d = (victim.transform.position - map.Houses[vh].GarageCenter.position).magnitude;
                if (d < 14f) ServerInterrupt(vh, $"{attacker.DisplayName} TACKLED {victim.DisplayName} mid-launch!");
            }
        }

        // ------------------------------------------------------------------ RPCs (host -> everyone)

        public enum SoundId : byte { Launch, Fuse, Crank, Thud, Bell }

        [ObserversRpc]
        private void RpcSound(SoundId id, Vector3 pos)
        {
            switch (id)
            {
                case SoundId.Launch: Sfx.PlayAt(Sfx.Kapow, pos, 1f, 0.5f, 160f); Fx.Smoke(pos); break;
                case SoundId.Fuse: Sfx.PlayAt(Sfx.Hiss, pos, 0.8f, 1.4f, 40f); break;
                case SoundId.Crank: Sfx.PlayAt(Sfx.Clang, pos, 0.4f, 0.5f, 25f); break;
                case SoundId.Thud: Sfx.PlayAt(Sfx.Thud, pos, 1f, 1f, 30f); break;
                case SoundId.Bell: Sfx.PlayAt(Sfx.Bell, pos, 1f, 1f, 90f); break;
            }
        }

        [ObserversRpc]
        private void RpcExplosion(Vector3 pos, byte tier) => Fx.Explosion(pos, tier);

        [ObserversRpc]
        private void RpcKapow(Vector3 pos, byte tier) => Fx.Kapow(pos, tier);

        [ObserversRpc]
        private void RpcRoundStarted(int round)
        {
            Fx.ClearRound();
            Hud.AddFeed($"Round {round} of {GameConfig.RoundsPerSession}. Good morning, Sunnyvale!");
        }

        [ObserversRpc]
        private void RpcAnnounce(string text) => Hud.AddFeed(text);

        [Server]
        public void Announce(string text) => RpcAnnounce(text);
    }
}
