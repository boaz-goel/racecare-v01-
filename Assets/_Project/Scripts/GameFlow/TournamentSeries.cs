using System.Collections.Generic;
using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE IGNITION CUP — a local 4-round championship over the bot grid (the offline
    /// "local tournament" from RACEQUEST_NETWORKING_SPEC Layer 1, run today on Layer 3
    /// bots; the points math is transparent and server-portable for the V2 online cup).
    /// Static session state in the GameSession mold; survives app restarts via
    /// PlayerPrefs JSON so a cup can be finished across sessions.
    /// F1-style points, top 10 score: 25-18-15-12-10-8-6-4-2-1. No RNG anywhere —
    /// finishing order is the only input (GAME_DESIGN hard line).
    /// </summary>
    public static class TournamentSeries
    {
        public struct Round
        {
            public string TrackName;   // player-facing, naming law (STORY_WORLD §4)
            public string Location;    // flavor line for the scenario/standings screens
            public string SceneName;   // preferred baked scene; falls back to raceScene
        }

        /// <summary>The calendar. Scenes fall back to the shipped race scene when a
        /// dedicated track scene isn't in the build (single-track APKs still get a
        /// full 4-round cup — same venue, four heats).</summary>
        public static readonly Round[] Rounds =
        {
            new Round { TrackName = "Static Alley",       Location = "City circuit — the walls have opinions",       SceneName = "Race_StaticAlley" },
            new Round { TrackName = "Vulture Pass",       Location = "Canyon rally — high desert, no mercy",         SceneName = "Race_VulturePass" },
            new Round { TrackName = "Driftwood Bay",      Location = "Tropical sprint — paradise at 300",            SceneName = "Race_DriftwoodBay" },
            new Round { TrackName = "Tropicana Downhill", Location = "The mountain finale — all downhill from here", SceneName = "Race_TropicanaDownhill" },
        };

        private static readonly int[] PointsForPosition = { 25, 18, 15, 12, 10, 8, 6, 4, 2, 1 };

        [System.Serializable]
        public class RoundResult
        {
            public string trackName;
            public List<string> finishOrder = new();
            public int playerRank;
            public float playerBestLap;
            public float playerRaceTime;
        }

        [System.Serializable]
        private class SaveState
        {
            public bool active;
            public int roundIndex;
            public List<string> names = new();
            public List<int> points = new();
            public List<RoundResult> history = new();
        }

        private const string SaveKey = "rq_cup_state";

        private static SaveState _state;

        private static SaveState State
        {
            get
            {
                if (_state != null) return _state;
                string json = PlayerPrefs.GetString(SaveKey, "");
                _state = string.IsNullOrEmpty(json)
                    ? new SaveState()
                    : JsonUtility.FromJson<SaveState>(json) ?? new SaveState();
                return _state;
            }
        }

        public static bool IsActive => State.active;
        public static int RoundIndex => State.roundIndex;
        public static int RoundCount => Rounds.Length;
        public static Round CurrentRound => Rounds[Mathf.Clamp(State.roundIndex, 0, Rounds.Length - 1)];
        public static bool CupComplete => State.active && State.roundIndex >= Rounds.Length;
        public static IReadOnlyList<RoundResult> History => State.history;

        /// <summary>True when a saved cup is waiting mid-championship (resume offer).</summary>
        public static bool HasUnfinishedCup => State.active && !CupComplete && State.roundIndex > 0;

        /// <summary>Armed by the CUP button / NEXT-round button, consumed by the race
        /// bootstrap. In-memory only: a saved cup never hijacks a normal START RACE —
        /// rounds run exclusively through the cup flow.</summary>
        public static bool RoundLaunchPending { get; set; }

        private const string AutoRunKey = "rq_cup_autorun";

        /// <summary>Arm a hands-free cup (editor auto-run / soak test): persisted so it
        /// survives the play-mode domain reload, consumed on the first round launch.
        /// The standings screen auto-advances while the autopilot drives.</summary>
        public static void ArmAutoRun() => PlayerPrefs.SetInt(AutoRunKey, 1);

        public static bool ConsumeRoundLaunch()
        {
            bool autoRun = PlayerPrefs.GetInt(AutoRunKey, 0) == 1;
            bool launch = (RoundLaunchPending || autoRun) && IsActive && !CupComplete;
            RoundLaunchPending = false;
            if (autoRun && launch) PlayerPrefs.DeleteKey(AutoRunKey);
            return launch;
        }

        public static void StartNew()
        {
            _state = new SaveState { active = true, roundIndex = 0 };
            Save();
        }

        public static void Abandon()
        {
            _state = new SaveState();
            Save();
        }

        /// <summary>Scene to load for the current round — the baked track scene when it
        /// shipped in this build, otherwise the default race scene.</summary>
        public static string CurrentRoundScene()
        {
            var round = CurrentRound;
            if (Application.CanStreamedLevelBeLoaded(round.SceneName))
                return round.SceneName;
            return GameFlowSettings.Instance != null ? GameFlowSettings.Instance.raceScene : "Prototype";
        }

        /// <summary>Award points for a finished round. Order = finishing order, names as
        /// shown in standings. Advances the round counter.</summary>
        public static void RecordRoundResult(List<string> finishOrder, int playerRank,
            float playerBestLap, float playerRaceTime)
        {
            var s = State;
            if (!s.active || finishOrder == null || finishOrder.Count == 0) return;

            for (int pos = 0; pos < finishOrder.Count; pos++)
            {
                int pts = pos < PointsForPosition.Length ? PointsForPosition[pos] : 0;
                int idx = s.names.IndexOf(finishOrder[pos]);
                if (idx < 0) { s.names.Add(finishOrder[pos]); s.points.Add(pts); }
                else s.points[idx] += pts;
            }

            s.history.Add(new RoundResult
            {
                trackName = CurrentRound.TrackName,
                finishOrder = new List<string>(finishOrder),
                playerRank = playerRank,
                playerBestLap = playerBestLap,
                playerRaceTime = playerRaceTime
            });
            s.roundIndex++;
            Save();
        }

        public struct StandingRow
        {
            public string Name;
            public int Points;
            public bool IsPlayer;
        }

        /// <summary>Championship table, highest points first. Ties break by earlier
        /// better finish (stable order of first entry — transparent and explainable).</summary>
        public static List<StandingRow> SortedStandings()
        {
            var s = State;
            var rows = new List<StandingRow>(s.names.Count);
            for (int i = 0; i < s.names.Count; i++)
                rows.Add(new StandingRow
                {
                    Name = s.names[i],
                    Points = i < s.points.Count ? s.points[i] : 0,
                    IsPlayer = s.names[i].StartsWith(TournamentRoster.PlayerName)
                });
            rows.Sort((a, b) => b.Points.CompareTo(a.Points));
            return rows;
        }

        public static string ChampionName()
        {
            var rows = SortedStandings();
            return rows.Count > 0 ? rows[0].Name : "";
        }

        /// <summary>Points scored by a racer in a given round (0 if unscored).</summary>
        public static int PointsForRank(int rank) =>
            rank >= 1 && rank <= PointsForPosition.Length ? PointsForPosition[rank - 1] : 0;

        private static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(State));
            PlayerPrefs.Save();
        }
    }
}
