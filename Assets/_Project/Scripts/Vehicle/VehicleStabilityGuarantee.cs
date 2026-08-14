using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Phase 0 safety net: guarantees a car is physically stable at Play regardless of how the
    /// scene/prefab was authored. Runs after VehicleController's default order so it has the last
    /// word on the Rigidbody, then stamps a known-good feel baseline.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(VehicleController))]
    public class VehicleStabilityGuarantee : MonoBehaviour
    {
        private void Start()
        {
            var rb = GetComponent<Rigidbody>();
            var vc = GetComponent<VehicleController>();
            if (rb == null || vc == null) return;

            // Non-negotiable rigidbody state for a drivable, non-tumbling car.
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Walls slow you down and glide you along — they never hard-stop the run.
            if (GetComponent<BarrierGlide>() == null)
                gameObject.AddComponent<BarrierGlide>();

            // Cartoon drift smoke + offroad dust (neon-night tinted, generated in code).
            if (GetComponent<WheelSmokeVfx>() == null)
                gameObject.AddComponent<WheelSmokeVfx>();

            // THE FLOATY-CAR BUG (Boaz's phone: "Steer max: 28°" while the profile says
            // 36°): this Phase-0 stamp ran AFTER the tuned DrivingFeelProfile and
            // overwrote it with relic values — 28°/6 steering, mass 1200 vs 1680,
            // 3.5x damping. Two systems fought over the car; the wrong one won.
            // The guarantee now stamps feel ONLY when no tuned profile owns the car.
            var applier = GetComponent<DrivingFeelProfileApplier>();
            if (applier != null && applier.Profile != null)
            {
                // re-assert the tuned profile AFTER us, so ours is never the last word
                applier.Profile = applier.Profile;
                Utility.GameLogger.Log("StabilityGuarantee: rigidbody safety only — tuned profile owns the feel", Utility.Tag.VEHICLE);
                return;
            }

            // Proven, safe feel baseline — FALLBACK for cars without a tuned profile.
            vc.ApplyFeelBasics(
                mass: 1200f, centerOfMassY: -0.6f, linearDamping: 0.15f, angularDamping: 3.5f,
                maxSteerAngle: 28f, steerResponse: 6f, steerInputExponent: 1f,
                frontGrip: 2.2f, rearGrip: 2.0f, surfaceGripScale: 1.4f,
                throttleResponse: 3.5f, downforce: 30f, arcadeDriveGain: 1f, powerSteerCoupling: 0.7f,
                suspensionSpring: 45000f, suspensionDamper: 6000f, suspensionDistance: 0.35f, suspensionTarget: 0.5f);
        }
    }
}
