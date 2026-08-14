using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.GameFlow;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Editor half of the shot harness: open the race scene, arm the capture, press Play.
    ///
    /// The arming flag goes through SessionState rather than a static field because
    /// entering play mode reloads the domain and wipes statics — the classic reason
    /// "run something across Play" scripts fail silently. SessionState survives that and
    /// is cleared when the editor closes, so a crashed run cannot arm the next one.
    ///
    /// Usage from a terminal, via the mcp-unity bridge:
    ///     execute_menu_item  "Tools/Racing Project/62 - Capture Race Shots"
    /// then read the PNGs from Temp/RaceShots/. No human has to press anything.
    /// </summary>
    public static class RaceShotHarness
    {
        private const string OutDir = "Temp/RaceShots";

        [MenuItem("Tools/Racing Project/62 - Capture Race Shots")]
        public static void Capture()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[SHOTS] already in Play mode - press Stop first.");
                return;
            }

            string scene = GameSession.SelectedTrack;
            string path = FindScene(scene);
            if (path == null)
            {
                Debug.LogError($"[SHOTS] scene '{scene}' not found. Set GameSession.SelectedTrack " +
                               "to a scene that exists, or open the race scene by hand and use 63.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            Arm();
            Debug.Log($"[SHOTS] armed on '{scene}' -> {OutDir}. Entering Play...");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Capture on whatever scene is already open — for hand-set-up states.</summary>
        [MenuItem("Tools/Racing Project/63 - Capture Race Shots (current scene)")]
        public static void CaptureCurrent()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[SHOTS] already in Play mode - press Stop first.");
                return;
            }
            Arm();
            Debug.Log($"[SHOTS] armed on the open scene -> {OutDir}. Entering Play...");
            EditorApplication.EnterPlaymode();
        }

        private static void Arm()
        {
            string abs = Path.GetFullPath(OutDir);
            // Wipe first: a stale frame from a previous run that silently survives is worse
            // than no frame at all, because it looks like evidence.
            if (Directory.Exists(abs)) Directory.Delete(abs, true);
            Directory.CreateDirectory(abs);

            SessionState.SetBool(RaceShotCapture.ArmedKey, true);
            SessionState.SetString(RaceShotCapture.OutDirKey, abs);
        }

        private static string FindScene(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets($"t:Scene {name}"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == name) return p;
            }
            return null;
        }

        /// <summary>
        /// Runs after every domain reload, including the one entering Play. Spawns the
        /// capture only when armed, so a normal Play session is untouched.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode) return;
                if (!SessionState.GetBool(RaceShotCapture.ArmedKey, false)) return;

                SessionState.SetBool(RaceShotCapture.ArmedKey, false);   // one run per arm
                RaceShotCapture.Spawn(SessionState.GetString(RaceShotCapture.OutDirKey, OutDir));
            };
        }
    }
}
