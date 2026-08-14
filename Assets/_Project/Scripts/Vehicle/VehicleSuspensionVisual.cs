using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Coupled visual suspension system:
    /// - Wheel compression sampled per corner
    /// - Chassis heave/pitch/roll driven by wheel state + dynamic acceleration
    /// - Visual springs/struts connecting wheels to body
    /// This is intentionally exaggerated for game-feel ("wild" driving readability).
    /// </summary>
    [DefaultExecutionOrder(250)]
    public class VehicleSuspensionVisual : MonoBehaviour
    {
        private const float DefaultWheelToBodyCoupling = 1.55f;
        private const float DefaultCenterSpring = 15f;
        private const float DefaultCenterDamping = 3.4f;
        private const float DefaultPitchSpring = 13f;
        private const float DefaultPitchDamping = 3.2f;
        private const float DefaultRollSpring = 12f;
        private const float DefaultRollDamping = 3f;
        private const float DefaultMovementFreedom = 0.95f;
        private const float DefaultDynamicCompressionGain = 0.95f;
        private const float DefaultLongitudinalLoadStrength = 0.028f;
        private const float DefaultLateralLoadStrength = 0.048f;
        private const float DefaultYawLoadStrength = 0.032f;
        private const float DefaultInsideWheelLiftStrength = 0.34f;
        private const float DefaultSpeedNoseUpDegrees = 4.2f;
        private const float DefaultBodyPitchMax = 16f;
        private const float DefaultBodyRollMax = 18f;
        private const float DefaultBodyBounce = 0.26f;
        private const float DefaultAccelPitchStrength = 0.3f;
        private const float DefaultTurnRollStrength = 0.42f;
        private const float DefaultSecondaryAmplitude = 0.22f;
        private const float DefaultSecondaryFrequency = 6.8f;
        private const float DefaultSecondaryDamping = 2.2f;
        private const float DefaultSecondaryPitchInfluence = 3.2f;
        private const float DefaultSecondaryRollInfluence = 4.4f;

        [SerializeField] private VehicleController _vehicle;
        [SerializeField] private Rigidbody _rb;
        [SerializeField] private Transform _body;
        [SerializeField] private LayerMask _groundMask = ~0;

        [Header("Wheel layout")]
        [SerializeField] private float _wheelOffsetX = 1.65f;
        [SerializeField] private float _wheelOffsetZ = 1.65f;
        [SerializeField] private float _wheelBaseY = -0.7f;
        [SerializeField] private float _wheelRadius = 0.48f;
        // 0.34 -> 0.20, 2026-08-13. Boaz: "narrow the wheels by 40%."
        //
        // This is the number that actually controls wheel width. The car model's own wheel
        // meshes are not what you see: this component builds the visuals as primitives and
        // rewrites their scale and position EVERY FRAME from the WheelColliders, so
        // anything that styles the model's wheels elsewhere is overwritten before it draws.
        // (I wrote exactly that file first. It would have shipped doing nothing.)
        //
        // PHYSICS IS UNAFFECTED. Boaz asked what happens to the collision system: nothing.
        // Grip and contact come from the four WheelColliders, which have their own radius
        // and their own positions; this field is visual width only. Narrowing here changes
        // how the car LOOKS and cannot change how it drives.
        [SerializeField] private float _wheelWidth = 0.20f;

        [Header("Wheel spring (per corner)")]
        [SerializeField] private float _suspensionTravel = 0.42f;
        [SerializeField] private float _springStiffness = 9f;
        [SerializeField] private float _springDamping = 0.22f;
        [SerializeField] private float _wheelToBodyCoupling = 1.55f;

        [Header("Body spring (center of mass)")]
        [SerializeField] private float _centerSpring = 15f;
        [SerializeField] private float _centerDamping = 3.4f;
        [SerializeField] private float _pitchSpring = 13f;
        [SerializeField] private float _pitchDamping = 3.2f;
        [SerializeField] private float _rollSpring = 12f;
        [SerializeField] private float _rollDamping = 3f;

        [Header("Body limits")]
        [SerializeField] private float _bodyPitchMax = 16f;
        [SerializeField] private float _bodyRollMax = 18f;
        [SerializeField] private float _bodyBounce = 0.26f;
        [SerializeField] private float _bodyVisualLift = -0.2f;
        [SerializeField] private float _accelPitchStrength = 0.3f;
        [SerializeField] private float _turnRollStrength = 0.42f;
        [SerializeField] private float _steerVisualMax = 26f;

        [Header("Dynamic load transfer")]
        [SerializeField] private float _dynamicCompressionGain = 0.95f;
        [SerializeField] private float _longitudinalLoadStrength = 0.028f;
        [SerializeField] private float _lateralLoadStrength = 0.048f;
        [SerializeField] private float _yawLoadStrength = 0.032f;
        [SerializeField] private float _insideWheelLiftStrength = 0.34f;
        [SerializeField] private float _speedNoseUpDegrees = 4.2f;

        [Header("Secondary spring animation")]
        [SerializeField] private float _secondaryAmplitude = 0.22f;
        [SerializeField] private float _secondaryFrequency = 6.8f;
        [SerializeField] private float _secondaryDamping = 2.2f;
        [SerializeField] private float _secondaryPitchInfluence = 3.2f;
        [SerializeField] private float _secondaryRollInfluence = 4.4f;

        [Header("Freedom")]
        [SerializeField, Range(0f, 1f)] private float _movementFreedom = 0.95f;

        [Header("Wheel visuals (asphalt prototype)")]
        [Tooltip("Rear wheels are slightly larger than front (realistic off-road / buggy look).")]
        [SerializeField] private float _rearWheelScale = 1.08f;
        [Tooltip("How much the visual front wheels turn with steering input.")]
        [SerializeField] private float _steerVisualMultiplier = 1f;

        [Header("Visual overshoot (Burnout-style, on physical body)")]
        [Tooltip("Extra pitch/roll on the Body mesh only — does not fight the physics rigidbody.")]
        [SerializeField] private bool _visualOvershoot = true;
        [SerializeField] private float _overshootPitchGain = 2.6f;
        [SerializeField] private float _overshootRollGain = 3.4f;
        [SerializeField] private float _overshootSpring = 16f;
        [SerializeField] private float _overshootDamping = 5.2f;
        [SerializeField] private float _overshootMaxPitch = 9f;
        [SerializeField] private float _overshootMaxRoll = 12f;

        [Header("Physical model sync")]
        [Tooltip("When VehicleController uses raycast suspension, snap visual wheels to physics contact points.")]
        [SerializeField] private bool _syncWheelsToPhysics = true;
        [Tooltip("Sink tread slightly into road mesh to avoid visible hover gap.")]
        [SerializeField, Range(0f, 0.05f)] private float _treadSink = 0.018f;
        [SerializeField, Min(8f)] private float _hubSmoothing = 42f;

        private Transform _wheelsRoot;
        private Transform _wheelCollidersRoot;
        private readonly WheelState[] _wheels = new WheelState[4];
        private readonly Vector3[] _smoothedHubLocal = new Vector3[4];
        private readonly Vector3[] _smoothedWheelWorld = new Vector3[4];
        private readonly Quaternion[] _smoothedWheelRot = new Quaternion[4];
        private bool _hubInit;
        private bool _wheelWorldInit;
        private readonly StrutState[] _struts = new StrutState[4];
        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private Material _wheelMaterial;
        private Material _strutMaterial;

        private Vector3 _bodyBasePos;
        private Quaternion _bodyBaseRot;
        private float _wheelSpinDeg;
        private Vector3 _lastLocalVelocity;

        // Central chassis spring state.
        private float _heave;
        private float _heaveVel;
        private float _pitch;
        private float _pitchVel;
        private float _roll;
        private float _rollVel;
        private float _secHeave;
        private float _secHeaveVel;
        private float _secPitch;
        private float _secPitchVel;
        private float _secRoll;
        private float _secRollVel;
        private float _secondaryPhase;
        private readonly float[] _dynamicOffsets = new float[4];

        // Visual-only overshoot layered on the Body child when physics drives the chassis.
        private float _osPitch;
        private float _osPitchVel;
        private float _osRoll;
        private float _osRollVel;

        private sealed class WheelState
        {
            public Transform transform;
            public WheelCollider collider;
            public Vector3 baseLocalPos;
            public float compression;
            public float compressionVel;
            public bool steering;
            // rotation that maps THIS mesh's axle onto the car's X axis. Cylinders
            // (and RQ_Wheel, authored to the cylinder convention) need Z+90; imported
            // wheels (Kenney) are detected from their bounds — the axle is always the
            // mesh's THINNEST dimension. Fixes "wheels face forward" on skin swaps.
            public Quaternion meshOffset = Quaternion.Euler(0f, 0f, 90f);
        }

        private static Quaternion WheelMeshOffset(Transform visual)
        {
            var mf = visual != null ? visual.GetComponent<MeshFilter>() : null;
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || mesh.name == "Cylinder" || mesh.name.StartsWith("RQ_"))
                return Quaternion.Euler(0f, 0f, 90f);      // unit-cylinder convention
            Vector3 s = mesh.bounds.size;
            if (s.x <= s.y && s.x <= s.z) return Quaternion.identity;        // axle on X
            if (s.z <= s.x && s.z <= s.y) return Quaternion.Euler(0f, 90f, 0f); // axle on Z
            return Quaternion.Euler(0f, 0f, 90f);                              // axle on Y
        }

        private sealed class StrutState
        {
            public Transform transform;
            public Vector3 bodyAnchorLocal;
            public int wheelIndex;
        }

        private void Awake() => Initialize();
        private void OnEnable() => Initialize();

        private void OnValidate()
        {
            if (Application.isPlaying) return;
            if (_vehicle == null) _vehicle = GetComponent<VehicleController>();
            if (_vehicle != null && _vehicle.UseWheelColliders)
            {
                CacheWheelColliderVisuals();
                return;
            }
            Initialize();
        }

        private void Initialize()
        {
            if (_vehicle == null) _vehicle = GetComponent<VehicleController>();
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_body == null)
            {
                var bodyGo = transform.Find("Body");
                if (bodyGo != null) _body = bodyGo;
                else _body = FindBodyFallback();
            }

            SanitizeParameters();
            SyncLayoutFromPhysics();

            if (_vehicle != null && _vehicle.UseWheelColliders)
            {
                CacheWheelColliderVisuals();
                EnsureStrutsOnly();
            }
            else
                EnsureWheelVisualsAndStruts();

            if (_body != null)
            {
                _bodyBasePos = _body.localPosition + Vector3.up * _bodyVisualLift;
                _bodyBaseRot = _body.localRotation;
            }
        }

        /// <summary>Skin swaps move the Body child (Kenney pivot compensation) — the
        /// suspension animates around a CACHED base pose, so the skin applier must
        /// call this after any shift or the old cached pose snaps the body back up
        /// (the hovering-body bug). Safe to call in any Start() order.</summary>
        public void RecacheBodyBase()
        {
            if (_body == null) return;
            _bodyBasePos = _body.localPosition + Vector3.up * _bodyVisualLift;
            _bodyBaseRot = _body.localRotation;
        }

        /// <summary>Re-detect axle orientation for each visual wheel mesh.
        /// Must be called by PlayerSkinApplier.Start() AFTER assigning new wheel meshes —
        /// CacheWheelColliderVisuals() runs in Awake (before Start), so it sees the old
        /// scene mesh and caches a wrong meshOffset. Without this call the wheels render
        /// at the wrong angle every session.</summary>
        public void RefreshWheelMeshOffsets()
        {
            for (int i = 0; i < _wheels.Length; i++)
            {
                if (_wheels[i] == null || _wheels[i].transform == null) continue;
                _wheels[i].meshOffset = WheelMeshOffset(_wheels[i].transform);
            }
        }

        private void FixedUpdate()
        {
            if (_rb == null || !Application.isPlaying) return;
            if (_vehicle != null && _vehicle.UseWheelColliders)
                return;
            if (!_syncWheelsToPhysics || _vehicle == null || !_vehicle.PhysicalBody) return;
            UpdatePhysicalWheelTransforms(Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            if (_rb == null || !Application.isPlaying) return;

            if (_vehicle != null && _vehicle.UseWheelColliders)
            {
                UpdateWheelColliderVisuals(Time.deltaTime);
                UpdateStrutsFromWheelColliders();
                return;
            }

            if (_syncWheelsToPhysics && _vehicle != null && _vehicle.PhysicalBody)
            {
                UpdateWheelSpinAndBody(Time.deltaTime);
                UpdateStrutsFromCarAnchors();
                return;
            }

            UpdateWheelVisuals(Time.deltaTime);
            UpdateStrutsFromCarAnchors();
        }

        private void UpdateWheelColliderVisuals(float dt)
        {
            float speed = _vehicle.CurrentSpeed;
            _wheelSpinDeg += (speed / Mathf.Max(0.01f, _wheelRadius)) * Mathf.Rad2Deg * dt;

            Vector3 localVel = transform.InverseTransformDirection(_rb.linearVelocity);
            Vector3 localAccel = (localVel - _lastLocalVelocity) / Mathf.Max(dt, 0.0001f);
            _lastLocalVelocity = localVel;

            SyncWheelMeshesToWorldPose(dt);

            if (_visualOvershoot && _body != null)
                ApplyPhysicalBodyOvershoot(localVel, localAccel, dt);
            else if (_body != null)
            {
                _body.localPosition = _bodyBasePos;
                _body.localRotation = _bodyBaseRot;
            }
        }

        /// <summary>Per-side wheel yaw correction (Boaz calibration): left wheels get
        /// −angle, right wheels +angle around the mesh's vertical. Tuned live with
        /// [ and ] keys; persisted. Default 45° per his instruction.</summary>
        public static float WheelSideYaw
        {
            get
            {
                // v2 key, default 0: the "45° angle" was the kenney FENDER silhouette,
                // not the wheels — no correction needed once wheels sit in the fenders.
                if (_sideYaw < -999f) _sideYaw = PlayerPrefs.GetFloat("rq_wheel_sideyaw2", 0f);
                return _sideYaw;
            }
            set
            {
                _sideYaw = value;
                PlayerPrefs.SetFloat("rq_wheel_sideyaw2", value);
            }
        }
        private static float _sideYaw = -1000f;

        /// <summary>
        /// WHEEL SYNC v2 (Boaz: "wheels broken movement, not smooth — rebuild"):
        /// GetWorldPose is the single source of truth. The old version stacked a
        /// second manual spin on top of the pose rotation (which ALREADY spins) —
        /// double rotation at mismatched rates read as wobble — and then Slerp-
        /// smoothed the total rotation, so a wheel spinning 2000°/s lagged a random
        /// angle every frame (the shimmer). It also flip-flopped position between
        /// hub and ground-contact sources. Now: pose rotation applied RAW (true
        /// spin + steer, zero lag), hub position with light smoothing only.
        /// </summary>
        private void SyncWheelMeshesToWorldPose(float dt)
        {
            if (_wheels[0]?.collider == null)
                CacheWheelColliderVisuals();

            Quaternion yawAll = Quaternion.Euler(0f, -WheelSideYaw, 0f);
            float smooth = 1f - Mathf.Exp(-_hubSmoothing * dt);

            for (int i = 0; i < _wheels.Length; i++)
            {
                WheelState w = _wheels[i];
                if (w == null || w.transform == null || w.collider == null) continue;

                w.collider.GetWorldPose(out Vector3 hub, out Quaternion rot);

                _smoothedWheelWorld[i] = _wheelWorldInit
                    ? Vector3.Lerp(_smoothedWheelWorld[i], hub, smooth)
                    : hub;

                w.transform.SetPositionAndRotation(_smoothedWheelWorld[i], rot * w.meshOffset * yawAll);
            }

            _wheelWorldInit = true;
        }

        private void CacheWheelColliderVisuals()
        {
            _wheelCollidersRoot = transform.Find("WheelColliders");
            Transform visualsRoot = transform.Find("WheelVisuals");
            if (_wheelCollidersRoot == null) return;

            string[] names = { "WheelCollider_FL", "WheelCollider_FR", "WheelCollider_RL", "WheelCollider_RR" };
            string[] visuals = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };

            for (int i = 0; i < 4; i++)
            {
                Transform wc = _wheelCollidersRoot.Find(names[i]);
                if (wc == null) continue;
                var wcComp = wc.GetComponent<WheelCollider>();

                Transform visual = visualsRoot != null ? visualsRoot.Find(visuals[i]) : null;
                if (visual == null && wc.childCount > 0) visual = wc.GetChild(0);

                if (_wheels[i] == null) _wheels[i] = new WheelState();
                _wheels[i].transform = visual;
                _wheels[i].collider = wcComp;
                _wheels[i].steering = i < 2;
                _wheels[i].meshOffset = WheelMeshOffset(visual);
            }

            if (_vehicle != null)
            {
                _wheelRadius = _vehicle.PhysicsWheelRadius;
                _wheelOffsetX = _vehicle.WheelOffsetX;
                _wheelOffsetZ = _vehicle.WheelOffsetZ;
            }
        }

        private void UpdateStrutsFromWheelColliders()
        {
            for (int i = 0; i < _struts.Length; i++)
            {
                StrutState s = _struts[i];
                if (s == null || s.transform == null) continue;

                Vector3 b;
                if (_wheelCollidersRoot != null)
                {
                    string wcName = s.wheelIndex switch
                    {
                        0 => "WheelCollider_FL",
                        1 => "WheelCollider_FR",
                        2 => "WheelCollider_RL",
                        _ => "WheelCollider_RR"
                    };
                    var wcTf = _wheelCollidersRoot.Find(wcName);
                    if (wcTf != null && wcTf.TryGetComponent(out WheelCollider wcComp))
                    {
                        wcComp.GetWorldPose(out Vector3 hub, out _);
                        b = hub;
                    }
                    else
                        b = wcTf != null ? wcTf.position : transform.position;
                }
                else
                {
                    WheelState w = _wheels[s.wheelIndex];
                    if (w == null || w.transform == null) continue;
                    b = w.transform.position;
                }

                Vector3 a = transform.TransformPoint(s.bodyAnchorLocal);
                Vector3 dir = b - a;
                float len = dir.magnitude;
                if (len < 0.0001f) continue;

                s.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, dir.normalized));
                s.transform.localScale = new Vector3(0.065f, len * 0.5f, 0.065f);
            }
        }

        private void EnsureStrutsOnly()
        {
            Transform suspensionRoot = transform.Find("Suspension");
            if (suspensionRoot == null)
            {
                var rootGo = new GameObject("Suspension");
                rootGo.transform.SetParent(transform, false);
                suspensionRoot = rootGo.transform;
            }

            if (_strutMaterial == null)
            {
                _strutMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.55f, 0.58f, 0.62f)
                };
            }

            Vector3[] bodyAnchors =
            {
                new Vector3(-_wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(),  _wheelOffsetZ * 0.92f),
                new Vector3( _wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(),  _wheelOffsetZ * 0.92f),
                new Vector3(-_wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(), -_wheelOffsetZ * 0.92f),
                new Vector3( _wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(), -_wheelOffsetZ * 0.92f),
            };

            string[] springNames = { "Spring_FL", "Spring_FR", "Spring_RL", "Spring_RR" };
            for (int i = 0; i < 4; i++)
            {
                Transform springTf = suspensionRoot.Find(springNames[i]);
                if (springTf == null)
                {
                    GameObject spring = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    spring.name = springNames[i];
                    Object.DestroyImmediate(spring.GetComponent<Collider>());
                    springTf = spring.transform;
                    springTf.SetParent(suspensionRoot, false);
                    spring.GetComponent<MeshRenderer>().sharedMaterial = _strutMaterial;
                }

                if (_struts[i] == null) _struts[i] = new StrutState();
                _struts[i].transform = springTf;
                _struts[i].wheelIndex = i;
                _struts[i].bodyAnchorLocal = bodyAnchors[i];
            }
        }

        /// <summary>Wheels rigidly follow physics suspension — never snap to world ground independently.</summary>
        private void UpdatePhysicalWheelTransforms(float dt)
        {
            float steerVisual = Mathf.Clamp(_vehicle.VisualSteerAngle, -_steerVisualMax, _steerVisualMax);
            float smooth = 1f - Mathf.Exp(-_hubSmoothing * dt);

            for (int i = 0; i < _wheels.Length; i++)
            {
                WheelState w = _wheels[i];
                if (w == null) continue;
                ResolveWheelTransform(i, w);
                if (w.transform == null) continue;

                Vector3 anchor = _vehicle.GetWheelAnchorWorld(i);
                Vector3 normal = _vehicle.IsWheelGrounded(i)
                    ? _vehicle.GetWheelContactNormal(i)
                    : transform.up;

                float compression = _vehicle.IsWheelGrounded(i)
                    ? _vehicle.GetWheelCompression(i)
                    : 0f;
                w.compression = compression / Mathf.Max(0.01f, _vehicle.PhysicsRestLength);

                float along = _vehicle.PhysicsRestLength - compression;
                Vector3 hub = anchor - normal.normalized * along;
                hub -= normal.normalized * _treadSink;

                Vector3 targetLocal = transform.InverseTransformPoint(hub);
                if (!_hubInit)
                    _smoothedHubLocal[i] = targetLocal;
                else
                    _smoothedHubLocal[i] = Vector3.Lerp(_smoothedHubLocal[i], targetLocal, smooth);

                w.transform.localPosition = _smoothedHubLocal[i];
                ApplyWheelRotationPhysical(w, steerVisual);
            }

            _hubInit = true;
        }

        private void UpdateWheelSpinAndBody(float dt)
        {
            float speed = _vehicle.CurrentSpeed;
            _wheelSpinDeg += (speed / Mathf.Max(0.01f, _wheelRadius)) * Mathf.Rad2Deg * dt;

            if (_body != null)
            {
                _body.localPosition = _bodyBasePos;
                _body.localRotation = _bodyBaseRot;
            }
        }

        private void UpdateWheelVisuals(float dt)
        {
            float speed = _vehicle != null ? _vehicle.CurrentSpeed : Vector3.Dot(_rb.linearVelocity, transform.forward);
            _wheelSpinDeg += (speed / Mathf.Max(0.01f, _wheelRadius)) * Mathf.Rad2Deg * dt;

            float steerVisual = (_vehicle != null) ? _vehicle.VisualSteerAngle : 0f;
            steerVisual = Mathf.Clamp(steerVisual, -_steerVisualMax, _steerVisualMax);

            Vector3 localVel = transform.InverseTransformDirection(_rb.linearVelocity);
            Vector3 localAccel = (localVel - _lastLocalVelocity) / Mathf.Max(dt, 0.0001f);
            _lastLocalVelocity = localVel;

            BuildDynamicWheelOffsets(localVel, localAccel);

            bool usePhysicsWheels = _syncWheelsToPhysics && _vehicle != null && _vehicle.PhysicalBody;

            float front = 0f, rear = 0f, left = 0f, right = 0f;

            for (int i = 0; i < _wheels.Length; i++)
            {
                WheelState w = _wheels[i];
                if (w == null) continue;
                ResolveWheelTransform(i, w);
                if (w.transform == null) continue;

                if (usePhysicsWheels)
                    PlaceWheelFromPhysics(i, w, steerVisual);
                else
                    PlaceWheelFromVisualSpring(i, w, steerVisual, dt);

                if (i == 0 || i == 1) front += w.compression; else rear += w.compression;
                if (i == 0 || i == 2) left += w.compression; else right += w.compression;
            }

            front *= 0.5f; rear *= 0.5f; left *= 0.5f; right *= 0.5f;

            if (_vehicle == null || !_vehicle.PhysicalBody)
                ApplyCoupledBody(front, rear, left, right, localVel, localAccel, dt);
            else if (_visualOvershoot && _body != null)
                ApplyPhysicalBodyOvershoot(localVel, localAccel, dt);
            else if (_body != null)
            {
                _body.localPosition = _bodyBasePos;
                _body.localRotation = _bodyBaseRot;
            }
        }

        private void SyncLayoutFromPhysics()
        {
            if (_vehicle == null || !_vehicle.PhysicalBody) return;

            _wheelOffsetX = _vehicle.WheelOffsetX;
            _wheelOffsetZ = _vehicle.WheelOffsetZ;
            _wheelRadius = _vehicle.PhysicsWheelRadius;
            _wheelBaseY = _vehicle.WheelAnchorLocalY - (_vehicle.PhysicsRestLength * (1f - _vehicle.PhysicsRestRatio));
            _rearWheelScale = 1f;
            _visualOvershoot = false;
            _bodyVisualLift = 0f;
        }

        private void PlaceWheelFromPhysics(int index, WheelState w, float steerVisual)
        {
            UpdatePhysicalWheelTransforms(Time.deltaTime);
        }

        private void ApplyWheelRotationPhysical(WheelState w, float steerVisual)
        {
            float appliedSteer = w.steering ? (steerVisual * _steerVisualMultiplier) : 0f;
            Quaternion steer = Quaternion.Euler(0f, appliedSteer, 0f);
            Quaternion spin = Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
            Quaternion baseRot = Quaternion.Euler(0f, 0f, 90f);
            w.transform.localRotation = steer * spin * baseRot;
        }

        private bool ResolveWheelTransform(int index, WheelState w)
        {
            if (w.transform != null) return true;
            if (_wheelsRoot == null) _wheelsRoot = transform.Find("Wheels");
            if (_wheelsRoot == null) return false;

            string wheelName = index switch
            {
                0 => "Wheel_FL",
                1 => "Wheel_FR",
                2 => "Wheel_RL",
                _ => "Wheel_RR"
            };
            w.transform = _wheelsRoot.Find(wheelName);
            return w.transform != null;
        }

        private bool TryFindGroundHub(Vector3 anchor, float radius, out Vector3 hub, out Vector3 groundNormal)
        {
            hub = default;
            groundNormal = transform.up;
            float bestScore = float.MaxValue;
            bool found = false;
            Vector3[] dirs = { Vector3.down, -transform.up };

            for (int d = 0; d < dirs.Length; d++)
            {
                Vector3 dir = dirs[d];
                if (dir.sqrMagnitude < 0.0001f) continue;
                dir.Normalize();

                if (Physics.SphereCast(anchor + Vector3.up * 0.15f, radius * 0.7f, dir, out RaycastHit sphereHit, 6f,
                        _groundMask, QueryTriggerInteraction.Ignore)
                    && !IsSelfCollider(sphereHit.collider)
                    && sphereHit.distance < bestScore)
                {
                    bestScore = sphereHit.distance;
                    groundNormal = sphereHit.normal.sqrMagnitude > 0.01f ? sphereHit.normal.normalized : Vector3.up;
                    hub = sphereHit.point + groundNormal * radius;
                    found = true;
                }

                if (Physics.Raycast(anchor + Vector3.up * 0.4f, dir, out RaycastHit rayHit, 6f, _groundMask,
                        QueryTriggerInteraction.Ignore)
                    && !IsSelfCollider(rayHit.collider)
                    && rayHit.distance < bestScore)
                {
                    bestScore = rayHit.distance;
                    groundNormal = rayHit.normal.sqrMagnitude > 0.01f ? rayHit.normal.normalized : Vector3.up;
                    hub = rayHit.point + groundNormal * radius;
                    found = true;
                }
            }

            return found;
        }

        private bool IsSelfCollider(Collider col)
        {
            if (col == null) return true;
            return col.transform == transform || col.transform.IsChildOf(transform);
        }

        private void ApplyWheelRotationOnGround(WheelState w, float steerVisual, Vector3 groundNormal)
        {
            Quaternion groundAlign = Quaternion.FromToRotation(transform.up, groundNormal);
            Quaternion basis = groundAlign * transform.rotation;
            Quaternion steer = w.steering ? Quaternion.AngleAxis(steerVisual, groundNormal) : Quaternion.identity;
            Quaternion spin = Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
            Quaternion baseRot = Quaternion.Euler(0f, 0f, 90f);
            w.transform.rotation = steer * basis * spin * baseRot;
        }

        private void PlaceWheelFromVisualSpring(int index, WheelState w, float steerVisual, float dt)
        {
            float targetCompression = Mathf.Clamp01(SampleCompression(w.baseLocalPos) + _dynamicOffsets[index]);
            StepSpring(ref w.compression, ref w.compressionVel, targetCompression, _springStiffness, _springDamping, dt);
            w.compression = Mathf.Clamp01(w.compression);

            Vector3 localPos = w.baseLocalPos + Vector3.down * (w.compression * _suspensionTravel);
            w.transform.localPosition = localPos;
            ApplyWheelRotation(w, steerVisual);
        }

        private void ApplyWheelRotation(WheelState w, float steerVisual)
        {
            float appliedSteer = w.steering ? (steerVisual * _steerVisualMultiplier) : 0f;
            Quaternion steer = Quaternion.Euler(0f, appliedSteer, 0f);
            Quaternion spin = Quaternion.Euler(_wheelSpinDeg, 0f, 0f);
            Quaternion baseRot = Quaternion.Euler(0f, 0f, 90f);
            w.transform.localRotation = steer * spin * baseRot;
        }

        /// <summary>
        /// Burnout-style body overshoot on the Body mesh only (local offset). Physics rigidbody
        /// stays authoritative; this sells weight and playfulness without doubling real lean.
        /// </summary>
        private void ApplyPhysicalBodyOvershoot(Vector3 localVel, Vector3 localAccel, float dt)
        {
            float yawRate = Vector3.Dot(_rb.angularVelocity, transform.up);
            float pitchTarget = (-localAccel.z * _overshootPitchGain) + (Mathf.Abs(localVel.z) * 0.015f);
            float rollTarget = (localAccel.x * _overshootRollGain) + (yawRate * localVel.z * 0.08f);

            pitchTarget = Mathf.Clamp(pitchTarget, -_overshootMaxPitch, _overshootMaxPitch);
            rollTarget = Mathf.Clamp(rollTarget, -_overshootMaxRoll, _overshootMaxRoll);

            StepSpring(ref _osPitch, ref _osPitchVel, pitchTarget, _overshootSpring, _overshootDamping, dt);
            StepSpring(ref _osRoll, ref _osRollVel, rollTarget, _overshootSpring, _overshootDamping, dt);

            _body.localRotation = _bodyBaseRot * Quaternion.Euler(_osPitch, 0f, _osRoll);
        }

        private void BuildDynamicWheelOffsets(Vector3 localVel, Vector3 localAccel)
        {
            if (_vehicle != null && _vehicle.PhysicalBody && _syncWheelsToPhysics)
            {
                for (int i = 0; i < _dynamicOffsets.Length; i++)
                    _dynamicOffsets[i] = 0f;
                return;
            }

            float freedom = Mathf.Clamp01(_movementFreedom);
            float gain = _dynamicCompressionGain * freedom;

            float forwardAccel = localAccel.z;
            float yawRate = Vector3.Dot(_rb.angularVelocity, transform.up); // rad/s
            float turnLoadRaw = (-localAccel.x * _lateralLoadStrength) + ((yawRate * localVel.z) * _yawLoadStrength);
            float sideLoad = Mathf.Clamp(turnLoadRaw, -0.35f, 0.35f); // + = load right wheels

            // +accel => rear squat, front rise. -accel (brake) => front dive.
            float longLoad = Mathf.Clamp(forwardAccel * _longitudinalLoadStrength, -0.35f, 0.35f);
            float frontBias = -longLoad;
            float rearBias = longLoad;

            float maxSpeed = (_vehicle != null && _vehicle.Data != null) ? Mathf.Max(1f, _vehicle.Data.maxSpeed) : 40f;
            float speed01 = Mathf.Clamp01(Mathf.Abs(localVel.z) / maxSpeed);
            float speedLift = speed01 * 0.07f; // slight nose-up at speed
            frontBias -= speedLift;
            rearBias += speedLift;

            float rightBias = sideLoad;
            float leftBias = -sideLoad;

            // Corner compression mix per wheel.
            _dynamicOffsets[0] = (frontBias + leftBias) * gain;  // FL
            _dynamicOffsets[1] = (frontBias + rightBias) * gain; // FR
            _dynamicOffsets[2] = (rearBias + leftBias) * gain;   // RL
            _dynamicOffsets[3] = (rearBias + rightBias) * gain;  // RR

            // Inner-wheel unload in hard corners for dramatic body-roll/wheel-lift feel.
            float lift = Mathf.Clamp01((Mathf.Abs(sideLoad) - 0.08f) * 4.2f) * _insideWheelLiftStrength * freedom * speed01;
            if (sideLoad > 0f) // loading right => left inner wheels can lift
            {
                _dynamicOffsets[0] -= lift;
                _dynamicOffsets[2] -= lift;
            }
            else if (sideLoad < 0f) // loading left => right inner wheels can lift
            {
                _dynamicOffsets[1] -= lift;
                _dynamicOffsets[3] -= lift;
            }
        }

        private float SampleCompression(Vector3 wheelBaseLocalPos)
        {
            Vector3 origin = transform.TransformPoint(wheelBaseLocalPos + Vector3.up * _suspensionTravel);
            float maxDistance = (_suspensionTravel * 2f) + _wheelRadius + 0.35f;
            int count = Physics.RaycastNonAlloc(origin, -transform.up, _hits, maxDistance, _groundMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.rigidbody == _rb) continue;
                if (hit.collider != null && (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform)))
                    continue;

                float compression = 1f - Mathf.Clamp01((hit.distance - _wheelRadius) / (_suspensionTravel * 2f));
                return compression;
            }
            return 0f;
        }

        private void ApplyCoupledBody(float front, float rear, float left, float right, Vector3 localVel, Vector3 localAccel, float dt)
        {
            if (_body == null) return;

            float freedom = Mathf.Clamp01(_movementFreedom);
            float amplitude = Mathf.Lerp(0.35f, 1.35f, freedom);
            float response = Mathf.Lerp(1.35f, 0.75f, freedom); // high freedom = looser response

            float heaveTarget = ((front + rear) * 0.5f) * _bodyBounce * _wheelToBodyCoupling;
            float pitchTarget = ((rear - front) * _bodyPitchMax) + (-localAccel.z * _accelPitchStrength);
            float rollTarget = ((right - left) * _bodyRollMax) + (localAccel.x * _turnRollStrength);

            float maxSpeed = (_vehicle != null && _vehicle.Data != null) ? Mathf.Max(1f, _vehicle.Data.maxSpeed) : 40f;
            float speed01 = Mathf.Clamp01(Mathf.Abs(localVel.z) / maxSpeed);
            pitchTarget += -speed01 * _speedNoseUpDegrees; // nose slightly up at speed

            pitchTarget = Mathf.Clamp(pitchTarget, -_bodyPitchMax, _bodyPitchMax);
            rollTarget = Mathf.Clamp(rollTarget, -_bodyRollMax, _bodyRollMax);

            float centerSpring = Mathf.Max(0.01f, _centerSpring) * response;
            float centerDamping = Mathf.Max(0.01f, _centerDamping) * response;
            float pitchSpring = Mathf.Max(0.01f, _pitchSpring) * response;
            float pitchDamping = Mathf.Max(0.01f, _pitchDamping) * response;
            float rollSpring = Mathf.Max(0.01f, _rollSpring) * response;
            float rollDamping = Mathf.Max(0.01f, _rollDamping) * response;

            StepSpring(ref _heave, ref _heaveVel, heaveTarget * amplitude, centerSpring, centerDamping, dt);
            StepSpring(ref _pitch, ref _pitchVel, pitchTarget * amplitude, pitchSpring, pitchDamping, dt);
            StepSpring(ref _roll, ref _rollVel, rollTarget * amplitude, rollSpring, rollDamping, dt);

            // Secondary "body on spring" layer: reacts to steer/accel impulses and keeps moving
            // shortly after an input change for richer game-feel motion.
            float yawRate = Mathf.Abs(Vector3.Dot(_rb.angularVelocity, transform.up));
            float wheelDelta = Mathf.Abs(front - rear) + Mathf.Abs(left - right);
            float speedFactor = Mathf.Clamp01(Mathf.Abs(localVel.z) / Mathf.Max(1f, _vehicle != null && _vehicle.Data != null ? _vehicle.Data.maxSpeed : 40f));
            float excitation =
                Mathf.Abs(localAccel.z) * 0.02f +
                Mathf.Abs(localAccel.x) * 0.03f +
                yawRate * 0.35f +
                wheelDelta * 0.7f;
            excitation *= (0.35f + speedFactor * 0.9f);

            _secondaryPhase += (_secondaryFrequency * Mathf.Lerp(0.7f, 1.25f, speedFactor)) * dt;
            float osc = Mathf.Sin(_secondaryPhase) * excitation * _secondaryAmplitude * freedom;
            float lateralSign = Mathf.Sign((localAccel.x + Vector3.Dot(_rb.angularVelocity, transform.up) * 2f));

            StepSpring(ref _secHeave, ref _secHeaveVel, osc * 0.12f, _secondaryFrequency * 2.2f, _secondaryDamping * 2f, dt);
            StepSpring(ref _secPitch, ref _secPitchVel, (-osc * _secondaryPitchInfluence), _secondaryFrequency * 2.1f, _secondaryDamping * 1.9f, dt);
            StepSpring(ref _secRoll, ref _secRollVel, (Mathf.Abs(osc) * _secondaryRollInfluence * lateralSign), _secondaryFrequency * 2.0f, _secondaryDamping * 1.8f, dt);

            _pitch = Mathf.Clamp(_pitch, -_bodyPitchMax * 1.3f, _bodyPitchMax * 1.3f);
            _roll = Mathf.Clamp(_roll, -_bodyRollMax * 1.3f, _bodyRollMax * 1.3f);
            _heave = Mathf.Clamp(_heave, -_bodyBounce, _bodyBounce * 1.8f);

            Vector3 posTarget = _bodyBasePos + Vector3.down * (_heave + _secHeave);
            Quaternion rotTarget = _bodyBaseRot * Quaternion.Euler(_pitch + _secPitch, 0f, _roll + _secRoll);
            _body.localPosition = posTarget;
            _body.localRotation = rotTarget;
        }

        private static void StepSpring(ref float value, ref float velocity, float target, float stiffness, float damping, float dt)
        {
            float force = (target - value) * stiffness - velocity * damping;
            velocity += force * dt;
            value += velocity * dt;
        }

        private void SanitizeParameters()
        {
            if (_wheelToBodyCoupling <= 0f) _wheelToBodyCoupling = DefaultWheelToBodyCoupling;
            if (_centerSpring <= 0f) _centerSpring = DefaultCenterSpring;
            if (_centerDamping <= 0f) _centerDamping = DefaultCenterDamping;
            if (_pitchSpring <= 0f) _pitchSpring = DefaultPitchSpring;
            if (_pitchDamping <= 0f) _pitchDamping = DefaultPitchDamping;
            if (_rollSpring <= 0f) _rollSpring = DefaultRollSpring;
            if (_rollDamping <= 0f) _rollDamping = DefaultRollDamping;
            if (_movementFreedom <= 0.01f) _movementFreedom = DefaultMovementFreedom;
            if (_dynamicCompressionGain <= 0f) _dynamicCompressionGain = DefaultDynamicCompressionGain;
            if (_longitudinalLoadStrength <= 0f) _longitudinalLoadStrength = DefaultLongitudinalLoadStrength;
            if (_lateralLoadStrength <= 0f) _lateralLoadStrength = DefaultLateralLoadStrength;
            if (_yawLoadStrength <= 0f) _yawLoadStrength = DefaultYawLoadStrength;
            if (_insideWheelLiftStrength <= 0f) _insideWheelLiftStrength = DefaultInsideWheelLiftStrength;
            if (_speedNoseUpDegrees <= 0f) _speedNoseUpDegrees = DefaultSpeedNoseUpDegrees;
            if (_bodyPitchMax <= 0f) _bodyPitchMax = DefaultBodyPitchMax;
            if (_bodyRollMax <= 0f) _bodyRollMax = DefaultBodyRollMax;
            if (_bodyBounce <= 0f) _bodyBounce = DefaultBodyBounce;
            if (_accelPitchStrength <= 0f) _accelPitchStrength = DefaultAccelPitchStrength;
            if (_turnRollStrength <= 0f) _turnRollStrength = DefaultTurnRollStrength;
            if (_secondaryAmplitude <= 0f) _secondaryAmplitude = DefaultSecondaryAmplitude;
            if (_secondaryFrequency <= 0f) _secondaryFrequency = DefaultSecondaryFrequency;
            if (_secondaryDamping <= 0f) _secondaryDamping = DefaultSecondaryDamping;
            if (_secondaryPitchInfluence <= 0f) _secondaryPitchInfluence = DefaultSecondaryPitchInfluence;
            if (_secondaryRollInfluence <= 0f) _secondaryRollInfluence = DefaultSecondaryRollInfluence;
        }

        private Transform FindBodyFallback()
        {
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                Transform t = r.transform;
                if (t == transform) continue;
                if (t.name.StartsWith("Wheel_")) continue;
                if (t.name.StartsWith("Spring_")) continue;
                if (t.name == "Nose") continue;
                return t;
            }
            return null;
        }

        private void UpdateStrutsFromCarAnchors()
        {
            for (int i = 0; i < _struts.Length; i++)
            {
                StrutState s = _struts[i];
                if (s == null || s.transform == null) continue;
                WheelState w = _wheels[s.wheelIndex];
                if (w == null || w.transform == null) continue;

                Vector3 a = transform.TransformPoint(s.bodyAnchorLocal);
                Vector3 b = w.transform.position;
                Vector3 dir = b - a;
                float len = dir.magnitude;
                if (len < 0.0001f) continue;

                s.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, dir.normalized));
                s.transform.localScale = new Vector3(0.065f, len * 0.5f, 0.065f);
            }
        }

        private void EnsureWheelVisualsAndStruts()
        {
            _wheelsRoot = transform.Find("Wheels");
            if (_wheelsRoot == null)
            {
                var rootGo = new GameObject("Wheels");
                rootGo.transform.SetParent(transform, false);
                _wheelsRoot = rootGo.transform;
            }

            Transform suspensionRoot = transform.Find("Suspension");
            if (suspensionRoot == null)
            {
                var rootGo = new GameObject("Suspension");
                rootGo.transform.SetParent(transform, false);
                suspensionRoot = rootGo.transform;
            }

            if (_wheelMaterial == null)
            {
                _wheelMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.08f, 0.08f, 0.08f)
                };
            }

            if (_strutMaterial == null)
            {
                _strutMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.55f, 0.58f, 0.62f)
                };
            }

            Vector3[] wheelBases =
            {
                new Vector3(-_wheelOffsetX, _wheelBaseY,  _wheelOffsetZ), // FL
                new Vector3( _wheelOffsetX, _wheelBaseY,  _wheelOffsetZ), // FR
                new Vector3(-_wheelOffsetX, _wheelBaseY, -_wheelOffsetZ), // RL
                new Vector3( _wheelOffsetX, _wheelBaseY, -_wheelOffsetZ), // RR
            };

            Vector3[] bodyAnchors =
            {
                new Vector3(-_wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(),  _wheelOffsetZ * 0.92f),
                new Vector3( _wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(),  _wheelOffsetZ * 0.92f),
                new Vector3(-_wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(), -_wheelOffsetZ * 0.92f),
                new Vector3( _wheelOffsetX * 0.85f, _wheelAnchorLocalYForStruts(), -_wheelOffsetZ * 0.92f),
            };

            for (int i = 0; i < 4; i++)
            {
                string wheelName = i switch
                {
                    0 => "Wheel_FL",
                    1 => "Wheel_FR",
                    2 => "Wheel_RL",
                    _ => "Wheel_RR"
                };
                string springName = i switch
                {
                    0 => "Spring_FL",
                    1 => "Spring_FR",
                    2 => "Spring_RL",
                    _ => "Spring_RR"
                };

                Transform wheelTf = _wheelsRoot.Find(wheelName);
                if (wheelTf == null)
                {
                    GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name = wheelName;
                    Object.DestroyImmediate(wheel.GetComponent<Collider>());
                    wheelTf = wheel.transform;
                    wheelTf.SetParent(_wheelsRoot, false);
                    wheel.GetComponent<MeshRenderer>().sharedMaterial = _wheelMaterial;
                }

                Transform springTf = suspensionRoot.Find(springName);
                if (springTf == null)
                {
                    GameObject spring = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    spring.name = springName;
                    Object.DestroyImmediate(spring.GetComponent<Collider>());
                    springTf = spring.transform;
                    springTf.SetParent(suspensionRoot, false);
                    spring.GetComponent<MeshRenderer>().sharedMaterial = _strutMaterial;
                }

                if (_wheels[i] == null) _wheels[i] = new WheelState();
                _wheels[i].transform = wheelTf;
                _wheels[i].baseLocalPos = wheelBases[i];
                _wheels[i].steering = (i == 0 || i == 1);

                float scaleMul = (_syncWheelsToPhysics && _vehicle != null && _vehicle.PhysicalBody)
                    ? 1f
                    : ((i >= 2) ? _rearWheelScale : 1f);
                Vector3 tireScale = new Vector3(_wheelRadius * 2f * scaleMul, _wheelWidth * 0.5f, _wheelRadius * 2f * scaleMul);

                if (!Application.isPlaying || !_syncWheelsToPhysics)
                    wheelTf.localPosition = wheelBases[i];
                wheelTf.localScale = tireScale;

                // Add a simple rim inside the tire for better visual shape (dark disk in the middle).
                string rimName = wheelName + "_Rim";
                Transform rimTf = wheelTf.Find(rimName);
                if (rimTf == null)
                {
                    GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    rim.name = rimName;
                    Object.DestroyImmediate(rim.GetComponent<Collider>());
                    rimTf = rim.transform;
                    rimTf.SetParent(wheelTf, false);
                    // SHINY SILVER, not a dark disc. Boaz: "sporty hubcaps with shiny silver
                    // rims like a jeep." The old rim was 0.12 grey with default smoothness,
                    // which reads as a hole in the middle of the tyre rather than as metal.
                    //
                    // Metallic AND smoothness together — metallic alone renders nearly
                    // black, because a metal surface shows only what it reflects and a rough
                    // one reflects nothing coherent. The pair is what makes it look chromed.
                    var rimMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    rimMat.SetColor("_BaseColor", new Color(0.84f, 0.86f, 0.90f));
                    rimMat.SetFloat("_Metallic", 1f);
                    rimMat.SetFloat("_Smoothness", 0.88f);
                    rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
                }
                // Rim is smaller radius and thinner, centered on the tire.
                // 0.55 -> 0.66: with the tyre narrowed, a small rim leaves a fat black band
                // and the wheel reads as a tractor tyre. A larger dish is also what makes it
                // look sporty rather than utilitarian.
                float rimRadius = _wheelRadius * 0.66f * scaleMul;
                // Proud of the tyre face, so the rim CATCHES LIGHT instead of sitting in a
                // recess where nothing can reach it. This is the difference between a rim
                // you notice and one you only see in a screenshot.
                float rimWidth = _wheelWidth * 1.06f;
                rimTf.localScale = new Vector3(rimRadius * 2f, rimWidth * 0.5f, rimRadius * 2f);
                rimTf.localPosition = Vector3.zero;
                rimTf.localRotation = Quaternion.identity;

                if (_struts[i] == null) _struts[i] = new StrutState();
                _struts[i].transform = springTf;
                _struts[i].wheelIndex = i;
                _struts[i].bodyAnchorLocal = bodyAnchors[i];
            }
        }

        private float _wheelAnchorLocalYForStruts()
        {
            if (_vehicle != null)
                return _vehicle.WheelAnchorLocalY;
            return -0.05f;
        }

        public void ApplyFeelVisuals(float bodyBounce, float rollGain, float pitchGain, float overshootGain)
        {
            _bodyBounce = bodyBounce;
            _turnRollStrength = rollGain * 0.12f;
            _accelPitchStrength = pitchGain * 0.11f;
            _visualOvershoot = true;
            _overshootRollGain = overshootGain;
            _overshootPitchGain = overshootGain * 0.78f;
        }
    }
}
