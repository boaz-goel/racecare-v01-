using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// ENERGY BATTERY (Boaz) — the skill economy that replaced the old hold-to-boost,
    /// now a CHARGE BANK: up to <see cref="MaxCharges"/> (5) turbo charges, banked and
    /// spent independently instead of one continuous "fill → spend → refill from zero"
    /// cycle. Every time the meter fills, it converts into a banked charge and resets to
    /// build the next one — so a disciplined lap can stockpile several charges and fire
    /// them back to back exactly when it matters (the long straight, the pass, the final
    /// sprint), instead of being forced to spend the instant the meter tops out. Skill
    /// picks WHEN AND HOW MANY, not whether you have one — same design language as the
    /// original 3-tier boost (GAME_SPEC §2), just with banked inventory instead of tiers.
    /// Earning charge is pure skill, unchanged:
    ///   · clean driving (on asphalt, committed speed, nothing touched) charges ~5%/s
    ///   · drifting charges an EXTRA ~10%/s on top, scaled by DriftAmount
    ///   · a wall/vehicle hit costs 15% of the CURRENT partial charge and freezes earning for 2.5s
    /// Bots keep EnergyActivate=false, so the ladder stays fair (player-skill reward).
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    [DefaultExecutionOrder(-5)] // battery state settles before VehicleController consumes it
    public class EnergyBattery : MonoBehaviour
    {
        /// <summary>Max banked turbo charges a car can hold at once.</summary>
        public const int MaxCharges = 5;

        /// <summary>Progress [0,1] toward the NEXT banked charge (not toward first use —
        /// see <see cref="Charges"/> for how many are ready to fire).</summary>
        public float Energy01 { get; private set; }
        /// <summary>True once the bank is at capacity (5/5) — old "full battery" meaning
        /// repurposed; UI that watched this for "ready to burst" should prefer <see cref="HasCharge"/>.</summary>
        public bool IsFull => Charges >= MaxCharges;
        /// <summary>How many turbo charges are banked and ready to spend right now.</summary>
        public int Charges { get; private set; } = 1; // race starts with one ready charge
        public bool HasCharge => Charges > 0;
        public bool BurstActive { get; private set; }
        public float BurstRemaining { get; private set; }
        /// <summary>Smoothed 0→1 ramp of the burst for camera/VFX (fast attack, soft release).</summary>
        public float Burst01 { get; private set; }
        /// <summary>Seconds left in the post-hit "dirty" freeze (0 = earning normally).</summary>
        public float HitCooldownRemaining { get; private set; }

        private VehicleController _vc;
        private bool _activateHeld; // edge detection on the input

        private void Awake() => _vc = GetComponent<VehicleController>();

        /// <summary>Trigger a burst, spending one banked charge. Returns success.</summary>
        public bool TryActivate()
        {
            if (BurstActive || !HasCharge || _vc == null || _vc.Data == null) return false;
            if (RacingProject.Track.RaceStartGate.IsLocked) return false;

            Charges--;
            BurstActive = true;
            BurstRemaining = Mathf.Max(0.5f, _vc.Data.energyBurstSeconds);
            RacingProject.UI.DriveEncouragementHud.Notify(
                Charges > 0 ? $"ENERGY! ({Charges} LEFT)" : "ENERGY!",
                RacingProject.UI.EncouragementKind.Energy);
            return true;
        }

        private void FixedUpdate()
        {
            if (_vc == null || _vc.Data == null) return;
            float dt = Time.fixedDeltaTime;
            var data = _vc.Data;

            // input edge → activation (bots always report false)
            bool held = _vc.EnergyActivateInput;
            if (held && !_activateHeld) TryActivate();
            _activateHeld = held;

            if (HitCooldownRemaining > 0f)
                HitCooldownRemaining = Mathf.Max(0f, HitCooldownRemaining - dt);

            if (BurstActive)
            {
                BurstRemaining -= dt;
                if (BurstRemaining <= 0f)
                {
                    BurstActive = false;
                    BurstRemaining = 0f;
                }
                // Energy01 keeps representing progress toward the NEXT charge — a burst
                // no longer drains the gauge, it just spends one already-banked charge.
            }
            else if (!RacingProject.Track.RaceStartGate.IsLocked && HitCooldownRemaining <= 0f)
            {
                Earn(dt, data);
            }

            // camera/VFX ramp: punchy in (0.25s), soft out (0.8s)
            float rampTarget = BurstActive ? 1f : 0f;
            float rampRate = BurstActive ? 4f : 1.25f;
            Burst01 = Mathf.MoveTowards(Burst01, rampTarget, rampRate * dt);
        }

        private void Earn(float dt, RacingProject.Data.VehicleData data)
        {
            if (Charges >= MaxCharges) return; // bank full — nothing more to earn toward

            // GP-circuit probe (2026-07-08) showed the strict conditions froze earning
            // through braking zones and crest-jumps, dropping a perfect run to 12%
            // active. Clean ≠ slow-and-planted: braking for a corner on the line IS
            // clean driving, and catching air off a crest on the racing line too.
            float max = Mathf.Max(1f, data.maxSpeed);
            bool onTrack = _vc.SurfaceSpeedMultiplier >= 0.92f;  // asphalt/kerb only
            bool committed = _vc.CurrentSpeed > max * 0.25f;     // only cruising doesn't count
            bool planted = _vc.GroundedWheelCount >= 2;          // crest air keeps earning
            if (!onTrack || !planted) return; // off the line = no earn (paused, not punished)

            float rate = 0f;
            if (committed)
                rate += data.energyCleanChargePerSecond;              // perfect driving
            rate += data.energyDriftChargePerSecond * _vc.DriftAmount; // drift pays extra

            if (rate <= 0f) return;
            AddProgress(rate * dt);
        }

        /// <summary>Skill bonus from outside systems (e.g., a clean jump landing —
        /// see JumpFlowReward). Adds charge progress; never touches an active burst
        /// (spent charges stay spent), never earns before the start gate drops.</summary>
        public void GrantSkillBonus(float amount01, string message = null)
        {
            if (BurstActive || amount01 <= 0f || _vc == null || _vc.Data == null) return;
            if (RacingProject.Track.RaceStartGate.IsLocked) return;
            if (!string.IsNullOrEmpty(message))
                RacingProject.UI.DriveEncouragementHud.Notify(message, RacingProject.UI.EncouragementKind.Energy);
            AddProgress(amount01);
        }

        /// <summary>Shared overflow-into-a-bank-slot logic: adds to the current partial
        /// charge and, whenever it tops out, converts it into a banked
        /// <see cref="Charges"/> and resets to start building the next one.</summary>
        private void AddProgress(float amount01)
        {
            if (Charges >= MaxCharges) return;
            Energy01 = Mathf.Clamp01(Energy01 + amount01);
            if (Energy01 < 0.999f) return;

            Energy01 = 0f;
            Charges = Mathf.Min(MaxCharges, Charges + 1);
            RacingProject.UI.DriveEncouragementHud.Notify(
                Charges >= MaxCharges ? "TURBO BANK FULL (x5)!" : $"TURBO CHARGE READY (x{Charges})",
                RacingProject.UI.EncouragementKind.Energy);
        }

        /// <summary>Wall/vehicle contact — costs charge and freezes earning briefly.
        /// The chassis is a trigger shell, so hits arrive as OnTriggerEnter; solid
        /// contacts (if any collider setup changes later) land in OnCollisionEnter.</summary>
        private void OnTriggerEnter(Collider other) => HandleContact(other);
        private void OnCollisionEnter(Collision col) => HandleContact(col.collider);

        private void HandleContact(Collider other)
        {
            if (other == null || _vc == null || _vc.Data == null) return;
            if (other.transform.IsChildOf(transform)) return;

            bool isBarrier = other.TryGetComponent(out RacingProject.Track.TrackSurfaceProfile prof) &&
                             prof.Kind == RacingProject.Track.TrackSurfaceProfile.SurfaceKind.Barrier;
            bool isVehicle = !isBarrier && other.GetComponentInParent<VehicleController>() != null;
            if (!isBarrier && !isVehicle) return; // road, props, zones — not a "hit"

            bool hadCharge = Energy01 > 0.02f && !BurstActive;
            if (!BurstActive) // the burst itself is never cancelled — spent energy stays spent
                Energy01 = Mathf.Clamp01(Energy01 - _vc.Data.energyHitPenalty);
            HitCooldownRemaining = Mathf.Max(HitCooldownRemaining, _vc.Data.energyHitCooldownSeconds);
            if (hadCharge)
                RacingProject.UI.DriveEncouragementHud.Notify(
                    "ENERGY LOST", RacingProject.UI.EncouragementKind.Energy);
        }
    }
}
