using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// TV helicopter that slowly orbits the circuit — visible from the track for atmosphere.
    /// Orbit is local to the track root (this object's parent). Rotor child spins.
    /// </summary>
    public class BroadcastHelicopter : MonoBehaviour
    {
        [SerializeField] private float _orbitRadius = 120f;
        [SerializeField] private float _height = 38f;
        [SerializeField] private float _orbitDegPerSec = 7f;
        [SerializeField] private float _bobAmplitude = 1.6f;

        private Transform _rotor;
        private float _angleDeg;

        // Behind the grid and low, so the opening shot has it coming over the cars rather
        // than already past them.
        private const float StartAngleDeg = 250f;
        private const float OpenSeconds = 9f;     // matches the intro cinematic's length
        private const float OpenHeightFrac = 0.42f;
        private float _openClock;

        // POLICE-CHASE BEACON (Boaz): a sharp strobe, not a slow breathe — reads as an
        // actual warning light even at a distance. Cached material + base emission so
        // Update() only does a color multiply, no per-frame allocation.
        private Material _beaconMat;
        private Color _beaconBaseEmission;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public void Configure(float orbitRadius, float height, float orbitDegPerSec)
        {
            _orbitRadius = orbitRadius;
            _height = height;
            _orbitDegPerSec = orbitDegPerSec;
        }

        private void Awake()
        {
            _rotor = transform.Find("Rotor");

            // OPEN OVER THE GRID. Boaz, 2026-08-12: "a helicopter at the start."
            //
            // It was already here and already orbiting — but from Random.Range(0, 360), so
            // at the one moment it is meant to be seen it was usually on the far side of a
            // 120 m orbit with the whole circuit between it and the camera. A random start
            // angle is right for scenery you happen to glance at, and wrong for a beat that
            // has to land on cue.
            //
            // The grid sits at the track root's origin, so the angle that puts the
            // helicopter nearest the cars is the one facing the camera down the start
            // straight. It then orbits away on its own, which is the shot: it is overhead
            // as the lights run, and gone by the time it would be a distraction.
            _angleDeg = StartAngleDeg;
            _openClock = 0f;

            var beacon = transform.Find("Beacon");
            if (beacon != null)
            {
                var renderer = beacon.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    _beaconMat = renderer.material; // unique instance, safe to mutate directly
                    _beaconBaseEmission = _beaconMat.GetColor(EmissionColorId);
                }
            }
        }

        private void Update()
        {
            _angleDeg += _orbitDegPerSec * Time.deltaTime;
            float rad = _angleDeg * Mathf.Deg2Rad;

            // The opening pass runs LOW and climbs to the cruise height over the intro.
            // A helicopter already at 38 m reads as scenery; one that comes over the grid
            // and lifts away reads as a broadcast crew, which is the whole point of it.
            _openClock += Time.deltaTime;
            float climb = Mathf.SmoothStep(OpenHeightFrac, 1f,
                                           Mathf.Clamp01(_openClock / OpenSeconds));

            Vector3 local = new Vector3(
                Mathf.Cos(rad) * _orbitRadius,
                _height * climb + Mathf.Sin(Time.time * 0.7f) * _bobAmplitude,
                Mathf.Sin(rad) * _orbitRadius);
            transform.localPosition = local;

            // Nose along the orbit tangent, banked slightly into the turn.
            Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * Mathf.Sign(_orbitDegPerSec);
            if (tangent.sqrMagnitude > 0.01f)
                transform.localRotation =
                    Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, 12f);

            if (_rotor != null)
                _rotor.Rotate(0f, 1400f * Time.deltaTime, 0f, Space.Self);

            if (_beaconMat != null)
            {
                // sharp on/off strobe (not a smooth sine breathe) — a real police flash
                bool on = Mathf.PingPong(Time.time * 3.2f, 1f) > 0.5f;
                _beaconMat.SetColor(EmissionColorId, _beaconBaseEmission * (on ? 1f : 0.12f));
            }
        }
    }
}
