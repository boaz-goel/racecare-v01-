using UnityEngine;
using RacingProject.Data;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Full driving-feel preset for manual R&amp;D (docs/design-feel.md).
    /// RC-buggy target: burst power, planted grip, bouncy visuals, wild machine at high speed.
    /// </summary>
    [CreateAssetMenu(fileName = "FeelProfile", menuName = "RacingProject/Driving Feel Profile")]
    public class DrivingFeelProfile : ScriptableObject
    {
        [Header("Identity")]
        public string profileName = "RC Buggy Exploration";

        [Header("Power & Top Speed")]
        [Tooltip("Max speed (m/s). 55.56 ≈ 200 km/h.")]
        public float maxSpeedMs = 55.56f;
        [Tooltip("Forward acceleration — engine force. Higher = faster burst.")]
        public float accelerationForce = 32f;
        [Tooltip("Brake / reverse force.")]
        public float brakeForce = 34f;
        [Tooltip("Throttle response — how fast input reaches 100%. Higher = instant RC feel.")]
        public float throttleResponse = 6.2f;
        [Tooltip("Arcade thrust multiplier on the body — extra push beyond wheels.")]
        public float arcadeDriveGain = 0.88f;
        [Tooltip("From 0.5 to 1: speed % where acceleration tapers toward max.")]
        public float speedBuildTaperStart = 0.68f;
        [Tooltip("NITRO — speed-cap bonus during the Energy burst, km/h (added to maxSpeedMs).")]
        public float energyBurstSpeedBonusKmh = 160f;
        [Tooltip("NITRO — absolute ceiling during the burst, km/h (never exceeded). Boaz: turbo reduced to 360 (-20% from 450).")]
        public float energyBurstMaxSpeedKmh = 360f;
        [Tooltip("NITRO — extra thrust multiplier during the burst (0.45 = +45%).")]
        public float energyBurstAccelBonus = 0.45f;

        [Header("Steering")]
        [Tooltip("Max steer angle (degrees). Higher = sharper turns.")]
        public float maxSteerAngle = 36f;
        [Tooltip("Steer response speed — higher = 1:1 like an RC remote.")]
        public float steerResponse = 20f;
        [Tooltip("Steer input curve — 1=linear, <1=soft center, >1=sharp at edges.")]
        [Range(0.5f, 1.5f)] public float steerInputExponent = 1f;
        [Tooltip("High-speed steer reduction (0=none, 1=full). Lower = control at speed.")]
        [Range(0f, 1f)] public float highSpeedSteerReduction = 0.82f;

        [Header("Grip & Drift")]
        [Tooltip("Front grip — higher = stable turn-in.")]
        public float frontGrip = 1.55f;
        [Tooltip("Rear grip — higher = less oversteer.")]
        public float rearGrip = 1.52f;
        [Tooltip("Global surface grip multiplier.")]
        public float surfaceGripScale = 1.48f;
        [Tooltip("Grip while drifting (0-1). Lower = longer slides.")]
        [Range(0.1f, 1f)] public float driftGripMultiplier = 0.32f;
        [Tooltip("How much throttle is cut in fast corners.")]
        public float powerSteerCoupling = 0.72f;

        [Header("Weight & Chassis")]
        [Tooltip("Mass (kg). Heavy = planted; light = bouncy.")]
        public float mass = 1680f;
        [Tooltip("Center of mass Y — negative = more stable.")]
        public float centerOfMassY = -0.52f;
        [Tooltip("Linear damping — low = rolls more; high = glued to road.")]
        public float linearDamping = 0.06f;
        [Tooltip("Angular damping — low = freer rotation.")]
        public float angularDamping = 0.95f;
        [Tooltip("Downforce — sticks to road at speed.")]
        public float downforce = 55f;

        [Header("Suspension (physics wheels)")]
        // LANDING BOUNCE (the "rigid landing after a big jump" bug): this profile is the
        // LIVE owner of the WheelCollider suspension — ApplyBaseline() stamps these onto
        // the wheels every runtime, overriding whatever RealisticControlApplier baked into
        // the serialized VehicleController fields (the "multiple appliers, only one live"
        // trap). The old damper (6000 on the asset / 5200 here) sat at damping ratio ζ≈0.85
        // — near-critical, ~0.6% overshoot = NO visible spring compression on landing, and
        // because the damper force is velocity-proportional it bit hardest on the fastest
        // (long-airtime) landings — the exact symptom. Values now match the sanctioned
        // RealisticControlBaseline landing tuning (ζ≈0.44 → one clean squash-and-settle,
        // more travel so the compression reads). Keep spring/damper in that ratio band.
        [Tooltip("Spring stiffness — higher = stiffer/bouncier.")]
        public float suspensionSpring = 38000f;
        [Tooltip("Damper — low = bounce; high = cushioned. Keep ζ≈0.44 (≈spring/2·√(spring·420)) so landings squash & settle instead of snapping rigid.")]
        public float suspensionDamper = 3500f;
        [Tooltip("Suspension travel length — more travel makes the landing compression read at a glance.")]
        public float suspensionDistance = 0.58f;
        [Tooltip("Rest position (0-1).")]
        [Range(0.2f, 0.6f)] public float suspensionTarget = 0.48f;

        [Header("Visual Bounce (mesh only)")]
        [Tooltip("Body bob — higher = bouncy RC buggy.")]
        public float bodyBounce = 0.38f;
        [Tooltip("Body roll in corners.")]
        public float bodyRollGain = 3.6f;
        [Tooltip("Body pitch under accel/brake.")]
        public float bodyPitchGain = 2.8f;
        [Tooltip("Overshoot — springs-on-buggy look beyond physics.")]
        public float visualOvershoot = 3.2f;

        [Header("Speed Machine Layer (wild at high speed)")]
        [Tooltip("From 0: wild machine starts. 0.55 = from ~110 km/h.")]
        [Range(0.3f, 0.85f)] public float machineStartSpeed01 = 0.52f;
        [Tooltip("How much angular damping drops at speed — more freedom.")]
        [Range(0f, 0.6f)] public float machineAngularDampingDrop = 0.35f;
        [Tooltip("FOV bonus at high speed.")]
        [Range(0f, 18f)] public float machineFovBonus = 10f;
        [Tooltip("Motion blur bonus.")]
        [Range(0f, 0.5f)] public float machineBlurBonus = 0.28f;
        [Tooltip("Camera tunnel close-in.")]
        [Range(0f, 4f)] public float machineTunnelBonus = 2.2f;
        [Tooltip("Depth warp / chromatic aberration.")]
        [Range(0f, 0.35f)] public float machineLensDistortion = 0.14f;

        [Header("Camera Baseline")]
        public float cameraBaseFov = 58f;
        public float cameraFollowLag = 11f;
        public float cameraRotationLag = 10f;

        /// <summary>Apply baseline values from this profile (no speed machine).</summary>
        public void ApplyBaseline(VehicleController vehicle, VehicleSuspensionVisual visuals)
        {
            if (vehicle == null) return;

            var data = vehicle.Data;
            if (data != null)
            {
                data.maxSpeed = maxSpeedMs;
                data.accelerationForce = accelerationForce;
                data.brakeForce = brakeForce;
                data.highSpeedSteerReduction = highSpeedSteerReduction;
                data.driftGripMultiplier = driftGripMultiplier;
                // NITRO ceiling (Boaz: "turbo to 450") — previously only lived on whichever
                // VehicleData asset the car happened to reference (e.g. ApexSpeedster.asset),
                // NOT on this profile, so it was invisible to the "one file owns the feel"
                // rule and easy to miss. Now this profile is the single source of truth.
                data.energyBurstSpeedBonusKmh = energyBurstSpeedBonusKmh;
                data.energyBurstMaxSpeedKmh = energyBurstMaxSpeedKmh;
                data.energyBurstAccelBonus = energyBurstAccelBonus;

                // DIFFICULTY (player's main-menu tier) is the FINAL word on top speed and
                // turbo ceiling — it must survive every re-stamp of this profile: the
                // VehicleStabilityGuarantee re-assert (exec order 50) and live Feel-Designer
                // edits. Stamped LAST here so this profile's own maxSpeedMs/turbo values are
                // only the fallback; the menu choice (Easy 200/300, Med 250/350, Hard 300/400
                // km/h) always wins. Without this the RC profile forced a fixed 300/450 and
                // difficulty silently did nothing on device.
                GameFlow.DifficultyTuning.ApplyTo(data, GameFlow.GameSession.Difficulty);
            }

            vehicle.ApplyFeelBasics(
                mass, centerOfMassY, linearDamping, angularDamping,
                maxSteerAngle, steerResponse, steerInputExponent,
                frontGrip, rearGrip, surfaceGripScale,
                throttleResponse, downforce, arcadeDriveGain, powerSteerCoupling,
                suspensionSpring, suspensionDamper, suspensionDistance, suspensionTarget);

            if (visuals != null)
                visuals.ApplyFeelVisuals(bodyBounce, bodyRollGain, bodyPitchGain, visualOvershoot);
        }

        public float EvaluateMachine01(float speedMs)
        {
            float cap = Mathf.Max(1f, maxSpeedMs);
            float speed01 = Mathf.Clamp01(speedMs / cap);
            if (speed01 <= machineStartSpeed01) return 0f;
            float t = (speed01 - machineStartSpeed01) / (1f - machineStartSpeed01);
            return t * t * (3f - 2f * t);
        }
    }
}
