using UnityEngine;
using UnityEngine.SceneManagement;
using RacingProject.Vehicle;

namespace RacingProject.CameraRig
{
    /// <summary>
    /// HELI CAM — the broadcast-chopper POV from the finish cinematic, promoted to a
    /// REGULAR driving camera (Boaz: "use the helicopter POV camera for normal play").
    /// A virtual chopper hover-chases high behind the car (same 9/10/3 police-chase
    /// framing as HelicopterCinematicDirector.RunFinishJoin, pulled back slightly for
    /// playability), the camera rides its nose: floaty follow, lazy banked roll, and a
    /// fisheye FOV via SpeedMotionEffects' fov scale — so the speed/Energy lens layers
    /// keep working on top. Toggled by the CAM button cycle (LOW→MID→HIGH→FAR→HELI).
    /// Yields to the real cinematics: race intro, countdown lock, and the finish cut.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(60)] // after ChaseCamera/cinematics — this view wins when active
    public class HeliPovCameraMode : MonoBehaviour
    {
        private const float FovScale = 1.28f;      // 58 base → ~74 fisheye before speed layers
        private const float FollowRate = 2.2f;     // chopper drift toward its station
        private const float LookRate = 5f;         // broadcast-lens lag onto the car

        private Camera _cam;
        private ChaseCamera _chase;
        private SpeedMotionEffects _fx;
        private VehicleController _player;
        private Vector3 _heliPos;
        private bool _active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            Attach();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Attach();

        private static void Attach()
        {
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<ChaseCamera>() != null &&
                cam.GetComponent<HeliPovCameraMode>() == null)
                cam.gameObject.AddComponent<HeliPovCameraMode>();
        }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _chase = GetComponent<ChaseCamera>();
            _fx = GetComponent<SpeedMotionEffects>();
            enabled = false;
        }

        private void LateUpdate()
        {
            if (_player == null)
            {
                var go = GameObject.Find("PlayerCar");
                _player = go != null ? go.GetComponent<VehicleController>() : null;
                if (_player == null) return;
            }

            // Yield to the real cinematics: countdown/intro owns the grid shots, and
            // the finish cut IS the heli view already — never fight over the camera.
            bool wantsHeli = RacingProject.GameFlow.GameSession.UseHeliCam &&
                             !RacingProject.Track.RaceStartGate.IsLocked &&
                             !HelicopterCinematicDirector.CinematicOwnsCamera;

            if (!wantsHeli)
            {
                if (_active) Deactivate();
                return;
            }

            if (!_active) Activate();
            RunHeliView();
        }

        private void Activate()
        {
            _active = true;
            _heliPos = transform.position; // no snap — the chopper "arrives" from here
            if (_chase != null) _chase.enabled = false;
            if (_fx != null) _fx.SetFovScale(FovScale);
        }

        private void Deactivate()
        {
            _active = false;
            if (_fx != null) _fx.SetFovScale(1f);
            // hand back only if no cinematic currently owns the camera
            if (_chase != null && !HelicopterCinematicDirector.CinematicOwnsCamera)
                _chase.enabled = true;
        }

        private void RunHeliView()
        {
            Transform p = _player.transform;
            // station: high behind-right, a touch wider than the finish-cut framing so
            // the road ahead stays readable while driving; gentle rotor bob keeps it alive
            Vector3 station = p.position - p.forward * 11f + Vector3.up * 12f + p.right * 3.5f;
            station += Vector3.up * (Mathf.Sin(Time.time * 0.8f) * 0.5f);
            _heliPos = Vector3.Lerp(_heliPos, station, FollowRate * Time.deltaTime);

            Vector3 look = p.position + p.forward * 8f - _heliPos;
            if (look.sqrMagnitude < 0.01f) return;
            Quaternion desired = Quaternion.LookRotation(look.normalized, Vector3.up) *
                Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 0.9f) * 5f); // lazy banked roll

            transform.position = _heliPos;
            transform.rotation = Quaternion.Slerp(transform.rotation, desired, LookRate * Time.deltaTime);
        }

        private void OnDisable()
        {
            if (_active) Deactivate();
        }
    }
}
