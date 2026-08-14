using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Renders a VectorShape in world space using MeshFilter + MeshRenderer.
    /// Best for custom shaders and materials. Supports sorting layers.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("")]
    public class VectorShapeRenderer : VectorShapeBase
    {
        [SerializeField] private Color color = Color.white;
        [SerializeField] private float strokeWidth;

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _currentMesh;
        private Material _autoMaterial;
        private MaterialPropertyBlock _mpb;
        private int _lastShapeVersion = -1;
        private float _lastStrokeWidth = -1f;

        // A different shape can share a Version → invalidate the cache when the reference is reassigned.
        protected override void OnShapeReferenceChanged() { _lastShapeVersion = -1; _lastStrokeWidth = -1f; }

#if UNITY_EDITOR
        private Mesh _animDisplayMesh;
        private double _lastEditorRebuildTime;
        private bool _editorRapidUpdates;
#endif

        private static Shader s_defaultShader;
        private static readonly int s_colorId = Shader.PropertyToID("_Color");

        protected override void OnEnable()
        {
            base.OnEnable();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            if (_meshRenderer != null && _currentMesh == null)
                _meshRenderer.enabled = false;
        }

        public Color Color
        {
            get => color;
            set { color = value; UpdateColor(); }
        }

        public float StrokeWidth
        {
            get => strokeWidth;
            set { strokeWidth = value; Rebuild(); }
        }

        private void EnsureComponents()
        {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            if (_meshRenderer.sharedMaterial == null)
            {
                if (s_defaultShader == null) s_defaultShader = Shader.Find("Sprites/Default");
                if (s_defaultShader != null)
                {
                    _autoMaterial = new Material(s_defaultShader) { hideFlags = HideFlags.HideAndDontSave };
                    _meshRenderer.sharedMaterial = _autoMaterial;
                }
            }
        }

        public override void Rebuild()
        {
            if (shape == null) return;

#if UNITY_EDITOR
            if (!Application.isPlaying && DetectEditorRapidUpdates())
            {
                EnsureComponents();
                if (_animDisplayMesh == null)
                    _animDisplayMesh = new Mesh { name = "VectorShape_Anim", hideFlags = HideFlags.HideAndDontSave };
                if (strokeWidth > 0.001f)
                    VectorMeshGenerator.FillMeshStrokeZ(_animDisplayMesh, shape, strokeWidth);
                else
                    VectorMeshGenerator.FillMeshFilledZ(_animDisplayMesh, shape);
                if (_meshFilter.sharedMesh != _animDisplayMesh)
                    _meshFilter.sharedMesh = _animDisplayMesh;
                if (!_meshRenderer.enabled)
                    _meshRenderer.enabled = true;
                UpdateColor();
                return;
            }

            if (_animDisplayMesh != null)
            {
                if (_meshFilter != null && _meshFilter.sharedMesh == _animDisplayMesh)
                    _meshFilter.sharedMesh = null;
                SafeDestroy(_animDisplayMesh);
                _animDisplayMesh = null;
                _lastShapeVersion = -1;
                _lastStrokeWidth = -1f;
            }
#endif

            int ver = shape.Version;
            if (_currentMesh != null && ver == _lastShapeVersion && Mathf.Approximately(strokeWidth, _lastStrokeWidth))
                return;

            _lastShapeVersion = ver;
            _lastStrokeWidth = strokeWidth;
            EnsureComponents();

            if (_currentMesh == null)
                _currentMesh = new Mesh { name = "VectorShape", hideFlags = HideFlags.HideAndDontSave };

            if (strokeWidth > 0.001f)
                VectorMeshGenerator.FillMeshStrokeZ(_currentMesh, shape, strokeWidth);
            else
                VectorMeshGenerator.FillMeshFilledZ(_currentMesh, shape);

            if (_meshFilter.sharedMesh != _currentMesh)
                _meshFilter.sharedMesh = _currentMesh;
            if (!_meshRenderer.enabled)
                _meshRenderer.enabled = true;
            UpdateColor();
        }

        private void UpdateColor()
        {
            if (_meshRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _meshRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(s_colorId, color);
            _meshRenderer.SetPropertyBlock(_mpb);
        }

#if UNITY_EDITOR
        // Returns true when Rebuild() is being called repeatedly at high frequency
        // (animation playback, recording, timeline preview, scripted updates).
        private bool DetectEditorRapidUpdates()
        {
            const double rapidThresholdSec = 0.15;
            const double settleTimeSec     = 1.0;

            double now = UnityEditor.EditorApplication.timeSinceStartup;
            double elapsed = now - _lastEditorRebuildTime;
            _lastEditorRebuildTime = now;

            if (elapsed > settleTimeSec)
            {
                _editorRapidUpdates = false;
                return false;
            }
            if (elapsed < rapidThresholdSec)
                _editorRapidUpdates = true;

            return _editorRapidUpdates;
        }
#endif

        protected override void OnValidate()
        {
            base.OnValidate();
            // Immediately apply color changes without waiting for a full mesh rebuild.
            UpdateColor();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_meshFilter != null) _meshFilter.sharedMesh = null;
            if (_meshRenderer != null) _meshRenderer.enabled = false;
            SafeDestroy(_currentMesh);
            _currentMesh = null;
            SafeDestroy(_autoMaterial);
            _autoMaterial = null;
            _lastShapeVersion = -1;
#if UNITY_EDITOR
            SafeDestroy(_animDisplayMesh);
            _animDisplayMesh = null;
#endif
        }
    }
}
