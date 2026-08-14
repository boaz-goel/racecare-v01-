using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>Single test track entry point — delegates to minimal flat mesh builder.</summary>
    public static class DriftTestCircuitBuilder
    {
        public const string TrackRootName = "Track_DriftTest";

        [MenuItem(RacingProjectMenuOrder.Root + "98 Legacy/One Test Track Only (Delete Others + Rebuild)", priority = RacingProjectMenuOrder.LegacyRoot)]
        public static void RebuildSingleTestTrack()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TRACK] Exit Play Mode first.");
                return;
            }

            if (!EnsurePrototypeOpen())
                return;

            DrivingTestTrackBuilder.BuildSilent();
            EditorSceneManager.SaveOpenScenes();

            EditorUtility.DisplayDialog("Racing Project",
                "Done.\n\n" +
                "Track: Driving Feel Test (stadium + slalom)\n" +
                "Grass -30%, red/white kerb, guardrails.\n\n" +
                "Scene saved. Press Play.",
                "OK");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "98 Legacy/42 · Rebuild Drift Test Track", priority = RacingProjectMenuOrder.LegacyRoot + 1)]
        public static void Build() => RebuildSingleTestTrack();

        internal static void BuildSilent() => DrivingTestTrackBuilder.BuildSilent();

        private static bool EnsurePrototypeOpen()
        {
            const string path = PlayableBootstrap.PrototypeScenePath;
            var active = EditorSceneManager.GetActiveScene();
            if (active.path.Replace('\\', '/').EndsWith(path) && active.isLoaded)
                return true;

            if (active.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            EditorSceneManager.OpenScene(path);
            return true;
        }
    }
}
