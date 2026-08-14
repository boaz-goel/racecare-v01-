using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.GameFlow;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// ONE CLICK, FULL CHAMPIONSHIP (TEST_LAB §7D in cup form): arms the X-10
    /// autopilot + a fresh Ignition Cup, opens the round-1 scene, and enters Play.
    /// X-10 races all four rounds hands-free; the standings screen auto-advances;
    /// results land in rq_tournament_report.csv (project root + persistentDataPath).
    /// Read the console for [CUP]/[TRACK] lines; stop Play after the champion table.
    /// </summary>
    public static class TournamentAutoRun
    {
        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/57 · Run Ignition Cup (X-10 Autopilot)", priority = 507)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CUP] Already in Play Mode — stop first.");
                return;
            }

            GameSession.BotPilot = true;
            TournamentSeries.StartNew();
            TournamentSeries.ArmAutoRun();
            PlayerPrefs.Save();

            // Open round 1's scene when it's baked; the active race scene otherwise.
            string round1 = "Assets/_Project/Scenes/" +
                            TournamentSeries.Rounds[0].SceneName + ".unity";
            if (System.IO.File.Exists(round1))
                EditorSceneManager.OpenScene(round1);

            Debug.Log("[CUP] Ignition Cup armed — X-10 drives all 4 rounds. " +
                      "Watch the standings; CSV lands in the project root.");
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/58 · Reset Ignition Cup State", priority = 508)]
        public static void ResetState()
        {
            TournamentSeries.Abandon();
            GameSession.BotPilot = false;
            PlayerPrefs.Save();
            Debug.Log("[CUP] Cup state cleared; autopilot off.");
        }
    }
}
