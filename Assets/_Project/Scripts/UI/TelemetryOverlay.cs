using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.Data;
using RacingProject.Vehicle;
using RacingProject.Track;

namespace RacingProject.UI
{
    /// <summary>
    /// Runtime telemetry overlay for the Driving Feel Designer (see docs/design-feel.md):
    /// "feel it in numbers". Uses IMGUI (OnGUI) so it works with zero extra packages.
    /// Toggle with F3. A polished UI Toolkit/HUD version comes later.
    /// </summary>
    public class TelemetryOverlay : MonoBehaviour
    {
        [SerializeField] private VehicleController _vehicle;
        [SerializeField] private LapTracker _lapTracker;
        [SerializeField] private bool _visible = true;

        private GUIStyle _style;

        private void Awake()
        {
            // debug numbers have no place on a phone screen (device screenshot: the
            // panel ate the top-left quarter of the race)
            if (Application.isMobilePlatform) _visible = false;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame) _visible = !_visible;
        }

        private void OnGUI()
        {
            if (!_visible || _vehicle == null) return;

            _style ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };

            var panel = new Rect(12, 12, 330, 252);
            RacingHudTheme.DrawRacingPanel(panel, "TELEMETRY · F3");
            GUILayout.BeginArea(new Rect(panel.x + 10f, panel.y + 14f, panel.width - 20f, panel.height - 24f));
            GUILayout.Label("— Telemetry (F3) —", _style);
            GUILayout.Label($"Speed: {_vehicle.CurrentSpeed * 3.6f:F0} km/h", _style);
            GUILayout.Label($"Throttle: {_vehicle.InputThrottle:F2}  Wheels grounded: {_vehicle.GroundedWheelCount}/4", _style);
            GUILayout.Label($"Slip: {_vehicle.SlipAmount:F2}  Lat G: {_vehicle.LateralG:F2}", _style);
            GUILayout.Label($"Steer max: {_vehicle.MaxSteerAtSpeed:F0}°  scale: {_vehicle.SteerSpeedScale:F2}", _style);
            GUILayout.Label($"Yaw cap: {_vehicle.MaxYawRateAtSpeed:F0}°/s  build: {_vehicle.SpeedBuildFactor:F2}", _style);
            GUILayout.Label($"Yaw: {_vehicle.YawRateDeg:F0}°/s  Drift: {(_vehicle.IsDrifting ? "YES" : "no")}", _style);
            GUILayout.Label($"Weight transfer: {_vehicle.WeightTransfer:+0.00;-0.00}", _style);
            GUILayout.Label($"Energy: {(_vehicle.Energy != null ? _vehicle.Energy.Energy01 * 100f : 0f):F0}%" +
                (_vehicle.EnergyBurstActive ? "  BURST" : ""), _style);
            if (_vehicle.Data != null)
            {
                string label = FormatTuningLabel(_vehicle.Data);
                GUILayout.Label($"Tuning: {label}", _style);
            }

            GUILayout.Label("R = reset car", _style);

            if (_lapTracker != null)
            {
                GUILayout.Space(6);
                GUILayout.Label($"Lap: {_lapTracker.CurrentLap}  Time: {_lapTracker.CurrentLapTime:F2}s", _style);
                float best = _lapTracker.BestLapTime;
                GUILayout.Label($"Best: {(float.IsInfinity(best) ? "--" : best.ToString("F2") + "s")}", _style);
            }
            GUILayout.EndArea();
        }

        private static string FormatTuningLabel(VehicleData data)
        {
            if (!string.IsNullOrEmpty(data.vehicleName))
            {
                if (data.vehicleName.StartsWith("_Tuning_"))
                    return data.vehicleName.Substring("_Tuning_".Length);
                return data.vehicleName;
            }
            return data.archetype.ToString();
        }
    }
}
