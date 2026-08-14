using UnityEngine;

namespace RacingProject.VFX
{
    /// <summary>
    /// Stops any car-attached particle from curtaining the camera.
    ///
    /// ParticleSystemRenderer.maxParticleSize is a SCREEN-SPACE ceiling expressed as a
    /// fraction of viewport height, and Unity defaults it to 0.5 — a single puff drifting
    /// near the lens is allowed to cover half the frame. Emitting fewer particles does not
    /// help, because the problem is proximity rather than quantity: the closer a particle
    /// gets, the more of the screen it owns, right up to that ceiling.
    ///
    /// Boaz reported smoke blocking the road at low camera angles twice. The first fix
    /// clamped WheelSmokeVfx alone — but the car carries SIX independent particle systems
    /// (wheel smoke, wheel dust, exhaust, speed particles, tyre marks, elemental trails),
    /// and any one of them can blind the player. Hence one shared call rather than six
    /// scattered constants that will drift apart.
    /// </summary>
    public static class VfxScreenClamp
    {
        /// <summary>Ground-level effects: never more than ~12% of screen height.</summary>
        public const float Default = 0.12f;

        /// <summary>Deliberately full-screen effects (speed lines, screen overlays).</summary>
        public const float Overlay = 0.5f;

        public static void Apply(ParticleSystem ps, float max = Default)
        {
            if (ps == null) return;
            Apply(ps.GetComponent<ParticleSystemRenderer>(), max);
        }

        public static void Apply(ParticleSystemRenderer r, float max = Default)
        {
            if (r == null) return;
            r.maxParticleSize = max;
        }
    }
}
