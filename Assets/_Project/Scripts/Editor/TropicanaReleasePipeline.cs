using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// ONE CLICK to phone: rebuild Tropicana with everything current (layout v2,
    /// concrete walls + sponsor boards, dense jungle, story props, palette sky),
    /// respawn the bot grid, save, and package the APK. No menu chains to remember,
    /// no risk of shipping a stale scene — the classic APK-002 mistake.
    /// </summary>
    public static class TropicanaReleasePipeline
    {
        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/51 · Rebuild Tropicana + Build APK", priority = 501)]
        public static void RebuildAndBuild()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[RELEASE] Exit Play Mode first.");
                return;
            }

            Debug.Log("[RELEASE] 1/3 rebuilding Tropicana Downhill…");
            TropicanaDownhillBuilder.Build();
            if (GameObject.Find(DriftTestCircuitBuilder.TrackRootName) == null)
            {
                Debug.LogError("[RELEASE] Track rebuild failed — aborting before the APK.");
                return;
            }

            Debug.Log("[RELEASE] 2/3 spawning bot grid…");
            BotGridBuilder.Spawn();
            int husks = MissingScriptCleaner.Clean();
            if (husks > 0) Debug.Log($"[RELEASE] stripped {husks} missing-script husks.");
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log("[RELEASE] 3/3 building APK…");
            AndroidPhoneBuildBuilder.BuildFromMenu();
        }

        /// <summary>Headless entry: Unity.exe -batchmode -quit -executeMethod
        /// RacingProject.EditorTools.TropicanaReleasePipeline.RebuildAndBuildBatch</summary>
        public static void RebuildAndBuildBatch()
        {
            TropicanaDownhillBuilder.Build();
            if (GameObject.Find(DriftTestCircuitBuilder.TrackRootName) == null)
                EditorApplication.Exit(1);
            BotGridBuilder.Spawn();
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            AndroidPhoneBuildBuilder.BuildFromCommandLine();
        }
    }
}
