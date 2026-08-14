using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Renders a VectorShape in a UI Canvas by extending MaskableGraphic.
    /// Drop-in replacement for Image that uses vector shape geometry.
    /// Works with Canvas layout, masking, and raycasting.
    /// </summary>
    [AddComponentMenu("")]
    public class VectorShapeGraphic : MaskableGraphic
    {
        [SerializeField] private VectorShape shape;

        private Vector2 _boundsOffset;
        private readonly List<Vector2> _polylineCache = new List<Vector2>(128);
        private readonly List<int> _triangleCache = new List<int>(384);

        /// <summary>
        /// Non-serialized visual offset applied during animation mode so the shape
        /// appears centered inside the RectTransform even when the underlying point
        /// data is asymmetric relative to the local origin.
        /// </summary>
        public Vector2 BoundsOffset
        {
            get => _boundsOffset;
            set
            {
                if (_boundsOffset != value)
                {
                    _boundsOffset = value;
                    SetVerticesDirty();
                }
            }
        }

        public VectorShape Shape
        {
            get => shape;
            set
            {
                if (shape != null) shape.OnShapeChanged -= OnShapeChanged;
                shape = value;
                if (shape != null) shape.OnShapeChanged += OnShapeChanged;
                SetVerticesDirty();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (shape != null)
                shape.OnShapeChanged += OnShapeChanged;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (shape != null)
                shape.OnShapeChanged -= OnShapeChanged;
        }

        private void OnShapeChanged()
        {
            if (this == null) return;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            if (shape == null || shape.PointCount < 3)
                return;

            PolylineGenerator.Generate(shape, _polylineCache);
            if (_polylineCache.Count < 3) return;

            if (_polylineCache.Count > 1 &&
                Vector2.Distance(_polylineCache[0], _polylineCache[_polylineCache.Count - 1]) < 0.001f)
                _polylineCache.RemoveAt(_polylineCache.Count - 1);

            if (_polylineCache.Count < 3) return;

            EarClipTriangulator.Triangulate(_polylineCache, _triangleCache);
            if (_triangleCache.Count < 3) return;

            Rect rect = rectTransform.rect;
            float invW = rect.width > 0.0001f ? 1f / rect.width : 1f;
            float invH = rect.height > 0.0001f ? 1f / rect.height : 1f;

            for (int i = 0; i < _polylineCache.Count; i++)
            {
                Vector2 pos = _polylineCache[i] + _boundsOffset;
                float u = (pos.x - rect.x) * invW;
                float v = (pos.y - rect.y) * invH;

                vh.AddVert(new Vector3(pos.x, pos.y, 0f), color, new Vector2(u, v));
            }

            for (int i = 0; i < _triangleCache.Count; i += 3)
                vh.AddTriangle(_triangleCache[i], _triangleCache[i + 1], _triangleCache[i + 2]);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();

            if (shape != null)
            {
                shape.OnShapeChanged -= OnShapeChanged;
                shape.OnShapeChanged += OnShapeChanged;
            }

            SetVerticesDirty();
        }
#endif
    }
}
