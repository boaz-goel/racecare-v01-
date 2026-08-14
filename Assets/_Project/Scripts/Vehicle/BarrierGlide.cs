using UnityEngine;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Wall behavior per the track rules: you can never fall off the track, and hitting the
    /// fence costs speed instead of ending the run. The body is a trigger shell, so wall
    /// boxes report through OnTriggerStay: we kill the into-wall velocity component (glide
    /// along the wall), push gently back inside, and bleed speed down toward the barrier's
    /// SpeedMultiplier cap (0.55 ≈ half speed) while touching.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BarrierGlide : MonoBehaviour
    {
        private const float PushOutAccel = 14f;     // m/s² away from the wall face
        private const float SpeedBleedPerSec = 2.2f; // how fast speed decays toward the cap

        private Rigidbody _rb;
        private VehicleController _vc;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _vc = GetComponent<VehicleController>();
        }

        private void OnTriggerStay(Collider other)
        {
            var profile = other.GetComponent<TrackSurfaceProfile>();
            if (profile == null || profile.Kind != TrackSurfaceProfile.SurfaceKind.Barrier) return;

            // Wall face normal, flattened. ClosestPoint only works on primitives and
            // CONVEX meshes — the generated GP walls are one long non-convex mesh, so
            // probe those with short radial rays against the collider itself instead
            // (Collider.Raycast supports non-convex; no warnings, exact face normals).
            Vector3 com = _rb.worldCenterOfMass;
            Vector3 normal;
            var mc = other as MeshCollider;
            if (mc != null && !mc.convex)
            {
                normal = Vector3.zero;
                float bestDist = float.MaxValue;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 0.25f;
                    Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    if (other.Raycast(new Ray(com, dir), out RaycastHit hit, 6f) &&
                        hit.distance < bestDist)
                    {
                        bestDist = hit.distance;
                        normal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                    }
                }
            }
            else
            {
                Vector3 closest = other.ClosestPoint(com);
                normal = com - closest;
                normal.y = 0f;
            }
            if (normal.sqrMagnitude < 0.0001f)
                normal = -transform.forward;
            normal.Normalize();

            // Glide: remove only the velocity component driving INTO the wall.
            Vector3 vel = _rb.linearVelocity;
            float into = Vector3.Dot(vel, -normal);
            if (into > 0f)
                vel += normal * into;

            // Rubbing the wall bleeds speed toward the barrier cap (never a full stop).
            float cap = Mathf.Max(8f, (_vc != null && _vc.Data != null ? _vc.Data.maxSpeed : 40f)
                                      * profile.SpeedMultiplier);
            Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
            float speed = horiz.magnitude;
            if (speed > cap)
            {
                float newSpeed = Mathf.MoveTowards(speed, cap, SpeedBleedPerSec * speed * Time.fixedDeltaTime);
                Vector3 slowed = horiz.normalized * newSpeed;
                vel = new Vector3(slowed.x, vel.y, slowed.z);
            }

            _rb.linearVelocity = vel;
            _rb.AddForce(normal * (PushOutAccel * _rb.mass), ForceMode.Force);
        }
    }
}
