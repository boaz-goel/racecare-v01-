using UnityEngine;
using RacingProject.Utility;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// The driver "head": a big white ball on the roof that moves like a real head
    /// would — lagging behind acceleration, leaning into corners, springing back on
    /// landings. Secondary animation driven by the car's rigidbody, played back on
    /// stop-motion steps (SteppedMotion) so it reads hand-animated, while the car
    /// itself stays physics-smooth.
    /// </summary>
    public class RoofHeadBobble : MonoBehaviour
    {
        // FOLLOW-THROUGH tuning: soft spring + light damping = the head is the LAST
        // thing to join any movement — it trails the body, overshoots, and settles
        // with a wobble. (Classic overlapping-action: car moves, body leans, head
        // arrives late.)
        // Build 007: bob amplified ~25% (offset + tilt) — more life, same spring feel.
        // Cosmetic only: this never touches driving physics (locked project rule).
        [SerializeField] private float _spring = 26f;
        [SerializeField] private float _damping = 4.5f;
        [SerializeField] private float _accelToOffset = 0.021f;
        [SerializeField] private float _maxOffset = 0.30f;
        [SerializeField] private float _tiltDegreesPerMeter = 410f;

        /// <summary>Reuse this spring-lag for other appendages (corner flag, antenna…).
        /// Lower spring/damping = lazier follow-through, joins the motion even later.</summary>
        public void Configure(float spring, float damping, float accelToOffset,
            float maxOffset, float tiltDegreesPerMeter)
        {
            _spring = spring;
            _damping = damping;
            _accelToOffset = accelToOffset;
            _maxOffset = maxOffset;
            _tiltDegreesPerMeter = tiltDegreesPerMeter;
        }

        private Rigidbody _rb;
        private Vector3 _restLocalPos;
        private Vector3 _offset;
        private Vector3 _offsetVel;
        private Vector3 _lastVel;

        private void Start()
        {
            _rb = GetComponentInParent<Rigidbody>();
            _restLocalPos = transform.localPosition;
            if (_rb != null) _lastVel = _rb.linearVelocity;
        }

        private void LateUpdate()
        {
            if (_rb == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // world acceleration → head lags the OPPOSITE way (inertia)
            Vector3 accel = (_rb.linearVelocity - _lastVel) / dt;
            _lastVel = _rb.linearVelocity;
            Vector3 localAccel = transform.parent != null
                ? transform.parent.InverseTransformDirection(accel)
                : accel;

            Vector3 target = Vector3.ClampMagnitude(-localAccel * _accelToOffset, _maxOffset);
            target.y *= 0.55f; // vertical hits softer than lateral whip

            // spring-damper chase — SMOOTH presentation (the stop-motion quantization
            // didn't read well in motion and was dropped)
            Vector3 force = (target - _offset) * _spring - _offsetVel * _damping;
            _offsetVel += force * dt;
            _offset += _offsetVel * dt;

            transform.localPosition = _restLocalPos + _offset;
            transform.localRotation = Quaternion.Euler(
                _offset.z * _tiltDegreesPerMeter,   // nod forward/back
                0f,
                -_offset.x * _tiltDegreesPerMeter); // tip into corners
        }
    }
}
