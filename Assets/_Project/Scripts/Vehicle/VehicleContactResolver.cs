using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>Soft bump between cars — prevents sticky jams without hard Vehicle–Vehicle physics.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleContactResolver : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float _separationRadius = 3.8f;
        [SerializeField, Min(0f)] private float _separationForce = 48f;
        [SerializeField, Min(0f)] private float _lateralBleed = 3f;
        [SerializeField, Min(0.5f)] private float _unstackDistance = 1.75f;

        private Rigidbody _rb;
        private static readonly Collider[] Overlap = new Collider[12];

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            VehiclePhysicsBootstrap.Apply();
        }

        private void FixedUpdate()
        {
            if (_rb == null) return;
            SanitizeVelocity(_rb);

            int vehicleLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.Vehicle);
            int mask = vehicleLayer >= 0 ? 1 << vehicleLayer : Physics.AllLayers;
            Vector3 probe = transform.position + Vector3.up * 0.55f;
            int count = Physics.OverlapSphereNonAlloc(probe, _separationRadius, Overlap, mask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var col = Overlap[i];
                if (col == null || col.attachedRigidbody == null || col.attachedRigidbody == _rb) continue;
                var otherRb = col.attachedRigidbody;
                if (otherRb.GetComponent<VehicleController>() == null) continue;

                SanitizeVelocity(otherRb);

                Vector3 delta = transform.position - otherRb.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist < 0.12f)
                    delta = transform.right.sqrMagnitude > 0.01f ? transform.right : Vector3.right;
                if (delta.sqrMagnitude < 0.01f) continue;

                Vector3 away = delta.normalized;
                float mySpeed = HorizontalSpeed(_rb);
                float otherSpeed = HorizontalSpeed(otherRb);
                bool bothSlow = mySpeed < 5.5f && otherSpeed < 5.5f;

                if (bothSlow && dist < _unstackDistance)
                {
                    if (_rb.GetInstanceID() > otherRb.GetInstanceID()) continue;
                    UnstackPair(otherRb, away, dist);
                    continue;
                }

                float forceMul = bothSlow ? 0.35f : 1f;
                float push = _separationForce * forceMul * (1f - Mathf.Clamp01(dist / _separationRadius));
                push = Mathf.Min(push, 28f);

                _rb.AddForce(away * push * _rb.mass, ForceMode.Force);
                otherRb.AddForce(-away * push * otherRb.mass * 0.55f, ForceMode.Force);

                BleedRelativeVelocity(otherRb, away);
            }
        }

        private void UnstackPair(Rigidbody other, Vector3 away, float dist)
        {
            float gap = (_unstackDistance - dist) * 0.55f + 0.35f;
            Vector3 nudge = away * gap;
            _rb.MovePosition(_rb.position + nudge);
            other.MovePosition(other.position - nudge);

            DampHorizontal(_rb, 0.45f);
            DampHorizontal(other, 0.45f);
            Physics.SyncTransforms();
        }

        private static float HorizontalSpeed(Rigidbody rb)
        {
            Vector3 v = rb.linearVelocity;
            return new Vector3(v.x, 0f, v.z).magnitude;
        }

        private void BleedRelativeVelocity(Rigidbody other, Vector3 away)
        {
            Vector3 vel = _rb.linearVelocity;
            Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
            float into = Vector3.Dot(horiz, -away);
            if (into <= 0f) return;
            horiz += away * Mathf.Min(into, _lateralBleed);
            _rb.linearVelocity = new Vector3(horiz.x, vel.y, horiz.z);
        }

        private static void DampHorizontal(Rigidbody rb, float keep)
        {
            Vector3 v = rb.linearVelocity;
            rb.linearVelocity = new Vector3(v.x * keep, v.y, v.z * keep);
            rb.angularVelocity *= keep;
        }

        private static void SanitizeVelocity(Rigidbody rb)
        {
            if (!IsBad(rb.linearVelocity)) return;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        private static bool IsBad(Vector3 v) =>
            float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
            float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z);
    }
}
