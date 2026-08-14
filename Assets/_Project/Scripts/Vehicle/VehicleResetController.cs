using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.Track;
using RacingProject.Utility;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Returns the car to the last safe spawn after a flip, fall, or manual reset (R).
    /// Prototype safety net so handling tests are not blocked by physics mishaps.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(-50)]
    public class VehicleResetController : MonoBehaviour
    {
        [SerializeField] private float _minWorldY = -5f;
        [SerializeField] private float _fallGraceSeconds = 3f;
        [SerializeField] private float _upsideDownDot = 0.35f;
        [SerializeField] private float _flipResetDelay = 0.75f;
        [SerializeField] private float _resetCooldown = 0.5f;
        [Tooltip("Player: snap to the road spawn at Start. Bots MUST keep their grid slot — " +
                 "with this on, all 13 cars teleport onto the same start point and pile up.")]
        [SerializeField] private bool _autoPlaceAtStart = true;

        private Rigidbody _rb;
        private VehicleController _vehicle;
        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private float _upsideDownTimer;
        private float _lastResetTime;
        private float _fallCheckAfter;

        private bool _isPlayer;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _vehicle = GetComponent<VehicleController>();
            _isPlayer = name == "PlayerCar";
        }

        private void Start()
        {
            CacheTrackFallLimit();

            if (!_autoPlaceAtStart)
            {
                // Grid car: its spawn is wherever the grid builder parked it.
                CacheSpawn(transform.position, transform.rotation);
                _fallCheckAfter = Time.time + _fallGraceSeconds;
                return;
            }

            if (TryRaycastRoadSpawn(out Vector3 pos, out Quaternion rot))
                PlaceAtSpawn(pos, rot);
            else if (TryGetTrackStart(out Vector3 gatePos, out Quaternion gateRot))
                PlaceAtStart(gatePos, gateRot);
            else
            {
                var legacy = GameObject.Find("01_Start_Straight");
                if (legacy != null)
                    PlaceAtStart(SpawnAboveSurface(legacy.transform.position, legacy.transform.up), legacy.transform.rotation);
                else
                    CacheSpawn(transform.position, transform.rotation);
            }

            _fallCheckAfter = Time.time + _fallGraceSeconds;
        }

        private void OnEnable()
        {
            var checkpoints = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None);
            foreach (var cp in checkpoints)
                cp.Passed += OnCheckpointPassed;
        }

        private void OnDisable()
        {
            var checkpoints = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None);
            foreach (var cp in checkpoints)
                cp.Passed -= OnCheckpointPassed;
        }

        private void OnCheckpointPassed(Checkpoint cp, Collider other)
        {
            if (other == null || other.transform.root != transform.root) return;
            CacheSpawn(SpawnAboveSurface(cp.transform.position, cp.transform.up), cp.transform.rotation);
        }

        // Forest checkpoints sit 1.5 m above the road mesh (see ForestSkillCircuitBuilder).
        private const float CheckpointGateHeightAboveRoad = 1.5f;

        private Vector3 SpawnAboveSurface(Vector3 gateWorldPoint, Vector3 up)
        {
            Vector3 normal = up.sqrMagnitude > 0.0001f ? up.normalized : Vector3.up;
            float originHeight = _vehicle != null ? _vehicle.GroundedOriginHeightAboveContact + 0.02f : 1.35f;
            Vector3 roadPoint = gateWorldPoint - normal * CheckpointGateHeightAboveRoad;
            return roadPoint + normal * originHeight;
        }

        private static bool TryGetTrackStart(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;

            var finish = GameObject.Find("Checkpoint_0_Finish");
            if (finish != null)
            {
                position = finish.transform.position;
                rotation = finish.transform.rotation;
                return true;
            }

            var forest = GameObject.Find("Checkpoints_ForestSkill");
            if (forest != null && forest.transform.childCount > 0)
            {
                var cp = forest.transform.GetChild(0);
                position = cp.position;
                rotation = cp.rotation;
                return true;
            }

            var checkpoints = GameObject.Find("Checkpoints");
            if (checkpoints != null && checkpoints.transform.childCount > 0)
            {
                var cp = checkpoints.transform.GetChild(0);
                position = cp.position;
                rotation = cp.rotation;
                return true;
            }

            return false;
        }

        private void PlaceAtStart(Vector3 gateWorldPoint, Quaternion gateRotation)
        {
            PlaceAtSpawn(SpawnAboveSurface(gateWorldPoint, gateRotation * Vector3.up),
                Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(gateRotation * Vector3.forward, Vector3.up).normalized,
                    Vector3.up));
        }

        private void PlaceAtSpawn(Vector3 pos, Quaternion rot)
        {
            transform.SetPositionAndRotation(pos, rot);
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _vehicle?.SnapToGround();
            CacheSpawn(transform.position, rot);
            _fallCheckAfter = Time.time + _fallGraceSeconds;
        }

        private void CacheTrackFallLimit()
        {
            // Use the ground's RENDERED bounds, not its transform: the meadow mesh bakes
            // its height into vertices (transform stays at ~0) while the road dips ~9m in
            // valleys — the transform-based limit teleported cars home mid-race ("fell
            // off track" firing in the first valley).
            var ground = GameObject.Find("DriftGround");
            if (ground == null) return;
            var r = ground.GetComponent<Renderer>();
            _minWorldY = (r != null ? r.bounds.min.y : ground.transform.position.y) - 4f;
        }

        // Rescue lands slightly AHEAD of where control was lost — past the hazard that
        // caused the reset (jump lip, obstacle), never behind it, never inside it.
        private const float RescueAdvanceMeters = 8f;

        /// <summary>Nearest racing-line waypoint to the car's current position, advanced
        /// ~8m forward along the track and snapped to the real road surface — "put me
        /// back where I lost it, just past the trouble", not back at the start.</summary>
        private bool TryNearestOnTrack(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            var path = FindFirstObjectByType<TrackPathWaypoints>();
            if (path == null || path.Count < 2) return false;

            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < path.Count; i++)
            {
                float d = (path.GetCenter(i) - transform.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }

            // Walk forward along the loop until we've advanced past the hazard.
            float advanced = 0f;
            while (advanced < RescueAdvanceMeters)
            {
                int next = (best + 1) % path.Count;
                advanced += Vector3.Distance(path.GetCenter(best), path.GetCenter(next));
                best = next;
            }

            Vector3 a = path.GetCenter(best);
            Vector3 b = path.GetCenter((best + 1) % path.Count);
            Vector3 fwd = Vector3.ProjectOnPlane(b - a, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;

            float originHeight = _vehicle != null
                ? _vehicle.GroundedOriginHeightAboveContact + 0.05f
                : 1.35f;

            // Waypoint centres are baked centreline data, not the rendered road — on
            // slopes/bridges they can float above or below the mesh, and dropping the
            // car from the wrong height is the reset "jolt". Raycast the actual surface.
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            int mask = trackLayer >= 0 ? (1 << trackLayer) : ~0;
            if (Physics.Raycast(a + Vector3.up * 12f, Vector3.down, out RaycastHit hit, 60f, mask,
                    QueryTriggerInteraction.Ignore))
                position = hit.point + hit.normal * originHeight;
            else
                position = a + Vector3.up * originHeight;

            rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            return true;
        }

        private bool TryRaycastRoadSpawn(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;

            var finish = GameObject.Find("Checkpoint_0_Finish");
            if (finish == null) return false;

            Vector3 flatFwd = Vector3.ProjectOnPlane(finish.transform.forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
            rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);

            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            int mask = trackLayer >= 0 ? (1 << trackLayer) : ~0;
            Vector3 probe = finish.transform.position;

            if (!Physics.Raycast(probe + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 40f, mask,
                    QueryTriggerInteraction.Ignore))
                return false;

            var profile = hit.collider.GetComponent<TrackSurfaceProfile>();
            if (profile != null && profile.Kind != TrackSurfaceProfile.SurfaceKind.Asphalt)
            {
                if (!Physics.Raycast(probe + Vector3.up * 8f, Vector3.down, out hit, 40f, mask,
                        QueryTriggerInteraction.Ignore))
                    return false;
            }

            float originHeight = _vehicle != null
                ? _vehicle.GroundedOriginHeightAboveContact + 0.05f
                : 1.35f;
            position = hit.point + hit.normal * originHeight;
            return true;
        }

        public void CacheSpawn(Vector3 position, Quaternion rotation)
        {
            _spawnPos = position;
            _spawnRot = rotation;
        }

        private void Update()
        {
            // R affects ONLY the player. Every car carries this component, so without
            // the gate a single R press "reset" the whole grid to the start (Boaz bug).
            var keyboard = Keyboard.current;
            if (_isPlayer && keyboard != null && keyboard.rKey.wasPressedThisFrame)
                ResetVehicle("manual (R)");

            if (transform.up.y < _upsideDownDot)
            {
                _upsideDownTimer += Time.deltaTime;
                if (_upsideDownTimer >= _flipResetDelay)
                    ResetVehicle("upside down");
            }
            else
            {
                _upsideDownTimer = 0f;
            }

            if (Time.time >= _fallCheckAfter && transform.position.y < _minWorldY)
                ResetVehicle("fell off track");
        }

        public void ResetVehicle(string reason = "reset")
        {
            if (Time.time - _lastResetTime < _resetCooldown) return;
            _lastResetTime = Time.time;
            _upsideDownTimer = 0f;

            // Resume from HERE, not from the start line: place the car on the nearest
            // point of the racing line to where control was lost. The start-line spawn
            // is only the last-ditch fallback.
            string branch;
            Vector3 from = transform.position;
            if (TryNearestOnTrack(out Vector3 nearPos, out Quaternion nearRot))
            {
                branch = "nearest-waypoint";
                PlaceAtSpawn(nearPos, nearRot);
            }
            else if (TryRaycastRoadSpawn(out Vector3 pos, out Quaternion rot))
            {
                branch = "road-raycast";
                PlaceAtSpawn(pos, rot);
            }
            else
            {
                branch = "spawn-fallback";
                Vector3 flatFwd = Vector3.ProjectOnPlane(_spawnRot * Vector3.forward, Vector3.up);
                if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
                transform.SetPositionAndRotation(_spawnPos, Quaternion.LookRotation(flatFwd.normalized, Vector3.up));
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _vehicle?.SnapToGround();
                _fallCheckAfter = Time.time + _fallGraceSeconds;
            }

            // Seat the chase camera instantly behind the rescued car — letting the
            // lag-follow chase the teleport across the map is the visible "jolt".
            if (_isPlayer)
            {
                var cam = Camera.main != null
                    ? Camera.main.GetComponent<RacingProject.CameraRig.ChaseCamera>() : null;
                if (cam != null && cam.enabled) cam.SnapBehind();
            }

            // forensic line: which rescue path ran, from where, to where — plus the
            // physics state that distinguishes "seated" / "falling" / "frozen in air"
            GameLogger.Log($"Vehicle reset: {reason} via {branch} from {from:F1} to {transform.position:F1} " +
                           $"kinematic={_rb.isKinematic} sleeping={_rb.IsSleeping()} grounded={( _vehicle != null ? _vehicle.GroundedWheelCount : -1)}",
                           Tag.VEHICLE);
        }
    }
}
