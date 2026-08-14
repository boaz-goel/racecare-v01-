using UnityEngine;
using UnityEngine.SceneManagement;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Applies the garage mode choice on EVERY scene load. The bot cars are baked into
    /// the scene by the editor (BotGridBuilder), so both modes ship in every build:
    ///   RACE THE BOTS (default) — bots left active, they race normally.
    ///   FREE RIDE — bots deactivated, the player cruises the track alone.
    /// Hooks sceneLoaded so it fires when the race scene loads FROM the menu (a one-shot
    /// AfterSceneLoad bootstrap would only catch the app's very first scene). No bot is
    /// destroyed — switching back to RACE next run just leaves them active.
    /// </summary>
    public static class RaceModeController
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            Apply();                                  // the startup scene
            SceneManager.sceneLoaded -= OnSceneLoaded; // idempotent across domain reloads
            SceneManager.sceneLoaded += OnSceneLoaded; // every scene loaded afterwards
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();

        private static void Apply()
        {
            if (!GameSession.FreeRide) return; // compete: leave the grid untouched

            int hidden = 0;
            foreach (var vc in Object.FindObjectsByType<VehicleController>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (vc == null || !vc.name.StartsWith("Bot_")) continue;
                if (!vc.gameObject.activeSelf) continue;
                vc.gameObject.SetActive(false);
                hidden++;
            }
            if (hidden > 0)
                Debug.Log($"[MODE] FREE RIDE — {hidden} bot(s) deactivated; solo cruise.");
        }
    }
}
