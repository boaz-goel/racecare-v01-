using System.Collections.Generic;
using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Race-scene orchestrator for the Ignition Cup. Ensured by RaceSessionBootstrap
    /// only while a cup is active. Duties:
    ///  1. Tag the baked grid with the cast (RacerIdentity) so standings read as rivals.
    ///  2. Install the X-10 autopilot on the player car when requested (bot drives the
    ///     whole race — soak tests, LAN demos, difficulty calibration per TEST_LAB §7D).
    ///  3. At player race finish: lock the finishing order from RacePositionTracker,
    ///     award cup points, write telemetry, raise the standings screen.
    /// </summary>
    public class TournamentDirector : MonoBehaviour
    {
        /// <summary>True while the loaded race scene is a cup round (results screen
        /// checks this — cheaper and truer than the persisted IsActive flag).</summary>
        public static bool RoundInProgress { get; private set; }

        private class MarshalWatch
        {
            public VehicleController Car;
            public VehicleResetController Reset;
            public bool IsPlayer;
            public Vector3 RefPos;
            public float RefAt;
        }

        private LapTracker _lap;
        private RacePositionTracker _tracker;
        private FieldLapTimer _fieldTimer;
        private VehicleController _playerCar;
        private float _raceStartTime = -1f;
        private bool _resultRecorded;
        private float _nextHeartbeatAt;
        private float _nextMarshalScanAt;
        private readonly System.Collections.Generic.List<MarshalWatch> _marshal = new();

        public static void Ensure()
        {
            if (FindFirstObjectByType<TournamentDirector>() != null) return;
            new GameObject("TournamentDirector").AddComponent<TournamentDirector>();
        }

        private void Awake() => RoundInProgress = true;
        private void OnDestroy() => RoundInProgress = false;

        private void Start()
        {
            var rm = GameObject.Find("RaceManager");
            _lap = rm != null ? rm.GetComponent<LapTracker>() : null;
            _tracker = FindFirstObjectByType<RacePositionTracker>();
            _fieldTimer = FieldLapTimer.Ensure(); // F5: bot lap times for the cup CSV
            foreach (var vc in FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
            {
                bool isPlayer = vc.gameObject.name == "PlayerCar";
                if (isPlayer) _playerCar = vc;
                var reset = vc.GetComponent<VehicleResetController>();
                if (reset == null) continue;
                _marshal.Add(new MarshalWatch { Car = vc, Reset = reset, IsPlayer = isPlayer });
            }

            ApplyCast();
            if (_tracker != null) _tracker.RefreshNames();
            XTenAutopilot.InstallIfRequested();

            Utility.GameLogger.Log(
                $"Ignition Cup round {TournamentSeries.RoundIndex + 1}/{TournamentSeries.RoundCount}" +
                $" — {TournamentSeries.CurrentRound.TrackName}" +
                (GameSession.BotPilot ? " (X-10 autopilot)" : ""), Utility.Tag.CORE);
        }

        /// <summary>Names ride on the cars: Bot_N gets the cast entry for its grid slot
        /// (BotGridBuilder bakes fastest-first, matching the roster's tier order).</summary>
        private void ApplyCast()
        {
            foreach (var vc in FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
            {
                string n = vc.gameObject.name;
                if (n == "PlayerCar")
                {
                    Tag(vc.gameObject,
                        GameSession.BotPilot ? TournamentRoster.AutopilotPlayerName
                                             : TournamentRoster.PlayerName, "");
                }
                else if (n.StartsWith("Bot_") &&
                         int.TryParse(n.Substring(4), out int slot) &&
                         slot >= 0 && slot < TournamentRoster.Cast.Length)
                {
                    var rival = TournamentRoster.Cast[slot];
                    Tag(vc.gameObject, rival.Name, rival.Line);
                }
            }
        }

        private static void Tag(GameObject car, string name, string line)
        {
            var id = car.GetComponent<RacerIdentity>();
            if (id == null) id = car.AddComponent<RacerIdentity>();
            id.Set(name, line);
        }

        private void Update()
        {
            if (_lap == null || _resultRecorded) return;
            if (_raceStartTime < 0f && !RaceStartGate.IsLocked)
                _raceStartTime = Time.time;

            if (_raceStartTime >= 0f && !_lap.RaceFinished)
            {
                Heartbeat();
                MarshalScan();
            }

            if (!_lap.RaceFinished) return;
            _resultRecorded = true;
            RecordResult();
        }

        /// <summary>Progress line every 20s so headless runs are observable from the log.</summary>
        private void Heartbeat()
        {
            if (Time.time < _nextHeartbeatAt) return;
            _nextHeartbeatAt = Time.time + 20f;
            float kmh = _playerCar != null ? _playerCar.CurrentSpeed * 3.6f : 0f;
            Utility.GameLogger.Log(
                $"[CUP] round {TournamentSeries.RoundIndex + 1} — lap {_lap.CurrentLap + 1}/{_lap.TotalLaps}" +
                $" · lapTime {_lap.CurrentLapTime:F1}s · rank P{(_tracker != null ? _tracker.PlayerRank : 0)}" +
                $" · {kmh:F0} km/h", Utility.Tag.TRACK);
        }

        /// <summary>THE MARSHAL: a beached car (upright, wheel in the air, rocking at
        /// full throttle) never triggers the flip/fall auto-rescue — and a turn-1
        /// pileup can beach half the grid, deadlocking a race (no bot has a teleport
        /// rescue of its own). Net displacement is the honest stuck signal: 60m in
        /// 12s is an 18 km/h average — no legitimate racing moment stays under that
        /// for 12s (off-road recovery alone targets 85 km/h), while beached rocking,
        /// pileup grinding, and donuts all do. Any car below it gets the standard
        /// nearest-waypoint rescue. The player is marshaled only under autopilot —
        /// humans keep R.</summary>
        private void MarshalScan()
        {
            if (Time.time < _nextMarshalScanAt) return;
            _nextMarshalScanAt = Time.time + 1f;
            if (Time.time - _raceStartTime < 6f) return; // grid launch grace

            for (int i = 0; i < _marshal.Count; i++)
            {
                var w = _marshal[i];
                if (w.Car == null || !w.Car.gameObject.activeInHierarchy) continue;
                if (w.IsPlayer && !GameSession.BotPilot) continue;

                Vector3 pos = w.Car.transform.position;
                if (w.RefAt <= 0f || (pos - w.RefPos).sqrMagnitude > 60f * 60f)
                {
                    w.RefPos = pos;
                    w.RefAt = Time.time;
                    continue;
                }
                if (Time.time - w.RefAt < 12f) continue;

                w.RefAt = Time.time;
                w.RefPos = pos;
                Utility.GameLogger.Log(
                    $"[CUP] marshal rescue: {Vehicle.RacerIdentity.NameFor(w.Car, w.Car.name)}",
                    Utility.Tag.TRACK);
                w.Reset.ResetVehicle("cup marshal rescue");
            }
        }

        /// <summary>Positions lock the moment the player crosses the line (arcade
        /// standard) — the live order IS the result.</summary>
        private void RecordResult()
        {
            var order = new List<string>();
            var bestLaps = new List<float>(); // aligned with order; +inf = no lap registered
            int playerRank = 1;
            if (_tracker != null && _tracker.Standings.Count > 0)
            {
                for (int i = 0; i < _tracker.Standings.Count; i++)
                {
                    var s = _tracker.Standings[i];
                    order.Add(s.Name);
                    if (s.IsPlayer) playerRank = i + 1;

                    // Player keeps LapTracker's validated time; bots come from the
                    // field timer (same gate rules, same clock — comparable numbers).
                    float best;
                    if (s.IsPlayer) best = _lap.BestLapTime;
                    else if (_fieldTimer == null || !_fieldTimer.TryGetBestLap(s.Name, out best))
                        best = float.PositiveInfinity;
                    bestLaps.Add(best);
                }
            }
            else
            {
                order.Add(GameSession.BotPilot ? TournamentRoster.AutopilotPlayerName
                                               : TournamentRoster.PlayerName);
                bestLaps.Add(_lap.BestLapTime);
            }

            float raceTime = _raceStartTime >= 0f ? Time.time - _raceStartTime : 0f;
            int roundNumber = TournamentSeries.RoundIndex + 1; // capture before advance
            string track = TournamentSeries.CurrentRound.TrackName;
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            TournamentSeries.RecordRoundResult(order, playerRank, _lap.BestLapTime, raceTime);
            TournamentTelemetry.WriteRound(roundNumber, track, scene, order, bestLaps,
                playerRank, _lap.BestLapTime, raceTime, RaceAnalytics.LapTimes);

            UI.TournamentStandingsScreen.Show();
        }
    }
}
