using UnityEngine;
using RacingProject.Data;
using RacingProject.InputSystem;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Arcade vehicle using Unity WheelColliders — stable, editable, wheels glued to the body.
    /// Server authority later: sync throttle/steer/brake inputs only (see docs/research.md).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(0)]
    public class VehicleController : MonoBehaviour
    {
        [SerializeField] private VehicleData _data;
        [SerializeField] private MonoBehaviour _inputSource;

        [Header("Body")]
        [SerializeField, Min(100f)] private float _mass = 2150f;
        [SerializeField] private float _centerOfMassY = -0.52f;
        [SerializeField, Min(0f)] private float _linearDamping = 0.62f;
        [SerializeField, Min(0f)] private float _angularDamping = 1.45f;

        [Header("Wheel layout")]
        [SerializeField] private float _wheelOffsetX = 1.65f;
        [SerializeField] private float _wheelOffsetZ = 1.30f;
        [SerializeField] private float _wheelAnchorY = -0.38f;
        [SerializeField] private float _wheelRadius = 0.62f;
        [SerializeField] private float _suspensionDistance = 0.42f;

        [Header("WheelCollider suspension")]
        [SerializeField] private float _suspensionSpring = 42000f;
        [SerializeField] private float _suspensionDamper = 5800f;
        [SerializeField, Range(0.2f, 0.6f)] private float _suspensionTarget = 0.48f;
        [SerializeField] private float _wheelMass = 22f;
        [SerializeField] private float _wheelDampingRate = 0.8f;
        [SerializeField] private float _forceAppPointDistance = 0.35f;

        [Header("Tires / steering")]
        [SerializeField, Range(5f, 45f)] private float _maxSteerAngle = 25f;
        [SerializeField, Min(0.5f)] private float _steerResponse = 4.5f;
        [SerializeField, Min(0f)] private float _frontGrip = 1.65f;
        [SerializeField, Min(0f)] private float _rearGrip = 1.55f;
        [SerializeField, Min(0f)] private float _steerAssist = 0.78f;
        [SerializeField, Range(0.5f, 1.5f)] private float _steerInputExponent = 0.74f;

        [Header("Drive")]
        [SerializeField, Min(0.5f)] private float _throttleResponse = 1.85f;
        [SerializeField, Min(0f)] private float _downforce = 55f;
        [SerializeField, Range(0f, 2f)] private float _arcadeDriveGain = 1f;
        [SerializeField, Min(0f)] private float _driftMinSpeed = 6f;
        [SerializeField, Range(0.95f, 1.1f)] private float _rearVisualScale = 1f;
        [SerializeField, Min(0f)] private float _powerSteerCoupling = ArcadeHandlingTuning.PowerSteerCoupling;
        [SerializeField, Min(0f)] private float _lateralBalanceStrength = ArcadeHandlingTuning.LateralBalanceStrength;
        [SerializeField, Min(0f)] private float _yawBalanceStrength = ArcadeHandlingTuning.YawBalanceStrength;

        [Range(0.5f, 2.5f)] public float SurfaceGripScale = 1.46f;

        public float SurfaceSpeedMultiplier { get; private set; } = 1f;
        public float SurfaceGripMultiplier { get; private set; } = 1f;
        /// <summary>COSMETICS §5: suspension softness fed by the surface under the wheels
        /// (0 = firm asphalt … 1 = loose). Smoothed so surface seams don't pop.</summary>
        public float SurfaceSuspensionSoftness { get; private set; }
        public float SteerSpeedScale { get; private set; } = 1f;
        public float MaxSteerAtSpeed { get; private set; }
        public float MaxYawRateAtSpeed { get; private set; }
        public float TractionBudget { get; private set; } = 1f;
        public float SpeedBuildFactor { get; private set; } = 1f;
        public float YawRateDeg => _rb != null ? _rb.angularVelocity.y * Mathf.Rad2Deg : 0f;
        public float LateralG { get; private set; }
        /// <summary>Lateral g WITH sign: positive = the car is being pushed to its right
        /// (a left-hand corner), negative = to its left. LateralG throws the sign away, but
        /// the camera roll needs to know which way to lean. Zeroed below the speed floor so
        /// a stale value cannot hold the horizon tilted while parked.</summary>
        public float LateralGSigned { get; private set; }
        public Vector3 HorizontalVelocity
        {
            get
            {
                if (_rb == null) return Vector3.zero;
                var v = _rb.linearVelocity;
                return new Vector3(v.x, 0f, v.z);
            }
        }

        public float CurrentSpeed { get; private set; }
        public float SlipAmount { get; private set; }
        public bool IsDrifting { get; private set; }
        /// <summary>Analog drift intensity [0,1] — lift-to-drift touch gives partials;
        /// buttons/keys/bots are 0 or 1. Scales grip loss, steer authority and boost gain.</summary>
        public float DriftAmount { get; private set; }
        public float WeightTransfer { get; private set; }
        public int GroundedWheelCount { get; private set; }
        public float InputThrottle { get; private set; }
        /// <summary>The car's Energy battery (skill economy — see EnergyBattery.cs).</summary>
        public EnergyBattery Energy { get; private set; }
        /// <summary>Raw Energy-activate input (Shift / RB / ENERGY touch). Bots report false.</summary>
        public bool EnergyActivateInput => _input != null && _input.EnergyActivate;
        public bool EnergyBurstActive => Energy != null && Energy.BurstActive;
        /// <summary>Smoothed burst ramp for camera/VFX layers.</summary>
        public float EnergyBurst01 => Energy != null ? Energy.Burst01 : 0f;
        /// <summary>Raw throttle input BEFORE the start-gate lock — lets the engine
        /// audio rev on the grid while the car stays frozen.</summary>
        public float RawThrottleInput => _input != null ? Mathf.Clamp01(_input.Throttle) : 0f;
        public float VisualSteerAngle { get; private set; }
        public VehicleData Data => _data;

        public void ApplyVehicleData(VehicleData data)
        {
            if (data == null) return;
            _data = data;
            RacingProject.Utility.GameLogger.Log(
                $"Vehicle applied: {_data.vehicleName} ({_data.archetype})",
                RacingProject.Utility.Tag.VEHICLE);
        }
        public bool UseWheelColliders => true;
        public bool PhysicalBody => false;

        public float WheelAnchorLocalY => _wheelAnchorY;
        public float PhysicsRestLength => _suspensionDistance;
        public float PhysicsRestRatio => _suspensionTarget;
        public float PhysicsWheelRadius => _wheelRadius;
        public float WheelOffsetX => _wheelOffsetX;
        public float WheelOffsetZ => _wheelOffsetZ;
        /// <summary>Car-origin height above tire contact at WheelCollider spring rest (targetPosition).</summary>
        public float GroundedOriginHeightAboveContact =>
            -_wheelAnchorY + _wheelRadius + _suspensionDistance * _suspensionTarget;

        private Rigidbody _rb;
        private IVehicleInput _input;
        private WheelCollider[] _wheels = new WheelCollider[4];
        private float _smoothedSteer;
        private float _smoothedThrottle;
        private float _stuckTimer;
        private readonly float[] _compression = new float[4];
        private readonly bool[] _grounded = new bool[4];
        private Vector3 _avgGroundNormal = Vector3.up;
        private Vector3 _lastGoodGroundNormal = Vector3.up;
        private float _groundGraceTimer;

        public struct Config
        {
            public float OffsetX, OffsetZ, AnchorY, Radius, SuspensionDistance;
            public float SuspensionSpring, SuspensionDamper, SuspensionTarget;
            public float WheelMass, WheelDampingRate, ForceAppPointDistance;
            public float ForwardFrictionStiffness, SidewaysFrictionStiffness;
            public float WheelWidth, RearVisualScale;
            public float AuthoredVisualScale; // uniform scale for real-size FBX wheel meshes
        }

        [SerializeField] private float _wheelVisualScale = 1f;

        public bool IsWheelGrounded(int index) => index >= 0 && index < 4 && _grounded[index];
        public float GetWheelCompression(int index) => index >= 0 && index < 4 ? _compression[index] : 0f;

        public Vector3 GetWheelAnchorWorld(int index)
        {
            if (index < 0 || index >= 4 || _wheels[index] == null) return transform.position;
            return _wheels[index].transform.position;
        }

        public Vector3 GetWheelHubWorld(int index)
        {
            if (index < 0 || index >= 4 || _wheels[index] == null) return transform.position;
            _wheels[index].GetWorldPose(out Vector3 pos, out _);
            return pos;
        }

        public Vector3 GetWheelContactPoint(int index)
        {
            if (index < 0 || index >= 4 || _wheels[index] == null) return transform.position;
            return _wheels[index].GetGroundHit(out WheelHit hit) ? hit.point : GetWheelHubWorld(index);
        }

        public Vector3 GetWheelContactNormal(int index)
        {
            if (index < 0 || index >= 4 || _wheels[index] == null) return transform.up;
            return _wheels[index].GetGroundHit(out WheelHit hit) ? hit.normal : transform.up;
        }

        public void GetWheelPose(int index, out Vector3 position, out Quaternion rotation)
        {
            if (index >= 0 && index < 4 && _wheels[index] != null)
                _wheels[index].GetWorldPose(out position, out rotation);
            else
            {
                position = transform.position;
                rotation = transform.rotation;
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            ApplyBodySettings();
            _wheels = VehicleWheelColliderSetup.Ensure(transform, BuildConfig());
            if (_wheels.Length > 0 && _wheels[0] != null)
                _wheels[0].ConfigureVehicleSubsteps(5f, 12, 15);
            ResolveInput();
            if (_data == null)
                RacingProject.Utility.GameLogger.Error("VehicleController has no VehicleData.", RacingProject.Utility.Tag.VEHICLE);
            if (_input == null)
                RacingProject.Utility.GameLogger.Error("VehicleController has no IVehicleInput.", RacingProject.Utility.Tag.INPUT);
            // Every car carries a battery (bots never trigger theirs — fair ladder).
            Energy = GetComponent<EnergyBattery>();
            if (Energy == null) Energy = gameObject.AddComponent<EnergyBattery>();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            UprightChassis();
            SnapToGround();
            Physics.SyncTransforms();
            StartCoroutine(EnsureGroundedAfterPhysics());
        }

        private System.Collections.IEnumerator EnsureGroundedAfterPhysics()
        {
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForFixedUpdate();
                if (GroundedWheelCount >= 2) yield break;
                SnapToGround();
            }
        }

        private void UprightChassis()
        {
            Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);
            if (_rb != null)
            {
                _rb.angularVelocity = Vector3.zero;
                _rb.linearVelocity = Vector3.zero;
            }
        }

        public void SnapToGround()
        {
            if (_rb == null)
                _rb = GetComponent<Rigidbody>();
            if (_rb == null) return;

            Physics.SyncTransforms();
            if (!TrySnapWithMask(GetTrackSurfaceMask()))
                TrySnapWithMask(~0);

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static int GetTrackSurfaceMask()
        {
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            return trackLayer >= 0 ? (1 << trackLayer) : ~0;
        }

        private bool TrySnapWithMask(int mask)
        {
            const float rayDistance = 120f;
            float targetY = float.NaN;
            Vector3[] samples =
            {
                transform.position,
                transform.TransformPoint(new Vector3(-_wheelOffsetX, _wheelAnchorY,  _wheelOffsetZ)),
                transform.TransformPoint(new Vector3( _wheelOffsetX, _wheelAnchorY,  _wheelOffsetZ)),
                transform.TransformPoint(new Vector3(-_wheelOffsetX, _wheelAnchorY, -_wheelOffsetZ)),
                transform.TransformPoint(new Vector3( _wheelOffsetX, _wheelAnchorY, -_wheelOffsetZ)),
            };

            foreach (Vector3 sample in samples)
            {
                if (!TryRaycastGround(sample + Vector3.up * 2f, rayDistance, mask, out RaycastHit hit))
                    continue;

                float carY = (hit.point + hit.normal * GroundedOriginHeightAboveContact).y;
                if (float.IsNaN(targetY) || carY > targetY)
                    targetY = carY;
            }

            if (float.IsNaN(targetY)) return false;

            var p = transform.position;
            p.y = targetY;
            transform.position = p;
            return true;
        }

        private bool TryRaycastGround(Vector3 origin, float distance, int mask, out RaycastHit best)
        {
            best = default;
            var hits = new RaycastHit[8];
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, distance, mask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null) continue;
                if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform))
                    continue;
                // Snap ONLY onto real driving surfaces (they all carry a TrackSurfaceProfile:
                // road/kerb/grass/meadow/split). Everything else — barrier walls, props,
                // gantry pieces, other cars — is not ground. Without this, the recovery
                // could re-seat a beached car on top of whatever it was beached on every
                // 0.85s, holding it in the air forever (the STUCK float Boaz captured).
                if (!hit.collider.TryGetComponent(out RacingProject.Track.TrackSurfaceProfile prof) ||
                    prof.Kind == RacingProject.Track.TrackSurfaceProfile.SurfaceKind.Barrier)
                    continue;
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    best = hit;
                    found = true;
                }
            }
            return found;
        }

        public void RebuildWheels() => _wheels = VehicleWheelColliderSetup.Ensure(transform, BuildConfig());

        /// <summary>Runtime wheel-layout swap (garage skins): offsets/radius/visual scale
        /// in one call, then a full rebuild so colliders + visuals + struts reflow.</summary>
        public void ConfigureWheelLayout(float offsetX, float offsetZ, float radius, float visualScale)
        {
            _wheelOffsetX = offsetX;
            _wheelOffsetZ = offsetZ;
            _wheelRadius = radius;
            _wheelVisualScale = visualScale;
            RebuildWheels();
        }

        public Config BuildConfig() => new Config
        {
            OffsetX = _wheelOffsetX,
            OffsetZ = _wheelOffsetZ,
            AnchorY = _wheelAnchorY,
            Radius = _wheelRadius,
            SuspensionDistance = _suspensionDistance,
            // §5 material response: loose surfaces soften the ride (runoff swallows the
            // wheels a little, rumble strips buzz) — subtle life from the ground.
            SuspensionSpring = _suspensionSpring * (1f - 0.35f * SurfaceSuspensionSoftness),
            SuspensionDamper = _suspensionDamper * (1f - 0.25f * SurfaceSuspensionSoftness),
            SuspensionTarget = _suspensionTarget,
            WheelMass = _wheelMass,
            WheelDampingRate = _wheelDampingRate,
            ForceAppPointDistance = _forceAppPointDistance,
            ForwardFrictionStiffness = _frontGrip * SurfaceGripScale,
            SidewaysFrictionStiffness = _rearGrip * SurfaceGripScale,
            WheelWidth = 0.30f,
            RearVisualScale = _rearVisualScale,
            AuthoredVisualScale = _wheelVisualScale
        };

        private void ApplyBodySettings()
        {
            if (_rb == null)
                _rb = GetComponent<Rigidbody>();
            if (_rb == null) return;

            _rb.mass = _mass;
            _rb.centerOfMass = new Vector3(0f, _centerOfMassY, 0f);
            _rb.linearDamping = _linearDamping;
            _rb.angularDamping = _angularDamping;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // Freeze pitch + roll on flat prototype — banked tracks use AlignRollToTrack sparingly.
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            ConfigureBodyCollider();

            // The body collider is a trigger shell, so PhysX has no solid collider to derive
            // the inertia tensor from and silently falls back to (1,1,1) — a ~1800 kg car with
            // ~1 kg·m² of rotational inertia spins to the engine's angular-velocity ceiling
            // (50 rad/s ≈ 2865°/s) from the slightest wheel torque. Set a realistic box tensor
            // explicitly (chassis ~1.8 w × 1.2 h × 3.6 l) so yaw torques meet real resistance.
            const float bodyW = 1.8f, bodyH = 1.2f, bodyL = 3.6f;
            _rb.inertiaTensorRotation = Quaternion.identity;
            _rb.inertiaTensor = (_rb.mass / 12f) * new Vector3(
                bodyH * bodyH + bodyL * bodyL,
                bodyW * bodyW + bodyL * bodyL,
                bodyW * bodyW + bodyH * bodyH);
            // Belt-and-braces: even a runaway torque cannot exceed ~2 spins/s (default cap is 50 rad/s).
            _rb.maxAngularVelocity = 12f;

            var slick = new PhysicsMaterial("VehicleBodySlick")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            foreach (var col in GetComponents<Collider>())
                col.sharedMaterial = slick;
        }

        private void ConfigureBodyCollider()
        {
            if (!TryGetComponent(out BoxCollider box)) return;
            // Trigger shell — only WheelColliders contact the track (prevents body scrape / flip).
            box.isTrigger = true;
            box.size = new Vector3(1.8f, 0.5f, 3.6f);
            box.center = new Vector3(0f, 0.35f, 0f);
        }

        private void ResolveInput()
        {
            _input = _inputSource as IVehicleInput;
            if (_input == null)
            {
                _input = GetComponent<IVehicleInput>() ?? GetComponentInChildren<IVehicleInput>();
                _inputSource = _input as MonoBehaviour;
            }
        }

        /// <summary>Swap the driver at runtime — autopilot install, future network input
        /// proxies (RACEQUEST_NETWORKING_SPEC). Awake resolves once; this re-resolves.</summary>
        public void SetInputSource(MonoBehaviour source)
        {
            _inputSource = source;
            ResolveInput();
        }

        private void FixedUpdate()
        {
            if (_data == null || _input == null) return;

            float dt = Time.fixedDeltaTime;
            VehicleWheelColliderSetup.ApplyConfig(_wheels, BuildConfig());

            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            CurrentSpeed = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z).magnitude;

            // Race-start lights: while locked, all cars hold still on the grid.
            bool startLocked = RacingProject.Track.RaceStartGate.IsLocked;
            float steerInput = startLocked ? 0f : _input.Steer;
            float throttleInput = startLocked ? 0f : _input.Throttle;

            _smoothedSteer = Mathf.Lerp(_smoothedSteer, ApplySteerCurve(steerInput),
                1f - Mathf.Exp(-_steerResponse * dt));
            _smoothedThrottle = Mathf.MoveTowards(_smoothedThrottle, throttleInput, _throttleResponse * dt);
            InputThrottle = _smoothedThrottle;
            DriftAmount = !startLocked && CurrentSpeed > _driftMinSpeed
                ? Mathf.Clamp01(_input.DriftAmount)
                : 0f;
            IsDrifting = DriftAmount > 0.1f;

            // FLOW can push the car past the tuned top speed — steering fade and the
            // yaw cap must NOT keep shrinking out there, or the car becomes unsteerable
            // right as the player earns their bonus ("race starts well, then something
            // goes wrong" — the wrongness arrived exactly when flow ramped up).
            // Overspeed keeps the same authority as at base max.
            float authoritySpeed = _data != null ? Mathf.Min(CurrentSpeed, _data.maxSpeed) : CurrentSpeed;
            float speedKmh = authoritySpeed * 3.6f;
            float reduction = _data != null ? _data.highSpeedSteerReduction : 0.88f;
            // Analog drift: steer authority + yaw ceiling scale WITH the lift height, so a
            // half drift is a half commitment — not a binary grip on/off switch.
            MaxSteerAtSpeed = Mathf.Lerp(
                SpeedSteerLimiter.MaxSteerDegrees(speedKmh, _maxSteerAngle, reduction),
                _maxSteerAngle, DriftAmount);
            MaxYawRateAtSpeed = Mathf.Lerp(
                SpeedSteerLimiter.MaxYawRateDeg(speedKmh),
                SpeedSteerLimiter.MaxYawRateLowSpeedDeg, DriftAmount);
            // ENERGY BURST relaxes the limiters: 400 km/h you cannot steer is a rail,
            // not a reward. The floors rise so the wheel keeps working — high speed
            // stays risky (less assist headroom), never inert.
            if (EnergyBurstActive)
            {
                MaxSteerAtSpeed = Mathf.Max(MaxSteerAtSpeed,
                    _maxSteerAngle * ArcadeHandlingTuning.EnergyBurstSteerFloor);
                MaxYawRateAtSpeed = Mathf.Max(MaxYawRateAtSpeed,
                    ArcadeHandlingTuning.EnergyBurstYawFloorDeg);
            }
            SteerSpeedScale = _maxSteerAngle > 0.01f ? MaxSteerAtSpeed / _maxSteerAngle : 1f;
            TractionBudget = ComputeTractionBudget();
            SpeedBuildFactor = ComputeSpeedBuildFactor();

            float steerAngle = _smoothedSteer * MaxSteerAtSpeed;
            if (forwardSpeed < -0.5f) steerAngle = -steerAngle;
            VisualSteerAngle = steerAngle;

            bool grounded = UpdateWheelTelemetry();
            ApplySteer(steerAngle);
            ApplyMotorAndBrake(forwardSpeed);
            ApplyArcadeDrive(grounded);
            ApplyDownforce(grounded);
            ApplyAirGravity();
            ApplyCorneringBalance(grounded, steerAngle);
            ApplyYawRateCap();
            AlignRollToTrack(dt);
            SoftClampHorizontalSpeed();
            RecoverIfStuck(dt);
        }

        private void RecoverIfStuck(float dt)
        {
            bool wantsMove = Mathf.Abs(_smoothedThrottle) >= 0.2f;
            bool barelyMoving = CurrentSpeed < 1.2f;
            bool wedgedOnEdge = GroundedWheelCount == 3 && barelyMoving;
            bool losingGrip = GroundedWheelCount < 3 && barelyMoving;

            if (!barelyMoving && CurrentSpeed > 1.2f)
            {
                _stuckTimer = 0f;
                return;
            }

            if (!wedgedOnEdge && !losingGrip)
            {
                if (!wantsMove || !barelyMoving) _stuckTimer = 0f;
                return;
            }

            if (!wantsMove && wedgedOnEdge)
            {
                _stuckTimer = 0f;
                return;
            }

            _stuckTimer += dt;
            if (_stuckTimer < 0.85f) return;

            NudgeTowardTrackCenter();
            // Recovery must pull the car DOWN onto real ground — never lift it up. The old
            // code added +0.35m before confirming ground existed, so a car stuck over a
            // gap / the sea / a wall-top ratcheted higher every 0.85s (the float bug).
            // SnapToGround now ignores barrier tops (see TryRaycastGround), so it lands on
            // the road/meadow beneath a wall instead of on the wall. If nothing is found
            // below, we leave the car alone and let gravity bring it down.
            SnapToGround();

            _stuckTimer = 0f;
        }

        private void NudgeTowardTrackCenter()
        {
            var path = FindFirstObjectByType<TrackPathWaypoints>();
            if (path == null || path.Count < 2) return;

            int idx = BotPathFollowCore.FindNearestForwardIndex(path, transform.position, transform.forward, 0, 24);
            Vector3 toCenter = path.GetCenter(idx) - transform.position;
            toCenter.y = 0f;
            if (toCenter.sqrMagnitude < 0.25f) return;

            _rb.AddForce(toCenter.normalized * (_rb.mass * 5f), ForceMode.Force);
        }

        /// <summary>Match chassis roll only on noticeably banked surfaces.</summary>
        private void AlignRollToTrack(float dt)
        {
            Vector3 normal;
            if (GroundedWheelCount >= 2)
            {
                normal = _avgGroundNormal;
                if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
                _lastGoodGroundNormal = normal;
                _groundGraceTimer = 0.5f;
            }
            else
            {
                _groundGraceTimer -= dt;
                if (_groundGraceTimer <= 0f) return;
                normal = _lastGoodGroundNormal;
            }

            if (Vector3.Dot(normal, Vector3.up) > 0.9999f) return;

            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, normal);
            if (fwd.sqrMagnitude < 0.01f) return;

            Quaternion target = Quaternion.LookRotation(fwd.normalized, normal);
            float blend = 1f - Mathf.Exp(-9f * dt);
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, target, blend));
        }

        /// <summary>Less drive when turning at speed — prevents throttle-on oversteer.</summary>
        private float ComputeTractionBudget()
        {
            if (IsDrifting) return 1f;

            float steer = Mathf.Max(0f, Mathf.Abs(_smoothedSteer) - 0.12f);
            float speedT = Mathf.Clamp01(CurrentSpeed / ArcadeHandlingTuning.PowerSteerSpeedMs);
            float steerT = steer * steer;
            return Mathf.Clamp(1f - speedT * steerT * _powerSteerCoupling, 0.65f, 1f);
        }

        /// <summary>
        /// Progressive top speed — full thrust until ~82% of cap, then taper toward 300 km/h.
        /// </summary>
        private float ComputeSpeedBuildFactor()
        {
            if (_data == null || Mathf.Abs(_smoothedThrottle) < 0.05f) return 0f;

            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            bool reversing = _smoothedThrottle < 0f &&
                             forwardSpeed < ArcadeHandlingTuning.ReverseEngageForwardSpeedMs;
            if (_smoothedThrottle < 0f && !reversing) return 0f;

            float cap = reversing
                ? EffectiveMaxSpeed * ArcadeHandlingTuning.ReverseSpeedFraction
                : EffectiveMaxSpeed;
            if (cap < 0.1f) return 0f;

            float speedRatio = reversing
                ? Mathf.Clamp01(Mathf.Max(0f, -forwardSpeed) / cap)
                : Mathf.Clamp01(CurrentSpeed / cap);
            // PROGRESSIVE DECAY (Boaz's diagram): thrust = (1 - v/cap)^exp — instant
            // punch off the line, then every extra km/h costs more than the last, and
            // the final band toward the cap is an earned grind. No flat zone, no cliff.
            // During an Energy burst `cap` is the raised cap, so the same curve snaps
            // back to near-full thrust — the burst IS the diagram reset.
            float speedTaper = Mathf.Pow(1f - speedRatio, ArcadeHandlingTuning.AccelDecayExponent);

            float straight = 1f - Mathf.Abs(_smoothedSteer);
            float straightFactor = IsDrifting ? 1f : Mathf.Lerp(0.55f, 1f, straight * straight);

            float wheelFactor = GroundedWheelCount switch
            {
                4 => 1f,
                3 => 0.92f,
                2 => 0.8f,
                _ => 0.45f
            };

            return speedTaper * TractionBudget * straightFactor * wheelFactor * SurfaceSpeedMultiplier;
        }

        // CLEAN-DRIVING FLOW (Boaz): the speed ceiling is not fixed — flawless driving
        // raises it by up to +20% (CleanFlowSystem feeds the bonus; one touch resets it).
        private float _flowBonus01;
        private float _flowGrip01;
        public void SetFlowSpeedBonus01(float bonus) => _flowBonus01 = Mathf.Clamp(bonus, 0f, 0.25f);
        // extra grip + downforce that rises with flow — keeps the faster car planted
        public void SetFlowGripBonus01(float bonus) => _flowGrip01 = Mathf.Clamp(bonus, 0f, 0.4f);
        public float FlowSpeedBonus01 => _flowBonus01;

        private float EffectiveMaxSpeed
        {
            get
            {
                float cap = _data.maxSpeed * SurfaceSpeedMultiplier * (1f + _flowBonus01);
                // ENERGY BURST: the cap jumps by the tuned bonus (+200 km/h) under a hard
                // 400 km/h ceiling. The accel decay curve is evaluated against THIS cap,
                // so triggering the battery literally hands the acceleration diagram back.
                if (EnergyBurstActive && _data != null)
                    cap = Mathf.Min(cap + _data.energyBurstSpeedBonusKmh / 3.6f,
                                    _data.energyBurstMaxSpeedKmh / 3.6f);
                return cap;
            }
        }

        private void SoftClampHorizontalSpeed()
        {
            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            float cap = forwardSpeed < -0.5f
                ? EffectiveMaxSpeed * ArcadeHandlingTuning.ReverseSpeedFraction
                : EffectiveMaxSpeed;
            float speed = CurrentSpeed;
            if (speed <= cap * 1.03f) return;
            // BLEED, don't chop: when the burst ends the car can be 200 km/h over the
            // base cap — snapping velocity to cap in one tick is a wall of bricks.
            // Drag it down smoothly instead (~9 m/s² ≈ gentle lift-off engine braking).
            float newSpeed = Mathf.MoveTowards(speed, cap,
                ArcadeHandlingTuning.OverspeedBleedMs2 * Time.fixedDeltaTime);
            Vector3 vel = _rb.linearVelocity;
            Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
            horiz = horiz.normalized * newSpeed;
            _rb.linearVelocity = new Vector3(horiz.x, vel.y, horiz.z);
        }

        private void ApplyCorneringBalance(bool grounded, float steerAngleDeg)
        {
            if (!grounded || IsDrifting) return;

            Vector3 vel = _rb.linearVelocity;
            Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
            float speed = horiz.magnitude;
            if (speed < 4f) { LateralG = 0f; LateralGSigned = 0f; return; }

            float lateral = Vector3.Dot(horiz, transform.right);
            float g = Mathf.Max(1f, Physics.gravity.magnitude);
            LateralG = Mathf.Abs(lateral) / g;
            LateralGSigned = lateral / g;

            float maxLat = ArcadeHandlingTuning.MaxLateralG * Physics.gravity.magnitude;
            if (Mathf.Abs(lateral) > maxLat * 0.2f)
            {
                float targetLat = Mathf.Clamp(lateral, -maxLat, maxLat);
                float correction = (lateral - targetLat) * _lateralBalanceStrength * _rb.mass;
                _rb.AddForce(-transform.right * correction, ForceMode.Force);
            }

            float wheelbase = Mathf.Max(1.5f, _wheelOffsetZ * 2f);
            float steerRad = steerAngleDeg * Mathf.Deg2Rad;
            float forward = Vector3.Dot(horiz, transform.forward);
            float targetYaw = (forward / wheelbase) * Mathf.Tan(steerRad);
            float yaw = _rb.angularVelocity.y;
            float yawError = yaw - targetYaw;

            if (Mathf.Abs(yawError) > 0.12f)
                _rb.AddTorque(Vector3.up * (-yawError * _yawBalanceStrength * _rb.mass), ForceMode.Force);
        }

        private void ApplyYawRateCap()
        {
            if (IsDrifting) return;

            float capRad = MaxYawRateAtSpeed * Mathf.Deg2Rad;
            float yaw = _rb.angularVelocity.y;
            if (Mathf.Abs(yaw) <= capRad) return;

            _rb.angularVelocity = new Vector3(
                _rb.angularVelocity.x,
                Mathf.Sign(yaw) * capRad,
                _rb.angularVelocity.z);
        }

        private void ApplySteer(float steerAngle)
        {
            if (_wheels[0] != null) _wheels[0].steerAngle = steerAngle;
            if (_wheels[1] != null) _wheels[1].steerAngle = steerAngle;
        }

        private void ApplyMotorAndBrake(float forwardSpeed)
        {
            float throttle = _smoothedThrottle;
            float energyKick = EnergyBurstActive ? 1f + _data.energyBurstAccelBonus : 1f;
            float maxMotor = _data.accelerationForce * energyKick * _rb.mass * _wheelRadius * 0.42f;
            float maxBrake = _data.brakeForce * _rb.mass * _wheelRadius * 0.22f;
            float reverseCap = EffectiveMaxSpeed * ArcadeHandlingTuning.ReverseSpeedFraction;
            bool wantsReverse = throttle < -0.05f;
            bool canEngageReverse = forwardSpeed < ArcadeHandlingTuning.ReverseEngageForwardSpeedMs;

            float motor = 0f;
            float brake = 0f;

            if (throttle > 0f && CurrentSpeed < EffectiveMaxSpeed * 1.02f)
                motor = throttle * maxMotor * TractionBudget * SpeedBuildFactor;
            else if (wantsReverse)
            {
                if (canEngageReverse)
                {
                    float reverseSpeed = Mathf.Max(0f, -forwardSpeed);
                    if (reverseSpeed < reverseCap * 1.02f)
                    {
                        motor = throttle * maxMotor * TractionBudget * SpeedBuildFactor *
                                ArcadeHandlingTuning.ReverseMotorScale;
                    }
                }
                else
                    brake = -throttle * maxBrake;
            }

            if (Mathf.Abs(throttle) > 0.05f)
                _rb.WakeUp();

            // flow grip multiplies real tire stiffness too — clean driving = more bite
            float gripMul = SurfaceGripScale * SurfaceGripMultiplier * (1f + _flowGrip01);
            float speedGrip = 1f + Mathf.Clamp01(CurrentSpeed / Mathf.Max(1f, _data.maxSpeed)) *
                ArcadeHandlingTuning.SpeedGripBonus;
            float fwd = _frontGrip * gripMul * speedGrip;
            float side = _rearGrip * gripMul * speedGrip;
            // Half lift = half the grip loss: partial drifts slide, full lift breaks loose.
            float rearGripMul = Mathf.Lerp(1f, _data.driftGripMultiplier, DriftAmount);

            for (int i = 0; i < 4; i++)
            {
                if (_wheels[i] == null) continue;
                bool rear = i >= 2;
                _wheels[i].motorTorque = rear ? motor : 0f;
                _wheels[i].brakeTorque = brake;
                float sideGrip = side * (rear ? rearGripMul : 1f);
                if (!rear && !IsDrifting)
                    sideGrip *= ArcadeHandlingTuning.FrontGripSpeedBias;
                SetWheelFriction(_wheels[i], fwd, sideGrip);
            }
        }

        /// <summary>
        /// Arcade chassis thrust (m/s² from VehicleData) — puts power down smoothly toward maxSpeed.
        /// WheelColliders still handle grip/slip; this prevents the "stuck at 30 km/h" dead zone.
        /// </summary>
        private void ApplyArcadeDrive(bool grounded)
        {
            if (!grounded || GroundedWheelCount < 2 || Mathf.Abs(_smoothedThrottle) < 0.05f) return;

            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            bool reversing = _smoothedThrottle < 0f &&
                             forwardSpeed < ArcadeHandlingTuning.ReverseEngageForwardSpeedMs;

            if (reversing)
            {
                float reverseCap = EffectiveMaxSpeed * ArcadeHandlingTuning.ReverseSpeedFraction;
                float reverseSpeed = Mathf.Max(0f, -forwardSpeed);
                if (reverseSpeed >= reverseCap) return;

                float revHeadroom = reverseCap - reverseSpeed;
                float revRamp = Mathf.Clamp01(revHeadroom / Mathf.Max(6f, reverseCap * 0.35f));
                float revThrust = -_smoothedThrottle * _data.accelerationForce * _rb.mass * _arcadeDriveGain *
                    revRamp * ArcadeHandlingTuning.ReverseMotorScale;
                _rb.AddForce(-transform.forward * revThrust, ForceMode.Force);
                return;
            }

            if (_smoothedThrottle <= 0f) return;

            float speed = CurrentSpeed;
            if (speed >= EffectiveMaxSpeed) return;

            // Chassis thrust in turns at high speed caused snap oversteer — wheels only above threshold.
            float straight = Mathf.Lerp(0.82f, 1f, 1f - Mathf.Abs(_smoothedSteer));
            // Drifting is a committed move, not regular cornering: keep the power down so
            // holding drift costs style-appropriate speed, not a full bleed-off.
            if (IsDrifting) straight = 1f;
            else if (speed > ArcadeHandlingTuning.ChassisThrustMaxSpeedMs && straight < 0.65f) return;

            float headroom = EffectiveMaxSpeed - speed;
            float ramp = Mathf.Clamp01(headroom / Mathf.Max(10f, _data.maxSpeed * 0.18f));
            // The 0.35 floor was launch protection, but held at high speed it defeats
            // the decay curve (thrust never dies near the cap). Keep the floor only in
            // the launch band; above it the curve is the single source of truth.
            float buildFloor = speed < EffectiveMaxSpeed * 0.4f ? 0.35f : 0f;
            float energyKick = EnergyBurstActive ? 1f + _data.energyBurstAccelBonus : 1f;
            float thrust = _smoothedThrottle * _data.accelerationForce * energyKick * _rb.mass *
                _arcadeDriveGain * ramp * Mathf.Max(SpeedBuildFactor, buildFloor) * straight;

            // The decay band starts at a FRACTION of this car's top speed, not at a fixed
            // 76 m/s (274 km/h). As an absolute constant it made every cap above 274 km/h
            // unreachable: Hard asks for 300 but thrust collapsed quadratically from 274, so
            // the last 26 km/h took forever and Hard felt like Medium (Boaz 2026-08-06:
            // "the speed stays the same at every difficulty").
            float bandStart = EffectiveMaxSpeed * ArcadeHandlingTuning.TopSpeedBandStartFrac;
            if (speed > bandStart)
            {
                float band = Mathf.Clamp01((EffectiveMaxSpeed - speed) / Mathf.Max(1f, EffectiveMaxSpeed - bandStart));
                // LINEAR, not squared (2026-08-11). Squaring meant that at halfway through
                // the decay band the car still had only a QUARTER of its thrust, so the top
                // speed was an asymptote rather than a destination — the cap read as 300 in
                // every log and the car sat at 183 on the road. Linear keeps the soft
                // approach that stops the cap arriving as a wall, without making the last
                // stretch cost more time than any straight on the track provides.
                thrust *= band;
            }

            _rb.AddForce(transform.forward * thrust, ForceMode.Force);
        }

        private void ApplyDownforce(bool grounded)
        {
            if (_downforce <= 0f) return;
            float df = _downforce * (1f + _flowGrip01);
            if (grounded)
            {
                // planted: press along the car's up into the road it's sitting on
                _rb.AddForce(-transform.up * (df * CurrentSpeed), ForceMode.Force);
            }
            else
            {
                // AIRBORNE FLOAT FIX: downforce used to cut to ZERO the instant the car
                // left the ground, so on a fast descent it floated as the road dropped
                // away. Keep sucking it toward the WORLD ground (60% strength) so it
                // re-plants instead of gliding. This is why fast tracks floated and
                // Aphrodite (flat, slow) did not.
                _rb.AddForce(Vector3.down * (df * CurrentSpeed * 0.6f), ForceMode.Force);
            }
        }

        private void ApplyAirGravity()
        {
            int airborne = 4 - GroundedWheelCount;
            if (airborne == 0) return;
            float fraction = airborne * 0.25f;
            float g = Physics.gravity.magnitude;
            float pull = g * 1.8f * fraction;
            // nose-up launch off crests: kill upward velocity faster
            float vy = _rb.linearVelocity.y;
            if (vy > 1f)
                pull += Mathf.Min(vy * 2.5f, g * 3f);
            _rb.AddForce(Vector3.down * pull, ForceMode.Acceleration);
        }

        private static void SetWheelFriction(WheelCollider wc, float forward, float sideways)
        {
            if (wc == null) return;
            var f = wc.forwardFriction;
            f.stiffness = forward;
            wc.forwardFriction = f;
            var s = wc.sidewaysFriction;
            s.stiffness = sideways;
            wc.sidewaysFriction = s;
        }

        private bool UpdateWheelTelemetry()
        {
            bool any = false;
            float slipSum = 0f;
            float frontLoad = 0f;
            float rearLoad = 0f;
            float minSpeedMul = 1f;
            float minGripMul = 1f;
            float maxSoftness = 0f;
            Vector3 normalSum = Vector3.zero;
            int normalCount = 0;

            for (int i = 0; i < 4; i++)
            {
                _grounded[i] = false;
                _compression[i] = 0f;
                var wc = _wheels[i];
                if (wc == null) continue;

                if (wc.GetGroundHit(out WheelHit hit))
                {
                    TrackSurfaceProfile profile = null;
                    if (hit.collider != null) hit.collider.TryGetComponent(out profile);

                    // A WALL IS NOT THE GROUND. Wheels scraping the barrier used to
                    // count as grounded, drag the speed cap to the wall's 0.55 multiplier
                    // ("the wild feel disappears after touching the fence" — Boaz), and
                    // feed the wall's HORIZONTAL normal into the ground average, which
                    // made AlignRollToTrack twist the chassis sideways (the weird pose,
                    // wheels off the road). Barrier contacts are ignored by handling.
                    if (profile != null && profile.Kind == TrackSurfaceProfile.SurfaceKind.Barrier)
                        continue;

                    _grounded[i] = true;
                    any = true;
                    wc.GetWorldPose(out Vector3 hub, out _);
                    float along = Vector3.Dot(hub - hit.point, hit.normal) - wc.radius;
                    _compression[i] = Mathf.Clamp01(1f - along / Mathf.Max(0.01f, wc.suspensionDistance));
                    slipSum += Mathf.Abs(hit.sidewaysSlip);
                    if (i < 2) frontLoad += hit.force;
                    else rearLoad += hit.force;

                    if (profile != null)
                    {
                        minSpeedMul = Mathf.Min(minSpeedMul, profile.SpeedMultiplier);
                        minGripMul = Mathf.Min(minGripMul, profile.GripMultiplier);
                        maxSoftness = Mathf.Max(maxSoftness, profile.SuspensionSoftness);
                    }

                    if (hit.normal.sqrMagnitude > 0.01f)
                    {
                        normalSum += hit.normal;
                        normalCount++;
                    }
                }
            }

            _avgGroundNormal = normalCount > 0 ? (normalSum / normalCount).normalized : Vector3.up;

            SurfaceSpeedMultiplier = minSpeedMul;
            SurfaceGripMultiplier = minGripMul;
            // smooth the softness so surface seams don't pop the springs (≈6 Hz blend)
            SurfaceSuspensionSoftness = Mathf.Lerp(SurfaceSuspensionSoftness, maxSoftness,
                1f - Mathf.Exp(-6f * Time.fixedDeltaTime));
            SlipAmount = slipSum * 0.25f;
            float total = Mathf.Max(1f, frontLoad + rearLoad);
            WeightTransfer = Mathf.Clamp((rearLoad - frontLoad) / total, -1f, 1f);
            GroundedWheelCount = 0;
            for (int i = 0; i < 4; i++)
                if (_grounded[i]) GroundedWheelCount++;
            return any;
        }

        private float ApplySteerCurve(float steer)
        {
            if (Mathf.Abs(steer) < 0.001f) return 0f;
            float exp = Mathf.Max(0.5f, _steerInputExponent);
            return Mathf.Sign(steer) * Mathf.Pow(Mathf.Abs(steer), exp);
        }

        public float FrontGrip => _frontGrip;
        public float RearGrip => _rearGrip;

        /// <summary>Live apply from Driving Feel Profile (design-feel R&amp;D tool).</summary>
        public void ApplyFeelBasics(
            float mass, float centerOfMassY, float linearDamping, float angularDamping,
            float maxSteerAngle, float steerResponse, float steerInputExponent,
            float frontGrip, float rearGrip, float surfaceGripScale,
            float throttleResponse, float downforce, float arcadeDriveGain, float powerSteerCoupling,
            float suspensionSpring, float suspensionDamper, float suspensionDistance, float suspensionTarget)
        {
            _mass = mass;
            _centerOfMassY = centerOfMassY;
            _linearDamping = linearDamping;
            _angularDamping = angularDamping;
            _maxSteerAngle = maxSteerAngle;
            _steerResponse = steerResponse;
            _steerInputExponent = steerInputExponent;
            _frontGrip = frontGrip;
            _rearGrip = rearGrip;
            SurfaceGripScale = surfaceGripScale;
            _throttleResponse = throttleResponse;
            _downforce = downforce;
            _arcadeDriveGain = arcadeDriveGain;
            _powerSteerCoupling = powerSteerCoupling;
            _suspensionSpring = suspensionSpring;
            _suspensionDamper = suspensionDamper;
            _suspensionDistance = suspensionDistance;
            _suspensionTarget = suspensionTarget;

            if (_rb == null)
                _rb = GetComponent<Rigidbody>();

            ApplyBodySettings();
            RebuildWheels();
        }

        public void SetRuntimeAngularDamping(float damping)
        {
            if (_rb != null) _rb.angularDamping = damping;
        }
    }
}
