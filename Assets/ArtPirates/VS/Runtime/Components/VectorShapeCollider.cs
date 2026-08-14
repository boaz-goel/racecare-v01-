using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Generates a PolygonCollider2D from a VectorShape's evaluated polyline.
    /// Auto-updates when the shape changes.
    /// </summary>
    [RequireComponent(typeof(PolygonCollider2D))]
    [AddComponentMenu("")]
    public class VectorShapeCollider : VectorShapeBase
    {
        private PolygonCollider2D _polygonCollider;
        private readonly List<Vector2> _polylineCache = new List<Vector2>(128);

        public override void Rebuild()
        {
            if (shape == null) return;
            if (_polygonCollider == null) _polygonCollider = GetComponent<PolygonCollider2D>();

            PolylineGenerator.Generate(shape, _polylineCache);

            // A polygon needs >=3 points; fewer is a degenerate path → leave a clean empty collider.
            if (_polylineCache.Count < 3) { _polygonCollider.pathCount = 0; return; }

            _polygonCollider.pathCount = 1;
            _polygonCollider.SetPath(0, _polylineCache);
        }
    }
}
