using UnityEngine;
using RacingProject.Track;

namespace RacingProject.UI
{
    /// <summary>Big readable position badge — "P4/13" — top-left, in the chunky theme.</summary>
    public class RacePositionsHud : MonoBehaviour
    {
        private RacePositionTracker _tracker;
        private GUIStyle _bigStyle;

        private void Start()
        {
            _tracker = GetComponent<RacePositionTracker>();
        }

        private void OnGUI()
        {
            if (_tracker == null || _tracker.TotalCars <= 1) return;
            if (RacingProject.CameraRig.RaceIntroCinematic.Active) return;

            var rect = new Rect(14f, 14f, 168f, 74f);
            RacingHudTheme.DrawRacingPanel(rect, "POSITION");

            _bigStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _bigStyle.normal.textColor = _tracker.PlayerRank == 1
                ? RacingHudTheme.AccentYellow
                : RacingHudTheme.TextPrimary;
            GUI.Label(new Rect(rect.x, rect.y + 12f, rect.width, 52f),
                $"P{_tracker.PlayerRank}/{_tracker.TotalCars}", _bigStyle);

            // Standings table under the badge: rank, color chip, name — player row glows.
            _rowStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            float y = rect.yMax + 8f;
            int shown = Mathf.Min(_tracker.Standings.Count, 13);
            var tableRect = new Rect(rect.x, y, rect.width, shown * 21f + 10f);
            GUI.DrawTexture(tableRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.078f, 0.063f, 0.122f, 0.6f), 0f, 10f); // Plum Carbon #14101F (APEX)
            for (int i = 0; i < shown; i++)
            {
                var s = _tracker.Standings[i];
                float ry = y + 5f + i * 21f;
                GUI.color = s.Color;
                GUI.DrawTexture(new Rect(rect.x + 34f, ry + 4f, 12f, 12f), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, true, 0f, s.Color, 0f, 3f);
                GUI.color = Color.white;
                _rowStyle.normal.textColor = s.IsPlayer
                    ? RacingHudTheme.AccentYellow : RacingHudTheme.TextPrimary;
                GUI.Label(new Rect(rect.x + 8f, ry, 26f, 20f), $"{i + 1}", _rowStyle);
                GUI.Label(new Rect(rect.x + 52f, ry, rect.width - 56f, 20f), s.Name, _rowStyle);
            }
        }

        private GUIStyle _rowStyle;
    }
}
