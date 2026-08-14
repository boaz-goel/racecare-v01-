using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE RPM MODEL — the missing half of every engine sound this project has tried.
    ///
    /// v5 (3-clip crossfade) and v6 (single-clip dimmer) both failed for the SAME reason,
    /// and it was never the clips: both drove the sound from a MONOTONIC rev value
    /// (`throttle * k + speed * k`). That value only ever climbs, so the engine only ever
    /// glides — one long swept tone from start line to finish. A real engine's RPM is a
    /// SAWTOOTH: it climbs to the redline, DROPS on the shift, and climbs again. That
    /// repeated climb-and-drop is what an ear reads as "a car accelerating" instead of
    /// "a tone being swept", and it is why the current engine reads as artificial no
    /// matter which sample is loaded.
    ///
    /// AUDIO_DIRECTION §3 asks for exactly this ("slight cam step bump at 60% — fake
    /// gear-shift moment ... so acceleration has audible stages"). Nothing ever built it.
    ///
    /// This is a pure model — speed in, (gear, rpm01, shift) out. No audio, no physics, no
    /// allocation. DashboardHud reads the same instance, so the gear on the dial and the
    /// gear you HEAR finally agree; they were computed from two unrelated formulas before
    /// (the HUD's own `FloorToInt(t01 * 6) + 1`, which the audio knew nothing about).
    /// </summary>
    public sealed class EngineRpmModel
    {
        public const int GearCount = 6;

        /// <summary>Upshift points as a fraction of top speed. Bands widen with gear —
        /// low gears are short and busy, which is where the shifts are audible and fun.</summary>
        private static readonly float[] Upshift = { 0.13f, 0.27f, 0.43f, 0.60f, 0.79f };

        private const float Idle01       = 0.10f;  // rpm01 at a standstill
        private const float AfterShift01 = 0.55f;  // where the needle lands after an upshift
        private const float ShiftTime    = 0.16f;  // torque cut length — the audible "event"
        private const float DownHyst     = 0.025f; // stops gear hunting on a boundary
        private const float CoastSag     = 0.74f;  // rpm multiplier with the throttle fully off

        /// <summary>0-based gear index.</summary>
        public int Gear { get; private set; }
        /// <summary>1-based, for the HUD.</summary>
        public int GearDisplay => Gear + 1;
        /// <summary>Normalized revs, idle → redline. THE value the engine sound is built from.</summary>
        public float Rpm01 { get; private set; } = Idle01;
        /// <summary>1 at the instant of an upshift, decaying to 0 across the torque cut.</summary>
        public float ShiftCut01 => _shiftT > 0f ? Mathf.Clamp01(_shiftT / ShiftTime) : 0f;
        /// <summary>True on the single frame an upshift begins — fire the shift click here.</summary>
        public bool ShiftedThisFrame { get; private set; }

        private float _shiftT;
        private float _rpm = Idle01;

        public void Reset()
        {
            Gear = 0;
            _shiftT = 0f;
            _rpm = Idle01;
            Rpm01 = Idle01;
            ShiftedThisFrame = false;
        }

        /// <param name="speed01">Current speed / top speed, 0..1.</param>
        /// <param name="throttle01">Absolute throttle, 0..1.</param>
        public void Tick(float speed01, float throttle01, float dt)
        {
            speed01 = Mathf.Clamp01(speed01);
            throttle01 = Mathf.Clamp01(throttle01);

            // ── gear selection, with hysteresis on the way down ──
            int g = Gear;
            while (g < GearCount - 1 && speed01 > Upshift[g]) g++;
            while (g > 0 && speed01 < Upshift[g - 1] - DownHyst) g--;

            ShiftedThisFrame = g > Gear;
            if (ShiftedThisFrame) _shiftT = ShiftTime;
            Gear = g;

            // ── where the revs WANT to be, given the speed inside this gear's band ──
            float lo = Gear == 0 ? 0f : Upshift[Gear - 1];
            float hi = Gear == GearCount - 1 ? 1f : Upshift[Gear];
            float within = hi > lo ? Mathf.Clamp01((speed01 - lo) / (hi - lo)) : 0f;
            float target = Mathf.Lerp(Gear == 0 ? Idle01 : AfterShift01, 1f, within);

            // Lifting off drops the revs. This is the cheapest "alive" cue there is, and
            // the old monotonic rev could not produce it at all — it read the throttle as
            // a term that only ever ADDED.
            target = Mathf.Max(Idle01, target * Mathf.Lerp(CoastSag, 1f, throttle01));

            // Fast up (the engine picks up the moment it is loaded), slower down (inertia).
            // During the shift cut the needle falls faster still — that drop IS the shift.
            float rate;
            if (_shiftT > 0f) { _shiftT -= dt; rate = 6f; }
            else rate = target > _rpm ? 4.5f : 2.6f;

            _rpm = Mathf.Clamp(Mathf.MoveTowards(_rpm, target, dt * rate), Idle01, 1f);
            Rpm01 = _rpm;
        }
    }
}
