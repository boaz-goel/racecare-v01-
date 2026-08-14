using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Assigns a VectorShape's generated mesh to a ParticleSystem for mesh-mode particles.
    /// The mesh is normalized to a 1-unit bounding box so the particle's Start Size
    /// directly controls the world-space size of each emitted shape.
    ///
    /// Note: Unity's PS editor preview generates "Internal: JobTempAlloc has allocations..."
    /// warnings whenever the simulation runs in edit mode. This is a confirmed Unity engine
    /// bug — it does not affect runtime (Play mode or builds). Use the "Pause PS Previews"
    /// button in the VectorShapeHub inspector to suppress warnings while editing shapes.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    [AddComponentMenu("")]
    public class VectorShapeParticle : VectorShapeBase
    {
        // Additive Glow: when on, the tool assigns a pipeline-correct ADDITIVE material
        // (Dudy/VectorParticleGlow) to the particle renderer so the baked shapes glow as
        // neon light — no manual shader picking (and no "Particles/Standard Unlit", which
        // is a Built-in shader that renders invisible in URP/HDRP).  Hue comes from the
        // Particle System's Start Color; Intensity scales how hot it burns.
        [SerializeField] private bool  particleAdditive      = false;
        [SerializeField] private float particleGlowIntensity = 2f;

        private ParticleSystemRenderer _particleRenderer;
        private ParticleSystem         _particleSystem;
        private Mesh _mesh;
        private Material _autoMaterial;        // Sprites/Default placeholder (additive off)
        private Material _particleGlowMaterial; // Dudy/VectorParticleGlow  (additive on)
        private int _lastShapeVersion = -1;

        // A different shape can share a Version → invalidate the cache when the reference is reassigned.
        protected override void OnShapeReferenceChanged() { _lastShapeVersion = -1; }

#if UNITY_EDITOR
        private double _lastEditorRebuildTime;
        private bool _editorRapidUpdates;
#endif

        public bool  ParticleAdditive      { get => particleAdditive;      set { particleAdditive      = value;                Rebuild(); } }
        public float ParticleGlowIntensity { get => particleGlowIntensity; set { particleGlowIntensity = Mathf.Max(0f, value); Rebuild(); } }

        private static Shader s_defaultShader;
        private static Shader s_glowShader;
        private static readonly int k_GlowIntensity = Shader.PropertyToID("_GlowIntensity");
        private static readonly List<Vector3> s_normBuf  = new List<Vector3>(256);
        private static readonly List<Color32> s_colorBuf = new List<Color32>(256);

        public override void Rebuild()
        {
            if (shape == null || shape.PointCount < 3) return;
            if (_particleRenderer == null) _particleRenderer = GetComponent<ParticleSystemRenderer>();
            if (_particleRenderer == null) return;

            int ver = shape.Version;
            if (_particleRenderer.mesh != null && ver == _lastShapeVersion)
            {
                EnsureMaterial();   // mesh unchanged — still refresh the material so the
                return;             // Additive Glow toggle / Intensity apply immediately
            }

            _lastShapeVersion = ver;

#if UNITY_EDITOR
            // Stop the PS before swapping the mesh so that in-flight job allocations
            // from the current simulation are flushed before we change the mesh.
            // This prevents the "JobTempAlloc has allocations older than 4 frames"
            // warnings that Unity generates when a mesh swap interrupts live PS jobs.
            //
            // IMPORTANT: Skip Stop/Play during rapid updates (Animation window playback,
            // recording, Timeline preview, scripted updates). When updates arrive every
            // frame, Stop+Clear+Play would kill in-flight PS jobs before they finish,
            // creating a cascade of orphaned allocations that age past 4 frames.
            // Skipping the stop during rapid updates lets jobs complete normally.
            // The mesh is still updated (so the shape animates) but we avoid the
            // job-interrupt cycle that causes the warnings.
            bool wasPlaying = false;
            if (!Application.isPlaying && !DetectEditorRapidUpdates())
            {
                if (_particleSystem == null) _particleSystem = GetComponent<ParticleSystem>();
                if (_particleSystem != null && (_particleSystem.isPlaying || _particleSystem.isEmitting))
                {
                    wasPlaying = true;
                    _particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
#endif

            if (_mesh == null)
                _mesh = new Mesh { name = "VectorParticle", hideFlags = HideFlags.HideAndDontSave };

            VectorMeshGenerator.FillMeshFilledZ(_mesh, shape);

            if (_mesh.vertexCount < 3) return;

            NormalizeMesh(_mesh);
            AddVertexColors(_mesh);

            _particleRenderer.renderMode          = ParticleSystemRenderMode.Mesh;
            _particleRenderer.enableGPUInstancing = false;
            _particleRenderer.mesh                = _mesh;

            EnsureMaterial();

#if UNITY_EDITOR
            if (!Application.isPlaying && wasPlaying)
                _particleSystem.Play();
#endif
        }

        private void EnsureMaterial()
        {
            // ── Additive Glow ON → tool-managed neon material ────────────────
            if (particleAdditive)
            {
                if (s_glowShader == null) s_glowShader = Shader.Find("Dudy/VectorParticleGlow");
                if (s_glowShader != null)
                {
                    if (_particleGlowMaterial == null)
                        _particleGlowMaterial = new Material(s_glowShader)
                            { name = "VectorParticleGlow (auto)", hideFlags = HideFlags.HideAndDontSave };
                    _particleGlowMaterial.SetFloat(k_GlowIntensity, Mathf.Max(0f, particleGlowIntensity));
                    if (_particleRenderer.sharedMaterial != _particleGlowMaterial)
                        _particleRenderer.sharedMaterial = _particleGlowMaterial;
                    return;
                }
                // shader not found → fall through to the placeholder so particles still show
            }
            else if (_particleGlowMaterial != null &&
                     _particleRenderer.sharedMaterial == _particleGlowMaterial)
            {
                // Toggle was turned OFF and WE own the current material → release it so the
                // placeholder (or a user-assigned material) takes over.  Never clears a
                // material the user assigned themselves.
                _particleRenderer.sharedMaterial = null;
            }

            // ── Additive Glow OFF → leave a user material alone; else placeholder ──
            if (_particleRenderer.sharedMaterial != null) return;
            if (s_defaultShader == null) s_defaultShader = Shader.Find("Sprites/Default");
            if (s_defaultShader == null) return;
            // Destroy any prior placeholder before re-creating (toggling Additive Glow
            // off->on->off would otherwise orphan one Material per cycle), and flag it
            // HideAndDontSave so it never leaks into a saved scene.
            if (_autoMaterial != null) SafeDestroy(_autoMaterial);
            _autoMaterial = new Material(s_defaultShader) { name = "VectorParticleMaterial", hideFlags = HideFlags.HideAndDontSave };
            _particleRenderer.sharedMaterial = _autoMaterial;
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

        private static void NormalizeMesh(Mesh mesh)
        {
            Bounds bounds = mesh.bounds;
            float maxExtent = Mathf.Max(bounds.size.x, bounds.size.y);
            if (maxExtent < 0.0001f) return;

            float scale  = 1f / maxExtent;
            Vector3 center = bounds.center;

            mesh.GetVertices(s_normBuf);
            for (int i = 0; i < s_normBuf.Count; i++)
                s_normBuf[i] = (s_normBuf[i] - center) * scale;

            mesh.SetVertices(s_normBuf);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static void AddVertexColors(Mesh mesh)
        {
            int count = mesh.vertexCount;
            s_colorBuf.Clear();
            var white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < count; i++)
                s_colorBuf.Add(white);
            mesh.SetColors(s_colorBuf);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_particleRenderer != null)
                _particleRenderer.mesh = null;
            SafeDestroy(_mesh);
            _mesh = null;
            SafeDestroy(_autoMaterial);
            _autoMaterial = null;
            SafeDestroy(_particleGlowMaterial);
            _particleGlowMaterial = null;
            _lastShapeVersion = -1;
        }
    }
}
