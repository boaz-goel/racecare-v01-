using UnityEngine;
using RacingProject.InputSystem;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>Simple spline-following bot — steer toward lookahead, throttle by corner severity.</summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(VehicleController))]
    public class SplineFollowBotDriver : MonoBehaviour, IVehicleInput
    {
        [SerializeField] private TrackPathWaypoints _path;
        [SerializeField, Min(4f)] private float _lookaheadMeters = 26f;
        [SerializeField, Min(40f)] private float _targetSpeedKmh = 128f;
        [SerializeField, Range(0f, 0.2f)] private float _speedJitter = 0.03f;
        [SerializeField, Min(0.5f)] private float _steerGain = 1.28f;
        [SerializeField, Range(0.3f, 1f)] private float _cornerSpeedScale = 0.7f;
        [SerializeField, Min(0f)] private float _startDelaySeconds = 1f;
        [Tooltip("0 = clinical robot, 1 = wild rookie: line wandering, steering wobble, mistakes.")]
        [SerializeField, Range(0f, 1f)] private float _messiness = 0.4f;
        [Tooltip("PERFECT DRIVER: no wander, no wobble, no mistakes — hunts the apex, " +
                 "biasing the line to the inside of every corner. Asphalt only, flat out.")]
        [SerializeField] private bool _perfectLine;

        private VehicleController _vehicle;
        private int _nearestIdx;
        private float _jitterSign = 1f;
        private float _releaseAt = -1f;
        private float _stuckTimer;
        private float _noiseSeed;
        private float _errorUntil;
        private float _nextErrorAt;

        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public bool Drift => false;
        public float DriftAmount => 0f;
        public bool EnergyActivate => false;

        public void SetPath(TrackPathWaypoints path) => _path = path;

        /// <summary>Runtime profile setup — the play-mode twin of BotGridBuilder's
        /// SerializedObject wiring (that path is editor-only). Used by the X-10
        /// autopilot install and any future runtime-spawned grid.</summary>
        public void ConfigureProfile(float targetSpeedKmh, float cornerSpeedScale,
            float lookaheadMeters, float steerGain, float startDelaySeconds,
            float messiness, bool perfectLine)
        {
            _targetSpeedKmh = targetSpeedKmh;
            _cornerSpeedScale = cornerSpeedScale;
            _lookaheadMeters = lookaheadMeters;
            _steerGain = steerGain;
            _startDelaySeconds = startDelaySeconds;
            _messiness = messiness;
            _perfectLine = perfectLine;
        }

        private void Awake()
        {
            _vehicle = GetComponent<VehicleController>();
            _jitterSign = Random.value > 0.5f ? 1f : -1f;
            _noiseSeed = Random.value * 100f;
            _nextErrorAt = Time.time + Random.Range(4f, 12f);
        }

        private void FixedUpdate()
        {
            if (_path == null || _path.Count < 4 || _vehicle == null)
            {
                Throttle = 0f;
                Steer = 0f;
                return;
            }

            // Reaction time counts from the GREEN LIGHT, not from scene load — so the field
            // launches staggered: sharp bots leap, sleepy ones hesitate.
            if (RacingProject.Track.RaceStartGate.IsLocked)
            {
                _releaseAt = Time.time + _startDelaySeconds;
                Throttle = 0f;
                Steer = 0f;
                return;
            }
            if (Time.time < _releaseAt)
            {
                Throttle = 0f;
                Steer = 0f;
                return;
            }

            _nearestIdx = BotPathFollowCore.FindNearestForwardIndex(
                _path, transform.position, transform.forward, _nearestIdx, 24);

            float lookahead = BotPathFollowCore.AdaptiveLookahead(_vehicle.CurrentSpeed, _lookaheadMeters);
            Vector3 target = BotPathFollowCore.FindLookaheadPoint(_path, _nearestIdx, lookahead);

            // OFF-ROAD RECOVERY: a bot that slid onto the grass must fight back to the
            // asphalt, not limp along the fence forever. Detected by lateral distance
            // from the centerline; while recovering: aim straight at the road, no
            // wander, moderate speed until back on line.
            Vector3 nearCenter = _path.GetCenter(_nearestIdx);
            Vector3 lateralOff = transform.position - nearCenter;
            lateralOff.y = 0f;
            bool offRoad = lateralOff.magnitude > 11.5f; // road half-width is 14

            float wantKmh;
            if (offRoad)
            {
                target = BotPathFollowCore.FindLookaheadPoint(_path, _nearestIdx, 12f);
                wantKmh = 85f; // controlled re-entry
            }
            else if (_perfectLine)
            {
                // RACING LINE: bias the aim point toward the INSIDE of the upcoming corner
                // (out-in-out through the apex). Curvature sign from the tangent change ahead.
                Vector3 tanNow = _path.GetTangent(_nearestIdx);
                Vector3 tanAhead = _path.GetTangent((_nearestIdx + 10) % _path.Count);
                float turnSign = Mathf.Sign(Vector3.Cross(tanNow, tanAhead).y);
                float turnAmount = Vector3.Angle(tanNow, tanAhead) / 40f; // 0..~1
                Vector3 toTarget = (target - transform.position).normalized;
                Vector3 lateral = Vector3.Cross(Vector3.up, toTarget);
                target += lateral * (turnSign * Mathf.Min(1f, turnAmount) * 5.5f);

                wantKmh = BotPathFollowCore.ComputeCornerSpeedCap(
                    _path, _nearestIdx, _targetSpeedKmh, _cornerSpeedScale);
            }
            else
            {
                // ALIVE, not on rails: a personal racing line that wanders across the road,
                // so bots run side by side, drift wide, and dive inside — different every lap.
                // The wander fades as speed climbs — at 250+ km/h they commit to the line.
                Vector3 toTarget = (target - transform.position).normalized;
                Vector3 lateral = Vector3.Cross(Vector3.up, toTarget);
                float wander = (Mathf.PerlinNoise(_noiseSeed, _nearestIdx * 0.015f) - 0.5f) * 2f;
                float speedCalm = Mathf.Clamp01(1.55f - _vehicle.CurrentSpeed * 3.6f / 240f);
                target += lateral * (wander * 2.8f * (0.4f + _messiness) * speedCalm);

                wantKmh = BotPathFollowCore.ComputeCornerSpeedCap(
                    _path, _nearestIdx, _targetSpeedKmh, _cornerSpeedScale);
                wantKmh += _targetSpeedKmh * _speedJitter * _jitterSign;
            }

            var config = new BotPathFollowCore.FollowConfig
            {
                LookaheadMeters = lookahead,
                SteerGain = _steerGain,
                TargetSpeedKmh = wantKmh,
                CornerSpeedScale = _cornerSpeedScale,
                ThrottleCruise = 0.88f, // COMPETITIVE: they push, not cruise
                ThrottleAccelScale = 24f,
                ForwardSearchSteps = 24
            };

            var cmd = BotPathFollowCore.ComputeDrive(_vehicle, transform, target, config, ref _stuckTimer);
            Steer = cmd.Steer;
            Throttle = cmd.Throttle;

            if (!_perfectLine)
            {
                // Human hands: constant micro-wobble on the wheel, scaled by messiness.
                Steer += (Mathf.PerlinNoise(Time.time * 1.9f, _noiseSeed) - 0.5f) * 0.16f * _messiness;
                Steer = Mathf.Clamp(Steer, -1f, 1f);

                // Occasional MISTAKES: a lift-off + steering flinch for a moment — the field
                // breathes, gaps open and close, nobody drives like a metronome.
                if (Time.time >= _nextErrorAt)
                {
                    _errorUntil = Time.time + 0.3f + 0.5f * _messiness;
                    _nextErrorAt = Time.time + Random.Range(5f, 18f - 10f * _messiness);
                }
                if (Time.time < _errorUntil)
                {
                    Throttle *= 0.45f;
                    Steer += _jitterSign * 0.12f * _messiness;
                }
            }
        }
    }
}
