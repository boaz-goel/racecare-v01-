using System.Collections.Generic;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.Track
{
    /// <summary>
    /// Field-wide lap clock (improvement plan F5): LapTracker times the player only,
    /// so cup CSV bot rows carried position and points but no times — tier
    /// calibration (TEST_LAB §7D fast-vs-sloppy gap 8–12%) couldn't be verified
    /// from a cup run. This reuses the same Checkpoint.Passed events with per-car
    /// gate-order state (anti-skip, spawn-overlap-proof — identical rules to
    /// LapTracker) and the same green-light clock, for every VehicleController.
    /// Diagnostic only: the player's official time stays with LapTracker.
    /// </summary>
    public class FieldLapTimer : MonoBehaviour
    {
        private class CarClock
        {
            public VehicleController Car;
            public int NextGate = 1;
            public float LapStartClock;
            public float BestLap = float.PositiveInfinity;
            public int LapsDone;
        }

        // Two colliders on one rigidbody crossing the line the same frame, or a
        // gate misconfiguration, can never be a real lap; no track laps under 5s.
        private const float MinLapSeconds = 5f;

        private readonly Dictionary<VehicleController, CarClock> _cars = new();
        private Checkpoint[] _checkpoints;
        private int _maxGate;
        private float _clock;

        public static FieldLapTimer Ensure()
        {
            var timer = FindFirstObjectByType<FieldLapTimer>();
            if (timer == null)
                timer = new GameObject("FieldLapTimer").AddComponent<FieldLapTimer>();
            return timer;
        }

        private void Start()
        {
            _checkpoints = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None);
            foreach (var cp in _checkpoints)
            {
                if (cp.Index > _maxGate) _maxGate = cp.Index;
                cp.Passed += OnCheckpointPassed;
            }
            foreach (var car in FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
                _cars[car] = new CarClock { Car = car };
        }

        private void OnDestroy()
        {
            if (_checkpoints == null) return;
            foreach (var cp in _checkpoints)
                if (cp != null) cp.Passed -= OnCheckpointPassed;
        }

        private void Update()
        {
            // Same clock rule as LapTracker: time exists only after the lights go green.
            if (!RaceStartGate.IsLocked) _clock += Time.deltaTime;
        }

        private void OnCheckpointPassed(Checkpoint cp, Collider other)
        {
            var car = other.attachedRigidbody != null
                ? other.attachedRigidbody.GetComponent<VehicleController>()
                : other.GetComponentInParent<VehicleController>();
            if (car == null || !_cars.TryGetValue(car, out var clock)) return;

            if (cp.IsFinishLine)
            {
                // Finish counts only after every intermediate gate (1..max) was
                // crossed in order — spawn overlap and cut laps are ignored.
                if (clock.NextGate > _maxGate)
                {
                    float lapTime = _clock - clock.LapStartClock;
                    if (lapTime > MinLapSeconds)
                    {
                        clock.LapsDone++;
                        if (lapTime < clock.BestLap) clock.BestLap = lapTime;
                    }
                    clock.LapStartClock = _clock;
                    clock.NextGate = 1;
                }
                return;
            }

            if (cp.Index == clock.NextGate) clock.NextGate++;
        }

        /// <summary>Best registered lap for the racer with this display name
        /// (RacerIdentity cast name in the cup). False until a lap completes.</summary>
        public bool TryGetBestLap(string racerName, out float bestLap)
        {
            foreach (var kv in _cars)
            {
                var clock = kv.Value;
                if (clock.Car == null) continue;
                if (RacerIdentity.NameFor(clock.Car, clock.Car.gameObject.name) != racerName)
                    continue;
                bestLap = clock.BestLap;
                return !float.IsPositiveInfinity(bestLap);
            }
            bestLap = float.PositiveInfinity;
            return false;
        }
    }
}
