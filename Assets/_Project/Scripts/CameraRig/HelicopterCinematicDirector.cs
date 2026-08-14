using UnityEngine;
using UnityEngine.SceneManagement;
using RacingProject.Track;
using RacingProject.Environment;
using RacingProject.Vehicle;

namespace RacingProject.CameraRig
{
    /// <summary>
    /// HELICOPTER CINEMATICS (COSMETICS §1) — the broadcast chopper stops being a prop:
    ///  · START: right after the green light it dives in low over the grid with a fast
    ///    side-to-side sweep, then climbs away. Player keeps FULL control (no cam cut).
    ///  · MID-RACE: the same flyby returns above the PLAYER halfway through the race.
    ///    Flight legs are quantized to whole music bars (RaceMusicSynth, 140 BPM) and
    ///    each pass starts on a bar boundary — the chopper moves ON the beat.
    ///  · FINISH (top-3 only): ~10s before the projected finish the heli joins the
    ///    chase above the player; the instant the race finishes the camera CUTS to the
    ///    heli view chasing the speeding car — fisheye FOV, banked, over-exaggerated.
    ///    Below P4: no drama, plain slow finish (the sequence is the reward).
    /// The scripted path is a Catmull-Rom spline relative to the player, so every
    /// flyby frames the actual action. Ambient orbit resumes after each sequence.
    /// </summary>
    public class HelicopterCinematicDirector : MonoBehaviour
    {
        /// <summary>True while the finish cut drives Camera.main — other camera modes
        /// (ChaseCamera, HeliPovCameraMode) must yield instead of fighting over it.</summary>
        public static bool CinematicOwnsCamera { get; private set; }

        private enum Phase { Idle, StartFlyby, MidFlyby, FinishJoin, FinishCut }

        private BroadcastHelicopter _heli;
        private VehicleController _player;
        private LapTracker _lap;
        private RacePositionTracker _positions;
        private Camera _cam;
        private ChaseCamera _chase;

        private Phase _phase = Phase.Idle;
        private float _phaseClock;
        private float _flybyDuration = 6.9f; // re-quantized to whole bars at start
        private bool _startDone, _midDone, _finishJoined, _cutDone;
        private bool _wasLocked = true;
        private float _preCutFov;
        private Vector3[] _spline;

        // BUG FIX (Boaz phone test: helicopter never appeared): a one-shot
        // AfterSceneLoad bootstrap fires on the MENU scene (no chopper) and never
        // again when the race scene loads from the menu. Hook sceneLoaded so the
        // director is created in the actual race scene.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            TrySpawn();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TrySpawn();

        private static void TrySpawn()
        {
            var heli = FindFirstObjectByType<BroadcastHelicopter>();
            if (heli == null) return; // no chopper on this track
            if (FindFirstObjectByType<HelicopterCinematicDirector>() != null) return;
            var go = new GameObject("HelicopterCinematicDirector");
            go.AddComponent<HelicopterCinematicDirector>();
        }

        private void Start()
        {
            _heli = FindFirstObjectByType<BroadcastHelicopter>();
            var playerGo = GameObject.Find("PlayerCar");
            _player = playerGo != null ? playerGo.GetComponent<VehicleController>() : null;
            _lap = FindFirstObjectByType<LapTracker>();
            _positions = FindFirstObjectByType<RacePositionTracker>();
            _cam = Camera.main;
            _chase = _cam != null ? _cam.GetComponent<ChaseCamera>() : null;
            enabled = false;
        }

        private void LateUpdate()
        {
            if (_heli == null || _player == null || _lap == null) return;

            bool locked = RaceStartGate.IsLocked;

            switch (_phase)
            {
                case Phase.Idle:
                    // green light → start flyby (once)
                    if (_wasLocked && !locked && !_startDone)
                        BeginFlyby(Phase.StartFlyby);
                    // halfway through the race → mid flyby (once)
                    else if (!locked && !_midDone && !_lap.RaceFinished &&
                             _lap.CurrentLap >= Mathf.Max(1, _lap.TotalLaps / 2) && _startDone)
                        BeginFlyby(Phase.MidFlyby);
                    // last lap, ~10s out (projected from best lap) → heli joins the chase
                    else if (!locked && !_finishJoined && !_lap.RaceFinished && IsFinishImminent())
                        BeginFinishJoin();
                    break;

                case Phase.StartFlyby:
                case Phase.MidFlyby:
                    if (RunFlyby()) EndSequence();
                    break;

                case Phase.FinishJoin:
                    RunFinishJoin();
                    if (_lap.RaceFinished)
                    {
                        int rank = _positions != null ? _positions.PlayerRank : 1;
                        if (rank <= 3 && !_cutDone) BeginFinishCut();
                        else EndSequence(); // P4+: plain finish, chopper drifts off
                    }
                    break;

                case Phase.FinishCut:
                    RunFinishCut();
                    break;
            }

            _wasLocked = locked;
        }

        private bool IsFinishImminent()
        {
            if (_lap.CurrentLap != _lap.TotalLaps - 1) return false; // must be last lap
            float lapRef = !float.IsPositiveInfinity(_lap.BestLapTime) ? _lap.BestLapTime : 80f;
            return _lap.CurrentLapTime >= Mathf.Max(5f, lapRef - 10f);
        }

        // ---------- flybys (world spectacle, camera untouched) ----------

        private void BeginFlyby(Phase kind)
        {
            _phase = kind;
            if (kind == Phase.StartFlyby) _startDone = true; else _midDone = true;

            // MUSIC SYNC: whole bars, starting on the next bar boundary.
            var music = RacingProject.GameFlow.RaceMusicSynth.Instance;
            float bar = music != null ? music.SecondsPerBar : 1.714f;
            _flybyDuration = bar * 4f; // 4 bars ≈ 6.9s
            _phaseClock = music != null ? -music.TimeToNextBar : 0f; // wait for the downbeat

            BuildFlybySpline();
            _heli.enabled = false; // take over from the ambient orbit
        }

        private void BuildFlybySpline()
        {
            Transform p = _player.transform;
            Vector3 fwd = p.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 pos = p.position;

            // Dive in from behind-left, skim LOW over the car swinging to the right,
            // snap back left across the nose, then climb away forward — the fast
            // side-to-side pass from Boaz's brief. Points are world-space (car NOW).
            _spline = new[]
            {
                pos - fwd * 90f - right * 45f + Vector3.up * 42f,
                pos - fwd * 25f + right * 14f + Vector3.up * 13f,
                pos + fwd * 12f - right * 12f + Vector3.up * 9f,
                pos + fwd * 55f + right * 25f + Vector3.up * 20f,
                pos + fwd * 150f + right * 40f + Vector3.up * 55f,
            };
        }

        /// <summary>Returns true when the flyby is finished.</summary>
        private bool RunFlyby()
        {
            _phaseClock += Time.deltaTime;
            if (_phaseClock < 0f) return false; // waiting for the downbeat
            float t01 = Mathf.Clamp01(_phaseClock / _flybyDuration);

            Vector3 prev = _heli.transform.position;
            Vector3 next = CatmullRom(_spline, t01);
            _heli.transform.position = next;

            Vector3 vel = next - prev;
            if (vel.sqrMagnitude > 0.0001f)
            {
                // banked into the motion — broadcast chopper, not a drone on rails
                float bank = Mathf.Clamp(Vector3.Dot(vel.normalized, -_heli.transform.right) * 220f, -28f, 28f);
                _heli.transform.rotation = Quaternion.Slerp(_heli.transform.rotation,
                    Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(8f, 0f, bank),
                    10f * Time.deltaTime);
            }
            SpinRotor();
            return t01 >= 1f;
        }

        // ---------- finish: join the chase, then the CUT ----------

        private void BeginFinishJoin()
        {
            _finishJoined = true;
            _phase = Phase.FinishJoin;
            _heli.enabled = false;
        }

        private void RunFinishJoin()
        {
            // Hover-chase above and behind the player, easing in. TIGHTENED (Boaz: "hover
            // above and be big at the frame, like a police chase") — was 14/16/6, now right
            // on top of the car instead of a distant escort; combined with the bigger
            // helicopter mesh this fills much more of the frame.
            Transform p = _player.transform;
            Vector3 target = p.position - p.forward * 9f + Vector3.up * 10f + p.right * 3f;
            _heli.transform.position = Vector3.Lerp(_heli.transform.position, target, 1.6f * Time.deltaTime);
            Vector3 look = p.position + p.forward * 10f - _heli.transform.position;
            if (look.sqrMagnitude > 0.01f)
                _heli.transform.rotation = Quaternion.Slerp(_heli.transform.rotation,
                    Quaternion.LookRotation(look.normalized, Vector3.up), 4f * Time.deltaTime);
            SpinRotor();
        }

        private void BeginFinishCut()
        {
            _cutDone = true;
            _phase = Phase.FinishCut;
            _phaseClock = 0f;
            if (_cam == null) return;
            CinematicOwnsCamera = true;
            if (_chase != null) _chase.enabled = false;
            // The camera IS the heli's nose from here — the heli must not film itself.
            // With the enlarged chopper mesh, 2.5m ahead of center sits inside the
            // cockpit, so the fuselage filled the bottom of the frame.
            SetHeliVisible(false);
            _preCutFov = _cam.fieldOfView;
            // INSTANT cut — no blend. Fisheye wide; SpeedMotionEffects' blur/vignette
            // stack stays live on the camera, so the smeared comic background is free.
            _cam.fieldOfView = 96f;
        }

        private void RunFinishCut()
        {
            _phaseClock += Time.deltaTime;
            if (_cam == null || _player == null) return;

            // Heli keeps pace slightly above/behind; camera IS the heli's nose view.
            RunFinishJoin();
            _cam.transform.SetPositionAndRotation(
                _heli.transform.position + _heli.transform.forward * 2.5f - _heli.transform.up * 1.2f,
                Quaternion.LookRotation(
                    (_player.transform.position + _player.transform.forward * 6f -
                     _cam.transform.position).normalized, Vector3.up)
                * Quaternion.Euler(0f, 0f, Mathf.Sin(_phaseClock * 0.9f) * 6f)); // lazy banked roll
            // fisheye breathes wider as the car speeds away
            _cam.fieldOfView = Mathf.Min(104f, 96f + _phaseClock * 1.5f);

            if (_phaseClock >= 7f) // results screen has landed by now — hand back
            {
                _cam.fieldOfView = _preCutFov;
                CinematicOwnsCamera = false;
                if (_chase != null) _chase.enabled = true;
                EndSequence();
            }
        }

        private void EndSequence()
        {
            _phase = Phase.Idle;
            CinematicOwnsCamera = false; // safety — never leave the camera orphaned
            SetHeliVisible(true); // camera no longer rides the nose — chopper renders again
            _heli.enabled = true; // ambient orbit resumes from wherever it is
        }

        private void OnDestroy()
        {
            CinematicOwnsCamera = false;
            SetHeliVisible(true);
        }

        private void SetHeliVisible(bool visible)
        {
            if (_heli == null) return;
            foreach (var r in _heli.GetComponentsInChildren<Renderer>(true))
                r.enabled = visible;
        }

        private void SpinRotor()
        {
            var rotor = _heli.transform.Find("Rotor");
            if (rotor != null) rotor.Rotate(0f, 1400f * Time.deltaTime, 0f, Space.Self);
        }

        private static Vector3 CatmullRom(Vector3[] pts, float t01)
        {
            int segs = pts.Length - 1;
            float ft = Mathf.Clamp01(t01) * segs;
            int i = Mathf.Min(Mathf.FloorToInt(ft), segs - 1);
            float t = ft - i;
            Vector3 p0 = pts[Mathf.Max(i - 1, 0)];
            Vector3 p1 = pts[i];
            Vector3 p2 = pts[i + 1];
            Vector3 p3 = pts[Mathf.Min(i + 2, pts.Length - 1)];
            return 0.5f * ((2f * p1) + (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
        }
    }
}
