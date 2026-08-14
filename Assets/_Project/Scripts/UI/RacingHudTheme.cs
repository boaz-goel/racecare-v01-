using UnityEngine;
using UnityEngine.InputSystem;

namespace RacingProject.UI
{
    /// <summary>
    /// Shared HUD look — neon-night arcade palette (Brawl-inspired: bold, saturated, chunky).
    /// Everything is generated in code, no external assets. Old field names are kept so every
    /// HUD restyles automatically (AccentOrange is now the hot-pink accent).
    /// </summary>
    public static class RacingHudTheme
    {
        // BLACK & RED palette (Boaz, 2026-07-09): mature, high-contrast HUD language —
        // near-black panels, two reds for structure vs. action, off-white text. Applies
        // to UI/HUD chrome only; each track's world/environment palette is untouched.
        // (Field names kept so every HUD restyles automatically: "Cyan" = primary
        // accent/structural red, "Orange" = action/hot red, "Yellow" = highlight red.)
        // APEX (ART_DIRECTION §1.1/§1.2, pivot 2026-07-30): dark electric arcade —
        // field names kept so every HUD restyles automatically. AccentCyan is now
        // Electric Violet (interactive/focus), AccentOrange is now Ignition Magenta
        // (CTA/GO/speed, one half of the magenta->amber "speed burn"), AccentYellow is
        // now Afterburn Amber (the burn's other half). Panels: Panel Indigo/near-void,
        // text: Xenon White, muted: Slate Haze. Never pure black/white (§1.1 neutrals).
        public static readonly Color AccentCyan = new Color(0.541f, 0.361f, 1f);      // Electric Violet #8A5CFF
        public static readonly Color AccentOrange = new Color(1f, 0.122f, 0.42f);     // Ignition Magenta #FF1F6B
        public static readonly Color AccentYellow = new Color(1f, 0.541f, 0f);        // Afterburn Amber #FF8A00
        public static readonly Color PanelBg = new Color(0.122f, 0.094f, 0.188f, 0.9f); // #1F1830
        public static readonly Color PanelBorder = new Color(0.137f, 0.102f, 0.220f, 0.95f); // Panel Indigo #231A38
        public static readonly Color TextPrimary = new Color(0.961f, 0.941f, 1f);     // Xenon White #F5F0FF
        public static readonly Color TextMuted = new Color(0.431f, 0.384f, 0.533f);   // Slate Haze #6E6288
        /// <summary>Redline Lime — new in APEX: live/positive/success (fastest lap, boost-ready, finish). Never decorative.</summary>
        public static readonly Color AccentLime = new Color(0.776f, 1f, 0.239f);      // Redline Lime #C6FF3D

        private const float PanelRadius = 12f;
        private const float ButtonRadius = 14f;

        // Style cache — creating GUIStyles per frame caused serious GC stutter on the menu.
        private static GUIStyle _stripeStyle;
        private static readonly System.Collections.Generic.Dictionary<int, GUIStyle> _btnStyles = new();

        // WEB-STYLE SHINE (Boaz): a soft light band sweeps each button every ~5s,
        // staggered per button position so the menu twinkles instead of strobing.
        private static Texture2D _shineTex;
        private static Texture2D ShineTex()
        {
            if (_shineTex != null) return _shineTex;
            const int W = 64;
            _shineTex = new Texture2D(W, 1, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[W];
            for (int x = 0; x < W; x++)
            {
                float t = x / (W - 1f);
                float a = Mathf.Exp(-Mathf.Pow((t - 0.5f) * 3.4f, 2f)); // soft center band
                px[x] = new Color(1f, 1f, 1f, a * 0.55f);
            }
            _shineTex.SetPixels(px);
            _shineTex.Apply();
            return _shineTex;
        }

        // APEX GRID BACKDROP (reference: .apex .grid, faint 1px lines every 26px):
        // subtle telemetry-grid texture behind menus — tiled, never drawn per-pixel.
        private static Texture2D _gridTex;
        private const int GridTileSize = 52; // 2x the CSS 26px so the hairline stays crisp
        private static Texture2D GridTex()
        {
            if (_gridTex != null) return _gridTex;
            _gridTex = new Texture2D(GridTileSize, GridTileSize, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[GridTileSize * GridTileSize];
            var clear = new Color(1f, 1f, 1f, 0f);
            var line = new Color(1f, 1f, 1f, 0.05f);
            for (int y = 0; y < GridTileSize; y++)
                for (int x = 0; x < GridTileSize; x++)
                    px[y * GridTileSize + x] = (x == 0 || y == 0) ? line : clear;
            _gridTex.SetPixels(px);
            _gridTex.Apply();
            return _gridTex;
        }

        /// <summary>Draw the faint APEX telemetry grid over a full-screen rect.</summary>
        public static void DrawGridBackdrop(float w, float h)
        {
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), GridTex(),
                new Rect(0, 0, w / GridTileSize, h / GridTileSize));
        }

        // APEX SPEED BURN (ART_DIRECTION §1.1): the Magenta->Amber gradient is the
        // brand — hero/primary buttons fill with this on hover instead of the old
        // thin underline, matching the reference kit (_AI_Intake/APEX_UI).
        private static Texture2D _burnTex;
        private static Texture2D BurnTex()
        {
            if (_burnTex != null) return _burnTex;
            const int W = 64;
            _burnTex = new Texture2D(W, 1, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[W];
            for (int x = 0; x < W; x++)
                px[x] = Color.Lerp(AccentOrange, AccentYellow, x / (W - 1f)); // Magenta -> Amber
            _burnTex.SetPixels(px);
            _burnTex.Apply();
            return _burnTex;
        }

        private static void DrawShineSweep(Rect face)
        {
            const float Cycle = 5f, SweepPortion = 0.14f;
            float stagger = Mathf.Repeat(face.x * 0.013f + face.y * 0.007f, 1f);
            float p = Mathf.Repeat(Time.realtimeSinceStartup / Cycle + stagger, 1f);
            if (p > SweepPortion) return;
            float k = p / SweepPortion; // 0→1 across the sweep
            float bandW = face.width * 0.3f;
            float x = Mathf.Lerp(-bandW, face.width, k);

            GUI.BeginGroup(face);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(14f, new Vector2(x + bandW * 0.5f, face.height * 0.5f));
            GUI.DrawTexture(new Rect(x, -face.height, bandW, face.height * 3f), ShineTex(),
                ScaleMode.StretchToFill, true);
            GUI.matrix = m;
            GUI.EndGroup();
        }

        // ── TYPE: TWO ROLES, NOT ONE (2026-08-03) ─────────────────────────────
        // History: Titan One (`rq_font.ttf`) was switched off wholesale because it read
        // "bubbly/rounded — too playful for the black+red language", and no bold/condensed
        // replacement ever landed. The result was that EVERY glyph in the game fell back
        // to Unity's default Arial, which is the loudest "unfinished" signal a racing game
        // can send. Rejecting one font for one job should not have silenced all type.
        //
        // The fix is a role split, which is how type actually works:
        //   DISPLAY — big numbers and headlines (speed, lap, countdown, FINISHED!).
        //             Chunky is CORRECT here; this is exactly what Titan One is for.
        //   UI      — labels, rows, body copy. This is where "too playful" was true,
        //             so it stays neutral until a proper condensed face is sourced.
        //
        // When that condensed font lands, point UiFont at it — no other file changes.
        private static Font _displayFont, _uiFont;
        private static bool _displayLoaded, _uiLoaded;

        /// <summary>Headline face — big numbers, titles, callouts. Chunky by design.</summary>
        public static Font DisplayFont
        {
            get
            {
                if (!_displayLoaded)
                {
                    _displayFont = Resources.Load<Font>("UI/rq_font");
                    if (_displayFont == null)
                        Debug.LogWarning("[UI] Display font missing at Resources/UI/rq_font " +
                                         "— headlines fall back to the default face.");
                    _displayLoaded = true;
                }
                return _displayFont;
            }
        }

        /// <summary>Body face — labels and rows. Neutral until a condensed font is sourced
        /// (see ART_UPGRADE_PLAN.md A1); Titan One is deliberately NOT used here.</summary>
        public static Font UiFont
        {
            get
            {
                if (!_uiLoaded) { _uiFont = null; _uiLoaded = true; }
                return _uiFont;
            }
        }

        private static GUIStyle ButtonLabelStyle(int fontSize)
        {
            if (_btnStyles.TryGetValue(fontSize, out var s)) return s;
            s = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            if (UiFont != null) { s.font = UiFont; s.fontStyle = FontStyle.Normal; }
            _btnStyles[fontSize] = s;
            return s;
        }

        public static void DrawRacingPanel(Rect rect, string topStripeLabel = null)
        {
            // Chunky drop shadow, then the rounded navy panel with a neon top stripe.
            GUI.DrawTexture(new Rect(rect.x, rect.y + 5f, rect.width, rect.height),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0f, 0f, 0.05f, 0.55f), 0f, PanelRadius);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                PanelBg, 0f, PanelRadius);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 5f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                AccentCyan, 0f, PanelRadius * 0.4f);
            GUI.DrawTexture(new Rect(rect.x, rect.y + 5f, rect.width * 0.35f, 3f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                AccentOrange, 0f, 0f);

            if (!string.IsNullOrEmpty(topStripeLabel))
            {
                if (_stripeStyle == null)
                {
                    _stripeStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 10,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.UpperLeft
                    };
                    _stripeStyle.normal.textColor = new Color(0.03f, 0.05f, 0.1f, 0.95f);
                }
                GUI.Label(new Rect(rect.x + 10f, rect.y, rect.width - 20f, 14f), topStripeLabel, _stripeStyle);
            }

            GUI.color = Color.white;
        }

        /// <summary>
        /// Fat arcade button: rounded face, hard bottom shadow, pressed-in offset while held,
        /// bold outlined label. Returns true on click. This is THE button of the game.
        /// </summary>
        public static bool ChunkyButton(Rect rect, string label, Color face, int fontSize = 0)
        {
            // APEX (Boaz: "make the colors professional and correct", matching the
            // _AI_Intake/APEX_UI reference kit): dark panel face, a thin Electric
            // Violet outline (the reference's universal `outline:1px solid --viol`),
            // and the button's face color washes in as a full fill on hover instead
            // of just a thin underline — the reference's `.btn::before` fill-sweep,
            // simplified to instant (no per-button animated state in stateless IMGUI).
            const float drop = 6f;
            bool hover = rect.Contains(Event.current.mousePosition);
            // Project runs Input System only — the legacy Input class throws here.
            bool pointerDown = (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
                               (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed);
            bool held = hover && pointerDown;
            float press = held ? drop * 0.6f : 0f;

            // shadow slab + dark panel face
            GUI.DrawTexture(new Rect(rect.x, rect.y + drop, rect.width, rect.height),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.02f, 0.015f, 0.03f, 0.9f), 0f, ButtonRadius);
            var faceRect = new Rect(rect.x, rect.y + press, rect.width, rect.height);
            GUI.DrawTexture(faceRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                hover ? Color.Lerp(PanelBg, face, 0.85f) : PanelBg, 0f, ButtonRadius);

            // thin Electric Violet outline (reference: outline:1px solid var(--viol))
            DrawOutline(faceRect, AccentCyan, hover ? 0.9f : 0.55f);

            // resting-state accent underline — still visible when not hovered, so the
            // button's color identity (teal=LAN, red=quit, etc.) reads at a glance.
            if (!hover)
            {
                float ul = Mathf.Max(3f, faceRect.height * 0.06f);
                GUI.DrawTexture(new Rect(faceRect.x + 10f, faceRect.yMax - ul - 5f, faceRect.width - 20f, ul),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, face, 0f, ul * 0.5f);
            }
            DrawShineSweep(faceRect); // web-style light sweep, staggered per button

            var style = ButtonLabelStyle(fontSize > 0 ? fontSize : Mathf.RoundToInt(rect.height * 0.42f));
            // Outline: dark label at 4 offsets, then bright on top (dark-on-fill when hovered).
            style.normal.textColor = new Color(0.02f, 0.04f, 0.1f, 0.9f);
            for (int dx = -2; dx <= 2; dx += 4)
                for (int dy = -2; dy <= 2; dy += 4)
                    GUI.Label(new Rect(faceRect.x + dx, faceRect.y + dy, faceRect.width, faceRect.height), label, style);
            style.normal.textColor = hover ? new Color(0.106f, 0.039f, 0.071f) : TextPrimary; // #1b0a12 on fill
            GUI.Label(faceRect, label, style);

            GUI.color = Color.clear;
            bool clicked = GUI.Button(new Rect(rect.x, rect.y, rect.width, rect.height + drop), GUIContent.none);
            GUI.color = Color.white;
            return clicked;
        }

        /// <summary>APEX segmented stat bar (ART_DIRECTION §5: "data bars are
        /// SEGMENTED (telemetry ticks), not smooth fills") — replaces a plain
        /// continuous fill with discrete lit/unlit ticks.</summary>
        public static void DrawSegmentedBar(Rect bg, int filled, int segments, Color color)
        {
            const float gap = 2f;
            float segW = (bg.width - gap * (segments - 1)) / segments;
            for (int i = 0; i < segments; i++)
            {
                var seg = new Rect(bg.x + i * (segW + gap), bg.y, segW, bg.height);
                GUI.DrawTexture(seg, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    i < filled ? color : new Color(1f, 1f, 1f, 0.08f), 0f, 1.5f);
            }
        }

        /// <summary>Thin rectangular outline — the reference kit's universal
        /// `outline:1px solid var(--viol)` on every button/panel.</summary>
        public static void DrawOutline(Rect r, Color color, float alpha = 1f, float thickness = 1.6f)
        {
            var c = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, 0f);
            GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, 0f);
            GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, 0f);
            GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, 0f);
        }

        /// <summary>
        /// HERO BUTTON (Boaz: "make START A RACE much more modern and stylish"):
        /// the one button that owns the screen — near-black glass, thin white frame,
        /// a red underline that breathes, and a stronger shine sweep.
        /// </summary>
        /// <summary>THE hero/primary action (Boaz: matches the APEX reference kit's
        /// "RACE" button) — permanently filled with the Magenta->Amber speed burn,
        /// a Redline Lime tick on the leading edge, thin violet outline, dark text
        /// for contrast against the bright fill.</summary>
        public static bool HeroButton(Rect rect, string label, Color accent, int fontSize = 0)
        {
            const float drop = 8f;
            bool hover = rect.Contains(Event.current.mousePosition);
            bool pointerDown = (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
                               (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed);
            float press = hover && pointerDown ? drop * 0.6f : 0f;

            GUI.DrawTexture(new Rect(rect.x, rect.y + drop, rect.width, rect.height),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.02f, 0.02f, 0.025f, 0.95f), 0f, ButtonRadius);
            var face = new Rect(rect.x, rect.y + press, rect.width, rect.height);

            // the speed burn — always on, this IS the primary action's identity
            GUI.color = hover ? Color.white : new Color(0.92f, 0.92f, 0.92f);
            GUI.DrawTexture(face, BurnTex(), ScaleMode.StretchToFill, true, 0f);
            GUI.color = Color.white;

            DrawOutline(face, AccentCyan, 0.9f, 2f);

            // Redline Lime tick on the leading edge (reference: .btn .tick)
            float tickW = Mathf.Max(4f, face.width * 0.012f);
            GUI.DrawTexture(new Rect(face.x, face.y, tickW, face.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, AccentLime, 0f, 0f);

            DrawShineSweep(face);

            var style = ButtonLabelStyle(fontSize > 0 ? fontSize : Mathf.RoundToInt(rect.height * 0.34f));
            // Dark text on the bright fill (reference: .primary .lbl{color:#1b0a12})
            style.normal.textColor = new Color(0.106f, 0.039f, 0.071f);
            GUI.Label(face, label, style);

            GUI.color = Color.clear;
            bool clicked = GUI.Button(new Rect(rect.x, rect.y, rect.width, rect.height + drop), GUIContent.none);
            GUI.color = Color.white;
            return clicked;
        }

        public static GUIStyle BigTimeStyle()
        {
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = 36,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TextPrimary }
            };
            ApplyDisplayFont(s);
            return s;
        }

        /// <summary>Puts the headline face on a style, if one is available. Centralised so
        /// every big-number style picks up a future font swap for free.</summary>
        public static void ApplyDisplayFont(GUIStyle s)
        {
            if (s == null || DisplayFont == null) return;
            s.font = DisplayFont;
            s.fontStyle = FontStyle.Normal; // the face carries its own weight
        }

        // ⚠️ CACHED AND SHARED — never mutate a style returned by LabelStyle /
        // AccentStyle / BigTimeStyle / SpeedStyle / InfoStyle. They are single instances
        // handed to every caller at that size; changing one changes it everywhere, on the
        // next frame, somewhere else entirely. If you need a variant, copy it:
        //     var mine = new GUIStyle(RacingHudTheme.LabelStyle(14)) { fontStyle = ... };
        // and cache YOUR copy in a field.
        private static readonly System.Collections.Generic.Dictionary<int, GUIStyle> _labelStyles = new();
        public static GUIStyle LabelStyle(int size = 13)
        {
            // Was allocating a fresh GUIStyle on EVERY call while its siblings
            // (SpeedStyle/InfoStyle/ButtonLabelStyle) were all cached — and it sits on the
            // per-frame race HUD path via DrawSpeedBadge, so it ran 2×/frame forever.
            // Measured context: gcAlloc 44 MB in a single perf window (2026-08-03).
            if (_labelStyles.TryGetValue(size, out var cached)) return cached;
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TextMuted }
            };
            if (UiFont != null) s.font = UiFont;
            _labelStyles[size] = s;
            return s;
        }

        private static readonly System.Collections.Generic.Dictionary<int, GUIStyle> _accentStyles = new();
        public static GUIStyle AccentStyle(int size = 15)
        {
            if (_accentStyles.TryGetValue(size, out var cached)) return cached;
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = AccentOrange }
            };
            _accentStyles[size] = s;
            return s;
        }

        // Two cached variants instead of one mutated style: the badge changes colour with
        // speed, and recolouring a SHARED cached style would repaint every other label
        // using it. Two instances, zero per-frame allocation, no cross-talk.
        private static GUIStyle _speedBadgeHot, _speedBadgeCool;
        public static void DrawSpeedBadge(Rect rect, float kmh)
        {
            DrawRacingPanel(rect);
            if (_speedBadgeHot == null)
            {
                _speedBadgeHot = MakeBadgeStyle(AccentOrange);
                _speedBadgeCool = MakeBadgeStyle(AccentCyan);
            }
            var style = kmh > 120f ? _speedBadgeHot : _speedBadgeCool;
            GUI.Label(new Rect(rect.x, rect.y + 10f, rect.width, 30f), SpeedText(kmh), style);
            GUI.Label(new Rect(rect.x, rect.y + 36f, rect.width, 18f), "KM/H", LabelStyle(11));
        }

        private static GUIStyle MakeBadgeStyle(Color c)
        {
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            s.normal.textColor = c;
            ApplyDisplayFont(s);
            return s;
        }

        // Whole-number km/h changes at most ~300 times across a race, but the badge is
        // drawn 120×/second — so cache the string and only rebuild it when the number
        // actually changes. Kills ~7 000 string allocations per minute on its own.
        private static int _lastSpeedInt = int.MinValue;
        private static string _lastSpeedText = "0";
        private static string SpeedText(float kmh)
        {
            int v = Mathf.RoundToInt(kmh);
            if (v != _lastSpeedInt) { _lastSpeedInt = v; _lastSpeedText = v.ToString(); }
            return _lastSpeedText;
        }

        // ── ART_DIRECTION §5: PARALLELOGRAM SKEW ──
        // Every panel leans forward 6° — speed in every surface.
        private const float SkewDeg = 6f;
        private static readonly Matrix4x4 _skewMatrix;
        static RacingHudTheme()
        {
            float rad = SkewDeg * Mathf.Deg2Rad;
            _skewMatrix = Matrix4x4.identity;
            _skewMatrix[0, 1] = -Mathf.Tan(rad);
        }

        public static void DrawSkewedPanel(Rect rect, Color accentTop, string label = null)
        {
            var saved = GUI.matrix;
            var pivot = new Vector2(rect.center.x, rect.center.y);
            GUI.matrix = saved * Matrix4x4.Translate(new Vector3(pivot.x, pivot.y, 0f))
                       * _skewMatrix
                       * Matrix4x4.Translate(new Vector3(-pivot.x, -pivot.y, 0f));

            GUI.DrawTexture(new Rect(rect.x, rect.y + 4f, rect.width, rect.height),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0f, 0f, 0.04f, 0.5f), 0f, PanelRadius);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                PanelBg, 0f, PanelRadius);
            if (CarbonTex != null)
                GUI.DrawTexture(rect, CarbonTex, ScaleMode.StretchToFill, true, 0f,
                    new Color(1f, 1f, 1f, 0.06f), 0f, PanelRadius);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 3f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                accentTop, 0f, PanelRadius * 0.4f);
            DrawShineSweep(rect);

            GUI.matrix = saved;

            if (!string.IsNullOrEmpty(label))
            {
                if (_stripeStyle == null)
                {
                    _stripeStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 10, fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.UpperLeft
                    };
                    _stripeStyle.normal.textColor = new Color(0.03f, 0.05f, 0.1f, 0.95f);
                }
                GUI.Label(new Rect(rect.x + 10f, rect.y, rect.width - 20f, 14f), label, _stripeStyle);
            }
            GUI.color = Color.white;
        }

        public static void DrawSkewedLabel(Rect rect, string text, GUIStyle style)
        {
            var saved = GUI.matrix;
            var pivot = new Vector2(rect.center.x, rect.center.y);
            GUI.matrix = saved * Matrix4x4.Translate(new Vector3(pivot.x, pivot.y, 0f))
                       * _skewMatrix
                       * Matrix4x4.Translate(new Vector3(-pivot.x, -pivot.y, 0f));
            GUI.Label(rect, text, style);
            GUI.matrix = saved;
        }

        // ── PROCEDURAL TEXTURES ──

        // Carbon fiber: 64x64 diagonal crosshatch
        private static Texture2D _carbonTex;
        public static Texture2D CarbonTex
        {
            get
            {
                if (_carbonTex != null) return _carbonTex;
                const int S = 64;
                _carbonTex = new Texture2D(S, S, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
                      hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d1 = ((x + y) % 4) < 2 ? 0.35f : 0.25f;
                        float d2 = ((x - y + S) % 4) < 2 ? 0.05f : 0f;
                        float v = d1 + d2;
                        px[y * S + x] = new Color(v, v, v, 1f);
                    }
                _carbonTex.SetPixels(px);
                _carbonTex.Apply();
                return _carbonTex;
            }
        }

        // Checkered flag strip: 128x16 alternating black/white
        private static Texture2D _checkerTex;
        public static Texture2D CheckerTex
        {
            get
            {
                if (_checkerTex != null) return _checkerTex;
                const int W = 128, H = 16, SQ = 8;
                _checkerTex = new Texture2D(W, H, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point,
                      hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        bool white = ((x / SQ) + (y / SQ)) % 2 == 0;
                        px[y * W + x] = white ? Color.white : new Color(0.08f, 0.07f, 0.1f);
                    }
                _checkerTex.SetPixels(px);
                _checkerTex.Apply();
                return _checkerTex;
            }
        }

        // Speed lines: 64x32 radiating streaks fading left
        private static Texture2D _speedLinesTex;
        public static Texture2D SpeedLinesTex
        {
            get
            {
                if (_speedLinesTex != null) return _speedLinesTex;
                const int W = 64, H = 32;
                _speedLinesTex = new Texture2D(W, H, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float xn = x / (float)(W - 1);
                        float yn = y / (float)(H - 1);
                        float streak = Mathf.Abs(Mathf.Sin(yn * 14f)) > 0.7f ? 1f : 0f;
                        float fade = xn * xn;
                        float a = streak * fade * 0.4f;
                        px[y * W + x] = new Color(1f, 1f, 1f, a);
                    }
                _speedLinesTex.SetPixels(px);
                _speedLinesTex.Apply();
                return _speedLinesTex;
            }
        }

        // Racing stripe divider (twin parallel lines)
        public static void DrawRacingStripe(Rect rect, Color color)
        {
            float h = Mathf.Max(1.5f, rect.height * 0.3f);
            float gap = Mathf.Max(2f, rect.height * 0.25f);
            float y1 = rect.y + (rect.height - h * 2 - gap) * 0.5f;
            GUI.DrawTexture(new Rect(rect.x, y1, rect.width, h),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.x, y1 + h + gap, rect.width, h),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
        }

        // Checkered flag banner with animated scroll
        public static void DrawCheckeredBanner(Rect rect, float scrollSpeed = 30f)
        {
            if (CheckerTex == null) return;
            var saved = GUI.matrix;
            var pivot = new Vector2(rect.center.x, rect.center.y);
            GUI.matrix = saved * Matrix4x4.Translate(new Vector3(pivot.x, pivot.y, 0f))
                       * _skewMatrix
                       * Matrix4x4.Translate(new Vector3(-pivot.x, -pivot.y, 0f));

            GUI.BeginGroup(rect);
            float offset = Mathf.Repeat(Time.realtimeSinceStartup * scrollSpeed, 16f);
            float texW = rect.height;
            for (float x = -offset; x < rect.width + texW; x += texW)
                GUI.DrawTexture(new Rect(x, 0f, texW, rect.height), CheckerTex);
            GUI.EndGroup();

            GUI.matrix = saved;
        }

        // Speed lines overlay — intensifies with speed01 (0-1)
        public static void DrawSpeedLines(Rect rect, float speed01)
        {
            if (SpeedLinesTex == null || speed01 < 0.3f) return;
            float alpha = Mathf.Lerp(0f, 0.35f, (speed01 - 0.3f) / 0.7f);
            GUI.DrawTexture(rect, SpeedLinesTex, ScaleMode.StretchToFill, true, 0f,
                new Color(1f, 1f, 1f, alpha), 0f, 0f);
        }

        // ── ART_DIRECTION §5: TYPE SCALE ──
        public const int FontSpeed = 48;
        public const int FontInfo = 24;
        public const int FontLabel = 16;

        private static readonly System.Collections.Generic.Dictionary<int, GUIStyle> _speedStyles = new();
        public static GUIStyle SpeedStyle(int size = 0)
        {
            int sz = size > 0 ? size : FontSpeed;
            if (_speedStyles.TryGetValue(sz, out var s)) return s;
            s = new GUIStyle(GUI.skin.label)
            {
                fontSize = sz,
                fontStyle = FontStyle.BoldAndItalic,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TextPrimary }
            };
            ApplyDisplayFont(s); // speed IS the headline number
            _speedStyles[sz] = s;
            return s;
        }

        private static readonly System.Collections.Generic.Dictionary<int, GUIStyle> _infoStyles = new();
        public static GUIStyle InfoStyle(int size = 0)
        {
            int sz = size > 0 ? size : FontInfo;
            if (_infoStyles.TryGetValue(sz, out var s)) return s;
            s = new GUIStyle(GUI.skin.label)
            {
                fontSize = sz,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TextPrimary }
            };
            if (UiFont != null) s.font = UiFont;
            _infoStyles[sz] = s;
            return s;
        }

        // Position badge: P1 gold, P2 silver, P3 bronze, P4+ grey
        public static Color PositionColor(int rank)
        {
            return rank switch
            {
                1 => new Color(1f, 0.84f, 0f),        // gold
                2 => new Color(0.78f, 0.78f, 0.82f),   // silver
                3 => new Color(0.82f, 0.52f, 0.25f),   // bronze
                _ => TextMuted
            };
        }

        public static void DrawPositionBadge(Rect rect, int rank, int total)
        {
            DrawSkewedPanel(rect, rank <= 3 ? AccentOrange : PanelBorder);
            var style = SpeedStyle(Mathf.RoundToInt(rect.height * 0.55f));
            style.normal.textColor = PositionColor(rank);
            DrawSkewedLabel(new Rect(rect.x, rect.y - 2f, rect.width * 0.65f, rect.height),
                $"P{rank}", style);
            var sub = LabelStyle(Mathf.RoundToInt(rect.height * 0.25f));
            DrawSkewedLabel(new Rect(rect.x + rect.width * 0.55f, rect.y + rect.height * 0.25f,
                rect.width * 0.4f, rect.height * 0.5f), $"/{total}", sub);
        }

        // Segmented energy bar with skewed segments
        public static void DrawSegmentedEnergy(Rect rect, float fill01, int segments = 12)
        {
            float gap = 2f;
            float segW = (rect.width - (segments - 1) * gap) / segments;
            int filled = Mathf.RoundToInt(fill01 * segments);

            for (int i = 0; i < segments; i++)
            {
                float x = rect.x + i * (segW + gap);
                Color c;
                if (i >= filled)
                    c = new Color(PanelBorder.r, PanelBorder.g, PanelBorder.b, 0.4f);
                else
                {
                    float t = i / (float)(segments - 1);
                    if (t < 0.5f) c = AccentCyan;
                    else if (t < 0.8f) c = Color.Lerp(AccentCyan, AccentYellow, (t - 0.5f) / 0.3f);
                    else c = Color.Lerp(AccentYellow, TextPrimary, (t - 0.8f) / 0.2f);
                }

                var saved = GUI.matrix;
                var pivot = new Vector2(x + segW * 0.5f, rect.center.y);
                GUI.matrix = saved * Matrix4x4.Translate(new Vector3(pivot.x, pivot.y, 0f))
                           * _skewMatrix
                           * Matrix4x4.Translate(new Vector3(-pivot.x, -pivot.y, 0f));
                GUI.DrawTexture(new Rect(x, rect.y, segW, rect.height),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, 3f);
                GUI.matrix = saved;
            }
        }
    }
}
