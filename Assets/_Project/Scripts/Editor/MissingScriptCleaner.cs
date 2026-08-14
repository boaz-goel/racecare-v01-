using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Strips "The referenced script (Unknown) on this Behaviour is missing!" husks —
    /// components whose script class was deleted/renamed in past cleanups but whose
    /// serialized stubs still live in the saved scene, spamming the console on Play.
    /// </summary>
    public static class MissingScriptCleaner
    {
        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/52 · Remove Missing Scripts (Scene)", priority = 502)]
        public static void CleanFromMenu()
        {
            int removed = Clean();
            Debug.Log($"[CLEAN] removed {removed} missing-script component(s). Save the scene (Ctrl+S).");
            if (removed > 0)
                EditorSceneManager.MarkAllScenesDirty();
        }

        public static int Clean()
        {
            int removed = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (n <= 0) continue;
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            }
            return removed;
        }
    }
}
