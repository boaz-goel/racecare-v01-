using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Deletes leaked BoostArc_ objects that were already written into scene files.
    ///
    /// BoostGroundArcs no longer leaks — it sweeps real children and marks new arcs
    /// DontSave. But that only stops NEW ones. The 96 already saved into
    /// Race_VulturePass are ordinary scene objects now, and no code change removes
    /// them retroactively; they have to be deleted once, by hand or by this.
    ///
    /// Kept as a permanent tool rather than a throwaway script because the same shape
    /// of bug — a runtime-built child persisted into a scene — is one this project has
    /// hit before, and a one-click sweep is worth more than the file it costs.
    /// </summary>
    public static class BoostArcCleanup
    {
        [MenuItem("Tools/Racing Project/70 Diagnostics/99b · Delete leaked BoostArcs")]
        public static void Clean()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            var doomed = new List<GameObject>();

            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("BoostArc_")) doomed.Add(t.gameObject);

            if (doomed.Count == 0) { Debug.Log("[ARC] No leaked BoostArc objects found."); return; }

            foreach (var go in doomed) Object.DestroyImmediate(go);

            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);

            Debug.Log($"[ARC] Deleted {doomed.Count} leaked BoostArc object(s) from '{scene.name}'. " +
                      "Save the scene to make it stick.");
        }
    }
}
