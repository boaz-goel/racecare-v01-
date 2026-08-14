using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Procedural textures for the pro racing wheel (Boaz 2026-07-24: "high-quality
    /// racing wheel with a texture, gold rim with text"). Everything is generated in
    /// code — no image assets, no fonts — so the wheel look ships inside the APK the
    /// same way the procedural mesh does. Built once, cached for every car.
    /// </summary>
    public static class WheelTextures
    {
        private static Texture2D _tread, _rim, _sidewall;

        /// <summary>Tread strip: dark rubber with lateral grooves + two rain channels.
        /// Tiled ~40× around the tread (u = angle, v = across the width).</summary>
        public static Texture2D Tread()
        {
            if (_tread != null) return _tread;
            const int W = 32, H = 64;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (W - 1);
                    float shade = 0.105f;
                    // lateral groove cutting across the tread once per tile
                    if (u > 0.42f && u < 0.58f) shade = 0.055f;
                    // two circumferential rain channels
                    if (Mathf.Abs(v - 0.30f) < 0.045f || Mathf.Abs(v - 0.70f) < 0.045f) shade = 0.05f;
                    // faint block edges so the rubber reads as moulded, not painted
                    if (u < 0.04f || u > 0.96f) shade *= 0.8f;
                    byte b = (byte)(shade * 255f);
                    px[y * W + x] = new Color32(b, b, (byte)(b + 2), 255);
                }
            }
            _tread = Make(px, W, H, TextureWrapMode.Repeat);
            return _tread;
        }

        /// <summary>Gold racing rim, planar polar map: twin-spoke pattern in dark
        /// gunmetal over metallic gold, bolt circle, gold centre cap.</summary>
        public static Texture2D GoldRim()
        {
            if (_rim != null) return _rim;
            const int S = 256;
            var gold = new Color(0.85f, 0.66f, 0.22f);
            var goldDeep = new Color(0.62f, 0.45f, 0.12f);
            var dark = new Color(0.09f, 0.09f, 0.10f);
            var px = new Color32[S * S];
            const int Spokes = 7;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S - 0.5f, dy = (y + 0.5f) / S - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;   // 0 centre → 1 rim edge
                    float ang = Mathf.Atan2(dy, dx);
                    Color c;
                    if (r > 0.94f) c = goldDeep;                      // outer lip
                    else if (r < 0.16f) c = gold;                     // centre cap
                    else if (r < 0.22f) c = dark;                     // cap surround
                    else if (r < 0.34f && Mathf.Repeat(ang * Mathf.Rad2Deg + 360f, 360f / Spokes) < 10f)
                        c = dark;                                     // bolt heads on the bolt circle
                    else
                    {
                        // twin spokes: gold blades, dark windows between them
                        float blade = Mathf.Abs(Mathf.Sin(ang * Spokes));
                        c = blade > 0.42f ? dark : (blade > 0.34f ? goldDeep : gold);
                    }
                    px[y * S + x] = c;
                }
            }
            _rim = Make(px, S, S, TextureWrapMode.Clamp);
            return _rim;
        }

        /// <summary>Sidewall lettering strip (u = once around the ring): black rubber
        /// band with white "RACEQUEST RACING" repeated twice, gold dot separators —
        /// classic pro-tire branding.</summary>
        public static Texture2D SidewallText()
        {
            if (_sidewall != null) return _sidewall;
            const int W = 1024, H = 64;
            var px = new Color32[W * H];
            var black = new Color32(14, 14, 15, 255);
            for (int i = 0; i < px.Length; i++) px[i] = black;

            const string Text = "RACEQUEST RACING";
            const int Repeats = 2;
            const int Cell = 6, GlyphH = 7, ScaleXY = 4;             // 5×7 font, 4px scale
            int textW = Text.Length * Cell * ScaleXY;
            int yOff = (H - GlyphH * ScaleXY) / 2;
            var white = new Color32(235, 235, 235, 255);
            var goldDot = new Color32(217, 168, 56, 255);

            for (int rep = 0; rep < Repeats; rep++)
            {
                int xStart = rep * (W / Repeats) + (W / Repeats - textW) / 2;
                for (int ci = 0; ci < Text.Length; ci++)
                {
                    uint[] glyph = Glyph(Text[ci]);
                    if (glyph == null) continue;
                    for (int gy = 0; gy < GlyphH; gy++)
                        for (int gx = 0; gx < 5; gx++)
                        {
                            if ((glyph[gy] & (1u << (4 - gx))) == 0) continue;
                            for (int sy = 0; sy < ScaleXY; sy++)
                                for (int sx = 0; sx < ScaleXY; sx++)
                                {
                                    int x = (xStart + ci * Cell * ScaleXY + gx * ScaleXY + sx) & (W - 1);
                                    // glyph rows are top-down; texture rows are bottom-up
                                    int y = yOff + (GlyphH - 1 - gy) * ScaleXY + sy;
                                    px[y * W + x] = white;
                                }
                        }
                }
                // gold dot separator halfway between the two arcs of text
                int dotX = rep * (W / Repeats) + (W / Repeats + textW) / 2 + (W / Repeats - textW) / 4;
                for (int dy = -5; dy <= 5; dy++)
                    for (int dx = -5; dx <= 5; dx++)
                        if (dx * dx + dy * dy <= 25)
                            px[(H / 2 + dy) * W + ((dotX + dx) & (W - 1))] = goldDot;
            }

            _sidewall = Make(px, W, H, TextureWrapMode.Repeat);
            return _sidewall;
        }

        private static Texture2D Make(Color32[] px, int w, int h, TextureWrapMode wrap)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                name = "RqWheelTex",
            };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>5×7 pixel font — only the glyphs the sidewall needs. Each uint is a
        /// row, top row first, bit 4 = leftmost column.</summary>
        private static uint[] Glyph(char c) => c switch
        {
            'R' => new uint[] { 0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001 },
            'A' => new uint[] { 0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001 },
            'C' => new uint[] { 0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110 },
            'E' => new uint[] { 0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111 },
            'Q' => new uint[] { 0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101 },
            'U' => new uint[] { 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110 },
            'S' => new uint[] { 0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110 },
            'T' => new uint[] { 0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100 },
            'I' => new uint[] { 0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110 },
            'N' => new uint[] { 0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001 },
            'G' => new uint[] { 0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01111 },
            _ => null, // space and anything unknown stays blank rubber
        };
    }
}
