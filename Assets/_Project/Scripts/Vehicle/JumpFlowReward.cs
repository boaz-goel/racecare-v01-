using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// JUMP FLOW (Boaz direction, 2026-07-19): jumps feed the skill economy.
    /// Catch real air at speed and land it clean → the Energy Battery gets a bonus
    /// proportional to airtime. Pure skill, no RNG:
    ///   · must be committed (fast) at take-off — curb-hopping at parking speed pays nothing
    ///   · must land on a driving surface with a recent clean record (no hit cooldown)
    ///   · short crest hops pay a little, a full gap jump pays a lot (capped)
    /// Bots never activate the battery, so this stays a player-skill reward
    /// (GAME_DESIGN fairness: rewards come from skill, never luck).
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    [RequireComponent(typeof(EnergyBattery))]
    public class JumpFlowReward : MonoBehaviour
    {
        [SerializeField] private float _minAirSeconds = 0.35f;   // below this = just a crest, normal earning handles it
        [SerializeField] private float _maxAirSeconds = 3.0f;    // beyond this something went wrong, no reward
        [SerializeField] private float _baseBonus = 0.05f;       // landing a real jump
        [SerializeField] private float _bonusPerAirSecond = 0.06f;
        [SerializeField] private float _maxBonus = 0.20f;        // one jump never fills more than a fifth
        [SerializeField] private float _takeoffSpeedFraction = 0.30f; // of max speed, to arm the reward

        private VehicleController _vc;
        private EnergyBattery _battery;
        private float _airTime;
        private bool _armed;      // fast enough at take-off
        private float _regrant;   // anti-spam gap between rewards

        private void Awake()
        {
            _vc = GetComponent<VehicleController>();
            _battery = GetComponent<EnergyBattery>();
        }

        private void FixedUpdate()
        {
            if (_vc == null || _vc.Data == null || _battery == null) return;
            float dt = Time.fixedDeltaTime;
            if (_regrant > 0f) _regrant -= dt;

            bool airborne = _vc.GroundedWheelCount == 0;
            if (airborne)
            {
                if (_airTime == 0f)
                    _armed = _vc.CurrentSpeed > Mathf.Max(1f, _vc.Data.maxSpeed) * _takeoffSpeedFraction;
                _airTime += dt;
                return;
            }

            if (_airTime > 0f)
            {
                bool cleanLanding = _vc.GroundedWheelCount >= 3 &&
                                    _vc.SurfaceSpeedMultiplier >= 0.9f &&
                                    _battery.HitCooldownRemaining <= 0f;
                if (_armed && cleanLanding && _regrant <= 0f &&
                    _airTime >= _minAirSeconds && _airTime <= _maxAirSeconds)
                {
                    float bonus = Mathf.Min(_maxBonus, _baseBonus + _bonusPerAirSecond * _airTime);
                    _battery.GrantSkillBonus(bonus, "AIR BONUS!");
                    _regrant = 1.0f;
                }
                _airTime = 0f;
                _armed = false;
            }
        }
    }
}
