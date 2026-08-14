namespace RacingProject.Vehicle
{
    /// <summary>
    /// Active driving preset — RC buggy, 200 km/h cap, progressive build in top speed band.
    /// Restore checkpoint: HandlingBaselineCheckpoint (~150 km/h).
    /// </summary>
    public static class RealisticControlBaseline
    {
        public const string TuningAssetName = "_Tuning_RealisticControl";

        public const float Mass = 1780f;
        public const float CenterOfMassY = -0.5f;
        public const float LinearDamping = 0.08f;
        public const float AngularDamping = 1.05f;

        // WILD RC-CAR RETUNE (Boaz, 2026-07-29): "massive RC car on [rough ground], far
        // stronger engine than it really needs, land heavily on jumpy suspensions." Old
        // 33000/4400 (ratio ≈0.57) was tuned for ONE clean settle bounce — good for a
        // realistic car, too tame for a toy-truck feel. More travel so compression reads
        // at a glance, spring up + damper down for a livelier, bouncier landing that
        // takes an extra beat to settle (ratio ≈0.46 — still stable, not floaty/wobbly).
        public const float WheelRadius = 0.42f;
        public const float SuspensionDistance = 0.58f; // was 0.44 — more travel, squash reads bigger
        public const float SuspensionTarget = 0.48f;
        public const float SuspensionSpring = 38000f; // was 33000
        public const float SuspensionDamper = 3500f;   // was 4400 — lower damping = extra bounce on landing
        public const float WheelMass = 20f;

        public const float MaxSteerAngle = 34f;
        public const float SteerResponse = 18f;
        public const float SteerAssist = 0f;
        public const float SteerInputExponent = 1f;
        public const float ThrottleResponse = 5.5f;
        public const float Downforce = 55f; // was 11 — far too weak; car floated at speed on fast tracks (Tropicana/beach). Scales with speed so low-speed feel is unchanged.
        public const float ArcadeDriveGain = 0.75f;

        // Grip pulled back from 1.48 (was tuned for a planted, realistic car) — a loose,
        // slidey RC-buggy tail is part of "wild," not a bug to tune out.
        public const float FrontGrip = 1.30f;
        public const float RearGrip = 1.28f;
        public const float SurfaceGripScale = 1.42f;

        public const float MaxSpeedMs = 83.33f; // 300 km/h — DifficultyTuning owns the real runtime cap now
        // "Far stronger engine than it really needs": was 26, now punches well past what
        // the top-speed cap requires — the car should feel like it wants to go faster
        // than the leash allows, snapping to pace instead of building to it.
        // 40 -> 52, 2026-08-13. Boaz, for the third time and with feeling: "I want the top
        // speed at 300 km/h."
        //
        // The cap has been 300 the whole time — the device log prints
        // `Hard: top=300km/h` — and the car still sat at 165. Raising a ceiling nobody can
        // touch is not raising anything, so this raises the engine that has to climb to it.
        //
        // Two things starve the last stretch. Thrust decays toward the cap (now linear from
        // 95%, was quadratic from 88%), and the surface multiplier scales the cap by the
        // MINIMUM across four wheels, so clipping a kerb costs top speed. Neither is fixed
        // by a bigger number alone, which is why the heartbeat now prints the live cap and
        // the surface multiplier: if the ceiling itself is reading below 300 on the road,
        // more power is the wrong fix and I want to see that rather than assume it.
        public const float AccelerationForce = 52f;
        public const float HighSpeedSteerReduction = 0.88f;
        public const float DriftGripMultiplier = 0.32f;
        public const float DriftMinSpeed = 6f;

        public const float KeyboardSteerCap = 0.95f;
        public const float KeyboardSteerBuildRate = 14f;
        public const float StickDeadzone = 0.14f;

        // Body motion exaggerated further to sell the wilder suspension/engine (ART_DIRECTION
        // 3.1: "if a real car leans 2°, ours leans 6°" — RC-toy energy, not realism).
        public const float BodyRollGain = 4.2f;   // was 3.2
        public const float BodyPitchGain = 3.4f;  // was 2.6
        public const float BodySecondaryAmplitude = 0.28f; // was 0.2
    }
}
