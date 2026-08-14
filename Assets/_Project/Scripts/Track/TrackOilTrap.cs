using System.Collections.Generic;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.Track
{
    /// <summary>
    /// Slippery patch — bleeds speed and adds a small yaw kick (banana/oil trap feel).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrackOilTrap : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _speedBleedPerSecond = 14f;
        [SerializeField, Min(0f)] private float _yawKickDegPerSecond = 55f;

        private readonly HashSet<Rigidbody> _active = new HashSet<Rigidbody>();

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other) => TryRegister(other);
        private void OnTriggerStay(Collider other) => TryRegister(other);
        private void OnTriggerExit(Collider other) => TryUnregister(other);

        private void FixedUpdate()
        {
            if (_active.Count == 0) return;
            var snapshot = new List<Rigidbody>(_active);
            float dt = Time.fixedDeltaTime;

            foreach (var rb in snapshot)
            {
                if (rb == null) { _active.Remove(rb); continue; }
                ApplyTrap(rb, dt);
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

        private void ApplyTrap(Rigidbody rb, float dt)
        {
            Vector3 vel = rb.linearVelocity;
            Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
            float speed = horiz.magnitude;
            if (speed > 0.3f)
            {
                float bleed = _speedBleedPerSecond * dt;
                float newSpeed = Mathf.Max(speed - bleed, speed * 0.92f);
                Vector3 dir = horiz / speed;
                rb.linearVelocity = new Vector3(dir.x * newSpeed, vel.y, dir.z * newSpeed);
            }

            float yawRad = _yawKickDegPerSecond * Mathf.Deg2Rad * dt;
            float sign = Mathf.Sign(Vector3.Dot(rb.transform.right, horiz));
            if (Mathf.Abs(sign) < 0.01f) sign = Random.value > 0.5f ? 1f : -1f;
            rb.AddTorque(Vector3.up * (yawRad * rb.mass * sign), ForceMode.Impulse);
        }
    }
}
