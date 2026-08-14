using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Cup data collection (TEST_LAB "measure, don't guess"): every finished round
    /// appends one CSV row per racer + a summary row for the player's laps to
    /// rq_tournament_report.csv in persistentDataPath (device) — and, in the editor,
    /// mirrored to the project root next to rq_feel_telemetry.csv so analysis tools
    /// find both in one place. Plain CSV so the improvement-plan pipeline (or a
    /// spreadsheet) reads it with zero tooling.
    /// </summary>
    public static class TournamentTelemetry
    {
        private const string FileName = "rq_tournament_report.csv";
        private const string Header =
            "cup_round,track,scene,position,racer,is_player,points,best_lap_s,player_best_lap_s,player_race_time_s,player_lap_times_s,date";

        public static string DevicePath => Path.Combine(Application.persistentDataPath, FileName);

        public static void WriteRound(int roundNumber, string trackName, string sceneName,
            List<string> finishOrder, IReadOnlyList<float> bestLaps, int playerRank,
            float playerBestLap, float playerRaceTime, IReadOnlyList<float> playerLapTimes)
        {
            var sb = new StringBuilder(1024);
            string date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string laps = playerLapTimes == null ? "" : string.Join("|",
                System.Linq.Enumerable.Select(playerLapTimes, t => t.ToString("F3")));

            for (int pos = 0; pos < finishOrder.Count; pos++)
            {
                bool isPlayer = pos + 1 == playerRank;
                // F5: every racer's own best lap (FieldLapTimer); empty = none registered.
                float best = bestLaps != null && pos < bestLaps.Count
                    ? bestLaps[pos] : float.PositiveInfinity;
                sb.Append(roundNumber).Append(',')
                  .Append(Escape(trackName)).Append(',')
                  .Append(Escape(sceneName)).Append(',')
                  .Append(pos + 1).Append(',')
                  .Append(Escape(finishOrder[pos])).Append(',')
                  .Append(isPlayer ? 1 : 0).Append(',')
                  .Append(TournamentSeries.PointsForRank(pos + 1)).Append(',')
                  .Append(float.IsInfinity(best) || float.IsNaN(best) || best <= 0f
                      ? "" : best.ToString("F3")).Append(',')
                  .Append(isPlayer ? playerBestLap.ToString("F3") : "").Append(',')
                  .Append(isPlayer ? playerRaceTime.ToString("F3") : "").Append(',')
                  .Append(isPlayer ? laps : "").Append(',')
                  .Append(date).AppendLine();
            }

            Append(DevicePath, sb.ToString());
#if UNITY_EDITOR
            // Mirror next to the feel telemetry so the test lab reads one folder.
            Append(Path.Combine(Directory.GetParent(Application.dataPath).FullName, FileName),
                sb.ToString());
#endif
            Utility.GameLogger.Log(
                $"Cup round {roundNumber} telemetry written ({finishOrder.Count} rows).",
                Utility.Tag.TRACK);
        }

        private static void Append(string path, string rows)
        {
            try
            {
                // Schema changed (F5 added best_lap_s): rotate any old-header file
                // aside so no file ever mixes two column layouts.
                if (File.Exists(path) && FirstLine(path) != Header)
                {
                    string legacy = path + ".pre-botlaps.bak";
                    if (File.Exists(legacy)) File.Delete(legacy);
                    File.Move(path, legacy);
                }
                if (!File.Exists(path)) File.WriteAllText(path, Header + "\n" + rows);
                else File.AppendAllText(path, rows);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[CUP] Telemetry write failed ({path}): {e.Message}");
            }
        }

        private static string FirstLine(string path)
        {
            using var reader = new StreamReader(path);
            return reader.ReadLine();
        }

        private static string Escape(string v) =>
            v != null && (v.Contains(",") || v.Contains("\""))
                ? "\"" + v.Replace("\"", "\"\"") + "\""
                : v ?? "";
    }
}
