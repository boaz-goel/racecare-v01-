using UnityEngine;
using UnityEngine.SceneManagement;
using RacingProject.Track;
using RacingProject.UI;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// In-race FTUE UI overlay: shows calibration header, detects race finish,
    /// shows win/loss, records result, and returns to menu.
    /// Self-spawns only in race scenes (LapTracker present) while FTUE is active.
    /// </summary>
    public class FtueRaceOverlay : MonoBehaviour
    {
        private LapTracker _lap;
        private RacePositionTracker _tracker;
        private FtueDirector.BotProfile _profile;
        private bool _resultShown;
        private bool _playerWon;
        private float _resultAt = -1f;
        private GUIStyle _headerStyle;
        private GUIStyle _resultStyle;
        private GUIStyle _subStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void TrySpawn()
        {
            if (!FtueDirector.IsActive) return;
            if (FindFirstObjectByType<LapTracker>() == null) return;  // not a race scene
            new GameObject("FtueRaceOverlay").AddComponent<FtueRaceOverlay>();
        }

        private void Start()
        {
            _lap     = FindFirstObjectByType<LapTracker>();
            _tracker = FindFirstObjectByType<RacePositionTracker>();
            _profile = FtueDirector.GetBotProfile(FtueDirector.CurrentRace);

            // Configure all bots in the scene with this race's profile
            foreach (var bot in FindObjectsByType<Vehicle.SplineFollowBotDriver>(FindObjectsSortMode.None))
            {
                var p = _profile;
                bot.ConfigureProfile(p.TargetSpeedKmh, p.CornerSpeedScale,
                    p.LookaheadMeters, p.SteerGain, startDelaySeconds: 0f,
                    p.Messiness, p.PerfectLine);
            }
            Debug.Log($"[FTUE] Race {FtueDirector.CurrentRace}/3 — vs. {_profile.BotName}");
        }

        private void Update()
        {
            if (_resultShown || _lap == null || !_lap.RaceFinished) return;
            _resultShown = true;
            _playerWon   = _tracker != null && _tracker.PlayerRank == 1;
            _resultAt    = Time.time;

            Debug.Log($"[FTUE] Race {FtueDirector.CurrentRace}/3 result: {(_playerWon ? "WIN" : "LOSS")}");
        }

        private void OnGUI()
        {
            float w = Screen.width, h = Screen.height;
            EnsureStyles(h);

            if (!_resultShown)
            {
                DrawHeader(w, h);
                return;
            }
            DrawResult(w, h);
        }

        private void DrawHeader(float w, float h)
        {
            // "RACE X of 3" banner top-center
            string label = $"CALIBRATION  ·  RACE {FtueDirector.CurrentRace} OF 3";
            var bg = new Rect(0f, 0f, w, h * 0.08f);
            GUI.color = new Color(0.086f, 0.063f, 0.122f, 0.85f); // Plum Carbon
            GUI.DrawTexture(bg, Texture2D.whiteTexture);
            GUI.color = Color.white;
            _headerStyle.normal.textColor = RacingHudTheme.AccentCyan; // Electric Violet
            GUI.Label(new Rect(0f, h * 0.005f, w, h * 0.07f), label, _headerStyle);

            // "vs. BOT NAME" subtitle
            _subStyle.normal.textColor = new Color(0.86f, 0.82f, 1f, 0.75f);
            GUI.Label(new Rect(0f, h * 0.055f, w, h * 0.04f), $"vs.  {_profile.BotName}", _subStyle);
        }

        private void DrawResult(float w, float h)
        {
            bool isLast = FtueDirector.CurrentRace >= 3;
            float delay = isLast ? 3.5f : 2.5f; // placement screen stays longer

            // Semi-transparent panel
            var panel = new Rect(0f, h * 0.25f, w, h * 0.55f);
            GUI.color = new Color(0.086f, 0.063f, 0.122f, 0.92f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Win/loss headline
            Color headColor = _playerWon
                ? new Color(0.776f, 1f, 0.239f)    // Redline Lime = win
                : new Color(1f, 0.122f, 0.42f);     // Ignition Magenta = loss
            string headline = _playerWon ? "1 S T" : "BEHIND";
            _resultStyle.normal.textColor = headColor;
            GUI.Label(new Rect(0f, h * 0.29f, w, h * 0.22f), headline, _resultStyle);

            _subStyle.normal.textColor = new Color(0.86f, 0.82f, 1f, 0.9f);
            string sub = _playerWon
                ? $"You beat {_profile.BotName}"
                : $"{_profile.BotName} got you — next time";
            GUI.Label(new Rect(0f, h * 0.50f, w, h * 0.06f), sub, _subStyle);

            // Race X of 3 progress
            string prog = $"RACE {FtueDirector.CurrentRace} OF 3 COMPLETE";
            _subStyle.normal.textColor = new Color(0.54f, 0.38f, 1f, 0.75f);
            GUI.Label(new Rect(0f, h * 0.565f, w, h * 0.05f), prog, _subStyle);

            if (isLast)
                DrawPlacement(w, h);

            // Auto-advance or CONTINUE button
            float elapsed = Time.time - _resultAt;
            if (elapsed > delay)
            {
                Advance();
                return;
            }

            // Manual tap to skip wait
            float btnW = Mathf.Min(w * 0.5f, 480f), btnH = h * 0.09f;
            var btnRect = new Rect((w - btnW) * 0.5f, h * 0.73f, btnW, btnH);
            string btnLabel = isLast ? "SEE PLACEMENT" : "NEXT RACE";
            if (RacingHudTheme.HeroButton(btnRect, btnLabel, headColor))
                Advance();
        }

        private void DrawPlacement(float w, float h)
        {
            // Called only during race-3 result. Records and shows final placement.
            // (RecordResult called once in Advance; here we show what's coming.)
            int estimatedWins = FtueDirector.Wins + (_playerWon ? 1 : 0);
            int elo;
            if (estimatedWins >= 3)      elo = 1350;
            else if (estimatedWins == 2) elo = 1250;
            else if (estimatedWins == 1) elo = 1150;
            else                         elo = 1050;

            string league = FtueDirector.LeagueName(elo);
            _subStyle.normal.textColor = new Color(1f, 0.54f, 0f, 0.95f); // Afterburn Amber
            GUI.Label(new Rect(0f, h * 0.62f, w, h * 0.055f),
                $"PLACED  —  {league.ToUpper()} LEAGUE  ·  {elo} ELO", _subStyle);
        }

        private void Advance()
        {
            FtueDirector.RecordResult(_playerWon);
            string menu = GameFlowSettings.Instance != null
                ? GameFlowSettings.Instance.mainMenuScene : "MainMenu";
            SceneManager.LoadScene(menu);
        }

        private void EnsureStyles(float h)
        {
            if (_headerStyle != null) return;
            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize  = Mathf.RoundToInt(h * 0.028f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _resultStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize  = Mathf.RoundToInt(h * 0.17f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize  = Mathf.RoundToInt(h * 0.038f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            if (RacingHudTheme.UiFont != null)
            {
                _headerStyle.font = _resultStyle.font = _subStyle.font = RacingHudTheme.UiFont;
                _headerStyle.fontStyle = _resultStyle.fontStyle = _subStyle.fontStyle = FontStyle.Normal;
            }
        }
    }
}
