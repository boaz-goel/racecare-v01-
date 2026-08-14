using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.VFX
{
    public class SpeedParticles : MonoBehaviour
    {
        private ParticleSystem _streaks;
        private ParticleSystem _sparks;
        private ParticleSystem _motes;
        private VehicleController _vc;
        private Transform _cam;

        private ParticleSystem.EmissionModule _streakEmit, _sparkEmit, _moteEmit;
        private ParticleSystem.MainModule _streakMain, _sparkMain;

        public static void Ensure(VehicleController vc)
        {
            if (vc == null) return;
            if (vc.GetComponentInChildren<SpeedParticles>() != null) return;
            var go = new GameObject("SpeedParticles");
            go.transform.SetParent(vc.transform, false);
            var sp = go.AddComponent<SpeedParticles>();
            sp._vc = vc;
        }

        private void Start()
        {
            if (_vc == null) _vc = GetComponentInParent<VehicleController>();
            _cam = Camera.main != null ? Camera.main.transform : null;

            _streaks = CreateSystem("SpeedStreaks", 60, 0.3f, 0.04f,
                new Color(0.3f, 0.8f, 1f, 0.7f), new Color(1f, 0.4f, 0.9f, 0f),
                ParticleSystemShapeType.Cone, 20f, 30f, true);

            _sparks = CreateSystem("ColorSparks", 30, 0.6f, 0.06f,
                new Color(1f, 0.6f, 0.1f, 0.8f), new Color(0.2f, 1f, 0.4f, 0f),
                ParticleSystemShapeType.Sphere, 6f, 4f, false);

            _motes = CreateSystem("FloatMotes", 20, 1.5f, 0.08f,
                new Color(1f, 0.9f, 0.3f, 0.4f), new Color(0.4f, 0.6f, 1f, 0f),
                ParticleSystemShapeType.Box, 12f, 1.5f, false);

            _streakEmit = _streaks.emission;
            _sparkEmit = _sparks.emission;
            _moteEmit = _motes.emission;
            _streakMain = _streaks.main;
            _sparkMain = _sparks.main;
        }

        private ParticleSystem CreateSystem(string name, int maxParticles,
            float lifetime, float size, Color startColor, Color endColor,
            ParticleSystemShapeType shapeType, float shapeRadius, float speed,
            bool stretched)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            RacingProject.VFX.VfxScreenClamp.Apply(r);
            // See WheelDustVFX for the full diagnosis. Short version: a particle material
            // with a NULL mainTexture draws the whole quad solid, and that is the square
            // Boaz has been reporting for days. FloatMotes lives here, and it was the one
            // system in the whole scene actually emitting during his last screenshot —
            // three live particles, no texture, three squares hanging in the sky.
            // A soft round sprite: these are motes and streaks in open air, so they need a
            // falloff to read as light rather than confetti.
            r.material = RacingProject.VFX.ParticleMaterialFactory.Make("light_02", startColor);

            var main = ps.main;
            main.maxParticles = maxParticles;
            main.startLifetime = lifetime;
            main.startSize = size;
            main.startSpeed = speed;
            main.startColor = startColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = name == "ColorSparks" ? 0.15f : 0f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = shapeType;
            if (shapeType == ParticleSystemShapeType.Cone)
            {
                shape.angle = 6f;
                shape.radius = shapeRadius;
            }
            else if (shapeType == ParticleSystemShapeType.Sphere)
            {
                shape.radius = shapeRadius;
            }
            else
            {
                shape.scale = new Vector3(shapeRadius, 4f, shapeRadius);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
                new[] { new GradientAlphaKey(startColor.a, 0f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = gradient;

            if (stretched)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.x = new ParticleSystem.MinMaxCurve(-2f, 2f);
                vel.y = new ParticleSystem.MinMaxCurve(-2f, 2f);
                vel.z = new ParticleSystem.MinMaxCurve(-15f, -30f);

                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 3f;
                r.velocityScale = 0.12f;
            }

            return ps;
        }

        private void Update()
        {
            if (_vc == null) return;

            float maxSpeed = _vc.Data != null ? _vc.Data.maxSpeed : 80f;
            float speed01 = Mathf.Clamp01(_vc.CurrentSpeed / Mathf.Max(8f, maxSpeed));

            if (_cam == null)
            {
                var c = Camera.main;
                if (c != null) _cam = c.transform;
            }
            if (_cam != null)
                transform.position = _cam.position + _cam.forward * 12f;

            float streakRate = speed01 > 0.5f ? Mathf.Lerp(0f, 40f, (speed01 - 0.5f) / 0.5f) : 0f;
            _streakEmit.rateOverTime = streakRate;
            _streakMain.startSpeed = Mathf.Lerp(12f, 45f, speed01);
            _streakMain.startSize = Mathf.Lerp(0.02f, 0.06f, speed01);

            float sparkRate = speed01 > 0.6f ? Mathf.Lerp(0f, 15f, (speed01 - 0.6f) / 0.4f) : 0f;
            _sparkEmit.rateOverTime = sparkRate;
            _sparkMain.startSize = Mathf.Lerp(0.04f, 0.1f, speed01);

            float moteRate = Mathf.Lerp(2f, 12f, speed01);
            _moteEmit.rateOverTime = moteRate;
        }
    }
}
