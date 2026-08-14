using UnityEditor;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Deletes any scenery whose footprint reaches the ROAD (Boaz: an enlarged hill
    /// touched the road and swallowed it). Checks every top-level Scenery_* object's
    /// renderer bounds against the racing line; anything whose horizontal footprint
    /// circle crosses the road band is destroyed and logged by name.
    /// </summary>
    public static class RoadIntrusionSweep
    {
        // road half (14) + kerb (3.2) + a small margin
        private const float RoadBand = 19f;
        // deliberately near-road story/gameplay objects that must survive
        private static readonly string[] Whitelist =
        {
            "Scenery_Sea", "Scenery_MythGates", "Scenery_Story", "Scenery_FinishArch",
            "Scenery_RqStartArch", // deliberately ON the road — it IS the start line
            "Scenery_RqCloud"      // 95m+ overhead; the sweep only checks flat X/Z distance
        };

        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/53 · Sweep Road Intrusions", priority = 503)]
        public static void SweepFromMenu()
        {
            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root == null) { Debug.LogWarning("[SWEEP] no track root."); return; }
            int n = Sweep(root.transform);
            Debug.Log($"[SWEEP] removed {n} object(s) intruding on the road. Save the scene (Ctrl+S).");
        }

        public static int Sweep(Transform root)
        {
            var path = root.GetComponent<TrackPathWaypoints>();
            if (path == null || path.Count < 2) return 0;

            var doomed = new System.Collections.Generic.List<GameObject>();
            foreach (Transform c in root)
            {
                if (!c.name.StartsWith("Scenery_")) continue;
                bool white = false;
                foreach (var w in Whitelist)
                    if (c.name.StartsWith(w)) { white = true; break; }
                if (white) continue;

                // combined world bounds of the object's renderers
                var rs = c.GetComponentsInChildren<MeshRenderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                float foot = Mathf.Max(b.extents.x, b.extents.z);

                float best = float.MaxValue;
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 p = path.GetCenter(i);
                    float dx = p.x - b.center.x, dz = p.z - b.center.z;
                    best = Mathf.Min(best, dx * dx + dz * dz);
                }
                if (Mathf.Sqrt(best) < foot + RoadBand)
                    doomed.Add(c.gameObject);
            }

            foreach (var g in doomed)
            {
                Debug.Log($"[SWEEP] '{g.name}' reached the road — removed.");
                Object.DestroyImmediate(g);
            }
            return doomed.Count;
        }
    }
}
