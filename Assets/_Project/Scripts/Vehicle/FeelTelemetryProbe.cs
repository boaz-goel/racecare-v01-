using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// FEEL TELEMETRY PROBE — bot-drives the player car for a fixed window and logs
    /// the numbers behind the feel (speed, slip, lateral G, steer authority, flow).
    /// Launch via Tools → Racing Project → 95 · Feel Telemetry Probe. Output:
    /// rq_feel_telemetry.csv + rq_feel_summary.txt in the project root.
    /// Review tool only — safe to delete once feel is locked.
    /// </summary>
    public class FeelTelemetryProbe : MonoBehaviour
    {
        private const float SampleInterval = 0.2f;
        private const float DurationSeconds = 100f;

        private VehicleController _vc;
        private float _clock;
        private float _nextSample;
        private bool _started;
        private readonly List<string> _rows = new();

        // summary accumulators
        private float _maxKmh, _sumKmh, _maxLatG, _sumSlip, _driftTime;
        private float _t100 = -1f, _t150 = -1f, _t200 = -1f, _t250 = -1f;
        private int _samples;
        private int _airborneSamples;
        // ENERGY validation: the probe auto-triggers a full battery, so a perfect
        // clean run directly measures the burst-active fraction (target 20-30%).
        private float _energyActiveTime;
        private int _energyActivations;

        private static string RootPath(string file) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", file));

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!UnityEditor.SessionState.GetBool("rq_feel_probe", false)) return;
            UnityEditor.SessionState.SetBool("rq_feel_probe", false); // one-shot

            var car = GameObject.Find("PlayerCar");
            if (car == null)
            {
                var anyVc = FindFirstObjectByType<VehicleController>();
                car = anyVc != null ? anyVc.gameObject : null;
            }
            if (car == null)
            {
                Debug.LogError("[PROBE] No PlayerCar in scene — run Quick Play Setup first.");
                return;
            }

            // Replace human input with a perfect-line bot at high target speed.
            var human = car.GetComponent<RacingProject.InputSystem.PlayerVehicleInput>();
            if (human != null) Destroy(human);

            var bot = car.GetComponent<SplineFollowBotDriver>();
            if (bot == null) bot = car.AddComponent<SplineFollowBotDriver>();
            var path = FindFirstObjectByType<TrackPathWaypoints>();
            if (path != null) bot.SetPath(path);

            var botType = typeof(SplineFollowBotDriver);
            const System.Reflection.BindingFlags F =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            botType.GetField("_perfectLine", F)?.SetValue(bot, true);
            botType.GetField("_targetSpeedKmh", F)?.SetValue(bot, 320f);
            botType.GetField("_startDelaySeconds", F)?.SetValue(bot, 0.5f);

            var vc = car.GetComponent<VehicleController>();
            var vcType = typeof(VehicleController);
            vcType.GetField("_inputSource", F)?.SetValue(vc, bot);
            vcType.GetField("_input", F)?.SetValue(vc, bot);

            car.AddComponent<FeelTelemetryProbe>();
            Debug.Log("[PROBE] Feel telemetry probe armed — bot driving for " +
                      DurationSeconds + "s.");
        }
#endif

        private void Awake() => _vc = GetComponent<VehicleController>();

        private void FixedUpdate()
        {
            if (_vc == null) return;
            if (RaceStartGate.IsLocked) return;

            if (!_started)
            {
                if (_vc.CurrentSpeed < 0.5f) return; // wait for the bot to move
                _started = true;
                _rows.Add("t,kmh,slip,lateralG,yawRateDeg,steerAuthority01,tractionBudget," +
                          "speedBuild,groundedWheels,drifting,surfaceSpeedMul,energy01,energyBurst");
            }

            float dt = Time.fixedDeltaTime;
            _clock += dt;
            if (_vc.IsDrifting) _driftTime += dt;

            // Perfect-driver Energy rhythm: fire the battery the moment a charge is ready
            // (charge bank, Boaz 2026-07-29 — was IsFull, which now means "bank maxed
            // at 5" and would starve the probe of activations).
            if (_vc.Energy != null)
            {
                if (_vc.Energy.HasCharge && !_vc.Energy.BurstActive && _vc.Energy.TryActivate())
                    _energyActivations++;
                if (_vc.Energy.BurstActive) _energyActiveTime += dt;
            }

            if (_clock >= _nextSample)
            {
                _nextSample = _clock + SampleInterval;
                float kmh = _vc.CurrentSpeed * 3.6f;

                _maxKmh = Mathf.Max(_maxKmh, kmh);
                _sumKmh += kmh;
                _maxLatG = Mathf.Max(_maxLatG, _vc.LateralG);
                _sumSlip += _vc.SlipAmount;
                _samples++;
                if (_vc.GroundedWheelCount == 0) _airborneSamples++;
                if (_t100 < 0f && kmh >= 100f) _t100 = _clock;
                if (_t150 < 0f && kmh >= 150f) _t150 = _clock;
                if (_t200 < 0f && kmh >= 200f) _t200 = _clock;
                if (_t250 < 0f && kmh >= 250f) _t250 = _clock;

                _rows.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0:F1},{1:F1},{2:F3},{3:F3},{4:F1},{5:F3},{6:F3},{7:F3},{8},{9},{10:F2},{11:F2},{12}",
                    _clock, kmh, _vc.SlipAmount, _vc.LateralG, _vc.YawRateDeg,
                    _vc.SteerSpeedScale, _vc.TractionBudget, _vc.SpeedBuildFactor,
                    _vc.GroundedWheelCount, _vc.IsDrifting ? 1 : 0,
                    _vc.SurfaceSpeedMultiplier,
                    _vc.Energy != null ? _vc.Energy.Energy01 : 0f,
                    _vc.EnergyBurstActive ? 1 : 0));
            }

            if (_clock >= DurationSeconds)
                Finish();
        }

        private void Finish()
        {
            File.WriteAllLines(RootPath("rq_feel_telemetry.csv"), _rows);

            var lap = FindFirstObjectByType<LapTracker>();
            string summary =
                "RQ FEEL PROBE SUMMARY (" + DurationSeconds + "s perfect-line bot)\n" +
                $"max speed: {_maxKmh:F1} km/h\n" +
                $"avg speed: {(_samples > 0 ? _sumKmh / _samples : 0f):F1} km/h\n" +
                $"0-100 km/h: {(_t100 > 0 ? _t100.ToString("F1") : "never")} s\n" +
                $"0-150 km/h: {(_t150 > 0 ? _t150.ToString("F1") : "never")} s\n" +
                $"0-200 km/h: {(_t200 > 0 ? _t200.ToString("F1") : "never")} s\n" +
                $"0-250 km/h: {(_t250 > 0 ? _t250.ToString("F1") : "never")} s\n" +
                $"max lateral G: {_maxLatG:F2}\n" +
                $"avg slip: {(_samples > 0 ? _sumSlip / _samples : 0f):F3}\n" +
                $"drift time: {_driftTime:F1} s\n" +
                $"energy active: {_energyActiveTime:F1} s ({(_clock > 0f ? _energyActiveTime / _clock * 100f : 0f):F0}% of run, {_energyActivations} bursts — target 20-30%)\n" +
                $"airborne samples: {_airborneSamples}/{_samples}\n" +
                $"best lap: {(lap != null && !float.IsPositiveInfinity(lap.BestLapTime) ? lap.BestLapTime.ToString("F2") + " s" : "n/a")}\n" +
                $"last lap: {(lap != null ? lap.LastLapTime.ToString("F2") + " s" : "n/a")}\n";
            File.WriteAllText(RootPath("rq_feel_summary.txt"), summary);
            Debug.Log("[PROBE] DONE — wrote rq_feel_telemetry.csv + rq_feel_summary.txt\n" + summary);

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            enabled = false;
        }
    }
}
