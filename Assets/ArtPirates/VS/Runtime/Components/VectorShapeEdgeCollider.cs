using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Generates an EdgeCollider2D from a VectorShape's evaluated polyline.
    /// For closed shapes, appends the first point at the end to close the loop.
    /// </summary>
    [RequireComponent(typeof(EdgeCollider2D))]
    [AddComponentMenu("")]
    public class VectorShapeEdgeCollider : VectorShapeBase
    {
        private EdgeCollider2D _edgeCollider;
        private readonly List<Vector2> _polylineCache = new List<Vector2>(128);

        public override void Rebuild()
        {
            if (shape == null) return;
            if (_edgeCollider == null) _edgeCollider = GetComponent<EdgeCollider2D>();

            PolylineGenerator.Generate(shape, _polylineCache);

            if (shape.IsClosed && _polylineCache.Count > 0)
                _polylineCache.Add(_polylineCache[0]);

            // EdgeCollider2D.SetPoints throws ArgumentException for <2 points — clear to an empty edge instead.
            if (_polylineCache.Count < 2) { _edgeCollider.points = new Vector2[0]; return; }

            _edgeCollider.SetPoints(_polylineCache);
        }
    }
}
