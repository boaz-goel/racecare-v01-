using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// ELASTIC TOY BODY (Boaz: "push the boundaries — elastic movement, classic
    /// animation"): squash &amp; stretch on the car BODY only, driven by a bouncy
    /// underdamped spring — the cartoon language of a rubber toy.
    ///  • hard landing  → squash flat, boing back with overshoot
    ///  • energy burst  → stretches forward like it's being fired from a slingshot
    ///  • hard braking  → nose-heavy compress
    /// SCALE of the visual Body child only — physics never touched (locked rule).
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class ElasticBodyFx : MonoBehaviour
    {
        private VehicleController _vc;
        private Rigidbody _rb;
        private Transform _body;
        private Vector3 _baseScale;

        // underdamped spring per axis: bouncy, settles with visible wobble
        private Vector3 _scale = Vector3.one, _scaleVel;
        private Vector3 _target = Vector3.one;
        private const float K = 210f, C = 9f;

        private int _groundedLast = 4;
        private float _fallSpeed;

        private void Start()
        {
            _vc = GetComponent<VehicleController>();
            _rb = GetComponent<Rigidbody>();
            _body = transform.Find("Body");
            if (_body == null) { enabled = false; return; }
            _baseScale = _body.localScale;
        }

        private void LateUpdate()
        {
            if (_body == null || _vc == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.033f);

            int grounded = _vc.GroundedWheelCount;
            float vy = _rb != null ? _rb.linearVelocity.y : 0f;
            if (grounded < 2) _fallSpeed = Mathf.Min(_fallSpeed, vy);

            // LANDING SQUASH — the harder the fall, the flatter the pancake
            if (grounded >= 2 && _groundedLast < 2 && _fallSpeed < -4f)
            {
                float k = Mathf.Clamp01((-_fallSpeed - 4f) / 14f);
                _scale = new Vector3(1f + 0.14f * k, 1f - 0.22f * k, 1f + 0.14f * k);
                _scaleVel = Vector3.zero;
                _fallSpeed = 0f;
            }
            if (grounded >= 2) _fallSpeed = 0f;
            _groundedLast = grounded;

            // TARGET pose: burst = slingshot stretch; hard brake = nose compress
            float burst = _vc.EnergyBurst01;
            float brake = Mathf.Clamp01(-_vc.InputThrottle) *
                          Mathf.Clamp01(_vc.CurrentSpeed / 20f);
            _target = new Vector3(
                1f - 0.03f * burst + 0.03f * brake,
                1f - 0.04f * burst + 0.02f * brake,
                1f + 0.08f * burst - 0.06f * brake);

            // bouncy spring toward target (the elastic feel lives in the overshoot)
            Vector3 accel = (_target - _scale) * K - _scaleVel * C;
            _scaleVel += accel * dt;
            _scale += _scaleVel * dt;

            _body.localScale = new Vector3(
                _baseScale.x * _scale.x, _baseScale.y * _scale.y, _baseScale.z * _scale.z);
        }
    }
}
