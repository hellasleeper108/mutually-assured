using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Every tuning number for the first playable lives here so playtest changes are one-file edits.
    /// Values follow the design doc (Systems > Launching, Flight and defense, Nuclear Winter meter).
    /// </summary>
    public static class GameConfig
    {
        // ---- Map ----
        public const int HouseCount = 8;
        public const float HouseRingRadius = 34f;
        public static readonly int[] ActiveHousesFor4 = { 0, 2, 4, 6 }; // cardinal houses; diagonals are condemned
        public static readonly string[] HouseNames = { "Mint", "Coral", "Buttercup", "Sky Blue", "Lavender", "Peach", "Sage", "Cream" };
        public static readonly Color[] HouseColors =
        {
            new Color(0.60f, 0.90f, 0.75f), // Mint
            new Color(0.97f, 0.55f, 0.48f), // Coral
            new Color(0.99f, 0.87f, 0.45f), // Buttercup
            new Color(0.55f, 0.78f, 0.96f), // Sky Blue
            new Color(0.75f, 0.66f, 0.92f), // Lavender
            new Color(0.99f, 0.75f, 0.58f), // Peach
            new Color(0.68f, 0.78f, 0.58f), // Sage
            new Color(0.97f, 0.94f, 0.82f), // Cream
        };

        // ---- Round ----
        public const float RoundSeconds = 8f * 60f;
        public const int RoundsPerSession = 3;
        public const int FamilyPerHouse = 10;
        public const int PointsPerSurvivor = 10;

        // Pre-built missiles in each garage per round (no scavenging/catalog in the first playable).
        public const int StockTier1 = 3;
        public const int StockTier2 = 2;
        public const int StockTier3 = 1;

        // ---- Missiles (index by tier 1..3; index 0 unused) ----
        public static readonly float[] RitualSeconds = { 0f, 5f, 15f, 30f };
        public static readonly float[] FlightSeconds = { 0f, 15f, 22f, 30f };
        public static readonly float[] ArcHeight = { 0f, 22f, 34f, 50f };
        public static readonly int[] MissileHp = { 0, 1, 2, 4 };
        public static readonly float[] VisualDiameter = { 0f, 0.3f, 0.6f, 1.2f };
        public static readonly float[] HitboxRadius = { 0f, 0.9f, 1.3f, 2.0f };
        public static readonly float[] BlastRadius = { 0f, 7f, 12f, 24f };
        public static readonly int[] MaxKills = { 0, 2, 4, 99 };
        public static readonly float[] WinterAdd = { 0f, 3f, 12f, 20f };
        public static readonly string[] TierNames = { "", "Lawn Dart", "Suburbanite", "Project Patio MEGATON" };

        public const float PelletCastRadius = 0.35f;
        public const float WinterSoftCap = 85f;   // small and medium hits stop adding here
        public const float WinterShotDownCap = 99f; // shot-down Megaton is capped below 100
        public const float FalloutRadius = 10f;   // shot-down Megaton kills exposed family near the burst

        // ---- Rituals ----
        public const float HoldStepSeconds = 5f;   // Tier 2 pump, Tier 3 coolant valve
        public const float InterruptPauseSeconds = 4f;
        public const float InteractRange = 3.2f;
        public const float AllyKeyRitualSeconds = 15f; // hook for treaties later (not used yet)

        // ---- Players ----
        public const int PouchSize = 12;
        public const float WalkSpeed = 4.5f;
        public const float SprintSpeed = 7.5f;
        public const float CrouchSpeed = 2.2f;
        public const float CarrySpeedMultiplier = 0.7f;
        public const float TackleRange = 1.8f;
        public const float TackleCooldown = 2.5f;
        public const float KnockdownSeconds = 2.5f;
        public const float BlastKnockdownSeconds = 3f;

        // ---- Family NPCs ----
        public const float FamilyWalkSpeed = 1.6f;
        public const float GrandpaSpeed = 0.9f;
        public const float KidRunSpeed = 3.6f;
        public const float BasementBoredSeconds = 45f; // tune in playtests
        public const float FamilySnapshotInterval = 0.2f;

        public static float MissileSpeedFactor(int tier) => 1f; // Gyro-Stabilizer hook for later
    }
}
