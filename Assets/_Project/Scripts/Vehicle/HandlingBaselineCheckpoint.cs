namespace RacingProject.Vehicle
{
    /// <summary>
    /// Frozen handling + track checkpoint (June 2026) — forest circuit, ~150 km/h feel,
    /// symmetric runoff, speed-tapered steer. Restore via Tools → Racing Project →
    /// Restore Handling Checkpoint if experiments regress.
    /// </summary>
    public static class HandlingBaselineCheckpoint
    {
        public const string Label = "checkpoint-2026-06-forest-150";
        public const string TuningAssetName = "_Tuning_RealisticControl";

        // SPEED BUMP (Boaz phone test — "feels really slow, the road is too short to ever
        // reach top speed because accel takes too long"): a MIDDLE step. Accel is the main
        // lever (reach top speed on the actual straights); the cap rises modestly too.
        // 150→170 km/h, accel +42%. Dial further from here once it's felt on the phone.
        public const float MaxSpeedMs = 47.2f;   // was 41.7 (150 km/h) → 170 km/h
        public const float AccelerationForce = 34f; // was 24 — too weak to reach the cap in time
        public const float ArcadeDriveGain = 0.58f;
        public const float HighSpeedSteerReduction = 0.88f;
        public const float LinearDamping = 0.14f;
    }
}
