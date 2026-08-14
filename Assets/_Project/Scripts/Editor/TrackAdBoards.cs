using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// In-world sponsor boards for the concrete track walls — six fictional brands
    /// from the RaceQuest universe, each a bold two-color panel with a simple icon
    /// (readable at racing speed; no text, so no font dependencies). Textures are
    /// generated once and saved as PNG assets under Art/Ads.
    /// </summary>
    public static class TrackAdBoards
    {
        private const string Dir = "Assets/_Project/Art/Ads";
        private static readonly Material[] _mats = new Material[6];

        // brand palettes: bg, icon, trim — drawn from the game palette family
        private static readonly (Color bg, Color icon, Color trim)[] Brands =
        {
            (new Color(0.13f, 0.62f, 0.68f), Color.white, new Color(1f, 0.78f, 0.32f)),      // LAGOON TYRES: teal + white tire ring
            (new Color(1f, 0.78f, 0.32f), new Color(1f, 0.32f, 0.26f), Color.white),          // SOL COLA: gold + coral disc, wave
            (new Color(0.16f, 0.5f, 0.27f), new Color(1f, 0.82f, 0.05f), Color.white),        // BANANA GARAGE: green + yellow crescent
            (new Color(0.86f, 0.2f, 0.16f), Color.white, new Color(0.1f, 0.06f, 0.14f)),      // KERB KING: red + white checker
            (new Color(0.16f, 0.09f, 0.22f), new Color(1f, 0.78f, 0.32f), Color.white),       // VOLT: plum + gold bolt
            (Color.white, new Color(1f, 0.32f, 0.26f), new Color(0.16f, 0.09f, 0.22f)),       // RQ LEAGUE: white + coral slash
        };

        public static Material GetMaterial(int index)
        {
            int i = ((index % 6) + 6) % 6;
            if (_mats[i] != null) return _mats[i];
            var tex = EnsureTexture(i);
            // unlit: boards stay punchy in shade and fog, like stadium ads
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            { mainTexture = tex };
            m.SetTexture("_BaseMap", tex);
            _mats[i] = m;
            return m;
        }

        private static Texture2D EnsureTexture(int brand)
        {
            string path = $"{Dir}/ad_{brand}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(Dir))
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Ads");

            const int W = 256, H = 96;
            var (bg, icon, trim) = Brands[brand];
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];

            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = bg;
                float u = x / (float)W, v = y / (float)H;
                float cxN = (u - 0.5f) * (W / (float)H); // aspect-corrected x from center
                float cyN = v - 0.5f;
                float d = Mathf.Sqrt(cxN * cxN + cyN * cyN);

                switch (brand)
                {
                    case 0: // tire ring + small gold hub dot
                        if (d > 0.22f && d < 0.34f) c = icon;
                        else if (d < 0.07f) c = trim;
                        break;
                    case 1: // disc + white wave band across
                        if (d < 0.26f) c = icon;
                        if (Mathf.Abs(cyN - 0.16f * Mathf.Sin(u * 14f)) < 0.045f) c = trim;
                        break;
                    case 2: // banana crescent: big circle minus offset circle
                        float d2 = Mathf.Sqrt((cxN - 0.1f) * (cxN - 0.1f) + (cyN - 0.12f) * (cyN - 0.12f));
                        if (d < 0.3f && d2 > 0.26f) c = icon;
                        break;
                    case 3: // checker block center
                        if (Mathf.Abs(cxN) < 0.34f && Mathf.Abs(cyN) < 0.3f)
                            c = ((int)(u * 8) + (int)(v * 3)) % 2 == 0 ? icon : trim;
                        break;
                    case 4: // lightning bolt: two offset diagonals
                        float bolt = cxN + (cyN > 0f ? 0.12f : -0.12f);
                        if (Mathf.Abs(bolt + cyN * 0.55f) < 0.07f && Mathf.Abs(cyN) < 0.36f) c = icon;
                        break;
                    default: // diagonal slash + dot — the league mark
                        if (Mathf.Abs(cxN + cyN * 1.1f) < 0.08f) c = icon;
                        if (Mathf.Sqrt((cxN - 0.42f) * (cxN - 0.42f) + (cyN + 0.22f) * (cyN + 0.22f)) < 0.09f)
                            c = trim;
                        break;
                }

                // border frame all around
                if (u < 0.03f || u > 0.97f || v < 0.07f || v > 0.93f) c = trim;
                px[y * W + x] = c;
            }

            tex.SetPixels32(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
