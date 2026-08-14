using UnityEngine;
using RacingProject.Track;

namespace RacingProject.UI
{
    /// <summary>
    /// Pre-race track preview card — clean white card with bold track silhouette,
    /// inspired by real circuit selection UIs (Tsukuba Circuit style).
    /// Shows track outline, name, lap count, and START button.
    /// Renders as IMGUI overlay during the countdown lock phase.
    /// </summary>
    public class TrackPreviewCard : MonoBehaviour
    {
        /// <summary>True until the player taps START — RaceCountdownHud waits on this
        /// instead of running the moment the scene loads (Boaz: "show it and only
        /// after the player chooses race, then the countdown starts").
        ///
        /// CRITICAL (2026-08-04): this is false when no card EXISTS. It used to default to
        /// true unconditionally, so any scene with a countdown but no preview card — every
        /// generated-track scene, since the installer never adds one — waited forever for a
        /// START tap on a card that was not there. The start gate stayed locked, and the car
        /// ignored throttle and steering with no error anywhere: the game ran at 60fps and
        /// simply could not be driven.
        ///
        /// A gate must not be able to block on the absence of the thing that opens it.
        /// </summary>
        public static bool WaitingForStart => _liveCards > 0 && _waiting;

        private static int _liveCards;
        private static bool _waiting = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _waiting = true;
            _liveCards = 0;
        }

        private void OnEnable()  => _liveCards++;
        private void OnDisable() => _liveCards = Mathf.Max(0, _liveCards - 1);

        // APEX repaint (was a white card — flatly violates "silhouette on deep carbon,
        // never a bright dominant field" — so this flips to dark-card/light-content
        // instead of just swapping the accent). Names kept, meanings flipped where the
        // dark background demands it (TrackStroke/TextDark are now light-on-dark).
        private static readonly Color CardWhite = new Color(0.137f, 0.102f, 0.220f);  // Panel Indigo #231A38
        private static readonly Color CardBorder = new Color(0.322f, 0.267f, 0.451f); // lighter violet-grey frame for contrast
        private static readonly Color TrackStroke = new Color(0.961f, 0.941f, 1f);    // Xenon White #F5F0FF (was near-black on white; now bright on dark)
        private static readonly Color AccentOrange = new Color(1f, 0.122f, 0.42f);    // Ignition Magenta #FF1F6B
        private static readonly Color TextDark = new Color(0.961f, 0.941f, 1f);       // Xenon White (was dark-on-white; now light-on-dark)
        private static readonly Color TextGrey = new Color(0.431f, 0.384f, 0.533f);   // Slate Haze #6E6288

        private MinimapPathData _minimap;
        private TrackPathWaypoints _path;
        private LapTracker _lap;
        private Texture2D _outlineTex;
        private float _showTimer;
        private bool _dismissed;
        private float _fadeAlpha = 1f;
        private string _trackName;
        private float _trackLengthKm;

        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
        }

        private static void OnScene(UnityEngine.SceneManagement.Scene s,
            UnityEngine.SceneManagement.LoadSceneMode m)
        {
            if (FindFirstObjectByType<TrackPathWaypoints>() == null) return;
            if (FindFirstObjectByType<TrackPreviewCard>() != null) return;
            var go = new GameObject("TrackPreviewCard");
            go.AddComponent<TrackPreviewCard>();
        }

        private void Start()
        {
            _waiting = true;
            _path = FindFirstObjectByType<TrackPathWaypoints>();
            _minimap = FindFirstObjectByType<MinimapPathData>();
            _lap = FindFirstObjectByType<LapTracker>();
            _showTimer = 0f;
            _dismissed = false;

            if (_path != null)
            {
                _trackLengthKm = _path.LapLength / 1000f;
                if (_minimap == null && _path.Count > 2)
                {
                    var go = new GameObject("MinimapPathData");
                    _minimap = go.AddComponent<MinimapPathData>();
                    _minimap.BakeFromWaypoints(_path);
                }
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            _trackName = FormatTrackName(scene);
            BakeOutlineTexture();
        }

        private static string FormatTrackName(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return "CIRCUIT";
            var sb = new System.Text.StringBuilder(scene.Length + 4);
            for (int i = 0; i < scene.Length; i++)
            {
                char c = scene[i];
                if (c == '_' || c == '-') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(scene[i - 1]))
                    sb.Append(' ');
                sb.Append(char.ToUpper(c));
            }
            return sb.ToString();
        }

        private void BakeOutlineTexture()
        {
            if (_minimap == null || _minimap.PointCount < 3) return;

            const int SIZE = 512;
            const int PAD = 40;
            const float STROKE = 5f;

            _outlineTex = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color[SIZE * SIZE];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.clear;

            int n = _minimap.PointCount;
            for (int i = 0; i < n; i++)
            {
                var a = _minimap.GetNormalizedPoint(i);
                var b = _minimap.GetNormalizedPoint((i + 1) % n);

                float ax = PAD + a.x * (SIZE - 2 * PAD);
                float ay = PAD + a.y * (SIZE - 2 * PAD);
                float bx = PAD + b.x * (SIZE - 2 * PAD);
                float by = PAD + b.y * (SIZE - 2 * PAD);

                float dist = Mathf.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                int steps = Mathf.Max(1, Mathf.CeilToInt(dist));

                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float px = Mathf.Lerp(ax, bx, t);
                    float py = Mathf.Lerp(ay, by, t);

                    int halfStroke = Mathf.CeilToInt(STROKE);
                    for (int dy = -halfStroke; dy <= halfStroke; dy++)
                    for (int dx = -halfStroke; dx <= halfStroke; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d > STROKE) continue;

                        int ix = Mathf.Clamp(Mathf.RoundToInt(px + dx), 0, SIZE - 1);
                        int iy = Mathf.Clamp(Mathf.RoundToInt(py + dy), 0, SIZE - 1);

                        float alpha = Mathf.Clamp01(1f - (d - STROKE + 1.2f));
                        int idx = iy * SIZE + ix;
                        if (pixels[idx].a < alpha)
                            pixels[idx] = new Color(0f, 0f, 0f, alpha);
                    }
                }
            }

            // Start/finish mark
            var start = _minimap.GetNormalizedPoint(0);
            float sx = PAD + start.x * (SIZE - 2 * PAD);
            float sy = PAD + start.y * (SIZE - 2 * PAD);
            int markR = 8;
            for (int dy = -markR; dy <= markR; dy++)
            for (int dx = -markR; dx <= markR; dx++)
            {
                if (dx * dx + dy * dy > markR * markR) continue;
                int ix = Mathf.Clamp(Mathf.RoundToInt(sx + dx), 0, SIZE - 1);
                int iy = Mathf.Clamp(Mathf.RoundToInt(sy + dy), 0, SIZE - 1);
                pixels[iy * SIZE + ix] = new Color(AccentOrange.r, AccentOrange.g, AccentOrange.b, 1f);
            }

            _outlineTex.SetPixels(pixels);
            _outlineTex.Apply();
        }

        private void Update()
        {
            if (_dismissed) return;
            _showTimer += Time.deltaTime;

            // Safety fallback only — normal dismissal is the player tapping START
            // (see OnGUI). If something else force-unlocks the gate, don't leave
            // this card stuck on screen forever.
            bool gateOpen = !RaceStartGate.IsLocked;
            if (gateOpen && !_dismissed)
            {
                _waiting = false;
                _dismissed = true;
            }
        }

        private void OnGUI()
        {
            if (_outlineTex == null) return;

            if (_dismissed)
            {
                _fadeAlpha -= Time.deltaTime * 3f;
                if (_fadeAlpha <= 0f) { Destroy(gameObject); return; }
            }

            GUI.color = new Color(1f, 1f, 1f, _fadeAlpha);
            GUI.depth = -100;

            float sw = Screen.width;
            float sh = Screen.height;

            // Scrim
            GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f,
                new Color(0.06f, 0.05f, 0.08f, 0.85f * _fadeAlpha), 0f, 0f);

            // Card dimensions — landscape card, 75% of screen width, centered
            float cardW = Mathf.Min(sw * 0.78f, 900f);
            float cardH = cardW * 0.58f;
            float cardX = (sw - cardW) * 0.5f;
            float cardY = (sh - cardH) * 0.5f;
            float borderW = Mathf.Max(4f, cardW * 0.006f);
            float cornerR = Mathf.Max(16f, cardW * 0.025f);

            // Card border (dark frame)
            GUI.DrawTexture(new Rect(cardX - borderW, cardY - borderW,
                cardW + borderW * 2, cardH + borderW * 2),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                CardBorder, 0f, cornerR + borderW * 0.5f);

            // Card face (white)
            GUI.DrawTexture(new Rect(cardX, cardY, cardW, cardH),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                CardWhite, 0f, cornerR);

            // ── TOP BAR ──
            float topH = cardH * 0.08f;
            float topY = cardY + cardH * 0.03f;
            float margin = cardW * 0.04f;

            EnsureStyles();

            // Track name — big and bold, centered
            float titleY = cardY + cardH * 0.1f;
            _titleStyle.fontSize = Mathf.RoundToInt(cardH * 0.09f);
            GUI.Label(new Rect(cardX, titleY, cardW, cardH * 0.12f), _trackName, _titleStyle);

            // Subtitle (track length + laps)
            int laps = _lap != null ? _lap.TotalLaps : 3;
            string sub = $"{_trackLengthKm:F1} KM  ·  {laps} LAPS";
            _subtitleStyle.fontSize = Mathf.RoundToInt(cardH * 0.04f);
            GUI.Label(new Rect(cardX, titleY + cardH * 0.1f, cardW, cardH * 0.06f), sub, _subtitleStyle);

            // ── TRACK OUTLINE (hero) ──
            float outlineSize = cardH * 0.55f;
            float outlineX = cardX + (cardW - outlineSize) * 0.5f;
            float outlineY = cardY + cardH * 0.28f;
            GUI.DrawTexture(new Rect(outlineX, outlineY, outlineSize, outlineSize),
                _outlineTex, ScaleMode.ScaleToFit, true);

            // ── BOTTOM BAR ──
            float botY = cardY + cardH - cardH * 0.14f;
            float btnW = cardW * 0.18f;
            float btnH = cardH * 0.08f;

            // BACK button (left) — real click now, not a static label
            _buttonStyle.fontSize = Mathf.RoundToInt(btnH * 0.55f);
            _buttonStyle.normal.textColor = AccentOrange;
            _buttonStyle.alignment = TextAnchor.MiddleLeft;
            if (!_dismissed && GUI.Button(new Rect(cardX + margin, botY, btnW, btnH), "< BACK", _buttonStyle))
            {
                var settings = GameFlow.GameFlowSettings.Instance;
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    settings != null ? settings.mainMenuScene : "MainMenu");
                return;
            }

            // START button (right) — this is what releases the countdown now
            _buttonStyle.alignment = TextAnchor.MiddleRight;
            if (!_dismissed && GUI.Button(new Rect(cardX + cardW - margin - btnW, botY, btnW, btnH),
                "START >", _buttonStyle))
            {
                _waiting = false;
                _dismissed = true;
            }

            // Info chips along the bottom
            float chipY = botY + btnH * 0.15f;
            _labelStyle.fontSize = Mathf.RoundToInt(cardH * 0.032f);
            float chipW = cardW * 0.12f;
            float centerX = cardX + cardW * 0.5f;

            string[] timeLabels = { "MORNING", "DAY", "EVENING", "NIGHT" };
            int selected = 1; // DAY default
            float totalChipW = timeLabels.Length * chipW;
            float chipStartX = centerX - totalChipW * 0.5f;

            for (int i = 0; i < timeLabels.Length; i++)
            {
                float cx = chipStartX + i * chipW;
                if (i == selected)
                {
                    _labelStyle.fontStyle = FontStyle.Bold;
                    _labelStyle.normal.textColor = TextDark;
                }
                else
                {
                    _labelStyle.fontStyle = FontStyle.Normal;
                    _labelStyle.normal.textColor = TextGrey;
                }
                GUI.Label(new Rect(cx, chipY, chipW, btnH), timeLabels[i], _labelStyle);
            }

            // Top stat bar
            _labelStyle.fontStyle = FontStyle.Bold;
            _labelStyle.normal.textColor = TextDark;
            _labelStyle.fontSize = Mathf.RoundToInt(cardH * 0.028f);

            float statY = cardY + cardH * 0.03f;
            float statW = cardW * 0.18f;
            _labelStyle.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(cardX + margin, statY, statW, topH), "RACEQUEST", _labelStyle);

            _labelStyle.normal.textColor = AccentOrange;
            _labelStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(cardX + cardW * 0.35f, statY, cardW * 0.3f, topH),
                "SKILL ONLY", _labelStyle);

            _labelStyle.normal.textColor = TextDark;
            _labelStyle.alignment = TextAnchor.MiddleRight;
            string lengthStr = $"{_trackLengthKm * laps:F1} KM TOTAL";
            GUI.Label(new Rect(cardX + cardW - margin - statW, statY, statW, topH),
                lengthStr, _labelStyle);

            GUI.color = Color.white;
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TextDark }
            };

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TextGrey }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TextDark }
            };

            _buttonStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = AccentOrange }
            };
        }

        private void OnDestroy()
        {
            if (_outlineTex != null) Object.Destroy(_outlineTex);
        }
    }
}
