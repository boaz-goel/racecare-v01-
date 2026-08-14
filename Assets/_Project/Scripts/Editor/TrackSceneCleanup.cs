using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// GameObject.Find returns only one object — scenes can accumulate duplicate track roots.
    /// </summary>
    public static class TrackSceneCleanup
    {
        public static IReadOnlyList<GameObject> FindAllNamed(string objectName, bool rootsOnly = true)
        {
            var found = new List<GameObject>();
            if (string.IsNullOrEmpty(objectName)) return found;

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                foreach (var root in scene.GetRootGameObjects())
                    CollectNamed(root.transform, objectName, rootsOnly, found);
            }

            return found;
        }

        public static void SetAllActive(string objectName, bool active)
        {
            foreach (var go in FindAllNamed(objectName, rootsOnly: true))
                go.SetActive(active);
        }

        public static void DestroyAll(string objectName)
        {
            foreach (var go in FindAllNamed(objectName, rootsOnly: true))
                Object.DestroyImmediate(go);
        }

        /// <summary>Deletes every track root, checkpoints, and legacy Ground from the scene.</summary>
        public static int PurgeAllTrackContent()
        {
            int removed = PurgeLegacyTracks();

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name != "Ground") continue;
                    Object.DestroyImmediate(root);
                    removed++;
                }
            }

            if (removed > 0)
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

            return removed;
        }

        /// <summary>Deletes legacy track roots — not SetActive(false).</summary>
        public static int PurgeLegacyTracks(string keepRootName = null)
        {
            int removed = 0;

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                var roots = scene.GetRootGameObjects();
                for (int i = roots.Length - 1; i >= 0; i--)
                {
                    var go = roots[i];
                    string n = go.name;
                    bool isTrack = n.StartsWith("Track_");
                    bool isLegacyCp = n == "Checkpoints" || n.StartsWith("Checkpoints_");
                    if (!isTrack && !isLegacyCp) continue;
                    if (!string.IsNullOrEmpty(keepRootName) && n == keepRootName) continue;

                    Object.DestroyImmediate(go);
                    removed++;
                }
            }

            if (removed > 0)
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

            return removed;
        }

        public static int DeactivateAllExcept(string keepActiveName, params string[] deactivateNames)
        {
            int changed = 0;
            foreach (var name in deactivateNames)
            {
                foreach (var go in FindAllNamed(name, rootsOnly: true))
                {
                    if (!go.activeSelf) continue;
                    go.SetActive(false);
                    changed++;
                }
            }

            foreach (var go in FindAllNamed(keepActiveName, rootsOnly: true))
            {
                if (go.activeSelf) continue;
                go.SetActive(true);
                changed++;
            }

            return changed;
        }

        private static void CollectNamed(Transform t, string objectName, bool rootsOnly, List<GameObject> found)
        {
            if (t.name == objectName && (!rootsOnly || t.parent == null))
                found.Add(t.gameObject);

            if (rootsOnly) return;

            for (int i = 0; i < t.childCount; i++)
                CollectNamed(t.GetChild(i), objectName, false, found);
        }
    }
}
