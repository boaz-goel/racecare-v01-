using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// One-click (and optional auto) workflow to bring Prototype.unity to the latest playable state.
    /// </summary>
    public static class PlayableBootstrap
    {
        public const string PrototypeScenePath = "Assets/_Project/Scenes/Prototype.unity";
        private const string AutoOnOpenKey = "RacingProject.AutoBootstrapOnPrototypeOpen";
        private const string SessionRanKey = "RacingProject.AutoBootstrapSessionDone";

        [MenuItem(RacingProjectMenuOrder.Root + "00 · Quick Play Setup (All-in-One)", priority = RacingProjectMenuOrder.QuickPlaySetup)]
        public static void RunFromMenu()
        {
            RunFullBootstrap(showDialog: true);
        }

        [MenuItem(RacingProjectMenuOrder.Root + "00 · Auto Setup When Opening Prototype", priority = RacingProjectMenuOrder.QuickPlaySetup + 1)]
        public static void ToggleAutoOnOpen()
        {
            bool next = !EditorPrefs.GetBool(AutoOnOpenKey, false);
            EditorPrefs.SetBool(AutoOnOpenKey, next);
            Debug.Log(next
                ? "[BOOT] Auto setup ON — opening Prototype runs Quick Play Setup once per Unity session."
                : "[BOOT] Auto setup OFF.");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "00 · Auto Setup When Opening Prototype", true, priority = RacingProjectMenuOrder.QuickPlaySetup + 1)]
        public static bool ToggleAutoOnOpenValidate()
        {
            Menu.SetChecked(RacingProjectMenuOrder.Root + "00 · Auto Setup When Opening Prototype",
                EditorPrefs.GetBool(AutoOnOpenKey, false));
            return true;
        }

        public static void RunFullBootstrap(bool showDialog = false)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[BOOT] Exit Play Mode first, then run Quick Play Setup.");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Racing Project", "Quick Play Setup…", 0f);

                Step("Open Prototype scene", 0.05f, EnsurePrototypeSceneOpen);
                Step("Delete old tracks + build driving feel circuit", 0.25f, () =>
                {
                    if (!DrivingTestTrackBuilder.BuildSilent())
                        throw new System.InvalidOperationException("Track failed drivability check.");
                });
                Step("Build game flow (menu + garage)", 0.4f, GameFlowSceneBuilder.BuildSilent);
                Step("Setup Driving Feel Designer", 0.55f, DrivingFeelDesignerSetup.Setup);
                Step("Repair drive + camera + mobile HUD", 0.85f, DriveSetupRepairer.Repair);

                EditorSceneManager.SaveOpenScenes();
                Debug.Log("[BOOT] Quick Play Setup complete — Drift Test Circuit, closed mesh loop. Press Play.");
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("Racing Project",
                        "Quick Play Setup finished.\n\n" +
                        "Track: clean flat stadium (~2 km)\n" +
                        "Road + kerb + grass + guardrails (no overlapping layers).\n" +
                        "Drivability validated before save.\n\n" +
                        "Play from Boot scene, or Prototype for direct race.\n\n" +
                        "Phone: Tools → 50 · Build Android APK (Phone Test)\n" +
                        "F3 = telemetry · F4 = feel designer (PC)",
                        "OK");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BOOT] Quick Play Setup failed: {ex.Message}\n{ex.StackTrace}");
                EditorUtility.DisplayDialog("Racing Project", "Setup failed — see Console for details.", "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        internal static void TryAutoBootstrapOnLoad()
        {
            if (!EditorPrefs.GetBool(AutoOnOpenKey, false)) return;
            if (EditorPrefs.GetBool(SessionRanKey, false)) return;
            if (EditorApplication.isPlaying || EditorApplication.isCompiling) return;

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.path.Replace('\\', '/').EndsWith(PrototypeScenePath, StringComparison.OrdinalIgnoreCase))
                return;

            // An AI-generated lap is installed (Tools → 90/91/92): leave it alone.
            // Auto-setup would move the car back to the stadium and save, silently
            // undoing the install. Run 00 · Quick Play Setup manually to rebuild.
            if (GameObject.Find("GEO_Track_Custom_Lap") != null)
            {
                Debug.Log("[BOOT] Generated lap installed — auto setup skipped so it isn't overwritten.");
                return;
            }

            EditorPrefs.SetBool(SessionRanKey, true);
            Debug.Log("[BOOT] Auto Quick Play Setup (once this Unity session)…");
            RunFullBootstrap(showDialog: false);
        }

        [InitializeOnLoad]
        private static class AutoBootstrapHook
        {
            static AutoBootstrapHook()
            {
                EditorApplication.delayCall += () => PlayableBootstrap.TryAutoBootstrapOnLoad();
                EditorSceneManager.sceneOpened += (_, __) => PlayableBootstrap.TryAutoBootstrapOnLoad();
                EditorApplication.quitting += () => EditorPrefs.DeleteKey(SessionRanKey);
            }
        }

        private static void Step(string label, float progress, Action action)
        {
            EditorUtility.DisplayProgressBar("Racing Project", label, progress);
            Debug.Log($"[BOOT] {label}…");
            action();
        }

        private static void EnsurePrototypeSceneOpen()
        {
            if (!File.Exists(PrototypeScenePath))
            {
                Debug.LogWarning("[BOOT] Prototype scene missing — building it now.");
                PrototypeSceneBuilder.BuildPrototypeScene();
                return;
            }

            var active = EditorSceneManager.GetActiveScene();
            string activePath = active.path.Replace('\\', '/');
            if (activePath.Equals(PrototypeScenePath, StringComparison.OrdinalIgnoreCase) && active.isLoaded)
                return;

            if (active.isDirty)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    throw new InvalidOperationException("Save cancelled — bootstrap aborted.");
            }

            EditorSceneManager.OpenScene(PrototypeScenePath);
        }
    }
}
