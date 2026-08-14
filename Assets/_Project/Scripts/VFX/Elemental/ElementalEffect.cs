using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RacingProject.VFX.Elemental
{
    /// <summary>
    /// Builds and drives one complete elemental effect — every layer, its light, and any
    /// procedural geometry — from an <see cref="ElementalRecipe"/>, entirely in code.
    ///
    /// The layering is the point. A single ParticleSystem can express exactly one behaviour,
    /// but an element is several at once on different timescales: fire is a fast white core,
    /// a slower flame body, smoke that outlives both, embers that ignore the airflow, and a
    /// light that wavers. Stack those and it reads as fire; use one and it reads as orange
    /// dots, which is what this system did before 2026-08-04.
    ///
    /// <see cref="Advance"/> keeps time explicitly rather than reading Time.deltaTime, so the
    /// preview recorder can step the light and the bolts frame-accurately outside play mode.
    /// </summary>
    public class ElementalEffect : MonoBehaviour
    {
        private ElementalRecipe _recipe;
        private readonly List<ParticleSystem> _layers = new List<ParticleSystem>();
        private Light _light;
        private LightningBolts _bolts;

        private float _time;
        private float _intensity = 1f;
        private float _baseLightIntensity;

        public IReadOnlyList<ParticleSystem> Layers => _layers;

        // ── construction ─────────────────────────────────────────────────────────

        public static ElementalEffect Spawn(ElementType type, Vector3 pos, Transform parent = null)
        {
            var go = new GameObject("Elemental_" + type);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var fx = go.AddComponent<ElementalEffect>();
            fx.Apply(ElementalPresets.For(type));
            return fx;
        }

        /// <summary>One-shot burst that cleans itself up.</summary>
        public static void Burst(ElementType type, Vector3 pos, float scale = 1f)
        {
            var fx = Spawn(type, pos);
            float longest = 0f;
            foreach (var ps in fx._layers)
            {
                var main = ps.main;
                main.loop = false;
                longest = Mathf.Max(longest, main.startLifetime.constantMax + main.startDelay.constantMax);
                ps.Play();
            }
            if (scale != 1f) fx.transform.localScale = Vector3.one * scale;
            Destroy(fx.gameObject, longest + 0.5f);
        }

        public void Apply(ElementalRecipe recipe)
        {
            _recipe = recipe;
            Build();
        }

        public void Play()  { foreach (var ps in _layers) ps.Play(); }
        public void Stop()  { foreach (var ps in _layers) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); }

        /// <summary>Live 0..1 drive — drift strength, speed, charge. Scales every layer at once.</summary>
        public void SetIntensity(float t)
        {
            _intensity = Mathf.Clamp01(t);
            for (int i = 0; i < _layers.Count; i++)
            {
                var em = _layers[i].emission;
                em.rateOverTime = _recipe.layers[i].rate * _intensity;
            }
            if (_bolts != null) _bolts.SetIntensity(_intensity);
        }

        private void Update() => Advance(Time.deltaTime, false);

        /// <summary>
        /// Step the effect. <paramref name="simulateParticles"/> is for the editor recorder —
        /// in play mode the particle systems tick themselves and stepping them here would
        /// double their speed.
        /// </summary>
        public void Advance(float dt, bool simulateParticles)
        {
            _time += dt;

            if (_light != null && _recipe.lightFlicker > 0f)
            {
                // Two detuned sines beat against each other, so the waver never repeats on an
                // obvious period. Cheaper and steadier than Random, and deterministic — which
                // the recorder needs.
                float f = _recipe.lightFlickerHz;
                float w = Mathf.Sin(_time * f * Mathf.PI * 2f) * 0.6f
                        + Mathf.Sin(_time * f * 2.37f * Mathf.PI * 2f) * 0.4f;
                float k = 1f - _recipe.lightFlicker * (0.5f - w * 0.5f);
                _light.intensity = _baseLightIntensity * Mathf.Max(0f, k) * _intensity;
            }

            if (_bolts != null) _bolts.Advance(_time);

            if (simulateParticles)
                foreach (var ps in _layers)
                    ps.Simulate(dt, false, false, true);
        }

        // ── build ────────────────────────────────────────────────────────────────

        private void Build()
        {
            foreach (Transform c in transform)
                if (Application.isPlaying) Destroy(c.gameObject); else DestroyImmediate(c.gameObject);
            _layers.Clear();

            if (_recipe.layers != null)
                foreach (var layer in _recipe.layers)
                    _layers.Add(BuildLayer(layer));

            if (_recipe.lightRange > 0f)
            {
                var lgo = new GameObject("Light");
                lgo.transform.SetParent(transform, false);
                lgo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                _light = lgo.AddComponent<Light>();
                _light.type      = LightType.Point;
                _light.color     = _recipe.lightColor;
                _light.range     = _recipe.lightRange;
                _light.intensity = _baseLightIntensity = _recipe.lightIntensity;
                _light.shadows   = LightShadows.None;   // mobile budget
            }

            if (_recipe.bolts)
            {
                var bgo = new GameObject("Bolts");
                bgo.transform.SetParent(transform, false);
                _bolts = bgo.AddComponent<LightningBolts>();
                _bolts.Init(_recipe);
            }
        }

        private ParticleSystem BuildLayer(LayerConfig L)
        {
            var go = new GameObject("Layer_" + (string.IsNullOrEmpty(L.name) ? "unnamed" : L.name));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, L.yOffset, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime   = Range(L.lifetime, L.lifetimeVar);
            main.startSpeed      = Range(L.speed, L.speedVar);
            main.startSize       = Range(L.startSize, L.sizeVar);
            main.startDelay      = L.startDelay;
            main.gravityModifier = L.gravity;
            main.maxParticles    = 400;
            main.startRotation   = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            // Colour lives in the gradient; brightness lives here, because Gradient clamps to
            // 1.0 and bloom only triggers above it.
            float g = Mathf.Max(1f, L.glow);
            main.startColor = new Color(g, g, g, 1f);

            var emission = ps.emission;
            emission.rateOverTime = L.rate;
            if (L.burst > 0)
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)L.burst) });

            ConfigureShape(ps, L);

            // ── colour over life: three stops so heat can actually ramp ───────────
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(L.c0, 0f),
                        new GradientColorKey(L.c1, 0.45f),
                        new GradientColorKey(L.c2, 1f) },
                new[] { new GradientAlphaKey(L.a0, 0f),
                        new GradientAlphaKey(L.a1, 0.4f),
                        new GradientAlphaKey(L.a2, 1f) });
            col.color = grad;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.5f, Mathf.Max(0.001f, L.sizeCurveMid)),
                new Keyframe(1f, Mathf.Max(0.001f, L.sizeCurveEnd))));

            if (L.turbulence > 0.001f)
            {
                var noise = ps.noise;
                noise.enabled     = true;
                noise.strength    = L.turbulence;
                noise.frequency   = L.turbFrequency > 0f ? L.turbFrequency : 0.5f;
                noise.scrollSpeed = L.turbScroll;
                noise.damping     = false;
                noise.octaveCount = 2;
            }

            if (Mathf.Abs(L.orbital) > 0.001f || Mathf.Abs(L.radialOut) > 0.001f || L.drag > 0.001f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space   = ParticleSystemSimulationSpace.Local;
                vel.orbitalY = L.orbital;
                vel.radial   = L.radialOut;
            }

            if (L.drag > 0.001f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.dampen  = 0f;
                limit.drag    = L.drag;
            }

            if (Mathf.Abs(L.rotSpeed) > 0.001f)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = Range(L.rotSpeed * Mathf.Deg2Rad, L.rotVar * Mathf.Deg2Rad);
            }

            if (L.flipbook)
            {
                var tsa = ps.textureSheetAnimation;
                tsa.enabled  = true;
                tsa.numTilesX = ElementalTextures.FlameTiles;
                tsa.numTilesY = ElementalTextures.FlameTiles;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.cycleCount = Mathf.Max(1, Mathf.RoundToInt(L.flipbookCycles));
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);   // desync particles
            }

            ConfigureRenderer(ps, L);
            ps.Play();
            return ps;
        }

        private static void ConfigureShape(ParticleSystem ps, LayerConfig L)
        {
            var shape = ps.shape;
            shape.enabled = true;
            switch (L.shape)
            {
                case LayerShape.Cone:
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle     = L.coneAngle;
                    shape.radius    = Mathf.Max(0.01f, L.radius);
                    shape.rotation  = new Vector3(-90f, 0f, 0f);   // point up
                    break;
                case LayerShape.Disc:
                    shape.shapeType    = ParticleSystemShapeType.Circle;
                    shape.radius       = Mathf.Max(0.01f, L.radius);
                    shape.radiusThickness = 1f;
                    shape.rotation     = new Vector3(90f, 0f, 0f);  // flat on the ground
                    break;
                case LayerShape.Ring:
                    shape.shapeType    = ParticleSystemShapeType.Circle;
                    shape.radius       = Mathf.Max(0.01f, L.radius);
                    shape.radiusThickness = 0f;                     // edge only
                    shape.rotation     = new Vector3(90f, 0f, 0f);
                    break;
                default:
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius    = Mathf.Max(0.01f, L.radius);
                    break;
            }
        }

        private static void ConfigureRenderer(ParticleSystem ps, LayerConfig L)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();

            if (L.stretch > 0f)
            {
                r.renderMode    = ParticleSystemRenderMode.Stretch;
                r.lengthScale   = L.stretch;
                r.velocityScale = 0f;
            }
            else if (L.shape == LayerShape.Disc || L.shape == LayerShape.Ring)
            {
                // Ground layers must lie flat, or the "pool of light" reads as a billboard
                // standing up out of the floor.
                r.renderMode  = ParticleSystemRenderMode.HorizontalBillboard;
            }
            else
            {
                r.renderMode = ParticleSystemRenderMode.Billboard;
                // Only meaningful for billboards. Forcing it on a HorizontalBillboard fights
                // the flat-to-ground orientation those layers exist for.
                r.alignment = ParticleSystemRenderSpace.View;
            }

            r.sortMode  = ParticleSystemSortMode.YoungestInFront;
            // Elemental trails sit at the rear wheels, i.e. directly under a chase camera.
            // Without a screen-space ceiling a single flame near the lens fills the frame.
            RacingProject.VFX.VfxScreenClamp.Apply(r);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows    = false;
            r.material  = MakeMaterial(L);

            if (L.trail)
            {
                var trails = ps.trails;
                trails.enabled       = true;
                trails.mode          = ParticleSystemTrailMode.PerParticle;
                trails.lifetime      = new ParticleSystem.MinMaxCurve(Mathf.Max(0.05f, L.trailTime));
                trails.widthOverTrail= new ParticleSystem.MinMaxCurve(Mathf.Max(0.01f, L.trailWidth),
                                        new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
                trails.inheritParticleColor = true;
                trails.dieWithParticles     = true;
                trails.textureMode          = ParticleSystemTrailTextureMode.Stretch;

                // A trail stretches ONE texture along the entire ribbon. Reusing the particle
                // sprite here paints its silhouette across the ribbon, which is what produced
                // the hard shards. Ribbon() is drawn for exactly this mapping.
                var trailLayer = L;
                trailLayer.texture = LayerTexture.Ribbon;
                r.trailMaterial = MakeMaterial(trailLayer);
            }
        }

        private static Material MakeMaterial(LayerConfig L)
        {
            var tex = ElementalTextures.Get(L.texture);

            // URP's particle shader is the only one here that exposes blend mode. An earlier
            // version set "_BlendMode" on Sprites/Default, which has no such property, so
            // `additive` was silently a no-op and nothing ever glowed.
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                      ?? Shader.Find("Sprites/Default");

            var mat = new Material(shader) { mainTexture = tex, hideFlags = HideFlags.HideAndDontSave };

            if (shader.name.StartsWith("Universal"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(L.additive ? BlendMode.One
                                                            : BlendMode.OneMinusSrcAlpha));
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            return mat;
        }

        private static ParticleSystem.MinMaxCurve Range(float v, float var)
            => var <= 0.0001f ? new ParticleSystem.MinMaxCurve(v)
                              : new ParticleSystem.MinMaxCurve(Mathf.Max(0f, v - var), v + var);
    }
}
