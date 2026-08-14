using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Manifest SPEC 4 (MVP): local race analytics + leaderboard, no server.
    /// Watches the player's LapTracker, records every lap, and at race end:
    ///  - persists the top-5 best laps for this track (PlayerPrefs, JSON)
    ///  - writes a human-readable TestResults.txt (validation protocol).
    /// </summary>
    public class RaceAnalytics : MonoBehaviour
    {
        [System.Serializable]
        public class LeaderboardEntry
        {
            public string name;
            public float bestLap;
            public string date;
        }

        [System.Serializable]
        private class LeaderboardData
        {
            public List<LeaderboardEntry> entries = new();
        }

        public static IReadOnlyList<float> LapTimes => _lapTimes;
        public static List<LeaderboardEntry> LoadLeaderboard() => Load().entries;

        private static readonly List<float> _lapTimes = new();

        private static LeaderboardData Load()
        {
            string json = PlayerPrefs.GetString(TrackKey, "");
            if (string.IsNullOrEmpty(json)) return new LeaderboardData();
            var data = JsonUtility.FromJson<LeaderboardData>(json);
            return data ?? new LeaderboardData();
        }

        private static string TrackKey => "rq_lb_" + SceneKey();
        private static string SceneKey() =>
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        private LapTracker _lap;
        private int _seenLaps;
        private bool _finalized;
        private float _raceStartTime = -1f;

        private void Start()
        {
            var rm = GameObject.Find("RaceManager");
            _lap = rm != null ? rm.GetComponent<LapTracker>() : null;
            _lapTimes.Clear();

            if (!PlayerPrefs.HasKey("rq_first_race_logged"))
            {
                RacingProject.Backend.BackendService.LogEvent("first_race",
                    ("track", SceneKey()));
                PlayerPrefs.SetInt("rq_first_race_logged", 1);
                PlayerPrefs.Save();
            }
            // music removed by request — sound = engine + faint heartbeat only
            RacingProject.UI.DashboardHud.Ensure();
            RacingProject.UI.SmokeDesignerHud.Ensure(); // F6 on desktop, ⚙ → SMOKE TUNER on phone
            RacingProject.GameFlow.RaceMusicSynth.EnsureInRace(); // was never called — race music never played
            RacingProject.UI.PauseMenu.Ensure(); // ⏸ pause button + resume/restart/exit/mute
            RacingProject.UI.EnergyMeterHud.Ensure();

            // garage choice applies itself to EVERY car — player + bots. Editor menus
            // 19/20 are now manual overrides only.
            foreach (var vc in FindObjectsByType<RacingProject.Vehicle.VehicleController>(
                         FindObjectsSortMode.None))
                if (vc.GetComponent<RacingProject.GameFlow.PlayerSkinApplier>() == null)
                    vc.gameObject.AddComponent<RacingProject.GameFlow.PlayerSkinApplier>();
        }

        private void Update()
        {
            if (_lap == null) return;
            if (_raceStartTime < 0f && !RaceStartGate.IsLocked)
                _raceStartTime = Time.time;

            if (_lap.CurrentLap > _seenLaps)
            {
                _seenLaps = _lap.CurrentLap;
                _lapTimes.Add(_lap.LastLapTime);
            }

            if (_lap.RaceFinished && !_finalized)
            {
                _finalized = true;
                FinalizeRace();
            }
        }

        private void FinalizeRace()
        {
            float total = _raceStartTime >= 0f ? Time.time - _raceStartTime : 0f;

            // FIREWORKS over the finish line 🎆
            var finish = GameObject.Find("Checkpoint_0_Finish");
            RacingProject.Environment.FinishFireworks.Celebrate(
                finish != null ? finish.transform.position : transform.position);

            // ART_DIRECTION §3.2 "Race finish": slow-mo 0.5x for 1.2s + UI slam-in.
            StartCoroutine(SlowMoRoutine());
            UI.RaceFinishBanner.Show();

            // ── Cloud: analytics + Elo ───────────────────────────────────────
            var tracker  = FindFirstObjectByType<RacePositionTracker>();
            int position = tracker != null ? tracker.PlayerRank : 1;
            string track = SceneKey();

            RacingProject.Backend.BackendService.LogEvent("race_complete",
                ("track",    track),
                ("best_lap", _lap.BestLapTime),
                ("position", position),
                ("total_s",  total));

            var opp = RacingProject.Backend.BackendService.CurrentOpponent;
            if (opp.HasValue)
            {
                bool won = _lap.BestLapTime < opp.Value.LapTime;
                _ = RacingProject.Backend.BackendService.SubmitRaceResultAsync(
                        track, _lap.BestLapTime, opp.Value.Elo, won);
            }
            // ────────────────────────────────────────────────────────────────

            var data = Load();
            data.entries.Add(new LeaderboardEntry
            {
                name = "YOU",
                bestLap = _lap.BestLapTime,
                date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm")
            });
            data.entries.Sort((a, b) => a.bestLap.CompareTo(b.bestLap));
            if (data.entries.Count > 5) data.entries.RemoveRange(5, data.entries.Count - 5);
            PlayerPrefs.SetString(TrackKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("RACEQUEST TEST RESULTS");
            sb.AppendLine($"Track: {SceneKey()}   Date: {System.DateTime.Now}");
            for (int i = 0; i < _lapTimes.Count; i++)
                sb.AppendLine($"Lap {i + 1}: {_lapTimes[i]:F2}s");
            sb.AppendLine($"Best lap: {_lap.BestLapTime:F2}s");
            sb.AppendLine($"Total race time: {total:F2}s");
            if (tracker != null)
                sb.AppendLine($"Final position: P{position}/{tracker.TotalCars}");
            try
            {
                File.WriteAllText(Path.Combine(Application.persistentDataPath, "TestResults.txt"),
                    sb.ToString());
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[ANALYTICS] Could not write TestResults.txt: {e.Message}");
            }
            Utility.GameLogger.Log("Race results saved (leaderboard + TestResults.txt).",
                Utility.Tag.TRACK);
        }

        private IEnumerator SlowMoRoutine()
        {
            Time.timeScale = 0.5f;
            yield return new WaitForSecondsRealtime(1.2f);
            Time.timeScale = 1f;
        }
    }
}
