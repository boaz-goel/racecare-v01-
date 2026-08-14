using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.VFX.Elemental
{
    /// <summary>
    /// Elemental fire off the CAR'S WHEELS that swells with drift and speed. Default FIRE —
    /// drift hard and the rear tyres burn. Swap <see cref="_element"/> to Water /
    /// Electricity / Nature and it just works; that is the point of the modular system.
    ///
    /// One emitter per rear wheel, not one at the car's centre (Boaz 2026-08-05: "I want to
    /// see the fire coming out of the WHEELS"). It matters mechanically as well as visually:
    /// fire at the contact patches reads as the tyres doing the work, and in a slide the two
    /// emitters separate and sweep, which a single centre plume can never do.
    ///
    /// Auto-attached by <see cref="Ensure"/> where the other car FX are ensured.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class ElementalTrail : MonoBehaviour
    {
        [SerializeField] private ElementType _element = ElementType.Fire;

        private VehicleController _vc;
        private ElementalEffect _left, _right;

        public static void Ensure(GameObject car, ElementType element = ElementType.Fire)
        {
            if (car == null || car.GetComponent<ElementalTrail>() != null) return;
            var t = car.AddComponent<ElementalTrail>();
            t._element = element;
        }

        /// <summary>Change element at runtime — theme swaps, power-ups, per-car identity.</summary>
        public void SetElement(ElementType element)
        {
            if (_element == element) return;
            _element = element;
            if (_left != null) Destroy(_left.gameObject);
            if (_right != null) Destroy(_right.gameObject);
            SpawnEmitters();
        }

        private void Start() => SpawnEmitters();

        private void SpawnEmitters()
        {
            _vc = GetComponent<VehicleController>();
            if (_vc == null) return;

            // Sit at the rear contact patches: half a wheel radius up, a little behind the
            // axle so the flame trails the tyre instead of growing out of its middle.
            float x = Mathf.Max(0.3f, _vc.WheelOffsetX);
            float z = -_vc.WheelOffsetZ - 0.15f;
            float y = Mathf.Max(0.08f, _vc.PhysicsWheelRadius * 0.45f);

            _left = SpawnAt(new Vector3(-x, y, z), "L");
            _right = SpawnAt(new Vector3(x, y, z), "R");
        }

        private ElementalEffect SpawnAt(Vector3 local, string tag)
        {
            var fx = ElementalEffect.Spawn(_element, transform.TransformPoint(local), transform);
            fx.name = $"Elemental_{_element}_{tag}";
            fx.transform.localPosition = local;
            fx.SetIntensity(0f);
            return fx;
        }

        private void Update()
        {
            if (_vc == null || (_left == null && _right == null)) return;

            float max = _vc.Data != null ? _vc.Data.maxSpeed : 80f;
            float speed01 = Mathf.Clamp01(_vc.CurrentSpeed / Mathf.Max(8f, max));

            // Drift is the trigger; speed is a floor so fast clean driving still shimmers.
            float drift = _vc.IsDrifting ? Mathf.Max(0.4f, _vc.DriftAmount) : 0f;
            float intensity = Mathf.Clamp01(drift + speed01 * 0.35f);

            // In a slide the OUTER wheel carries the load and burns harder. Steering sign
            // tells us which side that is, so the pair reads as one car cornering rather
            // than two identical jets bolted on.
            float bias = Mathf.Clamp(_vc.VisualSteerAngle / 30f, -1f, 1f) * 0.35f * drift;
            if (_left != null) _left.SetIntensity(Mathf.Clamp01(intensity * (1f + bias)));
            if (_right != null) _right.SetIntensity(Mathf.Clamp01(intensity * (1f - bias)));
        }
    }
}
