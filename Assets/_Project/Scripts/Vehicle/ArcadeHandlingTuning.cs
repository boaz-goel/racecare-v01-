namespace RacingProject.Vehicle
{
    /// <summary>
    /// Arcade handling layer — predictable grip, speed-tapered steer, traction budget.
    /// Separates "survey targets" from the math that keeps the car drivable.
    /// </summary>
    public static class ArcadeHandlingTuning
    {
        // Speed steer limit — see SpeedSteerLimiter.cs (replaces old taper constants).
        // ACCELERATION DIAGRAM (Boaz): thrust = (1 - v/cap)^exp — 0→100 stays really
        // fast, then every extra km/h costs progressively more; the top band is a
        // grind you EARN. Replaces the old flat-until-80%-then-cliff taper (review
        // 2026-07-08 §3.2: "all escalation over in 2.4s — speed has no narrative arc").
        // Probe targets: 0→100 ≈ 1.5-2s, 0→200 ≈ 7-9s, 250+ nearly Energy-only.
        // Probe 2026-07-08: at 2.4 the mid-band (~165 km/h) had only ~14% thrust and
        // gained ~2 km/h/s — decayed too early. 2.0 keeps the launch and the top-band
        // grind but leaves the mid-range alive (~20% thrust at 55% of cap).
        public const float AccelDecayExponent = 2.0f;

        // How fast overspeed bleeds back to the cap (m/s²) — mainly the Energy-burst
        // exit, which can be 200 km/h over. Gentle lift-off feel, not a brake slam.
        public const float OverspeedBleedMs2 = 9f;

        // ENERGY BURST handling relaxation: steering keeps working at 400 km/h.
        // Base floor is 0.09 of full lock; the burst floor is deliberately higher —
        // the reward must be drivable (risky ≠ inert).
        public const float EnergyBurstSteerFloor = 0.16f;
        public const float EnergyBurstYawFloorDeg = 40f;

        public const float PowerSteerCoupling = 0.85f;
        public const float PowerSteerSpeedMs = 20f; // full coupling ~72 km/h

        // Chassis thrust on straights up to ~250 km/h; corners use wheel torque.
        public const float ChassisThrustMaxSpeedMs = 69.5f;

        /// <summary>
        /// Above this speed (m/s), extra quadratic taper toward max. At 38 (~137 km/h) it
        /// made MOST of the ride feel heavy; only the final drama band (~275+ km/h) should
        /// be the earned grind toward the 330 cap.
        /// </summary>
        public const float TopSpeedBandStartMs = 76f; // ~274 km/h (legacy, absolute)

        /// <summary>
        /// Where thrust starts decaying, as a FRACTION of the car's own top speed. The old
        /// absolute 76 m/s made every cap above 274 km/h unreachable. 0.88 keeps the same
        /// "the last stretch is hard-won" character at any ceiling.
        /// </summary>
        /// 0.88 -> 0.95, 2026-08-11. Boaz: "raise the max speed to 300 km/h without turbo."
        /// It already WAS 300: he plays on Hard, and the device log says
        /// `[DIFFICULTY] Hard: top=300km/h`. The number was never the problem — the last
        /// stretch was simply unreachable. Decay began at 88% (264 km/h) and thrust fell
        /// QUADRATICALLY from there, so the final 36 km/h approached the cap asymptotically
        /// and, on a lap with sixteen corners, never arrived. Setting a ceiling nobody can
        /// touch is the same as not raising it.
        public const float TopSpeedBandStartFrac = 0.95f;

        // Cornering balance — works during steer, disabled when drifting.
        public const float LateralBalanceStrength = 6.5f;
        public const float YawBalanceStrength = 16f;
        public const float MaxLateralG = 0.42f;

        // Extra tire grip from speed (arcade planted feel).
        public const float SpeedGripBonus = 0.22f;
        public const float FrontGripSpeedBias = 1.08f;

        /// <summary>Max reverse speed as a fraction of forward cap (~75 km/h at 200 km/h cap).</summary>
        public const float ReverseSpeedFraction = 0.38f;
        public const float ReverseMotorScale = 0.62f;
        public const float ReverseEngageForwardSpeedMs = 1.8f;
    }
}
