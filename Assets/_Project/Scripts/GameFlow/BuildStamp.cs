using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Which build is on this phone, readable at a glance, on every screen.
    ///
    /// Boaz, 2026-08-13: "with every build change the background colour and add small text
    /// telling me which build I have on the device."
    ///
    /// He is right and it is overdue. Today we spent a full measurement round reading the
    /// telemetry of build 018 while believing it was 019 — the self-check reported the
    /// truth and I had to dig it out of an install timestamp to notice. Twice more, an APK
    /// went to Drive and the phone kept running the previous one. Every one of those cost
    /// fifteen minutes, and none of them would have survived a number in the corner of the
    /// screen.
    ///
    /// THE COLOUR IS THE REAL SIGNAL. Text has to be read; a colour is noticed. Two
    /// consecutive builds get plainly different hues — derived from the build number, so it
    /// needs no upkeep — and "the tint changed, so this is a new build" is a judgement the
    /// eye makes before the brain reads a digit.
    ///
    /// It tints only its own plate, deliberately, NOT the game's background. Recolouring the
    /// sky or the menu art would corrupt the exact thing these builds exist to evaluate:
    /// half of this project's work is judging how the game LOOKS, and an instrument that
    /// changes the picture it is measuring is worthless. A bright plate in the corner is
    /// unmistakable and costs the frame nothing.
    /// </summary>
    public static class BuildStamp
    {
        private sealed class Drawer : MonoBehaviour
        {
            private GUIStyle _style;
            private string _label;
            private Color _plate;
            private Texture2D _tex;

            private void Awake()
            {
                DontDestroyOnLoad(gameObject);

                // Application.version carries the APK number: the build script writes it
                // there so the running game can state its own identity without a generated
                // file to keep in sync.
                string v = Application.version;
                _label = $"BUILD {v}";

                // Golden-ratio hue stepping: consecutive numbers land far apart on the
                // wheel, so 023 and 024 can never be mistaken for each other. Sequential
                // hues would differ by a shade nobody would notice.
                int n = 0;
                foreach (char c in v) if (char.IsDigit(c)) n = n * 10 + (c - '0');
                float hue = (n * 0.61803399f) % 1f;
                _plate = Color.HSVToRGB(hue, 0.72f, 0.95f);

                _tex = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                _tex.SetPixel(0, 0, Color.white);
                _tex.Apply();
            }

            private void OnGUI()
            {
                _style ??= new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };

                // Bottom-left: out of the way of the HUD, the minimap and the results panel,
                // and the one corner nothing else in this game uses.
                var r = new Rect(10f, Screen.height - 34f, 104f, 24f);

                GUI.color = _plate;
                GUI.DrawTexture(r, _tex);
                GUI.color = Color.black;
                _style.normal.textColor = Color.black;
                GUI.Label(r, _label, _style);
                GUI.color = Color.white;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("BuildStamp") { hideFlags = HideFlags.HideAndDontSave };
            go.AddComponent<Drawer>();
        }
    }
}
