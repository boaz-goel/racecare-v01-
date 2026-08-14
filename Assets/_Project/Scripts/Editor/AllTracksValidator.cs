using UnityEditor;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// THE REGRESSION SWEEP (Boaz: "go over all the tracks, make sure nothing is
    /// buggy, apply the rules to all of them together"). One click rebuilds every
    /// track and runs automated checks on each:
    ///   • drivability gate (the builder's own PASS)
    ///   • road continuity — waypoint gaps and grades within sane limits
    ///   • road presence — a collidable, profiled surface under every waypoint
    ///   • line clearance — no stray collider parked on the racing line
    /// Builds Tropicana LAST so the saved scene (what ships in the APK) is the
    /// flagship. Full report in the console, one PASS/FAIL line per track.
    /// </summary>
    public static class AllTracksValidator
    {
        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/54 · Validate ALL Tracks (Regression)", priority = 504)]
        public static void ValidateAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[VALIDATE] Exit Play Mode first.");
                return;
            }

            int passed = 0, failed = 0;
            var summary = new System.Text.StringBuilder("[VALIDATE] ===== ALL-TRACKS REPORT =====\n");

            // Tropicana LAST — the APK ships whatever is saved at the end.
            // Build-010 tracks (60-63) are in the sweep too, so they get the same
            // road-presence + line-clearance regression checks Aphrodite enjoys.
            (string name, System.Action build)[] tracks =
            {
                ("HADES", MythTrackBuilders.BuildHades),
                ("APHRODITE", MythTrackBuilders.BuildAphrodite),
                ("ZEUS", MythTrackBuilders.BuildZeus),
                ("MOUNTAIN PASS", TrackMountainPass.Build),
                ("CITY CIRCUIT", TrackCityCircuit.Build),
                ("CANYON RALLY", TrackCanyonRally.Build),
                ("TROPICAL SPRINT", TrackTropicalSprint.Build),
                ("TROPICANA", TropicanaDownhillBuilder.Build),
            };

            foreach (var t in tracks)
            {
                t.build();
                var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
                if (root == null)
                {
                    summary.AppendLine($"  {t.name}: FAIL — build produced no track (drivability gate?)");
                    failed++;
                    continue;
                }
                string verdict = CheckTrack(root, out bool ok);
                summary.AppendLine($"  {t.name}: {(ok ? "PASS" : "FAIL")} — {verdict}");
                if (ok) passed++; else failed++;
            }

            // the ship scene must be COMPLETE: the sweep previously saved Tropicana
            // without respawning the bot grid — APK-003 shipped a lonely race (Boaz:
            // "I don't have the bots"). Grid + save is now part of the sweep itself.
            BotGridBuilder.Spawn();
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            summary.AppendLine($"[VALIDATE] ===== {passed} PASS / {failed} FAIL — scene saved on TROPICANA + bot grid =====");
            if (failed == 0) Debug.Log(summary.ToString());
            else Debug.LogError(summary.ToString());
        }

        private static string CheckTrack(GameObject root, out bool ok)
        {
            var wp = root.GetComponent<TrackPathWaypoints>();
            if (wp == null || wp.Count < 8)
            {
                ok = false;
                return "no waypoints";
            }

            int n = wp.Count;
            float maxGap = 0f, maxGrade = 0f;
            int roadMissing = 0, lineBlockers = 0;

            for (int i = 0; i < n; i++)
            {
                Vector3 a = wp.GetCenter(i);
                Vector3 b = wp.GetCenter((i + 1) % n);

                float horiz = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                maxGap = Mathf.Max(maxGap, Vector3.Distance(a, b));
                if (horiz > 1f)
                    maxGrade = Mathf.Max(maxGrade, Mathf.Abs(b.y - a.y) / horiz);

                // a drivable, PROFILED surface must exist under every waypoint
                bool road = false;
                if (Physics.Raycast(a + Vector3.up * 3f, Vector3.down, out var hit, 12f,
                        ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.TryGetComponent(out TrackSurfaceProfile prof) &&
                    prof.Kind != TrackSurfaceProfile.SurfaceKind.Barrier)
                    road = true;
                if (!road) roadMissing++;

                // nothing solid may sit ON the racing line at chassis height
                foreach (var col in Physics.OverlapSphere(a + Vector3.up * 1.2f, 4.2f,
                             ~0, QueryTriggerInteraction.Ignore))
                {
                    if (col.TryGetComponent(out TrackSurfaceProfile p) &&
                        p.Kind != TrackSurfaceProfile.SurfaceKind.Barrier)
                        continue; // road/kerb/grass — fine
                    lineBlockers++;
                    break; // one blocker per waypoint is enough to flag
                }
            }

            ok = maxGap < 60f && maxGrade < 0.32f && roadMissing == 0 && lineBlockers == 0;
            return $"wp {n} · maxGap {maxGap:F0}m · maxGrade {maxGrade:P0} · " +
                   $"roadMissing {roadMissing} · lineBlockers {lineBlockers}";
        }
    }
}
