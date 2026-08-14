using UnityEngine;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// X-10 takes the wheel: installs the ace bot profile on the player car and removes
    /// the human input. Works in every race mode — solo, cup, and LAN (LanRaceSession
    /// only deactivates bots whose GameObject is NOT "PlayerCar", so an autopilot on the
    /// player car keeps driving in a networked session: a phone can host a LAN race
    /// hands-free). Idempotent; a lab tool, never a competitive shortcut — autopilot
    /// races are labeled "YOU (X-10 PILOT)" in every standings row.
    /// </summary>
    public static class XTenAutopilot
    {
        /// <summary>Install when the settings toggle asks for it. Safe to call from
        /// several bootstraps — the second call finds the driver already in place.</summary>
        public static bool InstallIfRequested()
        {
            if (!GameFlow.GameSession.BotPilot) return false;
            return Install();
        }

        public static bool Install()
        {
            var player = GameObject.Find("PlayerCar");
            var path = Object.FindFirstObjectByType<TrackPathWaypoints>();
            if (player == null || path == null || path.Count < 4) return false;

            var human = player.GetComponent<RacingProject.InputSystem.PlayerVehicleInput>();
            if (human != null) Object.Destroy(human);

            var driver = player.GetComponent<SplineFollowBotDriver>();
            bool fresh = driver == null;
            if (fresh) driver = player.AddComponent<SplineFollowBotDriver>();
            driver.SetPath(path);
            // The ace-tier profile from BotGridBuilder: 330 km/h, perfect line, 0.05s
            // launch reaction. Identical car performance — the fairness law holds even
            // for the lab bot.
            driver.ConfigureProfile(330f, 0.92f, 42f, 1.45f, 0.05f, 0f, true);

            var vc = player.GetComponent<VehicleController>();
            if (vc != null) vc.SetInputSource(driver);

            if (fresh)
                Utility.GameLogger.Log("X-10 autopilot installed on PlayerCar.",
                    Utility.Tag.INPUT);
            return true;
        }
    }
}
