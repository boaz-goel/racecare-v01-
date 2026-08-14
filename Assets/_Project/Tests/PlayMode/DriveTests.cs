using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using RacingProject.Data;
using RacingProject.InputSystem;
using RacingProject.Vehicle;

namespace RacingProject.Tests
{
    /// <summary>
    /// EditMode verification of the arcade vehicle: throttle drives it forward and steering
    /// rotates it. Physics is stepped manually (Physics.Simulate) and the controller's private
    /// Awake/FixedUpdate are invoked via reflection, so this runs fully synchronously without
    /// entering Play mode. Automated check required after physics changes
    /// (see .cursor/rules/agent-workflow.mdc).
    /// </summary>
    public class DriveTests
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
        private static readonly MethodInfo AwakeMethod =
            typeof(VehicleController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo FixedUpdateMethod =
            typeof(VehicleController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo StartMethod =
            typeof(VehicleController).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _ground;
        private GameObject _car;
        private VehicleController _vc;
        private StubInput _input;
        private VehicleData _data;
        private SimulationMode _prevMode;

        [SetUp]
        public void SetUp()
        {
            _prevMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;

            var slick = new PhysicsMaterial("Slick")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };

            _ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _ground.transform.localScale = new Vector3(40f, 1f, 40f);
            _ground.GetComponent<Collider>().sharedMaterial = slick;

            _car = new GameObject("CarUnderTest");
            _car.transform.position = new Vector3(0f, 1f, 0f);

            var rb = _car.AddComponent<Rigidbody>();
            rb.mass = 1000f;
            rb.linearDamping = 0.1f;
            rb.angularDamping = 1f;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            var box = _car.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.8f, 0.5f, 3.6f);
            box.center = new Vector3(0f, 0.35f, 0f);
            box.sharedMaterial = slick;

            _input = _car.AddComponent<StubInput>();

            _data = ScriptableObject.CreateInstance<VehicleData>();
            _data.maxSpeed = 38f; _data.accelerationForce = 20f; _data.brakeForce = 30f;
            _data.gripAmount = 9.5f; _data.turnSpeed = 130f; _data.highSpeedSteerReduction = 0.45f;
            _data.driftGripMultiplier = 0.45f;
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

        [Test]
        public void Throttle_Moves_Car_Forward()
        {
            Step(40); // settle WheelColliders on ground
            float startZ = _car.transform.position.z;

            _input.throttle = 1f;
            Step(180); // ~3.6s at 50 Hz

            float traveled = _car.transform.position.z - startZ;
            Assert.Greater(traveled, 5f, "Throttle should drive the car forward (W/Up).");
        }

        [Test]
        public void Steering_Rotates_Car()
        {
            Step(40); // settle WheelColliders on ground
            _input.throttle = 1f;
            Step(60); // build speed first

            float yaw0 = _car.transform.eulerAngles.y;
            _input.steer = 1f;
            Step(120);

            float yaw1 = _car.transform.eulerAngles.y;
            float delta = Mathf.Abs(Mathf.DeltaAngle(yaw0, yaw1));
            Assert.Greater(delta, 10f, "Steering should rotate the car.");
        }
    }
}
