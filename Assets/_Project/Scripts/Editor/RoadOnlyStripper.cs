using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// ROAD ONLY (Boaz diagnostic mode): strip every piece of DESIGN from the current
    /// track scene — scenery, props, story objects, ambience — leaving only what the
    /// race needs to FUNCTION: road, kerbs, walls/fences, gates, waypoints, ground,
    /// cars, HUD. Run after any track build to verify pure driving before any design
    /// goes back in. Non-destructive to the track itself; rebuilding the track brings
    /// the design back.
    /// </summary>
    public static class RoadOnlyStripper
    {
        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/64 · Strip To Road Only (Diagnostic)", priority = 174)]
        public static void Strip()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[STRIP] Exit Play Mode first.");
                return;
            }

            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root == null)
            {
                Debug.LogWarning("[STRIP] No track root in the scene — build a track first.");
                return;
            }

            // design layer prefixes — anything cosmetic; race furniture (Road, Kerb,
            // Wall_, Fence_, gates, ground) is deliberately NOT in this list
            string[] designPrefixes =
            {
                "Scenery_", "MarshalPost", "StartBanner", "BroadcastHeli",
                "BeachSpot", "StiltHut", "LifeguardTower", "Sailboat", "BrakeBoard",
                "JungleAmbience", "BeachSplitLane"
            };

            var doomed = new List<GameObject>();
            foreach (Transform c in root.transform)
                foreach (var p in designPrefixes)
                    if (c.name.StartsWith(p)) { doomed.Add(c.gameObject); break; }

            // top-level strays outside the track root too
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.transform.parent == null && go.name.StartsWith("Scenery_"))
                    doomed.Add(go);

            foreach (var g in doomed)
                if (g != null) Object.DestroyImmediate(g);

            // clear fog so nothing hides the geometry during diagnosis
            RenderSettings.fog = false;

            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[STRIP] ROAD ONLY: removed {doomed.Count} design object(s). " +
                      "Road, kerbs, walls, gates, ground and cars remain. Rebuild the track to restore design.");
        }
    }
}
