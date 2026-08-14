using UnityEngine;
using RacingProject.UI;
using RacingProject.Vehicle;

namespace RacingProject.Utility
{
    /// <summary>Phone-only boot: touch HUD, landscape lock, hide R&amp;D overlays.</summary>
    public static class MobileRuntimeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterSceneLoad()
        {
            if (!Application.isMobilePlatform) return;

            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            MobileTouchDriveHud.Ensure();

            var designer = Object.FindAnyObjectByType<DrivingFeelDesignerHud>();
            if (designer != null)
            {
                var field = typeof(DrivingFeelDesignerHud).GetField("_visible",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                field?.SetValue(designer, false);
            }

            var telemetry = Object.FindAnyObjectByType<TelemetryOverlay>();
            if (telemetry != null)
            {
                var field = typeof(TelemetryOverlay).GetField("_visible",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                field?.SetValue(telemetry, false);
            }

            Debug.Log("[MOBILE] Touch HUD ready. Bluetooth gamepad = triggers + stick + A/B drift + RB Energy.");
        }
    }
}
