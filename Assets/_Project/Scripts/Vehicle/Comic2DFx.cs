using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// 2D COMIC LANGUAGE layer: hand-drawn-style splash bursts rendered as camera-facing
    /// sprites in the 3D world — the unified visual language pass. Procedural textures,
    /// zero assets:
    ///  • DRIFT → white star SPLASH bursts popping at the rear wheels
    ///  • DRAMA ZONE (90%+ speed) → small speed stars streaming off the body
    /// Each sprite pops in, overshoots, and fades — snappy cartoon timing.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class Comic2DFx : MonoBehaviour
    {
        private const int PoolSize = 18;
        private const float Life = 0.34f;

        private VehicleController _vc;
        private Transform[] _pool;
        private Material[] _mats;
        private float[] _born;
        private int _next;
        private float _nextDrift;
        private float _nextStar;
        private float _nextBrake;
        private float _nextHit;
        private Camera _cam;

        private void Start()
        {
            _vc = GetComponent<VehicleController>();
            // PRO SPRITES (Kenney Particle Pack) with procedural fallback
            var star = Resources.Load<Texture2D>("FX/star_07") ?? MakeStar(96, 7, 0.42f);
            var spark = Resources.Load<Texture2D>("FX/spark_04") ?? MakeStar(64, 4, 0.22f);

            _pool = new Transform[PoolSize];
            _mats = new Material[PoolSize];
            _born = new float[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "ComicFx_" + i;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(null);
                _mats[i] = MakeSpriteMat(i % 3 == 2 ? spark : star);
                go.GetComponent<MeshRenderer>().sharedMaterial = _mats[i];
                go.SetActive(false);
                _pool[i] = go.transform;
                _born[i] = -10f;
            }
        }

        private void LateUpdate()
        {
            if (_vc == null) return;
            if (_cam == null) _cam = Camera.main;

            // spawn: drift splashes at the rear wheels
            if (_vc.IsDrifting && Time.time >= _nextDrift && _vc.CurrentSpeed > 8f)
            {
                _nextDrift = Time.time + 0.22f;
                foreach (float sx in new[] { -1f, 1f })
                    Spawn(transform.TransformPoint(new Vector3(sx * 1.0f, 0.35f, -1.3f)),
                        Random.Range(0.9f, 1.4f), Color.white);
            }

            // spawn: BRAKE puffs — grey comic huffs at the front wheels under hard braking
            if (_vc.InputThrottle < -0.5f && _vc.CurrentSpeed > 12f && Time.time >= _nextBrake)
            {
                _nextBrake = Time.time + 0.16f;
                foreach (float sx in new[] { -1f, 1f })
                    Spawn(transform.TransformPoint(new Vector3(sx * 0.95f, 0.3f, 1.25f)),
                        Random.Range(0.5f, 0.8f), new Color(0.85f, 0.85f, 0.88f));
            }

            // spawn: drama-zone speed stars
            float maxSpeed = _vc.Data != null ? _vc.Data.maxSpeed : 91.67f;
            if (_vc.CurrentSpeed / maxSpeed > 0.9f && Time.time >= _nextStar)
            {
                _nextStar = Time.time + 0.12f;
                Spawn(transform.TransformPoint(new Vector3(Random.Range(-1f, 1f),
                        Random.Range(0.4f, 1.3f), Random.Range(-2.2f, -1.2f))),
                    Random.Range(0.35f, 0.6f), new Color(1f, 0.9f, 0.4f));
            }

            // animate: pop-overshoot-fade, always facing the camera
            for (int i = 0; i < PoolSize; i++)
            {
                float age = Time.time - _born[i];
                if (age > Life) { if (_pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false); continue; }
                float t = age / Life;
                float pop = t < 0.3f ? Mathf.SmoothStep(0f, 1.15f, t / 0.3f)
                                     : Mathf.Lerp(1.15f, 0.9f, (t - 0.3f) / 0.7f);
                _pool[i].localScale = Vector3.one * (_pool[i].localScale.x < 0.01f ? 0.01f : 1f) *
                                      (pop * _mats[i].GetFloat("_RqBaseSize"));
                if (_cam != null)
                    _pool[i].rotation = Quaternion.LookRotation(_pool[i].position - _cam.transform.position);
                var c = _mats[i].GetColor("_BaseColor");
                c.a = 1f - t * t;
                _mats[i].SetColor("_BaseColor", c);
            }
        }

        /// <summary>COLLISION → comic star burst at the impact point (2D language pass).</summary>
        private void OnCollisionEnter(Collision c)
        {
            if (Time.time < _nextHit || c.relativeVelocity.magnitude < 8f) return;
            _nextHit = Time.time + 0.35f; // no star spam while scraping a wall
            Vector3 at = c.contactCount > 0 ? c.GetContact(0).point + Vector3.up * 0.4f
                                            : transform.position + Vector3.up * 0.8f;
            float k = Mathf.Clamp01((c.relativeVelocity.magnitude - 8f) / 18f);
            Spawn(at, Mathf.Lerp(1.2f, 2.2f, k), Color.white);
            Spawn(at + Random.insideUnitSphere * 0.5f, Mathf.Lerp(0.7f, 1.2f, k),
                new Color(1f, 0.9f, 0.35f));
            if (k > 0.4f)
                Spawn(at + Random.insideUnitSphere * 0.7f, 0.9f, new Color(1f, 0.55f, 0.2f));
        }

        private void Spawn(Vector3 pos, float size, Color tint)
        {
            int i = _next; _next = (_next + 1) % PoolSize;
            _pool[i].position = pos;
            _pool[i].gameObject.SetActive(true);
            _born[i] = Time.time;
            _mats[i].SetFloat("_RqBaseSize", size);
            tint.a = 1f;
            _mats[i].SetColor("_BaseColor", tint);
            _pool[i].Rotate(0f, 0f, Random.Range(0f, 360f));
        }

        private static Material MakeSpriteMat(Texture2D tex)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            m.mainTexture = tex;
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            m.SetFloat("_RqBaseSize", 1f);
            return m;
        }

        /// <summary>Comic star/burst with a dark outline ring — reads as a 2D sticker.</summary>
        private static Texture2D MakeStar(int size, int spikes, float inner)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[size * size];
            Vector2 c = new Vector2(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - c;
                float r = d.magnitude / (size / 2f);
                float a = Mathf.Atan2(d.y, d.x);
                // star radius modulated by angle
                float edge = Mathf.Lerp(inner, 1f, Mathf.Abs(Mathf.Sin(a * spikes * 0.5f)));
                float body = Mathf.Clamp01((edge - r) * size * 0.25f);
                float outline = Mathf.Clamp01((edge - r + 0.09f) * size * 0.25f) - body;
                var col = new Color(1f, 1f, 1f, body) ;
                if (outline > 0.01f) col = new Color(0.08f, 0.07f, 0.1f, outline * 0.95f);
                px[y * size + x] = col;
            }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }
    }
}
