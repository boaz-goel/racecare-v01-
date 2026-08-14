using UnityEngine;

using RacingProject.Vehicle;



namespace RacingProject.CameraRig

{

    /// <summary>

    /// Drone chase camera — tunnel at speed (lower/closer), lag + shake when struggling to follow.

    /// Use <see cref="ChaseCameraCycler"/> for 5 racing presets (V / 1–5).

    /// </summary>

    [RequireComponent(typeof(Camera))]

    public class ChaseCamera : MonoBehaviour

    {

        [SerializeField] private VehicleController _target;

        [SerializeField] private Vector3 _localOffset = new Vector3(0f, 6.3f, -11.0f);

        [SerializeField] private float _followLag = 11f;

        [SerializeField] private float _rotationLag = 10f;

        [SerializeField] private float _shakeSmoothing = 7f;



        private Vector3 _shakeOffset;

        private float _shakeSeed;

        private float _machineTunnelBonus;

        private float _lookAheadScale = 1f;

        private float _tunnelScale = 1f;

        // ── CORNER ROLL (Boaz 2026-08-08) ───────────────────────────────────────────────
        // The feeling in the jump-into-corner clip came partly from the HORIZON TILTING,
        // and that tilt was an accident of the terrain being banked at that one spot — the
        // camera itself never rolls (LookRotation used a fixed Vector3.up everywhere). This
        // makes the tilt a real mechanic: the camera leans INTO every corner, driven by the
        // car's own lateral g, so the "banked at speed" feel happens on the whole lap
        // instead of only where the road happens to slope. Pure feel — the camera moves,
        // nothing about the driving changes.
        private const float RollDegPerG = 4.5f;   // lean per 1 g (was 7 — Boaz: too much)
        private const float MaxRollDeg = 7.0f;     // hard ceiling (was 12)
        private const float RollSmoothing = 6.0f;  // how fast the tilt follows the g
        private float _roll;



        public void SetMachineTunnelBonus(float bonus) => _machineTunnelBonus = bonus;



        public void ApplyPreset(ChaseCameraPreset preset)

        {

            _localOffset = preset.LocalOffset;

            _followLag = preset.FollowLag;

            _rotationLag = preset.RotationLag;

            _lookAheadScale = preset.LookAheadScale;

            _tunnelScale = preset.TunnelScale;

        }



        private void Awake()

        {

            _shakeSeed = Random.value * 1000f;

            if (_localOffset.y < 6f)

                ApplyPreset(ChaseCameraPresets.ElevatedChase);

            // FAR CLIP 4500, NOT THE 1000 DEFAULT (2026-08-10). The generated world now ends
            // in a horizon-silhouette ring at ~1500-1950 m from the lap centre, which puts its
            // far side ~3.1 km from the camera — Unity's default far plane sliced it (and even
            // clipped the terrain's own far corners at 1.2 km). A far plane costs nothing by
            // itself, and the new distance fog has long since dissolved everything back there,
            // so there is no overdraw price to pay for seeing the backdrop.
            var cam = GetComponent<Camera>();
            if (cam != null && cam.farClipPlane < 4500f) cam.farClipPlane = 4500f;

        }

        /// <summary>Instantly seat the camera at its resting chase pose. Called after a
        /// teleport (vehicle reset/rescue) — without this the lag-follow swings the camera
        /// across the world to catch up, which reads as a hard jolt.</summary>
        public void SnapBehind()
        {
            if (_target == null) return;
            Transform t = _target.transform;
            Vector3 offset = _localOffset == Vector3.zero ? SpeedFeel.IdleCameraOffset : _localOffset;
            offset.y *= RacingProject.GameFlow.GameSession.CameraHeightScale;
            offset.z *= RacingProject.GameFlow.GameSession.CameraDistScale;
            transform.position = t.TransformPoint(offset);
            transform.rotation = Quaternion.LookRotation(
                t.position + t.forward * SpeedFeel.IdleLookAhead - transform.position, Vector3.up);
            _shakeOffset = Vector3.zero;
        }



        private void LateUpdate()

        {

            if (_target == null) return;



            Transform t = _target.transform;

            // Absolute speed drives the camera: faster must LOOK faster, whatever this
            // car's ceiling happens to be (SpeedFeel.EvaluateAbsolute01).
            float maxSpeed = SpeedFeel.ReferenceMaxSpeedMs;

            float speed01 = SpeedFeel.Evaluate01(_target.CurrentSpeed, maxSpeed);



            Vector3 offset = _localOffset == Vector3.zero ? SpeedFeel.IdleCameraOffset : _localOffset;

            // player camera-angle setting: height scale + FAR distance scale
            offset.y *= RacingProject.GameFlow.GameSession.CameraHeightScale;
            offset.z *= RacingProject.GameFlow.GameSession.CameraDistScale;

            offset.y -= SpeedFeel.CameraTunnelDrop(speed01) * _tunnelScale;

            // HOLD THE 30 DEGREES. Boaz, 2026-08-13: "fix the angle where the camera drops
            // below the ground... make a play angle that looks from above but still shows
            // the track, 30 degrees from the ground, horizon relatively high on screen."
            //
            // The resting rig is already almost exactly that: offset (0, 6.9, -11.8) is
            // atan(6.9 / 11.8) = 30.3 degrees. What destroys it is the tunnel drop, which
            // takes up to 4.1 m of height away as speed rises while the camera also closes
            // in — so at pace the rig sinks to under 3 m and the view flattens from a
            // top-down read into the side-on angle he is objecting to. It is also why the
            // camera ends up underground: at 2.8 m, any dip or crest puts the road above it.
            //
            // The drop still does its job of tightening the shot; it just may no longer
            // flatten the angle past 30 degrees.
            float backDist = Mathf.Abs(offset.z);
            float minHeightFor30 = backDist * Mathf.Tan(30f * Mathf.Deg2Rad);
            offset.y = Mathf.Max(offset.y, minHeightFor30);

            offset.z += (SpeedFeel.CameraTunnelClose(speed01) + _machineTunnelBonus) * _tunnelScale;



            Vector3 desiredPos = t.TransformPoint(offset);



            Vector3 trail = _target.HorizontalVelocity;

            trail.y = 0f;

            if (trail.sqrMagnitude > 1f)

                desiredPos -= trail.normalized * SpeedFeel.VelocityTrailMeters(speed01);



            desiredPos = EnforceMinDistance(t.position, desiredPos, speed01);
            desiredPos = EnforceMaxDistance(t.position, desiredPos, 30f);
            desiredPos = KeepAboveGround(desiredPos, t.position);



            // DRONE FLOAT (Boaz): trailing delay so the camera feels like a drone chasing,
            // not a rig bolted to the car. Higher CameraFloat = lower catch-up rate = more
            // organic lag. Floored at 0.4 so high-speed readability survives. Feel only.
            float floatK = Mathf.Lerp(1f, 0.4f, RacingProject.GameFlow.GameSession.CameraFloat);
            float follow = _followLag * SpeedFeel.FollowResponsiveness(speed01) * floatK;

            float rot = _rotationLag * SpeedFeel.RotationResponsiveness(speed01) * floatK;

            transform.position = Vector3.Lerp(transform.position, desiredPos, follow * Time.deltaTime);



            Vector3 lookTarget = t.position + t.forward * ComputeLookAheadDistance(speed01, _target);

            Quaternion desiredRot = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);

            // Lean into the corner. Positive LateralGSigned = the car is pushed right (a
            // left-hand corner), and we roll the horizon the same way a motorcycle would
            // drop into it. Smoothed so the tilt eases in and out rather than snapping, and
            // capped so even a hard corner stays readable.
            float targetRoll = Mathf.Clamp(_target.LateralGSigned * RollDegPerG, -MaxRollDeg, MaxRollDeg);
            _roll = Mathf.Lerp(_roll, targetRoll, RollSmoothing * Time.deltaTime);
            desiredRot *= Quaternion.Euler(0f, 0f, _roll);

            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, rot * Time.deltaTime);



            float shakeAmp = SpeedFeel.DroneShakeAmplitude(speed01) * _tunnelScale;

            Vector3 shakeTarget = Vector3.zero;

            if (shakeAmp > 0.0001f && speed01 > 0.12f)

            {

                float freq = SpeedFeel.DroneShakeFrequency(speed01);

                float n = Time.time * freq;

                float x = (Mathf.PerlinNoise(_shakeSeed, n) - 0.5f) * 2f;

                float y = (Mathf.PerlinNoise(_shakeSeed + 41.3f, n * 1.07f) - 0.5f) * 2f;

                float z = (Mathf.PerlinNoise(_shakeSeed + 83f, n * 0.93f) - 0.5f) * 2f;

                shakeTarget = new Vector3(x, y, z * 0.35f) * shakeAmp;

            }



            _shakeOffset = Vector3.Lerp(_shakeOffset, shakeTarget, _shakeSmoothing * Time.deltaTime);

            transform.position += _shakeOffset;

            // THE HIT, unsmoothed. Boaz, 2026-08-13: "like a camera strapped to a bullet
            // ripping through the air." The drone shake above is deliberately smoothed at
            // _shakeSmoothing so cruising feels weighty rather than jittery — and running a
            // punch through that same lerp would remove precisely what makes it a punch.
            // So the transient is added directly, after the smoothing, at a much higher
            // frequency than the cruise shake: a rattle, not a sway.
            float punch = RacingProject.Track.ElectricBus.Punch;
            if (punch > 0.001f)
            {
                float f = Time.time * 47f;
                transform.position += new Vector3(
                    (Mathf.PerlinNoise(_shakeSeed + 7.7f, f) - 0.5f),
                    (Mathf.PerlinNoise(_shakeSeed + 19.1f, f * 1.13f) - 0.5f),
                    0f) * (punch * 0.55f);
                // A touch of roll, because a real camera hit is never purely translational.
                transform.rotation *= Quaternion.Euler(0f, 0f,
                    (Mathf.PerlinNoise(_shakeSeed + 31.5f, f * 0.9f) - 0.5f) * punch * 6f);
            }

        }



        private float ComputeLookAheadDistance(float speed01, VehicleController target)

        {

            float ahead = (SpeedFeel.IdleLookAhead + speed01 * SpeedFeel.SpeedLookAheadBonus) * _lookAheadScale;

            if (target != null)

            {

                float steer01 = Mathf.Clamp01(Mathf.Abs(target.VisualSteerAngle) / Mathf.Max(1f, target.MaxSteerAtSpeed));

                ahead += steer01 * SpeedFeel.CornerLookAheadBonus * _lookAheadScale;

            }

            return ahead;

        }



        /// <summary>
        /// The camera never goes underground. Boaz has watched it sink below the road, and
        /// the reason is geometric rather than a bug in any one line: the rig is placed at a
        /// fixed local offset behind the CAR, so on a crest the car pitches nose-up and
        /// swings the camera down into the hill behind it, and on a descent the road simply
        /// rises past a rig already lowered by the tunnel drop.
        ///
        /// The clamp is a raycast rather than a fixed floor because this track climbs from
        /// y=40 to y=100 — a world-space minimum height would be right on one part of the
        /// lap and wrong on the rest. Two metres of clearance is enough that the road never
        /// crosses the lens even as the surface rolls underneath.
        ///
        /// It only ever RAISES the camera. Anything that lowers it here would fight the
        /// tunnel drop and the shot would pump between the two.
        /// </summary>
        private static Vector3 KeepAboveGround(Vector3 cameraPos, Vector3 carPos)
        {
            const float Clearance = 2.0f;

            // Probe from well above so the ray cannot start inside the terrain it is meant
            // to measure — a ray beginning underground reports nothing and the clamp would
            // silently do the opposite of its job.
            Vector3 from = cameraPos + Vector3.up * 40f;
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 120f,
                                ~0, QueryTriggerInteraction.Ignore))
            {
                float floorY = hit.point.y + Clearance;
                if (cameraPos.y < floorY) cameraPos.y = floorY;
            }
            else
            {
                // Off the edge of the world (a jump, a gap): fall back to the car's own
                // height, which is the only ground reference we can still trust.
                float floorY = carPos.y + Clearance;
                if (cameraPos.y < floorY) cameraPos.y = floorY;
            }
            return cameraPos;
        }

        private static Vector3 EnforceMinDistance(Vector3 carPos, Vector3 cameraPos, float speed01)

        {

            float minHoriz = SpeedFeel.MinHorizontalDistance(speed01);

            Vector3 delta = cameraPos - carPos;

            Vector3 flat = new Vector3(delta.x, 0f, delta.z);

            float horiz = flat.magnitude;

            if (horiz >= minHoriz) return cameraPos;



            Vector3 push = flat.sqrMagnitude > 0.0001f

                ? flat.normalized * minHoriz

                : new Vector3(0f, 0f, -minHoriz);

            return carPos + push + Vector3.up * delta.y;

        }

        /// <summary>Enforce maximum camera distance so vehicle remains visible and readable at all speeds.</summary>
        private static Vector3 EnforceMaxDistance(Vector3 carPos, Vector3 cameraPos, float maxDistance = 30f)

        {

            Vector3 delta = cameraPos - carPos;

            float distance = delta.magnitude;

            if (distance <= maxDistance) return cameraPos;

            return carPos + delta.normalized * maxDistance;

        }

    }

}


