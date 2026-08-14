using UnityEngine;
using RacingProject.InputSystem;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>Runner AI — optimal path follow with light evade when hunter is close.</summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(VehicleController))]
    public class ChaseRunnerBotDriver : MonoBehaviour, IVehicleInput
    {
        [SerializeField] private TrackPathWaypoints _path;
        [SerializeField] private Transform _hunter;
        [SerializeField, Min(4f)] private float _lookaheadMeters = 28f;
        [SerializeField, Min(40f)] private float _baseSpeedKmh = 118f;
        [SerializeField, Min(40f)] private float _fleeSpeedKmh = 148f;
        [SerializeField, Min(40f)] private float _panicSpeedKmh = 162f;
        [SerializeField, Min(5f)] private float _fleeRadiusMeters = 34f;
        [SerializeField, Min(2f)] private float _panicRadiusMeters = 14f;
        [SerializeField, Min(0f)] private float _evadeLateralMeters = 0.9f;
        [SerializeField, Min(0.5f)] private float _steerGain = 1.28f;
        [SerializeField, Range(0.3f, 1f)] private float _cornerSpeedScale = 0.72f;
        [SerializeField, Min(0f)] private float _startDelaySeconds = 0.35f;

        private VehicleController _vehicle;
        private int _nearestIdx;
        private float _enabledAt;
        private float _stuckTimer;

        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public bool Drift => false;
        public float DriftAmount => 0f;
        public bool EnergyActivate => false;

        public void SetPath(TrackPathWaypoints path) => _path = path;

        public void SetHunter(Transform hunter) => _hunter = hunter;

        private void Awake()
        {
            _vehicle = GetComponent<VehicleController>();
            _enabledAt = Time.time + _startDelaySeconds;
            if (_hunter == null)
            {
                var player = GameObject.Find("PlayerCar");
                if (player != null) _hunter = player.transform;
            }
        }

        private void FixedUpdate()
        {
            if (_path == null || _path.Count < 4 || _vehicle == null)
            {
                Throttle = 0f;
                Steer = 0f;
                return;
            }

            if (Time.time < _enabledAt)
            {
                Throttle = 0f;
                Steer = 0f;
                return;
            }

            _nearestIdx = BotPathFollowCore.FindNearestForwardIndex(
                _path, transform.position, transform.forward, _nearestIdx, 28);

            float lookahead = BotPathFollowCore.AdaptiveLookahead(_vehicle.CurrentSpeed, _lookaheadMeters);
            Vector3 target = BotPathFollowCore.FindLookaheadPoint(_path, _nearestIdx, lookahead);
            target += ComputeEvadeOffset();

            float wantKmh = ComputeTargetSpeedKmh();
            float cruise = 0.72f;
            if (_hunter != null)
            {
                Vector3 toH = _hunter.position - transform.position;
                toH.y = 0f;
                if (toH.magnitude < 6f) cruise = 1f;
            }

            var config = new BotPathFollowCore.FollowConfig
            {
                LookaheadMeters = lookahead,
                SteerGain = _steerGain,
                TargetSpeedKmh = wantKmh,
                CornerSpeedScale = _cornerSpeedScale,
                ThrottleCruise = cruise,
                ThrottleAccelScale = 20f,
                ForwardSearchSteps = 28
            };

            var cmd = BotPathFollowCore.ComputeDrive(_vehicle, transform, target, config, ref _stuckTimer);
            Steer = cmd.Steer;
            Throttle = cmd.Throttle;
        }

        private Vector3 ComputeEvadeOffset()
        {
            if (_hunter == null || _evadeLateralMeters <= 0f) return Vector3.zero;

            Vector3 toHunter = _hunter.position - transform.position;
            toHunter.y = 0f;
            float dist = toHunter.magnitude;
            if (dist > _fleeRadiusMeters * 0.85f) return Vector3.zero;
            if (dist < 4f) return Vector3.zero;

            float t = 1f - dist / _fleeRadiusMeters;
            Vector3 right = transform.right;
            float side = Mathf.Sign(Vector3.Dot(right, toHunter.normalized));
            if (Mathf.Abs(side) < 0.01f) side = 1f;
            return -right * side * _evadeLateralMeters * t * t;
        }

        private float ComputeTargetSpeedKmh()
        {
            float speed = _baseSpeedKmh;

            if (_hunter != null)
            {
                Vector3 toHunter = _hunter.position - transform.position;
                toHunter.y = 0f;
                float dist = toHunter.magnitude;
                float behind = Vector3.Dot(transform.forward, toHunter.normalized);

                if (dist < _panicRadiusMeters || behind < -0.2f)
                    speed = _panicSpeedKmh;
                else if (dist < _fleeRadiusMeters)
                {
                    float t = 1f - dist / _fleeRadiusMeters;
                    speed = Mathf.Lerp(_baseSpeedKmh, _fleeSpeedKmh, t);
                }
            }

            return BotPathFollowCore.ComputeCornerSpeedCap(_path, _nearestIdx, speed, _cornerSpeedScale);
        }
    }
}
