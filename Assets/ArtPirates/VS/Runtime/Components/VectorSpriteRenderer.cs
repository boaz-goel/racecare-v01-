using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Renders a VectorShape using MeshFilter + MeshRenderer with a Sprites/Default material.
    /// Supports sorting layers for 2D rendering. Produces perfect vector-quality edges.
    /// Automatically migrates from SpriteRenderer if one exists on the game object.
    /// </summary>
    [AddComponentMenu("")]
    public class VectorSpriteRenderer : VectorShapeBase
    {
        [SerializeField] private Color color = Color.white;

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _currentMesh;
        private Material _autoMaterial;
        private MaterialPropertyBlock _mpb;
        private int _lastShapeVersion = -1;

        // A different shape can share a Version → invalidate the cache when the reference is reassigned.
        protected override void OnShapeReferenceChanged() { _lastShapeVersion = -1; }

#if UNITY_EDITOR
        // Separate mesh used during rapid mesh updates (Animation window playback,
        // recording, Timeline preview, scripted updates, etc.).  _currentMesh is kept
        // FROZEN while updates arrive rapidly so that any ParticleSystem whose Shape
        // Module references _currentMesh sees no vertex changes and therefore never
        // queues a bake job — eliminating "JobTempAlloc older than 4 frames" warnings.
        // _animDisplayMesh is updated every frame and shown in the viewport instead.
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

        public override void Rebuild()
        {
            if (shape == null) return;

#if UNITY_EDITOR
            if (!Application.isPlaying && DetectEditorRapidUpdates())
            {
                // Rapid updates detected (animation playback, recording, timeline preview,
                // scripted updates, etc.).  Route the visual update through a separate
                // display mesh so that _currentMesh (which may be referenced by a PS Shape
                // Module) stays completely unchanged. An unchanged mesh never triggers a
                // PS bake job, which is what causes the "JobTempAlloc older than 4 frames"
                // warnings.
                if (!EnsureComponents()) return;
                if (_animDisplayMesh == null)
                    _animDisplayMesh = new Mesh { name = "VectorShape_Anim", hideFlags = HideFlags.HideAndDontSave };
                VectorMeshGenerator.FillMeshFilled(_animDisplayMesh, shape);
                if (_meshFilter.sharedMesh != _animDisplayMesh)
                    _meshFilter.sharedMesh = _animDisplayMesh;
                if (_meshRenderer != null && !_meshRenderer.enabled)
                    _meshRenderer.enabled = true;
                UpdateColor();
                return;
            }

            // Updates have settled: dispose the display mesh and force a full rebuild
            // of _currentMesh so it reflects the final shape.
            if (_animDisplayMesh != null)
            {
                if (_meshFilter != null && _meshFilter.sharedMesh == _animDisplayMesh)
                    _meshFilter.sharedMesh = null;
                SafeDestroy(_animDisplayMesh);
                _animDisplayMesh = null;
                _lastShapeVersion = -1;
            }
#endif

            int ver = shape.Version;
            if (_currentMesh != null && ver == _lastShapeVersion)
                return;

            _lastShapeVersion = ver;
            if (!EnsureComponents()) return;

            if (_currentMesh == null)
                _currentMesh = new Mesh { name = "VectorShape", hideFlags = HideFlags.HideAndDontSave };

            VectorMeshGenerator.FillMeshFilled(_currentMesh, shape);

            if (_meshFilter.sharedMesh != _currentMesh)
                _meshFilter.sharedMesh = _currentMesh;
            if (_meshRenderer != null && !_meshRenderer.enabled)
                _meshRenderer.enabled = true;
            UpdateColor();
        }

#if UNITY_EDITOR
        // Returns true when Rebuild() is being called repeatedly at high frequency,
        // e.g. by the Animation window during playback or recording, by Timeline preview,
        // by Animator state transitions, or by user scripts. Once detected, stays "rapid"
        // until a full second passes without any updates — at which point _currentMesh
        // gets a fresh build with the final shape.
        private bool DetectEditorRapidUpdates()
        {
            const double rapidThresholdSec = 0.15; // <150ms between rebuilds = rapid (>~6 Hz)
            const double settleTimeSec     = 1.0;  // 1s with no rebuilds = settled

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

        private bool EnsureComponents()
        {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            if (_meshFilter != null && _meshRenderer != null)
            {
                EnsureMaterial();
                return true;
            }

            var sr = GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                string sortingLayer = sr.sortingLayerName;
                int sortingOrder = sr.sortingOrder;
                Color srColor = sr.color;

                SafeDestroy(sr);

                if (_meshFilter == null) _meshFilter = gameObject.AddComponent<MeshFilter>();
                if (_meshRenderer == null)
                {
                    _meshRenderer = gameObject.AddComponent<MeshRenderer>();
                    _meshRenderer.sortingLayerName = sortingLayer;
                    _meshRenderer.sortingOrder = sortingOrder;
                }
                color = srColor;
            }
            else
            {
                if (_meshFilter == null) _meshFilter = gameObject.AddComponent<MeshFilter>();
                if (_meshRenderer == null) _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            }

            EnsureMaterial();
            return _meshFilter != null && _meshRenderer != null;
        }

        private void EnsureMaterial()
        {
            if (_meshRenderer == null || _meshRenderer.sharedMaterial != null) return;
            if (s_defaultShader == null) s_defaultShader = Shader.Find("Sprites/Default");
            if (s_defaultShader == null) return;
            _autoMaterial = new Material(s_defaultShader) { hideFlags = HideFlags.HideAndDontSave };
            _meshRenderer.sharedMaterial = _autoMaterial;
        }

        private void UpdateColor()
        {
            if (_meshRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _meshRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(s_colorId, color);
            _meshRenderer.SetPropertyBlock(_mpb);
        }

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
