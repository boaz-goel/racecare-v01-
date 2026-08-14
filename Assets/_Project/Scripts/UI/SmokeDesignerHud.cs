using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.Vehicle;

namespace RacingProject.UI
{
    /// <summary>
    /// SMOKE DESIGNER — live sliders for every smoke parameter, in-race (Boaz 2026-08-03).
    /// Sibling of the Driving Feel Designer, with one deliberate difference: this one
    /// WORKS ON THE PHONE. The feel designer hides itself on mobile, which is useless for
    /// tuning a visual effect you can only judge on the device it ships to — so this one
    /// opens from ⚙ → SMOKE in-race, and from F6 on desktop.
    ///
    /// The panel edits <see cref="SmokeSettings.Current"/>; WheelSmokeVfx picks changes up
    /// on the next frame. Everything persists to PlayerPrefs, so a tuned look survives the
    /// app being closed and does not need a rebuild.
    /// </summary>
    public class SmokeDesignerHud : MonoBehaviour
    {
        /// <summary>Set true from anywhere (e.g. the in-race ⚙ panel) to open the tuner.</summary>
        public static bool Requested;

        public static void Ensure()
        {
            if (FindAnyObjectByType<SmokeDesignerHud>() != null) return;
            new GameObject("SmokeDesignerHud").AddComponent<SmokeDesignerHud>();
        }

        private bool _visible;
        private Vector2 _scroll;
        private GUIStyle _header, _tip;
        private string _status = "";
        private float _statusUntil;

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f6Key.wasPressedThisFrame) _visible = !_visible;
            if (Requested) { _visible = true; Requested = false; }
        }

        private void OnGUI()
        {
            if (!_visible) return;
            EnsureStyles();

            var s = SmokeSettings.Current;
            float w = Mathf.Min(Screen.width * 0.46f, 420f);
            float h = Screen.height - 24f;
            var panel = new Rect(Screen.width - w - 10f, 12f, w, h);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.05f, 0.04f, 0.07f, 0.95f), 0f, 14f);

            GUILayout.BeginArea(new Rect(panel.x + 10f, panel.y + 10f, panel.width - 20f, panel.height - 20f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("SMOKE DESIGNER  (F6)", _header);
            if (GUILayout.Button("✕", GUILayout.Width(30f), GUILayout.Height(26f))) _visible = false;
            GUILayout.EndHorizontal();
            GUILayout.Label("Live — changes apply on the next frame and are saved automatically.", _tip);
            GUILayout.Space(4f);

            // ── Presets ────────────────────────────────────────────────────────
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("PRESETS", _header);
            if (GUILayout.Button("Calm look, original motion", GUILayout.Height(26f)))
            { SmokeSettings.PresetCalmLook(); Flash("Calm look loaded"); }
            if (GUILayout.Button("Original (big, bright, rainbow)", GUILayout.Height(26f)))
            { SmokeSettings.PresetOriginal(); Flash("Original loaded"); }
            if (GUILayout.Button("Minimal (clearest view)", GUILayout.Height(26f)))
            { SmokeSettings.PresetMinimal(); Flash("Minimal loaded"); }
            if (Time.unscaledTime < _statusUntil && !string.IsNullOrEmpty(_status))
                GUILayout.Label(_status, _tip);
            GUILayout.EndVertical();

            _scroll = GUILayout.BeginScrollView(_scroll);

            GUILayout.Label("LOOK", _header);
            s.sizeScale = Slider("Puff size", s.sizeScale, 0.05f, 0.9f,
                "How big each puff is. The main 'does it cover the screen' control.");
            s.alpha = Slider("Opacity", s.alpha, 0.05f, 0.9f,
                "Birth opacity. Low = thin haze, high = solid cloud.");
            s.colorRamp = Slider("Colorfulness", s.colorRamp, 0f, 1f,
                "0 = one flat violet. 1 = full violet-to-amber heat ramp.");
            s.stretch = Toggle("Velocity stretch", s.stretch,
                "On: puffs smear along their motion (streaky). Off: round billboards.");
            s.rainbowBurst = Toggle("Rainbow on nitro", s.rainbowBurst,
                "Cycles the full hue wheel during an energy burst.");

            // THE TWO MASTER SWITCHES. Boaz, 2026-08-11: "tell me how to remove the
            // particles, or remove them yourself." They existed in SmokeSettings but had
            // never been surfaced here, so the only way to change them was a code edit and
            // a rebuild — which is the exact problem this panel was built to end.
            //
            // Smoke and dust are separate because they do different jobs: smoke is exhaust
            // and tyre haze that sits between the camera and the road, dust comes off the
            // contact patch and says the surface is loose.
            GUILayout.Space(4f);
            s.enabled = Toggle("Tyre smoke + exhaust", s.enabled,
                "Master switch for drift smoke and tailpipes. Off = none at all.");
            s.dustEnabled = Toggle("Ground dust", s.dustEnabled,
                "Master switch for ground and launch dust, independent of the smoke.");
            s.dustBoost = Slider("Dust amount", s.dustBoost, 0f, 4f,
                "Extra multiplier on ground dust only.");

            GUILayout.Space(6f);
            GUILayout.Label("MOTION", _header);
            s.puffRise = Slider("Tire/dust rise", s.puffRise, -0.9f, 0.4f,
                "Negative rises, positive sinks. Rising smoke is what reaches the camera.");
            s.exhaustRise = Slider("Exhaust rise", s.exhaustRise, -0.6f, 0.4f,
                "Same, for the tailpipes. The LOW camera sits right in the rising path.");
            s.puffLife = Slider("Tire/dust lifetime", s.puffLife, 0.15f, 1.6f,
                "Seconds before a puff vanishes. Longer = a trail that lingers.");
            s.exhaustLife = Slider("Exhaust lifetime", s.exhaustLife, 0.15f, 1.6f, "");

            GUILayout.Space(6f);
            GUILayout.Label("DENSITY", _header);
            s.rateScale = Slider("Master rate", s.rateScale, 0.02f, 1.2f,
                "Scales every emitter at once.");
            s.exhaustScale = Slider("Exhaust rate", s.exhaustScale, 0f, 2f,
                "Extra multiplier for the tailpipes only.");
            s.tireRate = Slider("Drift smoke", s.tireRate, 0f, 20f, "");
            s.dustRate = Slider("Offroad dust", s.dustRate, 0f, 25f, "");
            s.launchRate = Slider("Launch dust", s.launchRate, 0f, 40f, "");
            s.motesRate = Slider("Speed motes", s.motesRate, 0f, 60f,
                "Pastel specks streaming past at speed.");
            s.maxParticles = Mathf.RoundToInt(Slider("Max particles / system",
                s.maxParticles, 8f, 160f, "Hard ceiling — also the perf lever."));

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Flash(string msg)
        {
            _status = msg;
            _statusUntil = Time.unscaledTime + 2.5f;
        }

        private float Slider(string label, float value, float min, float max, string tip)
        {
            GUILayout.Label($"{label}   ({value:F2})", _header);
            if (!string.IsNullOrEmpty(tip)) GUILayout.Label(tip, _tip);
            float v = GUILayout.HorizontalSlider(value, min, max, GUILayout.Height(22f));
            if (!Mathf.Approximately(v, value)) SmokeSettings.MarkChanged();
            return v;
        }

        private bool Toggle(string label, bool value, string tip)
        {
            bool v = GUILayout.Toggle(value, "  " + label, GUILayout.Height(24f));
            if (!string.IsNullOrEmpty(tip)) GUILayout.Label(tip, _tip);
            if (v != value) SmokeSettings.MarkChanged();
            return v;
        }

        private void EnsureStyles()
        {
            if (_header != null) return;
            int baseSize = Mathf.RoundToInt(Screen.height * 0.022f);
            _header = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize,
                fontStyle = FontStyle.Bold,
                normal = { textColor = RacingHudTheme.AccentCyan }
            };
            _tip = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(baseSize * 0.72f),
                wordWrap = true,
                normal = { textColor = RacingHudTheme.TextMuted }
            };
        }
    }
}
