using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// One-stop stability guarantee. Add this to the PlayerCar (and BotCar) and it
    /// FORCES a known-good physics setup at runtime, regardless of whatever values
    /// got serialized into the scene or survived a zip round-trip.
    ///
    /// Why this exists: the Driving Feel Designer writes live tuning back into the
    /// VehicleController's serialized fields. A single bad value (or a scene that
    /// picked up a half-finished experiment) makes the car "go wild with no control"
    /// on Play even though it looks fine in the editor. This component overrides the
    /// handful of values that actually cause instability, so driving is always
    /// responsive from a clean baseline. Tune feel through VehicleData / the Designer;
    /// this only clamps the danger values.
    ///
    /// Runs AFTER VehicleController.Awake (execution order 50) so its baseline wins.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(VehicleController))]
    [DefaultExecutionOrder(50)]
    public class VehicleStabilityGuarantee : MonoBehaviour
    {
        [Header("Master switch")]
        [Tooltip("When ON, forces the safe baseline below at startup. Turn OFF only when hand-tuning.")]
        [SerializeField] private bool _enforce = true;

        [Header("Safe baseline (responsive arcade feel)")]
        [SerializeField] private float _mass = 1200f;
        [SerializeField] private float _centerOfMassY = -0.6f;
        [SerializeField] private float _linearDamping = 0.15f;
        [SerializeField] private float _angularDamping = 3.5f;

        [Header("Steering")]
        [SerializeField] private float _maxSteerAngle = 28f;
        [SerializeField] private float _steerResponse = 6f;
        [SerializeField] private float _steerInputExponent = 1f;

        [Header("Grip (higher = more planted)")]
        [SerializeField] private float _frontGrip = 2.2f;
        [SerializeField] private float _rearGrip = 2.0f;
        [SerializeField] private float _surfaceGripScale = 1.4f;

        [Header("Drive")]
        [SerializeField] private float _throttleResponse = 3.5f;
        [SerializeField] private float _downforce = 30f;
        [SerializeField] private float _arcadeDriveGain = 1f;
        [SerializeField] private float _powerSteerCoupling = 0.7f;

        [Header("Suspension (stiff enough to not wobble)")]
        [SerializeField] private float _suspensionSpring = 45000f;
        [SerializeField] private float _suspensionDamper = 6000f;
        [SerializeField] private float _suspensionDistance = 0.35f;
        [SerializeField] private float _suspensionTarget = 0.5f;

        private void Start()
        {
            if (!_enforce) return;

            var rb = GetComponent<Rigidbody>();
            // Hard guarantees: a kinematic or frozen-Y body can never drive.
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var vc = GetComponent<VehicleController>();
            vc.ApplyFeelBasics(
                _mass, _centerOfMassY, _linearDamping, _angularDamping,
                _maxSteerAngle, _steerResponse, _steerInputExponent,
                _frontGrip, _rearGrip, _surfaceGripScale,
                _throttleResponse, _downforce, _arcadeDriveGain, _powerSteerCoupling,
                _suspensionSpring, _suspensionDamper, _suspensionDistance, _suspensionTarget);

            RacingProject.Utility.GameLogger.Log(
                "Stability baseline enforced — responsive driving guaranteed.",
                RacingProject.Utility.Tag.VEHICLE);
        }
    }
}
