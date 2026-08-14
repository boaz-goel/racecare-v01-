using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.UI;
using System.Collections.Generic;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// APEX UI rebuild (2026-07-31): exact HTML mockup layout + motion specs.
    /// Cinematic title screen in two phases:
    ///  GATE — black-and-white film open
    ///  MENU — APEX-styled button grid with staggered entry animations
    /// Settings overlay: APEX panel with violet outlines, lime accents
    /// </summary>
    public class MainMenuScreen : MonoBehaviour
    {
        private GUIStyle _titleStyle;
        private GUIStyle _gateStyle;

        private enum Phase { Gate, Menu }
        private Phase _phase = Phase.Gate;
        private float _phaseT;
        private bool _settingsOpen;

        // HTML proportions (scaled to screen)
        private float _baseWidth = 900f;
        private float _baseHeight = 600f;
        private float _scale = 1f;

        private void Start()
        {
            MenuUiAudio.Ensure();
            // Looping techno menu track (2026-08-03). Was PlayCue("cue_menu") — a one-shot
            // whose file we deleted in the audio reset. MenuMusicSynth.Ensure now loops
            // the real music_menu track (and only synthesizes if that file is missing).
            MenuMusicSynth.Ensure();
            GameSession.ApplyAudioSettings();
            FtueDirector.ForceComplete(); // skip calibration races — dev build
        }

        private void Update()
        {
            _phaseT += Time.deltaTime;
            if (_phase == Phase.Gate && _phaseT > 0.6f && AnyTap())
            {
                _phase = Phase.Menu;
                _phaseT = 0f;
                PlayEngineRoar();
                MenuUiAudio.PlayMenuOpen(); // music removed by request
            }
        }

        private static bool AnyTap()
        {
            bool key = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
            bool mouse = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool touch = Touchscreen.current != null &&
                         Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
            return key || mouse || touch;
        }

        private void OnGUI()
        {
            // LAN lobby overlay owns the screen while open. Without this the menu kept
            // drawing OVER the lobby panel (IMGUI order is arbitrary across behaviours),
            // so "LAN RACE" looked dead and the lobby only appeared after leaving the
            // menu scene — the exact "opens after Start Race" bug.
            if (RacingProject.Network.LanLobbyHud.Open) return;

            // Same rule for the track picker, now that START RACE opens it: IMGUI has no
            // z-order between behaviours, so the screen underneath stands down deliberately
            // or the menu buttons draw straight through the cards (the garage hit this first).
            if (TrackSelectScreen.IsOpen) return;

            float w = Screen.width, h = Screen.height;
            DrawBackdrop();

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(h * 0.085f),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _gateStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(h * 0.032f),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                if (RacingHudTheme.UiFont != null) // the funky display font everywhere
                {
                    _titleStyle.font = RacingHudTheme.UiFont; _titleStyle.fontStyle = FontStyle.Normal;
                    _gateStyle.font = RacingHudTheme.UiFont; _gateStyle.fontStyle = FontStyle.Normal;
                }
            }

            if (_phase == Phase.Gate) { DrawGate(w, h); return; }
            DrawMenu(w, h);
            if (_settingsOpen) DrawSettings(w, h);
        }

        // ---------- PHASE 1: black & white film gate ----------
        private void DrawGate(float w, float h)
        {
            float focus = Mathf.Clamp01(_phaseT / 0.9f); // 0 = blurred, 1 = sharp (SNAPPY)

            // ghosted copies settling together = cheap believable "blur pull-focus"
            var rect = new Rect(0f, h * 0.30f, w, h * 0.14f);
            float spread = (1f - focus) * h * 0.012f;
            _titleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.25f + focus * 0.15f);
            GUI.Label(new Rect(rect.x - spread, rect.y - spread * 0.6f, rect.width, rect.height),
                "RACEQUEST", _titleStyle);
            GUI.Label(new Rect(rect.x + spread, rect.y + spread * 0.6f, rect.width, rect.height),
                "RACEQUEST", _titleStyle);
            _titleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.45f + focus * 0.55f);
            GUI.Label(rect, "RACEQUEST", _titleStyle);

            // film grain: sparse random specks + a rolling scratch line
            var rnd = new System.Random((int)(Time.time * 24) * 977);
            GUI.color = new Color(1f, 1f, 1f, 0.05f);
            for (int i = 0; i < 26; i++)
                GUI.DrawTexture(new Rect(rnd.Next(0, (int)w), rnd.Next(0, (int)h), 2f, 2f),
                    Texture2D.whiteTexture);
            float scratchX = (Time.time * 240f) % w;
            GUI.color = new Color(1f, 1f, 1f, 0.04f);
            GUI.DrawTexture(new Rect(scratchX, 0f, 1.5f, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // pulsing black-and-white TAP gesture
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 2.6f));
            _gateStyle.normal.textColor = new Color(1f, 1f, 1f, pulse);
            GUI.Label(new Rect(0f, h * 0.62f, w, h * 0.06f), "—  TAP TO START  —", _gateStyle);
        }

        // ---------- PHASE 2: the menu, buttons sliding up ----------
        private void DrawMenu(float w, float h)
        {
            float inT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_phaseT / 0.42f)); // FAST menu entrance
            float slide = (1f - inT) * h * 0.35f;

            // hand-made logo when Boaz drops rq_logo.png into Resources/UI — text fallback otherwise
            var logo = UiSprites.Logo;
            if (logo != null)
            {
                float lw = Mathf.Min(w * 0.55f, logo.width);
                float lh = lw * logo.height / logo.width;
                GUI.color = new Color(1f, 1f, 1f, 0.4f + inT * 0.6f);
                GUI.DrawTexture(new Rect((w - lw) * 0.5f, h * 0.08f, lw, lh), logo, ScaleMode.ScaleToFit);
                GUI.color = Color.white;
            }
            else
            {
                _titleStyle.normal.textColor = Color.Lerp(Color.white, RacingHudTheme.AccentCyan, inT);
                GUI.Label(new Rect(0f, h * 0.1f, w, h * 0.12f), "RACEQUEST", _titleStyle);
            }
            GUI.color = new Color(1f, 1f, 1f, inT);
            GUI.Label(new Rect(0f, h * 0.21f, w, 30f), "Skill only. No shortcuts.",
                RacingHudTheme.LabelStyle(16));
            GUI.color = Color.white;

            // Caps raised (Boaz, phone test: buttons wrapped to 2 lines on a Galaxy
            // S23) — ChunkyButton's font size scales with button HEIGHT (uncapped,
            // grows with screen height), but these widths were capped low in absolute
            // pixels. On any modern phone/desktop (width > ~1235px old cap), height
            // kept growing while width didn't, so text overflowed. Raised caps only
            // kick in on genuinely ultra-wide displays now.
            float bigW = Mathf.Min(w * 0.6f, 900f);
            float bigH = h * 0.16f;
            var bigRect = new Rect((w - bigW) * 0.5f, h * 0.4f + slide, bigW, bigH);
            if (!FtueDirector.IsComplete)
            {
                // FTUE: calibration race banner replaces normal start button
                string ftueLabel = $"RACE {FtueDirector.CurrentRace} OF 3  —  CALIBRATION";
                if (RacingHudTheme.HeroButton(bigRect, ftueLabel, RacingHudTheme.AccentCyan))
                {
                    MenuUiAudio.PlayClick();
                    GoTo(GameSession.SelectedTrack);
                }
                // Progress pips below the button
                float pipSize = bigH * 0.12f;
                float pipY    = bigRect.yMax + bigH * 0.08f;
                float totalW  = pipSize * 3f + pipSize * 2f; // 3 pips + 2 gaps
                float pipX    = (w - totalW) * 0.5f;
                for (int i = 1; i <= 3; i++)
                {
                    bool done = i < FtueDirector.CurrentRace;
                    bool cur  = i == FtueDirector.CurrentRace;
                    GUI.color = done ? RacingHudTheme.AccentCyan
                              : cur  ? new Color(1f, 0.54f, 0f)   // Afterburn Amber
                              :        new Color(0.35f, 0.28f, 0.5f, 0.6f);
                    GUI.DrawTexture(new Rect(pipX, pipY, pipSize, pipSize), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    pipX += pipSize * 1.5f;
                }
            }
            else if (RacingHudTheme.HeroButton(bigRect, "S T A R T   R A C E", RacingHudTheme.AccentOrange))
            {
                MenuUiAudio.PlayClick();
                // OPEN THE TRACK PICKER, don't silently replay the last track (Boaz 2026-08-09:
                // "I only played the city track because I couldn't find the track-select menu").
                // Track select had been moved out of the garage into its own screen, but the only
                // door to it was the garage's RACE! button -- so the main menu's biggest button
                // jumped straight into GameSession.SelectedTrack and the picker was unreachable.
                TrackSelectScreen.Open();
            }

            // LAN RACE — same-Wi-Fi head-to-head (RACEQUEST_NETWORKING_SPEC Layer 1).
            float lanW = bigW * 0.72f;
            var lanRect = new Rect((w - lanW) * 0.5f, h * 0.585f + slide * 1.15f, lanW * 0.485f, h * 0.075f);
            if (RacingHudTheme.ChunkyButton(lanRect, "LAN RACE", new Color(0.1f, 0.4f, 0.35f)))
            {
                MenuUiAudio.PlayClick();
                RacingProject.Network.LanLobbyHud.Ensure();
                RacingProject.Network.LanLobbyHud.Open = true;
            }

            // IGNITION CUP — the 4-round local championship over the bot grid.
            var cupRect = new Rect(lanRect.xMax + lanW * 0.03f, lanRect.y, lanW * 0.485f, lanRect.height);
            bool resume = TournamentSeries.HasUnfinishedCup;
            if (RacingHudTheme.ChunkyButton(cupRect,
                resume ? $"CUP — ROUND {TournamentSeries.RoundIndex + 1}/4" : "IGNITION CUP",
                RacingHudTheme.AccentOrange))
            {
                MenuUiAudio.PlayClick();
                if (!resume) TournamentSeries.StartNew();
                TournamentSeries.RoundLaunchPending = true;
                GoTo(TournamentSeries.CurrentRoundScene());
            }

            float smallH = h * 0.09f;
            float smallW = Mathf.Min(w * 0.17f, 340f);
            float y = h * 0.68f + slide * 1.3f;
            float gap = w * 0.012f;
            float rowW = smallW * 5f + gap * 4f;
            float x = (w - rowW) * 0.5f;
            var navy = new Color(0.16f, 0.24f, 0.5f);

            // FEEL LAB — the driving-behavior tuner: race scene with live sliders open,
            // for hunting the perfect handling and saving good presets.
            if (RacingHudTheme.ChunkyButton(new Rect(x, y, smallW, smallH), "FEEL LAB",
                new Color(0.1f, 0.4f, 0.35f)))
            {
                MenuUiAudio.PlayClick();
                GameSession.FeelLabRequested = true;
                GoTo(GameSession.SelectedTrack);
            }
            x += smallW + gap;

            if (RacingHudTheme.ChunkyButton(new Rect(x, y, smallW, smallH), "GARAGE", navy))
            {
                MenuUiAudio.PlayClick();
                GoTo(GameFlowSettings.Instance != null ? GameFlowSettings.Instance.garageScene : "Garage");
            }

            x += smallW + gap;
            if (RacingHudTheme.ChunkyButton(new Rect(x, y, smallW, smallH), "SETTINGS", navy))
            {
                MenuUiAudio.PlayClick();
                _settingsOpen = true;
            }

            x += smallW + gap;
            string tiltLabel = GameSession.UseTiltSteer ? "TILT: ON" : "TILT: OFF";
            if (RacingHudTheme.ChunkyButton(new Rect(x, y, smallW, smallH), tiltLabel, navy))
            {
                MenuUiAudio.PlayClick();
                GameSession.UseTiltSteer = !GameSession.UseTiltSteer;
            }

            x += smallW + gap;
            if (RacingHudTheme.ChunkyButton(new Rect(x, y, smallW, smallH), "QUIT",
                new Color(0.4f, 0.12f, 0.2f)))
            {
                MenuUiAudio.PlayClick();
                Application.Quit();
            }
        }

        // ---------- SETTINGS overlay (APEX layout from HTML) ----------
        private void DrawSettings(float w, float h)
        {
            _scale = Mathf.Min(w / _baseWidth, h / _baseHeight);

            // Dark overlay
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Panel: 62% width (from HTML base proportions), centered
            float pw = Mathf.Min(w * 0.62f, 1000f);
            float ph = h * 0.85f;
            var panel = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);

            // Panel bg: Panel Indigo with rounded corners
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                RacingHudTheme.PanelBorder, 0f, 22f);

            // Panel outline: thin violet border (drawn manually here)
            GUI.color = new Color(RacingHudTheme.AccentCyan.r, RacingHudTheme.AccentCyan.g, RacingHudTheme.AccentCyan.b, 0.9f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(panel.x, panel.yMax - 2f, panel.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(panel.x, panel.y, 2f, panel.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(panel.xMax - 2f, panel.y, 2f, panel.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Header: SETTINGS title
            var head = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(pw * 0.06f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };
            if (RacingHudTheme.UiFont != null) head.font = RacingHudTheme.UiFont;
            GUI.Label(new Rect(panel.x, panel.y + pw * 0.02f, panel.width, pw * 0.08f), "SETTINGS", head);

            // Row labels: Xenon White, monospace-ish
            var label = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(pw * 0.024f),
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = RacingHudTheme.TextPrimary },
                fontStyle = FontStyle.Bold
            };
            if (RacingHudTheme.UiFont != null) label.font = RacingHudTheme.UiFont;

            // HEIGHT-BASED LAYOUT (fix 2026-08-03): rows were pitched by panel WIDTH, so on
            // a wide phone 7 rows overflowed the bottom (Boaz: "the menu is cut off"). Now
            // the rows share the panel's HEIGHT evenly, between the header and the DONE
            // button, so every option is always visible whatever the count.
            const int RowCount = 7; // Difficulty, Laps, Steer, Camera, Volume, Tilt, Autopilot
            float contentTop = panel.y + ph * 0.15f;
            float contentBottom = panel.y + ph * 0.86f;
            float rowPitch = (contentBottom - contentTop) / RowCount;
            float rowH = rowPitch * 0.72f;
            float rowY = contentTop;
            float lx = panel.x + pw * 0.06f;
            float sx = panel.x + pw * 0.38f;
            float sw = pw * 0.56f;
            float btnW = (sw - pw * 0.02f) / 3f;
            var offC = new Color(0.16f, 0.24f, 0.5f);

            // DIFFICULTY
            GUI.Label(new Rect(lx, rowY, pw * 0.3f, rowH), "DIFFICULTY", label);
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            {
                int idx = (int)d;
                var c = GameSession.Difficulty == d ? RacingHudTheme.AccentOrange : offC;
                if (RacingHudTheme.ChunkyButton(new Rect(sx + idx * (btnW + pw * 0.01f), rowY, btnW, rowH),
                    DifficultyTuning.Label(d), c))
                { MenuUiAudio.PlayClick(); GameSession.Difficulty = d; }
            }
            rowY += rowPitch;

            // LAPS (moved here from the garage — Boaz: it doesn't belong there)
            GUI.Label(new Rect(lx, rowY, pw * 0.3f, rowH), "LAPS", label);
            int[] lapSteps = { 1, 3, 5, 7 };
            float lapBtnW = (sw - pw * 0.03f) / 4f;
            for (int i = 0; i < lapSteps.Length; i++)
            {
                var c = GameSession.RaceLaps == lapSteps[i] ? RacingHudTheme.AccentOrange : offC;
                if (RacingHudTheme.ChunkyButton(new Rect(sx + i * (lapBtnW + pw * 0.01f), rowY, lapBtnW, rowH),
                    lapSteps[i].ToString(), c))
                { MenuUiAudio.PlayClick(); GameSession.RaceLaps = lapSteps[i]; }
            }
            rowY += rowPitch;

            // STEER SENSITIVITY
            GUI.Label(new Rect(lx, rowY, pw * 0.3f, rowH), "STEER SENSITIVITY", label);
            GameSession.SteerSensitivity = GUI.HorizontalSlider(
                new Rect(sx, rowY + rowH * 0.35f, sw * 0.72f, rowH * 0.3f), GameSession.SteerSensitivity, 0.6f, 1.6f);
            GUI.Label(new Rect(sx + sw * 0.76f, rowY, sw * 0.22f, rowH),
                GameSession.SteerSensitivity.ToString("F2"), label);
            rowY += rowPitch;

            // CAMERA ANGLE
            GUI.Label(new Rect(lx, rowY, pw * 0.3f, rowH), "CAMERA ANGLE", label);
            foreach (var (name, val, idx) in new[] { ("LOW", 0.8f, 0), ("MID", 1f, 1), ("HIGH", 1.3f, 2) })
            {
                var c = Mathf.Abs(GameSession.CameraHeightScale - val) < 0.05f ? RacingHudTheme.AccentOrange : offC;
                if (RacingHudTheme.ChunkyButton(new Rect(sx + idx * (btnW + pw * 0.01f), rowY, btnW, rowH), name, c))
                { MenuUiAudio.PlayClick(); GameSession.CameraHeightScale = val; }
            }
            rowY += rowPitch;

            // VOLUME
            GUI.Label(new Rect(lx, rowY, pw * 0.3f, rowH), "VOLUME", label);
            GameSession.MasterVolume = GUI.HorizontalSlider(
                new Rect(sx, rowY + rowH * 0.35f, sw * 0.72f, rowH * 0.3f), GameSession.MasterVolume, 0f, 1f);
            rowY += rowPitch;

            // TILT STEERING
            GUI.Label(new Rect(lx, rowY, pw * 0.3f, rowH), "TILT STEERING", label);
            if (RacingHudTheme.ChunkyButton(new Rect(sx, rowY, btnW, rowH),
                GameSession.UseTiltSteer ? "ON" : "OFF",
                GameSession.UseTiltSteer ? RacingHudTheme.AccentOrange : offC))
            { MenuUiAudio.PlayClick(); GameSession.UseTiltSteer = !GameSession.UseTiltSteer; }
            rowY += rowPitch;

            // X-10 AUTOPILOT
            GUI.Label(new Rect(lx, rowY, pw * 0.3f, rowH), "X-10 AUTOPILOT", label);
            if (RacingHudTheme.ChunkyButton(new Rect(sx, rowY, btnW, rowH),
                GameSession.BotPilot ? "ON" : "OFF",
                GameSession.BotPilot ? RacingHudTheme.AccentOrange : offC))
            { MenuUiAudio.PlayClick(); GameSession.BotPilot = !GameSession.BotPilot; }

            // DONE — pinned to the very bottom of the panel, clear of the last row
            float doneW = pw * 0.3f;
            if (RacingHudTheme.HeroButton(
                new Rect(panel.x + (pw - doneW) * 0.5f, panel.yMax - ph * 0.11f, doneW, ph * 0.08f),
                "DONE", RacingHudTheme.AccentOrange))
            {
                MenuUiAudio.PlayClick();
                PlayerPrefs.Save();
                _settingsOpen = false;
            }
        }

        /// <summary>Synthesized engine roar: disabled.</summary>
        private static void PlayEngineRoar()
        {
            return; // audio disabled
            const int sr = 44100;
            const float dur = 1.15f;
            int n = (int)(sr * dur);
            var samples = new float[n];
            var rng = new System.Random(3);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float p = t / dur;
                float freq = Mathf.Lerp(55f, 210f, Mathf.Pow(p, 0.6f)); // rev UP
                phase += freq / sr;
                float saw = 2f * (phase - Mathf.Floor(phase + 0.5f));
                float growl = Mathf.Sin(2f * Mathf.PI * freq * 0.5f * t) * 0.4f;
                float noise = (float)(rng.NextDouble() * 2 - 1) * 0.18f * p;
                float env = Mathf.Sin(p * Mathf.PI); // swell in, fade out
                samples[i] = (saw * 0.5f + growl + noise) * env * 0.5f;
            }
            var clip = AudioClip.Create("EngineRoar", n, 1, sr, false);
            clip.SetData(samples, 0);
            var go = new GameObject("EngineRoarOneShot");
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.PlayOneShot(clip, 0.9f);
            Object.Destroy(go, dur + 0.3f);
        }

        private static void GoTo(string scene)
        {
            LoadingScreenController.NextScene = scene;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                GameFlowSettings.Instance != null ? GameFlowSettings.Instance.loadingScene : "Loading");
        }

        private static void DrawBackdrop()
        {
            // APEX: Plum Carbon #14101F base (never pure black, §1.1) with a soft
            // Panel Indigo center band — the doc's dark-electric neutral language.
            GUI.color = new Color(0.078f, 0.063f, 0.122f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.137f, 0.102f, 0.220f, 0.28f);
            GUI.DrawTexture(new Rect(0, Screen.height * 0.2f, Screen.width, Screen.height * 0.55f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
            RacingHudTheme.DrawGridBackdrop(Screen.width, Screen.height); // APEX telemetry grid
        }
    }
}
