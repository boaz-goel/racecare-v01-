using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.UI;

namespace RacingProject.InputSystem
{
    /// <summary>
    /// Local-player input using the Unity Input System package (replaces the legacy
    /// Input Manager). Reads keyboard and gamepad on PC and, on mobile, optional
    /// accelerometer tilt for steering. Active devices are combined by larger magnitude,
    /// so keyboard, pad, and tilt can coexist without a mode switch.
    /// Keyboard: WASD/Arrows = drive+steer, S/brake trigger = brake while moving / reverse when nearly stopped.
    /// Gamepad: triggers = drive, left stick = steer, South/East = drift, RightShoulder = Energy.
    /// Mobile: touch pedals (MobileTouchDriveHud) when no gamepad; tilt steer fallback.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerVehicleInput : MonoBehaviour, IVehicleInput
    {
        [Header("Gamepad")]
        [SerializeField, Range(0f, 0.5f)] private float _stickDeadzone = 0.15f;

        [Header("Mobile tilt")]
        [SerializeField] private bool _useTilt = true;
        [SerializeField, Range(0.5f, 4f)] private float _tiltSensitivity = 1.4f;
        [SerializeField, Range(0f, 0.3f)] private float _tiltDeadzone = 0.12f;

        [Header("Keyboard (digital → analog)")]
        [Tooltip("Max steer from keys (lower = less twitchy on WASD/arrows).")]
        [SerializeField, Range(0.3f, 1f)] private float _keyboardSteerCap = 0.68f;
        [Tooltip("How fast keyboard steer builds/releases (1/s). Lower = heavier.")]
        [SerializeField, Min(0.5f)] private float _keyboardSteerBuildRate = 2.4f;

        [Header("Debug override (automation/testing only)")]
        [Tooltip("When enabled, forces the values below instead of reading devices. Leave OFF for normal play.")]
        [SerializeField] private bool _debugOverride = false;
        [SerializeField, Range(-1f, 1f)] private float _debugThrottle = 0f;
        [SerializeField, Range(-1f, 1f)] private float _debugSteer = 0f;
        [SerializeField] private bool _debugDrift = false;
        [SerializeField] private bool _debugEnergy = false;

        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public bool Drift { get; private set; }
        public bool EnergyActivate { get; private set; }
        /// <summary>Analog drift [0,1]: touch lift height on mobile; digital sources give 0/1.</summary>
        public float DriftAmount { get; private set; }

        private float _keyboardSteerSmoothed;
        private float _rawThrottle;
        private float _rawKeyboardSteer;
        private float _rawAnalogSteer;
        private bool _rawDrift;
        private float _rawDriftAmount;
        private bool _rawEnergy;

        private void Update()
        {
            if (_debugOverride)
            {
                Throttle = Mathf.Clamp(_debugThrottle, -1f, 1f);
                Steer = Mathf.Clamp(_debugSteer, -1f, 1f);
                Drift = _debugDrift;
                DriftAmount = _debugDrift ? 1f : 0f;
                EnergyActivate = _debugEnergy;
                return;
            }

            float throttle = 0f;
            float keyboardSteer = 0f;
            float analogSteer = 0f;
            bool drift = false;
            bool energy = false;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                throttle = Axis(keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed,
                                keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed);
                keyboardSteer = Axis(keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed,
                             keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) * _keyboardSteerCap;
                drift |= keyboard.spaceKey.isPressed;
                energy |= keyboard.leftShiftKey.isPressed;
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null)
            {
                float padThrottle = gamepad.rightTrigger.ReadValue() - gamepad.leftTrigger.ReadValue();
                float padSteer = DeadzonedAxis(gamepad.leftStick.ReadValue().x, _stickDeadzone);
                throttle = LargerMagnitude(throttle, padThrottle);
                analogSteer = LargerMagnitude(analogSteer, padSteer);
                drift |= gamepad.buttonSouth.isPressed || gamepad.buttonEast.isPressed;
                energy |= gamepad.rightShoulder.isPressed;
            }

            float driftAmount = drift ? 1f : 0f; // keys/pads are full-on drift

            if (Application.isMobilePlatform && gamepad == null)
            {
                throttle = LargerMagnitude(throttle, MobileTouchDriveHud.TouchThrottle);
                analogSteer = LargerMagnitude(analogSteer, MobileTouchDriveHud.TouchSteer);
                drift |= MobileTouchDriveHud.TouchDrift;
                energy |= MobileTouchDriveHud.TouchEnergy;
                // Lift height is the intensity; the legacy DRIFT button reads as full-on.
                driftAmount = Mathf.Max(driftAmount, MobileTouchDriveHud.TouchDriftAmount);
                if (drift && MobileTouchDriveHud.TouchDriftAmount <= 0.05f) driftAmount = 1f;
            }

            if (_useTilt && Application.isMobilePlatform && gamepad == null &&
                Mathf.Abs(MobileTouchDriveHud.TouchSteer) < 0.05f)
            {
                Accelerometer accelerometer = Accelerometer.current;
                if (accelerometer != null)
                {
                    float tiltSteer = DeadzonedAxis(accelerometer.acceleration.ReadValue().x * _tiltSensitivity, _tiltDeadzone);
                    analogSteer = LargerMagnitude(analogSteer, tiltSteer);
                }
            }

            _rawThrottle = Mathf.Clamp(throttle, -1f, 1f);
            _rawKeyboardSteer = keyboardSteer;
            _rawAnalogSteer = analogSteer;
            _rawDrift = drift;
            _rawDriftAmount = Mathf.Clamp01(driftAmount);
            _rawEnergy = energy;

            PublishInput(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (_debugOverride) return;
            PublishInput(Time.fixedDeltaTime);
        }

        private void PublishInput(float dt)
        {
            if (_debugOverride) return;

            _keyboardSteerSmoothed = Mathf.MoveTowards(_keyboardSteerSmoothed, _rawKeyboardSteer,
                _keyboardSteerBuildRate * dt);
            float steer = Mathf.Abs(_rawAnalogSteer) > Mathf.Abs(_keyboardSteerSmoothed)
                ? _rawAnalogSteer
                : _keyboardSteerSmoothed;

            Throttle = _rawThrottle;
            Steer = Mathf.Clamp(steer, -1f, 1f);
            Drift = _rawDrift;
            DriftAmount = _rawDriftAmount;
            EnergyActivate = _rawEnergy;
        }

        private static float Axis(bool positive, bool negative)
        {
            return (positive ? 1f : 0f) - (negative ? 1f : 0f);
        }

        private static float DeadzonedAxis(float value, float deadzone)
        {
            if (Mathf.Abs(value) < deadzone) return 0f;
            return Mathf.Clamp(value, -1f, 1f);
        }

        private static float LargerMagnitude(float a, float b)
        {
            return Mathf.Abs(b) > Mathf.Abs(a) ? b : a;
        }
    }
}
