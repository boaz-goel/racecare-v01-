using UnityEngine;
using RacingProject.Utility;

namespace RacingProject.Track
{
    /// <summary>
    /// Tracks lap progress by enforcing in-order checkpoint passing (anti-skip). Phase 1
    /// single-player: this is the client-side prototype of the validation that will run on the
    /// authoritative server in multiplayer. Never trust client lap times for leaderboards.
    /// </summary>
    public class LapTracker : MonoBehaviour
    {
        [SerializeField] private Checkpoint[] _checkpoints;
        [SerializeField] private int _totalLaps = 3;
        [SerializeField] private Collider _playerCollider;

        public int TotalLaps => _totalLaps;
        public int CurrentLap { get; private set; }
        public float CurrentLapTime { get; private set; }
        public float LastLapTime { get; private set; }
        public float BestLapTime { get; private set; } = float.PositiveInfinity;
        public bool RaceFinished { get; private set; }

        // Next intermediate gate index we require (1-based; index 0 is the finish line).
        // The car spawns inside the finish trigger, so the finish only counts a lap AFTER
        // every intermediate gate (1..N) has been crossed in order.
        private int _nextGate = 1;

        private void Awake()
        {
            // Garage pick wins over the scene's baked default (Boaz 2026-08-03).
            _totalLaps = GameFlow.GameSession.RaceLaps;
        }

        private void OnEnable()
        {
            if (_checkpoints == null) return;
            foreach (var cp in _checkpoints)
                if (cp != null) cp.Passed += OnCheckpointPassed;
        }

        private void OnDisable()
        {
            if (_checkpoints == null) return;
            foreach (var cp in _checkpoints)
                if (cp != null) cp.Passed -= OnCheckpointPassed;
        }

        private void Update()
        {
            // The clock exists only once the lights go green (intro + countdown don't count).
            if (!RaceFinished && !RaceStartGate.IsLocked)
                CurrentLapTime += Time.deltaTime;
        }

        // Highest intermediate gate index (finish line is index 0, so this is length-1).
        private int MaxGate => _checkpoints != null ? _checkpoints.Length - 1 : 0;

        private void OnCheckpointPassed(Checkpoint cp, Collider other)
        {
            if (RaceFinished) return;
            if (_playerCollider != null && other != _playerCollider) return;

            if (cp.IsFinishLine)
            {
                // Finish only counts once every intermediate gate (1..MaxGate) has been
                // passed in order. Before that — including the spawn overlap — ignore it.
                if (_nextGate > MaxGate)
                {
                    CompleteLap();
                    _nextGate = 1; // restart the gate sequence for the next lap
                }
                return;
            }

            // Intermediate gate: only advance on the exact next expected gate (anti-skip).
            if (cp.Index == _nextGate)
                _nextGate++;
        }

        /// <summary>Reset all lap state to a fresh race (used by DifficultyTrackBuilder / re-race).</summary>
        public void ResetRace()
        {
            _nextGate = 1;
            CurrentLap = 0;
            CurrentLapTime = 0f;
            LastLapTime = 0f;
            BestLapTime = float.PositiveInfinity;
            RaceFinished = false;
        }

        private void CompleteLap()
        {
            LastLapTime = CurrentLapTime;
            if (LastLapTime < BestLapTime) BestLapTime = LastLapTime;
            CurrentLap++;
            GameLogger.Log($"Lap {CurrentLap} complete: {LastLapTime:F2}s (best {BestLapTime:F2}s)", Tag.TRACK);
            CurrentLapTime = 0f;

            if (CurrentLap >= _totalLaps)
            {
                RaceFinished = true;
                GameLogger.Log("Race finished.", Tag.TRACK);
            }
        }
    }
}
