using System.Collections.Generic;
using UnityEngine;
using RacingProject.GameFlow;
using RacingProject.Track;

namespace RacingProject.UI
{
    /// <summary>
    /// The Ignition Cup standings table — raised after every cup round instead of the
    /// normal results screen. POS · RACER · ROUND · TOTAL, player row highlighted, the
    /// round winner gets their persona line (STORY_WORLD §3 — rivals talk). After the
    /// final round: hands off to TournamentVictoryCinematic, then shows the champion
    /// table with the cup banner.
    /// </summary>
    public class TournamentStandingsScreen : MonoBehaviour
    {
        private enum Mode { RoundTable, Cinematic, ChampionTable }
        private Mode _mode = Mode.RoundTable;

        private List<TournamentSeries.StandingRow> _rows;
        private TournamentSeries.RoundResult _lastRound;
        private string _winnerLine = "";
        private Vector2 _scroll;
        private GUIStyle _rowStyle, _rowBoldStyle, _headStyle;
        private float _autoAdvanceAt = -1f;

        public static void Show()
        {
            if (Object.FindFirstObjectByType<TournamentStandingsScreen>() != null) return;
            new GameObject("TournamentStandingsScreen").AddComponent<TournamentStandingsScreen>();
        }

        private void Start()
        {
            _rows = TournamentSeries.SortedStandings();
            var history = TournamentSeries.History;
            _lastRound = history.Count > 0 ? history[history.Count - 1] : null;

            // The round winner speaks — find their persona line on the tagged car.
            if (_lastRound != null && _lastRound.finishOrder.Count > 0)
            {
                string winner = _lastRound.finishOrder[0];
                foreach (var id in FindObjectsByType<Vehicle.RacerIdentity>(FindObjectsSortMode.None))
                    if (id.DisplayName == winner && !string.IsNullOrEmpty(id.ResultLine))
                    { _winnerLine = $"{winner}: “{id.ResultLine}”"; break; }
            }
        }

        /// <summary>Hands-free cup: while X-10 drives, the table lingers 6s and the
        /// screen presses its own buttons (next round → crown → final table).</summary>
        private void Update()
        {
            if (!GameSession.BotPilot || _mode == Mode.Cinematic) return;
            if (_autoAdvanceAt < 0f) _autoAdvanceAt = Time.unscaledTime + 6f;
            if (Time.unscaledTime < _autoAdvanceAt) return;
            _autoAdvanceAt = -1f;

            if (_mode == Mode.ChampionTable) return; // journey's end — table stays up
            if (TournamentSeries.CupComplete)
            {
                _mode = Mode.Cinematic;
                CameraRig.TournamentVictoryCinematic.Play(
                    TournamentSeries.ChampionName(),
                    () => _mode = Mode.ChampionTable);
            }
            else
            {
                RaceStartGate.IsLocked = false;
                TournamentSeries.RoundLaunchPending = true;
                LoadingScreenController.NextScene = TournamentSeries.CurrentRoundScene();
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    GameFlowSettings.Instance != null
                        ? GameFlowSettings.Instance.loadingScene : "Loading");
            }
        }

        private void OnGUI()
        {
            if (_mode == Mode.Cinematic) return; // the cinematic owns the screen

            float w = Screen.width, h = Screen.height;
            bool finale = TournamentSeries.CupComplete;

            float pw = Mathf.Min(w * 0.72f, 860f);
            float ph = Mathf.Min(h * 0.88f, 720f);
            var panel = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);

            string stripe = _mode == Mode.ChampionTable
                ? "IGNITION CUP — FINAL CLASSIFICATION"
                : $"IGNITION CUP — ROUND {TournamentSeries.RoundIndex}/{TournamentSeries.RoundCount}";
            RacingHudTheme.DrawRacingPanel(panel, stripe);

            _headStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.045f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };
            _rowStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };
            _rowBoldStyle ??= new GUIStyle(_rowStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = RacingHudTheme.AccentYellow }
            };

            float y = panel.y + 26f;
            if (_mode == Mode.ChampionTable)
            {
                string champ = TournamentSeries.ChampionName();
                _headStyle.normal.textColor = RacingHudTheme.AccentYellow;
                GUI.Label(new Rect(panel.x, y, panel.width, 46f),
                    $"🏆  {champ} TAKES THE CUP", _headStyle);
                y += 52f;
                GUI.Label(new Rect(panel.x, y, panel.width, 22f),
                    "Four rounds. Every point earned on track.", RacingHudTheme.LabelStyle(14));
                y += 30f;
            }
            else
            {
                var round = _lastRound;
                _headStyle.normal.textColor =
                    round != null && round.playerRank == 1
                        ? RacingHudTheme.AccentYellow : RacingHudTheme.TextPrimary;
                GUI.Label(new Rect(panel.x, y, panel.width, 46f),
                    round != null ? $"{round.trackName} — P{round.playerRank}" : "ROUND COMPLETE",
                    _headStyle);
                y += 50f;
                if (round != null)
                {
                    GUI.Label(new Rect(panel.x, y, panel.width, 22f),
                        $"Best lap {round.playerBestLap:F2}s · race {round.playerRaceTime:F1}s · " +
                        $"+{TournamentSeries.PointsForRank(round.playerRank)} pts",
                        RacingHudTheme.LabelStyle(14));
                    y += 26f;
                }
                if (!string.IsNullOrEmpty(_winnerLine))
                {
                    GUI.Label(new Rect(panel.x, y, panel.width, 22f), _winnerLine,
                        RacingHudTheme.LabelStyle(13));
                    y += 26f;
                }
            }

            // ---- the table ----
            float tableX = panel.x + pw * 0.08f;
            float colPos = 46f, colPts = 84f;
            float colName = pw * 0.84f - colPos - colPts * 2f;
            GUI.Label(new Rect(tableX, y, colPos, 20f), "POS", RacingHudTheme.LabelStyle(12));
            GUI.Label(new Rect(tableX + colPos, y, colName, 20f), "  RACER", RacingHudTheme.LabelStyle(12));
            GUI.Label(new Rect(tableX + colPos + colName, y, colPts, 20f), "ROUND", RacingHudTheme.LabelStyle(12));
            GUI.Label(new Rect(tableX + colPos + colName + colPts, y, colPts, 20f), "TOTAL", RacingHudTheme.LabelStyle(12));
            y += 22f;
            RacingHudTheme.DrawRacingStripe(new Rect(tableX, y, pw * 0.84f, 5f),
                RacingHudTheme.PanelBorder);
            y += 10f;

            float rowH = 25f;
            float listH = panel.yMax - 108f - y;
            int visible = Mathf.Max(1, Mathf.FloorToInt(listH / rowH));
            var viewRect = new Rect(tableX, y, pw * 0.84f, listH);
            var contentRect = new Rect(0f, 0f, pw * 0.84f - 20f, _rows.Count * rowH);
            _scroll = GUI.BeginScrollView(viewRect, _scroll, contentRect);
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                var style = row.IsPlayer ? _rowBoldStyle : _rowStyle;
                float ry = i * rowH;
                if (row.IsPlayer)
                {
                    GUI.color = new Color(1f, 0.541f, 0f, 0.12f); // Afterburn Amber #FF8A00 (APEX)
                    GUI.DrawTexture(new Rect(0f, ry, contentRect.width, rowH),
                        Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
                var posStyle = new GUIStyle(style);
                posStyle.normal.textColor = RacingHudTheme.PositionColor(i + 1);
                GUI.Label(new Rect(0f, ry, colPos, rowH), $"P{i + 1}", posStyle);
                GUI.Label(new Rect(colPos, ry, colName, rowH), "  " + row.Name, style);
                GUI.Label(new Rect(colPos + colName, ry, colPts, rowH),
                    RoundPointsFor(row.Name), style);
                GUI.Label(new Rect(colPos + colName + colPts, ry, colPts, rowH),
                    row.Points.ToString(), style);
            }
            GUI.EndScrollView();

            // ---- buttons ----
            float btnW = 250f, btnH = 62f;
            float by = panel.yMax - 92f;
            if (_mode == Mode.ChampionTable)
            {
                if (RacingHudTheme.ChunkyButton(
                    new Rect(panel.x + (pw - btnW) * 0.5f, by, btnW, btnH),
                    "BACK TO THE PADDOCK", RacingHudTheme.AccentOrange))
                {
                    TournamentSeries.Abandon(); // cup done — clear the slate
                    GoToMenu();
                }
            }
            else if (finale)
            {
                if (RacingHudTheme.ChunkyButton(
                    new Rect(panel.x + (pw - btnW) * 0.5f, by, btnW, btnH),
                    "CROWN THE CHAMPION", RacingHudTheme.AccentOrange))
                {
                    _mode = Mode.Cinematic;
                    CameraRig.TournamentVictoryCinematic.Play(
                        TournamentSeries.ChampionName(),
                        () => _mode = Mode.ChampionTable);
                }
            }
            else
            {
                var next = TournamentSeries.CurrentRound;
                if (RacingHudTheme.ChunkyButton(
                    new Rect(panel.x + 36f, by, btnW, btnH),
                    $"NEXT: {next.TrackName.ToUpperInvariant()}", RacingHudTheme.AccentOrange, 18))
                {
                    RaceStartGate.IsLocked = false;
                    TournamentSeries.RoundLaunchPending = true;
                    LoadingScreenController.NextScene = TournamentSeries.CurrentRoundScene();
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        GameFlowSettings.Instance != null
                            ? GameFlowSettings.Instance.loadingScene : "Loading");
                }
                if (RacingHudTheme.ChunkyButton(
                    new Rect(panel.xMax - 36f - 190f, by, 190f, btnH),
                    "PIT OUT", new Color(0.16f, 0.24f, 0.5f)))
                {
                    GoToMenu(); // standings persist — the cup resumes from the menu
                }
            }
        }

        /// <summary>Points this racer scored in the just-finished round ("—" if none).</summary>
        private string RoundPointsFor(string name)
        {
            if (_lastRound == null) return "—";
            int pos = _lastRound.finishOrder.IndexOf(name);
            int pts = pos >= 0 ? TournamentSeries.PointsForRank(pos + 1) : 0;
            return pts > 0 ? "+" + pts : "—";
        }

        private static void GoToMenu()
        {
            RaceStartGate.IsLocked = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                GameFlowSettings.Instance != null
                    ? GameFlowSettings.Instance.mainMenuScene : "MainMenu");
        }
    }
}
