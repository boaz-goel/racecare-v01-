using UnityEngine;

namespace RacingProject.Data
{
    /// <summary>
    /// Tunable "feel profile" for a vehicle. This is the data backbone of the Driving Feel
    /// Designer (see docs/design-feel.md): start from a baseline and edit intentionally.
    /// Each archetype gets its own asset instance (a preset).
    /// </summary>
    [CreateAssetMenu(fileName = "NewVehicleData", menuName = "RacingProject/Vehicle Data")]
    public class VehicleData : ScriptableObject
    {
        [Header("Identity")]
        public string vehicleName;
        public VehicleArchetype archetype = VehicleArchetype.GTHybrid;

        [Header("Speed")]
        [Tooltip("Target top speed in m/s (~30-46 = ~108-165 km/h).")]
        public float maxSpeed = 38f;
        [Tooltip("Forward acceleration in m/s^2.")]
        public float accelerationForce = 20f;
        [Tooltip("Brake / reverse acceleration in m/s^2.")]
        public float brakeForce = 30f;

        [Header("Handling")]
        [Tooltip("Legacy raycast field. WheelCollider grip uses VehicleController _frontGrip/_rearGrip.")]
        public float gripAmount = 9.5f;
        [Tooltip("Steering yaw rate in degrees/sec at full steer.")]
        public float turnSpeed = 130f;
        [Range(0f, 1f)]
        [Tooltip("How much steering is reduced at top speed (0 = none, 1 = full).")]
        public float highSpeedSteerReduction = 0.5f;

        [Header("Drift (manual, skill-based)")]
        [Range(0f, 1f)]
        [Tooltip("Grip multiplier while drifting. Lower = slides more.")]
        public float driftGripMultiplier = 0.35f;

        [Header("Energy Battery (see EnergyBattery.cs — skill economy, not a pickup)")]
        [Tooltip("Burst length in seconds once the full battery is triggered.")]
        public float energyBurstSeconds = 6f;
        [Tooltip("Battery charge per second of clean driving (0.06 = full in ~17s).")]
        public float energyCleanChargePerSecond = 0.06f;
        [Tooltip("EXTRA charge per second while drifting, scaled by DriftAmount (stacks with clean rate).")]
        public float energyDriftChargePerSecond = 0.10f;
        [Tooltip("Speed-cap bonus during the burst, km/h (added to the tuned cap).")]
        public float energyBurstSpeedBonusKmh = 160f;
        [Tooltip("Absolute ceiling during the burst, km/h (never exceeded).")]
        public float energyBurstMaxSpeedKmh = 320f;
        [Tooltip("Extra thrust multiplier during the burst (0.45 = +45%). The decay curve mutes the burst punch, so the kick must be explosive (probe 2026-07-08).")]
        public float energyBurstAccelBonus = 0.45f;
        [Tooltip("Battery fraction lost on a wall/vehicle hit.")]
        public float energyHitPenalty = 0.15f;
        [Tooltip("Seconds after a hit during which no energy accrues.")]
        public float energyHitCooldownSeconds = 2.5f;

        [Header("Feel (visual readability)")]
        [Tooltip("Weight transfer magnitude for body pitch under accel/brake. Slightly exaggerated.")]
        public float weightTransfer = 1f;
        [Tooltip("Body roll magnitude in corners. Slightly exaggerated for readability.")]
        public float bodyRoll = 1f;

        [Header("Surface grip modifiers (multipliers)")]
        public float gripAsphalt = 1f;
        public float gripGravel = 0.7f;
        public float gripMud = 0.5f;
        public float gripWet = 0.6f;
    }
}
