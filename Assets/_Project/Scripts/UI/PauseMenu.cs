using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using RacingProject.GameFlow;

namespace RacingProject.UI
{
    /// <summary>
    /// The pause menu every racing game has (Boaz 2026-08-03): a ⏸ button top-center that
    /// freezes the race and opens a panel — Resume, Restart, Exit to menu, and Music / SFX
    /// mute toggles. Uses Time.timeScale = 0 to freeze, so the whole simulation stops; the
    /// menu itself runs on unscaled input.
    ///
    /// Auto-spawned by RaceAnalytics alongside the other race HUDs.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static void Ensure()
        {
            if (FindAnyObjectByType<PauseMenu>() != null) return;
            new GameObject("PauseMenu").AddComponent<PauseMenu>();
        }

        private bool _paused;
        private GUIStyle _title, _btn, _pauseBtn;

        private void Update()
        {
            // Esc/P also toggles on desktop.
            var kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
                Toggle();
        }

        private void Toggle()
        {
            _paused = !_paused;
            Time.timeScale = _paused ? 0f : 1f;
        }

        private void OnDisable() => Time.timeScale = 1f; // never leave the game frozen

        private void OnGUI()
        {
            EnsureStyles();
            float w = Screen.width, h = Screen.height;

            if (!_paused)
            {
                // ⏸ button — small, top-center, out of the thumbs' way.
                float bw = h * 0.09f, bh = h * 0.07f;
                var r = new Rect((w - bw) * 0.5f, h * 0.02f, bw, bh);
                if (GUI.Button(r, "❚❚", _pauseBtn)) Toggle();
                return;
            }

            // Dim + panel
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float pw = Mathf.Min(w * 0.44f, 620f), ph = h * 0.7f;
            var panel = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                RacingHudTheme.PanelBorder, 0f, 22f);

            GUI.Label(new Rect(panel.x, panel.y + ph * 0.05f, pw, ph * 0.12f), "PAUSED", _title);

            float bx = panel.x + pw * 0.12f, bw2 = pw * 0.76f, bh2 = ph * 0.11f;
            float gap = ph * 0.035f, y = panel.y + ph * 0.24f;

            if (RacingHudTheme.HeroButton(new Rect(bx, y, bw2, bh2), "RESUME", RacingHudTheme.AccentOrange))
                Toggle();
            y += bh2 + gap;

            if (RacingHudTheme.ChunkyButton(new Rect(bx, y, bw2, bh2), "RESTART", new Color(0.2f, 0.3f, 0.5f)))
                Restart();
            y += bh2 + gap;

            // Music / SFX mute toggles side by side
            float half = (bw2 - pw * 0.03f) * 0.5f;
            if (RacingHudTheme.ChunkyButton(new Rect(bx, y, half, bh2),
                AudioDirector.MusicMuted ? "MUSIC: OFF" : "MUSIC: ON",
                AudioDirector.MusicMuted ? new Color(0.4f, 0.15f, 0.2f) : new Color(0.2f, 0.35f, 0.3f)))
                AudioDirector.MusicMuted = !AudioDirector.MusicMuted;
            if (RacingHudTheme.ChunkyButton(new Rect(bx + half + pw * 0.03f, y, half, bh2),
                AudioDirector.SfxMuted ? "SFX: OFF" : "SFX: ON",
                AudioDirector.SfxMuted ? new Color(0.4f, 0.15f, 0.2f) : new Color(0.2f, 0.35f, 0.3f)))
                AudioDirector.SfxMuted = !AudioDirector.SfxMuted;
            y += bh2 + gap;

            if (RacingHudTheme.ChunkyButton(new Rect(bx, y, bw2, bh2), "EXIT TO MENU", new Color(0.5f, 0.12f, 0.2f)))
                ExitToMenu();
        }

        private void Restart()
        {
            Time.timeScale = 1f;
            _paused = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void ExitToMenu()
        {
            Time.timeScale = 1f;
            _paused = false;
            var settings = GameFlowSettings.Instance;
            SceneManager.LoadScene(settings != null ? settings.mainMenuScene : "MainMenu");
        }

        private void EnsureStyles()
        {
            if (_title != null) return;
            float h = Screen.height;
            _title = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.06f), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter, normal = { textColor = RacingHudTheme.TextPrimary }
            };
            RacingHudTheme.ApplyDisplayFont(_title);
            _pauseBtn = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(h * 0.03f), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }
    }
}
