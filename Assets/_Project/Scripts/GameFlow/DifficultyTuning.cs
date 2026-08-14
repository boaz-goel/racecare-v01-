namespace RacingProject.GameFlow
{
    /// <summary>Player-chosen top-speed tier (Boaz). Picked on the main menu, persists.</summary>
    public enum Difficulty { Easy, Medium, Hard }

    /// <summary>
    /// Difficulty → speed caps. TurboKmh is always RegularKmh + 100 — a flat, easy-to-feel
    /// turbo bonus at every tier, so "how much stronger is the burst" never changes, only
    /// the baseline you're bursting from.
    /// </summary>
    public static class DifficultyTuning
    {
        public readonly struct Tier
        {
            public readonly float RegularKmh, TurboKmh;
            public Tier(float regularKmh, float turboKmh) { RegularKmh = regularKmh; TurboKmh = turboKmh; }
        }

        public static Tier For(Difficulty d) => d switch
        {
            Difficulty.Easy => new Tier(200f, 300f),
            Difficulty.Medium => new Tier(250f, 350f),
            // Boaz 2026-08-12: "300 km/h without turbo, 400 km/h with turbo." The regular
            // cap was already 300 and now actually reaches it (the decay band fix); the
            // turbo ceiling goes 350 -> 400, which also restores the flat +100 relationship
            // the tier table is built on and which the burst is tuned to feel like.
            Difficulty.Hard => new Tier(300f, 400f),
            _ => new Tier(250f, 350f)
        };

        /// <summary>Stamp the player-chosen top-speed tier onto a runtime VehicleData —
        /// the FINAL word on top speed. Call it LAST, after any feel/tuning applier, so
        /// the main-menu choice always wins. maxSpeed is stored in m/s (÷3.6 from km/h);
        /// the burst cap is the turbo ceiling, and the bonus is the flat regular→turbo gap.
        /// GameSession (race bootstrap) AND DrivingFeelProfile.ApplyBaseline both call this,
        /// so the profile re-assert by VehicleStabilityGuarantee (exec order 50) can never
        /// clobber the tier back to the profile's own maxSpeedMs (the "difficulty does
        /// nothing" bug — the RC profile forced 300/450 km/h regardless of Easy/Med/Hard).</summary>
        public static void ApplyTo(RacingProject.Data.VehicleData data, Difficulty d)
        {
            if (data == null) return;
            var tier = For(d);
            data.maxSpeed = tier.RegularKmh / 3.6f;          // km/h → m/s
            data.energyBurstMaxSpeedKmh = tier.TurboKmh;      // hard ceiling under burst

            // PROOF, not assumption. Boaz reported "the speed stays the same at every
            // difficulty" and the only way to answer that was to read the code and hope.
            // One line with the numbers in it settles it from a device log instead.
            UnityEngine.Debug.Log($"[DIFFICULTY] {d}: top={tier.RegularKmh:F0}km/h " +
                                  $"turbo={tier.TurboKmh:F0}km/h (maxSpeed={data.maxSpeed:F1}m/s)");
            data.energyBurstSpeedBonusKmh = tier.TurboKmh - tier.RegularKmh; // flat +100
        }

        // Short labels for the Settings buttons — "MEDIUM" wrapped to two lines at the
        // same width that fits "EASY"/"HARD" fine (Boaz screenshot caught this).
        public static string Label(Difficulty d) => d switch
        {
            Difficulty.Easy => "EASY",
            Difficulty.Medium => "MED",
            Difficulty.Hard => "HARD",
            _ => "MED"
        };
    }
}
