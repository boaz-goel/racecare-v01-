using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Technical turn definitions for racing circuits.
    /// Defines turn types, difficulty levels, and skill requirements.
    /// Used by track builders to create challenging, skill-demanding sections.
    /// </summary>
    public static class TechnicalTurnDefinitions
    {
        /// <summary>Turn type classification for skill progression.</summary>
        public enum TurnType
        {
            Straight,         // No turn - straightaway
            GentleCurve,      // Mild curve (R > 100m), no braking needed
            StandardTurn,     // Normal race turn (R = 60-100m), smooth line required
            Chicane,          // Left-right-left rapid turns, precision + rhythm
            SweepingTurn,     // High-speed turn (R > 80m), smooth flow, drift-friendly
            Hairpin,          // 180° sharp turn (R = 20-40m), requires braking + acceleration
            SCurve,           // Smooth serpentine (two linked curves), flowing line required
            Switchback,       // Hairpin + elevation change, combines climbing + turning
            Complex,          // Multi-turn sequence (3+ turns), demands smooth inputs
        }

        /// <summary>Difficulty classification based on skill required.</summary>
        public enum Difficulty
        {
            WarmUp,           // Easy - learning the line
            Intermediate,     // Moderate - requires clean line
            Advanced,         // Hard - tight corners, high speed
            Expert,           // Very hard - combines multiple challenges
        }

        /// <summary>Defines a technical turn section on the track.</summary>
        public struct TechnicalTurnZone
        {
            /// <summary>Start position (0-1 fraction of lap distance).</summary>
            public float StartFrac;
            /// <summary>End position (0-1 fraction of lap distance).</summary>
            public float EndFrac;
            /// <summary>Type of turn sequence.</summary>
            public TurnType Type;
            /// <summary>Difficulty level.</summary>
            public Difficulty Difficulty;
            /// <summary>Turn radius in meters (if applicable).</summary>
            public float RadiusM;
            /// <summary>Elevation change over this section (meters, can be negative).</summary>
            public float ElevationChangeM;
            /// <summary>Suggested reference speed (m/s) for clean line.</summary>
            public float ReferenceSpeedMs;
            /// <summary>Label for debugging/UI.</summary>
            public string Label;
            /// <summary>Banking angle if banked (degrees).</summary>
            public float BankingDeg;
        }

        /// <summary>Pre-defined turn specifications by type.</summary>
        public static class Specs
        {
            public const float ChicaneRadiusM = 40f;
            public const float ChicaneSpacingM = 35f;
            public const float HairpinRadiusM = 25f;
            public const float SCurveRadiusM = 50f;
            public const float SweepingTurnRadiusM = 90f;
            public const float StandardTurnRadiusM = 70f;
            public const float StraightMinLengthM = 100f;

            public const float MaxAllowedSlopeRad = 0.436332f; // ~25 degrees
            public const float MaxAllowedSlopeDeg = 25f;

            /// <summary>Get reference speed for a given radius (based on lateral grip).</summary>
            public static float SpeedForRadius(float radiusM, float lateralGripG = 0.9f)
            {
                if (radiusM < 1f) return 0f;
                float aLat = 9.81f * Mathf.Max(0.5f, lateralGripG);
                return Mathf.Sqrt(aLat * radiusM);
            }

            /// <summary>Get difficulty based on radius and speed.</summary>
            public static Difficulty DifficultForRadius(float radiusM)
            {
                if (radiusM > 100f) return Difficulty.WarmUp;
                if (radiusM > 70f) return Difficulty.Intermediate;
                if (radiusM > 35f) return Difficulty.Advanced;
                return Difficulty.Expert;
            }

            /// <summary>Validate a turn specification.</summary>
            public static bool ValidateTurn(TechnicalTurnZone zone, out string error)
            {
                error = "";
                if (zone.StartFrac < 0 || zone.StartFrac > 1f)
                {
                    error = "StartFrac must be 0-1";
                    return false;
                }
                if (zone.EndFrac <= zone.StartFrac || zone.EndFrac > 1f)
                {
                    error = "EndFrac must be > StartFrac and <= 1";
                    return false;
                }
                if (zone.RadiusM < 10f && zone.Type != TurnType.Straight)
                {
                    error = $"Radius {zone.RadiusM}m is too tight (min 10m)";
                    return false;
                }
                if (Mathf.Abs(zone.ElevationChangeM) > 200f)
                {
                    error = "Elevation change exceeds 200m limit";
                    return false;
                }
                if (zone.ReferenceSpeedMs < 0)
                {
                    error = "ReferenceSpeed cannot be negative";
                    return false;
                }
                return true;
            }
        }

        /// <summary>
        /// Analyze a section of track and recommend turn type.
        /// Based on radius and curvature in samples.
        /// </summary>
        public static TurnType AnalyzeTurn(SkillCircuitSpline.Sample[] samples, int startIdx, int endIdx)
        {
            if (samples == null || startIdx < 0 || endIdx >= samples.Length || startIdx >= endIdx)
                return TurnType.Straight;

            float avgRadius = 0f;
            int count = 0;
            for (int i = startIdx; i <= endIdx && i < samples.Length; i++)
            {
                avgRadius += samples[i].Radius;
                count++;
            }
            avgRadius = count > 0 ? avgRadius / count : 9999f;

            // Classify by radius
            if (avgRadius > 9000f) return TurnType.Straight;
            if (avgRadius > 100f) return TurnType.GentleCurve;
            if (avgRadius > 80f) return TurnType.SweepingTurn;
            if (avgRadius > 60f) return TurnType.StandardTurn;
            if (avgRadius > 40f) return TurnType.Chicane;
            if (avgRadius > 30f) return TurnType.SCurve;
            return TurnType.Hairpin;
        }

        /// <summary>Estimate maximum safe speed through a turn based on radius.</summary>
        public static float MaxSafeSpeed(float radiusM, float lateralGripG = 0.9f)
        {
            return Specs.SpeedForRadius(radiusM, lateralGripG);
        }

        /// <summary>Check if a slope is drivable (less than max allowed).</summary>
        public static bool IsSlopeDrivable(float slopeRadians)
        {
            return Mathf.Abs(slopeRadians) <= Specs.MaxAllowedSlopeRad;
        }

        /// <summary>Check if a slope is drivable (degrees version).</summary>
        public static bool IsSlopeDrivableDeg(float slopeDegrees)
        {
            return Mathf.Abs(slopeDegrees) <= Specs.MaxAllowedSlopeDeg;
        }

        /// <summary>Calculate slope between two points.</summary>
        public static float CalculateSlope(Vector3 from, Vector3 to)
        {
            float horizontalDist = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            if (horizontalDist < 0.01f) return 0f;
            float verticalDist = to.y - from.y;
            return Mathf.Atan(verticalDist / horizontalDist);
        }

        /// <summary>Calculate slope in degrees.</summary>
        public static float CalculateSlopeDeg(Vector3 from, Vector3 to)
        {
            return CalculateSlope(from, to) * Mathf.Rad2Deg;
        }
    }
}
