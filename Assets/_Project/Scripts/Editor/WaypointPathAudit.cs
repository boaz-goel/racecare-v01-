using System.Text;
using RacingProject.Track;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// How many waypoint paths are in this scene, and where each one runs.
    ///
    /// Checking an assumption rather than testing a fourth theory. Twenty triangles of
    /// massif have survived three separate fixes — a corrected radius, a wider leg spacing,
    /// a geometric gate exemption — and reported at the SAME position each time, to the
    /// metre. A fault that ignores three different changes to the placement rule is
    /// probably not in the placement rule.
    ///
    /// The suspicion: MesaScatter validates with FindAnyObjectByType&lt;TrackPathWaypoints&gt;
    /// while the intrusion audit uses FindFirstObjectByType. If this scene holds more than
    /// one path — the main lap and the drift section are the obvious candidates — then the
    /// two tools are talking about different roads, placement is being checked against a
    /// road the rock is nowhere near, and no amount of margin will ever close it.
    /// </summary>
    public static class WaypointPathAudit
    {
        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/54 · Waypoint paths in scene", priority = 507)]
        public static void Run()
        {
            var all = Object.FindObjectsByType<TrackPathWaypoints>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            var sb = new StringBuilder($"\n[WP] {all.Length} TrackPathWaypoints in scene\n");
            foreach (var w in all)
            {
                if (w.Count == 0) { sb.AppendLine($"  {w.name,-28} EMPTY"); continue; }

                var min = w.GetCenter(0);
                var max = min;
                for (int i = 1; i < w.Count; i++)
                {
                    var p = w.GetCenter(i);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                sb.AppendLine($"  {w.name,-28} {w.Count,4} pts  x[{min.x,7:F0}..{max.x,7:F0}] " +
                              $"y[{min.y,6:F0}..{max.y,6:F0}] z[{min.z,7:F0}..{max.z,7:F0}]  " +
                              $"active={(w.gameObject.activeInHierarchy ? "yes" : "NO")}");
            }

            if (all.Length > 1)
                sb.AppendLine("\n  MORE THAN ONE PATH. Any tool using FindAnyObjectByType may be " +
                              "reading a different road than the one it is being judged against.");

            Debug.Log(sb.ToString());
        }
    }
}
