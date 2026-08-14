using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.VFX
{
    public class WheelDustVFX : MonoBehaviour
    {
        private VehicleController _vc;
        private ParticleSystem[] _wheelDust;
        private ParticleSystem.EmissionModule[] _emits;
        private ParticleSystem.MainModule[] _mains;

        public static void Ensure(VehicleController vc)
        {
            if (vc == null) return;
            if (vc.GetComponentInChildren<WheelDustVFX>() != null) return;
            var go = new GameObject("WheelDustVFX");
            go.transform.SetParent(vc.transform, false);
            var vfx = go.AddComponent<WheelDustVFX>();
            vfx._vc = vc;
        }

        private void Start()
        {
            if (_vc == null) _vc = GetComponentInParent<VehicleController>();
            if (_vc == null) { enabled = false; return; }

            // Per-wheel dust is a CONTACT PATCH effect: it says something about where this
            // particular tyre is gripping. On a bot seen from behind at distance that
            // information cannot be resolved at all, and four systems per car times twelve
            // bots is forty-eight ParticleSystems built inside the countdown frame — part
            // of the 333 ms hitch measured on-device. The car-level OffroadDust still runs
            // on bots, so they keep a dust trail; they just lose the per-wheel detail.
            if (RacingProject.VFX.VfxDetail.IsDistantCar(_vc.gameObject)) { enabled = false; return; }

            var wheelVisuals = _vc.transform.Find("WheelVisuals");
            int count = wheelVisuals != null ? wheelVisuals.childCount : 0;
            if (count == 0) count = 4;

            _wheelDust = new ParticleSystem[count];
            _emits = new ParticleSystem.EmissionModule[count];
            _mains = new ParticleSystem.MainModule[count];

            for (int i = 0; i < count; i++)
            {
                Transform anchor = wheelVisuals != null && i < wheelVisuals.childCount
                    ? wheelVisuals.GetChild(i) : _vc.transform;

                var go = new GameObject($"WheelDust_{i}");
                go.transform.SetParent(anchor, false);
                go.transform.localPosition = new Vector3(0f, -0.25f, 0f);

                var ps = go.AddComponent<ParticleSystem>();
                var r = go.GetComponent<ParticleSystemRenderer>();
            RacingProject.VFX.VfxScreenClamp.Apply(r);

                // THE SQUARES. Measured 2026-08-11, after three wrong diagnoses that were
                // all stories about code rather than readings from the running game: an
                // audit of all 180 particle systems in the scene printed, per system, the
                // texture and shader it actually got. Every system that renders as a square
                // shares one property and only one — mainTexture is NULL.
                //
                // A particle quad with no texture is not blank, it is SOLID: the shader has
                // nothing to fade the corners with, so it draws the full quad. That is the
                // square. It was never the blend mode, never vertex colour, never a missing
                // FX file — this material was simply never given a sprite.
                r.material = RacingProject.VFX.ParticleMaterialFactory.Make(
                    "dirt_02", new Color(0.9f, 0.9f, 0.9f, 0.5f));
                r.renderMode = ParticleSystemRenderMode.Billboard;

                var main = ps.main;
                main.maxParticles = 40;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
                main.startColor = new Color(1f, 1f, 1f, 0.4f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = -0.1f;

                var emission = ps.emission;
                emission.rateOverTime = 0f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.15f;

                var col = ps.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] {
                        new GradientColorKey(new Color(1f, 1f, 1f), 0f),
                        new GradientColorKey(new Color(0.8f, 0.8f, 0.8f), 1f)
                    },
                    new[] {
                        new GradientAlphaKey(0.5f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                col.color = grad;

                var sizeOverLife = ps.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f,
                    AnimationCurve.Linear(0f, 0.5f, 1f, 2f));

                _wheelDust[i] = ps;
                _emits[i] = emission;
                _mains[i] = main;
            }
        }

        private void Update()
        {
            if (_vc == null || _wheelDust == null) return;

            float speed01 = Mathf.Clamp01(_vc.CurrentSpeed / Mathf.Max(8f, _vc.Data != null ? _vc.Data.maxSpeed : 80f));
            bool drifting = _vc.IsDrifting;
            bool grounded = _vc.GroundedWheelCount >= 2;

            float baseRate = grounded && speed01 > 0.1f ? Mathf.Lerp(0f, 8f, speed01) : 0f;
            float driftRate = drifting ? 50f : 0f;
            float rate = baseRate + driftRate;

            float driftSize = drifting ? 1.8f : 1f;

            for (int i = 0; i < _wheelDust.Length; i++)
            {
                _emits[i].rateOverTime = rate;

                var m = _mains[i];
                m.startSize = new ParticleSystem.MinMaxCurve(0.3f * driftSize, 0.8f * driftSize);
                m.startSpeed = new ParticleSystem.MinMaxCurve(
                    drifting ? 1.5f : 0.5f,
                    drifting ? 5f : 2f);
                m.startLifetime = new ParticleSystem.MinMaxCurve(
                    drifting ? 0.5f : 0.3f,
                    drifting ? 1.2f : 0.7f);
            }
        }
    }
}
