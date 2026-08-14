using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// The ART_DIRECTION §1.1 locked palette, in code, for the first time.
    ///
    /// Audited 2026-08-11: the four hand-built track builders held **62 hardcoded
    /// `new Color(...)` literals between them and zero references to the palette**.
    /// Every builder independently reached for "desert-ish", which is the mechanical
    /// reason the tracks are indistinguishable from one another. The palette was never
    /// wired to anything — it lived only in a markdown table.
    ///
    /// A world does NOT get its own colour set (TERRAIN §3.6: "the temptation with a
    /// theme system is to give every theme its own colour set; the result is an asset
    /// dump"). It gets its own <see cref="World"/> — a hue family DERIVED from these
    /// constants. Restraint is what makes it look authored.
    /// </summary>
    public static class RacingPalette
    {
        // ── §1.1, the locked eight ───────────────────────────────────────────────
        public static readonly Color PlumCarbon      = Hex("#14101F"); // dominant, deepest
        public static readonly Color PanelIndigo     = Hex("#231A38"); // mid surfaces, track body
        public static readonly Color ElectricViolet  = Hex("#8A5CFF"); // MEANING: interactive / focus
        public static readonly Color XenonWhite      = Hex("#F5F0FF"); // brightest highlight, never #FFF
        public static readonly Color IgnitionMagenta = Hex("#FF1F6B"); // MEANING: player, boost, CTA
        public static readonly Color AfterburnAmber  = Hex("#FF8A00"); // MEANING: speed, boost core
        public static readonly Color RedlineLime     = Hex("#C6FF3D"); // MEANING: live / positive / GO
        public static readonly Color NearBlack       = Hex("#0B0812"); // void, outline shadow
        public static readonly Color SlateHaze       = Hex("#6E6288"); // labels, disabled, neutral
        public static readonly Color ShadowCool      = Hex("#1F1830"); // §"shadows are coloured, never black"

        /// <summary>The four hues §1.2 reserves. Scenery painted in one of these is a
        /// bug: players drive at these colours, so a magenta rock is a false signal.</summary>
        public static readonly Color[] MeaningHues =
            { ElectricViolet, IgnitionMagenta, AfterburnAmber, RedlineLime };

        /// <summary>
        /// One world's hue family. Everything a track paints comes from here, so a
        /// track can be told from its neighbour by colour alone (TRACK_QUALITY_BAR A6)
        /// without any of them leaving the locked palette.
        /// </summary>
        public readonly struct World
        {
            public readonly Color Ground;     // the road-side floor
            public readonly Color Structure;  // rock, walls, the mass of the frame
            public readonly Color Verge;      // runoff / shoulder — must differ in VALUE from Ground
            public readonly Color Fog;        // and the sky target: the lightest value in frame
            public readonly Color SunKey;     // §1.3 cool key; emissives do the warming
            public readonly Color RimWarm;    // the hot accent that low light leaves on edges

            public World(Color ground, Color structure, Color verge, Color fog, Color sunKey, Color rimWarm)
            { Ground = ground; Structure = structure; Verge = verge; Fog = fog; SunKey = sunKey; RimWarm = rimWarm; }
        }

        /// <summary>
        /// VULTURE PASS — Wadi Rum at sunrise (Docs/Briefs/VulturePass.md).
        ///
        /// Boaz, 2026-08-11: "a romantic pink-orange sunrise". It is a better fit than
        /// the dusk this started as, and for a structural reason: at sunrise the sun has
        /// not reached the canyon floor yet, so the ground still holds COLD NIGHT SHADOW
        /// while the sky is already warm and only the top of the wall is lit. That is
        /// ART_DIRECTION §1.3's "cool world, hot accents" in its purest form — the
        /// contrast is real light behaviour, not a colour grade.
        ///
        /// The pink is deliberately PALE. Ignition Magenta #FF1F6B is a meaning hue; a
        /// saturated pink sky would sit next to it and cost the player the ability to
        /// read their own boost (§1.2).
        /// </summary>
        // Ground and verge are mixed FROM THE FOG on purpose, and it is not just a look.
        // Shaded ground at sunrise is lit by the pink sky, so it takes the sky's colour —
        // dusty rose, never black. The first attempt made the floor near-black plum, and
        // the audit measured a road/ground luminance separation of 0.03 against a bar of
        // 0.40: a dark road on dark ground, which is the failure TERRAIN §3.6 names
        // outright. The doc's rule is that with a near-black road the SURROUNDINGS must
        // carry the lighter value.
        //
        //   road  #231A38 lum 0.13  ·  ground lum ~0.53  ·  verge lum ~0.67
        //
        public static readonly World WadiRumSunrise = new World(
            ground:    Lerp(PanelIndigo, Hex("#FFC2A8"), 0.60f),   // dust in shade, holding sky pink
            structure: Lerp(PlumCarbon,  Hex("#5A3340"), 0.40f),   // sandstone reading cool
            verge:     Lerp(SlateHaze,   Hex("#FFC2A8"), 0.60f),   // pale gravel — the value break
            fog:       Hex("#FFC2A8"),                              // pale pink-orange; lightest in frame
            sunKey:    Hex("#FFD9C2"),                              // low warm key, still not saturated
            rimWarm:   AfterburnAmber);

        // ── TERRAIN §3.1: depth is value and saturation, not distance ────────────

        /// <summary>
        /// Push a colour toward the fog, the way distance does. The working rule is
        /// "every doubling of distance costs ~15 % saturation and moves value toward
        /// the fog colour" — midground ≈ 0.30, horizon ≈ 0.70.
        /// </summary>
        public static Color AtDistance(Color c, Color fog, float pullToFog)
        {
            Color desat = Desaturate(c, pullToFog * 0.85f);
            return Lerp(desat, fog, Mathf.Clamp01(pullToFog));
        }

        public static Color Desaturate(Color c, float amount)
        {
            float v = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;   // perceptual, not average
            return Lerp(c, new Color(v, v, v, c.a), Mathf.Clamp01(amount));
        }

        /// <summary>Luminance separation between two colours, as TRACK_QUALITY_BAR A4
        /// measures it: the grayscale test wants ≥ 0.40 between road and surroundings.</summary>
        public static float LuminanceSeparation(Color a, Color b)
        {
            float la = a.r * 0.299f + a.g * 0.587f + a.b * 0.114f;
            float lb = b.r * 0.299f + b.g * 0.587f + b.b * 0.114f;
            return Mathf.Abs(la - lb);
        }

        /// <summary>§3.5 / BAR A7: one sun, elevation 25–35°. Overhead light flattens
        /// everything to one value and is the commonest reason a stylized scene looks
        /// cheap — Vulture Pass shipped at 58° until 2026-08-11.</summary>
        public const float SunElevationMin = 25f;
        public const float SunElevationMax = 35f;

        private static Color Lerp(Color a, Color b, float t) => Color.Lerp(a, b, t);

        public static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            int R(int i) => System.Convert.ToInt32(hex.Substring(i, 2), 16);
            return new Color(R(0) / 255f, R(2) / 255f, R(4) / 255f);
        }
    }
}
