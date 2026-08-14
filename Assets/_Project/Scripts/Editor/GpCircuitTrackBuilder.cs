using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// GP-style flat circuit (~2km): 600m main straight, hard braking into T1, a left kink
    /// (direction change), a 90° right, a proper chicane, then two wide fast sweepers home.
    /// Corners are polygon vertices rounded by arc fillets — every radius is explicit, and the
    /// minimum (36m) stays safely above the track's total lateral extent (~24.6m).
    /// F1-style widened runoff pockets sit exactly where control loss is expected.
    /// </summary>
    public static class GpCircuitTrackBuilder
    {
        // (vertex, fillet radius). Clockwise lap; start/finish lands on the main straight.
        private static readonly (Vector3 pos, float radius)[] Corners =
        {
            (new Vector3(0f, 0f, -320f), 50f),   // final corner onto the main straight
            (new Vector3(0f, 0f, 300f), 45f),    // T1 — heavy braking after 600m flat-out
            (new Vector3(190f, 0f, 250f), 60f),  // T2 — LEFT kink (direction change)
            (new Vector3(390f, 0f, 330f), 38f),  // T3 — 90° right
            (new Vector3(450f, 0f, 180f), 36f),  // T4 — chicane entry (right)
            (new Vector3(395f, 0f, 60f), 36f),   // T5 — chicane exit (left)
            (new Vector3(470f, 0f, -80f), 45f),  // T6 — medium right
            (new Vector3(380f, 0f, -260f), 70f), // T7 — wide sweeper
            (new Vector3(140f, 0f, -330f), 90f), // T8 — fast sweeper toward the line
        };

        // Runoff pockets (lap-fraction, side −1 = left of travel, extra width m).
        // Clockwise lap → most corners turn right → the outside is the LEFT side.
        private static readonly CleanStadiumTrackKit.RunoffZone[] RunoffZones =
        {
            new CleanStadiumTrackKit.RunoffZone(0.26f, 0.38f, -1, 14f), // T1 braking overshoot
            new CleanStadiumTrackKit.RunoffZone(0.53f, 0.67f, -1, 10f), // chicane outside L
            new CleanStadiumTrackKit.RunoffZone(0.53f, 0.67f, 1, 10f),  // chicane outside R
            new CleanStadiumTrackKit.RunoffZone(0.72f, 0.90f, -1, 12f), // sweeper exit drift-out
        };

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/33 · Build GP Circuit (Long)", priority = 148)]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TRACK] Exit Play Mode first.");
                return;
            }

            var polyline = ComposeFilletedLoop(Corners);
            // COSMETICS §7: the two fast home sweepers (T7→T8) become a ~45° banked bowl —
            // road angle changes, terrain doesn't; the section widens +35% with margins.
            var bankedZones = new (float, float, float, float)[]
            {
                (0.74f, 0.88f, 45f, 0.35f),
            };
            if (!DrivingTestTrackBuilder.BuildFromPolyline(polyline, "gp-circuit-v1", RunoffZones, bankedZones))
            {
                EditorUtility.DisplayDialog("GP circuit build failed",
                    "Drivability check failed. See Console for details.", "OK");
                return;
            }

            int guarded = 0;
            foreach (var vc in Object.FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
            {
                if (vc.GetComponent<VehicleStabilityGuarantee>() == null)
                    vc.gameObject.AddComponent<VehicleStabilityGuarantee>();
                guarded++;
            }
            Debug.Log($"[TRACK] GP circuit PASS — stability guarantee on {guarded} car(s).");
            EditorSceneManager.SaveOpenScenes();
        }

        /// <summary>
        /// Rounds each polygon vertex with a tangent arc fillet of the requested radius,
        /// clamping the radius when adjacent edges are too short. Straights stay perfectly
        /// straight; arcs are pre-sampled (~6°/step) so the mesh pipeline needs no smoothing.
        /// </summary>
        private static Vector3[] ComposeFilletedLoop((Vector3 pos, float radius)[] corners,
            float arcStepDeg = 6f)
        {
            int n = corners.Length;
            var pts = new List<Vector3>(n * 12);

            for (int i = 0; i < n; i++)
            {
                Vector3 prev = corners[(i - 1 + n) % n].pos;
                Vector3 cur = corners[i].pos;
                Vector3 next = corners[(i + 1) % n].pos;

                Vector3 inDir = (cur - prev).normalized;
                Vector3 outDir = (next - cur).normalized;
                float turnDeg = Vector3.SignedAngle(inDir, outDir, Vector3.up); // + = right turn
                float theta = Mathf.Abs(turnDeg) * Mathf.Deg2Rad;

                if (theta < 2f * Mathf.Deg2Rad)
                {
                    pts.Add(cur);
                    continue;
                }

                float r = corners[i].radius;
                float d = r * Mathf.Tan(theta * 0.5f);
                float maxD = 0.42f * Mathf.Min(Vector3.Distance(prev, cur), Vector3.Distance(cur, next));
                if (d > maxD)
                {
                    d = maxD;
                    r = d / Mathf.Tan(theta * 0.5f);
                    Debug.LogWarning($"[TRACK] GP corner {i}: radius clamped to {r:F0}m (edges too short).");
                }

                Vector3 arcStart = cur - inDir * d;
                Vector3 rightOfTravel = Vector3.Cross(Vector3.up, inDir);
                Vector3 center = arcStart + (turnDeg > 0f ? rightOfTravel : -rightOfTravel) * r;
                Vector3 startVec = arcStart - center;

                int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(turnDeg) / arcStepDeg));
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    pts.Add(center + Quaternion.AngleAxis(turnDeg * t, Vector3.up) * startVec);
                }
            }

            // Densify long straights: BuildPoints only subdivides each edge 8×, and the
            // drivability validator (and fence spacing) need centerline steps well under 20m.
            var dense = new List<Vector3>(pts.Count * 2);
            const float maxEdge = 16f; // → ≤2m point spacing after the 8× subdivision
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i];
                Vector3 b = pts[i + 1];
                dense.Add(a);
                float len = Vector3.Distance(a, b);
                int extra = Mathf.FloorToInt(len / maxEdge);
                for (int k = 1; k <= extra; k++)
                    dense.Add(Vector3.Lerp(a, b, k / (float)(extra + 1)));
            }
            // ---- ELEVATION: gentle rolling hills baked into the centerline. Integer sine
            // frequencies over the lap close the loop seamlessly; amplitudes keep the max
            // grade ~4-5% so physics and the flat-projected fences stay happy. Zero extra
            // assets — the whole topography costs a few floats.
            float total = 0f;
            var cum = new float[dense.Count];
            for (int i = 1; i < dense.Count; i++)
            {
                total += Vector3.Distance(dense[i - 1], dense[i]);
                cum[i] = total;
            }
            for (int i = 0; i < dense.Count; i++)
            {
                float f = cum[i] / Mathf.Max(1f, total);
                // Three layers: big rollers + mid hills + SHORT CRESTS (freq 7). The crests
                // are the skill element — at 300 km/h they unload the suspension for a beat
                // and the car goes light; lift or a twitch of steering there costs control.
                // Worst combined grade ~8% — steep enough to feel, safe for the physics.
                float y = 5.2f * Mathf.Sin(f * Mathf.PI * 2f * 2f) +
                          2.6f * Mathf.Sin(f * Mathf.PI * 2f * 3f + 1.3f) +
                          1.1f * Mathf.Sin(f * Mathf.PI * 2f * 7f + 2.6f);
                var p = dense[i];
                p.y = y;
                dense[i] = p;
            }
            dense[dense.Count - 1] = dense[0]; // keep the closure exact

            return dense.ToArray();
        }
    }
}
