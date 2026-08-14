using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dudy.VectorTool
{
    public enum VectorOutputMode
    {
        Renderer,
        SpriteRenderer,
        Graphic,
        RawImage,
        Line,
        Particle,
        Collider,
        EdgeCollider,
        SpriteMask
    }

    /// <summary>
    /// Unified entry point for the Vector Shape tool. Manages the lifecycle of
    /// the actual output component (renderer, collider, etc.) and the optional
    /// animatable helper based on the user's choices.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("Dudy/Vector Shape")]
    public class VectorShapeHub : MonoBehaviour
    {
        [SerializeField] private VectorShape shape;
        [SerializeField] private VectorOutputMode outputMode = VectorOutputMode.Renderer;
        [SerializeField] private bool animatable;
        // Persisted between mode switches so the shape colour survives output-type changes.
        [SerializeField, HideInInspector] private Color persistentColor = Color.white;
        // Tracks the last mode so OnValidate can rescale shape when family changes.
        [SerializeField, HideInInspector] private VectorOutputMode _serializedLastMode = VectorOutputMode.Renderer;

        // ── SVG layered import ─────────────────────────────────────────────────────────
        // A single-sub-path SVG loads straight into this hub's own Shape. A MULTI-sub-path SVG
        // turns this hub into a "host": its own output is suppressed and each sub-path becomes a
        // hidden child VectorShapeHub layer (full features), all edited from this one inspector.
        [SerializeField, HideInInspector] private bool svgHost;
        [SerializeField, HideInInspector] private List<VectorShapeHub> svgLayers = new List<VectorShapeHub>();
        // TWO WAYS BACK TO THE SOURCE, and which one is stored matters for scene size.
        //
        // svgSource holds the SVG TEXT.  It used to be stored ALWAYS, so a 500 KB drawing put 500 KB of XML
        // into the scene (and every prefab and every copy of it), re-serialised on every save.  A file import
        // does not need it: the path is 60 bytes and re-reading the file also picks up edits made in
        // Illustrator, which re-parsing a cached string can never do.
        //
        // So: importing FROM A FILE stores the path and leaves the text out.  Importing from raw text or a
        // TextAsset has no path to store, so it keeps the text — that is the only way back for those.
        // Scenes saved before this change still carry their text and keep working untouched.
        [SerializeField, HideInInspector] private string svgSource;
        [SerializeField, HideInInspector] private string svgSourcePath;
        [SerializeField, HideInInspector] private SvgImportOptions svgOptions = SvgImportOptions.Default;
        [SerializeField, HideInInspector] private int svgSelectedLayer = -1;
        // This hub's shape came from an SVG import → the inspector disables Path + Wave (static art).
        [SerializeField, HideInInspector] private bool svgImported;
        // True when THIS hub CreateInstance'd its own shape at RUNTIME (edit-mode shapes are
        // scene-serialized / undo-tracked and must NOT be auto-destroyed). Frees it in OnDestroy.
        [System.NonSerialized] private bool _runtimeOwnedShape;

        // Particle emission: ONE Particle System driven by the COMBINED mesh of every shape (this hub's
        // own + all layers) that has Bake Mesh For Particles on. _svgCombinedMesh is owned by this hub.
        [SerializeField] private ParticleSystem svgParticleSystem;
        [System.NonSerialized] private Mesh _svgCombinedMesh;
        [System.NonSerialized] private ParticleSystem _drivenPS;   // the PS our combined mesh is currently wired into
        [System.NonSerialized] private Matrix4x4 _psAnchorPS;      // PS world matrix at last bake — re-anchor when the PS moves
        [System.NonSerialized] private Matrix4x4 _psAnchorHub;     // shape (hub) world matrix at last bake — re-anchor when the shape moves
        [System.NonSerialized] private ParticleSystem _lastWiredPS;   // PS we last fed — re-combine it when we switch away / leave
        // Registry of all live hubs, so a Particle System shared by SEVERAL shapes combines them all into
        // one emission mesh (the PS has a single Shape ▸ Mesh slot).  Maintained in OnEnable/OnDisable.
        private static readonly List<VectorShapeHub> s_hubs = new List<VectorShapeHub>();

        // When N DIFFERENT components (hubs) share one Particle System, the PS's single fixed particle
        // budget would be split across them all — so each shape only emits a fraction.  To make EACH
        // distinct component emit the full configured amount, we multiply the PS's emission by the number
        // of contributing components (layers within ONE component still share the budget — factor counts
        // hubs, not layers).  We remember each PS's UNSCALED ("base") emission here so the multiply is
        // always base×factor (never compounding), and restore it when the share drops back to one.
        private struct PsEmissionBase
        {
            public float rateOverTime;        // base rateOverTimeMultiplier
            public float rateOverDistance;    // base rateOverDistanceMultiplier
            public ParticleSystem.Burst[] bursts;   // base burst list (counts unscaled)
            public int   factor;              // the multiplier currently applied (for save-guard re-apply)
        }
        private static readonly Dictionary<ParticleSystem, PsEmissionBase> s_psEmission =
            new Dictionary<ParticleSystem, PsEmissionBase>();
        private static readonly List<ParticleSystem> s_emissionPruneScratch = new List<ParticleSystem>();

        // 'Fast Enter Play Mode' (Unity 6.6 default — domain reload disabled) keeps statics between Play
        // sessions, so we reset PER-SESSION state at play start.  We deliberately do NOT clear s_hubs or
        // s_psEmission here: under [ExecuteAlways] they hold LIVE edit-mode registrations (rebuilt by
        // OnEnable/OnDisable, fake-nulls skipped/pruned), and s_psEmission MUST retain each PS's captured
        // BASE emission across a session or the ×N scale would compound (base would be re-read from an
        // already-scaled value).  Only the once-per-session "already warned" set is re-armed.  (Lazy
        // shader/mesh caches are null-guarded and self-heal; cached PropertyToIDs are immutable.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlayModeStatics()
        {
            s_balanceWarned.Clear();
            // A RE-ENTRANCY GUARD, reset for the same reason: it is cleared in a finally, so it should never
            // be left set — but if it ever were, it suppresses SyncComponents for every hub in the project,
            // and without a domain reload (Fast Enter Play Mode) that state would persist across Play
            // sessions with no way to clear it short of restarting the editor. Cheap insurance against a
            // failure whose symptom is "the whole tool stopped responding".
            s_svgImporting = false;
        }

        // SERIALIZED so a DUPLICATE keeps pointing at its own copy of the output component.  Unity remaps
        // component references inside a duplicated GameObject, so this survives Ctrl+D; a plain private
        // field does not, and a null here sends SyncOutputComponent down its AddComponent path — which
        // creates a FRESH component, and a freshly added component runs Reset() and comes up on defaults.
        // FindExistingManaged still re-derives it by GetComponent as a fallback (after a domain reload, or
        // for scenes saved before this was serialized), so this only removes a window, never a code path.
        [SerializeField, HideInInspector] private Component _activeOutput;
        private VectorShapeAnimatable _animatableComp;
#if UNITY_EDITOR
        private bool _syncPending;
#endif

        public VectorShape Shape
        {
            get => shape;
            set
            {
                shape = value;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    QueueDeferredSync();
                }
                else
#endif
                {
                    if (_activeOutput == null)
                        SyncComponents();
                    else
                        SyncShapeToActive();
                }
            }
        }

        public VectorOutputMode OutputMode
        {
            get => outputMode;
            set
            {
                if (outputMode == value) return;
                outputMode = value;
                SyncComponents();
            }
        }

        public bool Animatable
        {
            get => animatable;
            set
            {
                if (animatable == value) return;
                animatable = value;
                SyncAnimatable();
            }
        }

        public Component ActiveOutput => _activeOutput;
        public VectorShapeAnimatable AnimatableComponent => _animatableComp;

        // Called by Unity when the component is first added to a GameObject.
        private void Reset()
        {
#if UNITY_EDITOR
            // Auto-select Graphic mode when dropped onto an object that lives inside
            // a Canvas hierarchy — saves the user from getting an invisible 1×1 shape.
            if (GetComponentInParent<Canvas>() != null)
                outputMode = VectorOutputMode.Graphic;
#endif
            EnsureEmbeddedShape();
            _serializedLastMode = outputMode;
            persistentColor = Color.white;
        }

        private void EnsureEmbeddedShape()
        {
            if (shape != null) return;
#if UNITY_EDITOR
            // Only create embedded shapes in the editor; at runtime a missing shape is a config error.
            if (!Application.isPlaying)
            {
                shape = ScriptableObject.CreateInstance<VectorShape>();
                shape.hideFlags = HideFlags.HideInHierarchy;
                shape.name = gameObject.name + "_Shape";
                bool isUI = outputMode == VectorOutputMode.Graphic || outputMode == VectorOutputMode.RawImage;
                float size = isUI ? 100f : 1f;
                shape.SetPoints(ShapePresets.CreateRectangle(size, size));
                UnityEditor.Undo.RegisterCreatedObjectUndo(shape, "Create Embedded Shape");
                UnityEditor.EditorUtility.SetDirty(shape);
                UnityEditor.EditorUtility.SetDirty(this);
            }
#endif
        }

        /// <summary>
        /// Ensures this hub owns a UNIQUE VectorShape instance — not a shared reference.
        ///
        /// Background: VectorShape is a ScriptableObject.  When Unity duplicates a
        /// GameObject (Cmd+D / Ctrl+D, copy-paste, or prefab instance creation), the
        /// new GameObject's serialized fields keep references to the SAME ScriptableObject
        /// asset — so editing the shape on either GameObject mutates both.
        ///
        /// Fix: detect this at OnEnable by scanning other active hubs in the scene.
        /// If anyone else already references our shape, clone it via Instantiate so this
        /// hub gets its own independent copy.  All shape data (points, settings, etc.)
        /// is preserved exactly — only the reference identity changes.
        ///
        /// Editor-only and edit-mode-only by design:
        ///   • At runtime, shared shapes may be intentional (e.g. multiple LineRenderers
        ///     showing the same data) and we must not silently fork them.
        ///   • Prefab assets themselves keep their shape unchanged; only scene instances
        ///     are de-duplicated when the user spawns multiple copies.
        /// </summary>
        // Set while an SVG import is creating layers.  Each CreateChildLayer adds a hub, whose OnEnable runs
        // EnsureUniqueShape and scans the WHOLE scene for hubs — so a 50-layer SVG did 50 full scene scans.
        // Import assigns every layer its own freshly-created shape explicitly, so there is nothing for the
        // scan to find and nothing it could protect against.
        [System.NonSerialized] private static bool s_svgImporting;

        private void EnsureUniqueShape()
        {
#if UNITY_EDITOR
            if (Application.isPlaying) return;
            if (s_svgImporting) return;
            if (shape == null) return;

            // Don't touch prefab assets (the source asset itself) — only scene instances.
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return;

            // Look for any OTHER hub holding the same shape reference — INCLUDE inactive ones so a
            // duplicated-but-currently-inactive hub still gets its own forked shape (no silent cross-edit).
            // FindObjectsByType (preferred on 2022.2+) / FindObjectsOfType fallback.
#if UNITY_2022_2_OR_NEWER
            var hubs = UnityEngine.Object.FindObjectsByType<VectorShapeHub>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
#else
            var hubs = UnityEngine.Object.FindObjectsOfType<VectorShapeHub>(true);
#endif
            for (int i = 0; i < hubs.Length; i++)
            {
                if (hubs[i] == this) continue;
                if (hubs[i].shape != shape) continue;

                // Shared reference detected — clone so this hub becomes independent.
                var clone = Instantiate(shape);
                clone.name = gameObject.name + "_Shape";
                clone.hideFlags = shape.hideFlags;
                shape = clone;
                UnityEditor.Undo.RegisterCreatedObjectUndo(clone, "Fork Vector Shape");
                UnityEditor.EditorUtility.SetDirty(clone);
                UnityEditor.EditorUtility.SetDirty(this);
                break;
            }
#endif
        }

        private void OnEnable()
        {
            if (!s_hubs.Contains(this)) s_hubs.Add(this);   // register so a shared PS can combine us in
            EnsureEmbeddedShape();
            EnsureUniqueShape();
            FindExistingManaged();
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                QueueDeferredSync();
            }
            else
#endif
            {
                SyncComponents();
                RebuildSvgParticles();
            }
        }


        private void OnValidate()
        {
            FindExistingManaged();
            _serializedLastMode = outputMode; // keep tracker in sync (no rescale anymore)

#if UNITY_EDITOR
            QueueDeferredSync();
#else
            SyncComponents();
#endif
        }

        /// <summary>
        /// Ensures the active output component matches the selected mode,
        /// and the animatable toggle is respected.
        /// </summary>
        public void SyncComponents()
        {
            SyncOutputComponent();
            SyncAnimatable();
            SyncShapeToActive();
        }

        public void SyncShapeToActive()
        {
            if (_activeOutput == null) return;

            if (_activeOutput is VectorShapeGraphic graphic)
            {
                if (graphic.Shape != shape) graphic.Shape = shape;
            }
            else if (_activeOutput is VectorShapeBase shapeBase)
            {
                if (shapeBase.Shape != shape) shapeBase.Shape = shape;
            }
        }

        /// <summary>
        /// Triggers a rebuild on the active output component.
        /// </summary>
#if UNITY_EDITOR
        /// <summary>
        /// The one deferred re-sync, shared by all three entry points (shape assigned, enabled, mode
        /// changed).  They shared `_syncPending` but had three DIFFERENT bodies, so whichever fired first
        /// decided how much actually got done — a latent inconsistency, and the reason a fix applied to one
        /// of them did nothing for the others.
        ///
        /// It ends with RebuildActive() because the output component rebuilds in its OWN OnEnable, which
        /// runs BEFORE this — so on a disable/enable it rebuilt against a half-restored hub and came back
        /// with stale appearance (Line Width, glow, the conformed fill) until any edit forced another pass.
        /// That was the "wake it up" tick.  This is the first moment the result is guaranteed correct, and
        /// QueuePlayerLoopUpdate makes sure the editor actually runs a frame to show it.
        /// </summary>
        private void QueueDeferredSync()
        {
            if (_syncPending) return;
            _syncPending = true;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                _syncPending = false;
                if (this == null) return;
                SyncComponents();
                RebuildSvgParticles();
                RebuildActive();
                UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
            };
        }
#endif

        public void RebuildActive()
        {
            if (_activeOutput is VectorShapeBase shapeBase)
                shapeBase.Rebuild();
            else if (_activeOutput is VectorShapeGraphic graphic)
                graphic.SetVerticesDirty();
        }

        private void SyncOutputComponent()
        {
            // Host mode: this hub renders nothing itself — only its child SVG layers do.
            if (svgHost) { RemoveActiveOutput(); return; }

            var desiredType = GetComponentTypeForMode(outputMode);
            if (desiredType == null) return;

            if (_activeOutput != null && _activeOutput.GetType() == desiredType)
            {
                EnsureHidden(_activeOutput);
                EnsureCanvasRenderer();
                CapturePersistentColor(_activeOutput);
                return;
            }

            // Snapshot colour from current output before we destroy it so the new
            // output (which has its own colour field defaulted to white) can inherit
            // the visible colour the user set up.
            CapturePersistentColor(_activeOutput);

            RemoveActiveOutput();

            if (shape == null) return;

            _activeOutput = gameObject.AddComponent(desiredType);
            EnsureHidden(_activeOutput);
            EnsureCanvasRenderer();
            EnsureDefaultRectSize();
            ApplyPersistentColor(_activeOutput);
        }

        // Reads the colour off whichever output type we know about and stores it
        // in the persistent serialized field.
        private void CapturePersistentColor(Component output)
        {
            if (output == null) return;
            switch (output)
            {
                case VectorShapeRenderer r:   persistentColor = r.Color;       break;
                case VectorSpriteRenderer s:  persistentColor = s.Color;       break;
                case VectorShapeLine l:       persistentColor = l.Color;       break;
                case VectorShapeGraphic g:    persistentColor = g.color;       break;
                case VectorShapeRawImage ri:  persistentColor = ri.ShapeColor; break;
            }
        }

        // Pushes the persisted colour into the new output component.
        private void ApplyPersistentColor(Component output)
        {
            if (output == null) return;
            switch (output)
            {
                case VectorShapeRenderer r:   r.Color = persistentColor;       break;
                case VectorSpriteRenderer s:  s.Color = persistentColor;       break;
                case VectorShapeLine l:       l.Color = persistentColor;       break;
                case VectorShapeGraphic g:    g.color = persistentColor;       break;
                case VectorShapeRawImage ri:  ri.ShapeColor = persistentColor; break;
            }
        }

        private static bool IsUiMode(VectorOutputMode m)
            => m == VectorOutputMode.Graphic || m == VectorOutputMode.RawImage;

        private bool NeedsCanvasRenderer()
        {
            return outputMode == VectorOutputMode.Graphic || outputMode == VectorOutputMode.RawImage;
        }

        private void EnsureCanvasRenderer()
        {
            if (!NeedsCanvasRenderer()) return;
            if (GetComponent<CanvasRenderer>() == null)
                gameObject.AddComponent<CanvasRenderer>();
        }

        private void EnsureDefaultRectSize()
        {
            if (outputMode != VectorOutputMode.Graphic && outputMode != VectorOutputMode.RawImage) return;
            var rt = GetComponent<RectTransform>();
            if (rt == null) return;
            if (rt.rect.width < 2f || rt.rect.height < 2f)
                rt.sizeDelta = new Vector2(100f, 100f);
        }

        private void SyncAnimatable()
        {
            if (_animatableComp == null)
                _animatableComp = GetComponent<VectorShapeAnimatable>();

            if (animatable)
            {
                if (_animatableComp == null)
                {
                    _animatableComp = gameObject.AddComponent<VectorShapeAnimatable>();
                    EnsureHidden(_animatableComp);
                }
                else
                    EnsureHidden(_animatableComp);
            }
            else
            {
                if (_animatableComp != null)
                {
                    SafeDestroy(_animatableComp);
                    _animatableComp = null;
                }
            }
        }

        private void RemoveActiveOutput()
        {
            if (_activeOutput == null) return;

            var oldType = _activeOutput.GetType();
            SafeDestroy(_activeOutput);
            _activeOutput = null;

            TryRemoveDependency<MeshFilter>(oldType, typeof(VectorShapeRenderer), typeof(VectorSpriteRenderer));
            TryRemoveDependency<MeshRenderer>(oldType, typeof(VectorShapeRenderer), typeof(VectorSpriteRenderer));
            TryRemoveDependency<LineRenderer>(oldType, typeof(VectorShapeLine));
            TryRemoveDependency<ParticleSystem>(oldType, typeof(VectorShapeParticle));
            TryRemoveDependency<PolygonCollider2D>(oldType, typeof(VectorShapeCollider));
            TryRemoveDependency<EdgeCollider2D>(oldType, typeof(VectorShapeEdgeCollider));
            TryRemoveDependency<SpriteMask>(oldType, typeof(VectorSpriteMask));
            TryRemoveDependency<RawImage>(oldType, typeof(VectorShapeRawImage));
            TryRemoveDependency<CanvasRenderer>(oldType, typeof(VectorShapeGraphic), typeof(VectorShapeRawImage));
        }

        private void TryRemoveDependency<T>(System.Type oldType, params System.Type[] owners) where T : Component
        {
            bool wasOwner = false;
            foreach (var o in owners)
                if (oldType == o) { wasOwner = true; break; }

            if (!wasOwner) return;

            var dep = GetComponent<T>();
            if (dep != null)
            {
                try { SafeDestroy(dep); }
                catch { /* another component may still depend on it */ }
            }
        }

        private void FindExistingManaged()
        {
            if (_activeOutput != null && _activeOutput) return;
            _activeOutput = null;

            var desiredType = GetComponentTypeForMode(outputMode);
            if (desiredType != null)
                _activeOutput = GetComponent(desiredType);

            if (_animatableComp == null)
                _animatableComp = GetComponent<VectorShapeAnimatable>();
        }

        private static void EnsureHidden(Component comp)
        {
            if (comp != null && (comp.hideFlags & HideFlags.HideInInspector) == 0)
                comp.hideFlags |= HideFlags.HideInInspector;
        }

        private static System.Type GetComponentTypeForMode(VectorOutputMode mode)
        {
            switch (mode)
            {
                case VectorOutputMode.Renderer:       return typeof(VectorShapeRenderer);
                case VectorOutputMode.SpriteRenderer:  return typeof(VectorSpriteRenderer);
                case VectorOutputMode.Graphic:         return typeof(VectorShapeGraphic);
                case VectorOutputMode.RawImage:        return typeof(VectorShapeRawImage);
                case VectorOutputMode.Line:            return typeof(VectorShapeLine);
                case VectorOutputMode.Particle:        return typeof(VectorShapeParticle);
                case VectorOutputMode.Collider:        return typeof(VectorShapeCollider);
                case VectorOutputMode.EdgeCollider:    return typeof(VectorShapeEdgeCollider);
                case VectorOutputMode.SpriteMask:      return typeof(VectorSpriteMask);
                default:                               return null;
            }
        }

        private void SafeDestroy(Object obj)
        {
            if (obj == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(obj);
            else
#endif
                Destroy(obj);
        }

        private void OnDisable()
        {
            // Leaving (disabled or about to be destroyed): drop out of the registry, release our mesh, and
            // let a remaining shape that shares this Particle System re-own it (re-combined WITHOUT us).
            s_hubs.Remove(this);
            var ps = svgParticleSystem;
            FreeSvgCombinedMesh();
            _drivenPS    = null;
            _lastWiredPS = null;
            if (ps != null) RecombineParticlesFor(ps);
        }

        private void OnDestroy()
        {
            // Free a shape this hub created at RUNTIME (its embedded child layers free their own).
            // Edit-mode shapes are scene-serialized / undo-tracked, so _runtimeOwnedShape stays false there.
            if (_runtimeOwnedShape && shape != null)
                Destroy(shape);
            s_hubs.Remove(this);
            FreeSvgCombinedMesh();
        }

        /// <summary>
        /// Re-combine every shape with Bake Mesh For Particles on (this hub's own output + all layers)
        /// into ONE mesh and feed it to the assigned Particle System's Shape (Type = Mesh). The user
        /// just checks the box per layer + assigns one Particle System; this wires it for them.
        /// </summary>
        public void RebuildSvgParticles()
        {
#if UNITY_EDITOR
            // NOT WHILE DRAGGING.  Every line Rebuild() with Bake Mesh For Particles on lands here, and this
            // method destroys the combined mesh, re-gathers every contributor across every hub feeding the
            // same Particle System, then re-runs CombineMeshes + UploadMeshData — with no early-out.  During
            // a point drag that is the whole layer set re-combined per mouse-move.
            //
            // Skipping leaves the previous combined mesh in place, so particles keep emitting from geometry
            // that is at most one drag stale.  Releasing the drag clears EditorDragPreview and then runs a
            // full-quality rebuild (VectorShapeEditorUtility.DragReleaseTick), which reaches this method with
            // the flag already false — so the committed mesh is exactly what it would have been.
            if (VectorShapeLine.EditorDragPreview) return;
#endif
            ParticleSystem ps = svgParticleSystem;

            // If we were feeding a DIFFERENT Particle System before, re-combine that one WITHOUT us now.
            if (_lastWiredPS != null && _lastWiredPS != ps)
            {
                var old = _lastWiredPS;
                _lastWiredPS = null;
                RecombineParticlesFor(old);
            }
            _lastWiredPS = ps;

            if (ps == null) { FreeSvgCombinedMesh(); _drivenPS = null; return; }

            // Gather contributors from EVERY active hub that targets this SAME Particle System — so one PS
            // shared by several different shapes emits from ALL of them (the PS has one Shape ▸ Mesh slot, so
            // we union them).  We keep each hub's meshes in their OWN group (not one flat list) so we can
            // BALANCE emission per COMPONENT below: different components must each emit the full configured
            // amount, while a single component's own layers SHARE that component's budget (split by size).
            var hubMeshes  = new List<List<Mesh>>();
            var hubSources = new List<List<Transform>>();   // GameObject each mesh is authored in (LOCAL space)
            for (int h = 0; h < s_hubs.Count; h++)
            {
                var hub = s_hubs[h];
                if (hub == null || !hub.isActiveAndEnabled || hub.svgParticleSystem != ps) continue;
                var gm = new List<Mesh>();
                var gs = new List<Transform>();
                hub.GatherParticleContributors(gm, gs);
                if (gm.Count > 0) { hubMeshes.Add(gm); hubSources.Add(gs); }
            }
            int contributingHubs = hubMeshes.Count;

            if (contributingHubs == 0) { FreeSvgCombinedMesh(); _drivenPS = null; ReleaseEmissionScale(ps); return; }

            FreeSvgCombinedMesh();   // clears the previously-driven PS + destroys the old combined mesh
            // Bake each contributor's LOCAL-space mesh into the PARTICLE SYSTEM's local space, so particles
            // always spawn from each SHAPE's WORLD position no matter where the PS object sits.
            Matrix4x4 psW2L = ps.transform.worldToLocalMatrix;

            // ── Per-component emission balancing ─────────────────────────────────────────────
            // Unity distributes a SHARED particle budget across the combined mesh by GEOMETRY, per the PS's
            // Mesh-shape Type: Vertex (the default) → per-vertex, Edge → per edge-LENGTH, Triangle → per AREA.
            // So a big/dense shape would hog the budget and a small one would starve.  To make every DIFFERENT
            // component emit EQUALLY we OVERLAY (duplicate in place) each component's mesh so all components end
            // up contributing the SAME weight — duplicating a sub-mesh K× multiplies its share ~K× (CombineMeshes
            // never welds, so overlaid copies are independent emission targets).  All of a component's layers are
            // duplicated TOGETHER, so their natural relative split is preserved.  Only balances when ≥2 components
            // share the PS; a lone component (any number of its own layers) is combined exactly as before.
            var metric  = ps.shape.meshShapeType;
            bool balance = contributingHubs >= 2;

            // Per component: its emission weight W (under the metric) and its raw vertex count V.
            var    weights = new double[contributingHubs];
            double wMax = 0.0, sumVperW = 0.0;
            int    effectiveHubs = 0;   // components that actually emit under this metric (W>0) → the ×N factor
            if (balance)
            {
                for (int i = 0; i < contributingHubs; i++)
                {
                    double w = 0.0; long v = 0;
                    var gm = hubMeshes[i]; var gs = hubSources[i];
                    for (int m = 0; m < gm.Count; m++)
                    {
                        if (gm[m] == null) continue;
                        w += MeshEmissionWeight(gm[m], psW2L * gs[m].localToWorldMatrix, metric);
                        v += gm[m].vertexCount;
                    }
                    weights[i] = w;
                    if (w > wMax) wMax = w;
                    if (w > 1e-12) { sumVperW += v / w; effectiveHubs++; }   // verts per unit target weight; real emitter
                }
                if (wMax <= 1e-12) balance = false;   // all degenerate → nothing to balance
            }

            // Common target weight every component is brought to, so each emits an EQUAL share.  Rather than always
            // pulling everyone UP to the densest (which explodes the mesh when one shape is far denser — the old
            // behaviour that tripped the cap), we cap the target so the combined mesh stays within a vertex BUDGET:
            // components DENSER than the target are SUBSAMPLED down (uniform stride → full coverage, fewer points),
            // SPARSER ones are DUPLICATED up.  Either way all reach the target → equal emission, and the total is
            // ≈ target × Σ(V/W) ≤ budget — so a big density disparity balances cleanly instead of hitting a cap.
            double target = wMax;
            if (balance && sumVperW > 1e-12)
                target = System.Math.Min(wMax, k_BalanceVertBudget / sumVperW);

            var combineList = new List<CombineInstance>();
            var tempMeshes  = new List<Mesh>();   // subsampled / fractional copies — destroyed after the combine
            int  totalVerts = 0;
            bool capped     = false;
            for (int i = 0; i < contributingHubs; i++)
            {
                var gm = hubMeshes[i]; var gs = hubSources[i];
                double ratio = (balance && weights[i] > 1e-12) ? target / weights[i] : 1.0;

                if (ratio < 0.999)
                {
                    // Denser than the target → emit from a uniform SUBSET of each layer (full coverage, fewer pts).
                    for (int m = 0; m < gm.Count; m++)
                    {
                        if (gm[m] == null) continue;
                        Matrix4x4 toCommon = psW2L * gs[m].localToWorldMatrix;
                        var sub = BuildFractionMesh(gm[m], ratio, toCommon, metric);
                        if (sub == null)   // collapsed below 3 verts → keep the base so the shape still emits
                        { combineList.Add(new CombineInstance { mesh = gm[m], transform = toCommon }); totalVerts += gm[m].vertexCount; continue; }
                        tempMeshes.Add(sub);
                        combineList.Add(new CombineInstance { mesh = sub, transform = Matrix4x4.identity });
                        totalVerts += sub.vertexCount;
                    }
                    continue;
                }

                // Sparser than (or equal to) the target → the BASE copy is ALWAYS included (every shape emits), then
                // EXTRA whole copies + a fractional copy bring it up to the target.  Extra copies are bounded for
                // sanity (the total is already budget-bounded; this just caps instance count on a pathological case).
                int    full = Mathf.Max(1, (int)System.Math.Floor(ratio));
                if (full > k_MaxHubDup) { full = k_MaxHubDup; capped = true; }
                double frac = ratio - System.Math.Floor(ratio);
                for (int c = 0; c < full; c++)
                {
                    if (c > 0 && totalVerts >= k_MaxCombinedParticleVerts) { capped = true; break; }
                    for (int m = 0; m < gm.Count; m++)
                    {
                        if (gm[m] == null) continue;
                        combineList.Add(new CombineInstance { mesh = gm[m], transform = psW2L * gs[m].localToWorldMatrix });
                        totalVerts += gm[m].vertexCount;
                    }
                }
                if (frac > k_DupFracEps && full < k_MaxHubDup && totalVerts < k_MaxCombinedParticleVerts)
                    for (int m = 0; m < gm.Count; m++)
                    {
                        if (gm[m] == null) continue;
                        // Fractional copy is baked straight into PS-local space and added with identity, so the
                        // fraction matches the hub weight even under non-uniform world scale.
                        var partial = BuildFractionMesh(gm[m], frac, psW2L * gs[m].localToWorldMatrix, metric);
                        if (partial == null) continue;
                        tempMeshes.Add(partial);
                        combineList.Add(new CombineInstance { mesh = partial, transform = Matrix4x4.identity });
                        totalVerts += partial.vertexCount;
                    }
            }

            if (combineList.Count == 0)
            {
                for (int t = 0; t < tempMeshes.Count; t++) SafeDestroy(tempMeshes[t]);
                FreeSvgCombinedMesh(); _drivenPS = null; ReleaseEmissionScale(ps); return;
            }

            _svgCombinedMesh = new Mesh { name = "VectorSvg_ParticleMesh", hideFlags = HideFlags.HideAndDontSave };
            if (totalVerts > 65000)   // a swept 3D-tube mesh (× duplication) easily exceeds the 16-bit index limit
                _svgCombinedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            _svgCombinedMesh.CombineMeshes(combineList.ToArray(), true, true);   // merge submeshes; APPLY the matrices
            _svgCombinedMesh.UploadMeshData(false);                             // KEEP the CPU copy — PS samples on a worker thread

            for (int t = 0; t < tempMeshes.Count; t++) SafeDestroy(tempMeshes[t]);   // copied into the combined mesh — free now

            // Warn at most ONCE per capped episode per PS (RebuildSvgParticles re-runs every LateUpdate re-bake, so
            // an unthrottled warning would spam the console every frame the shape moves).
            int psId = ps.GetInstanceID();
            if (capped)
            {
                if (s_balanceWarned.Add(psId))
                    Debug.LogWarning("[VectorShape] Particle emission on '" + ps.name + "' couldn't be balanced " +
                                     "PERFECTLY equally — an extreme size/density disparity between components hit a " +
                                     "safety limit. It's close; to make it exact, lower the densest shape's Resolution " +
                                     "or reduce the size disparity. (Logged once.)");
            }
            else s_balanceWarned.Remove(psId);

            if (_svgCombinedMesh.vertexCount == 0) { FreeSvgCombinedMesh(); _drivenPS = null; ReleaseEmissionScale(ps); return; }

            var psShape = ps.shape;   // ShapeModule is a proxy struct — property sets mutate the live PS
            psShape.enabled   = true;
            psShape.shapeType = ParticleSystemShapeType.Mesh;
            psShape.mesh      = _svgCombinedMesh;
            _drivenPS = ps;
            _psAnchorPS  = ps.transform.localToWorldMatrix;   // remember the transforms this bake is anchored to
            _psAnchorHub = transform.localToWorldMatrix;

            // Two or more DIFFERENT components share this PS → scale its emission ×count so each gets the FULL
            // amount (combined with the per-component balancing above, each component emits exactly its base
            // rate).  Use effectiveHubs (components that actually emit under this metric) so a metric-degenerate
            // member — e.g. a collinear line under Edge/Triangle, which Unity samples with ~0 probability — does
            // not inflate the factor.  One component (any number of its own layers) → leave emission untouched.
            int scaleFactor = balance ? effectiveHubs : contributingHubs;
            if (scaleFactor >= 2) ApplyEmissionScale(ps, scaleFactor);
            else                  ReleaseEmissionScale(ps);
        }

        // Caps for per-component emission balancing (above).  The balance target is sized to k_BalanceVertBudget so
        // a big density disparity is handled by SUBSAMPLING the dense shape (not exploding the mesh); the other two
        // are pure safety bounds that should not trip in normal use.
        private const int    k_BalanceVertBudget        = 120000;  // target size of the combined emission mesh when balancing
        private const int    k_MaxHubDup               = 1024;     // sanity cap on per-component overlay COUNT (instances)
        private const int    k_MaxCombinedParticleVerts = 300000;  // hard safety ceiling on the combined mesh
        private const double k_DupFracEps              = 0.04;     // skip a fractional top-up copy below this (≈ exact already)
        private static readonly HashSet<int> s_balanceWarned = new HashSet<int>();   // PSs already warned (throttle)

        // Reusable scratch for the weight/partial-mesh maths — RebuildSvgParticles runs only on the Unity main
        // thread and is not re-entrant, so static buffers avoid a full mesh-array copy every (possibly per-frame)
        // re-bake.  s_em* hold the SOURCE mesh being measured; s_pm* build the partial sub-mesh.
        private static readonly List<Vector3>       s_emVerts = new List<Vector3>(512);
        private static readonly List<int>           s_emTris  = new List<int>(1024);
        private static readonly List<Color>         s_emCols  = new List<Color>(512);
        private static readonly List<Vector3>       s_pmVerts = new List<Vector3>(512);
        private static readonly List<int>           s_pmTris  = new List<int>(1024);
        private static readonly List<Color>         s_pmCols  = new List<Color>(512);
        private static readonly Dictionary<int,int> s_pmVmap  = new Dictionary<int,int>(512);

        // Emission "weight" of one contributor mesh under the active Mesh-shape Type — the quantity Unity samples
        // uniformly, so equalising it across components equalises their particle share:
        //   Vertex   → vertex COUNT (scale-independent),
        //   Edge     → total triangle-edge LENGTH (in common space — so world scale counts),
        //   Triangle → total triangle AREA       (in common space).
        private static double MeshEmissionWeight(Mesh m, Matrix4x4 toCommon, ParticleSystemMeshShapeType metric)
        {
            if (m == null) return 0.0;
            if (metric == ParticleSystemMeshShapeType.Vertex) return m.vertexCount;   // cheap path, no array read
            m.GetVertices(s_emVerts);     // reuse buffers — no per-call array allocation
            m.GetTriangles(s_emTris, 0);
            for (int i = 0; i < s_emVerts.Count; i++) s_emVerts[i] = toCommon.MultiplyPoint3x4(s_emVerts[i]);
            double w = 0.0;
            int triCount = s_emTris.Count / 3;
            for (int t = 0; t < triCount; t++) w += TriEmissionWeight(s_emVerts, s_emTris, t, metric);
            return w;
        }

        // Per-triangle contribution to the metric (Vertex → 1 per triangle as a uniform proxy; Edge → its 3 edge
        // lengths; Triangle → its area).
        private static double TriEmissionWeight(List<Vector3> v, List<int> tris, int t, ParticleSystemMeshShapeType metric)
        {
            int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];
            Vector3 a = v[i0], b = v[i1], c = v[i2];
            switch (metric)
            {
                case ParticleSystemMeshShapeType.Edge:
                    return Vector3.Distance(a, b) + Vector3.Distance(b, c) + Vector3.Distance(c, a);
                case ParticleSystemMeshShapeType.Triangle:
                    return 0.5 * Vector3.Cross(b - a, c - a).magnitude;
                default: // Vertex
                    return 1.0;
            }
        }

        // Builds a temporary sub-mesh (baked into PS-local space via toCommon) that keeps ~`keepFrac` (0..1] of
        // `src`'s emission WEIGHT under `metric`, chosen so coverage stays even across the whole shape — used both
        // to SUBSAMPLE a dense component DOWN to the balance target and to add a sparse component's FRACTIONAL
        // top-up copy.  Selection is weight-driven (keep a triangle while the kept weight trails keepFrac of the
        // weight walked so far), so the kept mesh carries ~keepFrac of the METRIC weight — exact for Vertex
        // (per-triangle weight = 1, i.e. a uniform count stride) and area/length-correct for Triangle/Edge.
        // Caller owns the result and must destroy it after the combine.  Uses s_em*/s_pm* scratch (main-thread).
        private static Mesh BuildFractionMesh(Mesh src, double keepFrac, Matrix4x4 toCommon, ParticleSystemMeshShapeType metric)
        {
            if (src == null || keepFrac <= 0.0) return null;
            if (keepFrac > 1.0) keepFrac = 1.0;
            src.GetVertices(s_emVerts);
            src.GetTriangles(s_emTris, 0);
            if (s_emTris.Count < 3 || s_emVerts.Count < 3) return null;
            for (int i = 0; i < s_emVerts.Count; i++) s_emVerts[i] = toCommon.MultiplyPoint3x4(s_emVerts[i]);
            src.GetColors(s_emCols);
            bool hasCols = s_emCols.Count == s_emVerts.Count;

            int triCount = s_emTris.Count / 3;
            s_pmVmap.Clear(); s_pmVerts.Clear(); s_pmTris.Clear(); s_pmCols.Clear();
            double cum = 0.0, kept = 0.0;   // weight walked / weight committed-to-keep → tracks keepFrac of weight
            for (int t = 0; t < triCount; t++)
            {
                double wt = TriEmissionWeight(s_emVerts, s_emTris, t, metric);   // Vertex→1, Edge→edge length, Triangle→area
                cum += wt;
                if (kept >= keepFrac * cum) continue;   // at/over target fraction → skip (keeps coverage even)
                kept += wt;
                for (int k = 0; k < 3; k++)
                {
                    int vi = s_emTris[t * 3 + k];
                    if (!s_pmVmap.TryGetValue(vi, out int nv))
                    {
                        nv = s_pmVerts.Count; s_pmVmap[vi] = nv;
                        s_pmVerts.Add(s_emVerts[vi]);
                        if (hasCols) s_pmCols.Add(s_emCols[vi]);
                    }
                    s_pmTris.Add(nv);
                }
            }
            if (s_pmVerts.Count < 3 || s_pmTris.Count < 3) return null;
            var mesh = new Mesh { name = "VectorSvg_ParticlePartial", hideFlags = HideFlags.HideAndDontSave };
            if (s_pmVerts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(s_pmVerts);
            mesh.SetTriangles(s_pmTris, 0);
            if (hasCols) mesh.SetColors(s_pmCols);
            return mesh;
        }

        // Adds THIS hub's particle contributors — its own line (single shape) or all its layer lines —
        // that have Bake Mesh For Particles on with a built mesh.  (_activeOutput can be null mid-delayCall
        // in edit mode, so fall back to GetComponent.)
        private void GatherParticleContributors(List<Mesh> meshes, List<Transform> sources)
        {
            if (!svgHost)
            {
                var ownLine = (_activeOutput as VectorShapeLine) ?? GetComponent<VectorShapeLine>();
                if (ownLine != null && ownLine.BakeMeshForParticles && ownLine.ParticleMesh != null)
                { meshes.Add(ownLine.ParticleMesh); sources.Add(ownLine.transform); }
            }
            for (int i = 0; i < svgLayers.Count; i++)
            {
                if (svgLayers[i] == null) continue;
                var line = svgLayers[i].GetComponent<VectorShapeLine>();
                if (line != null && line.BakeMeshForParticles && line.ParticleMesh != null)
                { meshes.Add(line.ParticleMesh); sources.Add(line.transform); }
            }
        }

        // Re-combine a PS from whatever shapes still target it (after one left or switched away).  Any active
        // contributing hub does the (idempotent) rebuild; if none remain, the PS's Mesh slot is cleared.
        private static void RecombineParticlesFor(ParticleSystem ps)
        {
            if (ps == null) return;
            for (int h = 0; h < s_hubs.Count; h++)
            {
                var hub = s_hubs[h];
                if (hub != null && hub.isActiveAndEnabled && hub.svgParticleSystem == ps)
                {
                    hub.RebuildSvgParticles();
                    return;
                }
            }
            var sh = ps.shape;
            if (sh.shapeType == ParticleSystemShapeType.Mesh) sh.mesh = null;   // nobody left → clear
            ReleaseEmissionScale(ps);                                            // and restore its base emission
        }

        // ── Emission scaling (shared PS across DIFFERENT components) ─────────────────────
        // Multiply the PS's emission by `factor` (the number of distinct contributing components), keeping
        // the user's UNSCALED values as the base so the result is always base×factor — never compounding.
        private static void ApplyEmissionScale(ParticleSystem ps, int factor)
        {
            if (ps == null) return;
            PruneDeadEmissionKeys();   // drop entries whose PS was deleted out from under us (no leak)
            if (!s_psEmission.TryGetValue(ps, out var rec))
            {
                // First time we scale this PS → capture its current (unscaled) emission as the base.
                var em0 = ps.emission;
                rec = new PsEmissionBase
                {
                    rateOverTime     = em0.rateOverTimeMultiplier,
                    rateOverDistance = em0.rateOverDistanceMultiplier,
                    bursts           = GetBurstsCopy(em0),
                };
            }
            rec.factor = factor;
            s_psEmission[ps] = rec;
            WriteEmission(ps, rec, factor);
        }

        // Restore the PS's base emission and stop tracking it (the share dropped back to a single component
        // or none).  No-op if we never scaled this PS.
        private static void ReleaseEmissionScale(ParticleSystem ps)
        {
            if (ps == null) return;
            s_balanceWarned.Remove(ps.GetInstanceID());   // re-arm the balance warning; clears stale ids (incl. before reuse)
            if (!s_psEmission.TryGetValue(ps, out var rec)) return;
            WriteEmission(ps, rec, 1);
            s_psEmission.Remove(ps);
        }

        // Writes base×factor onto the PS's emission (factor 1 == restore base).
        private static void WriteEmission(ParticleSystem ps, PsEmissionBase rec, int factor)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTimeMultiplier     = rec.rateOverTime     * factor;
            em.rateOverDistanceMultiplier = rec.rateOverDistance * factor;
            if (rec.bursts != null && rec.bursts.Length > 0)
            {
                var scaled = new ParticleSystem.Burst[rec.bursts.Length];
                for (int i = 0; i < rec.bursts.Length; i++)
                {
                    var b = rec.bursts[i];
                    var c = b.count;
                    // In Unity's MinMaxCurve, constant / constantMax / curveMultiplier ALL alias the same
                    // backing field (m_ConstantMax).  Scaling constantMin + constantMax (each ONCE) covers
                    // every mode — Constant & Curve use constantMax, TwoConstants/TwoCurves use both — so we
                    // must NOT also scale constant or curveMultiplier or it would double-apply (factor²).
                    c.constantMin *= factor;
                    c.constantMax *= factor;
                    b.count = c;
                    scaled[i] = b;
                }
                em.SetBursts(scaled);
            }
        }

        private static ParticleSystem.Burst[] GetBurstsCopy(ParticleSystem.EmissionModule em)
        {
            int n = em.burstCount;
            if (n <= 0) return null;
            var arr = new ParticleSystem.Burst[n];
            em.GetBursts(arr);
            return arr;
        }

        // Drop tracked PSs that were destroyed out from under us (a deleted PS GameObject becomes Unity
        // "fake null", but the managed wrapper stays a live Dictionary key — so without this it leaks).
        private static void PruneDeadEmissionKeys()
        {
            if (s_psEmission.Count == 0) return;
            s_emissionPruneScratch.Clear();
            foreach (var k in s_psEmission.Keys)
                if (k == null) s_emissionPruneScratch.Add(k);                  // Unity == null → destroyed
            for (int i = 0; i < s_emissionPruneScratch.Count; i++)
                s_psEmission.Remove(s_emissionPruneScratch[i]);               // Remove() uses managed identity
            s_emissionPruneScratch.Clear();
        }

#if UNITY_EDITOR
        // The scaled emission must NEVER be written to disk, or reopening would read base×factor as the new
        // base and compound on every save.  The editor save-guard (covers BOTH scene AND prefab/asset saves)
        // restores base just before a save and re-applies the scale right after — so the asset on disk always
        // holds the user's base.
        public static void EditorRestoreEmissionBeforeSave()
        {
            PruneDeadEmissionKeys();
            foreach (var kv in s_psEmission)
                if (kv.Key != null) WriteEmission(kv.Key, kv.Value, 1);
        }
        public static void EditorReapplyEmissionAfterSave()
        {
            foreach (var kv in s_psEmission)
                if (kv.Key != null) WriteEmission(kv.Key, kv.Value, kv.Value.factor);
        }
#endif

        // Keep the particle emission glued to the SHAPE: the combined mesh is baked in the PS's local
        // space (so it spawns from the shape's WORLD position), which means a move of EITHER the PS or
        // the shape needs a re-bake.  Cheap: a no-op unless we're actually driving a PS and one moved.
        private void LateUpdate()
        {
            if (_drivenPS == null) return;
            if (!MatrixApproxEqual(_drivenPS.transform.localToWorldMatrix, _psAnchorPS) ||
                !MatrixApproxEqual(transform.localToWorldMatrix, _psAnchorHub))
                RebuildSvgParticles();
        }

        private static bool MatrixApproxEqual(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
                if (!Mathf.Approximately(a[i], b[i])) return false;
            return true;
        }

        // Destroys the combined mesh and first clears it off the PS we drove (so neither the current nor a
        // just-detached/destroyed Particle System is left holding a soon-to-be-destroyed mesh reference).
        private void FreeSvgCombinedMesh()
        {
            if (_svgCombinedMesh == null) return;
            if (_drivenPS != null)
            {
                var psShape = _drivenPS.shape;
                if (psShape.mesh == _svgCombinedMesh) psShape.mesh = null;
            }
            SafeDestroy(_svgCombinedMesh);
            _svgCombinedMesh = null;
        }

        // ── SVG layered import API ──────────────────────────────────────────────────────
        public bool IsSvgHost => svgHost && svgLayers.Count > 0;
        public IReadOnlyList<VectorShapeHub> SvgLayers => svgLayers;
        public int SvgLayerCount => svgLayers.Count;
        public int SvgSelectedLayer { get => svgSelectedLayer; set => svgSelectedLayer = value; }
        public SvgImportOptions SvgOptions { get => svgOptions; set => svgOptions = value; }
        public string SvgSource { get => svgSource; set => svgSource = value; }
        public string SvgSourcePath { get => svgSourcePath; set => svgSourcePath = value; }
        /// <summary>The import file still exists on disk, so a real re-read is possible.</summary>
        public bool CanReloadSvgFromFile =>
            !string.IsNullOrEmpty(svgSourcePath) && System.IO.File.Exists(svgSourcePath);
        /// <summary>Some source is available — a file on disk, or cached text from a non-file import.</summary>
        public bool CanReloadSvg => CanReloadSvgFromFile || !string.IsNullOrEmpty(svgSource);
        public bool SvgImported { get => svgImported; set => svgImported = value; }   // gates Path/Wave in the inspector
        public ParticleSystem SvgParticleSystem { get => svgParticleSystem; set { svgParticleSystem = value; RebuildSvgParticles(); } }
        // A hidden child layer hub should not itself offer import / host UI.
        public bool IsSvgLayerChild => (gameObject.hideFlags & HideFlags.HideInHierarchy) != 0 &&
                                       transform.parent != null && transform.parent.GetComponent<VectorShapeHub>() != null;

        public void LoadSvg(string svgText) => LoadSvg(svgText, svgOptions);

        public void LoadSvg(string svgText, SvgImportOptions options) => LoadSvg(svgText, options, cacheText: true);

        private void LoadSvg(string svgText, SvgImportOptions options, bool cacheText)
        {
            if (string.IsNullOrEmpty(svgText)) { Debug.LogWarning("[Dudy SVG] Empty SVG text.", this); return; }
            svgOptions = options;
            // Only keep the text when there is no file to go back to (see the field comment).
            svgSource = cacheText ? svgText : null;
            ImportContours(SvgPathParser.Parse(svgText, options));
        }

        public void LoadSvg(TextAsset asset)
        {
            if (asset == null) { Debug.LogWarning("[Dudy SVG] Null TextAsset.", this); return; }
            LoadSvg(asset.text, svgOptions);
        }

        public void LoadSvgFile(string path) => LoadSvgFile(path, svgOptions);

        public void LoadSvgFile(string path, SvgImportOptions options)
        {
            string text;
            try { text = System.IO.File.ReadAllText(path); }
            catch (System.Exception e) { Debug.LogError($"[Dudy SVG] Could not read '{path}': {e.Message}", this); return; }
            svgSourcePath = path;
            LoadSvg(text, options, cacheText: false);   // path stored instead — keeps the scene small
        }

        /// <summary>
        /// Re-import from the best available source: the FILE if it is still there (so edits made in the
        /// authoring app are picked up), otherwise the cached text.
        ///
        /// The old behaviour only ever re-parsed the cached text, so pressing Reload after editing the SVG
        /// did nothing visible and the button appeared broken. It was really "re-apply options".
        /// </summary>
        public void ReloadSvg()
        {
            if (CanReloadSvgFromFile) { LoadSvgFile(svgSourcePath, svgOptions); return; }
            if (!string.IsNullOrEmpty(svgSource)) LoadSvg(svgSource, svgOptions, cacheText: true);
        }

        /// <summary>Re-parse the SAME source with the current Options — no file read, no change of art.</summary>
        public void ReapplySvgOptions() => ReloadSvg();

        private void ImportContours(List<SvgContour> contours)
        {
            if (contours == null || contours.Count == 0)
            {
                Debug.LogWarning("[Dudy SVG] No drawable contours found in the SVG.", this);
                return;
            }

            ClearSvgLayers();   // also resets svgHost=false and restores own output

            // Group sub-paths by their SOURCE ELEMENT — a compound <path> (one element with many M…Z
            // sub-paths, e.g. a skull outline) becomes ONE layer, matching the SVG's own layer structure.
            var groups = GroupContoursByElement(contours);

            if (groups.Count == 1)
            {
                // One source element → load straight into THIS hub's shape (no host mode).
                EnsureEmbeddedShape();
                if (shape == null)   // runtime: EnsureEmbeddedShape is edit-only, so make one here
                {
                    shape = ScriptableObject.CreateInstance<VectorShape>();
                    shape.hideFlags = HideFlags.HideInHierarchy;
                    _runtimeOwnedShape = true;
                }
                SyncComponents();    // ensure an output exists to receive the shape
                ApplyContourGroupToSelf(groups[0]);
                svgImported = true;
                svgSelectedLayer = -1;
            }
            else
            {
                // Multiple source elements → become a layer host; each ELEMENT is one hidden child layer.
                svgHost = true;
                SyncComponents();   // svgHost guard suppresses this hub's own output
                s_svgImporting = true;
                try
                {
                    for (int i = 0; i < groups.Count; i++)
                        CreateChildLayer(groups[i], i);
                }
                finally { s_svgImporting = false; }   // never leave the guard set, even if a layer throws
                ApplyLayerOrder();
                svgSelectedLayer = 0;
            }
            RebuildSvgParticles();   // (re)point the Particle System now that all contributors exist
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        // Order-preserving grouping of contours by their source SVG element index.
        private static List<List<SvgContour>> GroupContoursByElement(List<SvgContour> contours)
        {
            var groups = new List<List<SvgContour>>();
            var byIndex = new Dictionary<int, List<SvgContour>>();
            foreach (var c in contours)
            {
                if (!byIndex.TryGetValue(c.elementIndex, out var g))
                {
                    g = new List<SvgContour>();
                    byIndex[c.elementIndex] = g;
                    groups.Add(g);   // first-seen order
                }
                g.Add(c);
            }
            // SPLIT EACH ELEMENT BY CONTAINMENT.
            //
            // Grouping by element alone is right for a skull (one outline plus its holes) and wrong for the
            // far more common case of text converted to outlines: "LADSPA" exports as ONE <path> whose ten
            // M...Z sub-paths are six letters plus four counters.  As one layer, only group[0] — the "L" —
            // reached the editable shape; every other sub-path was handed to the line as a non-editable
            // extra, which is why edit mode showed handles on one letter and the rest could not be touched.
            //
            // Containment is the distinction that actually matters, and it is the same parity rule the fill
            // triangulator already uses for holes: a contour nested inside another is a HOLE and belongs
            // with its outer; a contour nested in nothing starts its own layer.  So the skull still comes
            // out as one layer (its holes are contained) and LADSPA comes out as six letters, each with its
            // counter kept.  A contour inside a hole (depth 2) is solid again and starts its own layer.
            var split = new List<List<SvgContour>>();
            foreach (var g in groups) SplitGroupByContainment(g, split);
            return split;
        }

        /// <summary>Bounds + a representative point for cheap containment tests.</summary>
        private static void ContourBounds(SvgContour c, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < c.points.Count; i++)
            {
                Vector2 p = c.points[i].position;
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
        }

        private static bool ContourContainsPoint(SvgContour c, Vector2 p)
        {
            bool inside = false;
            var pts = c.points;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
            {
                Vector2 a = pts[i].position, b = pts[j].position;
                if ((a.y > p.y) == (b.y > p.y)) continue;
                float t = (p.y - a.y) / (b.y - a.y);
                if (p.x < a.x + t * (b.x - a.x)) inside = !inside;
            }
            return inside;
        }

        private static void SplitGroupByContainment(List<SvgContour> group, List<List<SvgContour>> outGroups)
        {
            if (group.Count <= 1) { outGroups.Add(group); return; }

            int n = group.Count;
            var min = new Vector2[n]; var max = new Vector2[n]; var area = new float[n];
            var rep = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                ContourBounds(group[i], out min[i], out max[i]);
                area[i] = Mathf.Max(1e-9f, (max[i].x - min[i].x) * (max[i].y - min[i].y));
                rep[i]  = group[i].points.Count > 0 ? (Vector2)group[i].points[0].position : Vector2.zero;
            }

            // Immediate parent = the SMALLEST contour that contains this one. Depth parity then decides
            // solid (even) vs hole (odd), exactly as the triangulator does.
            var parent = new int[n];
            for (int i = 0; i < n; i++)
            {
                parent[i] = -1;
                float best = float.MaxValue;
                for (int j = 0; j < n; j++)
                {
                    if (j == i || !group[j].closed) continue;
                    if (rep[i].x < min[j].x || rep[i].x > max[j].x ||
                        rep[i].y < min[j].y || rep[i].y > max[j].y) continue;   // bbox reject first
                    if (!ContourContainsPoint(group[j], rep[i])) continue;
                    if (area[j] < best) { best = area[j]; parent[i] = j; }
                }
            }

            var depth = new int[n];
            for (int i = 0; i < n; i++)
            {
                int d = 0, walk = parent[i], guard = 0;
                while (walk >= 0 && guard++ < n) { d++; walk = parent[walk]; }
                depth[i] = d;
            }

            // Even depth starts a cluster; odd depth joins its immediate parent's cluster.
            var clusterOf = new int[n];
            for (int i = 0; i < n; i++) clusterOf[i] = -1;
            var clusters = new List<List<SvgContour>>();
            for (int i = 0; i < n; i++)
                if ((depth[i] & 1) == 0)
                { clusterOf[i] = clusters.Count; clusters.Add(new List<SvgContour> { group[i] }); }
            for (int i = 0; i < n; i++)
            {
                if ((depth[i] & 1) == 0) continue;
                int par = parent[i];
                if (par >= 0 && clusterOf[par] >= 0) clusters[clusterOf[par]].Add(group[i]);
                else clusters.Add(new List<SvgContour> { group[i] });   // orphaned hole: keep it visible
            }
            outGroups.AddRange(clusters);
        }

        // Hand group[1..] to the line as "extra contours" — as raw bézier ANCHORS (not pre-flattened),
        // so the line flattens them live every rebuild (curve quality follows the current flattener with
        // no re-import).  Rendered as mirrored child line renderers so a compound path draws ALL its
        // sub-paths as one layer.
        private void ApplyExtraContours(VectorShapeLine line, List<SvgContour> group)
        {
            if (line == null) return;
            if (group.Count <= 1) { line.SetSvgExtraContours(null, null); return; }

            var contours = new List<ShapePoint[]>();
            var closed   = new List<bool>();
            for (int i = 1; i < group.Count; i++)
            {
                var c = group[i];
                if (c.points.Count < 2) continue;
                contours.Add(c.points.ToArray());
                closed.Add(c.closed);
            }
            line.SetSvgExtraContours(contours, closed);
        }

        // The imported look, per the SVG Options "Import Filled" choice:
        //   OFF (default, the classic behaviour) → 3D tube outline showing its solid colour.
        //   ON → filled interior (hole-aware, like the source art in Illustrator); the tube is turned off
        //        so the fill IS the art (the thin LineRenderer outline stays — an Illustrator-style path
        //        edge — and can be widened/glowed on top if wanted).  Both branches set BOTH flags, so a
        //        re-import with the other option cleanly replaces the previous look.
        private void ApplySvgImportLook(VectorShapeLine line)
        {
            if (line == null) return;
            if (svgOptions.importFilled)
            {
                line.Tube3D      = false;
                line.FillEnabled = true;
            }
            else
            {
                line.Tube3D      = true;   // SVG imports default to 3D tube
                line.FillEnabled = false;
            }
            line.GlowCoreBoost = 0f;       // …showing its SOLID colour (no white-hot core washing it out)
        }

        private void ApplyContourGroupToSelf(List<SvgContour> group)
        {
            if (shape == null || group == null || group.Count == 0) return;
            // A compound element with extra sub-paths can only draw them as "outline strokes" via the
            // Line output — force Line mode so every sub-path renders (matches the multi-element child
            // path and the pre-grouping per-subpath behaviour).  Single sub-path keeps the user's mode.
            if (group.Count > 1 && OutputMode != VectorOutputMode.Line)
                OutputMode = VectorOutputMode.Line;   // setter calls SyncComponents → _activeOutput becomes the Line
            var first = group[0];
            shape.SetPoints(new List<ShapePoint>(first.points));
            shape.SetClosed(first.closed);
            SyncShapeToActive();
            if (_activeOutput is VectorShapeLine line)
            {
                if (first.hasColor) line.Color = first.color;
                if (first.lineWidth > 0f) line.LineWidth = first.lineWidth;
                ApplyExtraContours(line, group);
                ApplySvgImportLook(line);
                line.Rebuild();
            }
            else RebuildActive();
        }

        private VectorShapeHub CreateChildLayer(List<SvgContour> group, int index)
        {
            if (group == null || group.Count == 0 || group[0].points.Count < 2) return null;
            var contour = group[0];

            string layerName = string.IsNullOrEmpty(contour.id) ? $"Layer {index}" : contour.id;
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.hideFlags = HideFlags.HideInHierarchy;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Add SVG Layer");
#endif

            var childHub = go.AddComponent<VectorShapeHub>();
            childHub.svgImported = true;   // imported layer → disable Path/Wave in its inspector

            // Reuse the hub's auto-created embedded shape (edit mode) rather than creating + destroying
            // a second SO; at runtime there is none, so make one.
            var childShape = childHub.shape;
            if (childShape == null)
            {
                childShape = ScriptableObject.CreateInstance<VectorShape>();
                childShape.hideFlags = HideFlags.HideInHierarchy;
                childHub._runtimeOwnedShape = true;   // runtime-created → free it on the child's OnDestroy
            }
            childShape.name = layerName + "_Shape";
            childShape.SetPoints(new List<ShapePoint>(contour.points));
            childShape.SetClosed(contour.closed);

            childHub.OutputMode = VectorOutputMode.Line;
            childHub.Shape = childShape;
            childHub.SyncComponents();

            var childLine = childHub.GetComponent<VectorShapeLine>();
            if (childLine != null)
            {
                if (contour.hasColor) childLine.Color = contour.color;
                if (contour.lineWidth > 0f) childLine.LineWidth = contour.lineWidth;
                ApplyExtraContours(childLine, group);   // extra sub-paths of this element render under this one layer
                ApplySvgImportLook(childLine);
                childLine.Rebuild();
            }

            svgLayers.Add(childHub);
            return childHub;
        }

        public void ClearSvgLayers()
        {
            RefreshSvgLayers();
            for (int i = svgLayers.Count - 1; i >= 0; i--)
                DestroyLayer(svgLayers[i]);
            svgLayers.Clear();
            svgSelectedLayer = -1;
            svgImported = false;   // back to a normal (non-SVG) shape → Path/Wave usable again
            if (svgHost) { svgHost = false; SyncComponents(); }   // restore this hub's own output
            RebuildSvgParticles();   // no contributors left → clears the Particle System mesh
        }

        public void RemoveSvgLayer(int index)
        {
            if (index < 0 || index >= svgLayers.Count) return;
            DestroyLayer(svgLayers[index]);
            svgLayers.RemoveAt(index);
            if (index < svgSelectedLayer) svgSelectedLayer--;
            else if (index == svgSelectedLayer) svgSelectedLayer = Mathf.Min(svgSelectedLayer, svgLayers.Count - 1);
            if (svgSelectedLayer >= svgLayers.Count) svgSelectedLayer = svgLayers.Count - 1;
            if (svgSelectedLayer < 0 && svgLayers.Count > 0) svgSelectedLayer = 0;   // keep a valid selection while layers remain
            if (svgLayers.Count == 0 && svgHost) { svgHost = false; SyncComponents(); }
            RebuildSvgParticles();   // a contributor may have been removed
        }

        public void MoveSvgLayer(int from, int to)
        {
            if (from < 0 || from >= svgLayers.Count) return;
            to = Mathf.Clamp(to, 0, svgLayers.Count - 1);
            if (from == to) return;
            var item = svgLayers[from];
            svgLayers.RemoveAt(from);
            svgLayers.Insert(to, item);
            ApplyLayerOrder();
        }

        public void SetSvgLayerVisible(int index, bool visible)
        {
            if (index < 0 || index >= svgLayers.Count || svgLayers[index] == null) return;
            svgLayers[index].gameObject.SetActive(visible);
        }

        public bool IsSvgLayerVisible(int index)
            => index >= 0 && index < svgLayers.Count && svgLayers[index] != null && svgLayers[index].gameObject.activeSelf;

        public void RefreshSvgLayers()
        {
            for (int i = svgLayers.Count - 1; i >= 0; i--)
                if (svgLayers[i] == null) svgLayers.RemoveAt(i);
            if (svgSelectedLayer >= svgLayers.Count) svgSelectedLayer = svgLayers.Count - 1;
            if (svgSelectedLayer < 0 && svgLayers.Count > 0) svgSelectedLayer = 0;
        }

        private void ApplyLayerOrder()
        {
            for (int i = 0; i < svgLayers.Count; i++)
            {
                if (svgLayers[i] == null) continue;
                svgLayers[i].transform.SetSiblingIndex(i);
                var lr = svgLayers[i].GetComponent<LineRenderer>();
                if (lr != null) lr.sortingOrder = i;   // later layers draw on top
            }
        }

        private void DestroyLayer(VectorShapeHub layerHub)
        {
            if (layerHub == null) return;
            var s = layerHub.shape;
            var go = layerHub.gameObject;
            SafeDestroy(go);                  // destroy the GO first so the Line unsubscribes cleanly
            if (s != null) SafeDestroy(s);    // then the embedded shape
        }
    }
}
