using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// Theme-wide atmosphere that follows the player: HADES ember-souls drifting up,
    /// APHRODITE rose petals raining softly, ZEUS storm flashes with sky bolts.
    /// Fully procedural (Sprites/Default + vertex color — the particle truth), so it
    /// survives APK builds like the wheel smoke does.
    /// </summary>
    public class ThemeAmbientFx : MonoBehaviour
    {
        public enum Mode { None = 0, Embers = 1, Petals = 2, Lightning = 3, Storm = 4, LavaBursts = 5 }

        [SerializeField] private Mode _mode = Mode.None;

        private Transform _follow;
        private ParticleSystem _ps;
        private Light _sun;
        private float _nextBolt;
        private float _flashUntil;
        private float _sunBaseIntensity;
        private GameObject _bolt;

        private bool _hasTint;
        private Color _tintHot, _tintCool;

        public void Configure(Mode mode) => _mode = mode;

        /// <summary>
        /// Configure with an explicit particle tint. The default Embers palette mixes
        /// orange with pale-blue soul wisps for HADES; that blue is wrong anywhere the
        /// embers are meant to be plain fire (a lava field, a burning world).
        /// </summary>
        public void Configure(Mode mode, Color hot, Color cool)
        {
            _mode = mode;
            _tintHot = hot;
            _tintCool = cool;
            _hasTint = true;
        }

        private void Start()
        {
            if (_mode == Mode.None) { enabled = false; return; }

            if (_mode == Mode.Embers || _mode == Mode.Petals)
                BuildParticles();
            if (_mode == Mode.Storm)
                BuildRain();
            if (_mode == Mode.LavaBursts)
            {
                BuildEruptionSystem();
                _nextBolt = Time.time + Random.Range(5f, 12f);
            }

            if (_mode == Mode.Lightning || _mode == Mode.Storm)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { _sun = l; break; }
                if (_sun != null) _sunBaseIntensity = _sun.intensity;
                _nextBolt = Time.time + Random.Range(4f, 9f);
            }
        }

        /// <summary>ZEUS STORM: dense thin rain streaks hammering down around the
        /// player (stretched billboards read as real rain at speed), riding along
        /// with the lightning flashes.</summary>
        private void BuildRain()
        {
            var go = new GameObject("StormRain");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(26f, 34f);   // hammering down
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.82f, 0.95f, 0.55f), new Color(0.85f, 0.9f, 1f, 0.35f));
            main.gravityModifier = 1.2f;
            main.maxParticles = 1400;

            var emission = _ps.emission;
            emission.rateOverTime = 700f;

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 1f, 110f);
            shape.position = new Vector3(0f, 42f, 0f);
            shape.rotation = new Vector3(90f, 0f, 0f); // emit downward

            var renderer = _ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f; // streaks, not dots
            _ps.Play();
        }

        private void BuildParticles()
        {
            var go = new GameObject("ThemeParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            bool embers = _mode == Mode.Embers;
            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            main.startSize = embers
                ? new ParticleSystem.MinMaxCurve(0.10f, 0.24f)
                : new ParticleSystem.MinMaxCurve(0.22f, 0.4f);
            main.startColor = _hasTint
                ? new ParticleSystem.MinMaxGradient(_tintHot, _tintCool)
                : embers
                    ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f, 0.9f),
                                                        new Color(0.55f, 0.85f, 1f, 0.55f)) // embers + soul wisps
                    : new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.78f, 0.9f),
                                                        new Color(1f, 0.85f, 0.92f, 0.8f)); // rose petals
            main.gravityModifier = embers ? -0.06f : 0.12f; // embers rise, petals fall
            main.maxParticles = 400;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);

            var emission = _ps.emission;
            emission.rateOverTime = embers ? 46f : 60f;

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(140f, embers ? 6f : 40f, 140f);
            shape.position = new Vector3(0f, embers ? 2f : 26f, 0f);

            var rot = _ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-40f * Mathf.Deg2Rad, 40f * Mathf.Deg2Rad);

            var noise = _ps.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.18f;

            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f),
                        new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var renderer = _ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            _ps.Play();
        }

        private void Update()
        {
            // follow the player so the atmosphere is always around the action
            if (_follow == null)
            {
                var p = GameObject.Find("PlayerCar");
                if (p != null) _follow = p.transform;
            }
            if (_follow != null)
                transform.position = _follow.position;

            // background LAVA ERUPTIONS (Zeus: "a more turbulent atmosphere"):
            // a fountain of glowing lava bursts on the horizon every few seconds
            if (_mode == Mode.LavaBursts && _ps != null && Time.time >= _nextBolt)
            {
                _nextBolt = Time.time + Random.Range(9f, 22f);
                if (_follow != null)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float dist = Random.Range(180f, 420f);
                    _ps.transform.position = _follow.position +
                        new Vector3(Mathf.Cos(ang) * dist, -4f, Mathf.Sin(ang) * dist);
                    _ps.Emit(140);
                }
            }

            if ((_mode != Mode.Lightning && _mode != Mode.Storm) || _sun == null) return;

            if (Time.time >= _nextBolt)
            {
                _nextBolt = Time.time + Random.Range(6f, 16f);
                _flashUntil = Time.time + 0.18f;
                SpawnBolt();
            }

            // two-step flash: hard spike that decays — reads as real lightning
            if (Time.time < _flashUntil)
                _sun.intensity = _sunBaseIntensity * Random.Range(2.2f, 3.2f);
            else
            {
                _sun.intensity = Mathf.Lerp(_sun.intensity, _sunBaseIntensity, 12f * Time.deltaTime);
                if (_bolt != null && Time.time > _flashUntil + 0.05f) Destroy(_bolt);
            }
        }

        /// <summary>One-shot lava fountain: fat glowing orange chunks thrown upward,
        /// falling under gravity — fired at a distant point per eruption.</summary>
        private void BuildEruptionSystem()
        {
            var go = new GameObject("LavaEruption");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(26f, 46f);   // tall fountain
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);  // reads from 300m away
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.5f, 0.1f, 1f), new Color(1f, 0.25f, 0.05f, 1f));
            main.gravityModifier = 2.2f;
            main.maxParticles = 300;

            var emission = _ps.emission;
            emission.rateOverTime = 0f; // burst-only via Emit()

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 2.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // straight up

            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(new Color(0.4f, 0.1f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f),
                        new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            _ps.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                new Material(Shader.Find("Sprites/Default"));
            _ps.Play();
        }

        private void SpawnBolt()
        {
            if (_bolt != null) Destroy(_bolt);
            if (_follow == null) return;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(120f, 320f);
            Vector3 ground = _follow.position +
                             new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);

            _bolt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _bolt.name = "SkyBolt";
            Destroy(_bolt.GetComponent<Collider>());
            float h = 260f;
            _bolt.transform.position = ground + Vector3.up * (h * 0.5f);
            _bolt.transform.rotation = Quaternion.Euler(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
            _bolt.transform.localScale = new Vector3(1.4f, h, 1.4f);
            var m = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 1f, 0.85f, 0.9f) };
            _bolt.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
    }
}
