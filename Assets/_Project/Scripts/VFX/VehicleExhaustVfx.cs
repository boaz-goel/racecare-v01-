using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.VFX
{
    /// <summary>Rear exhaust smoke — emission rate, size, and speed scale with vehicle velocity.</summary>
    public class VehicleExhaustVfx : MonoBehaviour
    {
        [SerializeField] private VehicleController _vehicle;
        [SerializeField] private Transform _exhaustPoint;
        [SerializeField] private ParticleSystem _exhaustPs;
        [SerializeField] private ParticleSystem _boostPs;

        [Header("Speed scaling")]
        [SerializeField] private float _minSpeedKmh = 8f;
        [SerializeField] private float _maxRate = 42f;
        [SerializeField] private float _maxSize = 1.35f;

        private void Awake()
        {
            if (_vehicle == null) _vehicle = GetComponent<VehicleController>();

            // WheelSmokeVfx now owns the engine exhaust (twin pipes + heat-flame color).
            // Running both gave double plumes — this legacy system stands down when the
            // new one is present.
            if (GetComponent<WheelSmokeVfx>() != null)
            {
                enabled = false;
                return;
            }
            if (_exhaustPoint == null)
            {
                var t = transform.Find("ExhaustVfx");
                if (t != null) _exhaustPoint = t;
            }

            if (_exhaustPoint != null)
            {
                var systems = _exhaustPoint.GetComponentsInChildren<ParticleSystem>();
                if (systems.Length > 0)
                {
                    _exhaustPs = systems[0];
                    if (systems.Length > 1) _boostPs = systems[1];
                }
            }

            if (_exhaustPs == null)
                BuildSystems();
            else
                ApplySmokeSettings();
        }

        private void LateUpdate()
        {
            // Modules are fetched FRESH each frame, never cached: a cached module whose
            // system died (or was never built) throws "Do not create your own module
            // instances" every frame — the console spam Boaz hit.
            if (_vehicle == null || _exhaustPs == null) return;

            float kmh = _vehicle.CurrentSpeed * 3.6f;
            float maxKmh = _vehicle.Data != null ? _vehicle.Data.maxSpeed * 3.6f : 200f;
            float speed01 = Mathf.Clamp01((kmh - _minSpeedKmh) / Mathf.Max(20f, maxKmh - _minSpeedKmh));

            float throttle = Mathf.Abs(_vehicle.InputThrottle);
            float rate = Mathf.Lerp(2f, _maxRate, speed01) * (0.55f + throttle * 0.65f);
            if (kmh < _minSpeedKmh * 0.5f) rate = 0f;

            var emission = _exhaustPs.emission;
            var main = _exhaustPs.main;
            emission.rateOverTime = Constant(rate);
            main.startSize = Constant(Mathf.Lerp(0.35f, _maxSize, speed01));
            main.startSpeed = Constant(Mathf.Lerp(1.2f, 5.5f, speed01));

            if (_boostPs != null)
            {
                // the blue flame belongs to the ENERGY burst — visible proof of the reward
                bool bursting = _vehicle.EnergyBurstActive && throttle > 0.2f;
                var boostEmission = _boostPs.emission;
                boostEmission.rateOverTime = Constant(bursting ? 18f + speed01 * 24f : 0f);
            }
        }

        private static ParticleSystem.MinMaxCurve Constant(float value) =>
            new ParticleSystem.MinMaxCurve(value);

        public static VehicleExhaustVfx Ensure(GameObject car)
        {
            if (car == null) return null;

            var vfx = car.GetComponent<VehicleExhaustVfx>();
            if (vfx == null) vfx = car.AddComponent<VehicleExhaustVfx>();
            vfx._vehicle = car.GetComponent<VehicleController>();

            var mount = car.transform.Find("ExhaustVfx");
            if (mount == null)
            {
                var go = new GameObject("ExhaustVfx");
                go.transform.SetParent(car.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.15f, -2.05f);
                go.transform.localRotation = Quaternion.Euler(-8f, 180f, 0f);
                mount = go.transform;
            }

            vfx._exhaustPoint = mount;
            vfx.BuildSystems();
            return vfx;
        }

        private void BuildSystems()
        {
            if (_exhaustPoint == null) return;

            for (int i = _exhaustPoint.childCount - 1; i >= 0; i--)
            {
                var child = _exhaustPoint.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            var exhaustGo = new GameObject("ExhaustSmoke");
            exhaustGo.transform.SetParent(_exhaustPoint, false);
            _exhaustPs = exhaustGo.AddComponent<ParticleSystem>();
            ConfigureSmoke(_exhaustPs, new Color(0.75f, 0.78f, 0.82f, 1f), 28);

            var boostGo = new GameObject("ExhaustBoost");
            boostGo.transform.SetParent(_exhaustPoint, false);
            boostGo.transform.localPosition = new Vector3(0f, 0f, -0.15f);
            _boostPs = boostGo.AddComponent<ParticleSystem>();
            ConfigureSmoke(_boostPs, new Color(0.55f, 0.85f, 1f, 1f), 12);

            ApplySmokeMaterials();
        }

        private void ApplySmokeSettings()
        {
            if (_exhaustPs != null)
                ConfigureSmoke(_exhaustPs, new Color(0.75f, 0.78f, 0.82f, 1f), 28);
            if (_boostPs != null)
                ConfigureSmoke(_boostPs, new Color(0.55f, 0.85f, 1f, 1f), 12);
            ApplySmokeMaterials();
        }

        private void ApplySmokeMaterials()
        {
            if (_exhaustPs != null)
            {
                var renderer = _exhaustPs.GetComponent<ParticleSystemRenderer>();
            RacingProject.VFX.VfxScreenClamp.Apply(renderer);
                renderer.material = CreateParticleMaterial(new Color(0.85f, 0.88f, 0.92f));
            }

            if (_boostPs != null)
            {
                _boostPs.GetComponent<ParticleSystemRenderer>().material =
                    CreateParticleMaterial(new Color(0.6f, 0.9f, 1f));
            }
        }

        private static void ConfigureSmoke(ParticleSystem ps, Color tint, int maxParticles)
        {
            var main = ps.main;
            main.loop = true;
            main.startLifetime = Constant(0.85f);
            main.startSpeed = Constant(2.2f);
            main.startSize = Constant(0.55f);
            main.startColor = tint;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.gravityModifier = -0.04f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = Constant(0f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 0.12f),
                    new GradientAlphaKey(0f, 0.62f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = Constant(1.35f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = false;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = Constant(4.5f);
            limit.dampen = 0.12f;

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }

        private static Material CreateParticleMaterial(Color color)
        {
            // Boaz confirmed the black boxes are the exhaust, which is exactly right: this
            // was the one of the three sites where I added a texture but left the surface
            // opaque, so it alone went from a white square to the sprite inside a black
            // box. _Surface, _Blend and renderQueue are not enough on their own — URP also
            // needs the blend modes, ZWrite and the transparent keyword, and a material
            // that gets only some of that is not partly transparent, it is opaque.
            //
            // Rather than finish deriving that here for the fourth time, use the factory,
            // which uses the configuration already proven in this scene.
            return ParticleMaterialFactory.Make("smoke_04", color);
        }
    }
}
