using UnityEngine;

namespace RacingProject.VFX.Elemental
{
    /// <summary>
    /// Generates every texture the elemental system draws with, in code.
    ///
    /// Why generate instead of import: the ComfyUI library is whole-effect illustrations
    /// (one entire flame), which is the wrong shape of art for a particle emitter — see
    /// ART_UPGRADE_PLAN §2.1. What a particle system actually needs is atomic, tileable,
    /// alpha-correct shapes, and those are cheaper and more controllable to generate than
    /// to prompt for. Everything here is deterministic and cached.
    ///
    /// The important one is <see cref="FlameBook"/>: a looping flipbook of turbulent flame
    /// frames. A static sprite cannot look like fire no matter how it is tinted, because
    /// fire is defined by its motion — the shape must change every frame.
    /// </summary>
    public static class ElementalTextures
    {
        // ── deterministic value noise, periodic so flipbooks loop seamlessly ──────

        private static float Hash(int x, int y, int seed)
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695040888963407.GetHashCode();
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Value noise on a lattice that wraps at (px,py) — required for looping.</summary>
        private static float Noise(float x, float y, int px, int py, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;

            int x0 = ((xi % px) + px) % px, x1 = (x0 + 1) % px;
            int y0 = ((yi % py) + py) % py, y1 = (y0 + 1) % py;

            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed);
            float c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);

            float u = Smooth(xf), v = Smooth(yf);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Fbm(float x, float y, int px, int py, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int ppx = px, ppy = py;
            for (int i = 0; i < octaves; i++)
            {
                sum  += amp * Noise(x, y, ppx, ppy, seed + i * 71);
                norm += amp;
                x *= 2f; y *= 2f; ppx *= 2; ppy *= 2; amp *= 0.5f;
            }
            return sum / Mathf.Max(0.0001f, norm);
        }

        private static Texture2D New(int w, int h, bool mips = true)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, mips)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode  = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
        }

        // ── soft puff: the honest workhorse (smoke, dust, mist) ───────────────────

        private static Texture2D _puff;
        public static Texture2D Puff()
        {
            if (_puff != null) return _puff;
            const int S = 128;
            var tex = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Dist01(x, y, S);
                    // Squared falloff with a soft shoulder: hard enough to have presence,
                    // soft enough that overlapping puffs merge into a mass instead of
                    // reading as a bag of circles.
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return _puff = tex;
        }

        /// <summary>Puff with fBm bitten out of it — gives smoke and dust internal structure.</summary>
        private static Texture2D _noisePuff;
        public static Texture2D NoisePuff()
        {
            if (_noisePuff != null) return _noisePuff;
            const int S = 128;
            var tex = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Dist01(x, y, S);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    float n = Fbm(x / (float)S * 5f, y / (float)S * 5f, 5, 5, 991, 4);
                    a *= Mathf.Lerp(0.45f, 1f, n);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return _noisePuff = tex;
        }

        /// <summary>
        /// Bright elongated streak with a hot core — sparks, embers, droplets.
        ///
        /// Laid out HORIZONTALLY (head at u=0, tail at u=1) on purpose: Unity's stretched
        /// billboard maps the texture's U axis along the direction of travel. A vertically
        /// drawn streak gets stretched across its own narrow axis, which is what turns sparks
        /// into hard-edged shards.
        /// </summary>
        private static Texture2D _streak;
        public static Texture2D Streak()
        {
            if (_streak != null) return _streak;
            const int W = 128, H = 64;
            var tex = New(W, H);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float tx = x / (float)(W - 1);                       // 0 = head, 1 = tail
                    float dy = Mathf.Abs(y - (H - 1) * 0.5f) / (H * 0.5f);

                    // Round the head. Without this the shape is full-alpha at u=0, so the
                    // leading edge is a straight cut and every spark renders as a hard wedge.
                    const float Cap = 0.16f;
                    float cap = tx < Cap
                        ? Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((Cap - tx) / Cap, 2f)))
                        : 1f;

                    float width = Mathf.Lerp(1f, 0.12f, tx) * cap;       // taper to a point
                    float a = Mathf.Clamp01(1f - dy / Mathf.Max(0.001f, width));
                    a = Mathf.Pow(a, 2f) * Mathf.Clamp01(1f - tx * 0.9f);
                    px[y * W + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return _streak = tex;
        }

        /// <summary>
        /// Trail ribbon: opaque at the head, fading along U to nothing at the tail. Trails
        /// stretch one texture along the whole ribbon, so reusing a particle sprite here
        /// paints its silhouette across the ribbon and produces hard quads.
        /// </summary>
        private static Texture2D _ribbon;
        public static Texture2D Ribbon()
        {
            if (_ribbon != null) return _ribbon;
            const int W = 128, H = 16;
            var tex = New(W, H, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float tx = x / (float)(W - 1);
                    float dy = Mathf.Abs(y - (H - 1) * 0.5f) / (H * 0.5f);
                    float a = Mathf.Clamp01(1f - dy);
                    a = a * a * Mathf.Clamp01(1f - tx);
                    px[y * W + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px); tex.Apply(false);
            return _ribbon = tex;
        }

        /// <summary>Thin bright ring — shockwaves, splash rings, ground crackle.</summary>
        private static Texture2D _ring;
        public static Texture2D Ring()
        {
            if (_ring != null) return _ring;
            const int S = 128;
            var tex = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Dist01(x, y, S);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.20f);
                    a = a * a;
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return _ring = tex;
        }

        /// <summary>Leaf/petal blade — nature debris that reads as organic when it tumbles.</summary>
        private static Texture2D _leaf;
        public static Texture2D Leaf()
        {
            if (_leaf != null) return _leaf;
            const int S = 96;
            var tex = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)(S - 1), v = y / (float)(S - 1);
                    // Two mirrored parabolas make a pointed ellipse - a leaf silhouette.
                    float half = 0.42f * Mathf.Sin(Mathf.PI * v);
                    float a = Mathf.Abs(u - 0.5f) < half ? 1f : 0f;
                    // fade the tips and soften the edge
                    float edge = Mathf.Clamp01((half - Mathf.Abs(u - 0.5f)) / 0.06f);
                    a *= edge * Mathf.Clamp01(Mathf.Sin(Mathf.PI * v) * 1.4f);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return _leaf = tex;
        }

        // ── the flame flipbook ────────────────────────────────────────────────────

        private static Texture2D _flameBook;
        public const int FlameTiles = 8;   // 8x8 = 64 frames

        /// <summary>
        /// A looping 8×8 flipbook of flame frames. Each frame is a tapering flame mask
        /// eroded by upward-scrolling turbulence, so consecutive frames read as the flame
        /// licking and breaking up. The noise lattice wraps, so frame 63 flows into frame 0
        /// with no visible seam — a flipbook that pops on loop looks worse than no flipbook.
        /// </summary>
        public static Texture2D FlameBook()
        {
            if (_flameBook != null) return _flameBook;

            const int T = 64;                 // per-frame tile size
            int N = FlameTiles;
            int S = T * N;
            // No mipmaps: on a flipbook ATLAS, lower mips average across tile borders, so
            // neighbouring flames bleed into each other and the tile grid shows up as hard
            // rectangles over the effect.
            var tex = New(S, S, false);
            var px = new Color32[S * S];

            // Noise period along the scroll axis must divide the total scroll distance.
            const int PX = 4, PY = 8;
            float scrollPerFrame = PY / (float)(N * N);

            for (int f = 0; f < N * N; f++)
            {
                int tileX = (f % N) * T;
                int tileY = (f / N) * T;
                float scroll = f * scrollPerFrame;

                for (int y = 0; y < T; y++)
                    for (int x = 0; x < T; x++)
                    {
                        float u = x / (float)(T - 1);        // 0..1 across
                        float v = y / (float)(T - 1);        // 0..1 up

                        // Flame silhouette: widest low, pinching to a tip.
                        float width = Mathf.Lerp(0.42f, 0.05f, Mathf.Pow(v, 0.8f));
                        float radial = Mathf.Abs(u - 0.5f) / Mathf.Max(0.001f, width);
                        float shape = Mathf.Clamp01(1f - radial);

                        // Turbulence scrolls upward; stronger higher up, so the base stays
                        // solid and the tip shreds - which is how flame actually behaves.
                        float n = Fbm(u * PX, (v * PY) - scroll * PY, PX, PY, 4242, 4);
                        float erode = Mathf.Lerp(1f, n * 1.9f, Mathf.Pow(v, 0.7f));

                        float a = Mathf.Clamp01(shape * erode);
                        a *= Mathf.Clamp01(1f - Mathf.Pow(v, 3f));   // burn out at the top

                        // Every tile must reach zero alpha at its border. The flame is widest
                        // and most opaque at its base, which sits exactly on the tile edge —
                        // bilinear sampling then bleeds it into the neighbouring tile and the
                        // 8x8 grid prints itself over the effect as hard rectangles.
                        const float Gutter = 0.07f;
                        a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / Gutter));
                        a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) / Gutter));
                        a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / Gutter));
                        a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / Gutter));

                        a = Mathf.Pow(a, 1.35f);

                        // Luminance carries the heat ramp: white-hot core -> cooler edge.
                        // Colour comes from the particle gradient; this is the mask + core.
                        float core = Mathf.Clamp01((a - 0.55f) / 0.45f);
                        float lum = Mathf.Lerp(0.55f, 1f, core);

                        px[(tileY + y) * S + (tileX + x)] = new Color(lum, lum, lum, a);
                    }
            }

            tex.SetPixels32(px); tex.Apply(false);
            return _flameBook = tex;
        }

        private static float Dist01(int x, int y, int size)
        {
            float c = size * 0.5f;
            return Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c;
        }

        public static Texture2D Get(LayerTexture kind) => kind switch
        {
            LayerTexture.Puff      => Puff(),
            LayerTexture.NoisePuff => NoisePuff(),
            LayerTexture.Streak    => Streak(),
            LayerTexture.Ring      => Ring(),
            LayerTexture.Leaf      => Leaf(),
            LayerTexture.FlameBook => FlameBook(),
            LayerTexture.Ribbon    => Ribbon(),
            _                      => Puff(),
        };
    }
}
