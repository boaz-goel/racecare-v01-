using UnityEngine;
using RacingProject.CameraRig;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Applies DrivingFeelProfile at runtime + speed-machine layer (wilder at high speed).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class DrivingFeelProfileApplier : MonoBehaviour
    {
        [SerializeField] private DrivingFeelProfile _profile;
        [SerializeField] private VehicleController _vehicle;
        [SerializeField] private VehicleSuspensionVisual _visuals;
        [SerializeField] private SpeedMotionEffects _speedEffects;
        [SerializeField] private ChaseCamera _chaseCamera;

        public DrivingFeelProfile Profile
        {
            get => _profile;
            set
            {
                _profile = value;
                if (_profile != null) _profile.ApplyBaseline(_vehicle, _visuals);
            }
        }

        public float MachineLayer01 { get; private set; }

        private float _baseAngularDamping;

        private void Awake()
        {
            if (_vehicle == null) _vehicle = GetComponent<VehicleController>();
            if (_visuals == null) _visuals = GetComponent<VehicleSuspensionVisual>();
            if (_speedEffects == null)
            {
                var cam = GameObject.Find("Main Camera");
                if (cam != null) _speedEffects = cam.GetComponent<SpeedMotionEffects>();
            }
            if (_chaseCamera == null)
            {
                var cam = GameObject.Find("Main Camera");
                if (cam != null) _chaseCamera = cam.GetComponent<ChaseCamera>();
            }

            if (_profile != null)
            {
                _profile.ApplyBaseline(_vehicle, _visuals);
                _baseAngularDamping = _profile.angularDamping;
            }
            else if (_vehicle != null)
                _baseAngularDamping = 1f;
        }

        private void FixedUpdate()
        {
            if (_profile == null || _vehicle == null) return;

            MachineLayer01 = _profile.EvaluateMachine01(_vehicle.CurrentSpeed);
            float damp = _profile.angularDamping -
                         _profile.machineAngularDampingDrop * MachineLayer01 * _profile.angularDamping;
            _vehicle.SetRuntimeAngularDamping(Mathf.Max(0.15f, damp));
        }

        private void LateUpdate()
        {
            if (_profile == null || _speedEffects == null) return;

            _speedEffects.SetMachineLayer(
                MachineLayer01,
                _profile.machineFovBonus,
                _profile.machineBlurBonus,
                _profile.machineLensDistortion,
                _profile.cameraBaseFov);

            if (_chaseCamera != null)
                _chaseCamera.SetMachineTunnelBonus(_profile.machineTunnelBonus * MachineLayer01);
        }
    }
}
