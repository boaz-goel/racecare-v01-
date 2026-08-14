using UnityEngine;
using RacingProject.InputSystem;
using RacingProject.UI;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>Race scene entry — apply garage pick, mobile HUD, engine audio.</summary>
    public class RaceSessionBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            SceneFlowDriver.EnsureExists();
            MobileTouchDriveHud.Ensure();
        }

        private void Start()
        {
            var car = FindPlayerCar();
            if (car == null)
            {
                Debug.LogWarning("[FLOW] Race scene has no PlayerCar — run Quick Play Setup.");
                return;
            }

            var controller = car.GetComponent<VehicleController>();
            if (controller != null)
                GameSession.ApplyToPlayerCar(controller);

            var input = car.GetComponent<PlayerVehicleInput>();
            if (input != null && Application.isMobilePlatform)
            {
                var field = typeof(PlayerVehicleInput).GetField("_useTilt",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                field?.SetValue(input, GameSession.UseTiltSteer);
            }

            // Built here, not in the scene: a `GlobalPostVolume` GameObject went missing
            // across a crash + a track reinstall and the grading silently stopped running
            // (2026-08-07). Same Ensure pattern as the audio below, same reason.
            RacePostFx.EnsureInRace();

            EngineLoopAudio.Ensure(car);
            var ctrl = car.GetComponent<RacingProject.Vehicle.VehicleController>();
            RacingProject.VFX.SpeedParticles.Ensure(ctrl);
            RacingProject.VFX.WheelDustVFX.Ensure(ctrl);
            // WAS: a Fire trail (Boaz 2026-08-07: "drop the smoke entirely at this stage").
            // The fire plus the drift smoke put a blocky white-and-orange column in the
            // middle of the frame, directly on top of the car — the one object the player
            // needs to see. Replaced by grey tyre smoke at the REAR WHEELS, tied to speed,
            // which is where a racing game's particles belong.
            RacingProject.Vehicle.WheelTyreSmoke.Ensure(ctrl);
            MenuUiAudio.Ensure();

            // Ignition Cup round launch → the director tags the cast, watches the
            // finish, and raises the standings table. Outside a cup round, the X-10
            // autopilot (settings toggle) still installs — solo soak runs and LAN
            // hands-free.
            if (TournamentSeries.ConsumeRoundLaunch())
                TournamentDirector.Ensure();
            else
                XTenAutopilot.InstallIfRequested();
        }

        private void OnGUI()
        {
            if (!Application.isMobilePlatform && !Debug.isDebugBuild) return;

            var rect = new Rect(12f, Screen.height - 52f, 140f, 40f);
            if (GUI.Button(rect, "← Menu"))
            {
                var settings = GameFlowSettings.Instance;
                string menu = settings != null ? settings.mainMenuScene : "MainMenu";
                UnityEngine.SceneManagement.SceneManager.LoadScene(menu);
            }
        }

        private static GameObject FindPlayerCar()
        {
            var car = GameObject.Find("PlayerCar");
            if (car != null) return car;
            var ctrl = FindAnyObjectByType<VehicleController>();
            return ctrl != null ? ctrl.gameObject : null;
        }
    }
}
