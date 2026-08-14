using System.Collections.Generic;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.Track
{
    /// <summary>
    /// Live race ranking: every car's progress = completed laps + distance along the
    /// waypoint path. Lap wraps are detected by the big backwards jump at the line.
    /// Cheap (twice a second) and server-portable later.
    /// </summary>
    public class RacePositionTracker : MonoBehaviour
    {
        private class Entry
        {
            public VehicleController Car;
            public int NearestIdx;
            public float PrevDist;
            public int Laps;
            public float Progress;
            public bool IsPlayer;
            public string Name;
            public Color Color;
        }

        private readonly List<Entry> _entries = new();
        private TrackPathWaypoints _path;
        private float _lapLength;
        private float _nextScanAt;

        // Cached comparison — a lambda here allocates a delegate every scan (zero-alloc
        // law, TEST_LAB §6: no GC during racing).
        private static readonly System.Comparison<Entry> ByProgressDesc =
            (a, b) => b.Progress.CompareTo(a.Progress);

        public struct Standing
        {
            public string Name;
            public Color Color;
            public bool IsPlayer;
        }

        public int PlayerRank { get; private set; } = 1;
        public int TotalCars { get; private set; } = 1;
        public readonly List<Standing> Standings = new();

        private void Start()
        {
            _path = FindFirstObjectByType<TrackPathWaypoints>();
            if (_path == null || _path.Count < 4) { enabled = false; return; }
            _lapLength = 0f;
            for (int i = 1; i < _path.Count; i++)
                _lapLength += Vector3.Distance(_path.GetCenter(i - 1), _path.GetCenter(i));

            int botNumber = 1;
            foreach (var car in FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
            {
                var e = new Entry
                {
                    Car = car,
                    IsPlayer = car.gameObject.name == "PlayerCar"
                };
                // Cast names when tagged (Ignition Cup / rivals); numbered fallback.
                e.Name = Vehicle.RacerIdentity.NameFor(car,
                    e.IsPlayer ? "YOU" : $"RACER {botNumber++}");
                var body = car.transform.Find("Body");
                var r = body != null ? body.GetComponent<MeshRenderer>() : null;
                if (r != null && r.sharedMaterials.Length > 0 && r.sharedMaterials[0] != null)
                {
                    var mat = r.sharedMaterials[0];
                    e.Color = mat.HasProperty("_Color") ? mat.color
                            : mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                            : Color.white;
                }
                else e.Color = Color.white;
                _entries.Add(e);
            }
            TotalCars = _entries.Count;
        }

        /// <summary>Re-read name tags. The cup director applies the cast in its own
        /// Start — Unity's Start order vs ours is arbitrary, so it calls this after
        /// tagging; whichever runs second wins with the same result.</summary>
        public void RefreshNames()
        {
            int botNumber = 1;
            foreach (var e in _entries)
                e.Name = Vehicle.RacerIdentity.NameFor(e.Car,
                    e.IsPlayer ? "YOU" : $"RACER {botNumber++}");
        }

        private void Update()
        {
            if (Time.time < _nextScanAt) return;
            _nextScanAt = Time.time + 0.5f;

            foreach (var e in _entries)
            {
                if (e.Car == null) continue;
                e.NearestIdx = BotPathFollowCore.FindNearestForwardIndex(
                    _path, e.Car.transform.position, e.Car.transform.forward, e.NearestIdx, 30);
                float dist = DistanceAt(e.NearestIdx);
                if (dist < e.PrevDist - _lapLength * 0.5f) e.Laps++;       // crossed the line
                else if (dist > e.PrevDist + _lapLength * 0.5f) e.Laps--;  // reversed over it
                e.PrevDist = dist;
                e.Progress = e.Laps * _lapLength + dist;
            }

            _entries.Sort(ByProgressDesc);
            Standings.Clear();
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].IsPlayer) PlayerRank = i + 1;
                Standings.Add(new Standing
                {
                    Name = _entries[i].Name,
                    Color = _entries[i].Color,
                    IsPlayer = _entries[i].IsPlayer
                });
            }
        }

        private float DistanceAt(int idx)
        {
            // True arc-length from the baked spline distances — corner-dense waypoint
            // runs made the old index-ratio approximation misrank cars mid-corner.
            return _path.GetDistance(idx);
        }
    }
}
