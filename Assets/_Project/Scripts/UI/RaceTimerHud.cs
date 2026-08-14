using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.UI
{
    /// <summary>Always-visible race clock — lap time, best lap, and gap vs bot opponent.</summary>
    public class RaceTimerHud : MonoBehaviour
    {
        [SerializeField] private LapTracker _playerLap;
        [SerializeField] private LapTracker _botLap;
        [SerializeField] private VehicleController _playerVehicle;
        [SerializeField] private VehicleController _botVehicle;

        private GUIStyle _timeStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _deltaStyle;
        private GUIStyle _speedStyle;

        // Cached HUD text — rebuilt on change, not per OnGUI event (GC: the HUD was
        // measured allocating 44 MB in one perf window, 2026-08-03).
        private int _cachedLap = int.MinValue;
        private float _cachedBest = float.NaN;
        private string _lapLineText = "";
        private int _cachedDeltaKey = int.MinValue;
        private string _deltaText = "";

        private void Awake()
        {
            if (_playerLap == null)
            {
                var rm = GameObject.Find("RaceManager");
                if (rm != null) _playerLap = rm.GetComponent<LapTracker>();
            }

            if (_playerVehicle == null)
            {
                var playerGo = GameObject.Find("PlayerCar");
                if (playerGo != null)
                    _playerVehicle = playerGo.GetComponent<VehicleController>();
            }
        }

        private void OnGUI()
        {
            if (_playerLap == null) return;

            EnsureStyles();
            DrawPanel();
        }

        private void EnsureStyles()
        {
            _timeStyle ??= RacingHudTheme.BigTimeStyle();
            _labelStyle ??= RacingHudTheme.LabelStyle();
            _deltaStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _speedStyle ??= RacingHudTheme.LabelStyle(14);
        }

        private void DrawPanel()
        {
            const float w = 300f;
            const float h = 122f;
            var rect = new Rect((Screen.width - w) * 0.5f, 12f, w, h);

            RacingHudTheme.DrawRacingPanel(rect, "RACE");

            float lapTime = _playerLap.CurrentLapTime;
            _timeStyle.normal.textColor = RacingHudTheme.TextPrimary;
            GUI.Label(new Rect(rect.x, rect.y + 10f, rect.width, 42f), FormatRaceTime(lapTime), _timeStyle);

            // The lap/best line only changes when the lap number or the best time does —
            // roughly three times a race — but it was being rebuilt from two interpolated
            // strings on every OnGUI event (120×/s). Rebuild on change only.
            _labelStyle.normal.textColor = RacingHudTheme.TextMuted;
            if (_playerLap.CurrentLap != _cachedLap ||
                !Mathf.Approximately(_playerLap.BestLapTime, _cachedBest))
            {
                _cachedLap = _playerLap.CurrentLap;
                _cachedBest = _playerLap.BestLapTime;
                string best = float.IsInfinity(_cachedBest)
                    ? "BEST  --:--.--"
                    : "BEST  " + FormatRaceTime(_cachedBest);
                _lapLineText = $"LAP {_cachedLap + 1}   {best}";
            }
            GUI.Label(new Rect(rect.x, rect.y + 50f, rect.width, 20f), _lapLineText, _labelStyle);

            if (_botLap != null)
            {
                float delta = _playerLap.CurrentLapTime - _botLap.CurrentLapTime;
                // Two decimals means the text only changes 100×/s at most, and usually far
                // less — key the cache on the rounded value, not the raw float.
                int deltaKey = Mathf.RoundToInt(delta * 100f);
                if (deltaKey != _cachedDeltaKey)
                {
                    _cachedDeltaKey = deltaKey;
                    _deltaText = delta >= 0f ? $"vs BOT  +{delta:F2}s" : $"vs BOT  {delta:F2}s";
                }
                _deltaStyle.normal.textColor = delta <= 0f
                    ? new Color(0.45f, 1f, 0.55f)
                    : new Color(1f, 0.55f, 0.45f);
                GUI.Label(new Rect(rect.x, rect.y + 68f, rect.width, 22f), _deltaText, _deltaStyle);
            }

            if (_playerVehicle != null)
            {
                float kmh = _playerVehicle.CurrentSpeed * 3.6f;
                RacingHudTheme.DrawSpeedBadge(new Rect(rect.xMax + 10f, rect.y + 6f, 88f, 58f), kmh);
            }

            DrawClockFace(rect.x - 58f, rect.y + 10f, lapTime);
        }

        private static void DrawClockFace(float x, float y, float seconds)
        {
            const float r = 42f;
            var center = new Vector2(x + r, y + r);

            GUI.color = new Color(0.08f, 0.1f, 0.12f, 0.75f);
            GUI.DrawTexture(new Rect(x, y, r * 2f, r * 2f), Texture2D.whiteTexture);
            GUI.color = new Color(0.35f, 0.4f, 0.45f);
            GUI.Box(new Rect(x + 2f, y + 2f, r * 2f - 4f, r * 2f - 4f), GUIContent.none);

            float secAngle = (seconds % 60f) / 60f * 360f - 90f;
            float minAngle = (seconds / 60f % 60f) / 60f * 360f - 90f;
            DrawHand(center, r * 0.55f, secAngle, 2f, new Color(0.9f, 0.35f, 0.3f));
            DrawHand(center, r * 0.38f, minAngle, 3f, new Color(0.85f, 0.88f, 0.92f));
            GUI.color = Color.white;
        }

        private static void DrawHand(Vector2 center, float length, float angleDeg, float thickness, Color color)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            var end = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * length;
            GUI.color = color;
            DrawLine(center, end, thickness);
            GUI.color = Color.white;
        }

        private static void DrawLine(Vector2 a, Vector2 b, float thickness)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.01f) return;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            var rect = new Rect(a.x, a.y - thickness * 0.5f, len, thickness);
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUIUtility.RotateAroundPivot(-angle, a);
        }

        public static string FormatRaceTime(float seconds)
        {
            if (float.IsInfinity(seconds) || seconds < 0f) return "--:--.--";
            int min = Mathf.FloorToInt(seconds / 60f);
            float sec = seconds % 60f;
            return min > 0 ? $"{min}:{sec:00.00}" : $"{sec:0.00}s";
        }
    }
}
