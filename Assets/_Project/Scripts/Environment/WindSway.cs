using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// COSMETIC-ONLY motion for scenery (locked rule: never affects driving).
    /// Two modes on one cheap script:
    ///  • Sway — trees/bushes lean gently in a GLOBAL wind (shared phase direction,
    ///    per-object offset), so the whole world breathes together.
    ///  • Drift — clouds slide slowly downwind and loop around the world bounds.
    /// </summary>
    public class WindSway : MonoBehaviour
    {
        public enum Mode { Sway, Drift, Orbit }

        public Mode Motion = Mode.Sway;
        public float Amplitude = 2.2f;   // sway: max lean degrees
        public float DriftSpeed = 3.5f;  // drift: m/s downwind
        public float LoopRadius = 900f;  // drift: wrap distance from origin
        public float OrbitRadius = 600f; // orbit: circle radius (the train line)
        public float OrbitSpeed = 12f;   // orbit: m/s along the circle
        public float OrbitHeight = 20f;  // orbit: constant Y

        private static readonly Vector3 WindDir = new Vector3(0.82f, 0f, 0.57f); // one global wind
        private Quaternion _baseRot;
        private float _phase;

        private void Start()
        {
            _baseRot = transform.localRotation;
            _phase = (transform.position.x * 0.13f + transform.position.z * 0.29f) % (Mathf.PI * 2f);
        }

        private void Update()
        {
            if (Motion == Mode.Sway)
            {
                // slow main lean + tiny fast shiver — reads as wind, not metronome
                float lean = Mathf.Sin(Time.time * 0.9f + _phase) * Amplitude +
                             Mathf.Sin(Time.time * 3.7f + _phase * 2f) * (Amplitude * 0.18f);
                transform.localRotation = _baseRot * Quaternion.AngleAxis(lean,
                    Vector3.Cross(Vector3.up, WindDir));
            }
            else if (Motion == Mode.Drift)
            {
                transform.position += WindDir * (DriftSpeed * Time.deltaTime);
                Vector3 flat = new Vector3(transform.position.x, 0f, transform.position.z);
                if (flat.magnitude > LoopRadius) // wrap to the far upwind side
                    transform.position -= WindDir * (LoopRadius * 1.8f);
            }
            else // Orbit — the background TRAIN circling the world on its viaduct
            {
                _phase += (OrbitSpeed / Mathf.Max(1f, OrbitRadius)) * Time.deltaTime;
                Vector3 pos = new Vector3(Mathf.Cos(_phase), 0f, Mathf.Sin(_phase)) * OrbitRadius;
                pos.y = OrbitHeight;
                Vector3 tangent = new Vector3(-Mathf.Sin(_phase), 0f, Mathf.Cos(_phase));
                transform.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent, Vector3.up));
            }
        }
    }
}
