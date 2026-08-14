using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>Top-down minimap polyline baked from track waypoints.</summary>
    public class MinimapPathData : MonoBehaviour
    {
        [SerializeField] private Vector2[] _normalizedPoints;
        [SerializeField] private Vector3 _boundsMin;
        [SerializeField] private Vector3 _boundsMax;

        public int PointCount => _normalizedPoints != null ? _normalizedPoints.Length : 0;

        public Vector2 GetNormalizedPoint(int index)
        {
            if (_normalizedPoints == null || _normalizedPoints.Length == 0) return Vector2.zero;
            return _normalizedPoints[Mathf.Clamp(index, 0, _normalizedPoints.Length - 1)];
        }

        public Vector2 WorldToNormalized(Vector3 world)
        {
            Vector3 size = _boundsMax - _boundsMin;
            float x = size.x > 0.01f ? (world.x - _boundsMin.x) / size.x : 0.5f;
            float z = size.z > 0.01f ? (world.z - _boundsMin.z) / size.z : 0.5f;
            return new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(z));
        }

        public void BakeFromWaypoints(TrackPathWaypoints path, float paddingMeters = 40f)
        {
            if (path == null || path.Count < 2) return;

            Vector3 min = path.GetCenter(0);
            Vector3 max = path.GetCenter(0);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 c = path.GetCenter(i);
                min = Vector3.Min(min, c);
                max = Vector3.Max(max, c);
            }

            min -= new Vector3(paddingMeters, 0f, paddingMeters);
            max += new Vector3(paddingMeters, 0f, paddingMeters);
            _boundsMin = min;
            _boundsMax = max;

            _normalizedPoints = new Vector2[path.Count];
            for (int i = 0; i < path.Count; i++)
                _normalizedPoints[i] = WorldToNormalized(path.GetCenter(i));
        }

        public int FindNearestIndex(Vector3 worldPos)
        {
            if (_normalizedPoints == null || _normalizedPoints.Length == 0) return 0;
            var target = WorldToNormalized(worldPos);
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < _normalizedPoints.Length; i++)
            {
                float d = (target - _normalizedPoints[i]).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return best;
        }
    }
}
