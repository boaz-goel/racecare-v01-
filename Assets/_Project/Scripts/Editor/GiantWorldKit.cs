using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Environment;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// GIANT WORLD: scales everything OFF the track way up — trees, buildings, plants,
    /// mountains — so the car feels tiny in an oversized toy world. The road, kerbs,
    /// fences and all race furniture keep their exact proportions (GOLDEN RULE intact).
    ///
    /// Idempotent: originals are remembered on a GiantScaleMarker, so re-running with a
    /// different factor never compounds, and Reset restores the scene exactly.
    /// Pivots are ground-centered on all RQ_ assets, so scaled objects stay planted.
    /// </summary>
    public static class GiantWorldKit
    {
        // Category factors. TREES is the hero dial — Boaz wants the "everything is
        // enormous" feeling (target up to x50); we ship a strong first step and dial
        // up together after seeing it against fog/camera distances.
        private const float TreeFactor = 15f;
        private const float PlantFactor = 8f;        // bushes, tufts, flower patches
        private const float BuildingFactor = 7f;     // towers, houses, warehouses, control tower
        private const float StructureFactor = 6f;    // cranes, billboards, power poles
        private const float TerrainFactor = 5f;      // mountains & hills (already huge)
        private const float SkyFactor = 4f;          // balloons, banner planes

        // Name-token → factor. Matched against GameObject names (covers RQ_Tree,
        // Tree_07, Scenery_TreeBand etc.). First match wins, most specific first.
        private static readonly (string token, float factor)[] Rules =
        {
            ("ControlTower", BuildingFactor),
            ("PowerPole",    StructureFactor),
            ("GrassTuft",    PlantFactor),
            ("FlowerPatch",  PlantFactor),
            ("BushBig",      PlantFactor),
            ("Tree",         TreeFactor),
            ("Bush",         PlantFactor),
            ("Mountain",     TerrainFactor),
            ("Hill",         TerrainFactor),
            ("Tower",        BuildingFactor),
            ("House",        BuildingFactor),
            ("Warehouse",    BuildingFactor),
            ("Billboard",    StructureFactor),
            ("Crane",        StructureFactor),
            ("Balloon",      SkyFactor),
            ("Plane",        SkyFactor),
        };

        // NEVER scale race furniture, even on a name collision.
        private static readonly string[] Blocklist =
        {
            "Grandstand", "Fan_", "Van", "Marshal", "Heli", "StartLight", "Gantry",
            "Flag", "TireStack", "Cone", "Kerb", "Fence", "Road", "Track", "Checkpoint",
            "PlayerCar", "Bot_", "Wheel", "Crate", "Barrel", "Toolbox", "Arch",
        };

        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/36 · Giant World (Scale Scenery Up)", priority = 160)]
        public static void Apply()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[GIANT] Exit Play Mode first.");
                return;
            }

            int touched = 0;
            foreach (var go in CollectCandidates())
            {
                float factor = FactorFor(go.name);
                if (factor <= 0f) continue;

                var marker = go.GetComponent<GiantScaleMarker>();
                if (marker == null)
                {
                    marker = go.AddComponent<GiantScaleMarker>();
                    marker.OriginalScale = go.transform.localScale;
                    marker.OriginalY = go.transform.position.y;
                }
                go.transform.localScale = marker.OriginalScale * factor;
                SnapToGround(go.transform);
                EnforceRoadClearance(go.transform);
                EditorUtility.SetDirty(go);
                touched++;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[GIANT] World scaled — {touched} scenery objects giant-sized " +
                      $"(trees x{TreeFactor}, buildings x{BuildingFactor}). Road untouched. Ctrl+S to keep.");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/37 · Giant World (Reset To Normal)", priority = 161)]
        public static void Reset()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[GIANT] Exit Play Mode first.");
                return;
            }

            var markers = Object.FindObjectsByType<GiantScaleMarker>(FindObjectsSortMode.None);
            foreach (var m in markers)
            {
                m.transform.localScale = m.OriginalScale;
                if (!float.IsNaN(m.OriginalY))
                {
                    var p = m.transform.position;
                    p.y = m.OriginalY;
                    m.transform.position = p;
                }
                EditorUtility.SetDirty(m.gameObject);
                Object.DestroyImmediate(m);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[GIANT] Reset — {markers.Length} objects back to original scale.");
        }

        /// <summary>
        /// Plant the object's base on whatever is below it — using its RENDERED BOUNDS,
        /// not its pivot. Some assets pivot mid-trunk, so pivot-snapping buried half the
        /// tree underground; bounds-snapping puts the lowest visible point on the dirt.
        /// </summary>
        private static void SnapToGround(Transform t)
        {
            Vector3 origin = t.position + Vector3.up * 600f;
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 1600f,
                    ~0, QueryTriggerInteraction.Ignore))
                return;

            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            float boundsMinY = float.MaxValue;
            foreach (var r in renderers)
                boundsMinY = Mathf.Min(boundsMinY, r.bounds.min.y);

            t.position += Vector3.up * (hit.point.y - boundsMinY);
        }

        /// <summary>
        /// THE IRON RULE: nothing may hang over or touch the road — EVER. If an object's
        /// horizontal footprint (canopy included) reaches inside the road corridor, it is
        /// pushed straight out until fully clear. Applied on every Giant World pass and
        /// available standalone as menu 38 for any scenery from any source.
        /// </summary>
        private static void EnforceRoadClearance(Transform t)
        {
            var path = Object.FindFirstObjectByType<RacingProject.Track.TrackPathWaypoints>();
            if (path == null || path.Count < 4) return;

            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float horizRadius = Mathf.Max(b.extents.x, b.extents.z);

            // nearest centerline point (XZ)
            float best = float.MaxValue; Vector3 bestC = path.GetCenter(0);
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 c = path.GetCenter(i);
                float dx = c.x - t.position.x, dz = c.z - t.position.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < best) { best = d2; bestC = c; }
            }

            const float roadHalf = 14f, margin = 6f;
            float required = roadHalf + horizRadius + margin;
            float dist = Mathf.Sqrt(best);
            if (dist >= required) return;

            Vector3 away = t.position - bestC; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.right;
            t.position += away.normalized * (required - dist);
            SnapToGround(t); // new spot may sit on a different mound
            Debug.Log($"[GIANT] Pushed '{t.name}' off the road corridor (+{required - dist:F0}m).");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/38 · Enforce Clean Road (Push Scenery Off)", priority = 162)]
        public static void EnforceCleanRoad()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[GIANT] Exit Play Mode first.");
                return;
            }
            int moved = 0;
            foreach (var go in CollectCandidates())
            {
                Vector3 before = go.transform.position;
                EnforceRoadClearance(go.transform);
                if ((go.transform.position - before).sqrMagnitude > 0.01f)
                {
                    EditorUtility.SetDirty(go);
                    moved++;
                }
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[GIANT] Clean-road pass done — {moved} objects pushed clear.");
        }

        /// <summary>
        /// Scenery candidates: renderable objects whose name matches a rule and whose
        /// ancestors are not already scaled (guards against compounding parent+child).
        /// </summary>
        private static List<GameObject> CollectCandidates()
        {
            var result = new List<GameObject>();
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go == null || FactorFor(go.name) <= 0f) continue;
                if (go.GetComponentInChildren<MeshRenderer>() == null) continue;
                if (HasMarkedOrMatchingAncestor(go.transform)) continue;
                result.Add(go);
            }
            return result;
        }

        private static bool HasMarkedOrMatchingAncestor(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
            {
                if (p.GetComponent<GiantScaleMarker>() != null) return true;
                if (FactorFor(p.name) > 0f) return true;
            }
            return false;
        }

        private static float FactorFor(string name)
        {
            foreach (var blocked in Blocklist)
                if (name.Contains(blocked)) return -1f;
            foreach (var (token, factor) in Rules)
                if (name.Contains(token)) return factor;
            return -1f;
        }
    }
}
