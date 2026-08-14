using UnityEngine;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// The driver's gesture engine — the personality layer of the game.
    ///
    /// A gesture is described in words and translated here into additive motion on the
    /// driver's head / wave-arm / torso, layered ON TOP of the physics bobble (this runs
    /// after DriverBobbleVisual, so G-forces and gestures combine naturally).
    ///
    /// Current vocabulary (add more by describing them — each is a few lines):
    ///  WaveHello   — arm raised waving side to side, head happily looking left-right.
    ///                Auto-plays on the grid before the green light.
    ///  Celebrate   — arm pumping up and down, head nodding big.
    ///                Auto-plays when the race is finished.
    /// </summary>
    [DefaultExecutionOrder(340)] // after DriverBobbleVisual (320) — gestures stack on physics
    public class DriverGestures : MonoBehaviour
    {
        public enum Gesture { None, WaveHello, Celebrate }

        private Transform _head;
        private Transform _driver;
        private GameObject _waveArm;
        private LapTracker _lap;
        private Gesture _active;
        private float _blend; // eases gestures in/out so they never snap

        private void Start()
        {
            // Discover the driver rig built by the car stylist.
            var body = transform.Find("Body");
            var mount = body != null ? body.Find("DriverMount") : null;
            _driver = mount != null ? mount.Find("Driver") : null;
            _head = _driver != null ? _driver.Find("Head") : null;
            var armT = _driver != null ? _driver.Find("WaveArm") : null;
            _waveArm = armT != null ? armT.gameObject : null;
            if (_waveArm != null) _waveArm.SetActive(false);

            var rm = GameObject.Find("RaceManager");
            _lap = rm != null ? rm.GetComponent<LapTracker>() : null;
        }

        /// <summary>Script hook for future situations (overtake, near-miss, horn...).</summary>
        public void Play(Gesture gesture) => _active = gesture;

        private void LateUpdate()
        {
            if (_head == null) return;

            // Auto situations — explicit requests override via Play().
            Gesture target = _active;
            if (RaceStartGate.IsLocked) target = Gesture.WaveHello;
            else if (_lap != null && _lap.RaceFinished) target = Gesture.Celebrate;
            else if (_active == Gesture.WaveHello) target = Gesture.None; // grid wave ends at green

            bool wantsArm = target != Gesture.None;
            _blend = Mathf.MoveTowards(_blend, wantsArm ? 1f : 0f, Time.deltaTime * 3f);
            if (_waveArm != null && _waveArm.activeSelf != _blend > 0.02f)
                _waveArm.SetActive(_blend > 0.02f);
            if (_blend <= 0.001f)
            {
                _active = Gesture.None;
                return;
            }

            float t = Time.time;
            switch (target == Gesture.None ? _active : target)
            {
                case Gesture.WaveHello:
                    // "Head turns left-right happily on the neck axis" → additive yaw sweep.
                    _head.localRotation *= Quaternion.Euler(0f, Mathf.Sin(t * 2.2f) * 32f * _blend, 0f);
                    // "One hand raised, moving side to side" → arm swings around its shoulder.
                    if (_waveArm != null)
                        _waveArm.transform.localRotation =
                            Quaternion.Euler(0f, 0f, Mathf.Sin(t * 6f) * 24f * _blend - 8f);
                    break;

                case Gesture.Celebrate:
                    // Fist pumps + big happy nods.
                    _head.localRotation *= Quaternion.Euler(Mathf.Sin(t * 5f) * 14f * _blend, 0f, 0f);
                    if (_waveArm != null)
                        _waveArm.transform.localRotation =
                            Quaternion.Euler(Mathf.Abs(Mathf.Sin(t * 5f)) * -35f * _blend, 0f, 10f);
                    break;
            }
        }
    }
}
