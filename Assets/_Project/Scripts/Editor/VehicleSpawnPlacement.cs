using UnityEditor;
using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>Raycast-based spawn on asphalt — avoids shoulder/barrier lips and segment box seams.</summary>
    public static class VehicleSpawnPlacement
    {
        public static void PlaceOnSample(GameObject car, SkillCircuitSpline.Sample sample, float lateralOffset,
            float surfaceLift)
        {
            if (car == null) return;

            var controller = car.GetComponent<VehicleController>();
            Vector3 flatFwd = Vector3.ProjectOnPlane(sample.Tangent, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);

            Vector3 aim = sample.Center + sample.Right * lateralOffset;
            if (TryPlaceOnAsphalt(car.transform, controller, aim, rot, surfaceLift))
                return;

            Vector3 fallback = sample.Center + sample.Up * surfaceLift;
            float originHeight = controller != null
                ? controller.GroundedOriginHeightAboveContact + 0.08f
                : 1.35f;
            car.transform.SetPositionAndRotation(fallback + sample.Up * originHeight, rot);

            var rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            EditorUtility.SetDirty(car);
        }

        private static bool TryPlaceOnAsphalt(Transform car, VehicleController controller, Vector3 aim,
            Quaternion rot, float surfaceLift)
        {
            Physics.SyncTransforms();
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            int mask = trackLayer >= 0 ? (1 << trackLayer) : ~0;
            float originHeight = controller != null
                ? controller.GroundedOriginHeightAboveContact + 0.08f
                : 1.35f;

            Vector3[] probes =
            {
                aim,
                aim + Vector3.right * 0.6f,
                aim - Vector3.right * 0.6f,
                aim + Vector3.forward * 0.8f,
                aim - Vector3.forward * 0.8f,
            };

            RaycastHit best = default;
            float bestScore = float.MaxValue;
            bool found = false;

            foreach (Vector3 probe in probes)
            {
                var origin = new Vector3(probe.x, probe.y + surfaceLift + 80f, probe.z);
                if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 200f, mask,
                        QueryTriggerInteraction.Ignore))
                    continue;

                var profile = hit.collider.GetComponent<TrackSurfaceProfile>();
                if (profile != null && profile.Kind != TrackSurfaceProfile.SurfaceKind.Asphalt)
                    continue;

                float score = Vector3.Distance(new Vector3(probe.x, 0f, probe.z),
                    new Vector3(hit.point.x, 0f, hit.point.z));
                if (score < bestScore)
                {
                    bestScore = score;
                    best = hit;
                    found = true;
                }
            }

            if (!found) return false;

            Vector3 pos = best.point + best.normal * originHeight;
            car.SetPositionAndRotation(pos, rot);

            var rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            EditorUtility.SetDirty(car);
            return true;
        }
    }
}
