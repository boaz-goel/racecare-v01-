using UnityEngine;
using RacingProject.Data;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>Player choices that persist across scenes (in-memory for the session).</summary>
    public static class GameSession
    {
        public static VehicleArchetype SelectedArchetype { get; set; } = VehicleArchetype.GTHybrid;
        public static bool UseTiltSteer { get; set; }

        // ---- player settings (persisted) ----
        private const string SensKey = "rq_steer_sens", CamKey = "rq_cam_height", VolKey = "rq_volume";

        /// <summary>Steering sensitivity multiplier for touch + tilt (0.6 chill – 1.6 twitchy).</summary>
        public static float SteerSensitivity
        {
            get => PlayerPrefs.GetFloat(SensKey, 1f);
            set { PlayerPrefs.SetFloat(SensKey, Mathf.Clamp(value, 0.6f, 1.6f)); }
        }

        /// <summary>DRONE FLOAT (Boaz: "feel like a drone is chasing me, a tiny delay"):
        /// 0 = snappy/rigid follow, 1 = very floaty trailing drone. Default 0.2 = just a
        /// hint of lag — 0.55 was "too much movement" (Boaz phone test). Purely camera
        /// feel — never affects driving. The Feel-Tuner bar will drive this live later.</summary>
        public static float CameraFloat
        {
            get => PlayerPrefs.GetFloat("rq_cam_float", 0.2f);
            set { PlayerPrefs.SetFloat("rq_cam_float", Mathf.Clamp01(value)); }
        }

        /// <summary>ANIMATION AMOUNT (Boaz: cosmetic liveliness bar) — scales the car's
        /// VISUAL body bounce/pitch/roll/secondary motion only. 0 = still, 1 = current,
        /// 2 = wild. Never touches grip or handling (see the animation cosmetic rule).</summary>
        public static float AnimationAmount
        {
            get => PlayerPrefs.GetFloat("rq_anim_amount", 1f);
            set { PlayerPrefs.SetFloat("rq_anim_amount", Mathf.Clamp(value, 0f, 2f)); }
        }

        /// <summary>Chase camera height scale: 0.8 low & cinematic, 1 default, 1.3 high overview.</summary>
        public static float CameraHeightScale
        {
            get => PlayerPrefs.GetFloat(CamKey, 1f);
            set { PlayerPrefs.SetFloat(CamKey, Mathf.Clamp(value, 0.7f, 1.6f)); }
        }

        /// <summary>HELI CAM (Boaz): the broadcast-chopper POV from the finish cinematic,
        /// available as a REGULAR driving camera — high behind the car, floaty follow,
        /// lazy banked roll, fisheye. Cycled via the CAM button (LOW→MID→HIGH→FAR→HELI).</summary>
        public static bool UseHeliCam
        {
            get => PlayerPrefs.GetInt("rq_cam_heli", 0) == 1;
            set => PlayerPrefs.SetInt("rq_cam_heli", value ? 1 : 0);
        }

        /// <summary>Chase camera DISTANCE scale — the FAR preset (Boaz's favorite editor
        /// angle: pulled back, whole playfield readable, great game feel).</summary>
        public static float CameraDistScale
        {
            get => PlayerPrefs.GetFloat("rq_cam_dist", 1f);
            set { PlayerPrefs.SetFloat("rq_cam_dist", Mathf.Clamp(value, 0.8f, 1.8f)); }
        }

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(VolKey, 1f);
            set
            {
                PlayerPrefs.SetFloat(VolKey, Mathf.Clamp01(value));
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }

        public static void ApplyAudioSettings() => AudioListener.volume = MasterVolume;

        /// <summary>Set by the menu's FEEL LAB button: the race opens with the Driving
        /// Feel Designer visible (no F4 needed — works on phone too).</summary>
        public static bool FeelLabRequested { get; set; }

        /// <summary>FREE RIDE mode: cruise the track alone with no opponents. When true,
        /// RaceModeController deactivates the baked bot cars at scene load. Default false
        /// = RACE THE BOTS (compete). Chosen in the garage; persists.</summary>
        public static bool FreeRide
        {
            get => PlayerPrefs.GetInt("rq_free_ride", 0) == 1;
            set => PlayerPrefs.SetInt("rq_free_ride", value ? 1 : 0);
        }

        /// <summary>X-10 AUTOPILOT: the test-lab prototype drives the player car — full
        /// races hands-free (soak tests, LAN demos, TEST_LAB §7D difficulty calibration).
        /// A lab tool in the FEEL LAB tradition, not a competitive feature: autopilot
        /// results are labeled and never touch the player's own leaderboard entries.</summary>
        public static bool BotPilot
        {
            get => PlayerPrefs.GetInt("rq_bot_pilot", 0) == 1;
            set => PlayerPrefs.SetInt("rq_bot_pilot", value ? 1 : 0);
        }

        /// <summary>Top-speed difficulty tier (Boaz): Easy 200/300 km/h, Medium 250/350,
        /// Hard 300/400 (regular/turbo). Chosen on the main menu; persists.</summary>
        public static Difficulty Difficulty
        {
            get => (Difficulty)PlayerPrefs.GetInt("rq_difficulty", (int)Difficulty.Medium);
            set => PlayerPrefs.SetInt("rq_difficulty", (int)value);
        }

        /// <summary>The track (scene) the player chose to race — picked in the garage
        /// (Boaz 2026-08-03: "let me drive all the roads"). Defaults to a real baked track,
        /// NOT the old ugly Prototype scene. StartRace loads this instead of the fixed
        /// raceScene.</summary>
        public static string SelectedTrack
        {
            get => PlayerPrefs.GetString("rq_track", "Race_StaticAlley");
            set => PlayerPrefs.SetString("rq_track", value);
        }

        /// <summary>Race length in laps, picked in the garage (Boaz 2026-08-03).
        /// LapTracker reads this at Awake, overriding the per-scene default.</summary>
        public static int RaceLaps
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("rq_race_laps", 3), 1, 9);
            set => PlayerPrefs.SetInt("rq_race_laps", Mathf.Clamp(value, 1, 9));
        }

        /// <summary>Garage car pick (CarCatalog index) — look + physics in one choice.</summary>
        public static int SelectedCarIndex
        {
            get => PlayerPrefs.GetInt("rq_car_idx", 0);
            set
            {
                PlayerPrefs.SetInt("rq_car_idx", value);
                SelectedArchetype = CarCatalog.Cars[
                    Mathf.Clamp(value, 0, CarCatalog.Cars.Length - 1)].Archetype;
            }
        }

        public static VehicleData CreateRuntimeVehicleData()
        {
            var settings = GameFlowSettings.Instance;
            if (settings == null) return null;

            var source = settings.GetVehicleData(SelectedArchetype);
            if (source == null) return null;

            var runtime = Object.Instantiate(source);
            runtime.name = source.name + "_Runtime";

            // small honest per-car gaps from the garage catalog
            var car = CarCatalog.Selected;
            runtime.maxSpeed *= car.SpeedMul;
            runtime.accelerationForce *= car.AccelMul;
            runtime.driftGripMultiplier *= car.DriftGripMul;

            if (settings.realisticTuning != null)
            {
                runtime.maxSpeed = settings.realisticTuning.maxSpeed;
                runtime.accelerationForce = settings.realisticTuning.accelerationForce;
                runtime.highSpeedSteerReduction = settings.realisticTuning.highSpeedSteerReduction;
                runtime.driftGripMultiplier = settings.realisticTuning.driftGripMultiplier;
            }
            else
            {
                runtime.maxSpeed = RealisticControlBaseline.MaxSpeedMs;
                runtime.accelerationForce = RealisticControlBaseline.AccelerationForce;
            }

            // DIFFICULTY (Boaz, main menu) — the chosen tier is the final word on top
            // speed, win or lose against whatever tuning asset is active. Turbo cap is
            // always regular + 100 km/h, so the burst always feels like the same kick.
            // The SAME stamp runs again inside DrivingFeelProfile.ApplyBaseline, so the
            // profile re-assert by VehicleStabilityGuarantee (exec order 50, AFTER this
            // bootstrap's Start) can't quietly clobber the tier — it was doing exactly
            // that, which is why difficulty "did nothing" on device.
            DifficultyTuning.ApplyTo(runtime, Difficulty);

            return runtime;
        }

        public static void ApplyToPlayerCar(VehicleController controller)
        {
            if (controller == null) return;
            var data = CreateRuntimeVehicleData();
            if (data != null)
                controller.ApplyVehicleData(data);
        }
    }
}
