using UnityEngine;
using RacingProject.UI;

namespace RacingProject.GameFlow
{
    /// <summary>Cute splash + progress bar while the next scene loads.</summary>
    public class LoadingScreenController : MonoBehaviour
    {
        public static string NextScene { get; set; }

        private float _progress;
        private GUIStyle _titleStyle;
        private GUIStyle _tipStyle;
        private GUIStyle _barBg;
        private GUIStyle _barFill;

        private void Start()
        {
            SceneFlowDriver.EnsureExists();
            var settings = GameFlowSettings.Instance;
            string target = NextScene;
            if (string.IsNullOrEmpty(target))
                target = settings != null ? settings.mainMenuScene : "MainMenu";

            float minTime = settings != null ? settings.loadingMinSeconds : 1.5f;
            SceneFlowDriver.Instance.LoadSceneAsync(target, minTime, p => _progress = p, null);
        }

        private void OnGUI()
        {
            var settings = GameFlowSettings.Instance;
            DrawBackground(settings);

            float w = Screen.width;
            float h = Screen.height;
            var panel = new Rect(w * 0.08f, h * 0.62f, w * 0.84f, h * 0.22f);
            RacingHudTheme.DrawRacingPanel(panel, "LOADING");

            _titleStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.045f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };
            _tipStyle ??= RacingHudTheme.LabelStyle(Mathf.RoundToInt(h * 0.028f));

            GUI.Label(new Rect(panel.x, panel.y + 18f, panel.width, 40f), "Getting track ready…", _titleStyle);
            GUI.Label(new Rect(panel.x, panel.y + 52f, panel.width, 24f), "Drift · Energy · Race", _tipStyle);

            var barOuter = new Rect(panel.x + 24f, panel.y + panel.height - 44f, panel.width - 48f, 18f);
            GUI.color = new Color(0.1f, 0.14f, 0.2f, 0.9f);
            GUI.DrawTexture(barOuter, Texture2D.whiteTexture);
            var fill = new Rect(barOuter.x + 2f, barOuter.y + 2f, (barOuter.width - 4f) * _progress, barOuter.height - 4f);
            GUI.color = RacingHudTheme.AccentCyan;
            GUI.DrawTexture(fill, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(barOuter.x, barOuter.yMax + 4f, barOuter.width, 20f),
                $"{Mathf.RoundToInt(_progress * 100f)}%", _tipStyle);
        }

        private static void DrawBackground(GameFlowSettings settings)
        {
            if (settings != null && settings.loadingSplash != null)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), settings.loadingSplash,
                    ScaleMode.ScaleAndCrop);
                GUI.color = new Color(0f, 0f, 0f, 0.35f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                return;
            }

            GUI.color = new Color(0.05f, 0.08f, 0.14f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.12f, 0.35f, 0.48f, 0.25f);
            GUI.DrawTexture(new Rect(0, Screen.height * 0.35f, Screen.width, Screen.height * 0.4f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
