using UnityEngine;
using RacingProject.VFX.Elemental;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// GREY TYRE SMOKE AT THE REAR WHEELS, driven by speed.
    ///
    /// Replaces the Fire trail and the old drift smoke (Boaz 2026-08-07: "drop the smoke
    /// entirely at this stage, keep wheel particles and tie them to fast driving, add grey
    /// wheel smoke from the elements we built"). Between them those two put a blocky
    /// white-and-orange column in the centre of the frame, sitting on top of the car.
    ///
    /// Two rules this obeys that the old effect did not:
    ///  · it lives AT THE WHEELS, not at the car's origin, so it stays low and behind
    ///  · it is SILENT until you are actually going fast — a particle system that never
    ///    stops carries no information, it is just visual noise on the racing line
    ///
    /// Also switches off the legacy WheelSmokeVfx if it is present, because
    /// VehicleStabilityGuarantee adds that one automatically and the two would stack.
    /// </summary>
    public sealed class WheelTyreSmoke : MonoBehaviour
    {
        /// <summary>Below this fraction of top speed there is no smoke at all.</summary>
        private const float SpeedGate = 0.45f;
        /// <summary>Fully open by this fraction — a short ramp reads as a threshold.</summary>
        private const float SpeedFull = 0.85f;

        private VehicleController _vc;
        private ElementalEffect[] _fx;

        public static void Ensure(VehicleController vc)
        {
            if (vc == null || vc.GetComponent<WheelTyreSmoke>() != null) return;
            vc.gameObject.AddComponent<WheelTyreSmoke>().Init(vc);
        }

        private void Init(VehicleController vc) => _vc = vc;

        private void Start()
        {
            if (_vc == null) _vc = GetComponent<VehicleController>();

            // the old plume: off, not merely quieter
            var legacy = GetComponent<WheelSmokeVfx>();
            if (legacy != null) legacy.enabled = false;

            var anchors = new[] { FindWheel("RL"), FindWheel("RR") };
            var made = new System.Collections.Generic.List<ElementalEffect>(2);
            foreach (var a in anchors)
            {
                if (a == null) continue;
                // behind and under the wheel, so the cloud trails instead of engulfing
                var go = new GameObject("TyreSmoke");
                go.transform.SetParent(a, false);
                go.transform.localPosition = new Vector3(0f, -0.12f, -0.18f);
                var fx = go.AddComponent<ElementalEffect>();
                fx.Apply(ElementalPresets.SmokeRecipe());
                made.Add(fx);
            }
            _fx = made.ToArray();

            if (_fx.Length == 0)
                Debug.LogWarning("[TYRESMOKE] no rear wheel transforms found - smoke skipped.");
        }

        /// <summary>Rear wheels are named Wheel_RL / Wheel_RR under WheelVisuals.</summary>
        private Transform FindWheel(string corner)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == $"Wheel_{corner}") return t;
            return null;
        }

        private void Update()
        {
            if (_vc == null || _fx == null || _fx.Length == 0) return;

            float max = _vc.Data != null ? _vc.Data.maxSpeed : 80f;
            float speed01 = Mathf.Clamp01(_vc.CurrentSpeed / Mathf.Max(8f, max));
            float t = Mathf.InverseLerp(SpeedGate, SpeedFull, speed01);

            foreach (var fx in _fx)
            {
                if (fx == null) continue;
                fx.SetIntensity(t);
            }
        }
    }
}
