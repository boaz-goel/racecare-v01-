using UnityEngine;
using RacingProject.Track;
using RacingProject.GameFlow;

namespace RacingProject.UI
{
    /// <summary>
    /// Race End screen (manifest SPEC 1): final position, total laps, best lap, the local
    /// top-5 leaderboard for this track, and RESTART / MENU buttons — chunky theme.
    /// </summary>
    public class RaceResultsScreen : MonoBehaviour
    {
        private LapTracker _lap;
        private RacePositionTracker _tracker;
        private GUIStyle _titleStyle;
        private GUIStyle _lineStyle;
        private System.Collections.Generic.List<RaceAnalytics.LeaderboardEntry> _board;

        private void Start()
        {
            var rm = GameObject.Find("RaceManager");
            _lap = rm != null ? rm.GetComponent<LapTracker>() : null;
            _tracker = FindFirstObjectByType<RacePositionTracker>();
        }

        private bool _celebrationStarted, _celebrationDone;

        /// <summary>
        /// A beat before the numbers. Boaz, 2026-08-12: "I want a transition after finishing,
        /// like at the end of a tournament."
        ///
        /// Crossing the line used to snap straight to a results panel on the same frame, so
        /// the moment the player actually earned — the last corner, the finish — was over
        /// before they could feel it, replaced by a table. The cup ending already has the
        /// right beat: a slow rising orbit of the car under fireworks, a title card, then
        /// the standings. That cinematic is reused here rather than rebuilt, which also
        /// means one thing to maintain instead of two that drift apart.
        ///
        /// The wording is NOT reused. A gold "IGNITION CUP CHAMPION" card after a single
        /// practice lap reads as a lie, so the line matches what actually happened — and
        /// finishing seventh says so.
        /// </summary>
        private void Update()
        {
            if (_celebrationStarted || TournamentDirector.RoundInProgress) return;
            if (_lap == null || !_lap.RaceFinished) return;

            _celebrationStarted = true;
            int rank = _tracker != null ? _tracker.PlayerRank : 1;
            int total = _tracker != null ? _tracker.TotalCars : 1;

            CameraRig.TournamentVictoryCinematic.Play(
                "YOU",
                () => _celebrationDone = true,
                rank == 1 ? "WINNER" : $"FINISHED P{rank}/{total}",
                rank == 1 ? "Nobody got past you." : $"Best lap {_lap.BestLapTime:F2}s");
        }

        private void OnGUI()
        {
            // Cup rounds end on the championship standings table, not this screen.
            if (TournamentDirector.RoundInProgress) return;
            if (_lap == null || !_lap.RaceFinished) return;
            // Hold the panel back until the finish beat has played. The cinematic is
            // tap-to-skip, so this never traps anyone who just wants their time.
            if (!_celebrationDone) return;

            float w = Screen.width, h = Screen.height;
            var panel = new Rect(w * 0.5f - 240f, h * 0.5f - 220f, 480f, 440f);
            RacingHudTheme.DrawRacingPanel(panel, "RACE COMPLETE");

            _titleStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 40,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _lineStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };

            int rank = _tracker != null ? _tracker.PlayerRank : 1;
            int total = _tracker != null ? _tracker.TotalCars : 1;
            _titleStyle.normal.textColor = rank == 1
                ? RacingHudTheme.AccentYellow : RacingHudTheme.TextPrimary;
            GUI.Label(new Rect(panel.x, panel.y + 24f, panel.width, 60f),
                rank == 1 ? "🏆 P1 — WINNER!" : $"FINISH — P{rank}/{total}", _titleStyle);

            GUI.Label(new Rect(panel.x, panel.y + 92f, panel.width, 26f),
                $"BEST LAP   {_lap.BestLapTime:F2}s", _lineStyle);

            // Local top-5 for this track — loaded once; the old per-frame
            // LoadLeaderboard() parsed PlayerPrefs JSON on every OnGUI pass.
            var board = _board ??= RaceAnalytics.LoadLeaderboard();
            float y = panel.y + 132f;
            GUI.Label(new Rect(panel.x, y, panel.width, 22f), "— LOCAL BEST LAPS —",
                RacingHudTheme.LabelStyle(13));
            y += 26f;
            for (int i = 0; i < board.Count && i < 5; i++)
            {
                GUI.Label(new Rect(panel.x, y, panel.width, 22f),
                    $"{i + 1}.  {board[i].bestLap:F2}s   ({board[i].date})", _lineStyle);
                y += 24f;
            }

            float btnW = 190f, btnH = 62f;
            if (RacingHudTheme.ChunkyButton(
                new Rect(panel.x + 36f, panel.yMax - 92f, btnW, btnH),
                "RESTART", RacingHudTheme.AccentOrange))
            {
                RaceStartGate.IsLocked = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
            if (RacingHudTheme.ChunkyButton(
                new Rect(panel.xMax - 36f - btnW, panel.yMax - 92f, btnW, btnH),
                "MENU", new Color(0.16f, 0.24f, 0.5f)))
            {
                RaceStartGate.IsLocked = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    GameFlowSettings.Instance != null ? GameFlowSettings.Instance.mainMenuScene : "MainMenu");
            }
        }
    }
}
