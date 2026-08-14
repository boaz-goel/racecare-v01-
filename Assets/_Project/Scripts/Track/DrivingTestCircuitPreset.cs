using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Driving-feel test loop. Default = clean FLAT stadium oval (reliable mesh + spawn).
    /// Complexity (slalom, hills) added later only after the flat loop drives well.
    /// </summary>
    public static class DrivingTestCircuitPreset
    {
        public const float RoadHalfWidthM = 20f;

        /// <summary>Clean flat oval — guaranteed valid, no folds, car always grounded.</summary>
        public static Vector3[] BuildPolyline() =>
            BuildStadium(140f, 200f, 55f, 0f);

        public static Vector3[] BuildStadium(float halfWidth, float halfLength, float cornerRadius, float baseY) =>
            PlanarTrackLoop.BuildRoundedStadium(
                halfWidth, halfLength, cornerRadius,
                pointsPerCorner: 22,
                pointsPerStraight: 40,
                baseY: baseY);

        public static Vector3[] BuildGuaranteedFallback() =>
            PlanarTrackLoop.BuildRoundedStadium(
                halfWidth: 100f, halfLength: 150f, cornerRadius: 45f,
                pointsPerCorner: 18, pointsPerStraight: 28, baseY: 0f);

        public static PlanarTrackLoop.LoopValidation Validate(Vector3[] loop) =>
            PlanarTrackLoop.Validate(loop, RoadHalfWidthM);

        /// <summary>Pick first layout that passes validation; fallback always returned.</summary>
        public static Vector3[] ResolveBuildPolyline(out PlanarTrackLoop.LoopValidation validation, out string label)
        {
            var main = BuildPolyline();
            validation = Validate(main);
            if (validation.Ok)
            {
                label = "flat-oval";
                return main;
            }

            var fallback = BuildGuaranteedFallback();
            validation = Validate(fallback);
            label = "flat-oval-fallback";
            return fallback;
        }

        public static Vector3[] ResolveStadiumPolyline(float halfWidth, float halfLength, float cornerRadius,
            float baseY, out PlanarTrackLoop.LoopValidation validation, out string label)
        {
            var loop = BuildStadium(halfWidth, halfLength, cornerRadius, baseY);
            validation = Validate(loop);
            if (validation.Ok)
            {
                label = "stadium-custom";
                return loop;
            }

            var fallback = BuildGuaranteedFallback();
            validation = Validate(fallback);
            label = "stadium-fallback";
            Debug.LogWarning(
                $"[TRACK] Custom stadium invalid (clearance {validation.MinClearanceM:F1}m, " +
                $"crossings {validation.SelfIntersections}) — using smaller fallback oval.");
            return fallback;
        }
    }
}
