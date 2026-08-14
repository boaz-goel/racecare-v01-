using UnityEngine;

namespace RacingProject.CameraRig
{
    /// <summary>
    /// Speed → camera feel: tunnel (lower/closer), drone lag, FOV, motion blur.
    /// </summary>
    public static class SpeedFeel
    {
        public const float ReferenceMaxSpeedMs = 91.67f; // 330 km/h
        // The DRAMA ZONE: cars cap at 330 km/h, and the radial speed lines belong
        // exclusively to the final 300-330 push — reaching them is the event.
        public const float SpeedLineStartKmh = 300f;
        public const float SpeedLineFullKmh = 330f;

        /// <summary>Idle chase rig — elevated rear (default preset).</summary>
        public static readonly Vector3 IdleCameraOffset = new Vector3(0f, 6.9f, -11.8f);
        public const float IdleLookAhead = 10f;
        public const float SpeedLookAheadBonus = 12f;
        public const float CornerLookAheadBonus = 8f;

        /// <summary>
        /// Sense of speed from ABSOLUTE speed, against a fixed reference — not against the
        /// car's own top speed.
        ///
        /// THE BUG THIS EXISTS TO FIX (Boaz 2026-08-06: "200 should be fast but feels slow,
        /// and the speed feels the same at every difficulty"). Every effect used to divide by
        /// the CAR'S maxSpeed, so 200 km/h on Easy and 300 km/h on Hard both evaluated to
        /// 1.0 and produced an identical camera. The sense-of-speed system silently cancelled
        /// out every speed increase anyone made — raising the limit could not feel faster,
        /// by construction.
        ///
        /// Keyed to a fixed reference, 300 km/h is simply more than 200 km/h, and always
        /// looks it.
        /// </summary>
        public static float EvaluateAbsolute01(float speedMs) =>
            Evaluate01(speedMs, ReferenceMaxSpeedMs);

        public static float Evaluate01(float speedMs, float maxSpeedMs)
        {
            float cap = Mathf.Max(1f, maxSpeedMs > 0f ? maxSpeedMs : ReferenceMaxSpeedMs);
            float t = Mathf.Clamp01(speedMs / cap);
            return t * t * (3f - 2f * t);
        }

        // --- Tunnel: camera drops and creeps toward car (stronger at high speed) ---
        public static float CameraTunnelDrop(float speed01) =>
            Mathf.Lerp(0f, 4.1f, Mathf.Pow(speed01, 0.52f));

        public static float CameraTunnelClose(float speed01) =>
            Mathf.Lerp(0f, 8.6f, Mathf.Pow(speed01, 0.48f));

        public static float MinHorizontalDistance(float speed01) =>
            Mathf.Lerp(10.5f, 6.8f, Mathf.Pow(speed01, 0.42f));

        // --- Drone chase: stay readable at speed ---
        public static float FollowResponsiveness(float speed01) =>
            Mathf.Lerp(1f, 0.55f, Mathf.Pow(speed01, 1.1f));

        public static float RotationResponsiveness(float speed01) =>
            Mathf.Lerp(1f, 0.52f, Mathf.Pow(speed01, 1.05f));

        public static float VelocityTrailMeters(float speed01) =>
            Mathf.Lerp(0f, 0.5f, Mathf.Pow(speed01, 1.1f));

        // Micro-shakes: tiny high-frequency jitter that BUILDS with speed — the "everything
        // is vibrating" excitement channel. Starts earlier and ends stronger than before.
        public static float DroneShakeAmplitude(float speed01) =>
            Mathf.Lerp(0f, 0.028f, Mathf.Pow(speed01, 1.1f));

        public static float DroneShakeFrequency(float speed01) =>
            Mathf.Lerp(0.9f, 3.6f, speed01);

        // --- Visual speed ---
        // SPEED-ADAPTIVE LENS (Boaz): cruising must look almost NORMAL so that high
        // speed looks INSANE — the drama lives in the contrast. Exponent 0.45 spent
        // most of the FOV budget by mid-speed; 1.5 keeps the lens calm below ~60%
        // of max and then stretches the perspective hard into the top band.
        // RESTORED + STRENGTHENED (Boaz, 2026-07-09): the earlier cut to 14/0.22 was
        // correct AT THE TIME because top speed was mistakenly capped to 187 km/h, so
        // speed01 sat near 1 constantly and these maxed out on ordinary driving. Top
        // speed is back to its true 300 km/h reference, so these curves only approach
        // full strength near genuine top speed again — restoring (and going a little
        // beyond) the original strength is correct, not a repeat of that mistake.
        public static float FovBoost(float speed01) =>
            Mathf.Lerp(0f, 38f, Mathf.Pow(speed01, 1.5f));

        public static float VignetteIntensity(float speed01) =>
            Mathf.Lerp(0.02f, 0.12f, Mathf.Pow(speed01, 1.6f));

        // --- ENERGY BURST lens layer (added on top of the speed layer, scaled by
        // EnergyBattery.Burst01): the strongest look in the game — full tunnel
        // vision, extra perspective stretch, edge smear. NITRO caps at 450 km/h and
        // must feel like a different tier of speed, not just "a bit more of the same".
        // Boaz: "turbo camera goes too far from the car — decrease by 75% in all
        // views". The burst FOV widening IS the perceived distance; 20° shrank the
        // car to a speck. 5° keeps the nitro kick with the car readable.
        // Build 011 (Boaz): "in turbo keep the car-camera distance the SAME as a
        // normal drive" — zero lens widening on burst. The nitro feel comes from
        // warp/vignette/chromatic/blur below, not from pushing the car away.
        public const float EnergyBurstFovBonus = 0f;
        public const float EnergyBurstLensWarp = 0.34f;
        public const float EnergyBurstVignette = 0.22f;
        public const float EnergyBurstChromatic = 0.42f;
        public const float EnergyBurstBlurBonus = 0.25f;

        /// <summary>
        /// Two-stage tunnel: a moderate build from half speed, then an EXAGGERATED surge in
        /// the 270-300 km/h drama zone (90%+ of max) where everything goes over the top.
        /// </summary>
        public static float LensWarp(float speed01)
        {
            float build = Mathf.Clamp01((speed01 - 0.5f) / 0.5f);
            float drama = Mathf.Clamp01((speed01 - 0.9f) / 0.1f);
            return build * build * 0.3f + drama * drama * 0.55f; // restored + slightly stronger
        }

        /// <summary>
        /// The EXCITEMENT curve (0..1): silent through cruising, wakes at ~55% of max and
        /// surges to full inside the drama band. Drives the heartbeat and any thrill FX.
        /// </summary>
        public static float Excitement01(float speed01)
        {
            float t = Mathf.InverseLerp(0.55f, 0.97f, speed01);
            return t * t * (3f - 2f * t);
        }

        public static float SpeedLineAlpha(float speed01) =>
            SpeedLineAlphaFromKmh(speed01 * ReferenceMaxSpeedMs * 3.6f);

        /// <summary>Radial speed streaks — only between 250 and 300 km/h, intensifying toward cap.</summary>
        public static float SpeedLineAlphaFromKmh(float kmh)
        {
            if (kmh < SpeedLineStartKmh) return 0f;
            float t = Mathf.Clamp01((kmh - SpeedLineStartKmh) / (SpeedLineFullKmh - SpeedLineStartKmh));
            return t * t * (3f - 2f * t);
        }
    }
}
