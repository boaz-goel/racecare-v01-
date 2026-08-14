using System.Collections.Generic;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.Track
{
    /// <summary>
    /// Runoff / shoulder strip: bleeds horizontal speed when the player car touches it.
    /// Keeps the car on the circuit without launching or flipping — future wide highways
    /// will use similar edge strips before full traffic chaos lanes exist.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrackShoulderSlowdown : MonoBehaviour
    {
        [Tooltip("Horizontal speed removed per second while on the shoulder (m/s).")]
        [SerializeField, Min(0f)] private float _speedBleedPerSecond = 6f;

        [Tooltip("Extra multiplier applied each physics step (legacy; keep near 1).")]
        [SerializeField, Range(0.9f, 1f)] private float _speedScalePerStep = 0.998f;

        [Tooltip("Downward planting force — 0 avoids the old mud/sink feel.")]
        [SerializeField, Min(0f)] private float _plantingForceG = 0f;

        private readonly HashSet<Rigidbody> _active = new HashSet<Rigidbody>();

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other) => TryRegister(other);
        private void OnTriggerStay(Collider other) => TryRegister(other);
        private void OnTriggerExit(Collider other) => TryUnregister(other);

        private void OnCollisionEnter(Collision collision) => TryRegister(collision.collider);
        private void OnCollisionStay(Collision collision) => TryRegister(collision.collider);
        private void OnCollisionExit(Collision collision) => TryUnregister(collision.collider);

        private void FixedUpdate()
        {
            if (_active.Count == 0) return;
            // Copy to avoid mutation during iteration.
            var snapshot = new List<Rigidbody>(_active);
            foreach (var rb in snapshot)
            {
                if (rb == null) { _active.Remove(rb); continue; }
                ApplySlowdown(rb);
            }
        }

        private void TryRegister(Collider other)
        {
            var rb = other.attachedRigidbody;
            if (rb == null || rb.GetComponent<VehicleController>() == null) return;
            _active.Add(rb);
        }

        private void TryUnregister(Collider other)
        {
            var rb = other.attachedRigidbody;
            if (rb != null) _active.Remove(rb);
        }

        private void ApplySlowdown(Rigidbody rb)
        {
            Vector3 vel = rb.linearVelocity;
            Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
            float speed = horiz.magnitude;
            if (speed < 0.2f) return;

            float dt = Time.fixedDeltaTime;
            float bleed = _speedBleedPerSecond * dt;
            float newSpeed = Mathf.Max(speed * _speedScalePerStep, speed - bleed);

            Vector3 dir = horiz / speed;
            rb.linearVelocity = new Vector3(dir.x * newSpeed, vel.y, dir.z * newSpeed);

            if (_plantingForceG > 0f)
                rb.AddForce(Vector3.down * (_plantingForceG * rb.mass * Physics.gravity.magnitude), ForceMode.Force);

            Vector3 ang = rb.angularVelocity;
            rb.angularVelocity = new Vector3(ang.x * 0.85f, ang.y, ang.z * 0.85f);
        }
    }
}
