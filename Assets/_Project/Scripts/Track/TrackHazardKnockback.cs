using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.Track
{
    /// <summary>
    /// Mario Kart-style bumper: knocks the car sideways and bleeds a bit of speed on contact.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrackHazardKnockback : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _impulse = 14f;
        [SerializeField, Min(0f)] private float _speedBleedMps = 6f;
        [SerializeField, Min(0f)] private float _upwardBoost = 2.2f;

        private void OnCollisionEnter(Collision collision)
        {
            var rb = collision.rigidbody;
            if (rb == null || rb.GetComponent<VehicleController>() == null) return;

            Vector3 away = collision.contactCount > 0
                ? collision.GetContact(0).normal
                : (rb.position - transform.position).normalized;
            away.y = Mathf.Max(away.y, 0.12f);
            away.Normalize();

            rb.AddForce(away * _impulse * rb.mass + Vector3.up * _upwardBoost * rb.mass, ForceMode.Impulse);

            Vector3 vel = rb.linearVelocity;
            Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
            float speed = horiz.magnitude;
            if (speed < 0.4f) return;

            float newSpeed = Mathf.Max(speed - _speedBleedMps, speed * 0.72f);
            Vector3 dir = horiz / speed;
            rb.linearVelocity = new Vector3(dir.x * newSpeed, vel.y, dir.z * newSpeed);
        }
    }
}
