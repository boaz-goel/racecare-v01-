using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Speed → max steer angle. Faster = tighter cap; sharp corners require braking.
    /// Formula: fraction = 1 / (1 + (kmh/ref)^exp), clamped to a floor at top speed.
    /// </summary>
    public static class SpeedSteerLimiter
    {
        // Retuned for excitement: full authority holds longer, the falloff lands later, and
        // the floors are higher — the car stays flexible at speed instead of turning into a
        // train, while sharp corners still demand braking or drift.
        public const float FullSteerBelowKmh = 18f;
        public const float ReferenceKmh = 98f;
        public const float FalloffExponent = 2.2f;
        public const float MinFractionAtTopSpeed = 0.09f;

        public const float YawRateFullKmh = 18f;
        public const float YawRateRefKmh = 115f;
        public const float MaxYawRateLowSpeedDeg = 95f;
        public const float MaxYawRateFloorDeg = 26f;

        /// <summary>Max front-wheel angle (degrees) at full steer input for this speed.</summary>
        public static float MaxSteerDegrees(float speedKmh, float fullSteerAngle, float reductionWeight)
        {
            if (speedKmh <= FullSteerBelowKmh) return fullSteerAngle;

            float ratio = speedKmh / ReferenceKmh;
            float frac = 1f / (1f + Mathf.Pow(ratio, FalloffExponent));

            float floor = Mathf.Lerp(0.17f, MinFractionAtTopSpeed, Mathf.Clamp01(reductionWeight));
            frac = Mathf.Max(frac, floor);

            return fullSteerAngle * frac;
        }

        /// <summary>Hard cap on yaw velocity — backup so physics cannot out-turn the speed limit.</summary>
        public static float MaxYawRateDeg(float speedKmh)
        {
            if (speedKmh <= YawRateFullKmh) return MaxYawRateLowSpeedDeg;

            float ratio = speedKmh / YawRateRefKmh;
            float cap = MaxYawRateLowSpeedDeg / (1f + ratio * ratio);
            return Mathf.Max(MaxYawRateFloorDeg, cap);
        }
    }
}
