using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.GameFlow;

namespace RacingProject.UI
{
    /// <summary>
    /// Phone controls, all scenarios:
    ///  A) Touch: slide-to-steer zone (left thumb) + THE REMOTE (right thumb) + DRIFT.
    ///  B) Tilt: steering by tilting the phone (menu toggle) — the steer zone hides.
    ///  C) AUTO gas: small toggle — throttle is always on, brake overrides; great for kids.
    ///  Gamepad connected = all touch UI yields.
    ///
    /// THE REMOTE (Boaz's unified controller): one tall vertical bar owns ALL forward/back
    /// control on a single thumb axis — the slot-car / RC-trigger model:
    ///   · top zone   → NITRO (fires when the energy battery is FULL; greyed & inert else)
    ///   · upper half → throttle, scaling with thumb height
    ///   · MIDDLE LINE→ coast (a small dead zone; releasing the thumb springs back here)
    ///   · lower half → brake, deeper = harder
    /// This folds the old scattered GAS pedal + BRAKE + ENERGY buttons (unreachable on the
    /// phone) into the one zone the thumb already rests on. The old three-button PEDALS
    /// scheme is still available via the CTRL toggle for side-by-side feel comparison.
    ///
    /// TRUE multitouch: fingers are polled from the Input System Touchscreen every frame
    /// (IMGUI events collapse touches into one mouse — the old version couldn't steer
    /// and accelerate at the same time, and its legacy Input calls crashed on device).
    /// </summary>
    public class MobileTouchDriveHud : MonoBehaviour
    {
        public static float TouchThrottle { get; private set; }
        public static float TouchSteer { get; private set; }
        public static bool TouchDrift { get; private set; }
        public static bool TouchEnergy { get; private set; }
        /// <summary>Analog drift from thumb LIFT height in the steer zone [0,1] (Boaz's
        /// combined scheme: X = steer, raise the thumb = drift, height = intensity).</summary>
        public static float TouchDriftAmount { get; private set; }

        [SerializeField] private bool _forceVisibleInEditor;

        private const string AutoGasPref = "rq_auto_gas";
        private const string WheelPref = "rq_steer_wheel";
        private const string RemotePref = "rq_remote_ctrl";
        private bool _autoGas;
        private bool _wheelMode;          // vertical-drag steering wheel (Boaz)
        private bool _remoteMode = true;  // THE REMOTE vs legacy three-button PEDALS
        private int _steerFingerId = -1;
        private float _steerThumbX;
        private float _steerThumbY;       // bar mode: lift height feeds analog drift
        private float _steerAnchorY;      // wheel mode: drag distance from first touch
        private int _gasFingerId = -1;    // analog pedal: the finger that owns the gas
        private int _remoteFingerId = -1; // the finger that owns the Remote bar
        private float _remoteValue;       // last longitudinal value for the draw [-1..1]
        private bool _tiltEnabled;
        private GUIStyle _btnStyle;
        private GUIStyle _smallStyle;
        private RacingProject.Vehicle.VehicleController _playerVc; // for the ENERGY fill

        // ANALOG GAS PEDAL (Boaz): only the TOP band of the pedal is 100% throttle —
        // holding flat-out means deliberately keeping the thumb high. That's the skill.
        private const float FullThrottleBand = 0.15f;
        // Top fraction of the gas pedal that fires nitro (no need to lift thumb)
        private const float PedalNitroZone = 0.22f;

        // THE REMOTE geometry (fractions of the bar height, measured 0 bottom → 1 top):
        private const float RemoteDead = 0.05f;      // half dead-zone around the middle line
        private const float RemoteNitroLine = 0.78f; // above this = the nitro zone (widened — was too thin to hit reliably)
        // Coast line sits low (was dead center) — throttle gets the big zone, brake stays small.
        private const float RemoteMidLine = 0.22f;   // fraction of height, measured 0 bottom → 1 top

        private Rect _gasRect, _brakeRect, _driftRect, _energyRect, _steerRect, _autoRect, _camRect,
            _steerModeRect, _ctrlModeRect, _remoteRect;
        private Rect _steerHitRect;       // steer ACQUISITION area: visual zone extended to the
                                          // physical screen corner — no dead strip at the edge.
        private Rect _resetRect;          // RESET button — the phone has no R key, so the
                                          // rescue system was unreachable on device.

        // SETTINGS PANEL (Boaz: one ⚙ button holding steer/camera/ctrl/auto): the
        // four toggles moved off the play screen into a modal panel. While open,
        // driving input is zeroed and only the panel receives taps.
        private bool _settingsOpen;
        private Rect _gearRect, _settingsPanelRect, _closeRect, _smokeRect;

        // WEB-STYLE stripes for the nitro barber-pole (seamless diagonal bands)
        private static Texture2D _stripeTex;
        private static Texture2D StripeTex()
        {
            if (_stripeTex != null) return _stripeTex;
            const int S = 64;
            _stripeTex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // 45° bands, soft edges, seamless tiling
                float band = Mathf.Repeat((x + y) / (float)S * 2f, 1f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(band * 2f, 1f));
                px[y * S + x] = new Color(1f, 1f, 1f, a * 0.9f);
            }
            _stripeTex.SetPixels32(px);
            _stripeTex.Apply();
            return _stripeTex;
        }

        // WHEEL-mode responsiveness: micro-lifts (finger bounce, ~0.1s) must not yank
        // the wheel to zero mid-corner, and re-grabbing continues from the current
        // angle like a real rim. Visual rotation is smoothed separately from input.
        private float _wheelRawDrag;      // last raw drag [-1,1], pre-curve
        private float _steerHoldUntil;    // grace window after the finger vanishes
        private float _steerHeldVal;      // steer held through the grace window
        private float _wheelVisualRot;    // smoothed wheel graphic rotation (degrees)

        // Off-track / wrong-way monitor (drives the RESET warning banner).
        private RacingProject.Track.TrackPathWaypoints _path;
        private Rigidbody _playerRb;
        private float _offTrackTimer, _statusClock;
        private bool _offTrack, _wrongWay;

        public static void Ensure()
        {
            if (FindAnyObjectByType<MobileTouchDriveHud>() != null) return;
            var go = new GameObject("MobileTouchDriveHud");
            go.AddComponent<MobileTouchDriveHud>();
        }

        private void Start()
        {
            _autoGas = PlayerPrefs.GetInt(AutoGasPref, 0) == 1;
            // BAR is the new default: it carries the lift-to-drift scheme (horizontal
            // thumb = steer, raising the thumb = analog drift). WHEEL/TILT still cycle.
            _wheelMode = PlayerPrefs.GetInt(WheelPref, 0) == 1;
            _remoteMode = PlayerPrefs.GetInt(RemotePref, 1) == 1; // Remote on by default
            EnableTiltSensor();
        }

        /// <summary>
        /// THE TILT BUG: Input System sensors ship DISABLED — without EnableDevice the
        /// accelerometer silently reads nothing on the phone. Enable once, re-check later
        /// (the device can appear a frame or two after startup on some Androids).
        /// </summary>
        private void EnableTiltSensor()
        {
            var acc = UnityEngine.InputSystem.Accelerometer.current;
            if (acc != null && !_tiltEnabled)
            {
                // fully qualified: the project's own RacingProject.InputSystem namespace
                // shadows the Unity class name here
                UnityEngine.InputSystem.InputSystem.EnableDevice(acc);
                _tiltEnabled = true;
            }
        }

        private void Update()
        {
            if (!ShouldShow() || Gamepad.current != null)
            {
                TouchThrottle = 0f;
                TouchSteer = 0f;
                TouchDrift = false;
                TouchEnergy = false;
                TouchDriftAmount = 0f;
                _steerFingerId = -1;
                _gasFingerId = -1;
                _remoteFingerId = -1;
                _remoteValue = 0f;
                return;
            }

            LayoutRects();

            // Settings panel owns the screen: driving input dies, only panel taps count.
            if (_settingsOpen)
            {
                TouchThrottle = 0f;
                TouchSteer = 0f;
                TouchDrift = false;
                TouchEnergy = false;
                TouchDriftAmount = 0f;
                _steerFingerId = -1;
                _gasFingerId = -1;
                _remoteFingerId = -1;
                _remoteValue = 0f;
                HandleSettingsPanel();
                return;
            }

            bool brake = false, drift = false, energy = false;
            bool gasActive = false;
            float gasAmount = 0f;
            bool remoteActive = false, remoteNitro = false;
            float longitudinal = 0f; // Remote: +throttle / −brake
            bool steerActive = false;
            float steer = 0f;
            float driftAmount = 0f;
            bool autoTapped = false;

            var ts = Touchscreen.current;
            if (ts != null)
            {
                foreach (var touch in ts.touches)
                {
                    var phase = touch.phase.ReadValue();
                    if (phase == UnityEngine.InputSystem.TouchPhase.None ||
                        phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                        phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                        continue;

                    Vector2 p = touch.position.ReadValue();
                    Vector2 gui = new Vector2(p.x, Screen.height - p.y); // GUI space (y down)
                    int id = touch.touchId.ReadValue();
                    bool began = phase == UnityEngine.InputSystem.TouchPhase.Began;
                    bool handled = false;

                    if (_remoteMode)
                    {
                        // THE REMOTE owns longitudinal: the finger that lands on the bar
                        // keeps it while held (mid-corner precision must not drop because
                        // the thumb wandered a few px sideways).
                        if (began && _remoteRect.Contains(gui)) _remoteFingerId = id;
                        if (_remoteFingerId == id)
                        {
                            longitudinal = LongitudinalFromRemote(gui.y, out remoteNitro);
                            remoteActive = true;
                            handled = true;
                        }
                    }
                    else
                    {
                        // Legacy PEDALS: analog GAS pedal + BRAKE + ENERGY buttons.
                        if (began && _gasRect.Contains(gui)) { _gasFingerId = id; _gasAnchorX = gui.x; }
                        if (_gasFingerId == id)
                        {
                            float pedalT = (_gasRect.yMax - gui.y) / Mathf.Max(1f, _gasRect.height);
                            if (pedalT > 1f - PedalNitroZone) energy = true;
                            // SLIDE LEFT TO BOOST — without ever leaving the gas.
                            if (SlidUpForBoost(gui.x)) energy = true;
                            gasAmount = ThrottleFromPedal(gui.y); gasActive = true; handled = true;
                        }
                        else if (_brakeRect.Contains(gui)) { brake = true; handled = true; }
                        else if (_energyRect.Contains(gui)) { energy = true; handled = true; }
                    }

                    if (!handled)
                    {
                        // Steer finger is STICKY like THE REMOTE: the finger that lands in
                        // the zone keeps steering while held, even if it slides past the
                        // zone edge mid-turn (full-left drags the thumb to the bezel —
                        // dropping to zero there is exactly the "left side doesn't work"
                        // bug). SteerFromX clamps, so values stay in range.
                        if (began && !GameSession.UseTiltSteer && _steerHitRect.Contains(gui)
                            && !_driftRect.Contains(gui)) // drift button overlaps the zone in WHEEL mode — it wins new taps
                        {
                            _steerFingerId = id;
                            // WHEEL: re-grab continues from the wheel's CURRENT angle (real
                            // rim behaviour) — anchoring at the finger made every re-grab
                            // snap the wheel back to zero.
                            _steerAnchorY = gui.y + (_wheelMode
                                ? _wheelRawDrag * _steerRect.height * 0.34f : 0f);
                        }
                        if (!GameSession.UseTiltSteer && _steerFingerId == id)
                        {
                            steer = _wheelMode ? SteerFromDrag(gui.y) : SteerFromX(gui.x);
                            if (!_wheelMode) driftAmount = DriftFromLift(gui.y);
                            _steerThumbX = gui.x;
                            _steerThumbY = gui.y;
                            steerActive = true;
                        }
                        else if (_driftRect.Contains(gui)) drift = true;
                        else if (_autoRect.Contains(gui) && began) autoTapped = true;
                        else if (_gearRect.Contains(gui) && began) _settingsOpen = true;
                        else if (_resetRect.Contains(gui) && began) TapReset();
                    }
                }
            }
            else if (Application.isEditor && Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                // Editor preview with the mouse (single pointer).
                Vector2 gui = Mouse.current.position.ReadValue();
                gui.y = Screen.height - gui.y;
                bool handled = false;
                if (_remoteMode)
                {
                    if (_remoteRect.Contains(gui))
                    {
                        longitudinal = LongitudinalFromRemote(gui.y, out remoteNitro);
                        remoteActive = true;
                        handled = true;
                    }
                }
                else
                {
                    if (_gasRect.Contains(gui))
                    {
                        if (Mouse.current.leftButton.wasPressedThisFrame) _gasAnchorX = gui.x;
                        if (SlidUpForBoost(gui.x)) energy = true;
                        float pedalT = (_gasRect.yMax - gui.y) / Mathf.Max(1f, _gasRect.height);
                        if (pedalT > 1f - PedalNitroZone) energy = true;
                        gasAmount = ThrottleFromPedal(gui.y); gasActive = true; handled = true;
                    }
                    else if (_brakeRect.Contains(gui)) { brake = true; handled = true; }
                    else if (_energyRect.Contains(gui)) { energy = true; handled = true; }
                }
                if (!handled && !GameSession.UseTiltSteer && _steerHitRect.Contains(gui))
                {
                    if (Mouse.current.leftButton.wasPressedThisFrame) _steerAnchorY = gui.y;
                    steer = _wheelMode ? SteerFromDrag(gui.y) : SteerFromX(gui.x);
                    if (!_wheelMode) driftAmount = DriftFromLift(gui.y);
                    _steerThumbX = gui.x;
                    _steerThumbY = gui.y;
                    steerActive = true;
                }
            }

            // TILT STEERING: lean the phone = turn; harder lean = harder turn.
            if (GameSession.UseTiltSteer)
            {
                EnableTiltSensor(); // sensor may appear late on some devices
                var acc = UnityEngine.InputSystem.Accelerometer.current;
                if (acc != null)
                {
                    float ax = acc.acceleration.ReadValue().x;
                    if (Screen.orientation == ScreenOrientation.LandscapeRight) ax = -ax;
                    float t = Mathf.Clamp(ax * 2.4f * GameSession.SteerSensitivity, -1f, 1f);
                    if (Mathf.Abs(t) < 0.08f) t = 0f; // stable straight
                    if (t != 0f) { steer = t; steerActive = true; }
                }
            }

            if (!steerActive) _steerFingerId = -1;
            if (!gasActive) _gasFingerId = -1;
            if (!remoteActive) { _remoteFingerId = -1; _remoteValue = 0f; }
            if (autoTapped)
            {
                _autoGas = !_autoGas;
                PlayerPrefs.SetInt(AutoGasPref, _autoGas ? 1 : 0);
            }

            // Longitudinal throttle. Brake is a negative throttle (the vehicle reads it that way).
            float throttle;
            if (_remoteMode)
            {
                if (_autoGas)
                    // AUTO: always full unless the thumb is pulled below the middle line.
                    throttle = (remoteActive && longitudinal < 0f) ? longitudinal : 1f;
                else
                    throttle = remoteActive ? longitudinal : 0f;
                _remoteValue = throttle;
                // NITRO fires while the thumb is in the top zone AND the battery is full.
                energy = remoteActive && remoteNitro && EnergyUsable();
            }
            else
            {
                // ANALOG throttle: the pedal position IS the throttle. Brake overrides.
                if (_autoGas) throttle = brake ? -1f : 1f;
                else throttle = brake ? -1f : (gasActive ? gasAmount : 0f);
            }

            TouchThrottle = throttle;
            // WHEEL micro-lift grace: the touchscreen drops the finger for a frame or two
            // constantly — without this the wheel snapped to zero mid-corner ("stuck",
            // "doesn't follow my finger"). A deliberate release still centers after 0.15s.
            if (steerActive)
            {
                _steerHoldUntil = Time.time + 0.15f;
                _steerHeldVal = steer;
            }
            else if (_wheelMode && !GameSession.UseTiltSteer && Time.time < _steerHoldUntil)
            {
                steer = _steerHeldVal;
                steerActive = true;
            }
            else
            {
                _wheelRawDrag = 0f; // real release — next grab starts from center
            }

            // Smooth the wheel GRAPHIC toward the input (input itself is untouched) —
            // kills the visual stutter without adding control latency.
            _wheelVisualRot = Mathf.Lerp(_wheelVisualRot, (steerActive ? steer : 0f) * 100f,
                1f - Mathf.Exp(-18f * Time.deltaTime));

            TouchSteer = steerActive ? steer : 0f;
            TouchDriftAmount = steerActive ? driftAmount : 0f;
            // The lift gesture and the DRIFT button both count as "drifting".
            TouchDrift = drift || TouchDriftAmount > 0.05f;
            TouchEnergy = energy;

            UpdateTrackStatus();
        }

        /// <summary>Taps while the settings panel is open: toggles, CLOSE, or tap-outside.</summary>
        private void HandleSettingsPanel()
        {
            bool tap = false;
            Vector2 gui = default;
            var ts = Touchscreen.current;
            if (ts != null)
                foreach (var t in ts.touches)
                    if (t.press.wasPressedThisFrame)
                    {
                        Vector2 p = t.position.ReadValue();
                        gui = new Vector2(p.x, Screen.height - p.y);
                        tap = true;
                        break;
                    }
            if (!tap && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                gui = Mouse.current.position.ReadValue();
                gui.y = Screen.height - gui.y;
                tap = true;
            }
            if (!tap) return;

            if (_autoRect.Contains(gui))
            {
                _autoGas = !_autoGas;
                PlayerPrefs.SetInt(AutoGasPref, _autoGas ? 1 : 0);
                PlayerPrefs.Save();
            }
            else if (_camRect.Contains(gui)) CycleCameraAngle();
            else if (_steerModeRect.Contains(gui)) CycleSteerMode();
            else if (_ctrlModeRect.Contains(gui)) CycleControlMode();
            else if (_smokeRect.Contains(gui))
            {
                // The smoke tuner has to be reachable ON THE PHONE — that is the only
                // screen where you can actually judge the effect (Boaz 2026-08-03).
                SmokeDesignerHud.Ensure();
                SmokeDesignerHud.Requested = true;
                _settingsOpen = false;
            }
            else if (_closeRect.Contains(gui) || !_settingsPanelRect.Contains(gui))
                _settingsOpen = false;
        }

        /// <summary>Manual rescue from the HUD — same path as the keyboard R key, which
        /// does not exist on a phone (the whole "stuck off-road forever" bug).</summary>
        private void TapReset()
        {
            EnsurePlayerVc();
            var reset = _playerVc != null
                ? _playerVc.GetComponent<RacingProject.Vehicle.VehicleResetController>() : null;
            if (reset != null) reset.ResetVehicle("manual (touch)");
            _offTrackTimer = 0f;
        }

        /// <summary>
        /// Cheap 4Hz monitor: distance from the racing line → OFF TRACK (2s debounce);
        /// velocity against the track tangent → WRONG WAY. Both light up the RESET button
        /// and the warning banner.
        /// </summary>
        private void UpdateTrackStatus()
        {
            _statusClock += Time.deltaTime;
            if (_statusClock < 0.25f) return;
            _statusClock = 0f;

            EnsurePlayerVc();
            if (_playerVc == null) { _offTrack = _wrongWay = false; return; }
            if (_playerRb == null) _playerRb = _playerVc.GetComponent<Rigidbody>();
            if (_path == null) _path = FindFirstObjectByType<RacingProject.Track.TrackPathWaypoints>();
            if (_path == null || _path.Count < 2) { _offTrack = _wrongWay = false; return; }

            Vector3 pos = _playerVc.transform.position;
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < _path.Count; i++)
            {
                float d = (_path.GetCenter(i) - pos).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = i; }
            }

            // distance to the SEGMENT (not the sparse waypoint) so on-track between
            // waypoints never false-alarms
            Vector3 a = _path.GetCenter(best);
            Vector3 b = _path.GetCenter((best + 1) % _path.Count);
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 0.001f
                ? Mathf.Clamp01(Vector3.Dot(pos - a, ab) / ab.sqrMagnitude) : 0f;
            float dist = Vector3.ProjectOnPlane(pos - (a + ab * t), Vector3.up).magnitude;

            _offTrackTimer = dist > 12f ? _offTrackTimer + 0.25f : 0f;
            _offTrack = _offTrackTimer >= 2f;

            Vector3 vel = _playerRb != null ? _playerRb.linearVelocity : Vector3.zero;
            _wrongWay = vel.magnitude > 4f &&
                        Vector3.Dot(vel.normalized, _path.GetTangent(best).normalized) < -0.35f;
        }

        /// <summary>
        /// THE REMOTE mapping: thumb height on the bar → a longitudinal value in [-1,1]
        /// (+throttle above the middle line, −brake below it). A small dead zone straddles
        /// the middle so a resting thumb coasts. Throttle reaches 100% at the nitro line;
        /// above it stays 100% and (when the battery is full) fires the burst.
        /// </summary>
        private float LongitudinalFromRemote(float guiY, out bool inNitro)
        {
            float u = Mathf.Clamp01((_remoteRect.yMax - guiY) / Mathf.Max(1f, _remoteRect.height)); // 0 bottom → 1 top
            inNitro = u >= RemoteNitroLine;
            float upStart = RemoteMidLine + RemoteDead;
            float downStart = RemoteMidLine - RemoteDead;
            if (u > upStart)
                return Mathf.Clamp01((u - upStart) / Mathf.Max(0.001f, RemoteNitroLine - upStart)); // throttle 0..1
            if (u < downStart)
                return -Mathf.Clamp01((downStart - u) / Mathf.Max(0.001f, downStart));               // brake 0..-1
            return 0f; // coast
        }

        /// <summary>The battery can fire a burst whenever a charge is banked (or already bursting).</summary>
        /// <summary>Where the gas finger first landed, so a sideways stretch can be measured
        /// against it rather than against the pedal's own edges.</summary>
        private float _gasAnchorX;

        /// <summary>
        /// SLIDE THE GAS FINGER LEFT TO FIRE THE TURBO.
        ///
        /// Boaz, 2026-08-13: "I want to change how the turbo fires. Right now you always
        /// have to let go, lift your finger and press again, and sometimes it gets missed
        /// and that causes a slowdown and it's really annoying. I want a dynamic button —
        /// the player's finger is on the gas and he has turbo, he can stretch his finger
        /// left."
        ///
        /// He is describing a design fault, not a preference. The boost lived on its own
        /// button, so using it meant taking the finger OFF the throttle — the game asked you
        /// to lift off in order to accelerate. A missed re-press then cost real time, which
        /// is why it reads as unfair rather than merely fiddly.
        ///
        /// A lateral stretch from the same finger costs nothing: the gas is still held, the
        /// throttle value comes from the finger's Y and is untouched by this, and there is
        /// no window in which the car is coasting. Left specifically because the pedal sits
        /// at the right edge under the right thumb — inward is the only direction with room.
        ///
        /// The threshold scales with the screen: a fixed pixel count is a different physical
        /// distance on every device, and this gesture has to be big enough not to fire on
        /// the small sideways drift every thumb makes while pressing, and small enough to do
        /// mid-corner without losing the pedal.
        /// </summary>
        private bool SlidUpForBoost(float guiX)
        {
            if (!EnergyUsable()) return false;
            float threshold = Mathf.Max(38f, Screen.width * 0.045f);
            return (_gasAnchorX - guiX) > threshold;
        }

        private bool EnergyUsable()
        {
            EnsurePlayerVc();
            var b = _playerVc != null ? _playerVc.Energy : null;
            return b != null && (b.HasCharge || b.BurstActive);
        }

        private void EnsurePlayerVc()
        {
            if (_playerVc != null) return;
            var go = GameObject.Find("PlayerCar");
            if (go != null) _playerVc = go.GetComponent<RacingProject.Vehicle.VehicleController>();
        }

        /// <summary>
        /// ANALOG GAS PEDAL (legacy PEDALS mode): thumb height along the pedal = throttle.
        /// The bottom 6% is a dead zone, then linear up to the FULL band — only the top 15%
        /// of travel is 100%, so holding flat-out takes deliberate effort.
        /// </summary>
        private float ThrottleFromPedal(float guiY)
        {
            float t = Mathf.Clamp01((_gasRect.yMax - guiY) / Mathf.Max(1f, _gasRect.height));
            if (t < 0.06f) return 0f;
            return Mathf.Clamp01((t - 0.06f) / (1f - 0.06f - FullThrottleBand));
        }

        /// <summary>
        /// LIFT = DRIFT (Boaz's combined scheme, BAR mode): the bottom 35% of the steer
        /// zone is the pure-steering lane; raising the thumb above it drifts, and the
        /// HEIGHT of the lift is the intensity — half lift = partial drift, 85% of the
        /// zone = maximum. Height only, never duration.
        /// </summary>
        // Boaz iteration 4 (2026-08-10): "the drift must be the same size as the steering —
        // both need the same finger width." The panel is now two EQUAL lanes: bottom half =
        // pure steering, top half = drift, each ~15% of screen height — a full thumb each.
        // History: iteration 3 shrank the band to the top 16% because the band kept firing
        // accidentally — but that was when the panel was 46% of the screen and a steering
        // thumb wandered vertically across it. With the panel cut to 30%, the thumb's whole
        // travel fits one lane, so equal halves are both reachable AND safe.
        private const float DriftLiftStart = 0.50f;
        private const float DriftLiftRange = 0.45f;

        private float DriftFromLift(float guiY)
        {
            float lift = (_steerRect.yMax - guiY) / _steerRect.height; // 0 bottom → 1 top
            return Mathf.Clamp01((lift - DriftLiftStart) / DriftLiftRange);
        }

        /// <summary>
        /// Fraction of the zone's half-width that is pure steering. Full lock lands here;
        /// everything outside it (the outer band on each side) is the pull-to-drift zone.
        /// </summary>
        // 1.0 RETIRES the pull-past-lock drift (Boaz 2026-08-05: "drifting on the side of
        // the steering was a bad idea — restore the previous mode"). At 1.0 the pure-steering
        // lane fills the whole zone, so the outer band has zero width: DriftFromHorizontalPull
        // can never return >0 and the band overlay is skipped. Drift is lift-only again.
        // Set it back below 1.0 to revive the gesture.
        private const float SteerLockFrac = 1.00f;

        /// <summary>
        /// PULL-PAST-LOCK drift (Boaz's sketch: "drag sideways into the empty area").
        /// Once the thumb passes full lock it enters a VISIBLE outer band on either side;
        /// how far into that band = drift intensity. Runs alongside the vertical lift
        /// gesture — whichever produces more drift wins.
        ///
        /// Earlier attempt was broken: it measured the gap between the drawn panel and the
        /// hit rect, which is a few pixels on the left and exactly ZERO on the right — so
        /// right-hand drift could never fire. The band now lives inside the panel itself.
        /// </summary>
        private float DriftFromHorizontalPull(float x)
        {
            float half = _steerRect.width * 0.5f;
            float lockHalf = half * SteerLockFrac;
            float offset = Mathf.Abs(x - _steerRect.center.x);
            if (offset <= lockHalf) return 0f;
            return Mathf.Clamp01((offset - lockHalf) / Mathf.Max(1f, half - lockHalf));
        }

        /// <summary>
        /// Absolute steering: the ZONE CENTER is always straight, and distance from the
        /// center is turn strength (full lock at 42% of the zone width). Predictable —
        /// no per-touch anchor to guess about — with a slight early-response curve and a
        /// small dead zone so resting the thumb near center drives perfectly straight.
        /// </summary>
        private float SteerFromX(float x)
        {
            // Full lock at SteerLockFrac of the half-width. The panel got wider at the
            // same time, so the pixel distance to full lock is essentially unchanged —
            // the new outer band is extra travel for drift, not slower steering.
            float raw = Mathf.Clamp(
                (x - _steerRect.center.x) / (_steerRect.width * 0.5f * SteerLockFrac), -1f, 1f);
            if (Mathf.Abs(raw) < 0.06f) return 0f;
            float s = Mathf.Sign(raw) * Mathf.Pow(Mathf.Abs(raw), 0.85f);
            return Mathf.Clamp(s * GameSession.SteerSensitivity, -1f, 1f);
        }

        /// <summary>
        /// WHEEL steering (Boaz): steering comes from vertical drag distance since the
        /// finger landed — like grabbing the rim of a wheel: drag UP = turn right, DOWN =
        /// left. Anchored per touch, so wherever the thumb lands is "straight".
        /// </summary>
        private float SteerFromDrag(float y)
        {
            float raw = Mathf.Clamp((_steerAnchorY - y) / (_steerRect.height * 0.34f), -1f, 1f);
            _wheelRawDrag = raw; // persisted so a re-grab continues from this angle
            if (Mathf.Abs(raw) < 0.04f) return 0f;
            float s = Mathf.Sign(raw) * Mathf.Pow(Mathf.Abs(raw), 0.9f);
            return Mathf.Clamp(s * GameSession.SteerSensitivity, -1f, 1f);
        }

        /// <summary>Steer input style: WHEEL (vertical drag) → BAR (horizontal) → TILT.</summary>
        private void CycleSteerMode()
        {
            if (GameSession.UseTiltSteer)
            {
                GameSession.UseTiltSteer = false;
                _wheelMode = true;
            }
            else if (_wheelMode)
                _wheelMode = false;
            else
                GameSession.UseTiltSteer = true;
            PlayerPrefs.SetInt(WheelPref, _wheelMode ? 1 : 0);
            PlayerPrefs.Save();
        }

        private string SteerModeName() =>
            GameSession.UseTiltSteer ? "TILT" : _wheelMode ? "WHEEL" : "BAR";

        /// <summary>Longitudinal control style: REMOTE (unified bar) ↔ PEDALS (3 buttons).</summary>
        private void CycleControlMode()
        {
            _remoteMode = !_remoteMode;
            PlayerPrefs.SetInt(RemotePref, _remoteMode ? 1 : 0);
            PlayerPrefs.Save();
            _remoteFingerId = -1;
            _gasFingerId = -1;
            _remoteValue = 0f;
        }

        private void LayoutRects()
        {
            float w = Screen.width, h = Screen.height;
            float pad = w * 0.03f;
            float pedalW = w * 0.17f;
            float pedalH = h * 0.24f;
            float actH = h * 0.13f;

            if (_remoteMode)
            {
                // THE REMOTE: one tall bar hugging the bottom-right — the whole travel
                // (brake ↔ coast ↔ throttle ↔ nitro) sits under one thumb.
                float remoteH = h * 0.46f; // matches the reduced steering panel
                float remoteW = w * 0.17f;
                _remoteRect = new Rect(w - pad - remoteW, h - pad - remoteH, remoteW, remoteH);
                // park the legacy pedal rects off-screen so nothing stray is hittable
                _gasRect = _brakeRect = _energyRect = new Rect(-2000f, -2000f, 0f, 0f);
            }
            else
            {
                // Legacy three-button PEDALS.
                float gasH = h * 0.4f;
                _gasRect = new Rect(w - pad - pedalW, h - pad - gasH, pedalW, gasH);
                _brakeRect = new Rect(w - pad * 2f - pedalW * 2f, h - pad - pedalH, pedalW, pedalH);
                _energyRect = new Rect(-2000f, -2000f, 0f, 0f); // nitro now integrated into top of gas pedal
                _remoteRect = new Rect(-2000f, -2000f, 0f, 0f);
            }

            // SYMMETRIC PANELS (Boaz UI fix): steering (left) and THE REMOTE (right)
            // share the SAME height and the SAME bottom line — the two thumbs rest
            // at mirrored positions. Widths differ by function (horizontal steer
            // travel vs vertical throttle travel) but the silhouette is balanced.
            // Boaz: panel reduced — 46% height (was 52%), slightly narrower
            // 0.30, was 0.46 (Boaz 2026-08-10: "reduce the steering panel"). Nearly half the
            // screen height was a wall of translucent panel in every frame; 30% still holds a
            // full thumb comfortably and gives the frame back to the road.
            float steerH = h * 0.30f;
            // BAR mode widened 0.25 → 0.34 (Boaz 2026-08-03: "at least once a race I go
            // to turn and miss the zone"). Steering FEEL is unchanged: full lock now sits
            // at SteerLockFrac of the half-width, which works out to almost the same
            // pixel distance as before — the extra width became the pull-to-drift band.
            float steerW = _wheelMode ? w * 0.18f : w * 0.34f;
            // lifted a touch off the bottom edge (Boaz) — thumb rests more naturally
            _steerRect = new Rect(pad, h - pad - h * 0.03f - steerH, steerW, steerH);
            // Hit area reaches the true screen corner (x=0, y=h): the thumb resting against
            // the bezel must still land in the zone. Steering math still uses _steerRect.
            // Grab area is deliberately larger than the drawn panel: it reaches the true
            // screen corner (x=0, y=h) and now also a band ABOVE the panel, so a thumb
            // that lands slightly high or against the bezel still steers instead of
            // hitting nothing. Steering math still uses _steerRect.
            _steerHitRect = Rect.MinMaxRect(0f, _steerRect.yMin - h * 0.07f, _steerRect.xMax, h);
            // BAR mode has no separate DRIFT button — the steer zone itself drifts on lift,
            // so the button rect is parked off-screen. WHEEL/TILT keep it, now sitting
            // ABOVE the steer zone at full zone width — the old position OVERLAPPED the
            // wheel zone, so drift taps and steering fought over the same pixels.
            _driftRect = _wheelMode || GameSession.UseTiltSteer
                ? new Rect(pad, _steerRect.yMin - actH - 12f, _steerRect.width, actH)
                : new Rect(-1000f, -1000f, 0f, 0f);
            // ONE ⚙ SETTINGS BUTTON top-right (Boaz): all toggles live in a modal
            // panel now — nothing tappable sits in either thumb's path anymore.
            float col = pedalW * 0.9f;
            float btnH = h * 0.07f;
            _gearRect = new Rect(w - pad - btnH * 1.3f, pad, btnH * 1.3f, btnH);
            _resetRect = new Rect(w - pad - btnH * 2.4f, pad + btnH + 8f, btnH * 2.4f, btnH); // below ⚙, right side — wide enough for "RESET"

            if (_settingsOpen)
            {
                float pw = Mathf.Min(w * 0.5f, 680f);
                float ph = h * 0.72f;
                _settingsPanelRect = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
                float bx = _settingsPanelRect.x + pw * 0.08f;
                float bw = pw * 0.84f;
                float rowH = ph * 0.118f, gap = ph * 0.026f;
                float y = _settingsPanelRect.y + ph * 0.10f;
                _autoRect = new Rect(bx, y, bw, rowH); y += rowH + gap;
                _camRect = new Rect(bx, y, bw, rowH); y += rowH + gap;
                _steerModeRect = new Rect(bx, y, bw, rowH); y += rowH + gap;
                _ctrlModeRect = new Rect(bx, y, bw, rowH); y += rowH + gap;
                _smokeRect = new Rect(bx, y, bw, rowH); y += rowH + gap;
                _closeRect = new Rect(bx, y, bw, rowH);
            }
            else
            {
                // parked off-screen — unreachable by any in-race tap
                _autoRect = _camRect = _steerModeRect = _ctrlModeRect = _closeRect = _smokeRect =
                    new Rect(-2000f, -2000f, 0f, 0f);
            }
        }

        private void OnGUI()
        {
            if (!ShouldShow() || Gamepad.current != null) return;
            LayoutRects();

            _btnStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(Screen.height * 0.035f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };
            _smallStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(Screen.height * 0.02f),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = RacingHudTheme.TextMuted }
            };

            if (_remoteMode)
            {
                DrawRemote();
            }
            else
            {
                DrawGasPedal();
                DrawZone(_brakeRect, "BRAKE", TouchThrottle < -0.5f, new Color(0.8f, 0.2f, 0.15f, 0.55f));
                DrawEnergyButton();
            }

            if (_wheelMode || GameSession.UseTiltSteer)
                DrawZone(_driftRect, "DRIFT", TouchDrift, RacingHudTheme.AccentOrange * new Color(1, 1, 1, 0.55f));
            if (GameSession.UseTiltSteer)
                DrawTiltIndicator();
            else if (_wheelMode)
                DrawSteerWheel();
            else
                DrawSteerZone();

            // ⚙ gear — the only settings control on the play screen
            DrawZone(_gearRect, "⚙", _settingsOpen, new Color(0.3f, 0.35f, 0.5f, 0.7f));

            if (_settingsOpen)
            {
                // dark modal backdrop + panel, then the toggle rows on top
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color(0f, 0f, 0f, 0.7f), 0f, 0f);
                GUI.DrawTexture(_settingsPanelRect, Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, true, 0f,
                    new Color(0.05f, 0.04f, 0.045f, 0.97f), 0f, 20f);
                GUI.Label(new Rect(_settingsPanelRect.x, _settingsPanelRect.y + 8f,
                    _settingsPanelRect.width, 36f), "SETTINGS", _btnStyle);

                DrawZone(_autoRect, _autoGas ? "AUTO GAS: ON" : "AUTO GAS: OFF", _autoGas,
                    new Color(0.3f, 0.35f, 0.5f, 0.8f));
                DrawZone(_camRect, "CAMERA: " + CameraAngleName(), false,
                    new Color(0.3f, 0.35f, 0.5f, 0.8f));
                DrawZone(_steerModeRect, "STEERING: " + SteerModeName(), false,
                    new Color(0.3f, 0.35f, 0.5f, 0.8f));
                DrawZone(_ctrlModeRect, "CONTROL: " + (_remoteMode ? "REMOTE" : "PEDALS"), false,
                    new Color(0.3f, 0.35f, 0.5f, 0.8f));
                DrawZone(_smokeRect, "SMOKE TUNER", false, new Color(0.28f, 0.34f, 0.48f, 0.8f));
                DrawZone(_closeRect, "CLOSE", true, new Color(0.74f, 0.09f, 0.11f, 0.85f));
            }

            bool warn = _offTrack || _wrongWay;
            DrawZone(_resetRect, "RESET", warn, new Color(0.8f, 0.2f, 0.15f, 0.65f));
            if (warn)
            {
                float bw2 = Screen.width * 0.5f;
                var br = new Rect((Screen.width - bw2) * 0.5f, Screen.height * 0.16f,
                    bw2, Screen.height * 0.075f);
                float pulse = 0.45f + Mathf.PingPong(Time.time * 1.8f, 0.35f);
                GUI.DrawTexture(br, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color(0.75f, 0.12f, 0.1f, pulse), 0f, 16f);
                GUI.Label(br, _wrongWay ? "WRONG WAY — TAP RESET" : "OFF TRACK — TAP RESET", _btnStyle);
            }
        }

        /// <summary>
        /// THE REMOTE bar: a solid middle line (coast), a green throttle fill growing up
        /// from it, a red brake fill growing down, and a NITRO zone at the very top that
        /// breathes gold when the battery is full (push here to fire) and greys out —
        /// unreachable — when it is not. A thin cyan edge shows the current charge.
        /// </summary>
        private void DrawRemote()
        {
            EnsurePlayerVc();
            var r = _remoteRect;
            var battery = _playerVc != null ? _playerVc.Energy : null;
            bool bursting = battery != null && battery.BurstActive;
            bool full = battery != null && battery.HasCharge;
            float charge = battery != null ? battery.Energy01 : 0f;

            // BURST FRAME: while nitro is firing, the whole bar gets a glowing
            // cyan/blue electric border so it reads at a glance, not just the top strip.
            if (bursting)
            {
                float g = 4f + Mathf.PingPong(Time.time * 8f, 3f);
                var glow = new Rect(r.x - g, r.y - g, r.width + g * 2f, r.height + g * 2f);
                GUI.DrawTexture(glow, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    RacingHudTheme.AccentCyan * new Color(1, 1, 1, 0.55f), 0f, 22f);
            }
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                bursting ? new Color(0.05f, 0.14f, 0.28f, 0.6f) : new Color(0.08f, 0.1f, 0.16f, 0.42f), 0f, 18f);

            float midY = r.yMax - r.height * RemoteMidLine; // coast line, pushed low — throttle owns most of the bar
            float nitroH = r.height * (1f - RemoteNitroLine);
            var nitroRect = new Rect(r.x + 5f, r.y + 5f, r.width - 10f, nitroH - 5f);

            // NITRO zone (top): gold + breathing when ready, cyan pulse while bursting,
            // grey & inert ("unreachable") when the battery is not full.
            Color nitroCol = bursting
                ? Color.Lerp(RacingHudTheme.AccentCyan, Color.white, Mathf.PingPong(Time.time * 3f, 0.5f))
                    * new Color(1, 1, 1, 0.85f)
                : full
                    ? new Color(0.776f, 1f, 0.239f, 0.5f + Mathf.PingPong(Time.time * 1.6f, 0.35f)) // Redline Lime
                    : new Color(0.42f, 0.44f, 0.48f, 0.35f);
            GUI.DrawTexture(nitroRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, nitroCol, 0f, 10f);
            // WEB-STYLE BARBER-POLE: animated diagonal stripes stream upward through
            // the nitro zone — quiet when charging, hot & fast when ready/bursting.
            float stripeAlpha = bursting ? 0.5f : full ? 0.38f : 0.14f;
            float stripeSpeed = bursting ? 1.6f : full ? 0.8f : 0.3f;
            GUI.color = new Color(1f, 1f, 1f, stripeAlpha);
            GUI.DrawTextureWithTexCoords(nitroRect, StripeTex(),
                new Rect(Time.time * stripeSpeed, 0f, 2.2f, 1f));
            GUI.color = Color.white;
            GUI.Label(nitroRect, bursting ? "NITRO!" : full ? "NITRO ⚡" : "NITRO", _smallStyle);

            // charge hint: a thin cyan column up the left edge = battery fill
            if (charge > 0.01f)
                GUI.DrawTexture(new Rect(r.x + 2f, r.yMax - 4f - (r.height - 8f) * charge, 4f, (r.height - 8f) * charge),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    RacingHudTheme.AccentCyan * new Color(1, 1, 1, 0.7f), 0f, 2f);

            float v = _remoteValue;
            float throttleTopY = r.y + nitroH; // throttle fills between here and the middle line
            if (v > 0.01f)
            {
                float fillH = v * (midY - throttleTopY);
                Color heat = Color.Lerp(new Color(0.25f, 0.7f, 0.35f, 0.6f), new Color(0.45f, 0.95f, 0.4f, 0.9f), v);
                GUI.DrawTexture(new Rect(r.x + 6f, midY - fillH, r.width - 12f, fillH),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, heat, 0f, 10f);
            }
            else if (v < -0.01f)
            {
                float b = -v;
                float fillH = b * (r.yMax - 6f - midY);
                Color heat = Color.Lerp(new Color(0.8f, 0.4f, 0.2f, 0.55f), new Color(0.95f, 0.2f, 0.15f, 0.9f), b);
                GUI.DrawTexture(new Rect(r.x + 6f, midY, r.width - 12f, fillH),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, heat, 0f, 10f);
            }

            // SOLID MIDDLE LINE — the coast anchor Boaz asked for.
            GUI.DrawTexture(new Rect(r.x + 4f, midY - 2.5f, r.width - 8f, 5f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, 0.9f), 0f, 2f);

            // live % + zone hints
            GUI.Label(new Rect(r.x, throttleTopY + 4f, r.width, 24f),
                v > 0.99f ? "FULL" : v > 0.01f ? Mathf.RoundToInt(v * 100f) + "%" : "", _smallStyle);
            GUI.Label(new Rect(r.x, midY - r.height * 0.11f, r.width, 22f), "▲ GAS", _smallStyle);
            // lower zone brakes, then reverses at the bottom (the car auto-engages reverse
            // once it has slowed) — label both so the gesture is discoverable.
            GUI.Label(new Rect(r.x, midY + r.height * 0.06f, r.width, 22f), "▼ BRAKE", _smallStyle);
            GUI.Label(new Rect(r.x, r.yMax - 26f, r.width, 22f), "REVERSE", _smallStyle);
        }

        /// <summary>
        /// Combined steer+drift zone (BAR mode, Boaz's scheme): center notch = straight,
        /// horizontal fill heats with turn strength. A dashed line marks the top of the
        /// steering lane — lifting the thumb above it drifts, and an orange column shows
        /// exactly how much drift the lift height is producing.
        /// </summary>
        private void DrawSteerZone()
        {
            var r = _steerRect;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.08f, 0.1f, 0.16f, 0.42f), 0f, 18f);

            // PULL-TO-DRIFT BANDS: the outer slice on each side, past full lock. They sit
            // idle-dim and heat orange as the thumb pushes into them, so the gesture is
            // visible instead of something you have to be told about.
            float lockHalf = r.width * 0.5f * SteerLockFrac;
            float bandW = r.width * 0.5f - lockHalf;
            if (bandW > 1f)
            {
                float pullNow = DriftFromHorizontalPull(_steerThumbX);
                bool pullingLeft = _steerThumbX < r.center.x;
                for (int side = 0; side < 2; side++)
                {
                    bool isLeft = side == 0;
                    var band = isLeft
                        ? Rect.MinMaxRect(r.xMin + 4f, r.yMin + 6f, r.center.x - lockHalf, r.yMax - 6f)
                        : Rect.MinMaxRect(r.center.x + lockHalf, r.yMin + 6f, r.xMax - 4f, r.yMax - 6f);
                    float lit = (TouchSteer != 0f || TouchDriftAmount > 0f) && pullingLeft == isLeft
                        ? pullNow : 0f;
                    GUI.DrawTexture(band, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                        Color.Lerp(new Color(1f, 0.55f, 0.15f, 0.09f), new Color(1f, 0.42f, 0.08f, 0.6f), lit),
                        0f, 10f);
                }
            }
            GUI.DrawTexture(new Rect(r.center.x - 2f, r.y + 8f, 4f, r.height - 16f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(1f, 1f, 1f, 0.35f), 0f, 2f);

            // Drift threshold line at the top of the steering lane (55% up the zone —
            // the lane grew 20% so flat steering has more room before drift).
            float liftLineY = r.yMax - r.height * DriftLiftStart;
            GUI.DrawTexture(new Rect(r.x + 8f, liftLineY - 1.5f, r.width - 16f, 3f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(RacingHudTheme.AccentOrange.r, RacingHudTheme.AccentOrange.g,
                    RacingHudTheme.AccentOrange.b, 0.45f), 0f, 2f);

            float s = TouchSteer;
            float d = TouchDriftAmount;
            if (Mathf.Abs(s) > 0.01f || d > 0.01f)
            {
                float half = r.width * 0.42f;
                float fillW = Mathf.Abs(s) * half;
                float x = s > 0f ? r.center.x : r.center.x - fillW;
                Color heat = Color.Lerp(new Color(0.25f, 0.55f, 0.95f, 0.65f),
                    new Color(0.95f, 0.25f, 0.15f, 0.85f), Mathf.Abs(s));
                float steerBarH = r.height * 0.3f;
                GUI.DrawTexture(new Rect(x, r.yMax - 6f - steerBarH, fillW, steerBarH),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, heat, 0f, 14f);

                if (d > 0.01f)
                {
                    float colH = d * (liftLineY - r.y - 8f);
                    Color driftHeat = Color.Lerp(
                        new Color(1f, 0.72f, 0.2f, 0.5f), new Color(1f, 0.4f, 0.08f, 0.9f), d);
                    GUI.DrawTexture(new Rect(r.x + 8f, liftLineY - colH, r.width - 16f, colH),
                        Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, driftHeat, 0f, 10f);
                    GUI.Label(new Rect(r.x, r.y + 4f, r.width, 26f),
                        d > 0.97f ? "MAX DRIFT" : "DRIFT " + Mathf.RoundToInt(d * 100f) + "%", _smallStyle);
                }

                float knob = r.width * 0.26f;
                float knobX = Mathf.Clamp(_steerThumbX, r.x + knob * 0.5f, r.xMax - knob * 0.5f);
                float knobY = Mathf.Clamp(_steerThumbY, r.y + knob * 0.5f, r.yMax - knob * 0.5f);
                GUI.DrawTexture(new Rect(knobX - knob * 0.5f, knobY - knob * 0.5f, knob, knob),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color(1f, 1f, 1f, 0.88f), 0f, knob * 0.5f);
            }
            else
            {
                GUI.Label(new Rect(r.x, r.yMax - r.height * 0.35f, r.width, r.height * 0.35f),
                    "◄ STEER ►", _btnStyle);
                GUI.Label(new Rect(r.x, r.y + r.height * 0.18f, r.width, 26f),
                    "▲ lift = drift", _smallStyle);
            }
        }

        /// <summary>
        /// The STEERING WHEEL (Boaz): a wheel that visibly rotates with your vertical
        /// drag — rim, three spokes, hub — up to ±100°.
        /// </summary>
        private void DrawSteerWheel()
        {
            var r = _steerRect;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.08f, 0.1f, 0.16f, 0.28f), 0f, 18f);

            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.40f;
            float rot = _wheelVisualRot; // smoothed in Update — no per-frame snapping

            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(rot, c);
            GUI.DrawTexture(new Rect(c.x - rad, c.y - rad, rad * 2f, rad * 2f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, rad * 0.16f,
                new Color(0.92f, 0.93f, 0.95f, 0.85f), rad, 0f);
            GUI.DrawTexture(new Rect(c.x - rad * 0.07f, c.y - rad, rad * 0.14f, rad * 0.3f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.95f, 0.3f, 0.18f, 0.95f), 0f, rad * 0.05f);
            for (int s = 0; s < 3; s++)
            {
                var sm = GUI.matrix;
                GUIUtility.RotateAroundPivot(s * 120f + 90f, c);
                GUI.DrawTexture(new Rect(c.x, c.y - rad * 0.055f, rad * 0.86f, rad * 0.11f),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color(0.75f, 0.77f, 0.8f, 0.75f), 0f, rad * 0.04f);
                GUI.matrix = sm;
            }
            GUI.DrawTexture(new Rect(c.x - rad * 0.2f, c.y - rad * 0.2f, rad * 0.4f, rad * 0.4f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.13f, 0.14f, 0.18f, 0.95f), 0f, rad * 0.2f);
            GUI.matrix = m;

            if (Mathf.Abs(TouchSteer) < 0.01f)
                GUI.Label(new Rect(r.x, r.yMax - 30f, r.width, 24f), "▲ drag = steer ▼", _smallStyle);
        }

        /// <summary>Tilt mode: live lean bar so you always see how hard you're turning.</summary>
        private void DrawTiltIndicator()
        {
            var r = new Rect(_steerRect.x, _steerRect.yMax - _steerRect.height * 0.35f,
                _steerRect.width, _steerRect.height * 0.35f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.08f, 0.1f, 0.16f, 0.4f), 0f, 12f);
            float s = TouchSteer;
            if (Mathf.Abs(s) > 0.01f)
            {
                float half = r.width * 0.46f;
                float fillW = Mathf.Abs(s) * half;
                float x = s > 0f ? r.center.x : r.center.x - fillW;
                Color heat = Color.Lerp(new Color(0.25f, 0.55f, 0.95f, 0.7f),
                    new Color(0.95f, 0.25f, 0.15f, 0.9f), Mathf.Abs(s));
                GUI.DrawTexture(new Rect(x, r.y + 4f, fillW, r.height - 8f),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, heat, 0f, 10f);
            }
            GUI.Label(new Rect(r.x, r.y - 24f, r.width, 22f), "TILT STEERING", _smallStyle);
        }

        /// <summary>The analog pedal (legacy PEDALS mode): a vertical green fill that
        /// follows the thumb, a marked FULL band at the top, and the live throttle %.</summary>
        private void DrawGasPedal()
        {
            EnsurePlayerVc();
            var battery = _playerVc != null ? _playerVc.Energy : null;
            bool full    = battery != null && battery.HasCharge;
            bool bursting = battery != null && battery.BurstActive;
            float charge = battery != null ? battery.Energy01 : 0f;

            var r = _gasRect;
            bool active = TouchThrottle > 0.01f || (_autoGas && TouchThrottle >= 0f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.08f, 0.1f, 0.16f, 0.42f), 0f, 18f);

            // ── NITRO zone (top PedalNitroZone fraction) ──────────────────────
            float nitroH = r.height * PedalNitroZone;
            var nitroRect = new Rect(r.x + 5f, r.y + 5f, r.width - 10f, nitroH - 5f);
            Color nitroCol = bursting
                ? Color.Lerp(RacingHudTheme.AccentCyan, Color.white, Mathf.PingPong(Time.time * 3f, 0.5f)) * new Color(1, 1, 1, 0.85f)
                : full
                    ? new Color(0.776f, 1f, 0.239f, 0.5f + Mathf.PingPong(Time.time * 1.6f, 0.35f))
                    : new Color(0.42f, 0.44f, 0.48f, 0.35f);
            GUI.DrawTexture(nitroRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, nitroCol, 0f, 10f);
            float stripeAlpha = bursting ? 0.5f : full ? 0.38f : 0.14f;
            float stripeSpeed = bursting ? 1.6f : full ? 0.8f : 0.3f;
            GUI.color = new Color(1f, 1f, 1f, stripeAlpha);
            GUI.DrawTextureWithTexCoords(nitroRect, StripeTex(), new Rect(Time.time * stripeSpeed, 0f, 2.2f, 1f));
            GUI.color = Color.white;
            GUI.Label(nitroRect, bursting ? "NITRO!" : full ? "NITRO ⚡" : "NITRO", _smallStyle);
            // charge bar: thin cyan strip up the left edge
            if (charge > 0.01f)
                GUI.DrawTexture(new Rect(r.x + 2f, r.yMax - 4f - (r.height - 8f) * charge, 4f, (r.height - 8f) * charge),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    RacingHudTheme.AccentCyan * new Color(1, 1, 1, 0.7f), 0f, 2f);

            // ── THROTTLE zone (below nitro zone) ──────────────────────────────
            float bandH = r.height * FullThrottleBand;
            GUI.DrawTexture(new Rect(r.x + 6f, r.y + nitroH + 6f, r.width - 12f, bandH - 6f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.25f, 0.7f, 0.35f, active && TouchThrottle > 0.99f ? 0.75f : 0.18f), 0f, 10f);

            float t = _autoGas ? Mathf.Max(0f, TouchThrottle) : Mathf.Clamp01(TouchThrottle);
            if (t > 0.01f)
            {
                float fillH = t * (r.height - nitroH - bandH) + (t > 0.99f ? bandH : 0f);
                Color heat = Color.Lerp(new Color(0.25f, 0.7f, 0.35f, 0.55f),
                    new Color(0.45f, 0.95f, 0.4f, 0.85f), t);
                GUI.DrawTexture(new Rect(r.x + 6f, r.yMax - 6f - fillH, r.width - 12f, fillH),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, heat, 0f, 12f);
                GUI.Label(new Rect(r.x, r.y + nitroH + bandH, r.width, 30f),
                    t > 0.99f ? "FULL" : Mathf.RoundToInt(t * 100f) + "%", _smallStyle);
            }
            GUI.Label(new Rect(r.x, r.yMax - r.height * 0.22f, r.width, r.height * 0.18f),
                "GAS", _btnStyle);
            if (t <= 0.01f && !_autoGas)
                GUI.Label(new Rect(r.x, r.y + nitroH + r.height * 0.2f, r.width, 26f), "▲ slide ▼", _smallStyle);
        }

        /// <summary>ENERGY battery button (legacy PEDALS mode): the fill IS the gauge.</summary>
        private void DrawEnergyButton()
        {
            EnsurePlayerVc();
            var battery = _playerVc != null ? _playerVc.Energy : null;

            var r = _energyRect;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.08f, 0.1f, 0.16f, 0.42f), 0f, 18f);

            float charge = battery != null ? battery.Energy01 : 0f;
            bool full = battery != null && battery.HasCharge;
            bool bursting = battery != null && battery.BurstActive;

            Color fill = bursting
                ? Color.Lerp(RacingHudTheme.AccentCyan, Color.white,
                    Mathf.PingPong(Time.time * 3f, 0.5f)) * new Color(1, 1, 1, 0.85f)
                : full
                    ? RacingHudTheme.AccentCyan * new Color(1, 1, 1,
                        0.55f + Mathf.PingPong(Time.time * 1.6f, 0.3f))
                    : RacingHudTheme.AccentCyan * new Color(1, 1, 1, 0.35f);
            if (charge > 0.01f)
                GUI.DrawTexture(new Rect(r.x + 5f, r.y + 5f, (r.width - 10f) * charge, r.height - 10f),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, 12f);

            GUI.Label(r, bursting ? "ENERGY!" : full ? "ENERGY ⚡" : "ENERGY", _btnStyle);
        }

        private void DrawZone(Rect rect, string label, bool active, Color activeColor)
        {
            Color face = active ? activeColor : new Color(0.08f, 0.1f, 0.16f, 0.42f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, face, 0f, 18f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 3f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(1f, 1f, 1f, 0.25f), 0f, 6f);
            if (!string.IsNullOrEmpty(label))
                GUI.Label(rect, label, _btnStyle);
        }

        /// <summary>In-race camera: tap CAM to cycle LOW → MID → HIGH → FAR, live.</summary>
        /// <summary>LOW → MID → HIGH → FAR → HELI → LOW. HELI = the broadcast-chopper
        /// POV from the finish cinematic as a regular driving cam (HeliPovCameraMode).</summary>
        private static void CycleCameraAngle()
        {
            switch (CameraAngleName())
            {
                case "LOW":  GameSession.CameraHeightScale = 1f;   GameSession.CameraDistScale = 1f;   break;
                case "MID":  GameSession.CameraHeightScale = 1.3f; GameSession.CameraDistScale = 1f;   break;
                case "HIGH": GameSession.CameraHeightScale = 1.5f; GameSession.CameraDistScale = 1.5f; break;
                case "FAR":  GameSession.UseHeliCam = true; break;                        // FAR → HELI
                default:     GameSession.UseHeliCam = false;                              // HELI → LOW
                             GameSession.CameraHeightScale = 0.8f; GameSession.CameraDistScale = 1f; break;
            }
            PlayerPrefs.Save();
        }

        private static string CameraAngleName()
        {
            if (GameSession.UseHeliCam) return "HELI";
            if (GameSession.CameraDistScale > 1.2f) return "FAR";
            float c = GameSession.CameraHeightScale;
            return c < 0.9f ? "LOW" : c < 1.15f ? "MID" : "HIGH";
        }

        private bool ShouldShow() =>
            Application.isMobilePlatform || (_forceVisibleInEditor && Application.isEditor);
    }
}
