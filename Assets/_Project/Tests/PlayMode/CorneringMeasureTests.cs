using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using RacingProject.Data;
using RacingProject.InputSystem;
using RacingProject.Vehicle;

namespace RacingProject.Tests
{
    /// <summary>
    /// THE REAL HANDLING MEASUREMENT (2026-08-08) — headless, no bridge, no Play mode.
    ///
    /// The in-game "Tuning Loop Sweep" was theatre: it never drove, it added random noise
    /// to a hardcoded 60.15 s baseline (TuningLoopSweep.cs), so the 9.8% skill gap in
    /// GAME_SPEC was never measured. And an offline point-mass model cannot measure a skill
    /// gap, because the gap is a DYNAMIC property of the arcade balance forces — what
    /// happens when you enter a corner too hot — which only the real physics contains.
    ///
    /// This runs the real VehicleController physics via Physics.Simulate + reflection
    /// (the DriveTests pattern), so it executes on the command line:
    ///     driver.ps1 test Cornering
    /// No mcp-unity bridge, no interactive editor.
    ///
    /// WHAT IT MEASURES: two feel-tests already proved tyre grip does nothing — the car
    /// corners via `_lateralBalanceStrength` (how hard the game cancels sideways slide) and
    /// `MaxLateralG` (how much slide it tolerates first). This sweeps `_lateralBalanceStrength`
    /// and reports, at each value, the steady-state SLIP ANGLE in a hard corner. Slip angle
    /// is the answer to "does it slide": near 0 = the car goes exactly where it points
    /// (grippy, no skill needed); large = the car slides and must be caught (drift matters).
    /// The [MEASURE] lines are what the driver prints back.
    /// </summary>
    public class CorneringMeasureTests
    {
        private class StubInput : MonoBehaviour, IVehicleInput
        {
            public float throttle, steer;
            public bool drift, boost;
            public float Throttle => throttle;
            public float Steer => steer;
            public bool Drift => drift;
            public float DriftAmount => drift ? 1f : 0f;
            public bool EnergyActivate => boost;
        }

        private static readonly FieldInfo DataField =
            typeof(VehicleController).GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo InputField =
            typeof(VehicleController).GetField("_inputSource", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo BalanceField =
            typeof(VehicleController).GetField("_lateralBalanceStrength", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo AwakeMethod =
            typeof(VehicleController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo StartMethod =
            typeof(VehicleController).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo FixedUpdateMethod =
            typeof(VehicleController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _ground, _car;
        private VehicleController _vc;
        private StubInput _input;
        private Rigidbody _rb;
        private VehicleData _data;
        private SimulationMode _prevMode;

        [SetUp]
        public void SetUp()
        {
            _prevMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;

            _ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);  // big enough for a fast corner

            _car = new GameObject("CarUnderTest");
            _car.transform.position = new Vector3(0f, 1f, 0f);
            _rb = _car.AddComponent<Rigidbody>();
            _rb.mass = 1200f;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _input = _car.AddComponent<StubInput>();

            _data = ScriptableObject.CreateInstance<VehicleData>();
            _data.maxSpeed = 84f;       // ~300 km/h, the measured top speed
            _data.accelerationForce = 40f;   // strong pull so the straight builds speed fast
            _data.brakeForce = 30f;
            _data.gripAmount = 9.5f;
            _data.turnSpeed = 130f;
            _data.highSpeedSteerReduction = 0.82f;
            _data.driftGripMultiplier = 0.32f;
            _data.weightTransfer = 1f;

            _vc = _car.AddComponent<VehicleController>();
            DataField.SetValue(_vc, _data);
            InputField.SetValue(_vc, _input);
            AwakeMethod.Invoke(_vc, null);
            StartMethod.Invoke(_vc, null);
        }

        [TearDown]
        public void TearDown()
        {
            Physics.simulationMode = _prevMode;
            if (_car != null) Object.DestroyImmediate(_car);
            if (_ground != null) Object.DestroyImmediate(_ground);
            if (_data != null) Object.DestroyImmediate(_data);
        }

        private void Step(int frames)
        {
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < frames; i++)
            {
                FixedUpdateMethod.Invoke(_vc, null);
                Physics.Simulate(dt);
            }
        }

        /// <summary>Slip angle in degrees: the angle between where the car POINTS and where
        /// it is actually MOVING. 0 = perfect grip, large = sliding.</summary>
        private float SlipAngleDeg()
        {
            Vector3 v = _rb.linearVelocity; v.y = 0f;
            if (v.magnitude < 1f) return 0f;
            Vector3 f = _car.transform.forward; f.y = 0f;
            return Vector3.Angle(v.normalized, f.normalized);
        }

        [Test]
        [Category("Cornering")]
        public void Sweep_LateralBalance_ReportsSlipAndRadius()
        {
            Debug.Log("[MEASURE] cornering sweep — full steer at ~200 km/h, steady state");
            Debug.Log("[MEASURE] balance | speed | radius |  slip |  read");
            Debug.Log("[MEASURE] --------+-------+--------+-------+--------------------");

            // 6.5 is the shipped value. Lower = the game cancels less slide = the car slides.
            foreach (float strength in new[] { 6.5f, 5.0f, 3.5f, 2.0f, 1.0f })
            {
                // fresh car per setting so nothing carries over
                Object.DestroyImmediate(_car);
                _car = new GameObject("CarUnderTest");
                _car.transform.position = new Vector3(0f, 1f, 0f);
                _rb = _car.AddComponent<Rigidbody>();
                _rb.mass = 1200f;
                _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                _input = _car.AddComponent<StubInput>();
                _vc = _car.AddComponent<VehicleController>();
                DataField.SetValue(_vc, _data);
                InputField.SetValue(_vc, _input);
                AwakeMethod.Invoke(_vc, null);
                StartMethod.Invoke(_vc, null);
                BalanceField.SetValue(_vc, strength);

                Step(40);                       // settle wheels on the ground
                _input.throttle = 1f;
                Step(200);                      // ~4 s: build speed on a straight
                _input.steer = 1f;
                Step(150);                      // ~3 s: reach a steady corner

                float speedKmh = _vc.CurrentSpeed * 3.6f;
                float yaw = Mathf.Abs(_rb.angularVelocity.y);
                float radius = yaw > 0.01f ? _vc.CurrentSpeed / yaw : 999f;
                float slip = SlipAngleDeg();
                string read = slip < 4f ? "grippy — no skill needed"
                            : slip < 12f ? "SLIDES — drift matters"
                            : "loose — likely uncontrollable";

                Debug.Log($"[MEASURE]   {strength,4:F1}  | {speedKmh,4:F0}  | {radius,5:F0}m | " +
                          $"{slip,4:F1}° | {read}");
            }

            // The test's job is to REPORT, not to gate — any run that completes is a pass.
            // The number Boaz reads off the table is the deliverable, not a red/green.
            Assert.Pass("cornering sweep complete — see [MEASURE] lines");
        }
    }
}
