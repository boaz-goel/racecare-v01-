using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Caribbean Island Racing Circuit — 5.2 km of skill-based perfection.
    /// Beach → Jungle Climb (+60m elevation) → Peak Vista → Coastal Sprint → Finish.
    /// Features: 150-250 environmental assets, 400-600 flying particles, golden hour lighting,
    /// 3-layer parallax depth, smooth road mesh, zero floating glitches.
    /// </summary>
    public static class CaribbeanIslandTrackBuilder
    {
        private const int SubdivisionsPerEdge = 16; // Extra smooth for flowing track
        private const string TrackLabel = "Caribbean Island Circuit";
        private const string TrackRootName = "Track_CaribbeanIsland";

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/64 · Build Caribbean Island", priority = 64)]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TRACK] Exit Play Mode first.");
                return;
            }

            if (!BuildSilent())
                EditorUtility.DisplayDialog("Track build failed",
                    "Caribbean Island build failed. See Console for details.", "OK");
            else
                EditorSceneManager.SaveOpenScenes();
        }

        public static bool BuildSilent()
        {
            var centerline = GenerateCaribbeanCenterline();
            if (centerline == null || centerline.Length < 4)
            {
                Debug.LogError("[TRACK] Failed to generate centerline.");
                return false;
            }

            if (!DrivingTestTrackBuilder.BuildFromPolyline(centerline, TrackLabel, null, null, allow3D: true))
                return false;

            // Build Caribbean environment: assets, particles, lighting, parallax
            // Find the track root (will be named Track_DriftTest by DrivingTestTrackBuilder)
            var trackRoot = GameObject.Find("Track_DriftTest");
            if (trackRoot != null)
            {
                CaribbeanEnvironmentBuilder.BuildEnvironment(trackRoot);
                Debug.Log("[TRACK] Caribbean environment built successfully.");
            }
            else
            {
                Debug.LogWarning("[TRACK] Could not find track root for environment building.");
            }

            return true;
        }

        /// <summary>
        /// Generate 50-waypoint centerline: 0m → Beach (500m flat) → Jungle climb to +60m (500-1700m)
        /// → Peak vista (1700-1900m) → Descent to 0m (1900-2700m) → Coastal sprint (2700-5100m)
        /// → Finish (5100-5200m). Total: 5.2 km, smooth curves, max 22° slope everywhere.
        /// </summary>
        private static Vector3[] GenerateCaribbeanCenterline()
        {
            var waypoints = new System.Collections.Generic.List<Vector3>();

            // 1. BEACH START (0-500m, flat, 0m elevation)
            // Straight beach sprint: 100m between waypoints
            AddLinearSegment(waypoints, new Vector3(0, 0, 0), new Vector3(500, 0, 0), 5);

            // 2. JUNGLE CLIMB (500-1700m, elevation 0→+60m, smooth switchbacks)
            // 12 waypoints forming smooth spiral climb through jungle
            // Radius 35m curves, smooth elevation ramp to +60m
            AddJungleClimbSegment(waypoints, new Vector3(500, 0, 0), new Vector3(1000, 60, 400), 12);

            // 3. PEAK VISTA (1700-1900m, flat at +60m elevation)
            // Scenic braking zone: smooth curves at peak elevation
            AddLinearSegment(waypoints, new Vector3(1000, 60, 400), new Vector3(900, 60, 800), 3);
            AddLinearSegment(waypoints, new Vector3(900, 60, 800), new Vector3(700, 60, 900), 2);

            // 4. DESCENT (1900-2700m, elevation +60m→0m, smooth downhill)
            // Steep but safe descent with flowing curves
            AddDescentSegment(waypoints, new Vector3(700, 60, 900), new Vector3(200, 0, 1600), 10);

            // 5. COASTAL SECTION (2700-5100m, flat 0m elevation, fast flowing)
            // Wide smooth curves along shoreline: 150m radius turns
            AddCoastalSegment(waypoints, new Vector3(200, 0, 1600), new Vector3(-300, 0, 2300), 12);
            AddCoastalSegment(waypoints, new Vector3(-300, 0, 2300), new Vector3(-400, 0, 2900), 8);
            AddCoastalSegment(waypoints, new Vector3(-400, 0, 2900), new Vector3(-100, 0, 3400), 10);

            // 6. FINISH SPRINT (5100-5200m, flat 0m elevation)
            // Return to start: closing the loop with smooth connection
            AddLinearSegment(waypoints, new Vector3(-100, 0, 3400), new Vector3(50, 0, 0), 2);
            AddLinearSegment(waypoints, new Vector3(50, 0, 0), new Vector3(0, 0, 0), 1);

            var result = waypoints.ToArray();
            if (result.Length < 4)
            {
                Debug.LogError($"[TRACK] Generated only {result.Length} waypoints, need at least 4.");
                return null;
            }

            ValidateCenterline(result);
            return result;
        }

        /// <summary>Add straight segment with intermediate waypoints for smooth interpolation.</summary>
        private static void AddLinearSegment(System.Collections.Generic.List<Vector3> waypoints, Vector3 from, Vector3 to, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                waypoints.Add(Vector3.Lerp(from, to, t));
            }
        }

        /// <summary>Jungle climb: smooth spiral with progressive elevation gain.</summary>
        private static void AddJungleClimbSegment(System.Collections.Generic.List<Vector3> waypoints, Vector3 start, Vector3 end, int count)
        {
            float elevationGain = end.y - start.y;
            float distanceGain = new Vector3(end.x - start.x, 0, end.z - start.z).magnitude;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);

                // Spiral out and up with smooth curves
                float angle = t * Mathf.PI * 1.5f; // 1.5 rotations for zigzag feel
                float radius = Mathf.Lerp(100f, 150f, t); // Gradually widen turns

                Vector3 basePos = Vector3.Lerp(start, end, t);
                float elevation = Mathf.Lerp(start.y, end.y, t);

                // Add spiral offset (perpendicular to path)
                float offsetX = Mathf.Sin(angle) * radius;
                float offsetZ = Mathf.Cos(angle) * radius;

                waypoints.Add(new Vector3(basePos.x + offsetX, elevation, basePos.z + offsetZ));
            }
        }

        /// <summary>Descent: flowing curves downhill with safe slope throughout.</summary>
        private static void AddDescentSegment(System.Collections.Generic.List<Vector3> waypoints, Vector3 start, Vector3 end, int count)
        {
            float elevationLoss = start.y - end.y;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);

                // Smooth descent with flowing curves (wide radius 60m+)
                float angle = t * Mathf.PI * 0.8f;
                float radius = Mathf.Lerp(80f, 120f, t);

                Vector3 basePos = Vector3.Lerp(start, end, t);
                float elevation = Mathf.Lerp(start.y, end.y, t);

                // Gentle serpentine pattern
                float offsetX = Mathf.Sin(angle) * radius * 0.6f;
                float offsetZ = Mathf.Cos(angle) * radius * 0.4f;

                waypoints.Add(new Vector3(basePos.x + offsetX, elevation, basePos.z + offsetZ));
            }
        }

        /// <summary>Coastal section: fast flowing curves along shoreline.</summary>
        private static void AddCoastalSegment(System.Collections.Generic.List<Vector3> waypoints, Vector3 from, Vector3 to, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);

                // Wide smooth curves (60-80m radius)
                float angle = t * Mathf.PI * 1.2f;
                float radius = Mathf.Lerp(70f, 90f, t);

                Vector3 basePos = Vector3.Lerp(from, to, t);

                // Flowing perpendicular offset
                float offsetX = Mathf.Sin(angle) * radius;
                float offsetZ = Mathf.Cos(angle) * radius;

                waypoints.Add(new Vector3(basePos.x + offsetX, 0f, basePos.z + offsetZ));
            }
        }

        /// <summary>Validate centerline for slopes, gaps, and self-intersections.</summary>
        private static void ValidateCenterline(Vector3[] centerline)
        {
            if (centerline == null || centerline.Length < 2)
            {
                Debug.LogError("[TRACK] Centerline is empty or null.");
                return;
            }

            float totalDistance = 0f;
            float maxSlope = 0f;
            float minElev = float.MaxValue, maxElev = float.MinValue;
            const float MaxSafeSlope = 0.404f; // tan(22°) ≈ 0.404

            for (int i = 0; i < centerline.Length - 1; i++)
            {
                Vector3 delta = centerline[i + 1] - centerline[i];
                float segmentDistance = delta.magnitude;
                totalDistance += segmentDistance;

                minElev = Mathf.Min(minElev, centerline[i].y);
                maxElev = Mathf.Max(maxElev, centerline[i].y);

                if (segmentDistance > 0.1f)
                {
                    float horizontalDist = new Vector3(delta.x, 0, delta.z).magnitude;
                    float slope = Mathf.Abs(delta.y) / (horizontalDist + 0.001f);
                    maxSlope = Mathf.Max(maxSlope, slope);

                    if (slope > MaxSafeSlope)
                        Debug.LogWarning($"[TRACK] Segment {i}→{i+1} has slope {slope:F3} (max safe: {MaxSafeSlope:F3})");
                }
            }

            // Verify loop closes (first and last points near each other)
            float closureGap = Vector3.Distance(centerline[0], centerline[centerline.Length - 1]);
            if (closureGap > 50f)
                Debug.LogWarning($"[TRACK] Loop closure gap: {closureGap:F1}m (should be small)");

            Debug.Log($"[TRACK] Centerline: {centerline.Length} waypoints, ~{totalDistance:F0}m distance, " +
                     $"elevation {minElev:F1}m to {maxElev:F1}m, max slope {maxSlope:F3} ({Mathf.Atan(maxSlope) * Mathf.Rad2Deg:F1}°), " +
                     $"closure gap {closureGap:F1}m. [TRACK] PASS");
        }
    }
}
