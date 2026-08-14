using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>Painted cartoon sky gradient + drifting white cloud puff billboards.</summary>
    public class CartoonSkyEnvironment : MonoBehaviour
    {
        [SerializeField] private Vector3 _cloudCenter = new Vector3(90f, 0f, 25f);
        [SerializeField] private int _cloudCount = 42;   // a busy, friendly summer sky
        [SerializeField] private float _cloudDriftSpeed = 0.35f;

        // Theme palette (serialized so track builders can restyle the sky per scene —
        // Start() reapplies these, so a builder-set skybox is never lost at play time)
        [SerializeField] private Color _skyTint = new Color(0.42f, 0.66f, 0.98f);
        [SerializeField] private Color _groundTint = new Color(0.78f, 0.86f, 0.92f);
        [SerializeField] private float _atmosphereThickness = 0.75f;
        [SerializeField] private Color _ambientSky = new Color(0.55f, 0.72f, 0.92f);
        [SerializeField] private Color _ambientEquator = new Color(0.5f, 0.6f, 0.55f);
        [SerializeField] private Color _ambientGround = new Color(0.3f, 0.42f, 0.25f);

        /// <summary>Editor hook: retint the whole sky to a scene palette. Values persist
        /// on the component, so the runtime Start() rebuild uses them too.</summary>
        public void SetPalette(Color skyTint, Color groundTint, float atmosphere,
            Color ambientSky, Color ambientEquator, Color ambientGround)
        {
            _skyTint = skyTint;
            _groundTint = groundTint;
            _atmosphereThickness = atmosphere;
            _ambientSky = ambientSky;
            _ambientEquator = ambientEquator;
            _ambientGround = ambientGround;
            ApplySkyGradient();
        }

        private Transform _cloudRoot;
        private Material _cloudMat;

        private Transform _sunDisc;
        private Transform _balloonRoot;

        private void Start()
        {
            ApplySkyGradient();
            if (_cloudRoot == null) BuildClouds();
            BuildSunDisc();
            // Mountains/hills are Blender assets placed at build time by TrackSceneryKit.
            BuildBalloons();
        }

        /// <summary>Colorful hot-air balloons drifting and bobbing high over the circuit.</summary>
        private void BuildBalloons()
        {
            if (_balloonRoot != null) return;
            _balloonRoot = new GameObject("Balloons").transform;
            _balloonRoot.SetParent(transform, false);

            var colors = new[]
            {
                new Color(0.9f, 0.2f, 0.2f), new Color(1f, 0.75f, 0.15f),
                new Color(0.25f, 0.6f, 0.95f), new Color(0.55f, 0.85f, 0.35f), new Color(0.9f, 0.4f, 0.75f)
            };
            var rng = new System.Random(9);
            var basketMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.45f, 0.3f, 0.16f)
            };

            for (int i = 0; i < 5; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 150f + (float)rng.NextDouble() * 220f;
                var balloon = new GameObject($"Balloon_{i}");
                balloon.transform.SetParent(_balloonRoot, false);
                balloon.transform.localPosition = new Vector3(
                    Mathf.Cos(angle) * radius, 55f + (float)rng.NextDouble() * 35f, Mathf.Sin(angle) * radius);

                var envelope = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                envelope.name = "Envelope";
                Destroy(envelope.GetComponent<Collider>());
                envelope.transform.SetParent(balloon.transform, false);
                envelope.transform.localScale = new Vector3(9f, 10.5f, 9f);
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colors[i % colors.Length] };
                m.SetFloat("_Smoothness", 0.3f);
                envelope.GetComponent<MeshRenderer>().sharedMaterial = m;

                var basket = GameObject.CreatePrimitive(PrimitiveType.Cube);
                basket.name = "Basket";
                Destroy(basket.GetComponent<Collider>());
                basket.transform.SetParent(balloon.transform, false);
                basket.transform.localPosition = new Vector3(0f, -7.2f, 0f);
                basket.transform.localScale = new Vector3(2f, 1.6f, 2f);
                basket.GetComponent<MeshRenderer>().sharedMaterial = basketMat;
            }
        }

        /// <summary>Flat cartoon sun — bright disc + soft halo, always facing the camera.</summary>
        private void BuildSunDisc()
        {
            if (_sunDisc != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "SunDisc2D";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            // Opposite the sun light direction (50°, -35°), far out on the skyline.
            Vector3 dir = -(Quaternion.Euler(50f, -35f, 0f) * Vector3.forward);
            go.transform.position = dir * 520f + Vector3.up * 40f;
            go.transform.localScale = Vector3.one * 120f;

            // Sprites/Default, NOT URP/Unlit+_Surface: the transparent variant of the
            // URP shader got stripped from the phone build and the sun rendered as a
            // GIANT OPAQUE BLACK BILLBOARD across the sky (Boaz's device screenshot).
            // Sprites/Default is force-included in Graphics Settings — it can't strip.
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.renderQueue = 2900;
            mat.mainTexture = MakeSunTexture(128);
            mat.color = Color.white;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            _sunDisc = go.transform;
        }

        private static Texture2D MakeSunTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            float r = size * 0.5f;
            var px = new Color[size * size];
            var core = new Color(1f, 0.93f, 0.55f);
            var halo = new Color(1f, 0.82f, 0.4f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c) / r;
                    Color col;
                    if (d < 0.55f) col = new Color(core.r, core.g, core.b, 1f);          // hard 2D disc
                    else col = new Color(halo.r, halo.g, halo.b, Mathf.Clamp01(1f - (d - 0.55f) / 0.45f) * 0.35f);
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private float _cloudDriftAngle;

        private void Update()
        {
            // CLOUD DRIFT — assign the rotation, never accumulate it.
            //
            // This used to call _cloudRoot.Rotate(Vector3.up, ..., Space.World). The puffs
            // below carry NON-UNIFORM scale (sc*1.5, sc*0.55, sc), and a world-space rotation
            // through a non-uniformly-scaled chain makes Unity decompose a sheared matrix back
            // into position/rotation/scale every single frame. That decomposition is lossy, the
            // error compounds MULTIPLICATIVELY, and the saved scenes ended up with
            // CloudBillboards at scale 536 and every Cloud_* at 3.6e17 — white sprites the size
            // of the solar system, which is why the pirate island rendered as a blank white
            // screen and why the console filled with "Invalid worldAABB" (2026-08-06).
            //
            // Integrating a float and assigning localRotation cannot drift: the transform is
            // written, not multiplied.
            if (_cloudRoot != null)
            {
                _cloudDriftAngle = Mathf.Repeat(_cloudDriftAngle + _cloudDriftSpeed * Time.deltaTime, 360f);
                _cloudRoot.localRotation = Quaternion.Euler(0f, _cloudDriftAngle, 0f);
            }

            // Billboard the flat sun toward the camera so it always reads as a 2D sticker.
            if (_sunDisc != null && Camera.main != null)
                _sunDisc.rotation = Quaternion.LookRotation(_sunDisc.position - Camera.main.transform.position);

            // Balloons drift in a slow circle and bob individually.
            if (_balloonRoot != null)
            {
                _balloonRoot.Rotate(Vector3.up, 0.25f * Time.deltaTime, Space.World);
                for (int i = 0; i < _balloonRoot.childCount; i++)
                {
                    var b = _balloonRoot.GetChild(i);
                    var p = b.localPosition;
                    p.y += Mathf.Sin(Time.time * 0.35f + i * 1.7f) * 0.8f * Time.deltaTime;
                    b.localPosition = p;
                }
            }
        }

        public static CartoonSkyEnvironment EnsureInScene(Vector3? center = null)
        {
            var existing = FindAnyObjectByType<CartoonSkyEnvironment>();
            if (existing != null) return existing;

            var go = new GameObject("CartoonSky");
            var env = go.AddComponent<CartoonSkyEnvironment>();
            if (center.HasValue) env._cloudCenter = center.Value;
            env.ApplySkyGradient();
            env.BuildClouds();
            return env;
        }

        private void ApplySkyGradient()
        {
            var tex = new Texture2D(4, 128, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            // Bright cartoon day (per the art reference): vivid cyan sky, soft horizon.
            for (int y = 0; y < tex.height; y++)
            {
                float t = y / (float)(tex.height - 1);
                Color c = Color.Lerp(
                    new Color(0.42f, 0.72f, 0.98f),
                    new Color(0.2f, 0.55f, 0.95f),
                    Mathf.Pow(t, 0.75f));
                if (t < 0.08f)
                    c = Color.Lerp(new Color(0.65f, 0.88f, 1f), c, t / 0.08f);
                for (int x = 0; x < tex.width; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply();

            // "Skybox/Gradient" does not exist in Unity — the old fallback set an unused
            // property on the 6-sided shader, leaving the DEFAULT GREY sky. Procedural is
            // built-in and gives the vivid cartoon blue reliably.
            // Softer summer azure with a warm bright horizon — matches the reference photos.
            // DO NOT STEAL A SKY SOMEBODY ELSE SET (2026-08-07). This ran in Start(), so it
            // overwrote RenderSettings.skybox the instant Play began — which meant every
            // sky change made in the editor was erased before the first frame, and Boaz
            // correctly reported "the sky is grey and I don't see any effect". An editor
            // tool and a runtime component both owned one global, and the runtime one
            // always won because it ran last.
            //
            // Rule: if the scene already carries a deliberate RaceQuest sky, leave it alone
            // and only supply the ambient. This component still owns the sky in any scene
            // that has not been given one.
            var existing = RenderSettings.skybox;
            bool alreadyAuthored = existing != null && existing.shader != null &&
                                   existing.shader.name.StartsWith("RaceQuest/");
            if (!alreadyAuthored)
            {
                var skyMat = new Material(Shader.Find("Skybox/Procedural"));
                skyMat.SetColor("_SkyTint", _skyTint);
                skyMat.SetColor("_GroundColor", _groundTint);
                skyMat.SetFloat("_AtmosphereThickness", _atmosphereThickness);
                skyMat.SetFloat("_Exposure", 1.5f);
                skyMat.SetFloat("_SunSize", 0.045f);
                RenderSettings.skybox = skyMat;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            // Fog is owned by SceneMoodKit (depth cue) — never force it off here.
        }

        private void BuildClouds()
        {
            if (_cloudRoot != null) return;

            _cloudRoot = new GameObject("CloudBillboards").transform;
            _cloudRoot.SetParent(transform, false);
            _cloudRoot.position = _cloudCenter + Vector3.up * 85f;

            // same stripping-proof shader as the sun — clouds must survive the APK
            _cloudMat = new Material(Shader.Find("Sprites/Default"))
            {
                color = new Color(1f, 1f, 1f, 0.92f)
            };

            var rng = new System.Random(42);
            for (int i = 0; i < _cloudCount; i++)
            {
                float angle = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float radius = 60f + (float)rng.NextDouble() * 260f;
                float y = (float)(rng.NextDouble() * 45f - 5f);
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);

                var cloud = new GameObject($"Cloud_{i}");
                cloud.transform.SetParent(_cloudRoot, false);
                cloud.transform.localPosition = pos;

                // Big friendly cumulus — several fat puffs, brighter and larger than before.
                int puffs = 4 + rng.Next(0, 4);
                for (int p = 0; p < puffs; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    puff.name = $"Puff_{p}";
                    var col = puff.GetComponent<Collider>();
                    if (col != null)
                    {
                        if (Application.isPlaying) Destroy(col);
                        else DestroyImmediate(col);
                    }
                    puff.transform.SetParent(cloud.transform, false);
                    float sc = 8f + (float)rng.NextDouble() * 10f;
                    puff.transform.localScale = new Vector3(sc * 1.5f, sc * 0.55f, sc);
                    puff.transform.localPosition = new Vector3(
                        (float)(rng.NextDouble() * 10f - 5f),
                        (float)(rng.NextDouble() * 2.2f),
                        (float)(rng.NextDouble() * 7f - 3.5f));
                    puff.GetComponent<MeshRenderer>().sharedMaterial = _cloudMat;
                }
            }
        }
    }
}
