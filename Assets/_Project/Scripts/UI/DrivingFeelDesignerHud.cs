using UnityEngine;
using UnityEngine.InputSystem;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// In-play Driving Feel Designer — live sliders + English tooltips (F4 toggle).
    /// Pair with TelemetryOverlay (F3). See docs/design-feel.md.
    /// </summary>
    public class DrivingFeelDesignerHud : MonoBehaviour
    {
        [SerializeField] private DrivingFeelProfileApplier _applier;
        [SerializeField] private DrivingFeelProfile _profile;
        [SerializeField] private bool _visible = true;

        private Vector2 _scroll;
        private bool _showPower = true;
        private bool _showSteer = true;
        private bool _showGrip = true;
        private bool _showWeight = true;
        private bool _showSuspension = true;
        private bool _showVisual = true;
        private bool _showMachine = true;
        private bool _showCamera = true;

        private GUIStyle _header;
        private GUIStyle _tip;

        private void Awake()
        {
            if (Application.isMobilePlatform)
                _visible = false;
            if (_applier == null)
            {
                var car = GameObject.Find("PlayerCar");
                if (car != null) _applier = car.GetComponent<DrivingFeelProfileApplier>();
            }

            if (_profile == null && _applier != null)
                _profile = _applier.Profile;

            // Snapshot the profile as it loaded, so "Restore defaults" always has a
            // clean baseline to return to (remember: ScriptableObject edits during Play
            // persist to the asset — without this snapshot there's no way back).
            if (_profile != null) _defaultsJson = JsonUtility.ToJson(_profile);
        }

        private const int PresetSlots = 6;
        private const string PresetKeyPrefix = "rq_feel_preset_";
        private string _defaultsJson;
        private string _statusMsg = "";
        private float _statusUntil;

        private static string SlotKey(int n) => PresetKeyPrefix + n;
        private static bool SlotFilled(int n) => PlayerPrefs.HasKey(SlotKey(n));

        private void SavePreset(int n)
        {
            if (_profile == null) return;
            PlayerPrefs.SetString(SlotKey(n), JsonUtility.ToJson(_profile));
            PlayerPrefs.Save();
            Flash($"Saved current setup to preset {n}");
        }

        private void LoadPreset(int n)
        {
            string json = PlayerPrefs.GetString(SlotKey(n), "");
            if (string.IsNullOrEmpty(json)) { Flash($"Preset {n} is empty"); return; }
            ApplyJsonToProfile(json);
            Flash($"Loaded preset {n}");
        }

        private void RestoreDefaults()
        {
            if (string.IsNullOrEmpty(_defaultsJson)) return;
            ApplyJsonToProfile(_defaultsJson);
            Flash("Restored the setup from when Play started");
        }

        /// <summary>THE reference racing setup — the exact numbers the game was tuned
        /// with (captured 2026-07-06 before slider drift). "Restore defaults" only goes
        /// back to Play-start, which can itself be drifted; this goes back to TRUTH.</summary>
        private void FactoryRacingSetup()
        {
            if (_profile == null) return;
            _profile.maxSpeedMs = 299.99f / 3.6f;
            _profile.accelerationForce = 26f;
            _profile.brakeForce = 34f;
            _profile.throttleResponse = 6.2f;
            _profile.arcadeDriveGain = 0.88f;
            _profile.maxSteerAngle = 36f;
            _profile.steerResponse = 20f;
            _profile.steerInputExponent = 1f;
            _profile.highSpeedSteerReduction = 0.82f;
            ApplyProfile();
            Flash("FACTORY racing setup applied (the original tuning)");
        }

        /// <summary>Overwrite the live profile's fields from JSON, then push it back
        /// through the applier so the car, camera and visuals all re-apply at once.</summary>
        private void ApplyJsonToProfile(string json)
        {
            if (_profile == null) return;
            JsonUtility.FromJsonOverwrite(json, _profile);
            if (_applier != null) _applier.Profile = _profile; // setter re-applies everything
            else ApplyProfile();
        }

        private void Flash(string msg)
        {
            _statusMsg = msg;
            _statusUntil = Time.unscaledTime + 2.5f;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f4Key.wasPressedThisFrame) _visible = !_visible;

            // FEEL LAB entry from the main menu — opens the tuner without F4 (phone!)
            if (RacingProject.GameFlow.GameSession.FeelLabRequested)
            {
                _visible = true;
                RacingProject.GameFlow.GameSession.FeelLabRequested = false;
            }
        }

        private void OnGUI()
        {
            if (!_visible || _profile == null) return;

            _header ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.55f, 0.92f, 1f) }
            };
            _tip ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                wordWrap = true,
                normal = { textColor = new Color(0.75f, 0.78f, 0.82f) }
            };

            const float w = 360f;
            float h = Screen.height - 28f;
            var panel = new Rect(Screen.width - w - 10f, 10f, w, h);
            GUI.Box(panel, GUIContent.none);

            GUILayout.BeginArea(new Rect(panel.x + 8f, panel.y + 8f, panel.width - 16f, panel.height - 16f));
            GUILayout.Label("Driving Feel Designer  (F4)", _header);
            GUILayout.Label("F3 = telemetry · live changes while playing", _tip);
            GUILayout.Space(4f);

            DrawPresetBar();

            _scroll = GUILayout.BeginScrollView(_scroll);

            _showPower = DrawFoldout(_showPower, "Power & Speed");
            if (_showPower)
            {
                _profile.maxSpeedMs = SliderKmh("Max speed", _profile.maxSpeedMs, 80f, 300f,
                    "Speed ceiling. Higher = more wild machine at the limit.");
                _profile.accelerationForce = Slider("Acceleration / burst", _profile.accelerationForce, 12f, 48f,
                    "Power burst — RC buggy punch.");
                _profile.brakeForce = Slider("Braking", _profile.brakeForce, 15f, 55f,
                    "Brake strength. Higher = sharper stops.");
                _profile.throttleResponse = Slider("Throttle response", _profile.throttleResponse, 2f, 12f,
                    "How fast throttle reaches full — 1:1 like a controller.");
                _profile.arcadeDriveGain = Slider("Arcade thrust", _profile.arcadeDriveGain, 0.3f, 1.4f,
                    "Extra chassis push beyond wheel torque.");
            }

            _showSteer = DrawFoldout(_showSteer, "Steering");
            if (_showSteer)
            {
                _profile.maxSteerAngle = Slider("Max angle (deg)", _profile.maxSteerAngle, 18f, 42f,
                    "Sharp turns vs stability.");
                _profile.steerResponse = Slider("Steer response", _profile.steerResponse, 6f, 28f,
                    "How fast the wheel turns — higher = RC remote feel.");
                _profile.steerInputExponent = Slider("Input curve", _profile.steerInputExponent, 0.6f, 1.3f,
                    "<1 = soft center; >1 = sharp at full lock.");
                _profile.highSpeedSteerReduction = Slider("High-speed reduction", _profile.highSpeedSteerReduction, 0.5f, 1f,
                    "How much steering fades near 200 km/h.");
            }

            _showGrip = DrawFoldout(_showGrip, "Grip & Drift");
            if (_showGrip)
            {
                _profile.frontGrip = Slider("Front grip", _profile.frontGrip, 1f, 2.2f,
                    "Turn-in bite.");
                _profile.rearGrip = Slider("Rear grip", _profile.rearGrip, 1f, 2.2f,
                    "Rear stability / oversteer control.");
                _profile.surfaceGripScale = Slider("Surface grip", _profile.surfaceGripScale, 0.9f, 2f,
                    "Global grip multiplier on track.");
                _profile.driftGripMultiplier = Slider("Drift grip", _profile.driftGripMultiplier, 0.1f, 0.8f,
                    "Lower = longer slides.");
                _profile.powerSteerCoupling = Slider("Traction budget", _profile.powerSteerCoupling, 0.3f, 1.2f,
                    "How much throttle is cut in fast corners.");
            }

            _showWeight = DrawFoldout(_showWeight, "Weight & Stability");
            if (_showWeight)
            {
                _profile.mass = Slider("Mass (kg)", _profile.mass, 1200f, 2400f,
                    "Heavy = planted; light = bouncy.");
                _profile.centerOfMassY = Slider("Center of mass Y", _profile.centerOfMassY, -0.8f, -0.2f,
                    "Lower = less rollover.");
                _profile.linearDamping = Slider("Linear damping", _profile.linearDamping, 0.02f, 0.8f,
                    "High = glued; low = rolls freely.");
                _profile.angularDamping = Slider("Angular damping", _profile.angularDamping, 0.3f, 2.5f,
                    "High = stable; low = wild rotation.");
                _profile.downforce = Slider("Downforce", _profile.downforce, 0f, 35f,
                    "Aero push — sticks at speed.");
            }

            _showSuspension = DrawFoldout(_showSuspension, "Suspension (wheels)");
            if (_showSuspension)
            {
                _profile.suspensionSpring = Slider("Spring", _profile.suspensionSpring, 25000f, 55000f,
                    "Stiffness — higher = bouncier.");
                _profile.suspensionDamper = Slider("Damper", _profile.suspensionDamper, 3000f, 9000f,
                    "Damping — lower = RC bounce.");
                _profile.suspensionDistance = Slider("Travel", _profile.suspensionDistance, 0.28f, 0.48f,
                    "Suspension travel length.");
                _profile.suspensionTarget = Slider("Rest ratio", _profile.suspensionTarget, 0.32f, 0.55f,
                    "Ride height at rest.");
            }

            _showVisual = DrawFoldout(_showVisual, "Visual bounce");
            if (_showVisual)
            {
                _profile.bodyBounce = Slider("Body bounce", _profile.bodyBounce, 0f, 0.7f,
                    "Body bob — springy look.");
                _profile.bodyRollGain = Slider("Roll gain", _profile.bodyRollGain, 1f, 5f,
                    "Lean in corners.");
                _profile.bodyPitchGain = Slider("Pitch gain", _profile.bodyPitchGain, 1f, 4.5f,
                    "Lean under accel/brake.");
                _profile.visualOvershoot = Slider("Overshoot", _profile.visualOvershoot, 0f, 5f,
                    "Springs-on-buggy look beyond physics.");
            }

            _showMachine = DrawFoldout(_showMachine, "Speed machine layer");
            if (_showMachine)
            {
                _profile.machineStartSpeed01 = Slider("Start (0-1)", _profile.machineStartSpeed01, 0.35f, 0.75f,
                    "Speed % where wild machine kicks in.");
                _profile.machineAngularDampingDrop = Slider("Damping drop", _profile.machineAngularDampingDrop, 0f, 0.6f,
                    "Less angular stability at speed.");
                _profile.machineFovBonus = Slider("FOV bonus", _profile.machineFovBonus, 0f, 18f,
                    "Wider lens — speed illusion.");
                _profile.machineBlurBonus = Slider("Blur bonus", _profile.machineBlurBonus, 0f, 0.5f,
                    "Motion blur intensity.");
                _profile.machineTunnelBonus = Slider("Tunnel close", _profile.machineTunnelBonus, 0f, 4f,
                    "Camera creeps closer — tunnel feel.");
                _profile.machineLensDistortion = Slider("Lens warp", _profile.machineLensDistortion, 0f, 0.35f,
                    "Chromatic / depth warp.");
            }

            _showCamera = DrawFoldout(_showCamera, "Camera baseline");
            if (_showCamera)
            {
                _profile.cameraBaseFov = Slider("Base FOV", _profile.cameraBaseFov, 50f, 68f,
                    "FOV at low speed.");
                _profile.cameraFollowLag = Slider("Follow lag", _profile.cameraFollowLag, 6f, 18f,
                    "Chase delay — drone feel.");
                _profile.cameraRotationLag = Slider("Rotation lag", _profile.cameraRotationLag, 5f, 16f,
                    "Rotation smoothing.");
            }

            GUILayout.EndScrollView();

            if (_applier != null)
            {
                float m = _applier.MachineLayer01;
                GUILayout.Label($"Machine layer: {m:P0}  ·  {_applier.GetComponent<VehicleController>()?.CurrentSpeed * 3.6f:F0} km/h", _tip);
            }

            if (GUILayout.Button("Apply Now"))
                ApplyProfile();

            GUILayout.EndArea();
        }

        /// <summary>Preset section: save the current tuning to a numbered slot, load any
        /// saved slot back to compare, and restore the Play-start baseline. Slots persist
        /// across sessions via PlayerPrefs.</summary>
        private void DrawPresetBar()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("PRESETS", _header);
            GUILayout.Label("Save the current feel to a slot, load one back to compare.", _tip);

            // Save row
            GUILayout.BeginHorizontal();
            GUILayout.Label("Save →", _tip, GUILayout.Width(46f));
            for (int n = 1; n <= PresetSlots; n++)
                if (GUILayout.Button(n.ToString(), GUILayout.Height(24f)))
                    SavePreset(n);
            GUILayout.EndHorizontal();

            // Load row — filled slots are bright, empty ones dim
            GUILayout.BeginHorizontal();
            GUILayout.Label("Load →", _tip, GUILayout.Width(46f));
            var prevColor = GUI.color;
            for (int n = 1; n <= PresetSlots; n++)
            {
                bool filled = SlotFilled(n);
                GUI.color = filled ? new Color(0.6f, 1f, 0.7f) : new Color(0.5f, 0.5f, 0.55f);
                if (GUILayout.Button(filled ? n + "●" : n + "·", GUILayout.Height(24f)) && filled)
                    LoadPreset(n);
            }
            GUI.color = prevColor;
            GUILayout.EndHorizontal();

            if (GUILayout.Button("↺  Restore defaults (Play-start setup)", GUILayout.Height(24f)))
                RestoreDefaults();
            if (GUILayout.Button("★  FACTORY racing setup (the original tuning)", GUILayout.Height(24f)))
                FactoryRacingSetup();

            if (Time.unscaledTime < _statusUntil && !string.IsNullOrEmpty(_statusMsg))
            {
                var s = new GUIStyle(_tip) { normal = { textColor = new Color(1f, 0.85f, 0.4f) } };
                GUILayout.Label(_statusMsg, s);
            }
            GUILayout.EndVertical();
            GUILayout.Space(4f);
        }

        private void ApplyProfile()
        {
            if (_profile == null) return;
            if (_applier != null)
            {
                _applier.Profile = _profile;
                return;
            }

            var car = GameObject.Find("PlayerCar");
            if (car == null) return;
            var vc = car.GetComponent<VehicleController>();
            var vis = car.GetComponent<VehicleSuspensionVisual>();
            _profile.ApplyBaseline(vc, vis);
        }

        private static bool DrawFoldout(bool state, string title)
        {
            state = GUILayout.Toggle(state, title, EditorLikeFoldout());
            return state;
        }

        private static GUIStyle EditorLikeFoldout()
        {
            return new GUIStyle(GUI.skin.toggle) { fontStyle = FontStyle.Bold };
        }

        private float Slider(string label, float value, float min, float max, string tip)
        {
            GUILayout.Label(label, _header);
            if (!string.IsNullOrEmpty(tip)) GUILayout.Label(tip, _tip);
            float v = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label($"{v:F2}", _tip);
            if (!Mathf.Approximately(v, value))
            {
                ApplyProfile();
                return v;
            }
            return value;
        }

        private float SliderKmh(string label, float ms, float minKmh, float maxKmh, string tip)
        {
            float kmh = ms * 3.6f;
            kmh = Slider(label, kmh, minKmh, maxKmh, tip);
            return kmh / 3.6f;
        }
    }
}
