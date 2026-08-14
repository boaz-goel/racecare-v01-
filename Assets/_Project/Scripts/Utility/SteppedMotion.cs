using UnityEngine;

namespace RacingProject.Utility
{
    /// <summary>
    /// Stylized "stop-motion" time: quantizes continuous time into discrete steps
    /// (like animating on twos/threes) so secondary motion — driver bobble, gestures,
    /// flags, crowd — reads hand-made and choppy while PHYSICS stays perfectly smooth.
    /// Visual scripts sample SteppedMotion.Time instead of UnityEngine.Time.time.
    /// </summary>
    public static class SteppedMotion
    {
        /// <summary>Steps per second. 8-10 = classic stop-motion feel; 60 = off.</summary>
        public static float StepsPerSecond = 9f;

        /// <summary>Quantized wall-clock time for stylized animation sampling.</summary>
        public static float Time => Quantize(UnityEngine.Time.time);

        public static float Quantize(float t) =>
            StepsPerSecond <= 0f ? t : Mathf.Floor(t * StepsPerSecond) / StepsPerSecond;
    }
}
