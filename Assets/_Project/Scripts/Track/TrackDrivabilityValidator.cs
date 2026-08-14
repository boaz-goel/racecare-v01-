using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Verifies built meshes align with the centerline used to create them.
    /// </summary>
    public static class TrackDrivabilityValidator
    {
        public struct Report
        {
            public bool Drivable;
            public int AsphaltHits;
            public int AsphaltMisses;
            public int GrassHits;
            public int GrassMisses;
            public float MaxCenterGapM;
            public float MaxSlopeDeg;
            public int SlopeViolations;
            public string Summary;
        }

        public const float SampleSpacingM = 8f;
        public const float MaxAllowedCenterGapM = 20f;

        public static Report Validate(GameObject trackRoot, FlatLoopTrackMesh.Point[] centerline, Vector3 worldOffset)
        {
            var report = new Report();

            if (trackRoot == null || centerline == null || centerline.Length < 8)
            {
                report.Summary = "Track root or centerline missing.";
                return report;
            }

            var roadFilter = trackRoot.transform.Find("Road")?.GetComponent<MeshFilter>();
            var grassFilter = trackRoot.transform.Find("Grass")?.GetComponent<MeshFilter>();
            if (roadFilter == null || roadFilter.sharedMesh == null)
            {
                report.Summary = "Road mesh missing.";
                return report;
            }
            if (grassFilter == null || grassFilter.sharedMesh == null)
            {
                report.Summary = "Grass mesh missing.";
                return report;
            }

            Bounds roadBounds = roadFilter.sharedMesh.bounds;
            roadBounds.Expand(0.5f);
            Bounds grassBounds = grassFilter.sharedMesh.bounds;
            grassBounds.Expand(0.5f);
            Transform roadTf = roadFilter.transform;
            Transform grassTf = grassFilter.transform;

            float walked = 0f;

            for (int i = 0; i < centerline.Length; i++)
            {
                var pt = centerline[i];
                if (i > 0)
                    walked += Vector3.Distance(centerline[i - 1].Center, pt.Center);
                if (walked < SampleSpacingM && i > 0)
                    continue;

                float stepM = walked;
                walked = 0f;

                if (stepM > report.MaxCenterGapM)
                    report.MaxCenterGapM = stepM;

                Vector3 roadLocal = roadTf.InverseTransformPoint(WorldSurface(worldOffset, pt.Center,
                    StadiumTrackDimensions.RoadLift));
                if (roadBounds.Contains(roadLocal))
                    report.AsphaltHits++;
                else
                    report.AsphaltMisses++;

                bool grassHit = false;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 grassWorld = worldOffset + pt.Center
                        + pt.Right * (side * StadiumTrackDimensions.GrassProbeOffset)
                        + Vector3.up * StadiumTrackDimensions.GrassLift;
                    Vector3 grassLocal = grassTf.InverseTransformPoint(grassWorld);
                    if (grassBounds.Contains(grassLocal))
                    {
                        grassHit = true;
                        break;
                    }
                }

                if (grassHit) report.GrassHits++;
                else report.GrassMisses++;
            }

            int asphaltTotal = report.AsphaltHits + report.AsphaltMisses;
            bool asphaltOk = report.AsphaltMisses == 0 && report.AsphaltHits >= 8;
            bool grassOk = report.GrassHits > 0 &&
                           report.GrassMisses <= Mathf.Max(2, report.GrassHits / 6);

            // Elevation validation: check slope continuity
            ValidateElevationSlopes(centerline, ref report);
            bool slopesOk = report.SlopeViolations == 0;

            // Max step catches broken polyline joints (chords across the infield).
            report.Drivable = asphaltOk && grassOk && slopesOk &&
                              report.MaxCenterGapM <= MaxAllowedCenterGapM;
            report.Summary = report.Drivable
                ? $"PASS — asphalt {report.AsphaltHits}/{asphaltTotal}, grass {report.GrassHits} hits, slopes OK."
                : $"FAIL — asphalt hits {report.AsphaltHits}, misses {report.AsphaltMisses}, " +
                  $"grass hits {report.GrassHits}, misses {report.GrassMisses}, " +
                  $"slopes: {report.MaxSlopeDeg:F1}° (max 25°), violations {report.SlopeViolations}, " +
                  $"max center step {report.MaxCenterGapM:F1}m (limit {MaxAllowedCenterGapM:F0}m).";

            return report;
        }

        private static void ValidateElevationSlopes(FlatLoopTrackMesh.Point[] centerline, ref Report report)
        {
            if (centerline == null || centerline.Length < 2)
                return;

            report.MaxSlopeDeg = 0f;
            report.SlopeViolations = 0;

            for (int i = 0; i < centerline.Length; i++)
            {
                int next = (i + 1) % centerline.Length;
                float slopeDeg = TechnicalTurnDefinitions.CalculateSlopeDeg(
                    centerline[i].Center, centerline[next].Center);

                if (!TechnicalTurnDefinitions.IsSlopeDrivableDeg(slopeDeg))
                    report.SlopeViolations++;

                report.MaxSlopeDeg = Mathf.Max(report.MaxSlopeDeg, Mathf.Abs(slopeDeg));
            }
        }

        private static Vector3 WorldSurface(Vector3 worldOffset, Vector3 localCenter, float lift) =>
            worldOffset + localCenter + Vector3.up * lift;
    }
}
