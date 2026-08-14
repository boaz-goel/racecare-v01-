using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    [CreateAssetMenu(fileName = "New Vector Shape", menuName = "Dudy/Vector Shape")]
    public class VectorShape : ScriptableObject
    {
        [SerializeField] private List<ShapePoint> points = new List<ShapePoint>();
        [SerializeField] private bool isClosed = true;
        [SerializeField, Range(2, 100)] private int curveResolution = 32;

        public List<ShapePoint> Points => points;
        public bool IsClosed => isClosed;
        public int CurveResolution => curveResolution;
        public int PointCount => points.Count;

        public event Action OnShapeChanged;

        private int _version;
        public int Version => _version;

        public ShapePoint GetPoint(int index) => points[index];

        public void SetPoint(int index, ShapePoint point)
        {
            if (index < 0 || index >= points.Count) return;
            points[index] = point;
            NotifyChanged();
        }

        public void AddPoint(ShapePoint point)
        {
            points.Add(point);
            NotifyChanged();
        }

        public void InsertPoint(int index, ShapePoint point)
        {
            points.Insert(index, point);
            NotifyChanged();
        }

        public void RemovePoint(int index)
        {
            if (points.Count <= 2) return;
            points.RemoveAt(index);
            NotifyChanged();
        }

        public void SetClosed(bool closed)
        {
            isClosed = closed;
            NotifyChanged();
        }

        public void SetResolution(int resolution)
        {
            curveResolution = Mathf.Clamp(resolution, 2, 100);
            NotifyChanged();
        }

        public void SetPoints(List<ShapePoint> newPoints)
        {
            if (newPoints == points)
            {
                NotifyChanged();
                return;
            }
            points.Clear();
            points.AddRange(newPoints);
            NotifyChanged();
        }

        public void NotifyChanged()
        {
            _version++;
            OnShapeChanged?.Invoke();
        }

        private void OnValidate()
        {
        }

        public void GetSegmentPoints(int segmentIndex, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3)
        {
            int nextIndex = (segmentIndex + 1) % points.Count;
            p0 = (Vector2)points[segmentIndex].position;
            p1 = points[segmentIndex].OutTangentWorld;
            p2 = points[nextIndex].InTangentWorld;
            p3 = (Vector2)points[nextIndex].position;
        }

        public int SegmentCount
        {
            get
            {
                if (points.Count < 2) return 0;
                return isClosed ? points.Count : points.Count - 1;
            }
        }
    }
}
