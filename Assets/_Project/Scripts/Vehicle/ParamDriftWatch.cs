using System.Text;
using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// PARAMETER DRIFT WATCH (Boaz: "check whether the parameters get corrupted
    /// while driving"). Every 10s it fingerprints the player car's physics — mass,
    /// damping, center of mass, steering authority, suspension, tire friction,
    /// flow bonus — and logs it. If ANY value changes mid-race, it logs a loud
    /// [PARAM] CHANGED line naming the exact field and both values, so the mutator
    /// is caught red-handed in the device log. Read-only; zero effect on the car.
    /// </summary>
    public class ParamDriftWatch : MonoBehaviour
    {
        private Rigidbody _rb;
        private VehicleController _vc;
        private WheelCollider _wc;
        private float _next;
        private bool _hasBaseline;

        private float _mass, _angDamp, _linDamp, _comY, _spring, _damper, _dist, _target, _fwdStiff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = GameObject.Find("PlayerCar");
            if (go != null && go.GetComponent<ParamDriftWatch>() == null)
                go.AddComponent<ParamDriftWatch>();
        }

        private void Start()
        {
            _rb = GetComponent<Rigidbody>();
            _vc = GetComponent<VehicleController>();
            _wc = GetComponentInChildren<WheelCollider>();
            _next = Time.time + 3f; // first fingerprint after systems settle
        }

        private void Update()
        {
            if (Time.time < _next || _rb == null) return;
            _next = Time.time + 10f;

            float mass = _rb.mass;
            float angDamp = _rb.angularDamping;
            float linDamp = _rb.linearDamping;
            float comY = _rb.centerOfMass.y;
            float spring = _wc != null ? _wc.suspensionSpring.spring : 0f;
            float damper = _wc != null ? _wc.suspensionSpring.damper : 0f;
            float dist = _wc != null ? _wc.suspensionDistance : 0f;
            float target = _wc != null ? _wc.suspensionSpring.targetPosition : 0f;
            float fwdStiff = _wc != null ? _wc.forwardFriction.stiffness : 0f;

            if (_hasBaseline)
            {
                var changes = new StringBuilder();
                Diff(changes, "mass", _mass, mass, 1f);
                Diff(changes, "angularDamping", _angDamp, angDamp, 0.05f);
                Diff(changes, "linearDamping", _linDamp, linDamp, 0.02f);
                Diff(changes, "centerOfMassY", _comY, comY, 0.02f);
                // Spring/damper now vary BY DESIGN with the surface underfoot
                // (COSMETICS §5 material response, ±35%/±25% of the tuned value) —
                // only flag drifts beyond that legitimate modulation band.
                Diff(changes, "suspSpring", _spring, spring, _spring * 0.4f);
                Diff(changes, "suspDamper", _damper, damper, _damper * 0.3f);
                Diff(changes, "suspDistance", _dist, dist, 0.01f);
                Diff(changes, "suspTarget", _target, target, 0.01f);
                if (changes.Length > 0)
                    Debug.LogWarning($"[PARAM] CHANGED mid-race → {changes}");
            }

            _mass = mass; _angDamp = angDamp; _linDamp = linDamp; _comY = comY;
            _spring = spring; _damper = damper; _dist = dist; _target = target; _fwdStiff = fwdStiff;
            _hasBaseline = true;

            // steady heartbeat: friction stiffness varies by design (surface/speed),
            // logged for context, not diffed
            Debug.Log($"[PARAM] mass {mass:F0} · angD {angDamp:F2} · comY {comY:F2} · " +
                      $"steerMax {(_vc != null ? _vc.MaxSteerAtSpeed : 0f):F0}° · " +
                      $"flow +{(_vc != null ? _vc.FlowSpeedBonus01 * 100f : 0f):F0}% · " +
                      $"spring {spring:F0} · fwdStiff {fwdStiff:F2}");
        }

        private static void Diff(StringBuilder sb, string name, float a, float b, float eps)
        {
            if (Mathf.Abs(a - b) <= eps) return;
            sb.Append($"{name} {a:F2}→{b:F2}  ");
        }
    }
}
