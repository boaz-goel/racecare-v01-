using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Arcade rollover guard: keeps the car drivable (upright) while still allowing
    /// readable body lean. Prevents instant flips during handling iteration.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleRollStabilizer : MonoBehaviour
    {
        [SerializeField] private float _maxRollDegrees = 32f;
        [SerializeField] private float _maxPitchDegrees = 18f;
        [SerializeField] private float _uprightStrength = 140f;
        [SerializeField] private float _rollPitchDamping = 2.2f;

        private Rigidbody _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            var vehicle = GetComponent<VehicleController>();
            if (vehicle != null && vehicle.UseWheelColliders)
            {
                enabled = false;
                return;
            }
        }

        private void FixedUpdate()
        {
            Vector3 localEuler = transform.localEulerAngles;
            float roll = NormalizeAngle(localEuler.z);
            float pitch = NormalizeAngle(localEuler.x);

            float rollExcess = Mathf.Max(0f, Mathf.Abs(roll) - _maxRollDegrees * 0.55f);
            float pitchExcess = Mathf.Max(0f, Mathf.Abs(pitch) - _maxPitchDegrees * 0.55f);

            if (rollExcess > 0f)
            {
                float sign = Mathf.Sign(roll);
                _rb.AddTorque(transform.forward * (-sign * rollExcess * _uprightStrength), ForceMode.Acceleration);
            }

            if (pitchExcess > 0f)
            {
                float sign = Mathf.Sign(pitch);
                _rb.AddTorque(transform.right * (-sign * pitchExcess * _uprightStrength), ForceMode.Acceleration);
            }

            // Damp wild roll/pitch spin (keep yaw for steering) — only when spin is already high.
            Vector3 localAng = transform.InverseTransformDirection(_rb.angularVelocity);
            float damp = Mathf.Clamp01(_rollPitchDamping * Time.fixedDeltaTime);
            if (Mathf.Abs(localAng.x) > 0.75f) localAng.x *= 1f - damp;
            if (Mathf.Abs(localAng.z) > 0.75f) localAng.z *= 1f - damp;
            _rb.angularVelocity = transform.TransformDirection(localAng);

            // Hard safety: if nearly upside-down, snap upright gently (last resort before reset).
            if (transform.up.y < 0.2f)
            {
                Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
                Quaternion target = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, 0.12f);
                _rb.angularVelocity = Vector3.Lerp(_rb.angularVelocity, Vector3.zero, 0.2f);
            }
        }

        private static float NormalizeAngle(float angle)
        {
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }
    }
}
