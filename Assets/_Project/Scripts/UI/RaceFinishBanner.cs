using UnityEngine;
using RacingProject.Track;

namespace RacingProject.UI
{
    /// <summary>
    /// Race-finish "UI slams in" (ART_DIRECTION §3.2): a big FINISHED banner and
    /// position badge punch onto screen, overshoot, settle. Fire-and-forget —
    /// spawned by RaceAnalytics.FinalizeRace, destroys itself when done.
    /// </summary>
    public class RaceFinishBanner : MonoBehaviour
    {
        public static void Show()
        {
            if (FindAnyObjectByType<RaceFinishBanner>() != null) return;
            var go = new GameObject("RaceFinishBanner");
            go.AddComponent<RaceFinishBanner>();
        }

        private float _t;
        private const float Life = 3.5f;
        private const float SlamIn = 0.28f;
        private GUIStyle _titleStyle, _posStyle;
        private int _position, _total;

        private void Start()
        {
            var tracker = FindFirstObjectByType<RacePositionTracker>();
            _position = tracker != null ? tracker.PlayerRank : 1;
            _total = tracker != null ? tracker.TotalCars : 1;
            Destroy(gameObject, Life);
        }

        private void Update() => _t += Time.unscaledDeltaTime;

        private void OnGUI()
        {
            EnsureStyles();
            float w = Screen.width, h = Screen.height;

            // punch-in: overshoot past 1.0 then settle, all within SlamIn seconds
            float slam = Mathf.Clamp01(_t / SlamIn);
            float scale = _t < SlamIn
                ? Mathf.Lerp(2.4f, 1f, 1f - (1f - slam) * (1f - slam))
                : 1f;
            float fadeOut = _t > Life - 0.5f ? Mathf.Clamp01((Life - _t) / 0.5f) : 1f;

            var titleRect = new Rect(w * 0.5f - w * 0.35f * scale, h * 0.32f - h * 0.06f * scale,
                w * 0.7f * scale, h * 0.12f * scale);
            _titleStyle.normal.textColor = new Color(RacingHudTheme.TextPrimary.r,
                RacingHudTheme.TextPrimary.g, RacingHudTheme.TextPrimary.b, fadeOut);
            GUI.Label(titleRect, "FINISHED!", _titleStyle);

            var posRect = new Rect(w * 0.5f - w * 0.12f * scale, h * 0.44f,
                w * 0.24f * scale, h * 0.1f * scale);
            Color posCol = RacingHudTheme.PositionColor(_position);
            GUI.DrawTexture(posRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(posCol.r, posCol.g, posCol.b, 0.85f * fadeOut), 0f, posRect.height * 0.5f);
            _posStyle.normal.textColor = new Color(0.08f, 0.05f, 0.02f, fadeOut);
            GUI.Label(posRect, $"P{_position}/{_total}", _posStyle);
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;
            float h = Screen.height;
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.075f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _posStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.045f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            RacingHudTheme.ApplyDisplayFont(_titleStyle);
            RacingHudTheme.ApplyDisplayFont(_posStyle);
        }
    }
}
