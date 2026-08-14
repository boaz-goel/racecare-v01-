using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.Track;

namespace RacingProject.CameraRig
{
    /// <summary>
    /// Pre-race broadcast intro: three ~3s camera cuts around the grid — front three-quarter,
    /// side dolly along the livery, then a rising crane shot from behind toward the gantry —
    /// before handing the camera back to the chase rig and letting the start lights run.
    /// Any tap / click / key skips straight to the race. Self-destructs when done.
    /// </summary>
    public class RaceIntroCinematic : MonoBehaviour
    {
        /// <summary>True while the intro owns the camera — the countdown HUD waits on this.</summary>
        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active = false;

        private const float ShotSeconds = 3f;
        // Opening AERIAL CRUISE: start high above the world (whole circuit + giant
        // scenery in frame), descend slowly and sweep directly OVER the grid.
        private const float AerialSeconds = 5f;

        private struct Shot
        {
            public Vector3 FromLocal, ToLocal, LookLocal;
            public float Fov;

            public Shot(Vector3 from, Vector3 to, Vector3 look, float fov)
            {
                FromLocal = from;
                ToLocal = to;
                LookLocal = look;
                Fov = fov;
            }
        }

        private static readonly Shot[] Shots =
        {
            // 1 — front three-quarter, slow push-in on the nose.
            new Shot(new Vector3(-5.5f, 1.1f, 7.5f), new Vector3(-2.6f, 0.9f, 6.6f),
                new Vector3(0f, 0.6f, 1.4f), 38f),
            // 2 — tight side dolly along the stripe and wheels.
            new Shot(new Vector3(4.6f, 0.85f, -2.2f), new Vector3(4.6f, 0.8f, 2.4f),
                new Vector3(0f, 0.5f, 0f), 34f),
            // 3 — rising crane from behind, framing car + start gantry.
            new Shot(new Vector3(0f, 2f, -7.5f), new Vector3(0f, 5.2f, -12.5f),
                new Vector3(0f, 1f, 5f), 46f),
        };

        private Camera _cam;
        private ChaseCamera _chase;
        private Transform _car;
        private Transform _heli;
        private float _baseFov;
        private float _t;
        private int _totalShots;
        private Vector3 _trackCentre;
        private float _trackRadius;

        // NOTE (2026-08-03): Awake used to call Finish() outright — which set Active=false
        // and Destroy()'d this object before Start ran, so the intro NEVER played. That,
        // plus Active never being set true, silently killed the whole broadcast opener
        // (aerial flyover + camera cuts). Same "disabled with a one-liner" pattern as the
        // muted engine and the switched-off font. Restored below.

        private void Start()
        {
            var carGo = GameObject.Find("PlayerCar");
            _car = carGo != null ? carGo.transform : null;
            _cam = Camera.main;
            if (_car == null || _cam == null)
            {
                Finish();
                return;
            }

            _baseFov = _cam.fieldOfView;
            _chase = _cam.GetComponent<ChaseCamera>();
            if (_chase != null) _chase.enabled = false;

            MeasureTrack();

            // Broadcast opener: aerial cruise first, then the LIVE helicopter's POV.
            var heliGo = GameObject.Find("BroadcastHeli");
            _heli = heliGo != null ? heliGo.transform : null;
            _totalShots = Shots.Length + (_heli != null ? 1 : 0);

            _t = 0f;
            Active = true; // the intro now actually owns the camera; the countdown waits on this
        }

        private void Update()
        {
            if (!Active) return;
            if (_car == null || _cam == null)
            {
                Finish();
                return;
            }

            if (SkipPressed())
            {
                Finish();
                return;
            }

            _t += Time.deltaTime;

            // CUT 0 — the cruise: high above the world, slow descent, finishing in a
            // sweep right over the player's roof. Wide lens: circuit, giant trees, sky.
            if (_t < AerialSeconds)
            {
                float ap = Mathf.SmoothStep(0f, 1f, _t / AerialSeconds);
                Vector3 from = _car.position + new Vector3(-35f, 115f, -70f);
                Vector3 to = _car.position + new Vector3(4f, 26f, 10f); // passes overhead
                Vector3 apos = Vector3.Lerp(from, to, ap);
                _cam.transform.SetPositionAndRotation(apos,
                    Quaternion.LookRotation(_car.position + Vector3.up * 1f - apos, Vector3.up));
                _cam.fieldOfView = Mathf.Lerp(58f, 44f, ap);
                return;
            }

            int index = Mathf.FloorToInt((_t - AerialSeconds) / ShotSeconds);
            if (index >= _totalShots)
            {
                Finish();
                return;
            }

            // Cut 0 — TRACK OVERVIEW (Boaz 2026-08-05).
            //
            // This used to ride the broadcast helicopter: camera hung 2m off its nose,
            // locked onto the car. Because the heli orbits, that line of sight sweeps
            // through whatever stands between it and the grid — so the shot regularly
            // flew straight THROUGH car and scenery meshes. Boaz: "the heli takes shots
            // on cars, sometimes through the mesh — instead use a top view of all the
            // track to see an overview of it."
            //
            // A top-down framing of the whole circuit cannot clip: nothing is between a
            // high camera and the ground, and it does the job an opener should — teach
            // the player the shape of the track they are about to drive.
            if (_heli != null && index == 0)
            {
                float op = Mathf.SmoothStep(0f, 1f, (_t - AerialSeconds) / ShotSeconds);

                // Height is derived from the lap's own size, so it frames a 1.4km club
                // circuit and a 5km monster equally well instead of using a magic number.
                float height = Mathf.Clamp(_trackRadius * 2.4f, 90f, 900f);

                // Drift slightly across the circuit and ease down — a static top-down
                // still reads as a map screenshot; motion makes it a camera.
                Vector3 centre = _trackCentre;
                Vector3 offset = new Vector3(Mathf.Lerp(-_trackRadius * 0.18f, _trackRadius * 0.10f, op),
                                             Mathf.Lerp(height * 1.08f, height * 0.92f, op),
                                             Mathf.Lerp(-_trackRadius * 0.30f, -_trackRadius * 0.12f, op));
                Vector3 pos0 = centre + offset;

                _cam.transform.SetPositionAndRotation(pos0,
                    Quaternion.LookRotation(centre - pos0, Vector3.up));
                _cam.fieldOfView = Mathf.Lerp(52f, 46f, op);
                return;
            }

            int shotIndex = _heli != null ? index - 1 : index;
            var shot = Shots[shotIndex];
            float p = Mathf.SmoothStep(0f, 1f,
                (_t - AerialSeconds - index * ShotSeconds) / ShotSeconds);
            Vector3 pos = _car.TransformPoint(Vector3.Lerp(shot.FromLocal, shot.ToLocal, p));
            Vector3 look = _car.TransformPoint(shot.LookLocal);
            _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
            _cam.fieldOfView = shot.Fov;
        }

        /// <summary>
        /// Centre and radius of the lap, measured from the waypoint path so the overview
        /// shot frames whatever circuit is actually installed. Falls back to the car when
        /// there is no path (the drift-test pad and other builder scenes have none).
        /// </summary>
        private void MeasureTrack()
        {
            _trackCentre = _car != null ? _car.position : Vector3.zero;
            _trackRadius = 120f;

            var path = FindFirstObjectByType<TrackPathWaypoints>();
            if (path == null || path.Count < 3) return;

            var sum = Vector3.zero;
            for (int i = 0; i < path.Count; i++) sum += path.GetCenter(i);
            _trackCentre = sum / path.Count;

            // Farthest waypoint from the centre — the half-span the shot has to contain.
            float maxSq = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                var d = path.GetCenter(i) - _trackCentre;
                d.y = 0f;
                maxSq = Mathf.Max(maxSq, d.sqrMagnitude);
            }
            _trackRadius = Mathf.Max(60f, Mathf.Sqrt(maxSq));
        }

        private static bool SkipPressed()
        {
            bool key = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
            bool mouse = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool touch = Touchscreen.current != null &&
                         Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
            return key || mouse || touch;
        }

        private void Finish()
        {
            Active = false;
            if (_cam != null) _cam.fieldOfView = _baseFov;
            if (_chase != null) _chase.enabled = true;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            // Never leave the scene camera-less or the HUD waiting if we die unexpectedly.
            Active = false;
            if (_chase != null) _chase.enabled = true;
        }
    }
}
