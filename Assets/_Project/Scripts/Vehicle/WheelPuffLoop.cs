using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// CUTE PUFF ILLUSION (Boaz): tiny white cartoon puffs looping between the wheels
    /// and the road — the classic "rolling on little clouds" cartoon trick. Four mini
    /// emitters ride the wheel contact points; puff rate follows speed. Cosmetic only.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class WheelPuffLoop : MonoBehaviour
    {
        private VehicleController _vc;
        private Transform _visualsRoot;
        private ParticleSystem[] _puffs;
        private Transform[] _wheels;
        private static Texture2D _puffTex;

        private void Start()
        {
            _vc = GetComponent<VehicleController>();

            // Same reasoning as WheelDustVFX: four per-wheel puff systems on each of twelve
            // bots is detail no one can see, built in the one frame that measured 333 ms
            // on-device — during the countdown, just before the player has to react.
            if (RacingProject.VFX.VfxDetail.IsDistantCar(gameObject)) { enabled = false; return; }

            _visualsRoot = transform.Find("WheelVisuals");
            if (_visualsRoot == null) { enabled = false; return; }

            int n = Mathf.Min(4, _visualsRoot.childCount);
            _puffs = new ParticleSystem[n];
            _wheels = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                _wheels[i] = _visualsRoot.GetChild(i);
                var go = new GameObject("WheelPuff_" + i);
                go.transform.SetParent(transform, false);
                _puffs[i] = BuildPuffSystem(go);
            }
        }

        private ParticleSystem BuildPuffSystem(GameObject go)
        {
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 1f, 1f, 0.95f), new Color(0.93f, 0.95f, 1f, 0.9f));
            main.gravityModifier = -0.06f;
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;

            // classic cartoon pop: grow fast, hold, shrink to nothing
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1.1f),
                new Keyframe(0.6f, 0.95f), new Keyframe(1f, 0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.8f, 0.5f),
                        new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Sprites/Default")) { mainTexture = PuffTex() };
            renderer.sortingFudge = -10f;
            ps.Play();
            return ps;
        }

        private static Texture2D PuffTex()
        {
            if (_puffTex != null) return _puffTex;
            const int S = 64;
            _puffTex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[S * S];
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // three overlapping mini-lobes = a tiny cartoon cloud, not a plain dot
                float a = 0f;
                a = Mathf.Max(a, 1f - Vector2.Distance(new Vector2(x, y), c + new Vector2(-8f, -3f)) / 16f);
                a = Mathf.Max(a, 1f - Vector2.Distance(new Vector2(x, y), c + new Vector2(8f, -3f)) / 15f);
                a = Mathf.Max(a, 1f - Vector2.Distance(new Vector2(x, y), c + new Vector2(0f, 6f)) / 18f);
                px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a) * Mathf.Clamp01(a));
            }
            _puffTex.SetPixels32(px);
            _puffTex.Apply();
            return _puffTex;
        }

        private void LateUpdate()
        {
            if (_puffs == null || _vc == null) return;
            float maxMs = _vc.Data != null && _vc.Data.maxSpeed > 1f ? _vc.Data.maxSpeed : 80f;
            float speed01 = Mathf.Clamp01(_vc.CurrentSpeed / maxMs);
            bool rolling = _vc.CurrentSpeed > 2.5f && _vc.GroundedWheelCount >= 2;
            float rate = rolling ? Mathf.Lerp(2f, 16f, speed01) : 0f;

            for (int i = 0; i < _puffs.Length; i++)
            {
                if (_puffs[i] == null || _wheels[i] == null) continue;
                // sit at the contact patch: wheel hub minus roughly one radius
                _puffs[i].transform.position = _wheels[i].position + Vector3.down * 0.42f;
                var em = _puffs[i].emission;
                em.rateOverTime = rate;
            }
        }
    }
}
