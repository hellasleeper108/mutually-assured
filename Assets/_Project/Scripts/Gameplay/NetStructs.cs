using UnityEngine;

namespace MutuallyAssured
{
    public enum RoundPhase : byte { Lobby = 0, Playing = 1, RoundOver = 2 }

    public enum Station : byte
    {
        None = 0,
        Workbench,    // keys 1/2/3 arm a pre-built missile
        Globe,        // crank to aim (anyone can crank, non-owners nudge it off target)
        LaunchPad,    // Tier 1: light the fuse
        ControlPanel, // Tier 2: pump the fuel lever (hold), then flip the launch switch
        CoolantValve, // Tier 3: vent the coolant outside (hold)
        Lever,        // Tier 3: turn the launch key, then pull the big red lever
        AmmoBucket,   // refill slingshot pouch on your own porch
        DinnerBell,   // send your family toward the basement
        Hatch,        // open -> closed -> closed and latched -> open
    }

    /// <summary>Ritual step bits stored in HouseState.Steps.</summary>
    public static class Step
    {
        public const byte FuseLit = 1 << 0;   // T1
        public const byte Pumped = 1 << 1;    // T2
        public const byte KeyTurned = 1 << 2; // T3
        public const byte Vented = 1 << 3;    // T3
    }

    /// <summary>Host-owned state for one house, synced in GameState.Houses.</summary>
    public struct HouseState
    {
        public bool Active;
        public int OwnerClientId;   // -1 when nobody lives here
        public string OwnerName;
        public int Population;
        public int AimTarget;       // house index the globe points at
        public float AimJitter;     // metres of off-target nudge from other players cranking
        public float AimJitterAngle;
        public bool HatchOpen;
        public bool HatchLatched;
        public byte Stock1, Stock2, Stock3;
        public byte RitualTier;     // 0 = idle
        public byte Steps;
        public float StepProgress;  // current hold step, 0..1
        public bool CountdownRunning;
        public double CountdownEndsAt;
        public bool Paused;
        public float PausedRemaining;
        public double PausedUntil;
        public bool Flattened;
        public int Kills;

        public float Remaining(double now)
        {
            if (RitualTier == 0) return 0f;
            if (Paused) return PausedRemaining;
            if (!CountdownRunning) return GameConfig.RitualSeconds[RitualTier];
            return Mathf.Max(0f, (float)(CountdownEndsAt - now));
        }

        public int Stock(int tier) => tier == 1 ? Stock1 : tier == 2 ? Stock2 : tier == 3 ? Stock3 : 0;
    }

    /// <summary>
    /// A missile in flight. These five launch values (Start, Target, ArcHeight, Duration, LaunchTime)
    /// are all a client needs to draw it; nothing about the missile is synced after launch except HP.
    /// </summary>
    public struct MissileState
    {
        public int Id;
        public byte Tier;
        public byte FromHouse;
        public byte ToHouse;
        public Vector3 Start;
        public Vector3 Target;
        public float ArcHeight;
        public float Duration;
        public double LaunchTime;
        public int Hp;
    }

    public enum FamilyMode : byte { Wander = 0, Herd = 1, Basement = 2, Carried = 3, Dead = 4, Flee = 5 }
}
