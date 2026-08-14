using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Outputs a VectorShape's evaluated polyline to a LineRenderer.
    ///
    /// Transverse-wave noise displaces each point perpendicular to the path using
    /// the standard wave equation:
    ///     y(x,t) = A · sin( 2π/λ · (x − v·t) + φ )
    /// where x is the normalised arc-length (0–1, fraction of total path length),
    /// λ is wavelength in the same 0–1 space (e.g. 0.25 = 4 cycles across the path),
    /// v is wave-propagation speed (0–1 units per second, 0 = static),
    /// A is amplitude in world units, and φ is a phase offset in radians.
    ///
    /// Using normalised position means the wave pattern is anchored to the shape
    /// itself — morphing / animating the shape does not shift the wave phase.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    [AddComponentMenu("")]
    public partial class VectorShapeLine : VectorShapeBase
    {
        [SerializeField] private Color    color          = Color.white;
        [SerializeField] private bool     useGradient    = false;
        [SerializeField] private Gradient colorGradient  = null;  // used when useGradient is true
        [SerializeField] private bool     gradientLoop   = false; // seamlessly blends end back to start
        // ANIMATABLE gradient mode: Unity's Animation window cannot keyframe a Gradient object, so this
        // mode drives the gradient from two plain Color fields instead — keyframe `gradientColorA` /
        // `gradientColorB` under Vector Shape Line (Script).  While ON, colorGradient is regenerated as
        // A→B every rebuild (the Gradient field is hidden in the inspector and its keys overwritten);
        // every downstream consumer (line / tube / fill / glow / markers) keeps reading colorGradient
        // unchanged, so the whole render stack follows the animated colours automatically.
        [SerializeField] private bool  gradientAnimatable = false;
        [SerializeField] private Color gradientColorA     = Color.white;  // gradient start (t = 0)
        [SerializeField] private Color gradientColorB     = Color.white;  // gradient end   (t = 1)
        [SerializeField] private float lineWidth = 0.01f;
        [SerializeField] private bool  bakeMeshForParticles = false;

        // When true (default) the line billboards to face the camera (LineAlignment.View)
        // so its width is always visible from every angle — the path still traces its
        // shape in world space (a ground ring still foreshortens into an ellipse), but the
        // ribbon never goes edge-on, so it never disappears.
        // When false it lies flat in the object's local plane (LineAlignment.TransformZ) —
        // a true ground-decal ribbon that vanishes when viewed perfectly edge-on.
        [SerializeField] private bool  faceCamera = true;

        // ── 3D tube ───────────────────────────────────────────────────────────
        // When enabled the path is swept into a real tube mesh (rendered through a
        // MeshRenderer with the glow material) instead of a flat LineRenderer ribbon,
        // so the line has true 3D thickness and is visible from every angle — it can
        // never go edge-on and vanish.  lineWidth is the tube diameter.
        [SerializeField] private bool tube3D    = false;
        [Range(3, 24)]
        [SerializeField] private int  tubeSides = 8;     // cross-section resolution (3–24)

        // Filled interior — hole-aware (an SVG letterform keeps its counters), drawn on its own child
        // object so it stacks with the outline/tube.  Colour follows Color/Gradient.  Turned on by the
        // SVG importer's "Import Filled" option, or manually.  Every sub-path is treated as closed for
        // the fill (SVG fills implicitly close open sub-paths).
        [SerializeField] private bool fillEnabled = false;
        // Fill-only transparency, SEPARATE from the line/outline colour — keyframe `fillOpacity` in the
        // Animation window to fade the fill in/out while the outline stays put.  Multiplies the fill
        // tint's alpha (the line's own colour alpha still applies as the base).
        [Range(0f, 1f)]
        [SerializeField] private float fillOpacity = 1f;
        // Fill-only colour (mirrors Ground Glow's Inherit Color pattern): ON = the fill follows the line's
        // Color/Gradient (the default — SVG imports keep their source colour); OFF = the fill uses its own
        // `fillColor`, independent of the outline.  Both keyframeable (fillColor under Vector Shape Line).
        // Neon glow for the FILL, reusing the outline's glow shader in its GROUND mode: that branch reads a
        // radial band from uv.y (0 centre -> 0.5 rim), which the conformed fan already produces per ring.
        // Off by default so existing filled shapes render exactly as before.
        [SerializeField] private bool  fillGlow      = false;
        // MULTIPLIER on Glow Intensity, mirroring how Cast Light scales off it.  A filled AREA needs far less
        // than a 0.01-wide line: at the line's own intensity every pixel of the fill clips past white (red
        // accumulating additively goes red -> orange -> yellow -> white), which reads as a solid blob rather
        // than a glow.  0.2 keeps the fill in the same colour family as the outline without saturating.
        [SerializeField] private float fillGlowIntensity = 0.2f;
        [SerializeField] private bool  fillInheritColor = true;
        [SerializeField] private Color fillColor        = Color.white;

        // ── Dashed line ──────────────────────────────────────────────────────
        [SerializeField] private bool  dashEnabled = false;
        [SerializeField] private float dashLength  = 0.65f; // dash portion of the dash+gap cycle (ratio with Gap)
        [SerializeField] private float dashGap     = 0.58f; // gap  portion of the dash+gap cycle (ratio with Length)
        // Upper-clamped to 256: the particle-bake builds ~CeilToInt(density) ribbon
        // segments, so an unbounded value (typo / animation key) could explode the mesh.
        [Range(0.01f, 256f)]
        [SerializeField] private float dashDensity = 12f;   // number of dash cycles along the shape

        // ── Neon glow ─────────────────────────────────────────────────────────
        // Self-contained additive glow — no post-processing / bloom required.
        // The halo is shaded across the line width; the hue comes from the line
        // Color/Gradient, so glowIntensity just controls how hot it burns.
        // Combines with dashEnabled to produce a glowing dashed line.
        public enum GlowBlend
        {
            Additive,      // One, One — neon accumulation, best on dark scenes
            AlphaBlended   // One, OneMinusSrcAlpha — premultiplied alpha, behaves on bright backgrounds
        }
        [SerializeField] private bool      glowEnabled   = false;
        [SerializeField] private GlowBlend glowBlend     = GlowBlend.Additive;
        [SerializeField] private float     glowIntensity = 2.5f;  // brightness multiplier (>1 burns toward white)
        [SerializeField] private float     glowFalloff   = 2f;    // halo edge softness exponent (higher = tighter core)
        [Range(0f, 1f)]
        [SerializeField] private float     glowCoreBoost = 0.5f;  // amount of white-hot centre (0 = pure colour)
        // Wide outer halo — a SECOND lobe on the glow profile.  Edge Softness alone cannot give both a tight
        // white core and a broad soft bleed: it is one power curve that reaches zero at the ribbon edge, so
        // sharpening the core starves the halo.  This adds the bleed independently, which is what gives the
        // deep neon-sign look (hot core, saturated band, wide falloff).  0 = OFF, unchanged from before.
        [SerializeField] private float     glowHalo      = 0f;    // strength of the outer bleed
        [SerializeField] private float     glowHaloWidth = 0.35f; // how far it spreads across the ribbon

        // ── Ground glow (floor light spill) ──────────────────────────────────
        // Casts the ring colour onto the floor as a soft radial wash that peaks in a
        // band at the ring radius and fades inward (toward the feet) and outward — the
        // "magical AoE ring lighting the stone" look.  Rendered as a flat additive disc
        // on a dedicated child object, fully mobile-cheap (1 draw call, no lights).
        [SerializeField] private bool      groundGlowEnabled      = false;
        [SerializeField] private bool      groundGlowInheritColor = true;
        [SerializeField] private Color     groundGlowColor        = Color.red;
        [SerializeField] private float     groundGlowIntensity    = 2f;
        [Range(0f, 1f)]
        [SerializeField] private float     groundGlowInnerReach   = 0.6f;  // fraction of radius the wash reaches toward the feet
        [SerializeField] private float     groundGlowOuterReach   = 0.4f;  // fraction of radius the wash bleeds past the ring
        [SerializeField] private float     groundGlowWidth        = 0.35f; // PATH strip half-width in WORLD units (open shapes)
        [SerializeField] private float     groundGlowInnerSoft    = 2f;    // falloff exponent inward (higher = tighter)
        [SerializeField] private float     groundGlowOuterSoft    = 1.5f;  // falloff exponent outward (lower = longer bleed)
        [Range(0f, 0.3f)]
        [SerializeField] private float     groundGlowInnerFill    = 0.08f; // constant low wash on the whole interior
        [SerializeField] private float     groundGlowHeight       = 0.01f; // tiny lift off the surface (anti z-fight)
        // Sorting order — the floor-glow draws AFTER (on top of) anything with a LOWER
        // order.  In the URP 2D renderer a flat coplanar disc loses the draw-order tie to
        // the floor sprite and gets painted over; a higher order fixes that without
        // floating it.  Set this above your floor's sorting order (floors are usually 0).
        [SerializeField] private int       groundGlowSortingOrder = 1;
        // Render On Top — ON (default): the floor wash uses ZTest Always so it's never
        // buried by uneven ground (but it also draws over characters standing in it).
        // OFF: it respects scene depth (ZTest LEqual) so objects/characters OCCLUDE it —
        // best on a flat floor with a character inside the ring.
        [SerializeField] private bool      groundGlowRenderOnTop  = true;
        // Occlusion Softness (Render On Top OFF only) — eye-depth distance over which the wash
        // fades out behind scene geometry.  SMALL = crisp occlusion (a ridge cleanly hides the
        // glow behind it) but micro-bumps shorter than this still speckle; LARGER = bumps just
        // soft-dim (no speckle) but real ridges occlude more gently.  Set it a touch above your
        // terrain's bump height.
        [Range(0.02f, 3f)]
        [SerializeField] private float     groundGlowDepthFade    = 0.4f;
        // The ground glow drapes onto bumpy terrain automatically whenever the LINE conforms
        // (Conform To Surface) — it reuses the line's conform target, so there's no separate
        // ground-glow conform toggle.  For a flat floor/sprite it stays flat (sorting order
        // alone handles that).

        // ── Cast Light (real light bounce) ───────────────────────────────────
        // The glow is unlit additive — it can't illuminate other objects (a character
        // standing in the ring gets no red bounce).  Cast Light drives a real Point Light
        // at the ring centre so the colour actually lights nearby geometry + the floor.
        // OFF by default (it's 1 extra real-time light — opt in on mobile).
        [SerializeField] private bool      castLight          = false;
        [Range(1, 64)]
        [SerializeField] private int       castLightCount     = 4;     // EXACT number of point lights placed evenly along the shape (1–64). Keep low on mobile (3–4) — each is a real-time light. High counts need the Forward+ rendering path.
        [SerializeField] private float     castLightIntensity = 0.1f;  // MULTIPLIER on Glow Intensity (light follows the glow)
        // Spread the lights over the FILLED AREA instead of along the outline.  Only takes effect with a
        // conformed fill (the fan supplies the area sampling); otherwise the outline placement is used.
        [SerializeField] private bool      castLightFill      = true;
        // Keeps TOTAL light output constant as the Lights count changes, so count becomes a pure "how smooth
        // is the spill" dial instead of also being a brightness dial you must re-compensate for.  Calibrated
        // at 6 lights, so a shape already using the default count looks the same as before.
        [SerializeField] private bool      castLightNormalize = true;
        private const float k_CastLightRefCount = 6f;
        [SerializeField] private float     castLightRange     = 0f;    // 0 = auto (ring radius × 2)
        [SerializeField] private float     castLightHeight    = 0.5f;  // offset from the shape, along CastLightAxis
        /// <summary>Which way Height moves the cast lights off the shape.</summary>
        public enum CastLightAxis { SurfaceNormal, WorldUp, WorldRight, WorldForward, ShapeForward }
        // Surface Normal = straight off the surface the light is lighting (right for a car panel, a wall or a
        // sloped face alike).  The old behaviour pushed lights radially AWAY FROM THE TARGET'S BOUNDING-BOX
        // CENTRE, which on a car sent them sideways in X instead of off the panel.
        [SerializeField] private CastLightAxis castLightAxis = CastLightAxis.SurfaceNormal;

        // Soft capsule caps for the dash ends (0 = hard rectangle, 0.5 = fully rounded).
        [Range(0f, 0.5f)]
        [SerializeField] private float     dashSoftCap = 0f;
        // Dash flow — scrolls the dash pattern along the line over time (e.g. a path
        // preview "marching" toward its destination).  0 = static.  Sign = direction.
        [SerializeField] private float     dashScrollSpeed = 0f;

        // ── Conform to ground ────────────────────────────────────────────────
        // Drape the whole line onto the floor collider (raycast each point down) so the
        // line follows uneven terrain — e.g. a navigation path lying on the ground.
        // Rebuild-only (no per-frame cost).  Needs a collider on the floor.
        [SerializeField] private bool      lineConform       = false;
        // Optional: conform to THIS specific object's collider(s) (e.g. a bumpy terrain) instead
        // of every collider on the Conform Layers.  When set, the layer mask is ignored and the
        // line / points drape onto this target's surface (TerrainCollider, MeshCollider, etc.).
        [SerializeField] private Transform lineConformTarget;
        // DEPRECATED / NOT USED.  This was a "drape onto any collider on these layers" fallback for when no
        // Conform Target is set.  It was removed from TryConformRaw because shapes conformed unexpectedly to
        // whatever happened to be underneath; conform now drapes ONLY onto an assigned Conform Target.
        // The field and its property are kept so existing assets and any external callers still deserialize
        // and compile — but setting it has NO EFFECT.  Assign a Conform Target instead.
        [HideInInspector]                     // dead: nothing reads it — kept only so old assets deserialize
        [SerializeField] private LayerMask lineConformLayers = 0;
        [SerializeField] private float     lineConformRayUp  = 5f;
        [SerializeField] private float     lineConformRayDown= 50f;
        [SerializeField] private float     lineConformLift   = 0.02f; // small lift above the surface
        // Which way the conform rays are cast.  Ground (default) = straight world-down — drapes onto
        // upward-facing surfaces (terrain, floors).  ShapeForward = along the shape's own facing axis
        // (local +Z, auto-flipped if the shape faces the other way) — drapes onto VERTICAL surfaces:
        // walls, props, machine fronts.  Editing handles / markers / glow all follow the same direction.
        public enum ConformDir { Ground, ShapeForward }
        [SerializeField] private ConformDir conformDirection = ConformDir.Ground;
        // World-space sample spacing for the conform drape.  Smaller = the line follows finer surface
        // detail (more samples; a straight 4-point rectangle stays a chord without them).  User-tunable
        // densification, bounded by the global conform vertex ceiling.
        [SerializeField] private float conformDetail = 0.1f;
        // Corner Rounding for the conformed line, as a MULTIPLIER of the automatic radius (2x line width, so
        // it scales with the line and stays resolution-independent).  1 = the default round, 0 = perfectly
        // SHARP corners, >1 = softer.  Sharp corners can show the LineRenderer's ribbon notch at the join —
        // that's the trade-off this control exposes.
        [SerializeField, Range(0f, 1f)] private float conformCornerRounding = 1f;
        // Radius range the fillet can actually reach on this shape, worst corner. PUBLIC — the inspector is
        // a separate assembly, and a slider whose whole travel is 0.060..0.082 needs to say so.
        [System.NonSerialized] public float _cornerSpanMin, _cornerSpanMax;
        // Diagnostic tracing: when on, the drape + editor drags log exactly what each point does and its
        // MEASURED distance from the target surface — so surface/bezier issues are traced, not guessed.
        // NOT SERIALISED — deliberately, and this is a fix for a trap I created.
        //
        // The "Debug Log" checkbox was removed from the inspector as developer clutter. But the value was
        // SAVED, so any shape that already had it ticked kept spamming [VSConform] every rebuild with the
        // off-switch gone: exactly the "running in console all the time" complaint, made permanent.
        //
        // Session-only fixes it at the root. It is off on every load, cannot be saved on, and is still
        // settable within a session from script (`line.ConformDebugLog = true`) when the conform pipeline
        // actually needs tracing — which is the only time anyone wants it.
        [System.NonSerialized] private bool conformDebugLog = false;
        public bool ConformDebugLog { get => conformDebugLog; set { conformDebugLog = value; s_conformDebugLog = value; } }
        public static bool s_conformDebugLog;   // static mirror the editor reads without a component ref
        // How much the lift follows the surface NORMAL vs world-up.  0 = world-up (legacy; sinks into
        // steep slopes), 1 = pure surface normal (max clearance but can jitter on faceted colliders).
        // 0.75 gives near-full perpendicular clearance on cliffs while damping per-triangle normal jitter.
        [Range(0f, 1f)]
        [SerializeField] private float     lineConformNormalLift = 0.75f;
        [System.NonSerialized] private Collider[] _conformColliders;   // cached from lineConformTarget
        private static readonly Collider[] s_emptyColliders = new Collider[0];
        // ShapeForward projection SIDE (+1 = along +forward, −1 = along −forward, 0 = undecided).  Decided
        // ONCE per rebuild (reset in Rebuild) by probing both ways from the first conform query — a single
        // consistent side for the whole rebuild is what makes the projection stable and predictable (per-
        // point side choice flipped faces mid-shape, tearing the line).  3ds-Max-style conform = one
        // direction, first hit, miss → stay raw.
        [System.NonSerialized] private int _conformSideSign;
        // Set by the ShapeForward drape: true once the shape carries 3D depth anywhere (it wraps).  The edit
        // handles read it so their projection matches the line's (all-radial), not a per-anchor z test.
        [System.NonSerialized] private double _lastConformRebuildTime;   // editor conform-rebuild throttle
        [System.NonSerialized] private bool _shapeConformWraps;
        // Per-anchor surface tangent frame (world), built by BuildConformSurfaceCurve so tangents bend ALONG
        // the surface.  T1/T2 are pre-scaled: one LOCAL tangent unit = one basis-vector length.  Read by the
        // editor via TryGetConformTangentFrame so the handle sits on and drags along the surface.
        [System.NonSerialized] private Vector3[] _cfAnchorW;       // ON the surface — builds the curve (unlifted, no distortion)
        [System.NonSerialized] private Vector3[] _cfAnchorLiftW;   // + Surface Lift — what the EDITOR shows, matching the drawn line
        [System.NonSerialized] private Vector3[] _cfT1;
        [System.NonSerialized] private Vector3[] _cfT2;
        [System.NonSerialized] private int _cfFrameCount;
        // Scratch for the ShapeForward drape (resolved local positions; NaN.x = unresolved). See DrapeLineOntoGround.
        [System.NonSerialized] private readonly System.Collections.Generic.List<Vector3> _drapeResolved = new System.Collections.Generic.List<Vector3>();
        // Per-sample surface hit + normal from the wrap drape, kept so the LIFT DIRECTION can be smoothed
        // afterwards (a raw per-sample normal flips at a sharp edge and steps the line).  zero normal = the
        // sample wasn't resolved by the wrap tier.
        [System.NonSerialized] private readonly System.Collections.Generic.List<Vector3> _drapeHitW = new System.Collections.Generic.List<Vector3>();
        [System.NonSerialized] private readonly System.Collections.Generic.List<Vector3> _drapeNrmW = new System.Collections.Generic.List<Vector3>();
        // Sample indices near an authored anchor — excluded from the drape's despike so intentional
        // sharp corners (and the fillet arcs around them) survive that pass.
        private static readonly HashSet<int> s_protectIdx = new HashSet<int>();
        [System.NonSerialized] private Transform  _conformCacheTarget;  // which target the cache was built from
        // Exact closest-point structures, parallel to _conformColliders (null entry => use the probe path).
        [System.NonSerialized] private MeshSurfaceQuery[] _conformQueries;
        [System.NonSerialized] private Transform[]        _conformQueryTf;
        private static bool s_warnedUnreadable;
        // Conform "watch" — last-seen pose/reference so Update() can auto re-drape when the
        // Conform Target (or its transform, or our own transform) moves or is (re)assigned.
        [System.NonSerialized] private Transform  _conformWatchTarget;
        [System.NonSerialized] private Matrix4x4  _conformWatchOwn;
        [System.NonSerialized] private Matrix4x4  _conformWatchTgt;
        [System.NonSerialized] private bool       _conformWatchInit;
        // Trajectory watch — re-aim live when this object or the trajectory target moves.
        [System.NonSerialized] private Transform  _trajWatchTarget;
        [System.NonSerialized] private Matrix4x4  _trajWatchOwn;
        [System.NonSerialized] private Matrix4x4  _trajWatchTgt;
        [System.NonSerialized] private bool       _trajWatchInit;

        // ── Transverse-wave noise ────────────────────────────────────────────
        [SerializeField] private bool  noiseEnabled    = false;
        [SerializeField] private float noiseAmplitude  = 0.05f; // A  — world-unit peak displacement
        [SerializeField] private float noiseWavelength = 0.25f;  // λ  — crest-to-crest distance (0–1 path fraction; 0.25 = 4 cycles)
        [SerializeField] private float noiseWaveSpeed  = 0f;    // v  — propagation speed (0–1 path fraction/sec, 0 = static)
        [SerializeField] private float noisePhase      = 0f;    // φ  — phase offset in radians (keyframeable)
        [Range(0f, 1f)]
        [SerializeField] private float noiseRandom      = 0f;    // 0 = pure sine  /  1 = full Perlin noise
        // Axis overrides — when none are ticked the wave is perpendicular to the path
        [SerializeField] private bool  noiseAxisX      = false;
        [SerializeField] private bool  noiseAxisY      = false;
        [SerializeField] private bool  noiseAxisZ      = false;

        // ── Runtime ──────────────────────────────────────────────────────────
        private LineRenderer _lineRenderer;
        private Material     _autoMaterial;
        private Material     _dashMaterial;
        private Material     _glowMaterial;

        // Ground-glow lives on a dedicated CHILD GameObject — this GO's MeshFilter/
        // MeshRenderer are already owned by the tube / particle-bake paths.
        private GameObject   _groundGlowGO;
        private MeshFilter   _groundGlowFilter;
        private MeshRenderer _groundGlowRenderer;
        private Mesh         _groundGlowMesh;
        private Material     _groundGlowMaterial;
        // Filled interior (hole-aware) — same child-object pattern as Ground Glow, fully independent of
        // the outline/tube/particle paths.
        private GameObject   _fillGO;
        private MeshFilter   _fillFilter;
        private MeshRenderer _fillRenderer;
        private Mesh         _fillMesh;
        private Material     _fillMaterial;
        private static Shader s_fillShader;                                        // Sprites/Default (pipeline-safe, vertex-colour)
        private int  _fillCachedShapeVersion = int.MinValue;                       // shape.Version of the last triangulation (recolour fast path)
        private int  _fillCachedConformKey   = int.MinValue;                       // conform inputs of that triangulation
        private int  _fillCachedExtraVersion = int.MinValue;                       // extra-contour edits of that triangulation
        private bool _fillOrphanSwept;                                             // once-per-reload orphan "__Fill" sweep done
        private readonly List<Vector2> _fillVerts2 = new List<Vector2>(512);       // TriangulateWithHoles output
        private readonly List<int>     _fillTris   = new List<int>(1024);
        private readonly List<Vector3> _fillVerts3 = new List<Vector3>(512);       // mesh upload scratch
        private readonly List<Vector2> _fillUvs    = new List<Vector2>(512);
        private readonly List<Color>   _fillCols   = new List<Color>(512);
        // Per-vertex radial position from the conformed fan: 0 at the region centre, 1 at the rim.  Drives the
        // glow shader's ground-mode band; empty when the fill wasn't built by the fan.
        internal readonly List<float>  _fillRadial = new List<float>(512);
        private GameObject   _castLightGO;     // parent "__CastLight"; carries N child Point Lights around the ring
        private readonly List<Light> _castLights = new List<Light>();
        private Vector3[]    _clWorld;         // cached world polyline for cast-light arc-length placement (no per-frame GC)
        private float[]      _clArc;           // cumulative arc length along _clWorld

        // Extra sub-paths of a grouped compound-path SVG layer (the first sub-path is `shape`; the rest are
        // stored here as flattened, pre-evaluated polylines and drawn as mirrored child line renderers).
        // PRIMARY storage: the extra sub-paths' bézier ANCHORS (serialized).  They are flattened to a
        // polyline LIVE at rebuild (cached below) — exactly like the main shape — so curve-quality
        // changes (e.g. an improved flattener) take effect on recompile with NO re-import needed.
        [SerializeField, HideInInspector] private List<ShapePoint> _svgExtraAnchors       = new List<ShapePoint>();
        [SerializeField, HideInInspector] private List<int>        _svgExtraAnchorLengths = new List<int>();
        [SerializeField, HideInInspector] private List<bool>       _svgExtraClosed        = new List<bool>();
        // LEGACY fallback: shapes imported before anchor storage kept the pre-flattened points here.
        // Still rendered (so old scenes don't break) until the shape is re-imported, which fills anchors.
        [SerializeField, HideInInspector] private List<Vector3>    _svgExtraPoints  = new List<Vector3>();
        [SerializeField, HideInInspector] private List<int>        _svgExtraLengths = new List<int>();

        private GameObject _svgExtraGO;   // parent "__SvgExtra"; carries the extra child LineRenderers
        private readonly List<LineRenderer> _svgExtraLR = new List<LineRenderer>();
        private readonly List<Vector3> _svgExtraScratch = new List<Vector3>(256);   // per-contour chamfer buffer (no per-frame GC)
        // Bumped by every mutation of the extra contours. The fill's recolour fast path keys on
        // shape.Version, which tracks contour 0's point list ONLY — so editing a hole changed the fill's
        // geometry while leaving the key identical, and the fill kept its old triangulation. Exactly the
        // failure the comment on that fast path already records for Surface Lift and Invert Region.
        [System.NonSerialized] private int _svgExtraVersion;

        // Non-serialized flattened cache, rebuilt from anchors when empty (after import or a domain
        // reload), so the current flattener is always used without re-importing.
        private readonly List<Vector3>    _svgExtraFlat        = new List<Vector3>(1024);
        private readonly List<int>        _svgExtraFlatLengths = new List<int>();
        private bool                      _svgExtraFlatBuilt;
        private int                       _svgExtraFlatRes = -1;   // curve resolution the cache was built at
        private VectorShape               _svgExtraTmpShape;   // reused throwaway to flatten each contour
        private readonly List<ShapePoint> _svgExtraSliceBuf    = new List<ShapePoint>(64);
        private readonly List<Vector2> _ggLoop = new List<Vector2>(128);
        // Reused buffers — avoid per-frame GC when a wave animates the ring.
        private Vector3[] _ggVerts;
        private Vector2[] _ggUvs;
        private Color[]   _ggCols;
        private int[]     _ggTris;
        private float[]   _ggWidth;   // smoothed per-vertex half-width for the path-strip glow
        // Mean achieved band width / requested Path Width after the curvature clamp (1 = full). Editor-only
        // diagnostic so a band throttled by a tight Wave can be explained instead of looking broken.
        [System.NonSerialized] private float _ggWidthRatio = 1f;
        // PUBLIC, not internal: the editor lives in com.dudy.vector-tool.editor, a SEPARATE assembly with
        // no InternalsVisibleTo, so `internal` here is a CS0122 at the call site — which blocks the whole
        // build and makes every unrelated edit look like it never compiled.
        public float GroundGlowWidthRatio => _ggWidthRatio;
        private readonly List<Vector3> _polylineCache = new List<Vector3>(128);
        /// <summary>The FINAL rendered polyline in LOCAL space (smooth/Catmull-Rom + chamfer + wave +
        /// drape).  The editor uses this so the edit-mode preview curve matches the rendered line
        /// exactly instead of re-drawing the raw per-point bezier.</summary>
        public System.Collections.Generic.IReadOnlyList<Vector3> RenderedPolylineLocal => _polylineCache;

        /// <summary>
        /// Editor helper: returns the point on the RENDERED (draped) line nearest to `world`.  The edit
        /// handles use this while conforming so every handle sits EXACTLY on the visible line — including
        /// points whose own forward projection falls past the target's silhouette (which have no surface
        /// of their own to land on, and would otherwise float at the flat authored depth).  World in,
        /// world out; falls back to the input when there's no line yet.
        /// </summary>
        public Vector3 SnapToRenderedLine(Vector3 world)
        {
            int c = _polylineCache.Count;
            if (c == 0) return world;
            if (c == 1) return transform.TransformPoint(_polylineCache[0]);
            Vector3 best = world; float bestSq = float.MaxValue;
            for (int i = 0; i < c - 1; i++)
            {
                Vector3 a = transform.TransformPoint(_polylineCache[i]);
                Vector3 b = transform.TransformPoint(_polylineCache[i + 1]);
                Vector3 ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-12f ? Mathf.Clamp01(Vector3.Dot(world - a, ab) / len2) : 0f;
                Vector3 p = a + ab * t;
                float sq = (p - world).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = p; }
            }
            return best;
        }
        private readonly List<Vector3> _tubePts       = new List<Vector3>(128); // dedup'd copy for tube build
        private float[]   _arcLen;          // reused arc-length table
        private Vector3[] _dirs;            // pre-computed displacement directions (one per vertex)
        private Vector3[] _positionsArray;

        // ── Reused scratch buffers (mobile: avoid per-frame GC when a wave/animation
        //    rebuilds the geometry every frame).  Each is reallocated only when its
        //    required length changes — stable during steady animation, so zero churn.
        // Flat-colour LineRenderer gradient (the common solid-colour path):
        private Gradient _flatGradient;
        private readonly GradientColorKey[] _flatCK = new GradientColorKey[2];
        private readonly GradientAlphaKey[] _flatAK = new GradientAlphaKey[2];
        // Animatable-gradient scratch (SyncAnimatableGradient) — reused keys + change detection so a
        // per-frame colour animation rebuilds the Gradient's keys only when A/B actually changed:
        private readonly GradientColorKey[] _gradAnimCK = new GradientColorKey[2];
        private readonly GradientAlphaKey[] _gradAnimAK = new GradientAlphaKey[2];
        private Color _gradAnimLastA, _gradAnimLastB;
        private bool  _gradAnimSynced;
        // Tube mesh scratch (RebuildTubeMesh):
        private float[]   _tubeArc;
        private Vector3[] _tubeTangents, _tubeNormals, _tubeBinorms;   // per-point frame (ring verts now go to _tubeVL Lists)
        // Dashed 3D tube → capped capsule segments (variable vertex count by dash density),
        // so these reuse Lists rather than exact-size arrays:
        private readonly List<Vector3> _tubeVL = new List<Vector3>(512);
        private readonly List<Vector3> _tubeNL = new List<Vector3>(512);
        private readonly List<Vector2> _tubeUL = new List<Vector2>(512);
        private readonly List<Color>   _tubeCL = new List<Color>(512);
        private readonly List<int>     _tubeTL = new List<int>(1024);
        private readonly List<Vector3> _tubeExtraBuf = new List<Vector3>(256);   // one extra sub-path's slice, fed to AppendTube
        private readonly List<Vector3> _tubeDecim    = new List<Vector3>(256);   // decimated polyline (collapse near-collinear runs before sweeping)
        private readonly List<float>   _dashRingU    = new List<float>(128);     // per-dash ring arc positions (endpoints + real vertices)
        // Particle-bake scratch (RebuildParticleMesh) — the Mesh itself is still
        // allocated fresh + atomically swapped (PS worker-thread race); only these
        // CPU buffers are reused:
        private float[]   _pmArc;
        private readonly List<Vector3> _pmVerts = new List<Vector3>(256);
        private readonly List<int>     _pmTris  = new List<int>(512);
        private readonly List<Color>   _pmCols  = new List<Color>(256);   // ribbon vertex colours → particle colour

        // Accumulated wave phase in radians.  Advanced by Update() only when
        // noiseWaveSpeed != 0, so transitioning from speed=0 to speed>0 via a
        // keyframe never causes a sudden phase jump (unlike Time.time * k * v,
        // which would snap forward by whatever k*v*t has accumulated at that moment).
        private float _wavePhase = 0f;
        private float _dashScrollPhase = 0f;   // accumulates dash flow over time

        // Particle-mesh components — persist across recompiles, destroyed only when toggled off / component removed
        private MeshFilter   _particleMeshFilter;
        private MeshRenderer _particleMeshRenderer;
        private Mesh         _particleMesh;

        private static Shader s_defaultShader;
        private static Shader s_dashShader;
        private static Shader s_glowShader;
        private static Shader s_groundShader;       // Dudy/VectorGroundGlow (ZTest Always + in-shader soft depth-fade)
        private static bool   s_warnedGroundShader; // one-time warning if the ground-glow shader can't be found

        // Re-arm the once-per-session warnings at each Play-mode start (statics persist under Fast Enter Play
        // Mode / domain-reload-off).  Cached Shaders are null-guarded and self-heal, so they are left alone.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlayModeWarnings()
        {
            // Runs on EVERY Play entry, including with Domain Reload disabled (Fast Enter Play Mode), which
            // is the whole point: without a domain reload these statics keep their values from the previous
            // session. The Asset Store validator flags every script holding a static for exactly this.
            //
            // Warning LATCHES — one-shot flags that suppress repeat spam within a session. Left set, a
            // problem reported once would stay silent for the rest of the editor session, so the second run
            // of a broken scene looks clean.
            s_warnedGroundShader = false;
            s_warnedCornerCap    = false;
            s_warnedUnreadable   = false;
            s_warnedLightLimit   = false;

            // A CACHED QUERY, and the one that is a correctness bug rather than lost noise: this holds the
            // URP asset's Additional Lights per-object limit, read once (-2 = never queried). Change the URP
            // asset or switch renderer between Play sessions and the stale number is what Cast Light warns
            // against — so it reports the OLD limit, or stays silent when it should warn. Force a re-query.
            s_urpLightLimit = -2;

            // The editor's mirror of a per-component debug flag. The field itself is [NonSerialized], so
            // without a domain reload to clear it this static could outlive the component that set it.
            s_conformDebugLog = false;

            // NOT reset here, deliberately: the cached Shader and Mesh statics (s_defaultShader, s_dashShader,
            // s_glowShader, s_markerRing/Dot …) are each guarded by `if (x == null)`, and Unity's null
            // operator reports a DESTROYED object as null — so they rebuild themselves if the object went
            // away and are safe to keep when it did not.
        }

        // Property IDs cached once — avoids string hashing on every update.
        private static readonly int k_DashLength  = Shader.PropertyToID("_DashLength");
        private static readonly int k_DashGap     = Shader.PropertyToID("_DashGap");
        private static readonly int k_DashDensity = Shader.PropertyToID("_DashDensity");
        private static readonly int k_DashScroll  = Shader.PropertyToID("_DashScroll");
        private static readonly int k_DashOn        = Shader.PropertyToID("_DashOn");
        private static readonly int k_GlowIntensity = Shader.PropertyToID("_GlowIntensity");
        private static readonly int k_GlowFalloff   = Shader.PropertyToID("_GlowFalloff");
        private static readonly int k_CoreBoost     = Shader.PropertyToID("_CoreBoost");
        private static readonly int k_SrcBlend      = Shader.PropertyToID("_SrcBlend");
        private static readonly int k_DstBlend      = Shader.PropertyToID("_DstBlend");
        private static readonly int k_TubeMode      = Shader.PropertyToID("_TubeMode");
        private static readonly int k_DashSoftCap     = Shader.PropertyToID("_DashSoftCap");
        private static readonly int k_HaloStrength    = Shader.PropertyToID("_HaloStrength");
        private static readonly int k_HaloWidth       = Shader.PropertyToID("_HaloWidth");
        private static readonly int k_GroundMode      = Shader.PropertyToID("_GroundMode");
        private static readonly int k_GroundIntensity = Shader.PropertyToID("_GroundIntensity");
        private static readonly int k_GroundInnerSoft = Shader.PropertyToID("_GroundInnerSoft");
        private static readonly int k_GroundOuterSoft = Shader.PropertyToID("_GroundOuterSoft");
        private static readonly int k_GroundInnerFill = Shader.PropertyToID("_GroundInnerFill");
        private static readonly int k_GroundOuterBoost = Shader.PropertyToID("_GroundOuterBoost");
        private static readonly int k_GroundDepthFade = Shader.PropertyToID("_DepthFade");
        private static readonly int k_ZTest           = Shader.PropertyToID("_ZTest");

        /// <summary>
        /// Returns the best available unlit-transparent shader for the active render
        /// pipeline without hard-coding a single name that only works in one pipeline.
        ///
        /// Resolution order (first non-null wins):
        ///   URP   → "Universal Render Pipeline/Particles/Unlit"  (vertex-colour, transparent)
        ///   HDRP  → "HDRP/Unlit"
        ///   Built-in → "Sprites/Default"
        ///
        /// Shader.Find returns null when the named shader is not present in the project
        /// (i.e. a different pipeline is active), so the fallback chain is automatic —
        /// no runtime pipeline-type detection needed.
        /// </summary>
        private static Shader FindDefaultShader()
        {
            return Shader.Find("Universal Render Pipeline/Particles/Unlit")  // URP
                ?? Shader.Find("HDRP/Unlit")                                  // HDRP
                ?? Shader.Find("Sprites/Default");                            // Built-in RP
        }

        // Cached IDs for the colour properties on different pipeline shaders.
        private static readonly int k_UnlitColor = Shader.PropertyToID("_UnlitColor"); // HDRP/Unlit
        private static readonly int k_BaseColor  = Shader.PropertyToID("_BaseColor");  // URP shaders
        private static readonly int k_MatColor   = Shader.PropertyToID("_Color");      // Built-in / our shader

        /// <summary>
        /// Writes the effective line colour to every common material colour property
        /// so the line renders correctly regardless of which pipeline-specific shader
        /// is in use.  HDRP/Unlit does not read vertex colours, so the average
        /// gradient colour is sampled when a gradient is active.
        /// </summary>
        private void PushMaterialColor(Material mat)
        {
            if (mat == null) return;
            Color c = (useGradient && colorGradient != null)
                ? colorGradient.Evaluate(0.5f)   // mid-gradient sample as a fallback
                : color;
            // SetColor is safe even when the shader doesn't expose the property —
            // Unity just no-ops.  This makes the helper work across all three pipelines.
            mat.SetColor(k_UnlitColor, c);
            mat.SetColor(k_BaseColor,  c);
            mat.SetColor(k_MatColor,   c);
        }

        /// <summary>
        /// HDRP/Unlit ships with Surface Type = Opaque by default.  Without explicit
        /// transparency setup, the LineRenderer will render as an opaque solid colour
        /// and the gradient's alpha channel will be ignored.  This method enables
        /// alpha blending, sets the transparent render queue, and turns on the
        /// transparency shader keywords that the HDRP unlit shader checks at compile time.
        /// Safe no-op when the shader is anything other than HDRP/Unlit.
        /// </summary>
        private static void ConfigureMaterialForPipeline(Material mat)
        {
            if (mat == null || mat.shader == null) return;
            if (mat.shader.name != "HDRP/Unlit") return; // URP/Built-in already transparent

            mat.SetFloat("_SurfaceType",       1f); // 1 = Transparent
            mat.SetFloat("_BlendMode",         0f); // 0 = Alpha
            mat.SetFloat("_SrcBlend",          (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend",          (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_AlphaCutoffEnable", 0f);
            mat.SetFloat("_ZWrite",            0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ALPHA");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        // ── Public API ───────────────────────────────────────────────────────
        public Color    Color         { get => color;         set { color         = value; ApplyColorChange(); } }
        public bool     UseGradient   { get => useGradient;   set { useGradient   = value; ApplyColorChange(); } }
        public Gradient ColorGradient { get => colorGradient; set { colorGradient = value; ApplyColorChange(); } }
        public bool     GradientLoop  { get => gradientLoop;  set { gradientLoop  = value; ApplyColorChange(); } }
        // Animatable 2-colour gradient (Gradient objects can't be keyframed — these Colors can).
        public bool  GradientAnimatable { get => gradientAnimatable; set { gradientAnimatable = value; _gradAnimSynced = false; SyncAnimatableGradient(); ApplyColorChange(); } }
        public Color GradientColorA     { get => gradientColorA;     set { gradientColorA     = value; SyncAnimatableGradient(); ApplyColorChange(); } }
        public Color GradientColorB     { get => gradientColorB;     set { gradientColorB     = value; SyncAnimatableGradient(); ApplyColorChange(); } }

        // Regenerates colorGradient from the two animatable Colors (A at t=0 → B at t=1).  Cheap: keys are
        // rewritten only when A/B actually changed, so per-frame colour animation costs one comparison.
        private void SyncAnimatableGradient()
        {
            if (!useGradient || !gradientAnimatable) return;
            if (_gradAnimSynced && colorGradient != null &&
                gradientColorA == _gradAnimLastA && gradientColorB == _gradAnimLastB) return;
            if (colorGradient == null) colorGradient = new Gradient();
            _gradAnimCK[0] = new GradientColorKey(gradientColorA, 0f);
            _gradAnimCK[1] = new GradientColorKey(gradientColorB, 1f);
            _gradAnimAK[0] = new GradientAlphaKey(gradientColorA.a, 0f);
            _gradAnimAK[1] = new GradientAlphaKey(gradientColorB.a, 1f);
            colorGradient.SetKeys(_gradAnimCK, _gradAnimAK);
            _gradAnimLastA = gradientColorA;
            _gradAnimLastB = gradientColorB;
            _gradAnimSynced = true;
        }
        public float LineWidth { get => lineWidth; set { lineWidth = Mathf.Max(0f, value); UpdateAppearance(); } }
        public bool  BakeMeshForParticles { get => bakeMeshForParticles; set { bakeMeshForParticles = value; Rebuild(); } }
        /// <summary>The CPU-readable mesh a ParticleSystem Shape module emits from when Bake Mesh For Particles
        /// is on: the baked flat ribbon when 3D Tube is OFF, or the swept tube mesh when 3D Tube is ON.  Feeding
        /// the tube mesh to a PS is safe because the hub copies it via CombineMeshes (it isn't shared live).</summary>
        public Mesh ParticleMesh => bakeMeshForParticles ? _particleMesh : null;
        public bool  FaceCamera { get => faceCamera; set { faceCamera = value; UpdateAppearance(); } }
        public bool  Tube3D     { get => tube3D;     set { tube3D     = value;                         Rebuild(); } }
        public bool  FillEnabled { get => fillEnabled; set { fillEnabled = value;                      Rebuild(); } }
        // Fill-only transparency (0..1), separate from the line colour.  Cheap to animate: with an
        // unchanged shape, RebuildFillMesh takes its recolour-only fast path (no re-triangulation).
        public float FillOpacity { get => fillOpacity; set { fillOpacity = Mathf.Clamp01(value); if (fillEnabled) RebuildFillMesh(); } }
        // Fill-only colour, separate from the line: Inherit ON follows Color/Gradient; OFF uses FillColor.
        // Same recolour-only fast path as FillOpacity — cheap to animate.
        public bool  FillGlow      { get => fillGlow;      set { fillGlow      = value;             Rebuild(); } }
        public float FillGlowIntensity { get => fillGlowIntensity; set { fillGlowIntensity = Mathf.Max(0f, value); Rebuild(); } }
        public bool  FillInheritColor { get => fillInheritColor; set { fillInheritColor = value; if (fillEnabled) RebuildFillMesh(); } }
        public Color FillColor        { get => fillColor;        set { fillColor        = value; if (fillEnabled) RebuildFillMesh(); } }
        public int   TubeSides  { get => tubeSides;  set { tubeSides  = Mathf.Clamp(value, 3, 24);     Rebuild(); } }

        public bool  DashEnabled { get => dashEnabled; set { dashEnabled = value;                         Rebuild(); } }
        public float DashLength  { get => dashLength;  set { dashLength  = Mathf.Max(0.001f, value);      Rebuild(); } }
        public float DashGap     { get => dashGap;     set { dashGap     = Mathf.Max(0.001f, value);      Rebuild(); } }
        public float DashDensity { get => dashDensity; set { dashDensity = Mathf.Clamp(value, 0.01f, 256f); Rebuild(); } }

        public bool      GlowEnabled   { get => glowEnabled; set { glowEnabled = value;                        Rebuild(); } }
        public GlowBlend GlowBlendMode { get => glowBlend;   set { glowBlend   = value;                        Rebuild(); } }
        public float GlowIntensity { get => glowIntensity; set { glowIntensity = Mathf.Max(0f, value);       Rebuild(); } }
        public float GlowFalloff   { get => glowFalloff;   set { glowFalloff   = Mathf.Max(0.01f, value);    Rebuild(); } }
        public float GlowCoreBoost { get => glowCoreBoost; set { glowCoreBoost = Mathf.Clamp01(value);       Rebuild(); } }
        public float GlowHalo      { get => glowHalo;      set { glowHalo      = Mathf.Clamp(value, 0f, 2f); Rebuild(); } }
        public float GlowHaloWidth { get => glowHaloWidth; set { glowHaloWidth = Mathf.Clamp(value, 0.05f, 1f); Rebuild(); } }

        public bool      GroundGlowEnabled      { get => groundGlowEnabled;      set { groundGlowEnabled      = value;                       Rebuild(); } }
        public bool      GroundGlowInheritColor { get => groundGlowInheritColor; set { groundGlowInheritColor = value;                       Rebuild(); } }
        public Color     GroundGlowColor        { get => groundGlowColor;        set { groundGlowColor        = value;                       Rebuild(); } }
        public float     GroundGlowIntensity    { get => groundGlowIntensity;    set { groundGlowIntensity    = Mathf.Max(0f, value);       Rebuild(); } }
        public float     GroundGlowInnerReach   { get => groundGlowInnerReach;   set { groundGlowInnerReach   = Mathf.Clamp01(value);       Rebuild(); } }
        public float     GroundGlowOuterReach   { get => groundGlowOuterReach;   set { groundGlowOuterReach   = Mathf.Max(0f, value);       Rebuild(); } }
        public float     GroundGlowWidth        { get => groundGlowWidth;        set { groundGlowWidth        = Mathf.Max(0.001f, value);   Rebuild(); } }
        public float     GroundGlowInnerSoft    { get => groundGlowInnerSoft;    set { groundGlowInnerSoft    = Mathf.Max(0.01f, value);    Rebuild(); } }
        public float     GroundGlowOuterSoft    { get => groundGlowOuterSoft;    set { groundGlowOuterSoft    = Mathf.Max(0.01f, value);    Rebuild(); } }
        public float     GroundGlowInnerFill    { get => groundGlowInnerFill;    set { groundGlowInnerFill    = Mathf.Clamp01(value);       Rebuild(); } }
        public float     GroundGlowHeight       { get => groundGlowHeight;       set { groundGlowHeight       = value;                       Rebuild(); } }
        public int       GroundGlowSortingOrder { get => groundGlowSortingOrder; set { groundGlowSortingOrder = value;                       Rebuild(); } }
        public bool      GroundGlowRenderOnTop  { get => groundGlowRenderOnTop;  set { groundGlowRenderOnTop  = value;                       Rebuild(); } }
        public float     GroundGlowDepthFade    { get => groundGlowDepthFade;    set { groundGlowDepthFade    = Mathf.Clamp(value, 0.02f, 3f); Rebuild(); } }
        public bool      CastLight              { get => castLight;              set { castLight              = value;                       Rebuild(); } }
        public int       CastLightCount         { get => castLightCount;         set { castLightCount         = Mathf.Clamp(value, 1, 64);  Rebuild(); } }
        public bool      CastLightFill { get => castLightFill; set { castLightFill = value; Rebuild(); } }
        public float     CastLightIntensity     { get => castLightIntensity;     set { castLightIntensity     = Mathf.Max(0f, value);       Rebuild(); } }
        public float     CastLightRange         { get => castLightRange;         set { castLightRange         = Mathf.Max(0f, value);       Rebuild(); } }
        public float     CastLightHeight        { get => castLightHeight;        set { castLightHeight        = value;                       Rebuild(); } }
        public CastLightAxis CastLightHeightAxis { get => castLightAxis;         set { castLightAxis          = value;                       Rebuild(); } }
        public float     DashSoftCap            { get => dashSoftCap;            set { dashSoftCap            = Mathf.Clamp(value, 0f, 0.5f); Rebuild(); } }
        public float     DashScrollSpeed        { get => dashScrollSpeed;        set { dashScrollSpeed        = value; } }   // no Rebuild — animated in Update
        public bool      LineConform            { get => lineConform;            set { lineConform            = value;                       Rebuild(); } }
        public Transform LineConformTarget      { get => lineConformTarget;      set { lineConformTarget      = value; _conformColliders = null;  Rebuild(); } }
        public ConformDir ConformDirection      { get => conformDirection;       set { conformDirection       = value; _conformSideSign = 0;  Rebuild(); } }
        public float      ConformDetail         { get => conformDetail;          set { conformDetail          = Mathf.Clamp(value, 0.01f, 5f); Rebuild(); } }
        public float      ConformCornerRounding { get => conformCornerRounding;  set { conformCornerRounding  = Mathf.Clamp(value, 0f, 1f);    Rebuild(); } }
        /// <summary>Call after adding/removing/swapping colliders on the SAME Conform Target so the cached collider
        /// list is refreshed and the line re-drapes (the cache only auto-refreshes when the Target reference changes).</summary>
        public void InvalidateConformCache() { _conformColliders = null; Rebuild(); }
        /// <summary>DEPRECATED — has no effect.  Conform drapes only onto <see cref="LineConformTarget"/>.</summary>
        public LayerMask LineConformLayers      { get => lineConformLayers;      set { lineConformLayers      = value;                       Rebuild(); } }
        public float     LineConformRayUp       { get => lineConformRayUp;       set { lineConformRayUp       = Mathf.Max(0f, value);       Rebuild(); } }
        public float     LineConformRayDown     { get => lineConformRayDown;     set { lineConformRayDown     = Mathf.Max(0f, value);       Rebuild(); } }
        public float     LineConformLift        { get => lineConformLift;        set { lineConformLift        = value;                       Rebuild(); } }
        public float     LineConformNormalLift   { get => lineConformNormalLift;  set { lineConformNormalLift  = Mathf.Clamp01(value);        Rebuild(); } }

        public bool  NoiseEnabled    { get => noiseEnabled;    set { noiseEnabled    = value;                          Rebuild(); } }
        public float NoiseAmplitude  { get => noiseAmplitude;  set { noiseAmplitude  = value;                          Rebuild(); } }
        public float NoiseWavelength { get => noiseWavelength; set { noiseWavelength = Mathf.Max(0.0001f, value);      Rebuild(); } }
        public float NoiseWaveSpeed  { get => noiseWaveSpeed;  set { noiseWaveSpeed  = value; } }
        public float NoisePhase      { get => noisePhase;      set { noisePhase      = value;                     Rebuild(); } }
        public float NoiseRandom     { get => noiseRandom;     set { noiseRandom     = Mathf.Clamp01(value);      Rebuild(); } }
        public bool  NoiseAxisX      { get => noiseAxisX;      set { noiseAxisX      = value; Rebuild(); } }
        public bool  NoiseAxisY      { get => noiseAxisY;      set { noiseAxisY      = value; Rebuild(); } }
        public bool  NoiseAxisZ      { get => noiseAxisZ;      set { noiseAxisZ      = value; Rebuild(); } }

        // ── Lifecycle ────────────────────────────────────────────────────────
        public override void Rebuild()
        {
            // A rebuild just happened — consume any queued one so LateUpdate does not repeat it.
            MarkRebuilt();
            if (shape == null) return;
            if (_lineRenderer == null) _lineRenderer = GetComponent<LineRenderer>();

            SyncAnimatableGradient();   // 2-colour animatable gradient → regenerate colorGradient (no-op unless enabled/changed)
            EnsureMaterial();
            ApplyDashScroll();   // re-push flow phase (a fresh material resets the uniform to 0)
            // Projectile trajectory replaces the waypoint polyline with a ballistic ARC (flies through
            // the AIR — the conform drape is skipped for it below; only the LANDING touches the ground).
            bool trajectory = pathTrajectory;
            if (trajectory) GenerateTrajectory();
            // Conform-to-3D-object: build the curve in each anchor's SURFACE frame so tangents bend along
            // the surface (not the shape's flat plane).  Falls back to the flat bezier if it can't run.
            else if (lineConform && conformDirection == ConformDir.ShapeForward && lineConformTarget != null
                     && BuildConformSurfaceCurve()) { }
            else            PolylineGenerator.GenerateWithZ(shape, _polylineCache);

            // ── 1. Close + chamfer the BASE polyline BEFORE applying the wave ──────
            //
            // ORDERING IS CRITICAL for smooth animation:
            //
            // (A width-driven corner chamfer used to run at this stage — removed; see the note below.)
            // and INSERTING extra vertices into _polylineCache.  If chamfering were done
            // after the wave, the wave-displaced positions would change which corners
            // qualify as "sharp" every frame — causing the vertex count to fluctuate and
            // producing a choppy, popping appearance when noiseAmplitude or noiseWavelength
            // are animated (or even during normal wave-speed playback over a moving shape).
            //
            // By chamfering the BASE polyline first, the topology (vertex count and order)
            // is fixed for the lifetime of the current shape.  The wave then displaces those
            // existing vertices without ever adding or removing any — guaranteeing that the
            // LineRenderer position count is stable every frame and the animation is smooth.

            // For closed shapes, manually close the path instead of using loop = true.
            // Unity's loop-join skips numCornerVertices rounding, so the seam always
            // renders as a sharp notch regardless of that setting.  Appending point[0]
            // at the end turns the seam into a regular join that does get rounded.
            bool isClosed = !trajectory && shape.IsClosed && _polylineCache.Count > 1;
            if (isClosed)
                _polylineCache.Add(_polylineCache[0]);

            // Chamfer all sharp corners (> 90°) so the LineRenderer miter spike never
            // exceeds lineWidth/2 — this eliminates the notch (positive width) and
            // the bump (negative width) that appear at tight bends such as star valleys.
            // NO WIDTH-DRIVEN CHAMFER.  RULE: Line Width sets the line's WIDTH and must never alter the
            // shape's geometry.
            //
            // ChamferSharpCorners used to run here on every corner past 90 degrees, insetting by
            // min(halfWidth/sin(halfAngle), 45% of each neighbouring segment). That is width-driven geometry
            // editing, and at large widths it hits the 45% clamp — at Line Width 1 on a ~1-unit shape every
            // corner was cut by nearly half a segment, turning an L into an octagon. Switching the cut from
            // an arc to a bevel only changed the SHAPE of the damage, not the fact that width was rewriting
            // the outline; both were the wrong fix.
            //
            // What it was protecting against: Unity's LineRenderer spikes (positive width) or folds inward
            // (negative width) at a very sharp bend, e.g. a star's valley. That artifact can return on such
            // shapes. Corner Rounding under Conform To Surface remains available and is the right lever,
            // because it is asked for explicitly rather than implied by a width value.

            // ── 2. Apply wave on top of the stable polyline ───────────
            // RULE: Wave is mutually exclusive with conforming — a transverse wave displaces points
            // off the surface the line is draped on, so it's suppressed whenever a Conform Target is set.
            // Suppress wave on a grouped compound-path SVG layer: the wave only mutates the main
            // _polylineCache, so the 153 extra sub-paths would stay flat and the layer would split.
            // …and BOTH extra-contour stores have to be consulted, which is the bug this line carried.
            // `_svgExtraLengths` is the LEGACY baked-points list; anchor-based imports live in
            // `_svgExtraAnchorLengths`, and SetSvgExtraContours explicitly CLEARS the legacy one ("a fresh
            // anchor-based import supersedes any legacy baked points"). So for every SVG imported since
            // anchor storage existed the guard read 0 and passed — reintroducing exactly the split it was
            // written to prevent: a letter's outline waving while its counters sat still. Silent, because
            // the check still looked correct. Every other consumer already tests both lists (see
            // RebuildTubeMesh and RebuildFillMesh); this one was missed when the storage changed.
            if (WaveActive())
            {
                // Adaptive subdivision so the wave has enough vertices to look smooth.
                //
                // The wave's worst-case slope in world units is 2π·A / (λ·L)
                // where L = roughLen.  Tall+narrow waves (high A / small λ·L) need
                // many more segments per cycle than gentle ones, otherwise the peaks
                // render as angular kinks and the LineRenderer's miter joins spike out.
                //
                // segmentsPerCycle = 12 + 8·steepness, clamped to [12, 48].
                //   steepness = A / (λ · L)  (dimensionless)
                //   • Default sine wave (A=0.05, λ=0.25, L=5): steepness ≈ 0.04 → 12 segs
                //   • Steep wave (A=0.78, λ=0.06, L=5):         steepness ≈ 2.6  → 32 segs
                //
                // Performance cap of 48/cycle keeps vertex count bounded even at the
                // most extreme parameters (a few hundred verts at worst).
                if (_polylineCache.Count > 1)
                {
                    float roughLen = 0f;
                    for (int si = 1; si < _polylineCache.Count; si++)
                        roughLen += Vector3.Distance(_polylineCache[si - 1], _polylineCache[si]);
                    if (roughLen > 0.0001f)
                    {
                        float steepness     = noiseAmplitude / Mathf.Max(0.001f, noiseWavelength * roughLen);
                        int   segPerCycle   = Mathf.Clamp(12 + Mathf.RoundToInt(steepness * 8f), 12, 48);
                        float maxSeg        = noiseWavelength * roughLen / segPerCycle;
                        // Cap total inserted points (a tiny wavelength via inspector/animation
                        // would otherwise subdivide into 10k+ verts every frame). 2048 sits
                        // far above any normal wave so visuals are unchanged for real values.
                        maxSeg = Mathf.Max(maxSeg, roughLen / 2048f);
                        SubdividePolyline(maxSeg);
                    }
                }

                ApplyTransverseWave();

                // Re-sync the closing vertex for closed shapes.
                // The wave formula sin(k·x − phase) gives different values at x=0 and
                // x≈1 unless the wavelength happens to divide the path length exactly,
                // so the closing vertex (a duplicate of the first vertex, appended above)
                // drifts away from the first vertex after wave displacement — producing a
                // visible seam gap.  Copying the already-displaced first vertex back to
                // the closing vertex guarantees a seamless join at zero cost.
                if (isClosed && _polylineCache.Count > 1)
                    _polylineCache[_polylineCache.Count - 1] = _polylineCache[0];
            }

            // Drape the finalised polyline onto the floor (before it feeds the LineRenderer /
            // tube / particle bake / ground glow) so the whole line follows the terrain.  A trajectory
            // is NOT draped — it flies through the air (only its landing touched the ground).
            // A compound-path SVG's EXTRA sub-paths are draped separately in EnsureSvgExtraFlatCache, so the
            // whole shape conforms as ONE piece (main + extras) — previously the extras stayed flat while the
            // main draped, and the 3D tube spiked between them.
            if (lineConform && !trajectory)
            {
#if UNITY_EDITOR
                // Times the CONFORM stages only.  "Feels laggy" has two completely different causes with the
                // same symptom: our rebuild costing milliseconds per mouse-move, or the Scene view simply
                // being expensive to RENDER (real-time lights + bloom + additive overdraw).  A number tells
                // them apart; guessing does not.
                var _swConform = System.Diagnostics.Stopwatch.StartNew();
#endif
                // NOTE: _conformSideSign is NOT reset here.  It is decided ONCE (on first conform, or when
                // the target/direction changes) and PERSISTS — otherwise, when the shape plane sits near
                // the target's mid-plane, front and back are ~equidistant and floating-point noise flips
                // the chosen side every rebuild, throwing the whole line between hemispheres (the "goes
                // crazy crossing the middle" bug).  A stable, sticky side is what fixes it.
                // User-tunable density (0 / unset from an older asset → the 0.1 default), clamped to a sane range.
                float detail = EffectiveConformDetail;
                SubdividePolylineWorld(detail);                   // dense enough to follow the surface, not bridge it
                DrapeLineOntoGround();
                // Skipped mid-drag (see EditorDragPreview): the line may briefly bridge under a crest, and
                // the release rebuild fixes it.
                if (!EditorDragPreview)
                    RefineDrapeAtBridges();                       // split any chord still bridging UNDER a sharp convex crest

                // Drop consecutive points too close to define a direction.  A LineRenderer builds each quad
                // perpendicular to its segment, so a near-zero-length segment yields a garbage perpendicular
                // and the quad splays into a thin spike — the triangular starburst seen at a tight corner.
                // The fillet arc packs several points into a small radius and the drape can land more than
                // one of them on the SAME surface spot, which is exactly how those zero-length segments appear.
                RemoveNearDuplicates(_polylineCache, Mathf.Max(1e-5f, Mathf.Abs(lineWidth) * 0.1f));
                s_conformDebugLog = conformDebugLog;              // keep the editor-side mirror current
#if UNITY_EDITOR
                _swConform.Stop();
                if (conformDebugLog)   // NOT gated on drag: the drag is exactly when we need the number
                {
                    s_conformMs += _swConform.Elapsed.TotalMilliseconds;
                    s_conformMsMax = System.Math.Max(s_conformMsMax, _swConform.Elapsed.TotalMilliseconds);
                    if (++s_conformSamples >= 30)
                    {
                        Debug.Log($"[VSCost] conform={s_conformMs / s_conformSamples:F2}ms " +
                                  $"fill={s_fillMs / s_conformSamples:F2}ms " +
                                  $"total={(s_conformMs + s_fillMs) / s_conformSamples:F2}ms " +
                                  $"(max conform {s_conformMsMax:F2}ms, {s_conformSamples} rebuilds, " +
                                  $"polyPts={_polylineCache.Count}, drag={EditorDragPreview})", this);
                        s_conformMs = 0; s_conformMsMax = 0; s_fillMs = 0; s_conformSamples = 0;
                    }
                }
#endif
                // Verbose per-rebuild dumps are suppressed DURING a drag: hundreds of identical 16-point
                // dumps are useless, and each Debug.Log captures a stack trace — expensive enough to be a
                // real share of the frame, and it polluted the very measurement meant to find the cost.
                if (conformDebugLog && !EditorDragPreview) LogConformDiagnostics("Rebuild");
            }

            // The ribbon gets a bevelled COPY; the shape itself stays sharp (see BevelForRibbon).
            BevelForRibbon(_polylineCache, _ribbonPts, Mathf.Abs(lineWidth) * 0.5f);

            int count = _ribbonPts.Count;
            if (_positionsArray == null || _positionsArray.Length != count)
                _positionsArray = new Vector3[count];

            for (int i = 0; i < count; i++) _positionsArray[i] = _ribbonPts[i];

            _lineRenderer.positionCount     = count;
            _lineRenderer.SetPositions(_positionsArray);

#if UNITY_EDITOR
            // RIBBON ALARM — what survives of the trace that found "segments disappear when I add a point".
            //
            // The verbose per-rebuild report (and the menu item that drove it) is gone: it measured min/max
            // spacing and a too-close count on every rebuild, including during drags, for a bug that is fixed
            // and explained at the fix site (BevelForRibbon). What remains is the part worth paying for — an
            // assertion that shouts if the ribbon ever becomes untenable again, needing no switch because a
            // diagnostic you have to enable is a diagnostic you do not have. It has caught two distinct
            // causes, so keep both tests:
            //
            //   • NON-FINITE position — a NaN/Infinity makes the LineRenderer emit a quad with no valid
            //     orientation (shards, missing spans). Every distance test misses it: comparisons against
            //     NaN are false, so it neither lowers a minimum nor counts as "too close".
            //   • COLLAPSED spacing — points far closer than the line is wide mean the dedupe pass failed;
            //     the quads then overlap and the ribbon's inner edge inverts, cancelling spans visually.
            //
            // Cheap by construction: squared distances (no sqrt), and it stops at the first offender rather
            // than accumulating statistics nothing reads.
            int anchorCount = shape != null ? shape.PointCount : 0;
            bool rbBad = false, rbCollapsed = false;
            float rbFloorSq = Mathf.Max(1e-5f, Mathf.Abs(lineWidth) * 0.1f) * 0.5f;
            rbFloorSq *= rbFloorSq;
            for (int i = 0; i < _ribbonPts.Count && !rbBad && !rbCollapsed; i++)
            {
                Vector3 q = _ribbonPts[i];
                if (float.IsNaN(q.x) || float.IsNaN(q.y) || float.IsNaN(q.z) ||
                    float.IsInfinity(q.x) || float.IsInfinity(q.y) || float.IsInfinity(q.z)) { rbBad = true; break; }
                if (i == 0 || count <= 2) continue;
                if ((_ribbonPts[i] - _ribbonPts[i - 1]).sqrMagnitude < rbFloorSq) rbCollapsed = true;
            }

            // No "expected point count" test: a straight segment (Corner mode, zero tangents) correctly
            // flattens to a single point, so anchors x curveRes is not a floor — comparing against it made
            // the old trace cry wolf on a perfectly good 6-anchor L.
            if (anchorCount >= 2 &&
                (count < 2 || _polylineCache.Count < anchorCount || rbBad || rbCollapsed))
                Debug.LogWarning($"[Dudy Vector] Ribbon looks broken on '{name}' — "
                    + $"anchors={anchorCount} -> polyline={_polylineCache.Count} -> ribbon={count}, "
                    + $"nonFinite={rbBad}, collapsedSpacing={rbCollapsed}, width={lineWidth}. "
                    + "Points closer together than the line is wide tear a mitered ribbon; see "
                    + "BevelForRibbon's minimum-spacing pass.", this);
#endif
            _lineRenderer.loop              = false;   // always false — closed shapes self-close above
            _lineRenderer.useWorldSpace     = false;
            // No corner-vertex FAN.  An 8-vertex fan at a sharp corner is what produced the bright "knot":
            // the fans of the densely-spaced corner-round points (and a sharp join's own fold) pile up under
            // the additive glow.  (The width-driven corner chamfer that used to follow was removed — see
            // the note in Rebuild — so nothing rounds corners implicitly any more.)  Dropping the fan keeps
            // the mesh at ~2·N verts, well under the 65535 limit even for a dense path.
            _lineRenderer.numCornerVertices = 0;
            UpdateAppearance();

            if (tube3D)
            {
                // 3D tube takes over rendering — hide the flat LineRenderer ribbon and
                // sweep the path into a real tube mesh on the MeshRenderer.
                _lineRenderer.enabled = false;
                RebuildTubeMesh();
            }
            else
            {
                _lineRenderer.enabled = true;
                if (bakeMeshForParticles) RebuildParticleMesh();
                else                      DestroyParticleComponents();
            }

            // Ground Glow and Cast Light are extensions of the glow, so they only apply
            // when the glow is active (glow enabled, or a 3D tube which forces glow on).
            // Disabling glow auto-disables both (their checkboxes are preserved).
            bool glowActive = glowEnabled || tube3D;

            // Floor light spill — independent of tube-vs-ribbon, on its own child object.
            // RULE: a Trajectory Arc flies through the AIR, so a ground-glow strip on the terrain
            // below it doesn't read as related — suppress the spill whenever the arc is active.
            // (The checkbox is preserved; it just won't render while Trajectory Arc is on.)
            // RULE: Conform To Surface in SHAPE FORWARD drapes the shape onto a PROP — a wall, a panel, a
            // car body.  A floor spill belongs to a shape lying on the ground; on a prop it renders a disc
            // somewhere unrelated to the surface the line is actually on.  Same reasoning as the Trajectory
            // Arc rule above, and like that one the checkbox is preserved — it just doesn't render.
            // RULE: a WAVE and the floor band fight for the same direction. The wave displaces each point
            // along (-tangent.y, tangent.x, 0) — perpendicular to the path, in the XY plane — and that is
            // exactly the direction the band spreads to make its width. So the band is built across a route
            // that is itself oscillating across the band, and the width clamp that stops it folding over
            // (0.85 x the local turn radius, and a wave's radius is λ²/(4π²·A)) throttles it to a sliver
            // as soon as the wave is anything but gentle. The result reads as "Ground Glow stopped working"
            // rather than as two effects that cannot both have that axis.
            //
            // Made explicit, like the Trajectory Arc and Shape Forward rules above, and for the same
            // reason: this was already the OUTCOME, silently. The checkbox is preserved either way — the
            // band simply doesn't render while the wave is actually displacing the line.
            bool ggOnProp = lineConform && conformDirection == ConformDir.ShapeForward;
            if (groundGlowEnabled && glowActive && !pathTrajectory && !ggOnProp && !WaveActive())
                 RebuildGroundGlowMesh();
            else DestroyGroundGlowObject();

            // Cleanup for an earlier build that had a "Surface Spill" band on a hidden "__SurfaceSpill"
            // child.  That feature was removed, so nothing owns those objects any more — and since they are
            // HideAndDontSave they can't be selected or deleted by hand in the Hierarchy.  Their material's
            // shader is gone too, so they render as magenta shards until swept up here.
            var orphanSpill = transform.Find("__SurfaceSpill");
            if (orphanSpill != null) SafeDestroy(orphanSpill.gameObject);

            // Real light bounce (lights characters / floor with the ring colour).
            // Mid-drag: keep the existing lights exactly where they are rather than re-placing them.
            if (castLight && glowActive) { if (!EditorDragPreview) EnsureCastLight(); }
            else                         DestroyCastLight();

            // Filled interior (hole-aware; child object) — independent of glow, stacks under outline/tube.
            // Historically suppressed while conforming, because the fill was a FLAT local-XY mesh that the
            // draped polyline would distort and leave floating off the surface.  That is still true for the
            // FLAT fill, so the suppression stays — but a fill with Conform To Surface on is tessellated and
            // draped (VectorShapeLine.FillConform.cs), so it is allowed through.
            // The fill IS rebuilt during a drag.  NOTE: this sits OUTSIDE the conform stopwatch below, which
            // is why an earlier "skipping the fill changes nothing" reading was meaningless — the timer never
            // covered it.  It is timed separately now.
#if UNITY_EDITOR
            var _swFill = System.Diagnostics.Stopwatch.StartNew();
#endif
            if (fillEnabled && (!ConformActive() || FillConformActive)) RebuildFillMesh();
            else                                                       DestroyFillObject();
#if UNITY_EDITOR
            _swFill.Stop();
            if (conformDebugLog) s_fillMs += _swFill.Elapsed.TotalMilliseconds;

            // WHAT IS ACTUALLY ON SCREEN.  Three renderers can draw this line — the flat LineRenderer, the
            // tube's MeshRenderer, and the fill's child — and each is switched off in a different place for a
            // different reason. When the shape vanishes, reading the code cannot tell you WHICH of them went
            // dark, and the tube path deliberately disables the LineRenderer, so "nothing visible" is a
            // legitimate state of two features rather than a single fault. One line, on the existing toggle.
            if (conformDebugLog && !EditorDragPreview)
            {
                int tubeVerts = _particleMeshFilter != null && _particleMeshFilter.sharedMesh != null
                              ? _particleMeshFilter.sharedMesh.vertexCount : -1;
                int fillVerts = _fillFilter != null && _fillFilter.sharedMesh != null
                              ? _fillFilter.sharedMesh.vertexCount : -1;
                Debug.Log($"[VSRender] tube3D={tube3D} fill={fillEnabled} polyPts={_polylineCache.Count}"
                    + $" | line: {(_lineRenderer == null ? "null" : _lineRenderer.enabled ? "ON" : "off")}"
                    + $" | tube: {(_particleMeshRenderer == null ? "null" : _particleMeshRenderer.enabled ? "ON" : "off")}"
                    + $" verts={tubeVerts} mat={(_glowMaterial == null ? "NULL" : "ok")}"
                    + $" | fill: {(_fillRenderer == null ? "null" : _fillRenderer.enabled ? "ON" : "off")}"
                    + $" verts={fillVerts} mat={(_fillMaterial == null ? "NULL" : "ok")}", this);
            }
#endif

            // Path markers (rings at waypoints + dots at endpoints) — tracks the shape.
            if (markersEnabled) RefreshPathMarkers();
            else                DestroyPathMarkers();

            RebuildSvgExtraLines();   // extra sub-paths of a grouped compound-path SVG layer
        }

        private void Update()
        {
            // Auto re-drape when conforming and the Conform Target (or its transform, or our
            // own transform) moves or is (re)assigned.  Runs in the editor too via [ExecuteAlways]
            // — so dragging the terrain, or dropping a new target into the slot, updates the path
            // live with NO shape edit needed.  Cost is one matrix compare per frame; Rebuild()
            // only fires when the pose actually changes, so a static scene stays free.
            if (lineConform)
            {
                Matrix4x4 own = transform.localToWorldMatrix;
                Matrix4x4 tgt = lineConformTarget != null ? lineConformTarget.localToWorldMatrix : Matrix4x4.identity;
                if (!_conformWatchInit || lineConformTarget != _conformWatchTarget
                    || own != _conformWatchOwn || tgt != _conformWatchTgt)
                {
                    // THROTTLE (editor only).  A conform rebuild re-drapes every sample — hundreds of
                    // surface queries — so doing it once per frame starves the editor when the target is
                    // animating or being dragged (the viewport itself became unusable).  Rebuild at most
                    // ~15x a second while editing; the watch fields are deliberately NOT updated when we
                    // skip, so the change is still pending and gets picked up on the next allowed tick.
                    bool allow = true;
#if UNITY_EDITOR
                    if (!Application.isPlaying)
                    {
                        double now = UnityEditor.EditorApplication.timeSinceStartup;
                        if (now - _lastConformRebuildTime < 0.066) allow = false;
                        else _lastConformRebuildTime = now;
                    }
#endif
                    if (allow)
                    {
                        _conformWatchInit   = true;
                        _conformWatchTarget = lineConformTarget;
                        _conformWatchOwn    = own;
                        _conformWatchTgt    = tgt;
                        Rebuild();
                    }
                }
            }

            // Trajectory: re-aim live when this object OR the target transform moves (editor preview +
            // a moving aim).  Independent of conform, since a trajectory usually has the drape OFF.
            if (pathTrajectory)
            {
                Matrix4x4 own = transform.localToWorldMatrix;
                Matrix4x4 tgt = trajectoryTarget != null ? trajectoryTarget.localToWorldMatrix : Matrix4x4.identity;
                if (!_trajWatchInit || trajectoryTarget != _trajWatchTarget
                    || own != _trajWatchOwn || tgt != _trajWatchTgt)
                {
                    _trajWatchInit   = true;
                    _trajWatchTarget = trajectoryTarget;
                    _trajWatchOwn    = own;
                    _trajWatchTgt    = tgt;
                    Rebuild();
                }
            }

                        // Only drive continuous animation when wave speed is non-zero (and not conforming).
            // WaveActive(), not a third hand-written copy of the condition. It also matters that this one
            // was MISSING the compound-SVG rule: on such a layer the wave is suppressed, so the phase
            // advanced and Rebuild() ran every single frame — the most expensive path in the package —
            // to produce geometry identical to the previous frame's.
            if (WaveActive() && noiseWaveSpeed != 0f)
            {
                // Advance _wavePhase by k·v·dt so the visual speed matches
                // sin(k·(x − v·t)) exactly, but phase is anchored to deltaTime
                // so keyframing speed from 0 → non-zero never causes a phase jump.
                float lambda  = Mathf.Max(0.0001f, noiseWavelength);
                float k       = Mathf.PI * 2f / lambda;
                // WRAPPED TO ONE CYCLE. Both readers are period-2π in this value — sin(k·x − φ) and the
                // Perlin circle's angle (x·2π − φ) — so wrapping is exactly equivalent, and it has to be
                // done. This grows faster than the dash phase did, because k scales it: at λ = 0.05,
                // k ≈ 126, so speed 1 adds ~126 rad/sec and an hour reaches ~450,000. A float there
                // resolves steps of ~0.03 rad, so the wave visibly stutters and then quantises — a long
                // scene degrading on its own, with nothing in the settings to explain it.
                _wavePhase    = Mathf.Repeat(_wavePhase + k * noiseWaveSpeed * Time.deltaTime,
                                             Mathf.PI * 2f);
                Rebuild();
            }

            // Dash flow — just animates a shader uniform (no geometry rebuild), so it's
            // free and runs every frame the dashes should "march" along the line.
            if (dashEnabled && dashScrollSpeed != 0f)
            {
                // WRAPPED TO ONE CYCLE. Every consumer reads this through frac(u * density - scroll), which
                // has period 1 in scroll, so wrapping is exactly equivalent — and it has to be done, because
                // the phase otherwise grows without bound: a scene left running accumulates speed x seconds,
                // and frac() of a large float loses the low bits that ARE the pattern. At a phase of ~3600
                // (one hour at speed 1) a float resolves steps of only ~4e-4, so the flow visibly stutters
                // and eventually freezes. Mathf.Repeat handles negative speeds the way frac does.
                _dashScrollPhase = Mathf.Repeat(_dashScrollPhase + dashScrollSpeed * Time.deltaTime, 1f);
                ApplyDashScroll();
                UpdateCastLightDashGating();   // …and let the lights travel WITH the dashes
            }
        }

        // Pushes the current dash-flow phase to whichever dash material is live.  Cheap
        // (one SetFloat); called from Update() and after EnsureMaterial().
        private void ApplyDashScroll()
        {
            if (_glowMaterial != null) _glowMaterial.SetFloat(k_DashScroll, _dashScrollPhase);
            if (_dashMaterial != null) _dashMaterial.SetFloat(k_DashScroll, _dashScrollPhase);
        }

        /// <summary>
        /// Re-evaluate ONLY the on/off state of the cast lights against the current flow phase.
        ///
        /// Cast lights are gated by the dash pattern (`l.enabled = DashVisibleAtNormalized(u)`) so a
        /// trail-reveal lights up progressively instead of the whole route at once. But that assignment
        /// lives in EnsureCastLight, which runs from Rebuild — and Dash Flow deliberately does NOT rebuild,
        /// it just animates a shader uniform. So the dashes marched while the lights stayed exactly where
        /// the last rebuild left them: teaching DashVisibleAtNormalized about the scroll phase was
        /// necessary but not sufficient, because nothing re-asked it per frame.
        ///
        /// This is not a rebuild and must never become one. Positions, colour, range, count and the light
        /// pool are all untouched — it flips at most 64 booleans, which is why it is safe to run every
        /// frame that the flow is running. Placement still comes from EnsureCastLight, so a light can only
        /// switch on and off where it already sits, never move.
        /// </summary>
        private void UpdateCastLightDashGating()
        {
            if (!castLight || !dashEnabled) return;
            int want = _castLights.Count;
            if (want == 0) return;                      // no pool yet (fresh domain reload) — Rebuild owns that

            // The SAME u as EnsureCastLight, deliberately duplicated rather than cached: if the two ever
            // disagree the lights gate against positions they are not at, which is invisible until it is
            // baffling. Closed rings step i/want (no seam duplicate); open paths include both endpoints.
            bool closedShape = shape == null || shape.IsClosed;
            for (int i = 0; i < want; i++)
            {
                Light l = _castLights[i];
                if (l == null) continue;
                float u = (want == 1) ? 0.5f
                                      : (closedShape ? (float)i / want : (float)i / (want - 1));
                l.enabled = DashVisibleAtNormalized(u);
            }
        }

        /// <summary>
        /// Projects a world point straight DOWN onto the conform surface and returns the draped
        /// position (already lifted by Conform Lift).  If a <see cref="lineConformTarget"/> is
        /// assigned, raycasts ONLY that object's collider(s) — TerrainCollider, MeshCollider,
        /// etc. — so the path hugs a referenced bumpy terrain; otherwise raycasts every collider
        /// on the Conform Layers.  Returns false (and leaves <paramref name="surface"/> = world)
        /// when nothing is hit.  Shared by the rendered line, the markers, and the editor handles
        /// so they all drape onto exactly the same surface.
        /// </summary>
        public bool TryConformPoint(Vector3 world, out Vector3 surface)
        {
            if (TryConformRaw(world, out Vector3 hit, out Vector3 normal))
            {
                surface = hit + ConformLiftVector(normal);
                return true;
            }
            surface = world;
            return false;
        }

        /// <summary>
        /// Deterministic per-point conform used for EDIT HANDLES: exactly the drape's own tiers —
        /// directional projection first, then radial (toward the target centre) for points past the
        /// silhouette — so a handle lands on its OWN surface spot every time.  This replaced snapping to
        /// the nearest point of the rendered line, which, for a point dragged off toward the shape
        /// interior, jumped to whatever far segment happened to be closest (the "ghost point").  Flattens
        /// the query to the shape plane (z=0) to match the planar drape.  Falls back to the input on a miss.
        /// </summary>
        public Vector3 ConformAnchorForEditor(Vector3 world)
        {
            EnsureConformColliders();
            Vector3 lp = transform.InverseTransformPoint(world);
            // When the surface-space curve is in use, the rendered curve STARTS at NearestSurface(anchor)
            // (see BuildConformSurfaceCurve).  Resolve the handle the same way so the anchor dot sits exactly
            // on the start of the line — the radial/directional tiers below land on a slightly different spot,
            // which left the dot floating off the curve.
            if (conformDirection == ConformDir.ShapeForward && _cfFrameCount > 0 &&
                _conformColliders != null && _conformColliders.Length > 0)
            {
                float probe = 1.5f * ConformTargetExtent();
                if (probe < 1e-4f) probe = lineConformRayUp + lineConformRayDown;
                // Lifted, matching the builder's editor-facing anchor — the dot sits ON the drawn line rather
                // than stranded on the surface below it when Surface Lift is raised.
                // Normal used as-is (already outward) — matching the builder; see the note there.
                if (NearestSurface(world, probe, out Vector3 nsHit, out Vector3 nsN, out _))
                    return nsHit + ConformLiftVector(nsN);
            }
            // A point placed in 3D (dragged onto the surface) conforms RADIALLY through its own position, so
            // the handle sits on whatever side it was placed — including the far hemisphere.  Mirrors the
            // WRAP tier of DrapeLineOntoGround so the handle and the rendered line agree exactly.
            if (conformDirection == ConformDir.ShapeForward && (_shapeConformWraps || Mathf.Abs(lp.z) > k_ConformDepthEps))
            {
                Vector3 c = ConformTargetCenter();
                Vector3 d = c - world;
                if (d.sqrMagnitude > 1e-6f &&
                    ConformCast(world, d.normalized, lineConformRayUp + lineConformRayDown, out Vector3 wh, out Vector3 wn))
                    return wh + ConformLiftVector(wn);
            }
            // Flat / legacy point: planar directional projection, then radial-to-centre fallback.
            lp.z = 0f;
            Vector3 w  = transform.TransformPoint(lp);
            if (TryConformPoint(w, out Vector3 s)) return s;
            Vector3 center = ConformTargetCenter();
            Vector3 dir = center - w;
            if (dir.sqrMagnitude > 1e-6f &&
                ConformCast(w, dir.normalized, lineConformRayUp + lineConformRayDown, out Vector3 rh, out Vector3 rn))
                return rh + ConformLiftVector(rn);
            return world;
        }

        /// <summary>
        /// Clearance distance the line is lifted off the surface.  Three terms, whichever is largest:
        ///   • k_MinConformLift — a hard NON-ZERO floor so the line can NEVER sit exactly on the surface
        ///     (Surface Lift = 0 would otherwise z-fight / sink, and a plain line has no depth bias to
        ///     save it).  This is what makes conform robust across every parameter — the user never has
        ///     to hand-tune a lift to stop sinking.  Surface Lift adds ON TOP of this.
        ///   • lineConformLift — the user's Surface Lift.
        ///   • tube floor — ONLY a 3D tube has radial thickness that reaches down into the surface; a
        ///     billboard line faces the camera so its WIDTH adds no downward reach (lifting a WIDE
        ///     billboard by half its width just floats it — the earlier bug).
        /// Markers reuse this so they clear by the same amount (the ground-glow wash keeps its flatter lift).
        /// </summary>
        private const float k_MinConformLift = 0.05f;

        /// <summary>
        /// Local-Z magnitude above which a conforming point is treated as "placed in 3D" (dragged onto the
        /// surface) rather than a flat authored point still sitting in the shape plane.  Placed points
        /// conform RADIALLY through their own position — the only way a point can live on the far hemisphere
        /// and cross the shape-plane silhouette.  Flat points (|z| below this) keep the planar directional
        /// drape, so freshly-created shapes and Conform-To-Ground are unchanged.
        /// </summary>
        private const float k_ConformDepthEps = 1e-3f;

        /// <summary>
        /// TRUE when the line is actively draping onto a surface — Conform To Surface is on AND a
        /// Conform Target is assigned.  The transverse Wave is mutually exclusive with this: a wave
        /// pushes points off the conformed surface, so the Wave category is suppressed while conforming.
        /// </summary>
        private bool ConformActive() => lineConform && lineConformTarget != null;

        private float ConformLiftMagnitude()
        {
            float tubeFloor = tube3D ? (lineWidth * 0.5f + 0.005f) : 0f;
            // z-fight floor: on GROUND the classic fixed 0.05 (invisible on large terrain).  On a PROP
            // (ShapeForward) 0.05 can be a big visible gap on a small model, so scale it to the target's
            // size — tiny on a 1-unit sphere, larger on a big prop — while still respecting an explicit
            // Surface Lift.  This is what stops the line hovering off small conform targets.
            float floor = conformDirection == ConformDir.ShapeForward
                ? Mathf.Max(0.002f, ConformTargetExtent() * 0.004f)
                : k_MinConformLift;
            return Mathf.Max(Mathf.Max(floor, lineConformLift), tubeFloor);
        }

        // Combined world extent (bounds.extents.magnitude) of the conform target's colliders — used to
        // scale the prop-drape z-fight floor to the model size.  0 when there's no target.
        private float ConformTargetExtent()
        {
            if (_conformColliders == null || _conformColliders.Length == 0) return 0f;
            bool has = false; Bounds b = default;
            for (int i = 0; i < _conformColliders.Length; i++)
            {
                var c = _conformColliders[i];
                if (c == null) continue;
                if (!has) { b = c.bounds; has = true; }
                else b.Encapsulate(c.bounds);
            }
            return has ? b.extents.magnitude : 0f;
        }

        /// <summary>
        /// The lift offset applied on top of a surface hit by the LINE drape (DrapeLineOntoGround).
        /// Lifts PERPENDICULAR to the surface (blended toward world-up by lineConformNormalLift) so
        /// steep slopes and cliffs get real clearance instead of the world-up lift's cos(slope) collapse
        /// — the reason the line sank into the mesh on steep terrain.  On flat ground normal≈up, so it's
        /// identical to before.
        /// </summary>
        private Vector3 ConformLiftVector(Vector3 normal)
        {
            float lift = ConformLiftMagnitude();
            if (conformDirection == ConformDir.ShapeForward)
            {
                // Wall/prop drape: lift purely along the SURFACE normal — world-up is meaningless on a
                // vertical face, and the hit normal always points back off the surface toward the shape.
                Vector3 nf = normal.sqrMagnitude > 1e-6f ? normal.normalized : -transform.forward;
                return nf * lift;
            }
            Vector3 n = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            if (n.y < 0f) n = Vector3.up;   // guard overhangs / under-faces (never push INTO the rock)
            Vector3 dir = Vector3.Slerp(Vector3.up, n, Mathf.Clamp01(lineConformNormalLift)).normalized;
            return dir * lift;
        }

        /// <summary>
        /// Raw conform raycast: returns the UN-lifted surface hit point AND its normal, so callers
        /// (e.g. waypoint markers) can both sit ON the surface and TILT to its slope.  Same target /
        /// layer logic as <see cref="TryConformPoint"/>.
        /// </summary>
        public bool TryConformRaw(Vector3 world, out Vector3 hitPoint, out Vector3 normal)
        {
            float rayLen = lineConformRayUp + lineConformRayDown;
            // Ground = straight world-down (the classic).  ShapeForward = along the shape's facing axis
            // with ONE side chosen ONCE and then STICKY (decided on first conform / target change, NOT reset
            // per rebuild — see the note in Rebuild; resetting it flip-flopped the side when the shape plane
            // sat near the target's mid-plane) — 3ds-Max-style conform: a single consistent projection
            // direction, first surface hit, miss → the point stays raw.  Predictable under movement, no
            // sideways grabs, no per-point face flipping.
            Vector3 castDir = Vector3.down;
            if (conformDirection == ConformDir.ShapeForward)
            {
                Vector3 fwd = transform.forward;
                if (lineConformTarget == null) { hitPoint = world; normal = -fwd; return false; }
                EnsureConformColliders();
                if (_conformSideSign == 0)
                {
                    // Decide the projection side once (reset each Rebuild): probe both ways from this
                    // query point; the side whose hit is nearer wins.  Neither hits → stay undecided
                    // (and unconformed) until the shape actually faces the surface within reach.
                    bool  hp = ConformCast(world, fwd,  rayLen, out Vector3 ph, out _);
                    bool  hn = ConformCast(world, -fwd, rayLen, out Vector3 nh, out _);
                    float dp = hp ? (ph - world).sqrMagnitude : float.MaxValue;
                    float dn = hn ? (nh - world).sqrMagnitude : float.MaxValue;
                    if (hp || hn) _conformSideSign = dp <= dn ? 1 : -1;
                    else { hitPoint = world; normal = -fwd; return false; }
                }
                castDir = fwd * _conformSideSign;
            }

            if (lineConformTarget != null)
            {
                EnsureConformColliders();
                if (ConformCast(world, castDir, rayLen, out hitPoint, out normal)) return true;
            }

            // No Conform Target assigned (or the ray missed it) → do NOT conform.  Conform To Surface drapes
            // ONLY onto an assigned Target; there is no "drape onto any collider on Floor Layers" fallback —
            // that made shapes conform unexpectedly when no Target was set.
            hitPoint = world; normal = -castDir;
            return false;
        }

        /// <summary>
        /// Editor drag-snap: raycasts an ARBITRARY ray (e.g. the scene-view mouse ray) against the
        /// Conform Target's colliders, so edit-mode point drags land exactly where the cursor points
        /// on the model instead of sliding in the abstract shape plane.  Same self-validating
        /// collider cache as the drape.  False when not conforming or the ray misses.
        /// </summary>
        public bool TryRaycastConformSurface(Ray ray, out Vector3 hit)
        {
            hit = default;
            if (!ConformActive()) return false;
            EnsureConformColliders();
            float best = float.MaxValue; bool ok = false;
            for (int i = 0; i < _conformColliders.Length; i++)
            {
                var c = _conformColliders[i];
                if (c == null) continue;
                if (!c.bounds.IntersectRay(ray)) continue;
                if (c.Raycast(ray, out RaycastHit h, 100000f) && h.distance < best)
                { best = h.distance; hit = h.point; ok = true; }
            }
            return ok;
        }

        // Self-validating collider cache: refetch the moment the referenced target changes, so
        // assigning / swapping the Conform Target re-drapes instantly without depending on
        // OnValidate timing.  Null-safe: Conform ON with no Target yet is a valid state.
        private void EnsureConformColliders()
        {
            if (lineConformTarget == null)
            {
                _conformColliders  = s_emptyColliders;
                _conformCacheTarget = null;
                return;
            }
            if (_conformColliders != null && _conformCacheTarget == lineConformTarget) return;
            _conformCacheTarget = lineConformTarget;
            _conformColliders   = lineConformTarget.GetComponentsInChildren<Collider>();
            _conformSideSign    = 0;   // new target → re-decide the projection side

            // Exact closest-point structures for every MeshCollider on the target.  Null entries (non-mesh
            // colliders, or a mesh with Read/Write disabled) simply fall back to the raycast probe path.
            _conformQueries  = new MeshSurfaceQuery[_conformColliders.Length];
            _conformQueryTf  = new Transform[_conformColliders.Length];
            bool anyExact = false, anyUnreadable = false;
            for (int i = 0; i < _conformColliders.Length; i++)
            {
                if (!(_conformColliders[i] is MeshCollider mc) || mc.sharedMesh == null) continue;
                _conformQueries[i] = MeshSurfaceQuery.Get(mc.sharedMesh);
                _conformQueryTf[i] = mc.transform;
                if (_conformQueries[i] != null) anyExact = true;
                else if (!mc.sharedMesh.isReadable) anyUnreadable = true;
            }
            if (anyUnreadable && !anyExact && !s_warnedUnreadable)
            {
                s_warnedUnreadable = true;
                Debug.LogWarning($"[Dudy Vector] Conform target '{lineConformTarget.name}' has a Mesh Collider whose " +
                                 "mesh is not readable, so conform is using the approximate raycast probe instead of " +
                                 "exact closest-point. Enable Read/Write on the model importer for the most precise, " +
                                 "smoothest conform.", this);
            }
        }

        // Combined world-space centre of the conform target's colliders — the aim point for the radial
        // (nearest-surface) fallback that keeps off-silhouette points on the model.
        private Vector3 ConformTargetCenter()
        {
            if (_conformColliders == null || _conformColliders.Length == 0)
                return lineConformTarget != null ? lineConformTarget.position : transform.position;
            bool has = false; Bounds b = default;
            for (int i = 0; i < _conformColliders.Length; i++)
            {
                var c = _conformColliders[i];
                if (c == null) continue;
                if (!has) { b = c.bounds; has = true; }
                else b.Encapsulate(c.bounds);
            }
            return has ? b.center : (lineConformTarget != null ? lineConformTarget.position : transform.position);
        }

        /// <summary>
        /// Measured signed height of a world point above the conform target's surface (positive = outside/
        /// above, ~0 = on it, negative = inside).  Casts from beyond the point toward the target centre and
        /// compares radii — a direct, collider-based measurement used only for diagnostics.  hit=false when
        /// the radial ray finds no target surface.
        /// </summary>
        public float MeasuredHeightAboveSurface(Vector3 p, Vector3 center, out bool hit)
        {
            hit = false;
            // EXACT when available: true distance to the closest surface point, SIGNED by the surface normal
            // (negative = inside the model).  The radial fallback below measures along a ray toward the
            // target centre, which on a boxy model is NOT the surface normal — so it reported misleading
            // values (including spurious negatives) even where the point was placed correctly.
            if (_conformQueries != null)
            {
                float bestAbs = float.MaxValue; float signed = 0f; bool got = false;
                for (int i = 0; i < _conformQueries.Length; i++)
                {
                    var q = _conformQueries[i]; var tf = _conformQueryTf[i];
                    if (q == null || tf == null) continue;
                    // Bounded search — never let one query sweep the whole grid.
                    float diagProbe = Mathf.Max(0.01f, ConformTargetExtent());
                    if (!q.ClosestPoint(tf.InverseTransformPoint(p), out Vector3 lp, out Vector3 ln, diagProbe)) continue;
                    Vector3 wp = tf.TransformPoint(lp);
                    Vector3 wn = tf.TransformDirection(ln);
                    float d = Vector3.Distance(p, wp);
                    if (d < bestAbs)
                    {
                        bestAbs = d; got = true;
                        signed = Vector3.Dot(p - wp, wn) < 0f ? -d : d;
                    }
                }
                if (got) { hit = true; return signed; }
            }
            Vector3 radial = p - center;
            float pr = radial.magnitude;
            if (pr < 1e-4f || _conformColliders == null) return 0f;
            Vector3 dir = radial / pr;
            Vector3 origin = center + dir * (pr + 1f);
            float rayLen = pr + 2f;
            float bestR = float.MaxValue;
            for (int i = 0; i < _conformColliders.Length; i++)
            {
                var c = _conformColliders[i];
                if (c == null) continue;
                if (!c.bounds.IntersectRay(new Ray(origin, -dir))) continue;
                if (c.Raycast(new Ray(origin, -dir), out RaycastHit h, rayLen))
                {
                    float r = (h.point - center).magnitude;
                    if (Mathf.Abs(pr - r) < Mathf.Abs(pr - bestR) || bestR == float.MaxValue) bestR = r;
                }
            }
            if (bestR == float.MaxValue) return 0f;
            hit = true;
            return pr - bestR;
        }

        /// <summary>
        /// Full per-point conform trace: authored position, draped/snapped position, and MEASURED distance
        /// from the surface, for every control point — plus the drape header (side, lift, centre, spacing).
        /// Toggle "Conform Debug Log" and this fires on rebuild, drag-end, and point-mode change.
        /// </summary>
        public void LogConformDiagnostics(string context)
        {
            var shape = Shape;
            if (shape == null) return;
            EnsureConformColliders();
            Vector3 center = ConformTargetCenter();
            var sb = new System.Text.StringBuilder(512);
            sb.Append("[VSConform] === ").Append(context).Append(" === '").Append(name).Append("'\n");
            // exactQueries tells you at a glance whether the EXACT closest-point path is live or whether it
            // silently fell back to the approximate raycast probe (unreadable mesh / non-mesh collider).
            int exactCount = 0;
            if (_conformQueries != null)
                for (int qi = 0; qi < _conformQueries.Length; qi++)
                    if (_conformQueries[qi] != null) exactCount++;
            sb.Append(string.Format("  dir={0} side={1} lift={2:F4} detail={3:F3} target={4} colliders={5} exactQueries={6} center={7} polyPts={8}\n",
                conformDirection, _conformSideSign, ConformLiftMagnitude(),
                EffectiveConformDetail,
                lineConformTarget != null ? lineConformTarget.name : "NULL",
                _conformColliders != null ? _conformColliders.Length : 0,
                exactCount,
                center.ToString("F3"), _polylineCache.Count));
            int nc = shape.PointCount;
            for (int i = 0; i < nc; i++)
            {
                var p = shape.GetPoint(i);
                Vector3 wAuthored = transform.TransformPoint(p.position);
                Vector3 wSnapped  = SnapToRenderedLine(wAuthored);
                float hAuthored = MeasuredHeightAboveSurface(wAuthored, center, out bool hitA);
                float hSnapped  = MeasuredHeightAboveSurface(wSnapped,  center, out bool hitS);
                sb.Append(string.Format(
                    "  P{0} mode={1} local=({2:F3},{3:F3},{4:F3}) inT=({5:F2},{6:F2}) outT=({7:F2},{8:F2}) | authoredHeight={9} snappedHeight={10}\n",
                    i, p.mode, p.position.x, p.position.y, p.position.z,
                    p.inTangent.x, p.inTangent.y, p.outTangent.x, p.outTangent.y,
                    hitA ? hAuthored.ToString("F4") : "MISS",
                    hitS ? hSnapped.ToString("F4") : "MISS"));
            }
            Debug.Log(sb.ToString());
        }

        // One directional conform cast against the cached target colliders (shared by Ground and
        // ShapeForward — Ground passes Vector3.down, reproducing the classic behaviour exactly).
        private bool ConformCast(Vector3 world, Vector3 dir, float rayLen, out Vector3 hitPoint, out Vector3 normal)
        {
            Vector3 origin = world - dir * lineConformRayUp;
            var ray = new Ray(origin, dir);
            float bestDist = float.MaxValue;
            Vector3 bestPt = default, bestN = -dir;
            bool hit = false;
            for (int i = 0; i < _conformColliders.Length; i++)
            {
                var c = _conformColliders[i];
                if (c == null) continue;
                // Cheap AABB reject first: for a tiled terrain / multi-collider target this
                // skips every collider the point isn't above, so a moving target costs
                // ~points×1 raycasts instead of points×colliders.
                if (!c.bounds.IntersectRay(ray, out float aabbDist) || aabbDist > rayLen) continue;  // also skip colliders beyond the clamped ray length
                if (c.Raycast(ray, out RaycastHit h, rayLen) && h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestPt = h.point;
                    bestN  = h.normal;
                    hit = true;
                }
            }
            hitPoint = bestPt; normal = bestN;
            return hit;
        }

        // Radial surface cast: ray from an EXPLICIT origin/direction, nearest hit among the conform
        // colliders.  The wrap drape casts from OUTSIDE the target inward along a sample's radial, so the
        // hit is always on the sample's OWN side.  (Casting from the sample itself — as ConformCast does —
        // put the origin INSIDE the sphere for near-crossing samples, so "first hit toward centre" was the
        // FAR wall; radLen wobble then flipped samples near/far and combed the line.)
        private bool RadialSurfaceCast(Vector3 origin, Vector3 dir, float len, out Vector3 hitPoint, out Vector3 normal)
        {
            var ray = new Ray(origin, dir);
            float best = float.MaxValue; Vector3 bp = default, bn = -dir; bool hit = false;
            for (int i = 0; i < _conformColliders.Length; i++)
            {
                var c = _conformColliders[i];
                if (c == null) continue;
                if (!c.bounds.IntersectRay(ray)) continue;
                if (c.Raycast(ray, out RaycastHit h, len) && h.distance < best)
                { best = h.distance; bp = h.point; bn = h.normal; hit = true; }
            }
            hitPoint = bp; normal = bn; return hit;
        }

        // 26 probe directions ({-1,0,1}^3 minus zero) for the concave NEAREST-surface search.
        private static readonly Vector3[] s_nearestDirs = MakeNearestDirs();
        private static Vector3[] MakeNearestDirs()
        {
            var l = new System.Collections.Generic.List<Vector3>(26);
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
                if (x != 0 || y != 0 || z != 0) l.Add(new Vector3(x, y, z).normalized);
            return l.ToArray();
        }

        // GENERAL nearest point on the conform surface to p, for CONCAVE meshes where radial-from-centre
        // fails.  Probes inward from every side (outside-in raycasts) so interior samples and back-faces are
        // handled and NO readable mesh is required — works on any collider.  Approximate to the probe
        // resolution but continuous, so it hugs the surface without the near/far flip a single ray had.
        private bool NearestSurface(Vector3 p, float probeDist, out Vector3 hitPoint, out Vector3 normal, out float dist,
                                    bool hasPrev = false, Vector3 prevHit = default)
        {
            hitPoint = p; normal = Vector3.up; dist = float.MaxValue;
            bool found = false;
            float bestScore = float.MaxValue;

            // EXACT PATH: true closest point on the collider's triangles.  Continuous and unquantised, so
            // neighbouring samples agree and the line comes out smooth without any downstream filtering.
            if (_conformQueries != null)
            {
                for (int i = 0; i < _conformQueries.Length; i++)
                {
                    var q = _conformQueries[i];
                    var tf = _conformQueryTf[i];
                    if (q == null || tf == null) continue;
                    // Bound by the caller's probe distance: a sample near the surface must never sweep
                    // the whole grid hunting a far-away triangle (that is what froze the editor).
                    if (!q.ClosestPoint(tf.InverseTransformPoint(p), out Vector3 lp, out Vector3 ln, probeDist)) continue;
                    Vector3 wp = tf.TransformPoint(lp);
                    Vector3 wn = tf.TransformDirection(ln);
                    if (wn.sqrMagnitude > 1e-12f) wn.Normalize();
                    float dd = Vector3.Distance(p, wp);
                    float score = hasPrev ? dd + Vector3.Distance(prevHit, wp) : dd;
                    if (score < bestScore) { bestScore = score; dist = dd; hitPoint = wp; normal = wn; found = true; }
                }
                if (found) return true;
            }

            var dirs = s_nearestDirs;
            float len = 2f * probeDist;
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 d = dirs[i];
                if (RadialSurfaceCast(p + d * probeDist, -d, len, out Vector3 hp, out Vector3 hn))
                {
                    float dd = Vector3.Distance(p, hp);
                    // CONTINUITY BIAS.  Picking the globally nearest surface per sample is ambiguous wherever
                    // two surfaces are nearly equidistant — e.g. at the lip of a recessed panel, where
                    // neighbouring samples flip between the outer face and the recess and the line shows a
                    // small step/kink even though every point is Smooth.  Scoring in the previous sample's
                    // hit keeps a run of samples on the SAME surface unless the nearer one wins clearly.
                    float score = hasPrev ? dd + Vector3.Distance(prevHit, hp) : dd;
                    if (score < bestScore) { bestScore = score; dist = dd; hitPoint = hp; normal = hn; found = true; }
                }
            }
            if (!found) dist = probeDist;
            return found;
        }

        // ── Surface-space conform curve ────────────────────────────────────────────────────────────────
        // Builds the conforming polyline as a bezier whose tangents bend ALONG the target surface, at ANY
        // shape orientation.  Each anchor gets an in-surface frame (T1,T2 perpendicular to the surface
        // normal); the 2D tangent (x,y) is applied in that frame, so a handle always curves the line ACROSS
        // the surface instead of lifting it off.  (The old bezier bent in the shape's flat local-XY plane,
        // which — when that plane stood perpendicular to the surface — the drape then flattened away.)
        // DrapeLineOntoGround still runs afterwards as a safety net, so positions stay on the surface even if
        // a frame is imperfect.  Returns false (caller falls back to the flat GenerateWithZ) if it can't run.
        private bool BuildConformSurfaceCurve()
        {
            int pc = shape.PointCount;
            if (pc < 2) return false;
            EnsureConformColliders();
            if (_conformColliders == null || _conformColliders.Length == 0) return false;
            Physics.SyncTransforms();

            float probe = 1.5f * ConformTargetExtent();
            if (probe < 1e-4f) probe = lineConformRayUp + lineConformRayDown;
            Matrix4x4 l2w = transform.localToWorldMatrix;
            Vector3 localXw = ((Vector3)l2w.GetColumn(0)).normalized;
            Vector3 localYw = ((Vector3)l2w.GetColumn(1)).normalized;
            Vector3 ls = transform.lossyScale;
            float scaleW = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
            if (scaleW < 1e-6f) scaleW = 1f;

            if (_cfAnchorW == null || _cfAnchorW.Length < pc)
            { _cfAnchorW = new Vector3[pc]; _cfAnchorLiftW = new Vector3[pc]; _cfT1 = new Vector3[pc]; _cfT2 = new Vector3[pc]; }

            Vector3 tgtCenter = ConformTargetCenter();
            Vector3 prevT1 = Vector3.zero;   // carried so neighbouring frames stay CONTINUOUS (see below)
            for (int i = 0; i < pc; i++)
            {
                Vector3 aW = transform.TransformPoint(shape.GetPoint(i).position);
                if (!NearestSurface(aW, probe, out Vector3 surf, out Vector3 n, out _) || n.sqrMagnitude < 1e-6f)
                { surf = aW; n = localYw; }
                n = n.normalized;

                // NOTE: the normal is already OUTWARD (mesh vertex normals point out; the probe path casts
                // from outside and hits front faces), so it is used as-is.  Re-orienting it toward the anchor
                // looks reasonable but is wrong whenever the anchor lies INSIDE the model — it flips the
                // normal inward and the lift then buries the point.

                // In-surface basis.  T1 comes from the PREVIOUS anchor's T1 where possible, so frames stay
                // continuous along the shape; a hard "use local X unless it's near-parallel to N" switch made
                // neighbouring anchors straddling that threshold pick completely different axes, so the same
                // tangent value pointed different ways and the curve twisted.  Seed from local X, and only
                // swap reference when the current one is nearly parallel to N (its projection vanishes).
                Vector3 refDir = prevT1.sqrMagnitude > 1e-8f ? prevT1 : localXw;
                Vector3 t1 = refDir - Vector3.Dot(refDir, n) * n;
                if (t1.sqrMagnitude < 1e-6f)   // reference ~parallel to N: try the other authoring axis, then any perpendicular
                {
                    refDir = Mathf.Abs(Vector3.Dot(localXw, n)) < 0.95f ? localXw : localYw;
                    t1 = refDir - Vector3.Dot(refDir, n) * n;
                    if (t1.sqrMagnitude < 1e-6f)
                    {
                        t1 = Vector3.Cross(n, Vector3.right);
                        if (t1.sqrMagnitude < 1e-6f) t1 = Vector3.Cross(n, Vector3.up);   // N was parallel to right
                    }
                }
                t1 = t1.normalized;
                Vector3 t2 = Vector3.Cross(n, t1).normalized;
                prevT1 = t1;
                // The CURVE is built from the anchor ON the surface (unlifted).  Lifting before building pushed
                // each anchor along its OWN normal, and an anchor near an edge picks up the SIDE face's normal,
                // so raising Surface Lift shoved those anchors sideways and the shape visibly inflated.
                _cfAnchorW[i]     = surf;
                // The EDITOR uses the lifted copy, so the anchor dot, tangent handles, hover highlight and "+"
                // all sit ON the drawn line (the drape lifts the line by the same amount) instead of being
                // stranded on the surface below it.  Display-only, so it can't distort the curve.
                _cfAnchorLiftW[i] = surf + ConformLiftVector(n);
                _cfT1[i] = t1 * scaleW;   // pre-scaled: 1 LOCAL tangent unit = scaleW world units
                _cfT2[i] = t2 * scaleW;
            }
            _cfFrameCount = pc;

            _polylineCache.Clear();
            int res = Mathf.Max(2, shape.CurveResolution);
            int segCount = shape.SegmentCount;
            bool closedShape = shape.IsClosed;

            // ── CORNER FILLETS, built INTO the curve ────────────────────────────────────────────────
            // A fillet trims each adjacent segment back by the radius and joins the two trim points with an
            // arc — the corner anchor becomes the arc's CONTROL point, not a point on the curve.
            //
            // This is done here, analytically, BEFORE sampling.  The previous implementation post-processed
            // the already-sampled polyline: it had to FIND the corner among the samples, then displace
            // whichever samples happened to be nearby.  That made the result depend on Detail, on the despike
            // pass and on a sharpness threshold — so it produced a one-sample notch instead of a curve
            // whenever the radius was smaller than the sample spacing.  Generated as part of the curve it is
            // smooth by construction and identical at any Detail.
            float[] trimIn  = new float[pc];   // world arc length trimmed from each anchor's INCOMING side
            float[] trimOut = new float[pc];   // …and its OUTGOING side
            _cornerSpanMin = 0f; _cornerSpanMax = 0f;
            // An imported SVG's corners come from the file, so the PER-POINT override is hidden for one
            // (see the note in VectorShapeEditorUtility) and ignored here too.  Not cosmetic: the value is
            // serialised on the point, so a stale `true` left over from before it was hidden would lock
            // that one corner with no control left to unlock it.  The shape-level Corner Rounding still
            // applies, uniformly — which is the only setting that can match a letter's counters anyway,
            // since the override never reached the extra contours.  One GetComponent per rebuild, against
            // a pass that already raycasts per point.
            bool svgOwnedCorners = GetComponent<VectorShapeHub>() is VectorShapeHub ownerHub && ownerHub.SvgImported;
            for (int a = 0; a < pc; a++)
            {
                // An open path's endpoints have no corner to fillet.
                if (!closedShape && (a == 0 || a == pc - 1)) continue;
                var sp = shape.GetPoint(a);
                float mult = (sp.overrideCornerRounding && !svgOwnedCorners)
                                                       ? Mathf.Max(0f, sp.cornerRounding)
                                                       : Mathf.Max(0f, conformCornerRounding);
                if (mult < 1e-5f) continue;
                int prevA = (a - 1 + pc) % pc, nextA = (a + 1) % pc;
                float lenPrev = Vector3.Distance(_cfAnchorW[a], _cfAnchorW[prevA]);
                float lenNext = Vector3.Distance(_cfAnchorW[a], _cfAnchorW[nextA]);
                // Never eat more than ~40% of either neighbour, so two adjacent fillets can't overlap.
                // FLOOR AT THE RIBBON'S TURN LIMIT.  A flat line of half-width w turning through radius r
                // has its INNER edge move backwards once r < w — the quads overlap and an additive glow
                // renders that overlap at double brightness (the starburst at a corner on a thick line).
                // So once the user asks for ANY rounding, never produce a radius tighter than the ribbon
                // can physically turn.  Still clamped to 40% of either neighbour so fillets can't collide.
                // The turn must be several ribbon-widths across, not merely wider than the half-width.
                // Measured: r=0.045 with halfWidth=0.030 (r/w=1.5) still produced the starburst, because
                // the arc's samples end up far closer together than the ribbon is wide, so consecutive
                // quads overlap almost entirely and stack under additive blending.
                // THE FLOOR ONLY MATTERS FOR ADDITIVE GLOW.  With densely-sampled arcs (above) consecutive
                // quads overlap heavily; additive blending stacks that into a bright starburst unless the
                // radius is large enough that each step turns only a few degrees.  Measured: r=0.045 at
                // half-width 0.030 still sparked, so additive needs ~4 half-widths.  Off, or Alpha-Blended,
                // overlapping quads simply cover each other and a much lower floor is safe.
                //
                // This is the reason Corner Rounding is tightly bounded on a thick additive line, and it is
                // a real constraint rather than a missing feature — the alternative (coarser arcs) was tried
                // and looked worse.  Thinner Line Width, or longer segments, is what widens it.
                bool additiveGlow = glowEnabled && glowBlend == GlowBlend.Additive;
                float foldFloor = (additiveGlow ? 2f : 0.5f) * Mathf.Abs(lineWidth);

                // MAP THE SLIDER ACROSS THE RANGE THAT ACTUALLY EXISTS.
                //
                // The radius has a hard floor (foldFloor, below) and a hard ceiling (40% of the shorter
                // neighbour, so two fillets cannot collide).  The old formula took the requested radius
                // literally and then clamped it into that window, which made most of the slider inert: with
                // Line Width 0.03 and half-metre segments, everything below ~0.24 hit the floor and
                // everything above ~0.8 hit the ceiling — 0.01 and 0.1 produced the identical corner, and
                // the default of 1 was already maximum.  Only a narrow middle band did anything at all.
                //
                // Interpolating between the two limits instead means every position on the slider moves the
                // corner: 0 is off (handled above), just-above-0 is the tightest turn the ribbon can make,
                // and 1 is as round as the segments allow.
                float maxR = Mathf.Min(0.45f * lenPrev, 0.45f * lenNext);
                if (maxR < 1e-5f) continue;
                float minR = Mathf.Min(foldFloor, maxR);        // the floor cannot exceed what fits
                float r = Mathf.Lerp(minR, maxR, Mathf.Clamp01(mult));
                if (r < 1e-5f) continue;
                // Narrowest span across all corners — what the slider can actually reach on THIS shape.
                if (maxR - minR < _cornerSpanMax - _cornerSpanMin || _cornerSpanMax <= _cornerSpanMin)
                { _cornerSpanMin = minR; _cornerSpanMax = maxR; }
                trimIn[a] = r; trimOut[a] = r;
                if (conformDebugLog && !EditorDragPreview)
                {
                    // halfW is the ribbon's half-width: the inner edge folds (additive starburst) whenever
                    // the fillet radius drops below it.  clamped=true means the neighbouring segments were
                    // too short to fit a big enough fillet, so the fold is geometric, not a bug.
                    float halfW = 0.5f * Mathf.Abs(lineWidth);
                    bool clamped = maxR <= minR + 1e-6f;      // the segments cannot fit even the floor
                    Debug.Log($"[VSConform] fillet P{a}: r={r:F4} range={minR:F4}..{maxR:F4} halfWidth={halfW:F4} "
                              + $"segPrev={lenPrev:F3} segNext={lenNext:F3} clamped={clamped} "
                              + $"willFold={(r < halfW)}");
                }
            }

            for (int i = 0; i < segCount; i++)
            {
                int j = (i + 1) % pc;
                var pa = shape.GetPoint(i);
                var pb = shape.GetPoint(j);
                Vector3 P0 = _cfAnchorW[i];
                Vector3 P3 = _cfAnchorW[j];
                Vector3 P1 = P0 + pa.outTangent.x * _cfT1[i] + pa.outTangent.y * _cfT2[i];
                Vector3 P2 = P3 + pb.inTangent.x  * _cfT1[j] + pb.inTangent.y  * _cfT2[j];

                // Trim this segment where its ends are filleted.
                float tA = trimOut[i] > 0f ? BezierTAtArcLength(P0, P1, P2, P3, trimOut[i], false) : 0f;
                float tB = trimIn[j]  > 0f ? BezierTAtArcLength(P0, P1, P2, P3, trimIn[j],  true)  : 1f;
                if (tB <= tA) { tA = 0f; tB = 1f; }   // degenerate (over-trimmed) → keep the plain segment

                if (i == 0 && trimOut[0] <= 0f)
                    _polylineCache.Add(transform.InverseTransformPoint(EvalBezier(P0, P1, P2, P3, tA)));

                for (int s = 1; s <= res; s++)
                {
                    float t = Mathf.Lerp(tA, tB, s / (float)res);
                    _polylineCache.Add(transform.InverseTransformPoint(EvalBezier(P0, P1, P2, P3, t)));
                }

                // Arc around anchor j: exit of this segment -> anchor j (control) -> entry of the next.
                if (trimIn[j] > 0f && (closedShape || j != pc - 1))
                {
                    int k = (j + 1) % pc;
                    var pc2 = shape.GetPoint(j);
                    var pd  = shape.GetPoint(k);
                    Vector3 Q0 = _cfAnchorW[j];
                    Vector3 Q3 = _cfAnchorW[k];
                    Vector3 Q1 = Q0 + pc2.outTangent.x * _cfT1[j] + pc2.outTangent.y * _cfT2[j];
                    Vector3 Q2 = Q3 + pd.inTangent.x   * _cfT1[k] + pd.inTangent.y   * _cfT2[k];
                    float tNext = trimOut[j] > 0f ? BezierTAtArcLength(Q0, Q1, Q2, Q3, trimOut[j], false) : 0f;

                    Vector3 arcA = EvalBezier(P0, P1, P2, P3, tB);        // where we left this segment
                    Vector3 arcB = EvalBezier(Q0, Q1, Q2, Q3, tNext);     // where the next one resumes
                    Vector3 ctrl = _cfAnchorW[j];                          // the corner itself
                    // Sample the arc finely.  Dense sampling is only harmful at a TIGHT radius, where each
                    // step turns a lot and the wide quads splay; with the radius floor below (several ribbon
                    // widths) each step turns only a few degrees, so the quads nest cleanly and the extra
                    // density is what keeps the curve crisp rather than faceted.
                    //
                    // TRIED AND REVERTED: spacing the samples at ~1 ribbon width instead, so consecutive
                    // quads butt rather than overlap and the radius floor could be dropped.  It does stop the
                    // additive stacking, but it also drops a corner to 3-4 samples, and at Line Width 0.1 the
                    // curve reads as a visible polygon with a lumpy glow.  Smoothness costs more than the
                    // slider range is worth: sampling stays dense and the floor stays the constraint.
                    float arcLen  = Vector3.Distance(arcA, ctrl) + Vector3.Distance(ctrl, arcB);
                    float minStep = Mathf.Max(1e-4f, 0.25f * Mathf.Abs(lineWidth));
                    int arcSteps  = Mathf.Clamp(Mathf.RoundToInt(arcLen / minStep), 4, 24);
                    for (int s = 1; s <= arcSteps; s++)
                    {
                        float t = s / (float)arcSteps, u = 1f - t;
                        Vector3 w = u * u * arcA + 2f * u * t * ctrl + t * t * arcB;
                        _polylineCache.Add(transform.InverseTransformPoint(w));
                    }
                }
            }
            return _polylineCache.Count >= 2;
        }

        /// <summary>
        /// Removes consecutive points closer together than <paramref name="minDist"/>, always keeping the
        /// first and last.  Guards the LineRenderer against zero-length segments (see the call site).
        /// </summary>
        private static void RemoveNearDuplicates(List<Vector3> pts, float minDist)
        {
            if (pts.Count < 3 || minDist <= 0f) return;
            float minSq = minDist * minDist;
            int w = 1;
            for (int r = 1; r < pts.Count; r++)
            {
                bool last = (r == pts.Count - 1);
                if ((pts[r] - pts[w - 1]).sqrMagnitude < minSq)
                {
                    // The LAST point must keep its exact position (it closes the shape), but appending it
                    // next to a point it nearly coincides with leaves one degenerate segment at the seam —
                    // measured at 0.000078 against a 0.01 width. Overwrite the too-close neighbour instead:
                    // the endpoint is preserved exactly and the stub is gone.
                    if (!last) continue;
                    pts[w - 1] = pts[r];
                    continue;
                }
                pts[w++] = pts[r];
            }
            if (w < pts.Count) pts.RemoveRange(w, pts.Count - w);
        }

        private static Vector3 EvalBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        /// <summary>
        /// Curve parameter at a given ARC LENGTH from one end of a cubic (fromEnd=false measures from p0,
        /// true from p3).  Walks the curve in fine steps — exact enough for fillet trimming and independent
        /// of the polyline's own sampling density.
        /// </summary>
        private static float BezierTAtArcLength(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                                                float target, bool fromEnd)
        {
            const int steps = 64;
            Vector3 prev = EvalBezier(p0, p1, p2, p3, fromEnd ? 1f : 0f);
            float acc = 0f;
            for (int s = 1; s <= steps; s++)
            {
                float t = fromEnd ? 1f - s / (float)steps : s / (float)steps;
                Vector3 cur = EvalBezier(p0, p1, p2, p3, t);
                float d = Vector3.Distance(prev, cur);
                if (acc + d >= target && d > 1e-8f)
                    return Mathf.Clamp01(Mathf.Lerp(fromEnd ? 1f - (s - 1) / (float)steps : (s - 1) / (float)steps,
                                                    t, (target - acc) / d));
                acc += d; prev = cur;
            }
            return fromEnd ? 0f : 1f;
        }

        // Editor accessor: the surface tangent frame at an anchor (world anchor + the two in-surface basis
        // vectors, pre-scaled so one LOCAL tangent unit = one basis-vector length).  Valid after a conforming
        // ShapeForward rebuild — lets the tangent handle sit on and drag ALONG the surface.
        /// <summary>
        /// Authored LOCAL position for a point inserted at parameter <paramref name="t"/> on segment
        /// <paramref name="seg"/> of the conformed curve.
        ///
        /// The editor's frames expose the LIFTED anchor (`_cfAnchorLiftW`) so handles and highlights land on
        /// the drawn line, but the runtime curve is built from the UNLIFTED, on-surface anchor
        /// (`_cfAnchorW`).  Handle values are offsets, so the lift cancels in them — but an inserted anchor's
        /// POSITION is absolute.  Splitting on the lifted curve therefore produced a point floating one lift
        /// above the surface, which the next rebuild snapped back down: the curve moved, and the insert was
        /// not the no-op it was supposed to be.
        ///
        /// Evaluating on the unlifted curve and pre-snapping to the surface here makes the rebuild's own snap
        /// idempotent, so the rendered line is unchanged.  Kept in the component because only it knows the
        /// lift and the surface.
        /// </summary>
        public bool TryConformInsertPosition(int seg, float t, out Vector3 localPos,
                                             out float liftDelta, out float snapDist)
        {
            return TryConformInsertSplit(seg, t, out localPos, out _, out _, out _, out _,
                                         out liftDelta, out snapDist);
        }

        /// <summary>
        /// The full de Casteljau split of the RUNTIME curve: the new anchor's local position plus every
        /// affected handle as a WORLD offset.
        ///
        /// The editor used to derive the handles from the curve IT can see, which is built from the LIFTED
        /// anchors, while the anchor position came from the unlifted curve.  The lift is applied per-anchor
        /// along each anchor's own normal, so the two curves do NOT differ by a constant offset — mixing them
        /// left the neighbouring handles subtly wrong, which is why adding a point still nudged the shape
        /// after the position itself was correct.  Doing the whole split here, on the unlifted curve, removes
        /// the mixing: insert becomes an exact no-op on what actually renders.
        /// </summary>
        public bool TryConformInsertSplit(int seg, float t, out Vector3 localPos,
                                          out Vector3 prevOutW, out Vector3 nextInW,
                                          out Vector3 addedInW, out Vector3 addedOutW,
                                          out float liftDelta, out float snapDist)
        {
            localPos = default; liftDelta = 0f; snapDist = 0f;
            prevOutW = nextInW = addedInW = addedOutW = default;
            float creaseA = 0f, creaseB = 0f, creaseAB = 0f;
            if (shape == null || _cfAnchorW == null) return false;
            int pc = shape.PointCount;
            if (pc < 2 || _cfFrameCount != pc || seg < 0 || seg >= pc) return false;
            int j = (seg + 1) % pc;

            var pa = shape.GetPoint(seg);
            var pb = shape.GetPoint(j);
            // Control points of the curve the RUNTIME builds (unlifted anchors, same handle offsets).
            Vector3 P0 = _cfAnchorW[seg];
            Vector3 P3 = _cfAnchorW[j];
            Vector3 P1 = P0 + pa.outTangent.x * _cfT1[seg] + pa.outTangent.y * _cfT2[seg];
            Vector3 P2 = P3 + pb.inTangent.x  * _cfT1[j]   + pb.inTangent.y  * _cfT2[j];

            Vector3 Q0 = Vector3.Lerp(P0, P1, t), Q1 = Vector3.Lerp(P1, P2, t), Q2 = Vector3.Lerp(P2, P3, t);
            Vector3 R0 = Vector3.Lerp(Q0, Q1, t), R1 = Vector3.Lerp(Q1, Q2, t);
            Vector3 S  = Vector3.Lerp(R0, R1, t);

            // Every handle the split touches, as a world offset from its own anchor.  Offsets are differences
            // of points on the SAME curve, so they carry no lift and stay valid whatever frame they land in.
            prevOutW  = Q0 - P0;
            nextInW   = Q2 - P3;
            addedInW  = R0 - S;
            addedOutW = R1 - S;

            // Handle lengths as a FRACTION of the chord.  A de Casteljau split cannot invent length — the
            // pieces are scaled copies of the original — so a smooth curve lands near 1/3.  Well above that
            // means the ORIGINAL segment's handles were already long, and the curve bows off the surface
            // between anchors; the drape then drags each sample back independently, which reads as jitter.
            float segLen = Vector3.Distance(P0, P3);
            float invSeg = segLen > 1e-6f ? 1f / segLen : 0f;
            float hIn = Vector3.Distance(R0, S) * invSeg, hOut = Vector3.Distance(R1, S) * invSeg;
            float hPrev = Vector3.Distance(Q0, P0) * invSeg, hNext = Vector3.Distance(Q2, P3) * invSeg;
            // How far the ORIGINAL segment's curve strays from its own chord — the bow that the drape fights.
            float bow = 0f;
            for (int k = 1; k < 8; k++)
            {
                float bt = k / 8f, bu = 1f - bt;
                Vector3 B = bu*bu*bu*P0 + 3f*bu*bu*bt*P1 + 3f*bu*bt*bt*P2 + bt*bt*bt*P3;
                Vector3 chord = Vector3.Lerp(P0, P3, bt);
                bow = Mathf.Max(bow, Vector3.Distance(B, chord));
            }

            // Same point on the LIFTED curve the editor split against — reported for diagnosis only.
            Vector3 L0 = _cfAnchorLiftW[seg], L3 = _cfAnchorLiftW[j];
            Vector3 M1 = L0 + (P1 - P0), M2 = L3 + (P2 - P3);
            Vector3 N0 = Vector3.Lerp(L0, M1, t), N1 = Vector3.Lerp(M1, M2, t), N2 = Vector3.Lerp(M2, L3, t);
            Vector3 SL = Vector3.Lerp(Vector3.Lerp(N0, N1, t), Vector3.Lerp(N1, N2, t), t);
            liftDelta = Vector3.Distance(SL, S);

            EnsureConformColliders();
            Vector3 placed = S;
            if (_conformColliders != null && _conformColliders.Length > 0)
            {
                Physics.SyncTransforms();
                float probe = 1.5f * ConformTargetExtent();
                if (probe < 1e-4f) probe = lineConformRayUp + lineConformRayDown;
                if (NearestSurface(S, probe, out Vector3 surf, out Vector3 nS, out _))
                {
                    snapDist = Vector3.Distance(S, surf); placed = surf;
                    // A frame's normal is recoverable from its basis (T2 = N x T1, so N = T1 x T2).  If the
                    // new anchor's normal differs sharply from its neighbours', the insert landed on or across
                    // a CREASE — the one place the surface normal is discontinuous, so the anchor's tangent
                    // plane tilts away from both neighbours and the drape has two faces to choose between.
                    Vector3 nA = Vector3.Cross(_cfT1[seg], _cfT2[seg]).normalized;
                    Vector3 nB = Vector3.Cross(_cfT1[j],   _cfT2[j]).normalized;
                    creaseA = Vector3.Angle(nS, nA);
                    creaseB = Vector3.Angle(nS, nB);
                    creaseAB = Vector3.Angle(nA, nB);
                }
            }

            localPos = transform.InverseTransformPoint(placed);
            if (conformDebugLog && !EditorDragPreview)
                Debug.Log($"[VSConform] insert seg={seg} t={t:F3} liftDelta={liftDelta:F4} snapDist={snapDist:F4} " +
                          $"creaseA={creaseA:F1}deg creaseB={creaseB:F1}deg anchorAB={creaseAB:F1}deg | " +
                          $"segLen={segLen:F3} bow={bow:F4} handles(xChord) prevOut={hPrev:F2} newIn={hIn:F2} " +
                          $"newOut={hOut:F2} nextIn={hNext:F2}", this);
            return true;
        }

        public bool TryGetConformTangentFrame(int anchorIndex, out Vector3 anchorW, out Vector3 t1, out Vector3 t2)
        {
            anchorW = default; t1 = default; t2 = default;
            if (_cfAnchorW == null || anchorIndex < 0 || anchorIndex >= _cfFrameCount) return false;
            // Frames are per-anchor and indices SHIFT when a point is inserted/removed.  Until the next
            // rebuild refreshes them they describe the OLD anchors, which drew the curve/handles at stale
            // positions right after an add ("ghost" that only cleared once you moved something).  Refuse to
            // serve a stale set — callers fall back to the flat path for that single frame.
            if (shape == null || _cfFrameCount != shape.PointCount) return false;
            // LIFTED anchor: editor-facing, so handles/highlights land on the drawn line (see the builder).
            anchorW = _cfAnchorLiftW[anchorIndex]; t1 = _cfT1[anchorIndex]; t2 = _cfT2[anchorIndex];
            return true;
        }

        // Raycasts every point of the finalised polyline straight DOWN onto the floor
        // collider and pulls it to the surface (+ a small lift), so the line hugs uneven
        // terrain.  Rebuild-only (no per-frame cost).  Needs a collider on the floor.
        private void DrapeLineOntoGround()
        {
            int n = _polylineCache.Count;
            if (n == 0) return;
            // Flush transform changes to the physics engine so the raycasts hit the CURRENT
            // collider poses — needed in play mode too when the conform target moves (a moving
            // platform / animated terrain), where autoSyncTransforms is off by default.
            Physics.SyncTransforms();

            if (conformDirection == ConformDir.ShapeForward)
            {
                // Drape onto a prop/model, KEEPING EVERY POINT ON THE SURFACE:
                //   1. Directional projection along the shape's facing axis (the decal look on the face
                //      the shape points at).
                //   2. A point whose forward ray falls PAST the model's silhouette has no surface along
                //      that axis — instead of floating at the flat authored depth, it snaps to the nearest
                //      surface by casting toward the target's centre (radial), landing it on the visible
                //      rim.  So nothing ever leaves the object.
                //   3. Only if BOTH miss (the point is beyond the model entirely) does it fall back to
                //      interpolating between its resolved neighbours — a graceful bridge, never a snap
                //      back to the flat plane.
                EnsureConformColliders();
                Vector3 center = ConformTargetCenter();
                float   rayLen = lineConformRayUp + lineConformRayDown;
                // Radial wrap assumes a ROUNDED target.  A straight chord between two opposite-side anchors
                // dives deep through the middle, and every dense sample in that deep band has an unreliable
                // outward direction (tiny position change → big direction change) — that whole band is what
                // combs.  So skip any sample that dives well inside the blob (below ~0.6·radius from centre)
                // and arc the gap across the surface below.  Disabled (threshold 0) on a FLAT/thin target
                // (wall, plane), where "near centre" is a perfectly valid surface spot.
                float wrapMinRadial; float outerR; float deepSkip; bool allConvex = true;
                {
                    bool hb = false; Bounds bb = default;
                    for (int ci = 0; ci < _conformColliders.Length; ci++)
                    {
                        var cc = _conformColliders[ci]; if (cc == null) continue;
                        if (!hb) { bb = cc.bounds; hb = true; } else bb.Encapsulate(cc.bounds);
                        if (cc is MeshCollider mc2 && !mc2.convex) allConvex = false;   // only a concave mesh needs the nearest-surface path
                    }
                    Vector3 ex = bb.extents;
                    float mn = Mathf.Min(ex.x, Mathf.Min(ex.y, ex.z));
                    float mx = Mathf.Max(ex.x, Mathf.Max(ex.y, ex.z));
                    bool blob = hb && mx > 1e-4f && mn > 0.25f * mx;   // roughly rounded, not thin/flat
                    outerR = hb ? ex.magnitude : rayLen;               // a distance guaranteed OUTSIDE the target
                    // Convex path skips only the tiny centroid degeneracy; concave path skips deep-interior
                    // samples (nearest surface far away → near a crossing's medial axis) — both are bridged.
                    wrapMinRadial = blob ? 0.12f * ex.magnitude : 0f;
                    deepSkip      = 0.4f * outerR;
                }
                // Decide the drape tier ONCE for the whole shape, not per sample.  If ANY sample carries real
                // depth the shape has been placed in 3D, so EVERY sample uses the wrap (radial) tier — even
                // the ones that pass through z≈0 where a segment crosses from one side to the other.  Deciding
                // per-sample flipped those z≈0 samples to the flat directional projection (near hemisphere)
                // while their neighbours conformed radially — that jump is what combed the line mid-crossing.
                // A fully-flat shape (no depth anywhere) keeps the planar directional drape unchanged.
                bool shapeWraps = false;
                for (int i = 0; i < n; i++)
                    if (Mathf.Abs(_polylineCache[i].z) > k_ConformDepthEps) { shapeWraps = true; break; }
                _shapeConformWraps = shapeWraps;
                _drapeResolved.Clear();
                _drapeHitW.Clear();
                _drapeNrmW.Clear();
                bool any = false;
                // Carried so the concave nearest-surface pick stays on the SAME surface as the previous
                // sample where two surfaces are nearly equidistant (see NearestSurface's continuity bias).
                bool prevHitValid = false; Vector3 prevHitW = default;
                for (int i = 0; i < n; i++)
                {
                    Vector3 lp = _polylineCache[i];
                    Vector3 resolved = default; bool ok = false;
                    Vector3 hitW = default, nrmW = Vector3.zero;   // recorded for the lift-smoothing pass below

                    if (shapeWraps)
                    {
                        // WRAP TIER: conform RADIALLY through the point's OWN 3D position (cast from the point
                        // toward the target centre).  It lands on whatever side of the object it sits on, so
                        // a point dragged past the silhouette stays on the far hemisphere instead of being
                        // clamped back to the shape plane.  Radial is self-consistent (an on-surface point
                        // maps to itself), so authored depth can't scatter the drape the way a directional
                        // origin would — that's why this is safe to relax the planar rule for.
                        Vector3 w3 = transform.TransformPoint(lp);
                        if (allConvex)
                        {
                            // CONVEX target (sphere/box/capsule/convex mesh): one cheap cast from OUTSIDE the
                            // object inward along the sample's radial-from-centroid — first hit is the sample's
                            // OWN side (convex ⇒ star-convex from the centroid).  Skip only the tiny centroid
                            // degeneracy where the radial direction is undefined; the bridge arcs it across.
                            Vector3 radialW = w3 - center;
                            float   radLen  = radialW.magnitude;
                            if (radLen > wrapMinRadial)
                            {
                                Vector3 outward = radialW / radLen;
                                float   startD  = Mathf.Max(outerR, radLen) + 0.02f;   // guaranteed outside the target
                                if (RadialSurfaceCast(center + outward * startD, -outward, startD + outerR + 0.02f,
                                                      out Vector3 wh, out Vector3 wn))
                                {
                                    resolved = transform.InverseTransformPoint(wh + ConformLiftVector(wn)); ok = true;
                                    hitW = wh; nrmW = wn.sqrMagnitude > 1e-8f ? wn.normalized : outward;
                                }
                            }
                        }
                        else
                        {
                            // CONCAVE mesh: radial-from-centroid could shoot through a cavity, so use the true
                            // NEAREST surface point.  Deep-interior samples (nearest surface far) are skipped
                            // and bridged.
                            if (NearestSurface(w3, 1.5f * outerR, out Vector3 wh, out Vector3 wn, out float wd,
                                               prevHitValid, prevHitW) && wd <= deepSkip)
                            {
                                // The normal is ALREADY outward — mesh vertex normals point out, and the probe
                                // path casts from outside so it hits front faces.  Do NOT re-orient it toward
                                // the sample: a sample INSIDE the model (a bezier chord routinely cuts through
                                // a corner) would flip the normal inward and the lift would drive the point
                                // deeper in, which is what left whole runs of the line buried and invisible.
                                if (wn.sqrMagnitude > 1e-8f) wn = wn.normalized;
                                resolved = transform.InverseTransformPoint(wh + ConformLiftVector(wn)); ok = true;
                                hitW = wh; nrmW = wn;
                            }
                        }
                    }
                    else
                    {
                        // PLANAR TIER (unchanged): project from the flat shape plane (z = 0) along the shape's
                        // facing axis (decal on the near face); a point past the silhouette falls back to a
                        // radial cast toward the centre so it lands on the visible rim.
                        Vector3 flp = lp; flp.z = 0f;
                        Vector3 w = transform.TransformPoint(flp);
                        if (TryConformPoint(w, out Vector3 s))
                        { resolved = transform.InverseTransformPoint(s); ok = true; }
                        else if ((center - w).sqrMagnitude > 1e-6f &&
                                 ConformCast(w, (center - w).normalized, rayLen, out Vector3 rh, out Vector3 rn))
                        { resolved = transform.InverseTransformPoint(rh + ConformLiftVector(rn)); ok = true; }
                    }

                    if (ok) { _polylineCache[i] = resolved; _drapeResolved.Add(resolved); any = true; }
                    else _drapeResolved.Add(new Vector3(float.NaN, 0f, 0f));
                    _drapeHitW.Add(hitW); _drapeNrmW.Add(nrmW);
                    if (nrmW.sqrMagnitude > 1e-12f) { prevHitW = hitW; prevHitValid = true; }
                }
                if (!any) return;   // nothing hit at all → whole line stays raw

                // SMOOTH THE LIFT DIRECTION.  Every sample was lifted along its OWN surface normal, so where
                // the target has a sharp edge (a box's top face meeting a side face) the direction flips ~90
                // degrees between neighbouring samples and the line takes a visible STEP — the "chopped"
                // corner.  Averaging each normal with its neighbours turns that step into a smooth bevel.
                // The contact point (the surface hit) is untouched, so the line still hugs the surface; only
                // the direction it is raised in is blended.  No-op when Surface Lift is 0.
                float liftMag = ConformLiftMagnitude();
                if (liftMag > 1e-6f)
                {
                    for (int pass = 0; pass < 4; pass++)
                        for (int i = 0; i < n; i++)
                        {
                            if (_drapeNrmW[i].sqrMagnitude < 1e-12f) continue;
                            Vector3 acc = _drapeNrmW[i];
                            if (i > 0     && _drapeNrmW[i - 1].sqrMagnitude > 1e-12f) acc += _drapeNrmW[i - 1];
                            if (i < n - 1 && _drapeNrmW[i + 1].sqrMagnitude > 1e-12f) acc += _drapeNrmW[i + 1];
                            if (acc.sqrMagnitude > 1e-12f) _drapeNrmW[i] = acc.normalized;
                        }
                    for (int i = 0; i < n; i++)
                    {
                        if (_drapeNrmW[i].sqrMagnitude < 1e-12f) continue;
                        Vector3 p = transform.InverseTransformPoint(_drapeHitW[i] + _drapeNrmW[i] * liftMag);
                        _polylineCache[i] = p;
                        _drapeResolved[i] = p;
                    }
                }

                // Bridge each unresolved run (the deep-interior band skipped above) with a GREAT-CIRCLE ARC
                // around the target centre, so the line hugs the surface across the silhouette instead of
                // spiking or cutting a chord.  The arc's ends are the resolved on-surface neighbours, which
                // are well clear of the centre (stable directions), so the arc is smooth.  ONLY when those
                // ends are near-antipodal — where a great circle is ambiguous and slerp combs — fall back to
                // a straight chord (the opaque model occludes it): clean, never a comb.
                Vector3 centerLocal = transform.InverseTransformPoint(center);
                int idx = 0;
                while (idx < n)
                {
                    if (!float.IsNaN(_drapeResolved[idx].x)) { idx++; continue; }
                    int runStart = idx;
                    while (idx < n && float.IsNaN(_drapeResolved[idx].x)) idx++;
                    int runEnd   = idx;                       // exclusive
                    int prevGood = runStart - 1;
                    int nextGood = runEnd < n ? runEnd : -1;
                    Vector3 pPrev = prevGood >= 0 ? _drapeResolved[prevGood] : _drapeResolved[nextGood];
                    Vector3 pNext = nextGood >= 0 ? _drapeResolved[nextGood] : _drapeResolved[prevGood];
                    Vector3 aRel = pPrev - centerLocal;
                    Vector3 bRel = pNext - centerLocal;
                    bool arc = aRel.sqrMagnitude > 1e-6f && bRel.sqrMagnitude > 1e-6f
                               && Vector3.Dot(aRel.normalized, bRel.normalized) > -0.9f;   // not near-antipodal
                    int span = runEnd - runStart + 1;
                    for (int i = runStart; i < runEnd; i++)
                    {
                        float t = (i - runStart + 1) / (float)span;
                        _polylineCache[i] = arc
                            ? centerLocal + Vector3.Slerp(aRel, bRel, t)   // surface arc across the crossing
                            : Vector3.Lerp(pPrev, pNext, t);               // antipodal → straight (occluded)
                    }
                }

                // DESPIKE.  Where two surfaces are nearly equidistant (the lip of a recessed panel, a sharp
                // model edge) a single sample can still resolve to the other face despite the continuity
                // bias, which reads as a small zig-zag / chopped bit even though every point is Smooth.
                // Replace samples that jut away from BOTH neighbours.  Samples near an AUTHORED anchor are
                // protected, so intentional sharp corners are never smoothed away by this.
                if (n >= 5)
                {
                    s_protectIdx.Clear();
                    if (_cfAnchorW != null && _cfFrameCount > 0)
                    {
                        for (int ai = 0; ai < _cfFrameCount; ai++)
                        {
                            Vector3 aL = transform.InverseTransformPoint(_cfAnchorW[ai]);
                            int best = -1; float bd = float.MaxValue;
                            for (int k = 0; k < n; k++)
                            {
                                float d2 = (_polylineCache[k] - aL).sqrMagnitude;
                                if (d2 < bd) { bd = d2; best = k; }
                            }
                            if (best >= 0)
                                for (int k = best - 2; k <= best + 2; k++)
                                    if (k >= 0 && k < n) s_protectIdx.Add(k);
                        }
                    }
                    for (int pass = 0; pass < 2; pass++)
                        for (int i = 1; i < n - 1; i++)
                        {
                            if (s_protectIdx.Contains(i)) continue;
                            Vector3 mid = (_polylineCache[i - 1] + _polylineCache[i + 1]) * 0.5f;
                            float dev = Vector3.Distance(_polylineCache[i], mid);
                            float sp  = (Vector3.Distance(_polylineCache[i], _polylineCache[i - 1]) +
                                         Vector3.Distance(_polylineCache[i + 1], _polylineCache[i])) * 0.5f;
                            if (sp > 1e-6f && dev > 0.6f * sp) _polylineCache[i] = mid;
                        }

                    // NOTE: no blanket smoothing pass here, deliberately.  Relaxing samples toward their
                    // neighbours pulls them toward the CHORD, which on a convex surface is INTO the model —
                    // past Surface Lift the line sinks and the model occludes it.  "Re-seating" afterwards
                    // using each sample's stored surface hit does NOT rescue it either: smoothing has already
                    // moved the sample, so that stored hit is stale and the correction is unbounded (samples
                    // got flung far away).  Fine surface wobble is better solved with a simplified proxy
                    // collider than by displacing the draped line.
                }
                return;
            }

            // Ground: every sample projected straight down, first hit; a miss stays raw (a line over
            // empty space is a valid state — no warning, unchanged classic behaviour).
            int groundMiss = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 world = transform.TransformPoint(_polylineCache[i]);
                if (TryConformPoint(world, out Vector3 surface))
                    _polylineCache[i] = transform.InverseTransformPoint(surface);
                else groundMiss++;
            }
            // A miss leaves that sample at its authored height, so a partly-draped line looks like the drape
            // "half worked".  The usual causes are Ray Up/Ray Down too short for the drop, or no Conform
            // Target assigned at all — neither of which is visible from the result.
            if (conformDebugLog && groundMiss > 0)
                Debug.Log($"[VSConform] ground drape: {groundMiss}/{n} samples found no surface " +
                          $"(rayUp={lineConformRayUp}, rayDown={lineConformRayDown}, " +
                          $"target={(lineConformTarget != null ? lineConformTarget.name : "<none>")})", this);
        }

        /// <summary>
        /// Called by Unity's Animation system every frame it writes animated property
        /// values to this component.  Without this, animating dashLength / dashGap /
        /// dashDensity (or any other serialised field) would silently update the backing
        /// field but never trigger a visual refresh, because the Animation system bypasses
        /// C# property setters entirely.
        ///
        /// Rebuild() is cheap when only dash parameters changed — EnsureMaterial() detects
        /// the new values and updates the three shader floats without touching the geometry.
        /// </summary>
        private void OnDidApplyAnimationProperties() => Rebuild();

        // ── Sharp corner chamfer ────────────────────────────────────────────
        /// <summary>
        /// Replaces every corner whose turn exceeds 90° with two short chamfer points,
        /// so the LineRenderer's miter spike never exceeds lineWidth/2.
        ///
        /// The miter spike appears at ALL sharp turns — both convex (outer tips) and
        /// concave (inner valleys, e.g. the star shape).  numCornerVertices rounds
        /// convex joins, but has no effect on concave ones; this method handles both.
        ///
        /// Winding direction is deliberately ignored: a winding-based concavity test
        /// can misclassify corners when the polyline is CW-wound (which PolylineGenerator
        /// produces for some shapes), causing star inner valleys to be skipped entirely.
        /// Chamfering convex tips is visually harmless since numCornerVertices=8 still
        /// rounds the resulting shorter segments.
        /// </summary>
        // A Unity LineRenderer bakes a mesh with roughly 2·N·(1 + numCornerVertices) vertices.  A single
        // very dense sub-path (e.g. a full outer ring flattens to ~5000 points) at the default 8 corner
        // verts produces ~90k vertices — past the 65535 16-bit index limit, so the WHOLE line silently
        // fails to render (this is why a compound SVG's big outer ring vanished while the small inner
        // sub-paths drew fine).  Lower the corner rounding for dense lines so the mesh stays under budget;
        // a line that dense is already visually smooth, so dropping corner verts is imperceptible.
        private static bool s_warnedCornerCap;
        private static int SafeCornerVerts(int pointCount)
        {
            if (pointCount < 2) return 0;
            int maxC = Mathf.FloorToInt(30000f / pointCount) - 1;   // keep ~2·N·(1+C) under 60000
            if (maxC < 0 && !s_warnedCornerCap)
            {
                s_warnedCornerCap = true;
                Debug.LogWarning($"[Dudy Vector] A line sub-path has {pointCount} points — near the LineRenderer " +
                                 "65535-vertex limit even with flat corners. Lower CurveResolution or split the path.");
            }
            return Mathf.Clamp(maxC, 0, 8);
        }


        // Arc points that replace a sharp corner when roundCorners is on (a small quadratic-bezier fillet).


        // Copies one extra sub-path's slice [offset, offset+n) into the reusable scratch list and
        // chamfers it with the same half-width as the main contour, so all 154 sub-paths of a
        // grouped compound-path layer share identical sharp-tip handling.
        private void ChamferExtraSlice(int offset, int n)
        {
            _svgExtraScratch.Clear();
            for (int j = 0; j < n; j++)
                _svgExtraScratch.Add(_svgExtraFlat[offset + j]);
            // Extras follow the same rule — no width-driven chamfer (see the main polyline above).
            //
            // They DO get the minimum-spacing pass the main ribbon gets, and for the same measured reason:
            // points closer together than the line is wide make the LineRenderer's quads overlap and the
            // ribbon's inner edge invert, so spans visually cancel ("adding a point makes segments
            // disappear"). Until now only the main contour was protected, so the same edit on a hole
            // contour — which only became editable recently — could tear it. Shape-neutral: it drops
            // points no further apart than the stroke is thick, which the ribbon cannot resolve anyway,
            // and _svgExtraFlat itself is untouched, so the fill, the tube and the editor still read the
            // contour as authored.
            RemoveNearDuplicates(_svgExtraScratch, Mathf.Max(1e-5f, Mathf.Abs(lineWidth)));
        }

        // ── Transverse wave ──────────────────────────────────────────────────
        // Scratch for the ribbon's own bevelled copy — never the shape.
        private readonly List<Vector3> _ribbonPts = new List<Vector3>(256);

        /// <summary>
        /// Bevel sharp corners for the FLAT RIBBON ONLY, into a separate buffer.
        ///
        /// RULE (unchanged): Line Width must never edit the shape. This does not — `_polylineCache` stays
        /// exactly as authored, and the fill, the 3D tube, the editor's curve and all hit-testing keep reading
        /// it. Only the vertices handed to the LineRenderer are bevelled.
        ///
        /// It has to exist because Unity's LineRenderer builds a mitered ribbon: at a tight corner, or where a
        /// newly inserted point makes a very short segment, the inner edge crosses itself and the ribbon tears
        /// — the "lines disappear" after adding a point. That is a property of the RENDERER, not of the shape,
        /// so the correction belongs on the renderer's input and nowhere else.
        ///
        /// The corner is replaced by a small ARC whose radius is half the LINE's width — so it can never
        /// round the ribbon by more than the ribbon is thick, i.e. it cannot change the shape's silhouette.
        /// </summary>
        private static void BevelForRibbon(List<Vector3> src, List<Vector3> dst, float halfW)
        {
            dst.Clear();
            int n = src.Count;
            if (n < 3 || halfW < 0.0001f) { dst.AddRange(src); return; }

            dst.Add(src[0]);
            for (int i = 1; i < n - 1; i++)
            {
                Vector3 dIn = src[i] - src[i - 1], dOut = src[i + 1] - src[i];
                float lIn = dIn.magnitude, lOut = dOut.magnitude;
                if (lIn < 1e-5f || lOut < 1e-5f) continue;         // duplicate point: drop it
                dIn /= lIn; dOut /= lOut;

                float dot = Vector3.Dot(dIn, dOut);
                if (dot >= 0.17f) { dst.Add(src[i]); continue; }   // not sharp enough to fold

                // KEEP THE CORNER SHARP WHENEVER UNITY'S MITER ACTUALLY FITS.
                //
                // This is the gate that was missing, and its absence is what chamfered a clean SVG
                // letterform: EVERY corner past ~80 degrees was arced, including the long-segment right
                // angles of an "L". Measured on a right angle the cut is exactly one line width across
                // (chord = inset * |dIn + dOut| = (halfW / sin45) * sqrt2 = 2 * halfW), so at any width the
                // bevel is as long as the stroke is thick — always visible, never wanted.
                //
                // A LineRenderer only tears when the join needs more room along the neighbouring segments
                // than they have. That length is the MITER, halfW / cos(halfTurn) — note cos, not the sin
                // used for the inset below: the inset measures across the corner, the miter measures along
                // the edges. It stays small at a right angle and blows up only as the path doubles back,
                // which is exactly the case the arc was added for, so that protection is untouched.
                float cosHalf = Mathf.Sqrt(Mathf.Max(0f, 0.5f * (1f + dot)));   // 1 = straight, 0 = doubles back
                float miter   = cosHalf > 1e-4f ? halfW / cosHalf : float.MaxValue;
                if (miter <= 0.45f * Mathf.Min(lIn, lOut)) { dst.Add(src[i]); continue; }

                float sinHalf = Mathf.Sqrt(0.5f * (1f - dot));
                if (sinHalf < 1e-4f) { dst.Add(src[i]); continue; }
                float inset = Mathf.Min(halfW / sinHalf, lIn * 0.45f, lOut * 0.45f);

                Vector3 entry = src[i] - dIn * inset;
                Vector3 exit  = src[i] + dOut * inset;

                // AN ARC, not a two-point bevel.
                //
                // A bevel is not enough where the path doubles back: dot approaches -1, so the inset is only
                // halfW, and the two bevel corners are each still sharp enough for Unity to throw a miter
                // spike — the long shards. Replacing the vertex with a real arc leaves NO sharp corner for the
                // ribbon to miter, which is what the original code was actually achieving.
                //
                // This is invisible by construction: the arc's radius is half the line's own width, so it can
                // never round the ribbon by more than the ribbon is thick. And it is the RIBBON only — the
                // shape, the tube, the fill and the editor all still read the sharp _polylineCache.
                dst.Add(entry);
                const int arcSegs = 4;
                for (int a = 1; a < arcSegs; a++)
                {
                    float t = a / (float)arcSegs, u = 1f - t;
                    dst.Add(u * u * entry + 2f * u * t * src[i] + t * t * exit);
                }
                dst.Add(exit);
            }
            dst.Add(src[n - 1]);

            // DROP NEAR-ZERO SEGMENTS. This is the fix for "adding a point makes segments disappear".
            //
            // A LineRenderer builds each quad perpendicular to its segment, so a segment of ~1e-5 has no
            // usable direction: the quad splays or collapses and the ribbon tears. Measured — a 6-anchor L
            // rendered correctly with a minimum segment of 0.00258, and broke the instant an added point
            // brought that to 0.00001. Point COUNTS were identical the whole time (anchors -> polyline ->
            // ribbon all consistent), which is why every earlier attempt aimed at "losing geometry" missed.
            //
            // Where the tiny segments come from: sampling is a FIXED COUNT per segment, so an added anchor
            // turns two straight segments into curved ones and 32 samples across a short segment — or a split
            // with very short handles — puts two samples on the same spot.
            //
            // RemoveNearDuplicates already existed for precisely this ("guards the LineRenderer against
            // zero-length segments"), but its only call site is inside `if (lineConform && !trajectory)`, so
            // it protected DRAPED lines and never flat ones. Doing it here covers both paths, and leaves
            // _polylineCache untouched — the fill, the tube and the editor keep the outline as authored.
            // MINIMUM SPACING = THE LINE'S OWN WIDTH.
            //
            // Measured, not guessed. A LineRenderer builds one quad per segment, each as wide as the line; if
            // consecutive points are closer together than that width, the quads overlap and the ribbon's inner
            // edge inverts, so spans visually cancel. The trace caught it exactly:
            //
            //     anchors  7  max segment 0.15973  -> renders
            //     anchors 12  max segment 0.00417  -> every segment shorter than the 0.01 width, torn
            //
            // Nothing was degenerate (min 0.00093, nonFinite 0) and no points were ever lost — the ribbon had
            // simply become denser than it is wide. Adding a point converts straight segments into curved
            // ones, and fixed-COUNT sampling (32 per segment regardless of length) packs them ~0.004 apart.
            //
            // The previous threshold here was halfW*0.2 = 0.001, below the 0.004 that breaks it, so it did
            // nothing. halfW*2 IS the line width — the exact point at which quads butt instead of overlap.
            //
            // Cost: a curve cannot be sampled finer than the ribbon is wide. That is geometry, not a
            // compromise — the extra points were never visible, they only tore the ribbon.
            RemoveNearDuplicates(dst, Mathf.Max(1e-5f, halfW * 2f));
        }

        // (The old width-driven chamfer that rewrote _polylineCache itself was removed — see the note in
        // Rebuild. This replaces it at the only place it was ever needed.)
        //
        // RULE: Line Width sets width and must never edit the shape. The inset was
        // min(halfWidth/sin(halfAngle), 45% of each neighbouring segment), so at large widths it hit
        // the 45% clamp and cut every corner by nearly half a segment. Deleted rather than left
        // unused: it is exactly the kind of helper that gets called again by a later 'fix'.
        // It existed to hide Unity's LineRenderer spike/fold at very sharp bends; that artifact can
        // return on such shapes, and Corner Rounding is the explicit lever for it.

        /// <summary>
        /// Applies the transverse wave equation to the polyline.
        ///   y(x,t) = A · sin( 2π/λ · (x − v·t) + φ )
        /// x is the normalised arc-length (0–1) so the wave pattern is anchored to
        /// the shape — morphing the shape does not shift the wave phase.
        /// Displacement is always perpendicular to the local path direction.
        ///
        /// Seamless closure for closed shapes is handled in Rebuild() by copying the
        /// displaced first vertex back into the closing vertex slot — no wave-formula
        /// correction needed and no distortion of the traveling wave shape.
        /// </summary>
        /// <summary>
        /// Splits any segment longer than <paramref name="maxSegLen"/> world units into
        /// equal sub-segments so the wave has enough sample points to look smooth.
        /// Called on the base (pre-wave) polyline, so vertex count stays stable
        /// for a given shape+wavelength and does not fluctuate during animation.
        /// </summary>
        private void SubdividePolyline(float maxSegLen)
        {
            if (maxSegLen <= 0f) return;
            int i = 0;
            while (i < _polylineCache.Count - 1 && _polylineCache.Count < k_MaxConformVerts)   // hard ceiling (matches the conform subdividers)
            {
                Vector3 a = _polylineCache[i];
                Vector3 b = _polylineCache[i + 1];
                float len = Vector3.Distance(a, b);
                if (len > maxSegLen * 1.5f)          // only split if meaningfully too long
                {
                    int splits = Mathf.CeilToInt(len / maxSegLen);
                    // Insert in FORWARD order (j=1 → splits-1).
                    // Each Insert(i+j, …) is always within bounds because every
                    // previous insertion grew the list by 1, keeping i+j ≤ Count.
                    // Reverse order would try Insert(i+splits-1, …) before the list
                    // is large enough — causing the ArgumentOutOfRangeException.
                    for (int j = 1; j < splits; j++)
                        _polylineCache.Insert(i + j, Vector3.Lerp(a, b, (float)j / splits));
                    i += splits;
                }
                else
                {
                    i++;
                }
            }
        }

        // World-space sibling of SubdividePolyline: inserts samples so no segment exceeds worldSpacing
        // in WORLD units (the local version can't — conform spacing must be world-space, and a scaled/
        // rotated object distorts local lengths).  Runs BEFORE the conform drape so that even a plain
        // straight line — which otherwise carries only its endpoints — gets enough intermediate samples
        // to follow the terrain instead of bridging a straight chord under ridges and into valleys.
        private const int k_MaxConformVerts = 16384;  // hard TOTAL-point ceiling: a long route × tiny spacing must never blow up the LineRenderer / per-rebuild raycasts

        private void SubdividePolylineWorld(float worldSpacing)
        {
            if (worldSpacing <= 0f || _polylineCache.Count < 2) return;
            int i = 0, guard = 0;
            while (i < _polylineCache.Count - 1 && guard++ < 8192 && _polylineCache.Count < k_MaxConformVerts)
            {
                Vector3 aw = transform.TransformPoint(_polylineCache[i]);
                Vector3 bw = transform.TransformPoint(_polylineCache[i + 1]);
                float len = Vector3.Distance(aw, bw);
                if (len > worldSpacing * 1.5f)
                {
                    int splits = Mathf.Min(Mathf.CeilToInt(len / worldSpacing), 400);
                    splits = Mathf.Min(splits, k_MaxConformVerts - _polylineCache.Count + 1);  // never insert past the ceiling
                    if (splits < 2) break;
                    for (int j = 1; j < splits; j++)
                        _polylineCache.Insert(i + j, Vector3.Lerp(_polylineCache[i], _polylineCache[i + 1], (float)j / splits));
                    i += splits;
                }
                else i++;
            }
        }

        // Curvature-adaptive refinement, run AFTER the drape: uniform spacing can still let a straight
        // chord pass UNDER a SHARP CONVEX crest (a cliff-top edge, a ridge spine) where the surface
        // bulges above the chord between two draped samples — the line then disappears into the mesh
        // right at that edge.  For each segment, raycast the chord midpoint; if the surface there sits
        // above the chord by more than half the lift, drape a new sample at that midpoint and recheck —
        // bisecting until the line hugs the crest.  Concentrates samples only on the sharp features and
        // leaves smooth ground untouched.  Bounded by the same total-vertex ceiling.
        private void RefineDrapeAtBridges()
        {
            int n = _polylineCache.Count;
            if (n < 2 || !lineConform) return;
            // This crest-split uses the SINGLE directional projection axis (TryConformRaw below).  On a
            // WRAPPING shape that axis points into the near hemisphere, so for every far-side segment it
            // "sees" the near surface far below the chord and keeps inserting near-side points into a
            // far-side line — recursive spikes that pile up into a comb and blow past the vertex cap.  The
            // radial wrap drape already lands every dense sample on the surface, so there's nothing to
            // refine: skip it entirely when wrapping.  (Ground and flat/decal ShapeForward still refine.)
            if (conformDirection == ConformDir.ShapeForward && _shapeConformWraps) return;
            Physics.SyncTransforms();
            // Split as soon as the surface poke ABOVE the lifted chord exceeds a tiny epsilon — NOT a
            // fraction of the lift (which let a crest poke up to half the lift through the line before
            // splitting, i.e. visibly sink).  The lift gives headroom; this keeps any residual poke
            // sub-5mm.  Epsilon (not 0) avoids splitting on collider micro-noise.
            const float tol = 0.005f;
            int i = 0, guard = 0;
            while (i < _polylineCache.Count - 1 && guard++ < 8192 && _polylineCache.Count < k_MaxConformVerts)
            {
                Vector3 aW   = transform.TransformPoint(_polylineCache[i]);
                Vector3 bW   = transform.TransformPoint(_polylineCache[i + 1]);
                Vector3 midW = (aW + bW) * 0.5f;
                // "Chord below the surface" measured along the conform axis (Ground → world Y, identical
                // to the old hit.y - midW.y; ShapeForward → the shape's facing axis).
                Vector3 crestUp = conformDirection == ConformDir.ShapeForward
                    ? -transform.forward * (_conformSideSign == 0 ? 1 : _conformSideSign)   // respect the projection side
                    : Vector3.up;
                // Anchor on the segment's already-conformed start point — same continuity reasoning as
                // DrapeLineOntoGround, so an inserted midpoint stays on the same surface side as its
                // neighbours instead of the plain-nearest pick flipping across the model.
                if (TryConformRaw(midW, out Vector3 hit, out Vector3 nrm) && Vector3.Dot(hit - midW, crestUp) > tol)
                {
                    // Chord is below the surface here → drape a sample at the midpoint and re-test the
                    // NEAR half (continue without advancing); the far half is tested once i reaches it.
                    _polylineCache.Insert(i + 1, transform.InverseTransformPoint(hit + ConformLiftVector(nrm)));
                    continue;
                }
                i++;
            }
            // Stopping on the cap (or the guard) leaves the line UNDER-refined: chords still bridging under
            // crests, which reads as the line sinking into the ground in places.  Silent today, so it looks
            // like the drape simply failed rather than ran out of budget — raise Conform Detail or shorten
            // the path.
            if (conformDebugLog && (_polylineCache.Count >= k_MaxConformVerts || guard >= 8192))
                Debug.LogWarning($"[VSConform] bridge refinement stopped early: points={_polylineCache.Count}" +
                                 $"/{k_MaxConformVerts}, iterations={guard}/8192. The line may still bridge " +
                                 "under crests — raise Conform Detail so fewer splits are needed, or shorten the path.", this);
        }

        /// <summary>
        /// Is the wave ACTUALLY displacing the polyline right now? Not "is the checkbox ticked" — the wave
        /// has two suppression rules of its own (a conform target, and a compound-SVG layer whose extra
        /// contours the wave cannot reach), and both mean the geometry comes out unwaved.
        ///
        /// ONE definition, because more than one consumer asks. Ground Glow needs the same answer to decide
        /// whether its band is fightable, and today's compound-SVG bug was precisely this condition written
        /// out by hand in one place and drifting from the store it was meant to test. A second hand-written
        /// copy would drift the same way.
        /// </summary>
        public bool WaveActive()
            => noiseEnabled && noiseAmplitude > 0f && !ConformActive()
               && _svgExtraLengths.Count == 0 && _svgExtraAnchorLengths.Count == 0;

        private void ApplyTransverseWave()
        {
            int n = _polylineCache.Count;
            if (n < 2) return;

            // ── Arc-length table ─────────────────────────────────────────────
            if (_arcLen == null || _arcLen.Length != n) _arcLen = new float[n];
            _arcLen[0] = 0f;
            for (int i = 1; i < n; i++)
                _arcLen[i] = _arcLen[i - 1] + Vector3.Distance(_polylineCache[i - 1], _polylineCache[i]);

            float totalLen = _arcLen[n - 1];
            if (totalLen < 0.0001f) return;

            // Pre-compute wave constants.
            // x is normalised (0–1) so λ is also in 0–1 space — the wave count
            // is invariant to path length and doesn't shift when the shape morphs.
            float lambda = Mathf.Max(0.0001f, noiseWavelength);

            // ── Seamless closure for closed shapes ───────────────────────────
            // The wave sin(k·x) is seamless at x=0/x=1 only when k = 2π·N.
            // Snap λ to the nearest 1/N — typically < 2% change, imperceptible.
            bool closedShape = shape != null && shape.IsClosed;
            if (closedShape)
            {
                float N = Mathf.Max(1f, Mathf.Round(1f / lambda));
                lambda = 1f / N;
            }

            float k = Mathf.PI * 2f / lambda;

            // Fixed internal tangent-smoothing radius (3% of path) — not exposed.
            float radius = totalLen * 0.03f;

            bool anyAxis = noiseAxisX || noiseAxisY || noiseAxisZ;

            // ── Pass 1: pre-compute displacement directions from BASE positions ──
            // Computing tangents inside the displacement loop means earlier vertices
            // are already displaced when a later vertex reads them as neighbours —
            // producing wrong normals near the seam.  Pre-computing from the
            // unmodified polyline gives every vertex a consistent, correct normal.
            //
            // For closed shapes, vertex[0] uses vertex[n-2] as its "before" neighbour
            // (circular wrap) so its tangent is symmetric with vertex[n-1]'s tangent.
            // vertex[n-1] (the duplicate closing vertex) copies vertex[0]'s direction
            // so the two ends of the line push in exactly the same direction.
            if (_dirs == null || _dirs.Length != n) _dirs = new Vector3[n];

            for (int i = 0; i < n; i++)
            {
                float arcX = _arcLen[i];
                int lo = i, hi = i;
                while (lo > 0     && arcX - _arcLen[lo] < radius) lo--;
                while (hi < n - 1 && _arcLen[hi] - arcX < radius) hi++;

                // Circular wrap for the seam vertices of a closed shape.
                // vertex[0]: normal lo-limit is 0 — extend backward to vertex[n-2].
                // vertex[n-1]: same point as vertex[0], copy its direction afterward.
                Vector3 pLo = _polylineCache[lo];
                Vector3 pHi = _polylineCache[hi];
                if (closedShape && lo == 0 && i == 0 && n > 2)
                    pLo = _polylineCache[n - 2];   // wrap: look backward past the seam

                Vector3 tangent = (pHi - pLo).normalized;
                if (tangent.sqrMagnitude < 0.001f) { _dirs[i] = Vector3.zero; continue; }

                Vector3 localNormal = new Vector3(-tangent.y, tangent.x, 0f);
                if (anyAxis)
                {
                    var outward = new Vector3(
                        noiseAxisX ? localNormal.x : 0f,
                        noiseAxisY ? localNormal.y : 0f,
                        noiseAxisZ ? 1f            : 0f);
                    _dirs[i] = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.zero;
                }
                else
                {
                    _dirs[i] = localNormal;
                }
            }
            // Closing vertex reuses exactly vertex[0]'s direction.
            if (closedShape && n > 1)
                _dirs[n - 1] = _dirs[0];

            // ── Pass 2: apply wave displacements ─────────────────────────────
            //
            // PERLIN SAMPLING — toroidal (circular) approach
            // ────────────────────────────────────────────────────────────────
            // Problem with a straight 1-D Perlin sample PerlinNoise(x/λ, 0.37):
            //   • Static: no time term → at noiseRandom=1 the wave never moves.
            //   • noisePhase has no effect on the Perlin component.
            //   • Not seamless: PerlinNoise(0/λ) ≠ PerlinNoise(1/λ) → seam kink.
            //
            // Fix: sample Perlin on a CIRCLE in 2-D noise space.
            //   angle(x) = 2π·x  →  maps [0,1] onto one full revolution
            //   The circle has radius R = 1 / (λ · 2π) so its circumference
            //   equals 1/λ Perlin units — matching the sine spatial frequency.
            //
            //   perlin(x) = PerlinNoise( cos(angle)·R + C,  sin(angle)·R + C )
            //
            // Properties:
            //   Seamless  — x=0 and x=1 map to the same point on the circle.  ✓
            //   Travels   — rotating the angle by _wavePhase makes it move.    ✓
            //   Phase-aware — noisePhase shifts the angle the same way as sine. ✓
            //   No correction ramp needed — zero seam error by construction.   ✓
            //
            // C = 127.4 moves the sample well away from the origin where Unity's
            // Perlin implementation can be flat / predictable.
            const float C = 127.4f;
            float noiseR = 1f / (lambda * Mathf.PI * 2f);

            for (int i = 0; i < n; i++)
            {
                if (_dirs[i] == Vector3.zero) continue;

                float x     = _arcLen[i] / totalLen;
                float angle = x * Mathf.PI * 2f - _wavePhase + noisePhase;

                float sineDisp   = Mathf.Sin(k * x - _wavePhase + noisePhase);
                float perlinDisp = (Mathf.PerlinNoise(
                                        Mathf.Cos(angle) * noiseR + C,
                                        Mathf.Sin(angle) * noiseR + C) - 0.5f) * 2f;

                float displacement = noiseAmplitude * Mathf.Lerp(sineDisp, perlinDisp, noiseRandom);
                _polylineCache[i] += _dirs[i] * displacement;
            }
        }

        // ── Mesh components (shared by particle-bake and 3D-tube paths) ───────
        private void EnsureMeshComponents()
        {
            if (_particleMeshFilter == null)
            {
                _particleMeshFilter = GetComponent<MeshFilter>();
                if (_particleMeshFilter == null)
                    _particleMeshFilter = gameObject.AddComponent<MeshFilter>();
            }
            if (_particleMeshRenderer == null)
            {
                _particleMeshRenderer = GetComponent<MeshRenderer>();
                if (_particleMeshRenderer == null)
                    _particleMeshRenderer = gameObject.AddComponent<MeshRenderer>();
            }
        }

        // ── Particle mesh ────────────────────────────────────────────────────
        // Sample the centreline position at a normalised arc-length t (0..1) along the
        // baked polyline.  Used by the dash particle bake to place emission geometry
        // exactly on the dash pattern regardless of how the curve was tessellated.
        private Vector3 SampleAtNormalized(float t, float[] arcLens, float totalLen)
        {
            float target = Mathf.Clamp01(t) * totalLen;
            int count = arcLens.Length;
            for (int i = 1; i < count; i++)
            {
                if (arcLens[i] >= target)
                {
                    float segLen = arcLens[i] - arcLens[i - 1];
                    float f = segLen > 1e-6f ? (target - arcLens[i - 1]) / segLen : 0f;
                    return Vector3.Lerp(_polylineCache[i - 1], _polylineCache[i], f);
                }
            }
            return _polylineCache[count - 1];
        }

        private void RebuildParticleMesh()
        {
            EnsureMeshComponents();
            // Particle-bake mesh is sampled by the ParticleSystem, not drawn — keep the
            // renderer hidden and unmaterialed (also resets it if we came from tube mode).
            _particleMeshRenderer.enabled        = false;
            _particleMeshRenderer.sharedMaterial = null;
            int n = _polylineCache.Count;

            // Reuse persistent CPU buffers (cleared + refilled) — the Mesh itself is still
            // freshly allocated and atomically swapped below (PS worker-thread race).
            var meshVerts = _pmVerts; meshVerts.Clear();
            var tris      = _pmTris;  tris.Clear();

            if (dashEnabled && n >= 2)
            {
                // ── Dash-aware ribbon mesh ───────────────────────────────────────
                // Particles must emit from EVERY visible dash and from NO gap.  The dash
                // pattern is a shader/UV effect over normalised arc-length, so we walk the
                // SAME pattern here BY ARC-LENGTH and build a small ribbon (real width) for
                // each dash.  Resampling by arc-length — instead of reusing whichever polyline
                // points happen to land in a dash — guarantees every dash gets geometry even
                // at high Density / low Resolution.  (The old approach kept centreline points
                // only, so dashes that fell between two samples were skipped entirely and
                // short ones became zero-area slivers that barely emitted.)  Real width →
                // Vertex / Edge / Triangle emission all work and stay even across the dash.

                if (_pmArc == null || _pmArc.Length != n) _pmArc = new float[n];
                var arcLens = _pmArc;     // exact size n → SampleAtNormalized(arcLens.Length==n) stays correct
                arcLens[0] = 0f;
                for (int i = 1; i < n; i++)
                    arcLens[i] = arcLens[i - 1] + Vector3.Distance(_polylineCache[i - 1], _polylineCache[i]);
                float totalLen = arcLens[n - 1];

                float density  = Mathf.Clamp(dashDensity, 0.01f, 256f);
                float cycleLen = Mathf.Max(0.0001f, dashLength + dashGap);
                float dashFrac = Mathf.Clamp01(dashLength / cycleLen);
                float halfW    = Mathf.Max(0.0005f, lineWidth * 0.5f);

                if (totalLen > 0.0001f)
                {
                    const int seg = 4;                         // samples along each dash → smooth ribbon
                    int cycles = Mathf.CeilToInt(density);
                    for (int k = 0; k < cycles; k++)
                    {
                        float t0 = k / density;
                        if (t0 >= 1f) break;
                        float t1 = Mathf.Min((k + dashFrac) / density, 1f);
                        if (t1 - t0 < 1e-5f) continue;

                        int rowStart = meshVerts.Count;
                        for (int s = 0; s <= seg; s++)
                        {
                            float t = Mathf.Lerp(t0, t1, (float)s / seg);
                            float d = (t1 - t0) * 0.5f / seg;
                            Vector3 p  = SampleAtNormalized(t,                    arcLens, totalLen);
                            Vector3 pa = SampleAtNormalized(Mathf.Max(t0, t - d), arcLens, totalLen);
                            Vector3 pb = SampleAtNormalized(Mathf.Min(t1, t + d), arcLens, totalLen);
                            Vector3 tan = pb - pa;
                            if (tan.sqrMagnitude < 1e-10f) tan = Vector3.right;
                            tan.Normalize();
                            Vector3 perp = Vector3.Cross(tan, Vector3.forward);
                            if (perp.sqrMagnitude < 1e-8f) perp = Vector3.Cross(tan, Vector3.up);
                            perp.Normalize();
                            meshVerts.Add(p - perp * halfW);
                            meshVerts.Add(p + perp * halfW);
                        }
                        for (int s = 0; s < seg; s++)
                        {
                            int a = rowStart + s * 2;
                            tris.Add(a);     tris.Add(a + 2); tris.Add(a + 1);
                            tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                        }
                    }
                }
            }
            else if (n >= 2)
            {
                // ── Full-line ribbon (no dashes) ─────────────────────────────────
                // Build a continuous ribbon with REAL WIDTH (each centre point offset
                // ±halfW perpendicular) so the mesh has SURFACE AREA for every emission
                // shape (Vertex / Edge / Triangle).  A zero-width centreline mesh triggers
                // Unity's "Particle System is trying to spawn on a mesh with zero surface
                // area" warning (Edge emission still works off the edges, but area is 0).
                float halfW = Mathf.Max(0.0005f, lineWidth * 0.5f);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p    = _polylineCache[i];
                    Vector3 prev = _polylineCache[Mathf.Max(0, i - 1)];
                    Vector3 next = _polylineCache[Mathf.Min(n - 1, i + 1)];
                    Vector3 tan  = next - prev;
                    if (tan.sqrMagnitude < 1e-10f) tan = Vector3.right;
                    tan.Normalize();
                    Vector3 perp = Vector3.Cross(tan, Vector3.forward);
                    if (perp.sqrMagnitude < 1e-8f) perp = Vector3.Cross(tan, Vector3.up);
                    perp.Normalize();
                    meshVerts.Add(p - perp * halfW);
                    meshVerts.Add(p + perp * halfW);
                }
                for (int i = 0; i < n - 1; i++)
                {
                    int a = i * 2;
                    tris.Add(a);     tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }

            if (meshVerts.Count >= 3 && tris.Count >= 3)
            {
                // ── Atomic mesh swap ─────────────────────────────────────────────
                // The Particle System shape module samples the mesh on worker threads.
                // Calling Clear() on the existing mesh causes a race: the PS thread
                // reads zero vertices between Clear() and SetVertices() and logs
                // "Mesh not valid / missing read-write flag".
                //
                // Fix: build a brand-new Mesh with complete data, then assign it to
                // the MeshFilter in a single operation.  The PS always sees a fully
                // populated mesh.  The previous mesh is destroyed after the swap.
                var built = new Mesh
                {
                    name      = "VectorLine_ParticleMesh",
                    hideFlags = HideFlags.HideAndDontSave
                };
                built.MarkDynamic();          // keeps CPU copy alive for PS sampling
                built.SetVertices(meshVerts);
                built.SetTriangles(tris, 0);
                // Vertex colours carry the shape colour into the baked particle mesh so the Particle
                // System emits particles in the shape's colour — matches the 3D-tube path. Without this
                // the ribbon has no colours and particles fall back to white until a 3D-Tube toggle.
                _pmCols.Clear();
                bool pmGrad  = useGradient && colorGradient != null;
                int  pmCount = meshVerts.Count;
                for (int i = 0; i < pmCount; i++)
                    _pmCols.Add(pmGrad ? colorGradient.Evaluate(pmCount > 1 ? (float)i / (pmCount - 1) : 0f) : color);
                built.SetColors(_pmCols);
                built.RecalculateNormals();
                built.RecalculateBounds();
                built.UploadMeshData(false);  // do NOT discard CPU data after GPU upload

                _particleMeshFilter.sharedMesh = built;   // atomic — PS never sees empty mesh
                if (_particleMesh != null) SafeDestroy(_particleMesh);
                _particleMesh = built;
                WireParticleSystem(built);   // auto-emit: point a ParticleSystem at this mesh — no manual wiring
            }
            else
            {
                // Not enough geometry (e.g. all vertices are in gaps).
                _particleMeshFilter.sharedMesh = null;
                if (_particleMesh != null) { SafeDestroy(_particleMesh); _particleMesh = null; }
                WireParticleSystem(null);
            }
        }

        private void DestroyParticleComponents()
        {
            WireParticleSystem(null);   // un-wire any ParticleSystem we drove before tearing the mesh down
            if (_particleMesh         != null) { SafeDestroy(_particleMesh);         _particleMesh         = null; }
            if (_particleMeshFilter   != null) { SafeDestroy(_particleMeshFilter);   _particleMeshFilter   = null; }
            if (_particleMeshRenderer != null) { SafeDestroy(_particleMeshRenderer); _particleMeshRenderer = null; }
        }

        // Particle emission is orchestrated by the owning VectorShapeHub: it COMBINES every layer that
        // has Bake Mesh For Particles on into ONE mesh and feeds its Particle System. Each line just
        // nudges the owner to refresh after its own mesh (re)builds or is torn down. The arg is unused.
        private void WireParticleSystem(Mesh _)
        {
            // Route to the OWNING hub: a hidden SVG layer notifies its PARENT host; everything else
            // notifies the hub on its own GameObject. (IsSvgLayerChild stays true through teardown.)
            var selfHub = GetComponent<VectorShapeHub>();
            VectorShapeHub owner = (selfHub != null && selfHub.IsSvgLayerChild && transform.parent != null)
                ? transform.parent.GetComponent<VectorShapeHub>()
                : selfHub;
            if (owner != null) owner.RebuildSvgParticles();
        }

        // ── 3D tube mesh ──────────────────────────────────────────────────────
        /// <summary>
        /// Sweeps the evaluated polyline into a closed tube mesh (a ring of
        /// <c>tubeSides</c> vertices extruded along the path) and renders it through the
        /// MeshRenderer with the glow material.  Real volume means the line is visible
        /// from every angle and can never go edge-on and vanish like a flat ribbon.
        ///
        /// A parallel-transport frame (rotation-minimising) carries one cross-section
        /// orientation along the path so the tube does not twist.  Vertex normals are the
        /// radial directions, which the glow shader uses for its fresnel (tube) profile.
        /// UV.x is normalised arc-length (drives the dash pattern); UV.y wraps the tube.
        /// </summary>
        private void RebuildTubeMesh()
        {
            // Tube build rev: wrap-triangle closure (forces Unity recompile detection).
            EnsureMeshComponents();

            int sides = Mathf.Clamp(tubeSides, 3, 24);
            float radius = Mathf.Max(0.0001f, lineWidth * 0.5f);

            // Sweep the main shape AND every extra sub-path into ONE mesh.  Each goes through AppendTube,
            // which dispatches PER sub-path to dashed capsules (Dash on) or a solid tube (Dash off) — so a
            // compound-SVG import (e.g. the skull) renders ALL its strokes, dashed or solid, in one mesh.
            _tubeVL.Clear(); _tubeNL.Clear(); _tubeUL.Clear(); _tubeCL.Clear(); _tubeTL.Clear();

            // SWEEP THE SHARP OUTLINE.
            //
            // The polyline is the authored outline: no width-driven chamfer runs on it any more, so the tube
            // sweeps the shape exactly as drawn (see the note in Rebuild).
            AppendTube(_polylineCache, shape != null && shape.IsClosed, sides, radius);

            if (_svgExtraAnchorLengths.Count > 0 || _svgExtraLengths.Count > 0)
            {
                EnsureSvgExtraFlatCache();   // the same flattened sub-paths the LineRenderer path uses
                int off = 0;
                for (int i = 0; i < _svgExtraFlatLengths.Count; i++)
                {
                    int len = _svgExtraFlatLengths[i];
                    int end = Mathf.Min(_svgExtraFlat.Count, off + len);
                    _tubeExtraBuf.Clear();
                    for (int j = off; j < end; j++) _tubeExtraBuf.Add(_svgExtraFlat[j]);
                    off += len;
                    AppendTube(_tubeExtraBuf, i < _svgExtraClosed.Count && _svgExtraClosed[i], sides, radius);
                }
            }

            if (_tubeVL.Count < 3 || _tubeTL.Count < 3)
            {
                // A tube that sweeps to nothing leaves the shape INVISIBLE — the LineRenderer was disabled
                // above precisely because the tube was meant to take over. Silence here is indistinguishable
                // from "3D Tube does not work", so say what was fed in. Not gated on the Debug Log toggle:
                // that lives inside Conform To Surface and is unreachable for a flat SVG layer.
#if UNITY_EDITOR
                Debug.LogWarning($"[Dudy Vector] 3D Tube produced no geometry — the shape will be invisible. "
                    + $"polyPts={_polylineCache.Count} extras={_svgExtraAnchorLengths.Count}"
                    + $" extraFlat={_svgExtraFlat.Count}/{_svgExtraFlatLengths.Count}"
                    + $" sides={sides} radius={radius:F4} closed={(shape != null && shape.IsClosed)}"
                    + $" verts={_tubeVL.Count} tris={_tubeTL.Count}"
                    // NAME THE DASH CAUSE. This warning printed everything about the PATH and nothing about
                    // the dash, so the one input that can zero the mesh outright was invisible in it: each
                    // dash spans dashFrac/density in normalised arc, and AppendDashedTube skips any span
                    // below 1e-5, so a degenerate Dash Length silently skips every cycle. Diagnosing that
                    // from "polyPts=694 … verts=0" cost a round-trip; the numbers now say it.
                    + (dashEnabled
                        ? $" | dash ON length={dashLength} gap={dashGap} density={dashDensity}"
                          + $" dashFrac={(dashLength / Mathf.Max(1e-4f, dashLength + dashGap)):F5}"
                          + $" spanPerDash={(dashLength / Mathf.Max(1e-4f, dashLength + dashGap)) / Mathf.Max(0.01f, dashDensity):E2}"
                          + " (every dash below 1e-5 is skipped — raise Dash Length)"
                        : " | dash OFF"), this);
#endif
                TubeMeshNone();
                if (bakeMeshForParticles) WireParticleSystem(null);   // drop this now-empty contributor from the PS
                return;
            }

            // ── Atomic mesh swap (combined main + extras) ────────────────────
            var built = new Mesh
            {
                name      = "VectorLine_TubeMesh",
                hideFlags = HideFlags.HideAndDontSave,
                indexFormat = _tubeVL.Count > 65000
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };
            built.SetVertices(_tubeVL);
            built.SetNormals(_tubeNL);
            built.SetUVs(0, _tubeUL);
            built.SetColors(_tubeCL);
            built.SetTriangles(_tubeTL, 0);
            built.RecalculateBounds();

            // Inflate the bounds so the tube is never frustum-culled (never "disappears at some
            // angles") when a centre point leaves the view but the ring is still on screen.
            Bounds tubeBounds = built.bounds;
            tubeBounds.Expand(tubeBounds.size.magnitude + radius * 4f);
            built.bounds = tubeBounds;

            _particleMeshFilter.sharedMesh = built;
            if (_particleMesh != null) SafeDestroy(_particleMesh);
            _particleMesh = built;

            // EnsureMaterial() already created/configured _glowMaterial with _TubeMode=1.
            _particleMeshRenderer.sharedMaterial = _glowMaterial;
            _particleMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _particleMeshRenderer.receiveShadows    = false;
            _particleMeshRenderer.enabled           = true;

            // The tube mesh just changed (geometry OR its vertex COLOURS) → if we feed a Particle System,
            // re-combine now so the PS picks up the fresh mesh.  Unlike RebuildParticleMesh (the flat-ribbon
            // path, which calls WireParticleSystem), a tube rebuild otherwise never notifies the host — so the
            // PS would keep a STALE combined mesh and the particle colours wouldn't update until some other
            // trigger (e.g. moving the object) forced a re-combine.
            if (bakeMeshForParticles) WireParticleSystem(built);
        }

        // Clears the tube mesh + hides its renderer (degenerate / empty input).
        private void TubeMeshNone()
        {
            _particleMeshFilter.sharedMesh = null;
            if (_particleMesh != null) { SafeDestroy(_particleMesh); _particleMesh = null; }
            _particleMeshRenderer.enabled = false;
        }

        // A colour / gradient change.  A flat line just refreshes the LineRenderer (cheap); a 3D TUBE bakes
        // its colour into the mesh's VERTEX colours, so the existing tube must be recoloured in place — else
        // it keeps the old colour until a full rebuild (the "colour only updates when I toggle 3D Tube" bug).
        private void ApplyColorChange()
        {
            if (tube3D)
            {
                RefreshTubeColors();                       // re-colour the tube mesh in place (render + particle source)
                // The tube mesh IS the particle bake source — re-combine the owning Particle System so the
                // particles take the new colour too (otherwise they keep the old colour until a 3D-Tube toggle).
                if (bakeMeshForParticles && _particleMesh != null) WireParticleSystem(_particleMesh);
            }
            else
            {
                UpdateAppearance();                        // re-colour the (flat) LineRenderer
                // Re-bake the ribbon particle mesh with the new vertex colours — RebuildParticleMesh also
                // re-combines the Particle System, so non-tube particles recolour live (no 3D-Tube toggle).
                if (bakeMeshForParticles) RebuildParticleMesh();
            }
            // The fill bakes Color/Gradient into its vertex colours too — recolour it in place (the shape
            // is unchanged, so RebuildFillMesh takes its recolour-only fast path, no re-triangulation).
            if (fillEnabled && (!ConformActive() || FillConformActive)) RebuildFillMesh();
        }

        // Rewrites the tube mesh's vertex colours from the current colour/gradient WITHOUT re-flattening.
        private void RefreshTubeColors()
        {
            // No baked tube yet (or buffers stale, e.g. after a domain reload) → a full rebuild bakes it in.
            if (_particleMesh == null || _tubeCL.Count == 0 || _tubeCL.Count != _tubeUL.Count)
            {
                Rebuild();
                return;
            }
            bool useGrad = useGradient && colorGradient != null;
            for (int i = 0; i < _tubeCL.Count; i++)
                _tubeCL[i] = useGrad ? colorGradient.Evaluate(Mathf.Clamp01(_tubeUL[i].x)) : color;
            _particleMesh.SetColors(_tubeCL);
            _particleMesh.UploadMeshData(false);   // keep the CPU copy (the Particle System samples it)
        }

        // Removes over-tessellation by CURVATURE: keeps ~one point per k_TubeDecimAngle degrees of
        // accumulated turn (and every sharp corner), collapsing straight/near-straight runs.  Because it
        // measures ANGLES, not distances, it is independent of line width AND shape scale — so changing
        // Line Width never re-facets the shape (the previous distance threshold scaled with the radius,
        // which turned a thick circle into a hexagon).  First and last points are always kept.
        private const float k_TubeDecimAngle = 4f;   // ~one ring per 4° of turn → smooth curves, light mesh
        private static void DecimatePolyline(List<Vector3> src, List<Vector3> dst)
        {
            dst.Clear();
            int n = src.Count;
            if (n <= 2) { dst.AddRange(src); return; }
            dst.Add(src[0]);
            float accum = 0f;
            for (int i = 1; i < n - 1; i++)
            {
                Vector3 dIn  = src[i]     - src[i - 1];
                Vector3 dOut = src[i + 1] - src[i];
                if (dIn.sqrMagnitude < 1e-12f || dOut.sqrMagnitude < 1e-12f) continue;
                accum += Vector3.Angle(dIn, dOut);                  // degrees of turn at this vertex
                if (accum >= k_TubeDecimAngle) { dst.Add(src[i]); accum = 0f; }
            }
            dst.Add(src[n - 1]);
        }

        // Sweep one sub-path into a tube and APPEND it to the shared tube Lists.  Preps the polyline
        // once (dedup + decimate + closure), then dispatches to dashed capsules or a solid tube — so the
        // SAME path handles EVERY sub-path of a compound SVG, dashed or solid, into one combined mesh.
        private void AppendTube(List<Vector3> src, bool closedHint, int sides, float radius)
        {
            bool tubeClosed = PrepTubePts(src, closedHint, _tubeDecim);
            int n = _tubeDecim.Count;
            if (n < 2) return;
            if (dashEnabled) AppendDashedTube(_tubeDecim, n, sides, radius, tubeClosed);
            else             AppendSolidTubeRings(_tubeDecim, n, sides, radius, tubeClosed);
        }

        // Dedup coincident points, decimate by curvature (a round tube doesn't need 32 points per curve
        // segment — collapse the over-tessellation, e.g. the 4942-pt outer ring → a couple hundred), then
        // detect closure (dropping a duplicate end point).  The decimation is angle-based, so it does NOT
        // depend on line width.  Writes the prepared polyline into `dst`; returns whether it's a closed loop.
        private bool PrepTubePts(List<Vector3> src, bool closedHint, List<Vector3> dst)
        {
            var dedup = _tubePts; dedup.Clear();
            for (int i = 0; i < src.Count; i++)
                if (dedup.Count == 0 || Vector3.Distance(dedup[dedup.Count - 1], src[i]) > 1e-5f)
                    dedup.Add(src[i]);
            DecimatePolyline(dedup, dst);
            int n = dst.Count;
            if (n < 2) return false;

            float roughLen = 0f;
            for (int i = 1; i < n; i++) roughLen += Vector3.Distance(dst[i - 1], dst[i]);
            float avgSeg = roughLen / Mathf.Max(1, n - 1);
            bool tubeClosed = n > 2 && (closedHint || Vector3.Distance(dst[0], dst[n - 1]) < avgSeg * 0.5f);
            if (tubeClosed && Vector3.Distance(dst[0], dst[n - 1]) < 1e-4f) dst.RemoveAt(n - 1);
            return tubeClosed;
        }

        // Solid tube rings + wrap triangles for a PRE-PREPARED polyline (parallel-transport frame with
        // closed-loop holonomy correction).  Appends to the shared tube Lists.
        private void AppendSolidTubeRings(List<Vector3> pts, int n, int sides, float radius, bool tubeClosed)
        {
            if (_tubeArc == null || _tubeArc.Length != n) _tubeArc = new float[n];
            var arc = _tubeArc;
            arc[0] = 0f;
            for (int i = 1; i < n; i++) arc[i] = arc[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
            float wrapLen  = tubeClosed ? Vector3.Distance(pts[n - 1], pts[0]) : 0f;
            float totalLen = Mathf.Max(0.0001f, arc[n - 1] + wrapLen);

            if (_tubeTangents == null || _tubeTangents.Length != n) _tubeTangents = new Vector3[n];
            var tangents = _tubeTangents;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev, next;
                if (tubeClosed) { prev = pts[(i - 1 + n) % n]; next = pts[(i + 1) % n]; }
                else            { prev = pts[Mathf.Max(0, i - 1)]; next = pts[Mathf.Min(n - 1, i + 1)]; }
                Vector3 t = next - prev;
                tangents[i] = t.sqrMagnitude > 1e-10f ? t.normalized : Vector3.forward;
            }

            if (_tubeNormals == null || _tubeNormals.Length != n) _tubeNormals = new Vector3[n];
            if (_tubeBinorms == null || _tubeBinorms.Length != n) _tubeBinorms = new Vector3[n];
            var normals = _tubeNormals;
            var binorms = _tubeBinorms;
            Vector3 seed = Mathf.Abs(tangents[0].y) < 0.99f ? Vector3.up : Vector3.right;
            normals[0] = Vector3.Cross(tangents[0], seed);
            if (normals[0].sqrMagnitude < 1e-8f) normals[0] = Vector3.Cross(tangents[0], Vector3.right);
            normals[0].Normalize();
            binorms[0] = Vector3.Cross(tangents[0], normals[0]).normalized;
            for (int i = 1; i < n; i++)
            {
                Quaternion q = Quaternion.FromToRotation(tangents[i - 1], tangents[i]);
                normals[i] = (q * normals[i - 1]).normalized;
                binorms[i] = Vector3.Cross(tangents[i], normals[i]).normalized;
            }
            if (tubeClosed)
            {
                Quaternion qWrap = Quaternion.FromToRotation(tangents[n - 1], tangents[0]);
                Vector3 nAfter = qWrap * normals[n - 1];
                Vector3 axis   = tangents[0];
                Vector3 a0 = Vector3.ProjectOnPlane(nAfter,    axis).normalized;
                Vector3 a1 = Vector3.ProjectOnPlane(normals[0], axis).normalized;
                float residualDeg = Vector3.SignedAngle(a0, a1, axis);
                for (int i = 0; i < n; i++)
                {
                    float corrDeg = residualDeg * i / n;
                    Quaternion q = Quaternion.AngleAxis(corrDeg, tangents[i]);
                    normals[i] = (q * normals[i]).normalized;
                    binorms[i] = Vector3.Cross(tangents[i], normals[i]).normalized;
                }
            }

            int baseV = _tubeVL.Count;
            bool useGrad = useGradient && colorGradient != null;
            for (int i = 0; i < n; i++)
            {
                float u = arc[i] / totalLen;
                Color ringCol = useGrad ? colorGradient.Evaluate(Mathf.Clamp01(u)) : color;
                Vector3 c = pts[i];
                for (int j = 0; j < sides; j++)
                {
                    float ang = (Mathf.PI * 2f) * j / sides;
                    Vector3 dir = Mathf.Cos(ang) * normals[i] + Mathf.Sin(ang) * binorms[i];
                    _tubeVL.Add(c + dir * radius);
                    _tubeNL.Add(dir);                        // radial — used by fresnel
                    _tubeUL.Add(new Vector2(u, (float)j / sides));
                    _tubeCL.Add(ringCol);
                }
            }

            int segCount = tubeClosed ? n : n - 1;
            for (int i = 0; i < segCount; i++)
            {
                int r0 = baseV + i * sides;
                int r1 = baseV + ((i + 1) % n) * sides;
                for (int j = 0; j < sides; j++)
                {
                    int jn = (j + 1) % sides;
                    int a = r0 + j, b = r0 + jn, c = r1 + j, d = r1 + jn;
                    _tubeTL.Add(a); _tubeTL.Add(c); _tubeTL.Add(b);
                    _tubeTL.Add(b); _tubeTL.Add(c); _tubeTL.Add(d);
                }
            }
        }

        /// <summary>
        /// Appends a dashed sub-path to the shared tube Lists as a set of SOLID capped capsule segments
        /// — one per visible dash — instead of a single hollow tube clipped open by the shader.  Each
        /// capsule is a short tube (a few cross-section rings) closed by a flat fan cap at both ends, so
        /// you never see into a hollow interior.  The dash pattern is walked in normalised arc-length,
        /// matching the flat-line dash exactly.  Does NOT clear the Lists or build the mesh — that's done
        /// once in RebuildTubeMesh, so EVERY sub-path of a compound SVG dashes into one combined mesh.
        /// </summary>
        private void AppendDashedTube(List<Vector3> pts, int n, int sides, float radius, bool tubeClosed)
        {
            // Arc length over pts (+ wrap span for closed loops) = the dash domain.
            if (_tubeArc == null || _tubeArc.Length != n) _tubeArc = new float[n];
            var arc = _tubeArc;
            arc[0] = 0f;
            for (int i = 1; i < n; i++) arc[i] = arc[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
            float wrapLen  = tubeClosed ? Vector3.Distance(pts[n - 1], pts[0]) : 0f;
            float totalLen = Mathf.Max(0.0001f, arc[n - 1] + wrapLen);

            float density  = Mathf.Clamp(dashDensity, 0.01f, 256f);
            float cycleLen = Mathf.Max(0.0001f, dashLength + dashGap);
            float dashFrac = Mathf.Clamp01(dashLength / cycleLen);
            bool  useGrad  = useGradient && colorGradient != null;

            // APPEND (no clear): the Lists already hold prior sub-paths.
            var verts = _tubeVL;
            var norms = _tubeNL;
            var uvs   = _tubeUL;
            var cols  = _tubeCL;
            var tris  = _tubeTL;

            int cycles = Mathf.CeilToInt(density);
            for (int k = 0; k < cycles; k++)
            {
                float u0 = k / density;
                if (u0 >= 1f) break;
                float u1 = Mathf.Min((k + dashFrac) / density, 1f);
                if (u1 - u0 < 1e-5f) continue;

                // Ring positions along THIS dash: its two endpoints plus EVERY real polyline vertex inside its
                // span — so the capsule passes through the exact same vertices as a solid tube.  Uniform
                // resampling (the previous approach) placed rings at evenly-spaced arc positions that straddle
                // the shape's corners, chamfering every sharp turn — the "low quality at Density ≤ 1" look on
                // SVG letterforms.  Vertex-preserving placement keeps corners exact at ANY density, and a
                // full-span dash reproduces solid-tube quality; short dashes are topped up to ≥4 rings by
                // splitting the largest gaps (never discarding a corner vertex).
                var ringU = _dashRingU; ringU.Clear();
                ringU.Add(u0);
                for (int i = 0; i < n; i++)
                {
                    float uv = arc[i] / totalLen;
                    if (uv <= u0 + 1e-5f) continue;
                    if (uv >= u1 - 1e-5f) break;                          // arc[] ascends → nothing further fits
                    if (uv - ringU[ringU.Count - 1] > 1e-5f) ringU.Add(uv);
                }
                ringU.Add(u1);
                while (ringU.Count < 4)
                {
                    int gi = 1; float g = 0f;
                    for (int i = 1; i < ringU.Count; i++)
                        if (ringU[i] - ringU[i - 1] > g) { g = ringU[i] - ringU[i - 1]; gi = i; }
                    ringU.Insert(gi, (ringU[gi] + ringU[gi - 1]) * 0.5f);
                }
                int RINGS = ringU.Count;

                int   ringStart = verts.Count;
                Vector3 prevTan = Vector3.zero, nrm = Vector3.zero, bnm = Vector3.zero;
                Vector3 firstCenter = Vector3.zero, firstTan = Vector3.forward, lastCenter = Vector3.zero, lastTan = Vector3.forward;
                Color   firstCol = color, lastCol = color;

                // ── Side rings (parallel-transport frame, fresh per capsule) ──
                for (int s = 0; s < RINGS; s++)
                {
                    float u  = ringU[s];
                    // Tiny centred step for the tangent — at a corner vertex this blends the in/out directions
                    // (a miter-style ring orientation) while the ring POSITION stays exactly on the corner.
                    float du = Mathf.Max(1e-5f, (u1 - u0) * 0.5f / (RINGS - 1));
                    Vector3 c  = SampleTubeCenter(u,                     pts, arc, totalLen);
                    Vector3 ca = SampleTubeCenter(Mathf.Max(u0, u - du), pts, arc, totalLen);
                    Vector3 cb = SampleTubeCenter(Mathf.Min(u1, u + du), pts, arc, totalLen);
                    Vector3 tan = cb - ca;
                    if (tan.sqrMagnitude < 1e-10f) tan = Vector3.forward;
                    tan.Normalize();

                    if (s == 0)
                    {
                        Vector3 seed = Mathf.Abs(tan.y) < 0.99f ? Vector3.up : Vector3.right;
                        nrm = Vector3.Cross(tan, seed);
                        if (nrm.sqrMagnitude < 1e-8f) nrm = Vector3.Cross(tan, Vector3.right);
                        nrm.Normalize();
                        bnm = Vector3.Cross(tan, nrm).normalized;
                    }
                    else
                    {
                        Quaternion q = Quaternion.FromToRotation(prevTan, tan);
                        nrm = (q * nrm).normalized;
                        bnm = Vector3.Cross(tan, nrm).normalized;
                    }
                    prevTan = tan;

                    Color col = useGrad ? colorGradient.Evaluate(Mathf.Clamp01(u)) : color;
                    for (int j = 0; j < sides; j++)
                    {
                        float ang = (Mathf.PI * 2f) * j / sides;
                        Vector3 dir = Mathf.Cos(ang) * nrm + Mathf.Sin(ang) * bnm;
                        verts.Add(c + dir * radius);
                        norms.Add(dir);
                        uvs.Add(new Vector2(u, (float)j / sides));
                        cols.Add(col);
                    }

                    if (s == 0)          { firstCenter = c; firstTan = tan; firstCol = col; }
                    if (s == RINGS - 1)  { lastCenter  = c; lastTan  = tan; lastCol  = col; }
                }

                // ── Side quads between consecutive rings ──
                for (int s = 0; s < RINGS - 1; s++)
                {
                    int r0 = ringStart + s * sides;
                    int r1 = ringStart + (s + 1) * sides;
                    for (int j = 0; j < sides; j++)
                    {
                        int jn = (j + 1) % sides;
                        int a = r0 + j, b = r0 + jn, cc = r1 + j, d = r1 + jn;
                        tris.Add(a); tris.Add(cc); tris.Add(b);
                        tris.Add(b); tris.Add(cc); tris.Add(d);
                    }
                }

                // ── Flat end caps (separate verts with AXIAL normals) ──
                AddTubeCap(verts, norms, uvs, cols, tris, ringStart,                       firstCenter, -firstTan, firstCol, sides, u0, false);
                AddTubeCap(verts, norms, uvs, cols, tris, ringStart + (RINGS - 1) * sides, lastCenter,   lastTan,  lastCol,  sides, u1, true);
            }
        }

        // Adds a flat triangle-fan cap (a centre vertex + a duplicate ring, all with the
        // same axial normal) closing one end of a capsule.  ringBase points at the existing
        // side ring whose positions are copied. Cull is Off in the glow shader so winding
        // is not critical; the axial normal gives the cap a clean flat fresnel shade.
        private void AddTubeCap(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs,
                                List<Color> cols, List<int> tris, int ringBase,
                                Vector3 center, Vector3 axial, Color col, int sides, float u, bool end)
        {
            int c = verts.Count;
            verts.Add(center); norms.Add(axial); uvs.Add(new Vector2(u, 0.5f)); cols.Add(col);
            int rim = verts.Count;
            for (int j = 0; j < sides; j++)
            {
                verts.Add(verts[ringBase + j]); norms.Add(axial);
                uvs.Add(new Vector2(u, (float)j / sides)); cols.Add(col);
            }
            for (int j = 0; j < sides; j++)
            {
                int jn = (j + 1) % sides;
                if (end) { tris.Add(c); tris.Add(rim + j);  tris.Add(rim + jn); }
                else     { tris.Add(c); tris.Add(rim + jn); tris.Add(rim + j);  }
            }
        }

        // Centreline position at normalised arc-length u (0..1) along the tube polyline,
        // including the wrap span for closed loops.
        private Vector3 SampleTubeCenter(float u, List<Vector3> pts, float[] arc, float totalLen)
        {
            int n = pts.Count;
            float target  = Mathf.Clamp01(u) * totalLen;
            float lastArc = arc[n - 1];
            if (target <= lastArc || totalLen <= lastArc + 1e-6f)
            {
                for (int i = 1; i < n; i++)
                {
                    if (arc[i] >= target)
                    {
                        float segLen = arc[i] - arc[i - 1];
                        float f = segLen > 1e-6f ? (target - arc[i - 1]) / segLen : 0f;
                        return Vector3.Lerp(pts[i - 1], pts[i], f);
                    }
                }
                return pts[n - 1];
            }
            float wf = (target - lastArc) / Mathf.Max(1e-6f, totalLen - lastArc);
            return Vector3.Lerp(pts[n - 1], pts[0], Mathf.Clamp01(wf));
        }

        // ── Ground glow (floor light spill) ───────────────────────────────────
        /// <summary>
        /// Ensures the dedicated child GameObject that carries the ground-glow disc.
        /// It cannot share this GameObject's MeshFilter/MeshRenderer (the tube and
        /// particle-bake paths already own them), so it lives on a hidden child kept
        /// coplanar with the shape's local XY plane.
        /// </summary>
        private void EnsureGroundGlowObject()
        {
            if (_groundGlowGO == null)
            {
                // Reuse an existing child (survives domain reloads) before creating a new one.
                var existing = transform.Find("__GroundGlow");
                if (existing != null)
                {
                    _groundGlowGO       = existing.gameObject;
                    _groundGlowFilter   = _groundGlowGO.GetComponent<MeshFilter>()   ?? _groundGlowGO.AddComponent<MeshFilter>();
                    _groundGlowRenderer = _groundGlowGO.GetComponent<MeshRenderer>() ?? _groundGlowGO.AddComponent<MeshRenderer>();
                }
                else
                {
                    _groundGlowGO = new GameObject("__GroundGlow") { hideFlags = HideFlags.HideAndDontSave };
                    _groundGlowGO.transform.SetParent(transform, false);
                    _groundGlowFilter   = _groundGlowGO.AddComponent<MeshFilter>();
                    _groundGlowRenderer = _groundGlowGO.AddComponent<MeshRenderer>();
                }
                _groundGlowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _groundGlowRenderer.receiveShadows    = false;
                _groundGlowRenderer.lightProbeUsage   = UnityEngine.Rendering.LightProbeUsage.Off;
            }
            // Draw after the floor in the 2D renderer's sorted pass (floor sprites are
            // usually order 0). Harmless in the 3D renderer (transparent-after-opaque +
            // ZTest Always handle it there).
            _groundGlowRenderer.sortingOrder = groundGlowSortingOrder;
            // When the line conforms, each glow vertex is lifted to the surface individually, so the
            // child must sit at identity (a flat Z-lift here would double-offset).  When not conforming,
            // keep the tiny flat lift off the floor (anti z-fight).
            _groundGlowGO.transform.localPosition = lineConform
                ? Vector3.zero
                : new Vector3(0f, 0f, -groundGlowHeight);
            _groundGlowGO.transform.localRotation = Quaternion.identity;
            _groundGlowGO.transform.localScale    = Vector3.one;
        }

        private void EnsureGroundGlowMaterial()
        {
            // Dedicated shader with HARDCODED render state (ZTest Always + additive) — the
            // property-referenced render state on VectorGlow was not honoured in some URP
            // setups, leaving the disc depth-tested and buried by terrain.  This guarantees
            // the floor decal renders on top of the ground regardless of pipeline quirks.
            // Render On Top → ZTest Always (Dudy/VectorGroundGlow); else depth-respecting
            // ZTest LEqual variant so scene geometry (a character) occludes the wash.
            // Property-ref ZTest is unreliable in this project, so we switch the SHADER.
            // Single ZTest-Always shader for BOTH modes; occlusion is done in-shader by a SOFT
            // depth-fade (_DepthFade).  Render On Top → fade off (always visible).  Otherwise fade on:
            // the wash sits on the surface (no gap) and fades out only where genuinely behind scene
            // geometry (hills), ignoring its own micro-bumps (no speckle).  Needs URP "Depth Texture".
            if (s_groundShader == null) s_groundShader = Shader.Find("Dudy/VectorGroundGlow");
            var sh = s_groundShader != null ? s_groundShader
                   : (s_glowShader  != null ? s_glowShader : s_defaultShader);
            if (s_groundShader == null && !s_warnedGroundShader)   // diagnostic only — fallback still renders, just not the depth-fade look
            {
                s_warnedGroundShader = true;
                Debug.LogWarning("[Dudy] Ground Glow shader 'Dudy/VectorGroundGlow' not found — using a fallback (no soft " +
                                 "depth occlusion). Add it to Project Settings > Graphics > Always Included Shaders for player builds.");
            }
            if (sh == null) return;
            if (_groundGlowMaterial == null || _groundGlowMaterial.shader != sh)
            {
                if (_groundGlowMaterial != null) SafeDestroy(_groundGlowMaterial);
                _groundGlowMaterial = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                ConfigureMaterialForPipeline(_groundGlowMaterial);
            }
            _groundGlowMaterial.SetFloat(k_GroundIntensity, Mathf.Max(0f,    groundGlowIntensity));
            _groundGlowMaterial.SetFloat(k_GroundInnerSoft, Mathf.Max(0.01f, groundGlowInnerSoft));
            _groundGlowMaterial.SetFloat(k_GroundOuterSoft, Mathf.Max(0.01f, groundGlowOuterSoft));
            _groundGlowMaterial.SetFloat(k_GroundInnerFill, Mathf.Clamp01(groundGlowInnerFill));
            // Eye-depth distance over which the wash fades behind scene geometry: bumps within it just
            // soft-dim, hills beyond it fully occlude.  0 = always visible (Render On Top).
            _groundGlowMaterial.SetFloat(k_GroundDepthFade, groundGlowRenderOnTop ? 0f : Mathf.Max(0.02f, groundGlowDepthFade));
        }

        /// <summary>
        /// Builds the floor-spill disc: three concentric loops (inner toward the centroid,
        /// mid on the ring outline = brightest band, outer past the ring) plus a centre
        /// vertex, fanned into triangles.  The radial BAND coordinate is baked into UV.y
        /// (0 centroid → 0.5 ring → 1 outer) and the shader's _GroundMode branch turns it
        /// into the gradient.  Generalises to any star-convex vector shape, not just circles.
        /// </summary>
        private void RebuildGroundGlowMesh()
        {
            EnsureGroundGlowObject();
            EnsureGroundGlowMaterial();
            if (_groundGlowRenderer == null) return;
            _groundGlowRenderer.sharedMaterial = _groundGlowMaterial;

            // Dedup the post-wave polyline into a clean closed loop in local XY.
            _ggLoop.Clear();
            for (int i = 0; i < _polylineCache.Count; i++)
            {
                var p = new Vector2(_polylineCache[i].x, _polylineCache[i].y);
                if (_ggLoop.Count == 0 || (_ggLoop[_ggLoop.Count - 1] - p).sqrMagnitude > 1e-10f)
                    _ggLoop.Add(p);
            }
            bool ggClosed = shape == null || shape.IsClosed;
            // Closed ring → drop the duplicated wrap point.  Open path → glow STRIP along the line.
            if (ggClosed && _ggLoop.Count > 1 && (_ggLoop[0] - _ggLoop[_ggLoop.Count - 1]).sqrMagnitude < 1e-8f)
                _ggLoop.RemoveAt(_ggLoop.Count - 1);
            int K = _ggLoop.Count;
            if (ggClosed ? K < 3 : K < 2) { _groundGlowRenderer.enabled = false; return; }
            if (!ggClosed) { RebuildGroundGlowStrip(K); return; }

            Vector2 C = Vector2.zero;
            for (int i = 0; i < K; i++) C += _ggLoop[i];
            C /= K;

            Color tint = groundGlowInheritColor
                ? (useGradient && colorGradient != null ? colorGradient.Evaluate(0.5f) : color)
                : groundGlowColor;
            tint.a = 1f;

            // Vertex layout: [0..K-1]=inner, [K..2K-1]=mid(outline), [2K..3K-1]=outer, [3K]=centre.
            int vc = K * 3 + 1;
            int centre = K * 3;
            int triLen = K * 5 * 3;
            // Reuse buffers — reallocate only when the vertex count changes (no per-frame GC).
            if (_ggVerts == null || _ggVerts.Length != vc)
            {
                _ggVerts = new Vector3[vc];
                _ggUvs   = new Vector2[vc];
                _ggCols  = new Color[vc];
            }
            if (_ggTris == null || _ggTris.Length != triLen) _ggTris = new int[triLen];
            var verts = _ggVerts;
            var uvs   = _ggUvs;
            var cols  = _ggCols;

            for (int i = 0; i < K; i++)
            {
                Vector2 p    = _ggLoop[i];
                Vector2 outw = p - C;
                float   rad  = outw.magnitude;
                Vector2 dir  = rad > 1e-5f ? outw / rad : Vector2.up;
                Vector2 inner = Vector2.Lerp(p, C, groundGlowInnerReach);   // toward the feet
                Vector2 outer = p + dir * (rad * groundGlowOuterReach);     // past the ring

                verts[i]       = new Vector3(inner.x, inner.y, 0f);  uvs[i]       = new Vector2(0f, 0.25f);
                verts[K + i]   = new Vector3(p.x,     p.y,     0f);  uvs[K + i]   = new Vector2(0f, 0.5f);
                verts[2*K + i] = new Vector3(outer.x, outer.y, 0f);  uvs[2*K + i] = new Vector2(0f, 1.0f);
                cols[i] = cols[K + i] = cols[2*K + i] = tint;
            }
            verts[centre] = new Vector3(C.x, C.y, 0f);
            uvs[centre]   = new Vector2(0f, 0f);    // t=0 → only the InnerFill wash lights the very centre
            cols[centre]  = tint;

            // Drape onto the conform surface (the line's Conform Target / Floor Layers) so the wash
            // hugs uneven terrain — unified with the line / markers / cast light.
            ConformGroundGlowVerts(verts, vc);

            var tris = _ggTris;
            int ti = 0;
            for (int i = 0; i < K; i++)
            {
                int ni = (i + 1) % K;
                // centre fan (fills the interior toward the feet)
                tris[ti++] = centre;     tris[ti++] = i;        tris[ti++] = ni;
                // inner → mid band
                tris[ti++] = i;          tris[ti++] = K + i;    tris[ti++] = ni;
                tris[ti++] = ni;         tris[ti++] = K + i;    tris[ti++] = K + ni;
                // mid → outer band
                tris[ti++] = K + i;      tris[ti++] = 2*K + i;  tris[ti++] = K + ni;
                tris[ti++] = K + ni;     tris[ti++] = 2*K + i;  tris[ti++] = 2*K + ni;
            }

            AssignGroundGlowMesh();
        }

        // Glow STRIP along an open path: a band that fades to both sides of the line, draped onto
        // the conform surface.  Vertex layout: [0..K-1]=left edge, [K..2K-1]=centre(line), [2K..3K-1]=right.
        private void RebuildGroundGlowStrip(int K)
        {
            Color tint = groundGlowInheritColor
                ? (useGradient && colorGradient != null ? colorGradient.Evaluate(0.5f) : color)
                : groundGlowColor;
            tint.a = 1f;

            float W = Mathf.Max(0.001f, groundGlowWidth);
            int vc = K * 3;
            int triLen = (K - 1) * 4 * 3;
            EnsureGroundGlowBuffers(vc, triLen);
            var verts = _ggVerts; var uvs = _ggUvs; var cols = _ggCols;

            // Light XY smoothing of the route BEFORE building the band.  The dense conform sampling,
            // the crest refinement (near-duplicate samples where the line climbs a vertical crest) and
            // the normal-lift's horizontal jitter make the raw route wiggle — a band built on a wiggly
            // route folds into spike/bowtie triangles.  Two passes (endpoints fixed) clean it; the band
            // re-drapes onto the surface afterwards so this only steadies the horizontal route.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 1; i < K - 1; i++)
                    _ggLoop[i] = (_ggLoop[i - 1] + _ggLoop[i] * 2f + _ggLoop[i + 1]) * 0.25f;

            // Core Fill (groundGlowInnerFill) keeps the EDGE brighter so the band has a solid
            // glowing core instead of fading fully to nothing (fill 0 → edge fully fades, fill 1 →
            // flat-bright band).  Edge Softness = groundGlowOuterSoft (shader uses it for t≥0.5).
            float edgeT = 0.5f + (1f - Mathf.Clamp01(groundGlowInnerFill)) * 0.5f;

            // Arc length (for the end fade) + a SMOOTH per-vertex half-width clamped to the local
            // curvature radius.  The radius is measured over a WINDOW ≈ the band width — NOT adjacent
            // dense samples, whose circumradius is numerically noisy and made the width jitter
            // (blocky band).  Clamping it below the turn radius stops the band folding over itself on
            // tight bends (the streak / fan artefacts); a couple of smoothing passes finish it off.
            if (_ggWidth == null || _ggWidth.Length != K) _ggWidth = new float[K];
            float total = 0f;
            for (int i = 1; i < K; i++) total += Vector2.Distance(_ggLoop[i - 1], _ggLoop[i]);
            float avgSpacing = (K > 1) ? total / (K - 1) : Mathf.Max(1e-4f, W);
            int cw = Mathf.Clamp(Mathf.RoundToInt(W / Mathf.Max(1e-4f, avgSpacing)), 2, Mathf.Max(2, (K - 1) / 2));
            for (int i = 0; i < K; i++)
            {
                int ib = Mathf.Max(0, i - cw), jf = Mathf.Min(K - 1, i + cw);
                float wi = W;
                if (ib != i && jf != i)
                {
                    Vector2 pb = _ggLoop[ib], pc = _ggLoop[i], pf = _ggLoop[jf];
                    float a = Vector2.Distance(pc, pb);
                    float b = Vector2.Distance(pf, pc);
                    float c = Vector2.Distance(pf, pb);
                    float area2 = Mathf.Abs((pc.x - pb.x) * (pf.y - pb.y) - (pc.y - pb.y) * (pf.x - pb.x));
                    if (area2 > 1e-6f) wi = Mathf.Min(W, (a * b * c) / (2f * area2) * 0.85f);  // 0.85 × circumradius
                }
                _ggWidth[i] = wi;
            }
            for (int pass = 0; pass < 2; pass++)
                for (int i = 1; i < K - 1; i++)
                    _ggWidth[i] = (_ggWidth[i - 1] + _ggWidth[i] * 2f + _ggWidth[i + 1]) * 0.25f;

            // HOW MUCH OF THE REQUESTED WIDTH SURVIVED THE CURVATURE CLAMP.
            //
            // The clamp above is correct and must stay — a band wider than the turn radius folds over
            // itself into the streak/fan artefacts. But it is also why "Ground Glow stopped working" when
            // a Wave is switched on, and nothing said so. A wave's turn radius is R = λ² / (4π²·A), which
            // collapses as amplitude rises or wavelength shrinks, so a strong wave throttles the band to a
            // fraction of Path Width and it reads as a broken feature rather than a geometric limit.
            // Recorded here (mean achieved / requested) purely so the inspector can explain it; nothing in
            // the build reads it back.
            float wSum = 0f;
            for (int i = 0; i < K; i++) wSum += _ggWidth[i];
            _ggWidthRatio = (K > 0 && W > 1e-5f) ? Mathf.Clamp01((wSum / K) / W) : 1f;

            float fadeLen = Mathf.Max(1e-4f, Mathf.Min(W * 2.5f, total * 0.5f));
            float acc = 0f;
            for (int i = 0; i < K; i++)
            {
                if (i > 0) acc += Vector2.Distance(_ggLoop[i - 1], _ggLoop[i]);
                float endFade = Mathf.Clamp01(Mathf.Min(acc, total - acc) / fadeLen);  // 0 at each end → 1 inside
                Color cf = tint; cf.a = tint.a * endFade;

                Vector2 p    = _ggLoop[i];
                // WINDOWED tangent (over the curvature window ±cw, not just next−prev): averages out
                // the local jitter / near-duplicate crest samples so the perpendicular varies smoothly
                // and never FLIPS between neighbours — flips are what fold the band into spike triangles.
                int tb = Mathf.Max(0, i - cw), tf = Mathf.Min(K - 1, i + cw);
                Vector2 tan = _ggLoop[tf] - _ggLoop[tb];
                if (tan.sqrMagnitude < 1e-10f)
                {
                    tan = _ggLoop[Mathf.Min(K - 1, i + 1)] - _ggLoop[Mathf.Max(0, i - 1)];
                    if (tan.sqrMagnitude < 1e-10f) tan = Vector2.right;
                }
                tan.Normalize();
                Vector2 perp = new Vector2(-tan.y, tan.x);    // 90° in the ground plane
                float Wi = _ggWidth[i];
                Vector2 left  = p - perp * Wi;
                Vector2 right = p + perp * Wi;
                verts[i]       = new Vector3(left.x,  left.y,  0f);  uvs[i]       = new Vector2(0f, edgeT);  // edge
                verts[K + i]   = new Vector3(p.x,     p.y,     0f);  uvs[K + i]   = new Vector2(0f, 0.5f);   // line → brightest
                verts[2*K + i] = new Vector3(right.x, right.y, 0f);  uvs[2*K + i] = new Vector2(0f, edgeT);  // edge
                cols[i] = cols[K + i] = cols[2*K + i] = cf;
            }

            ConformGroundGlowStrip(verts, K);

            var tris = _ggTris; int ti = 0;
            float segAcc = 0f;
            for (int i = 0; i < K - 1; i++)
            {
                int ni = i + 1;
                // Dash/trail gating: emit this strip segment ONLY where a dash is currently visible at its
                // mid-point, so the floor glow reveals WITH the trail (and the un-revealed path stays dark) —
                // matching the 3D-tube dashes and the cast lights.  Un-revealed segments become degenerate
                // triangles (zero-area → render nothing) so the fixed triangle-buffer length is preserved.
                float segLen = Vector2.Distance(_ggLoop[i], _ggLoop[ni]);
                float uMid   = total > 1e-6f ? (segAcc + segLen * 0.5f) / total : 0f;
                segAcc += segLen;
                if (DashVisibleAtNormalized(uMid))
                {
                    tris[ti++] = i;      tris[ti++] = K + i;    tris[ti++] = ni;            // left band
                    tris[ti++] = ni;     tris[ti++] = K + i;    tris[ti++] = K + ni;
                    tris[ti++] = K + i;  tris[ti++] = 2*K + i;  tris[ti++] = K + ni;        // right band
                    tris[ti++] = K + ni; tris[ti++] = 2*K + i;  tris[ti++] = 2*K + ni;
                }
                else
                {
                    for (int d = 0; d < 12; d++) tris[ti++] = 0;   // no floor glow on the un-revealed path
                }
            }

            AssignGroundGlowMesh();
        }

        private void EnsureGroundGlowBuffers(int vc, int triLen)
        {
            if (_ggVerts == null || _ggVerts.Length != vc) { _ggVerts = new Vector3[vc]; _ggUvs = new Vector2[vc]; _ggCols = new Color[vc]; }
            if (_ggTris == null || _ggTris.Length != triLen) _ggTris = new int[triLen];
        }

        // Drape ground-glow verts onto the SAME surface as the line (Conform Target / Floor Layers),
        // via the shared TryConformRaw.  Runs whenever the line conforms.
        private void ConformGroundGlowVerts(Vector3[] verts, int vc)
        {
            if (!lineConform || _groundGlowGO == null) return;
            Transform gg = _groundGlowGO.transform;   // identity-parented child
            Physics.SyncTransforms();
            float lift = Mathf.Max(0.001f, groundGlowHeight);
            if (lineConform) lift = Mathf.Max(lift, ConformLiftMagnitude());   // sit coplanar with the line (see strip)
            for (int vi = 0; vi < vc; vi++)
            {
                Vector3 world = gg.TransformPoint(verts[vi]);
                if (TryConformRaw(world, out Vector3 hit, out Vector3 _n))
                    verts[vi] = gg.InverseTransformPoint(hit + Vector3.up * lift);
            }
        }

        // Conform for the path STRIP: drape the centreline onto the surface, but CLAMP each rim
        // vertex's height to within the local band half-width of its centreline.  Without this, a
        // wide band's rim drapes onto whatever's under it — including terrain far below off a slope
        // edge — and the band stretches into long thin triangles down the slope (the radial streaks).
        // Clamped, the band stays a ≤45°-tilt ribbon; ZTest Always keeps it cleanly on top.
        private void ConformGroundGlowStrip(Vector3[] verts, int K)
        {
            if (!lineConform || _groundGlowGO == null) return;
            Transform gg = _groundGlowGO.transform;
            Physics.SyncTransforms();
            float lift = Mathf.Max(0.001f, groundGlowHeight);
            // Match the LINE's clearance when it conforms: the line lifts by ConformLiftMagnitude (≥ the
            // 0.05 min floor), so without this the wash sat ~0.05 BELOW the line and looked separated.
            // Raising the wash to the same clearance keeps it coplanar with the line.  Surface Offset
            // (groundGlowHeight) still adds MORE on top if you want the wash floated higher.
            if (lineConform) lift = Mathf.Max(lift, ConformLiftMagnitude());
            // Rim height is clamped to ±band-width of the centre so a wide band can't stretch down a slope.
            for (int i = 0; i < K; i++)
            {
                Vector3 lW = gg.TransformPoint(verts[i]);
                Vector3 cW = gg.TransformPoint(verts[K + i]);
                Vector3 rW = gg.TransformPoint(verts[2 * K + i]);
                float cy = GroundY(cW);
                float wlim = Mathf.Max(0.001f, _ggWidth[i]);
                float ly = Mathf.Clamp(GroundY(lW), cy - wlim, cy + wlim) + lift;
                float ry = Mathf.Clamp(GroundY(rW), cy - wlim, cy + wlim) + lift;
                verts[i]         = gg.InverseTransformPoint(new Vector3(lW.x, ly,        lW.z));
                verts[K + i]     = gg.InverseTransformPoint(new Vector3(cW.x, cy + lift, cW.z));
                verts[2 * K + i] = gg.InverseTransformPoint(new Vector3(rW.x, ry,        rW.z));
            }
        }

        // Raycast a world point straight DOWN onto the conform surface; returns its Y (or the point's
        // own Y on a miss).
        private float GroundY(Vector3 world)
        {
            if (TryConformRaw(world, out Vector3 h, out _)) return h.y;
            return world.y;
        }

        private void AssignGroundGlowMesh()
        {
            if (_groundGlowMesh == null)
            {
                _groundGlowMesh = new Mesh { name = "VectorLine_GroundGlow", hideFlags = HideFlags.HideAndDontSave };
                _groundGlowMesh.MarkDynamic();
            }
            _groundGlowMesh.Clear();
            _groundGlowMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16; // tiny (<65k verts)
            _groundGlowMesh.vertices  = _ggVerts;
            _groundGlowMesh.uv        = _ggUvs;
            _groundGlowMesh.colors    = _ggCols;
            _groundGlowMesh.triangles = _ggTris;
            _groundGlowMesh.RecalculateBounds();
            var b = _groundGlowMesh.bounds; b.Expand(b.size.magnitude); _groundGlowMesh.bounds = b; // never frustum-cull
            _groundGlowFilter.sharedMesh = _groundGlowMesh;
            _groundGlowRenderer.enabled = true;
        }

        private void DestroyGroundGlowObject()
        {
            if (_groundGlowMesh     != null) { SafeDestroy(_groundGlowMesh);     _groundGlowMesh     = null; }
            if (_groundGlowMaterial != null) { SafeDestroy(_groundGlowMaterial); _groundGlowMaterial = null; }
            if (_groundGlowGO       != null) { SafeDestroy(_groundGlowGO);       _groundGlowGO       = null; }
            _groundGlowFilter   = null;
            _groundGlowRenderer = null;
        }

        // ── Filled interior (hole-aware) ─────────────────────────────────────
        // Fills the shape's interior like the source art in Illustrator: ALL contours of this (possibly
        // compound) element — the main polyline plus every extra sub-path — are classified even-odd, holes
        // are kept (a letter keeps its counter), and the result renders on a dedicated child object so the
        // outline / 3D tube can stack on top.  Colour follows Color/Gradient.
        private void RebuildFillMesh()
        {
            EnsureFillObject();
            EnsureFillMaterial();
            if (_fillRenderer == null || _fillFilter == null || _fillMaterial == null) { DestroyFillObject(); return; }
            _fillRenderer.sharedMaterial = _fillMaterial;

            Color fillTint = fillInheritColor
                ? ((useGradient && colorGradient != null) ? colorGradient.Evaluate(0.5f) : color)
                : fillColor;                             // fill-only colour, separate from the line
            fillTint.a *= Mathf.Clamp01(fillOpacity);    // fill-only transparency, separate from the line

            // Recolour-only FAST PATH: if the shape hasn't changed since the last triangulation (version
            // covers point edits, presets, SVG re-import; wave is excluded — it moves points without a
            // version bump), just rewrite the vertex colours.  This is what makes animating Fill Opacity
            // (or Color) per-frame cheap — no re-triangulation, no allocation.
            int shapeVer = shape != null ? shape.Version : -1;

            // The recolour fast path keys on shape.Version, which only tracks the POINT LIST.  Everything the
            // conformed fill also depends on — Surface Lift, Conform Detail, Fill Mode, Invert Region, and the
            // target's own transform — lives on the component, so none of it bumps that version.  The fill
            // therefore kept its old geometry and only rewrote colours: Surface Lift appeared to move the line
            // but not the fill, and Invert Region appeared to do nothing at all.
            int conformKey = 0;
            if (FillConformActive)
            {
                unchecked
                {
                    conformKey = ConformLiftMagnitude().GetHashCode();
                    conformKey = conformKey * 31 + conformDetail.GetHashCode();
                    conformKey = conformKey * 31 + (fillRegionInvert ? 1 : 0);
                    conformKey = conformKey * 31 + fillConformRelax;
                    conformKey = conformKey * 31 + (fillGlow ? 1 : 0);
                    conformKey = conformKey * 31 + fillGlowIntensity.GetHashCode();

                    // KEY ON THE POLYLINE ITSELF, not just on the inputs that produce it.
                    //
                    // Enumerating inputs means every new one has to be remembered here, and that has now been
                    // missed repeatedly: Surface Lift, Invert Region, and — found in this pass — Corner
                    // Rounding and Line Width, both of which reshape the polyline (fillets; the near-duplicate
                    // cull is width-scaled) while leaving this key unchanged, so the fill kept a rim that no
                    // longer matched the line.  Hashing the finished polyline catches ANY change from ANY
                    // cause, including ones added later.
                    //
                    // Strictly safe: it can only make the key change MORE often, never less, so it cannot
                    // produce stale geometry.  Cost is a few thousand int ops against a rebuild that already
                    // does a raycast per sample.  The recolour fast path still works for animating Fill
                    // Opacity / Colour, because those do not touch the polyline.
                    conformKey = conformKey * 31 + _polylineCache.Count;
                    for (int pi = 0; pi < _polylineCache.Count; pi++)
                    {
                        Vector3 pp = _polylineCache[pi];
                        conformKey = conformKey * 31 + pp.x.GetHashCode();
                        conformKey = conformKey * 31 + pp.y.GetHashCode();
                        conformKey = conformKey * 31 + pp.z.GetHashCode();
                    }
                    if (lineConformTarget != null)
                    {
                        conformKey = conformKey * 31 + lineConformTarget.position.GetHashCode();
                        conformKey = conformKey * 31 + lineConformTarget.rotation.GetHashCode();
                        conformKey = conformKey * 31 + lineConformTarget.lossyScale.GetHashCode();
                    }
                }
            }

            if (!noiseEnabled && shapeVer == _fillCachedShapeVersion && conformKey == _fillCachedConformKey &&
                _svgExtraVersion == _fillCachedExtraVersion &&
                _fillMesh != null &&
                _fillRenderer.enabled && _fillCols.Count > 0 && _fillCols.Count == _fillMesh.vertexCount)
            {
                for (int i = 0; i < _fillCols.Count; i++) _fillCols[i] = fillTint;
                _fillMesh.SetColors(_fillCols);
                return;
            }
            _fillCachedShapeVersion = int.MinValue;   // invalidated until this build completes

            // Fan-owned state must not survive into a build the fan doesn't run.  Both the glow's radial
            // coordinate and Cast Light's (ring, angle) grid are written ONLY by BuildSurfaceRegionFill; if it
            // declines and the projected fallback takes over, leftovers from a previous build describe a mesh
            // that no longer exists.  The index bounds check alone doesn't catch that — a stale index can be
            // in range and simply wrong, which would scatter the lights.
            _fillRadial.Clear();
            _fanRings = 0; _fanLoop = 0;

            // Gather every contour in local XY.  SVG fill implicitly closes open sub-paths, so all
            // contours participate as closed rings here.
            var conts = new List<List<Vector2>>(1 + _svgExtraFlatLengths.Count);
            // The polyline is no longer chamfered, so the fill and the outline share one source again.
            AddFillContour(conts, _polylineCache, 0, _polylineCache.Count);
            if (_svgExtraAnchorLengths.Count > 0 || _svgExtraLengths.Count > 0)
            {
                EnsureSvgExtraFlatCache();   // same flattened sub-paths the outline/tube render
                int off = 0;
                for (int i = 0; i < _svgExtraFlatLengths.Count; i++)
                {
                    AddFillContour(conts, _svgExtraFlat, off, _svgExtraFlatLengths[i]);
                    off += _svgExtraFlatLengths[i];
                }
            }

            EarClipTriangulator.TriangulateWithHoles(conts, _fillVerts2, _fillTris, this);
            if (_fillVerts2.Count < 3 || _fillTris.Count < 3) { _fillRenderer.enabled = false; return; }

            // CONFORMED FILL (additive).  A flat shape — or any failure in either path — leaves `conformed`
            // false and takes the original z = 0 path below unchanged.
            //   SurfaceExact (VectorShapeLine.FillSurface.cs) — the fill IS a region of the target's surface.
            //   Projected    (VectorShapeLine.FillConform.cs) — tessellate in the shape plane and drape.
            bool conformed = false;
            if (FillConformActive)
            {
                // The chart IS the conformed fill.  It was a mode while it was being proven; a three-way
                // choice for something that should just work is a worse tool.  The fan survives only as an
                // automatic fallback for the cases the chart cannot serve — no colliders on the target, or a
                // degenerate outline — where it is better than nothing and the user never has to know.
                conformed = TryBuildChartFill();
                bool chartBuilt = conformed;
                if (!conformed) conformed = BuildSurfaceRegionFill();
#if UNITY_EDITOR
                // WHICH path built the fill, on the existing Conform Debug Log toggle.  Without this the two
                // look similar enough on screen that a fill complaint cannot be aimed: the chart and the fan
                // fail differently and are fixed in different files, and guessing between them costs a cycle
                // every time.  One line, only when the toggle is on and only outside a drag.
                if (conformDebugLog && !EditorDragPreview)
                    Debug.Log(chartBuilt
                        ? $"[VSFill] CHART  {FillChartTessReport} | {FillChartMapReport}"
                        : $"[VSFill] FAN (chart declined) {FillChartReport}", this);
#endif
                if (!conformed)
                {
                    // That path writes straight into the fill buffers, so restore the flat triangulation
                    // before handing over to the projected fallback.
                    _fillVerts2.Clear(); _fillTris.Clear();
                    EarClipTriangulator.TriangulateWithHoles(conts, _fillVerts2, _fillTris, this);
                    if (_fillVerts2.Count < 3 || _fillTris.Count < 3) { _fillRenderer.enabled = false; return; }
                }
            }
            if (!conformed) conformed = FillConformActive && ConformFillGeometry(_fillVerts2, _fillTris);

            // Bounds-normalised UVs so a textured fill material maps sensibly across the whole shape.
            Vector2 mn = _fillVerts2[0], mx = _fillVerts2[0];
            for (int i = 1; i < _fillVerts2.Count; i++)
            { mn = Vector2.Min(mn, _fillVerts2[i]); mx = Vector2.Max(mx, _fillVerts2[i]); }
            Vector2 span = mx - mn;
            if (span.x < 1e-5f) span.x = 1f;
            if (span.y < 1e-5f) span.y = 1f;

            _fillVerts3.Clear(); _fillUvs.Clear(); _fillCols.Clear();
            for (int i = 0; i < _fillVerts2.Count; i++)
            {
                Vector2 p = _fillVerts2[i];
                _fillVerts3.Add(conformed ? _fillConformPos[i] : new Vector3(p.x, p.y, 0f));
                // Ground mode wants the radial band in uv.y: 0 at the centre, 0.5 on the rim (its "ring"),
                // so the brightest line falls exactly on the outline.  Otherwise keep bounds-normalised UVs
                // so a textured fill still maps sensibly.
                _fillUvs.Add(fillGlow && _fillRadial.Count == _fillVerts2.Count
                    ? new Vector2((p.x - mn.x) / span.x, _fillRadial[i] * 0.5f)
                    : new Vector2((p.x - mn.x) / span.x, (p.y - mn.y) / span.y));
                _fillCols.Add(fillTint);
            }

            // Re-evaluate the material now that the geometry (and its radial coordinate) exists.  The early
            // call above only guarantees a material to null-check against; whether the GLOW variant applies
            // depends on data this build just produced, so deciding it up front read the previous build's
            // state — which is why enabling Glow Fill appeared to need two toggles.
            EnsureFillMaterial();
            if (_fillMaterial != null) _fillRenderer.sharedMaterial = _fillMaterial;

            if (_fillMesh == null)
            {
                _fillMesh = new Mesh { name = "VectorLine_Fill", hideFlags = HideFlags.HideAndDontSave };
                _fillMesh.MarkDynamic();
            }
            _fillMesh.Clear();
            // A Mesh defaults to 16-bit indices — 65,535 vertices.  The flat fill never came close, but the
            // conformed fan emits (rings + halo + 1) x loopPts, which the clamps allow to reach ~121 x loopPts:
            // a detailed shape or a fine Conform Detail overflows it and the mesh silently corrupts.  Same
            // guard the 3D tube already uses.
            _fillMesh.indexFormat = _fillVerts3.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            _fillMesh.SetVertices(_fillVerts3);
            _fillMesh.SetUVs(0, _fillUvs);
            _fillMesh.SetColors(_fillCols);
            _fillMesh.SetTriangles(_fillTris, 0);
            // Surface normals ship with the conformed mesh so a lit fill material is possible later; the
            // default Sprites/Default fill is unlit and simply ignores them.
            if (conformed && _fillConformNrm.Count == _fillVerts3.Count) _fillMesh.SetNormals(_fillConformNrm);
            _fillMesh.RecalculateBounds();
            _fillFilter.sharedMesh = _fillMesh;
            _fillRenderer.enabled  = true;
            _fillCachedShapeVersion = shapeVer;   // arm the recolour-only fast path
            _fillCachedExtraVersion = _svgExtraVersion;
            _fillCachedConformKey   = conformKey;
        }

        // Appends one cleaned XY contour slice (dedupe + wrap-duplicate handled downstream by the
        // triangulator; this just needs >= 3 usable points).
        private static void AddFillContour(List<List<Vector2>> conts, List<Vector3> src, int off, int len)
        {
            int end = Mathf.Min(src.Count, off + len);
            if (end - off < 3) return;
            var c = new List<Vector2>(end - off);
            for (int i = off; i < end; i++) c.Add(new Vector2(src[i].x, src[i].y));
            conts.Add(c);
        }

        private void EnsureFillObject()
        {
            _fillOrphanSwept = true;   // fill is owned/re-linked from here on — no orphan sweep needed
            if (_fillGO == null)
            {
                // Reuse an existing child (survives domain reloads) before creating a new one.
                var existing = transform.Find("__Fill");
                if (existing != null)
                {
                    _fillGO       = existing.gameObject;
                    _fillFilter   = _fillGO.GetComponent<MeshFilter>()   ?? _fillGO.AddComponent<MeshFilter>();
                    _fillRenderer = _fillGO.GetComponent<MeshRenderer>() ?? _fillGO.AddComponent<MeshRenderer>();
                }
                else
                {
                    _fillGO = new GameObject("__Fill") { hideFlags = HideFlags.HideAndDontSave };
                    _fillGO.transform.SetParent(transform, false);
                    _fillFilter   = _fillGO.AddComponent<MeshFilter>();
                    _fillRenderer = _fillGO.AddComponent<MeshRenderer>();
                }
                _fillRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _fillRenderer.receiveShadows    = false;
                _fillRenderer.lightProbeUsage   = UnityEngine.Rendering.LightProbeUsage.Off;
            }
            // Deterministic "fill UNDER the outline/tube": the fill is coplanar with the line, and
            // coplanar transparent sorting is otherwise camera-angle-dependent.  sortingOrder covers the
            // 2D renderer; the material's renderQueue (set in EnsureFillMaterial) covers the 3D pass.
            _fillRenderer.sortingOrder = -1;
            _fillGO.transform.localPosition = Vector3.zero;
            _fillGO.transform.localRotation = Quaternion.identity;
            _fillGO.transform.localScale    = Vector3.one;
        }

        /// <summary>
        /// Forces the next fill rebuild to regenerate GEOMETRY rather than take the recolour-only fast path.
        ///
        /// Needed for UNDO.  A normal edit goes through a property setter or the inspector, so the cache key
        /// sees the change; an undo restores the serialized fields directly, and the rebuild that follows can
        /// find a key it considers unchanged and keep the mesh built from the PRE-undo value.  That is the
        /// stale geometry that appears after Ctrl+Z and clears as soon as anything else forces a rebuild.
        /// </summary>
        public void InvalidateFillCache()
        {
            _fillCachedShapeVersion = int.MinValue;
            _fillCachedConformKey   = int.MinValue;
            _fillRadial.Clear();
            _fanRings = 0; _fanLoop = 0;
        }

        private void EnsureFillMaterial()
        {
            // Sprites/Default: unlit, vertex-coloured, transparent — works across Built-in/URP/HDRP (the
            // same default the Renderer output uses for its filled mesh).
            // GLOWING FILL: reuse the outline's glow shader in ground mode.  It is the same additive neon look
            // as the line, and its ground branch already turns a radial uv.y into a rim-bright, centre-soft
            // gradient — which is exactly the coordinate the conformed fan produces.
            bool wantGlow = fillGlow && _fillRadial.Count > 0;
            if (wantGlow && s_glowShader == null) s_glowShader = Shader.Find("Dudy/VectorGlow");
            Shader want = wantGlow && s_glowShader != null ? s_glowShader : null;
            if (want == null)
            {
                if (s_fillShader == null) s_fillShader = Shader.Find("Sprites/Default");
                want = s_fillShader;
            }
            if (want == null) return;

            if (_fillMaterial == null || _fillMaterial.shader != want)
            {
                if (_fillMaterial != null) SafeDestroy(_fillMaterial);
                _fillMaterial = new Material(want) { hideFlags = HideFlags.HideAndDontSave };
                ConfigureMaterialForPipeline(_fillMaterial);
                // Draw just BEFORE the standard transparent queue (3000) so the additive glow outline/tube
                // always composites on top of the fill, independent of camera distance sorting.
                _fillMaterial.renderQueue = 2999;

            }
            if (wantGlow && s_glowShader != null && _fillMaterial.shader == s_glowShader)
            {
                _fillMaterial.SetFloat(k_GroundMode,      1f);
                _fillMaterial.SetFloat(k_GroundIntensity,
                    Mathf.Max(0f, glowIntensity) * Mathf.Max(0f, fillGlowIntensity));
                // Interior Wash, Halo Width / Softness / Strength were four knobs; they are now these three
                // constants, at the values they used to ship with — so anything built on the defaults looks
                // identical.  Set 0 here instead of 0.45 for a rim-only glow with an unlit interior.
                _fillMaterial.SetFloat(k_GroundInnerFill, 0.45f);
                _fillMaterial.SetFloat(k_GroundInnerSoft, 2f);        // tight core toward the centre
                // The outer band (uv.y 0.5 -> 1) is unreachable now that nothing emits halo rings, so these
                // two only keep the material deterministic rather than leaving it on shader defaults.
                _fillMaterial.SetFloat(k_GroundOuterSoft,  1.2f);
                _fillMaterial.SetFloat(k_GroundOuterBoost, 1f);
                _fillMaterial.SetFloat(k_GroundDepthFade, 0f);   // sits on the surface; no depth wash needed
                _fillMaterial.SetFloat(k_TubeMode,        0f);
                _fillMaterial.SetFloat(k_ZTest, (float)UnityEngine.Rendering.CompareFunction.LessEqual);
                bool additive = glowBlend == GlowBlend.Additive;
                _fillMaterial.SetFloat(k_SrcBlend, (float)UnityEngine.Rendering.BlendMode.One);
                _fillMaterial.SetFloat(k_DstBlend, (float)(additive
                    ? UnityEngine.Rendering.BlendMode.One
                    : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            }
        }

        private void DestroyFillObject()
        {
            _fillRadial.Clear();
            _fanRings = 0; _fanLoop = 0;
            if (_fillMesh     != null) { SafeDestroy(_fillMesh);     _fillMesh     = null; }
            if (_fillMaterial != null) { SafeDestroy(_fillMaterial); _fillMaterial = null; }
            if (_fillGO       != null) { SafeDestroy(_fillGO);       _fillGO       = null; }
            else if (!_fillOrphanSwept)
            {
                // Domain reload can orphan the hidden child before a rebuild re-links it — sweep by name ONCE
                // per reload so unchecking Filled right after a reload can't leave a stale fill rendering.
                // (Gated: this runs on every rebuild of every non-fill line, so no per-frame Find cost.)
                _fillOrphanSwept = true;
                var orphan = transform.Find("__Fill");
                if (orphan != null) SafeDestroy(orphan.gameObject);
            }
            _fillFilter   = null;
            _fillRenderer = null;
            _fillCachedShapeVersion = int.MinValue;
        }

        // ── Cast Light ────────────────────────────────────────────────────────
        /// <summary>
        /// Spills the shape's colour onto nearby characters/objects with real-time Point Lights placed
        /// along the shape — around the OUTLINE of a closed ring (lit from all sides) or along the ROUTE
        /// of an open path.  ADAPTIVE + CAPPED for mobile: the COUNT (each light = a per-object shading
        /// pass = the real cost) auto-scales to the shape's extent, so a small/short shape uses 1–2
        /// lights and a large one fills the Max-Lights budget.  Real-time lights are the ONLY way to
        /// truly light DYNAMIC objects with the glow colour (emissive lights only the shape itself;
        /// baked light is static).  Lights live on hidden children under "__CastLight"; colour = glow
        /// colour, brightness scales with Glow Intensity; on conformed terrain they lift along the
        /// surface normal so none bury in a hillside.
        /// </summary>
        /// <summary>
        /// Direction Height moves a cast light off the shape.  Surface Normal uses the TRUE normal at that
        /// spot (exact when the target's mesh is readable), so lights lift straight off a car panel, a wall
        /// or a sloped face alike — the previous radial-from-bounding-centre offset only happened to look
        /// right on a boxy target and pushed sideways on anything else.
        /// </summary>
        // Active URP asset's additional-lights per-object limit, or -1 when it can't be determined.
        // Read by REFLECTION so this assembly needs no compile-time dependency on the URP package.
        private static int s_urpLightLimit = -2;      // -2 = not queried yet, -1 = unknown
        private static bool s_warnedLightLimit;
        // PUBLIC so the inspector can show this next to the Lights control instead of only warning
        // once per domain reload in the console — a console line is gone the moment the log is
        // cleared, and this one describes a setting the user has to change in the URP asset.
        // (public, not internal: the editor is a separate assembly with no InternalsVisibleTo.)
        public static int GetUrpAdditionalLightLimit()
        {
            if (s_urpLightLimit != -2) return s_urpLightLimit;
            s_urpLightLimit = -1;
            try
            {
                var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                if (rp != null)
                {
                    var p = rp.GetType().GetProperty("maxAdditionalLightsCount");
                    if (p != null && p.PropertyType == typeof(int)) s_urpLightLimit = (int)p.GetValue(rp);
                }
            }
            catch { /* not URP, or the property moved — stay silent, the warning is only advisory */ }
            return s_urpLightLimit;
        }

        // `probe` and `targetCentre` are hoisted by the caller — see the note at the call site. Both depend
        // only on the conform target's collider bounds, never on worldPos, so computing them per light was
        // pure repetition: two full passes over every collider, per light, per rebuild.
        private Vector3 CastLightOffsetDir(Vector3 worldPos, float probe, Vector3 targetCentre)
        {
            switch (castLightAxis)
            {
                case CastLightAxis.WorldUp:      return Vector3.up;
                case CastLightAxis.WorldRight:   return Vector3.right;
                case CastLightAxis.WorldForward: return Vector3.forward;
                case CastLightAxis.ShapeForward: return -transform.forward;
                default:
                    if (lineConform && lineConformTarget != null)
                    {
                        if (NearestSurface(worldPos, probe, out _, out Vector3 n, out _) && n.sqrMagnitude > 1e-6f)
                        {
                            // NearestSurface does not guarantee the SIGN of its normal (adjacent queries can
                            // come back exactly opposite — the same ambiguity that once buried the fill).  A
                            // light lifted along an inward normal ends up INSIDE the model and lights nothing.
                            // The sample sits on the surface, so away-from-centre is a safe orientation here.
                            n = n.normalized;
                            Vector3 outward = worldPos - targetCentre;
                            if (outward.sqrMagnitude > 1e-8f && Vector3.Dot(n, outward) < 0f) n = -n;
                            return n;
                        }
                    }
                    return Vector3.up;
            }
        }

        // A light's colour must be fully opaque: a gradient's alpha fades the LINE, and feeding that alpha
        // to a Light would dim the spill twice (Unity ignores it for intensity but not for the colour tint).
        // Matches what the single-colour path has always done with `new Color(c.r, c.g, c.b, 1f)`.
        private static Color MakeOpaque(Color c) => new Color(c.r, c.g, c.b, 1f);

        private void EnsureCastLight()
        {
            int n = _polylineCache.Count;
            if (n < 2) { DestroyCastLight(); return; }

            if (_castLightGO == null)
            {
                var existing = transform.Find("__CastLight");
                if (existing != null)
                {
                    _castLightGO = existing.gameObject;
                }
                else
                {
                    _castLightGO = new GameObject("__CastLight") { hideFlags = HideFlags.HideAndDontSave };
                    _castLightGO.transform.SetParent(transform, false);
                }
                _castLightGO.transform.localPosition = Vector3.zero;
                _castLightGO.transform.localRotation = Quaternion.identity;
                _castLightGO.transform.localScale    = Vector3.one;
            }

            // World polyline + cumulative arc length + centroid + radius (light.range is world-space; the
            // polyline is LOCAL).  Reused buffers so an animated path (wave/dash) doesn't allocate.
            if (_clWorld == null || _clWorld.Length < n) { _clWorld = new Vector3[n]; _clArc = new float[n]; }
            Vector3 wc = Vector3.zero;
            for (int i = 0; i < n; i++) { _clWorld[i] = transform.TransformPoint(_polylineCache[i]); wc += _clWorld[i]; }
            wc /= n;
            float radius = 0f, length = 0f;
            _clArc[0] = 0f;
            for (int i = 0; i < n; i++)
            {
                radius = Mathf.Max(radius, Vector3.Distance(_clWorld[i], wc));
                if (i > 0) { length += Vector3.Distance(_clWorld[i - 1], _clWorld[i]); _clArc[i] = length; }
            }
            bool closedShape = shape == null || shape.IsClosed;

            // Max Lights is the EXACT number of point lights, placed evenly along the shape (clamped only
            // to a sane real-time budget).  Direct control — set N, get N.  No per-frame churn either: the
            // count only changes when you edit it, so a wave just slides the same N lights along the path.
            int want = Mathf.Clamp(castLightCount, 1, 64);

            // Match the child-light pool to `want` (Unity-null-safe; survives domain reloads).
            _castLights.Clear();
            _castLightGO.GetComponentsInChildren<Light>(true, _castLights);
            while (_castLights.Count < want)
            {
                var go = new GameObject("L" + _castLights.Count) { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(_castLightGO.transform, false);
                _castLights.Add(go.AddComponent<Light>());
            }
            while (_castLights.Count > want)
            {
                int last = _castLights.Count - 1;
                if (_castLights[last] != null) SafeDestroy(_castLights[last].gameObject);
                _castLights.RemoveAt(last);
            }

            // GRADIENT LINES SPILL THEIR OWN COLOUR, per light.
            //
            // This used to evaluate the gradient once, at 0.5, and give every light that one colour — so a
            // red-to-blue line cast uniform purple instead of red at the red end. Cast Light was the only
            // consumer doing that: AppendDashedTube already colours each ring with
            // colorGradient.Evaluate(u) using the SAME normalised-arc u this function computes, so the two
            // now agree by construction rather than by coincidence.
            //
            // `lightCol` stays the fallback and is still what a solid-colour line uses, unchanged.
            bool  useGrad  = useGradient && colorGradient != null;
            Color c        = useGrad ? colorGradient.Evaluate(0.5f) : color;
            Color lightCol = new Color(c.r, c.g, c.b, 1f);

            // A FILL-PLACED LIGHT SPILLS THE FILL'S COLOUR, not the outline's.
            //
            // "Light The Fill" puts the light on the filled AREA, so it is the fill's surface doing the
            // lighting — but the colour came from the line regardless. Fill red + Line blue meant lights
            // standing inside a red fill casting blue. Mirrors RebuildFillMesh's own resolution exactly
            // (`fillInheritColor ? line/gradient : fillColor`) so the two cannot drift.
            //
            // Inheriting is the default, and there `fillLightCol` IS `lightCol` — so this changes nothing
            // unless a separate Fill Color was deliberately set. Alpha is dropped for the same reason the
            // outline path drops it: Fill Opacity fades the SURFACE, and feeding it to a Light tints the
            // spill dark rather than dimming it.
            Color fillLightCol = fillInheritColor ? lightCol : new Color(fillColor.r, fillColor.g, fillColor.b, 1f);
            // Bounce follows the GLOW: colour = glow colour, brightness = castLightIntensity × Glow Intensity.
            float intensity = Mathf.Max(0f, castLightIntensity) * Mathf.Max(0f, glowIntensity);
            // Hold TOTAL output steady as the count changes, so raising Lights purely tightens the
            // spacing (which is what merges the separate specular hot-spots into one continuous streak)
            // instead of also making everything brighter.  Calibrated at 6 so existing setups match.
            if (castLightNormalize && want > 0) intensity *= k_CastLightRefCount / want;

            // A high count only works in FORWARD+; plain Forward silently drops everything past the URP
            // asset's per-object limit, which shows up as an uneven spill no amount of tuning fixes.
            int urpLimit = GetUrpAdditionalLightLimit();
            if (urpLimit > 0 && want > urpLimit && !s_warnedLightLimit)
            {
                s_warnedLightLimit = true;
                Debug.LogWarning($"[Dudy Vector] Cast Light is placing {want} lights, but the active URP asset's "
                    + $"Additional Lights 'Per Object Limit' is {urpLimit}. In the Forward rendering path only "
                    + $"{urpLimit} of them can affect any one object (the rest are dropped), so the spill looks "
                    + "uneven. Switch that renderer to Forward+, or raise the limit, to use this many lights.", this);
            }

            // Auto range scales so FEWER lights still cover: a closed ring reaches its centre (radius×2)
            // AND bridges the gap between sparse lights; an open path bridges ~2× its light gap; a single
            // light covers the whole ring/path.
            float h = Mathf.Max(0f, castLightHeight);
            float range;
            if (castLightRange > 0f) range = castLightRange;
            else
            {
                if (want == 1) range = closedShape ? Mathf.Max(0.1f, radius * 2f) : Mathf.Max(0.1f, length * 0.6f);
                else
                {
                    float gap = length / (closedShape ? want : (want - 1));
                    range = Mathf.Max(0.1f, closedShape ? Mathf.Max(radius * 2f, gap * 1.5f) : gap * 2f);
                }
                // A SMALL shape/layer lifted by Height needs enough range to actually REACH the floor below
                // it — otherwise the light hovers above the surface and barely lights it (the classic
                // "only the bigger shape casts" symptom). Floor the auto-range to a few × the lift.
                range = Mathf.Max(range, h * 2.5f);
            }

            // HOISTED OUT OF THE PER-LIGHT LOOP.  Both of these read the conform target's collider bounds
            // and nothing else — they do not depend on the light's position — but CastLightOffsetDir
            // recomputed them for EVERY light: ConformTargetExtent and ConformTargetCenter each walk every
            // collider and Encapsulate, so 64 lights meant 128 full bounds passes per rebuild, on a path
            // that already re-runs whenever a wave or a drag moves the shape.  Computed once here instead.
            // Only Surface Normal consults them (the four explicit axes return a constant), so the work is
            // skipped entirely for the others — `default` in that switch is exactly SurfaceNormal, since
            // every other enum value is cased.
            float clProbe = 0f;
            Vector3 clCentre = Vector3.zero;
            if (castLightAxis == CastLightAxis.SurfaceNormal && lineConform && lineConformTarget != null)
            {
                EnsureConformColliders();
                clProbe = 1.5f * ConformTargetExtent();
                if (clProbe < 1e-4f) clProbe = lineConformRayUp + lineConformRayDown;
                clCentre = ConformTargetCenter();
            }

            for (int i = 0; i < want; i++)
            {
                Light l = _castLights[i];
                if (l == null) continue;

                // 1 light → centroid (closed) / mid-path (open).  Else even arc length: AROUND the loop
                // for a closed ring (i/want, no seam duplicate), endpoints-included for an open path.
                // `u` (normalised arc position) also drives the dash-trail gating below.
                float u = (want == 1) ? 0.5f
                                      : (closedShape ? (float)i / want : (float)i / (want - 1));
                // FILLED SHAPES light the whole region: sample the conformed fill's area instead of walking
                // the outline, so the spill comes off the surface the shape covers rather than ringing its
                // edge.  Falls back to arc placement whenever there is no conformed fill to sample.
                Vector3 baseW;
                bool placedByArc, placedByFill = false;
                Vector3 fillNrmLocal = Vector3.zero;
                bool    haveFillNrm  = false;
                if (castLightFill && fillEnabled && FillConformActive &&
                    TryFillLightSample(i, want, out Vector3 fillLocal, out Vector3 fillNrm))
                {
                    baseW = transform.TransformPoint(fillLocal); placedByArc = false; placedByFill = true;
                    fillNrmLocal = fillNrm; haveFillNrm = fillNrm.sqrMagnitude > 1e-8f;
                }
                else if (want == 1)
                { baseW = closedShape ? wc : SampleWorldByArc(n, length * 0.5f); placedByArc = false; }
                else
                { baseW = SampleWorldByArc(n, u * length); placedByArc = true; }

                // On conformed terrain raise the light PERPENDICULAR to the surface (clears slopes / bumps
                // so it never buries in a hillside); off a flat / non-conform floor keep the world-up lift.
                //
                // A FILL-PLACED LIGHT ALREADY KNOWS ITS NORMAL. TryFillLightSample returns the fill vertex's
                // own normal and this discarded it (`out _`), then paid for a fresh NearestSurface query for
                // the same point. Worse than redundant: baseW is a fill vertex that the fill has ALREADY
                // lifted off the surface, so re-querying starts from a point that is not on the surface and
                // can latch onto a different nearby face.
                //
                // Safe to trust: FillConform's Pass 3 orients these deliberately — raycast normals kept as
                // outward, orientation propagated across the mesh, then a global outward-from-centre vote —
                // which is the same reference CastLightOffsetDir re-derives per point, decided better.
                // TransformDirection is the exact inverse of the InverseTransformDirection used to store
                // them, so it round-trips to the original unit world vector even under non-uniform scale.
                // Only Surface Normal may use it; the four fixed axes mean a fixed direction, by definition.
                Vector3 offsetDir;
                if (haveFillNrm && castLightAxis == CastLightAxis.SurfaceNormal)
                {
                    Vector3 wN = transform.TransformDirection(fillNrmLocal);
                    offsetDir = wN.sqrMagnitude > 1e-8f ? wN.normalized
                                                       : CastLightOffsetDir(baseW, clProbe, clCentre);
                }
                else offsetDir = CastLightOffsetDir(baseW, clProbe, clCentre);

                Vector3 worldP = baseW + offsetDir * h;
                l.transform.position = worldP;
                l.type      = LightType.Point;
                // Only a light placed BY ARC knows where it is on the gradient. A fill-placed light comes
                // from an area sample, so its `u` is an index artefact, not its position — colouring by it
                // would be arbitrary. Those keep the midpoint, which is at least neutral. `want == 1` also
                // keeps it, and lands on Evaluate(0.5) either way, so single-light setups are unchanged.
                l.color     = placedByFill      ? fillLightCol
                            : (useGrad && placedByArc) ? MakeOpaque(colorGradient.Evaluate(Mathf.Clamp01(u)))
                                                       : lightCol;
                l.intensity = intensity;
                l.range     = range;
                l.shadows   = LightShadows.None;   // mobile-friendly: no shadow pass
                // Follow the dash/trail: light this point ONLY where a dash is currently visible there, so an
                // animated Dash-Length "trail reveal" lights up progressively and the un-revealed path stays
                // dark — instead of the lights exposing the whole route.  (Dash off → every light on.)
                l.enabled   = DashVisibleAtNormalized(u);
            }
        }

        // True if a dash is visible at normalised arc position u (0..1) — used to place cast lights and to
        // gate the ground-glow strip, so it has to agree with whatever is actually DRAWING the dashes.
        // Dash off → always true.
        //
        // Which "whatever" differs by mode, and that is the whole point of the split below:
        //   • 3D TUBE — the dashes are real capped-capsule GEOMETRY (AppendDashedTube) and the shader's
        //     dash clip is switched off (_DashOn = dashEnabled && !tube3D). Geometry is the authority.
        //   • FLAT LINE — the geometry is one continuous ribbon and the FRAGMENT SHADER cuts the dashes,
        //     so the shader is the authority: frac(u * density - scroll) < dashFrac.
        //
        // The scroll term is why this matters. Dash Flow animates the shader uniform every frame without
        // rebuilding geometry, so on a flat line the visible dashes march while this function — which had
        // no notion of scroll at all — kept answering for their starting positions. Cast lights and the
        // ground glow stayed pinned where the dashes used to be. The tube branch deliberately ignores
        // scroll, because that geometry genuinely does not move.
        private bool DashVisibleAtNormalized(float u)
        {
            if (!dashEnabled) return true;
            float density  = Mathf.Clamp(dashDensity, 0.01f, 256f);
            float cycleLen = Mathf.Max(0.0001f, dashLength + dashGap);
            float dashFrac = Mathf.Clamp01(dashLength / cycleLen);
            u = Mathf.Clamp01(u);

            if (!tube3D)
            {
                // Mirrors the shader line-for-line. Mathf.Floor, not '%': HLSL frac() is x - floor(x), which
                // stays in [0,1) for a negative argument (a reversed flow) where '%' would go negative.
                float pos = u * density - _dashScrollPhase;
                return pos - Mathf.Floor(pos) < dashFrac;
            }

            int cycles = Mathf.CeilToInt(density);
            for (int k = 0; k < cycles; k++)
            {
                float u0 = k / density;
                if (u0 > u) break;                                   // dashes ordered by u; none further can contain it
                float u1 = Mathf.Min((k + dashFrac) / density, 1f);
                if (u <= u1) return true;                            // u within this dash's [u0, u1] span
            }
            return false;
        }

        // Sample the cached world polyline at a target arc length (_clArc is ascending).
        private Vector3 SampleWorldByArc(int n, float targetArc)
        {
            if (n <= 1) return _clWorld[0];
            int seg = n - 1;
            for (int k = 1; k < n; k++) { if (_clArc[k] >= targetArc) { seg = k; break; } }
            int a = seg - 1, b = seg;
            float segLen = _clArc[b] - _clArc[a];
            float t = segLen > 1e-6f ? Mathf.Clamp01((targetArc - _clArc[a]) / segLen) : 0f;
            return Vector3.Lerp(_clWorld[a], _clWorld[b], t);
        }

        private void DestroyCastLight()
        {
            if (_castLightGO != null) { SafeDestroy(_castLightGO); _castLightGO = null; }
            _castLights.Clear();
        }

        // ── Grouped compound-path SVG extras ────────────────────────────────
        // A single SVG element (e.g. one Illustrator Compound Path) can contain many sub-paths.
        // The FIRST sub-path drives this component's `shape`; the REST arrive here as bézier ANCHORS
        // and are drawn as mirrored child LineRenderers so the whole element imports as ONE layer that
        // keeps the full Line look (glow/dash/width/colour) on every sub-path.  The anchors are flattened
        // LIVE at rebuild (not baked at import), so flattener improvements apply on recompile with no
        // re-import.  Pass (null, null) to clear.  The caller is responsible for calling Rebuild().
        // ── Extra-contour access, for multi-contour editing ──────────────────────────────────
        //
        // The extras are stored FLAT — one anchor list plus a per-contour length — so the editor cannot
        // index them directly. These accessors expose them as (contour, point) without exposing the layout,
        // and they are deliberately anchor-level: the stored ShapePoints carry tangents, so a hole is fully
        // editable, not merely movable.
        //
        // Only the ANCHOR store is offered. A legacy import (pre-flattened points, no tangents) reports zero
        // editable extras rather than handing back something that cannot round-trip an edit.
        public int SvgEditableExtraCount => _svgExtraAnchors.Count > 0 ? _svgExtraAnchorLengths.Count : 0;

        public int GetSvgExtraLength(int contour)
            => (contour >= 0 && contour < SvgEditableExtraCount) ? _svgExtraAnchorLengths[contour] : 0;

        public bool GetSvgExtraClosed(int contour)
            => contour >= 0 && contour < SvgEditableExtraCount && _svgExtraClosed[contour];

        private int SvgExtraOffset(int contour)
        {
            int off = 0;
            for (int i = 0; i < contour && i < _svgExtraAnchorLengths.Count; i++) off += _svgExtraAnchorLengths[i];
            return off;
        }

        public ShapePoint GetSvgExtraPoint(int contour, int point)
        {
            int len = GetSvgExtraLength(contour);
            if (point < 0 || point >= len) return default;
            return _svgExtraAnchors[SvgExtraOffset(contour) + point];
        }

        public void SetSvgExtraPoint(int contour, int point, ShapePoint value)
        {
            int len = GetSvgExtraLength(contour);
            if (point < 0 || point >= len) return;
            _svgExtraAnchors[SvgExtraOffset(contour) + point] = value;
            _svgExtraFlatBuilt = false;   // the flattened render/fill cache no longer matches the anchors
            _svgExtraVersion++;
        }

        /// <summary>
        /// Insert an anchor into an extra contour. Needed before the editor's add-point-on-edge can work on a
        /// hole: hover/hit-testing can be made contour-aware cheaply, but clicking to add a point cannot,
        /// because InsertPoint/RemovePoint exist only on VectorShape. Converting the segment code without
        /// this would light up a hole's edge and then insert into the wrong contour.
        /// </summary>
        public bool InsertSvgExtraPoint(int contour, int atIndex, ShapePoint value)
        {
            int len = GetSvgExtraLength(contour);
            if (len <= 0 || atIndex < 0 || atIndex > len) return false;
            _svgExtraAnchors.Insert(SvgExtraOffset(contour) + atIndex, value);
            _svgExtraAnchorLengths[contour] = len + 1;
            _svgExtraFlatBuilt = false;
            _svgExtraVersion++;
            Rebuild();
            return true;
        }

        /// <summary>
        /// Remove an anchor from an extra contour. Refuses below 3 points — a closed contour with two anchors
        /// is a degenerate ring the fill cannot use as a hole, and the editor's own guard on `shape` uses the
        /// same floor.
        /// </summary>
        public bool RemoveSvgExtraPoint(int contour, int atIndex)
        {
            int len = GetSvgExtraLength(contour);
            if (len <= 3 || atIndex < 0 || atIndex >= len) return false;
            _svgExtraAnchors.RemoveAt(SvgExtraOffset(contour) + atIndex);
            _svgExtraAnchorLengths[contour] = len - 1;
            _svgExtraFlatBuilt = false;
            _svgExtraVersion++;
            Rebuild();
            return true;
        }

        /// <summary>How many contours this layer owns: the editable one in `shape`, plus its extras.</summary>
        public int SvgContourCount => 1 + _svgExtraAnchorLengths.Count;

        // SwapSvgContourToMain lived here: it moved an extra contour into `shape` so the editor's
        // single-contour handles would land on it. Composite indexing replaced that mechanism —
        // every contour is editable in place now — leaving a public method that reordered
        // serialised data for no visible effect. Removed rather than left unused; it is exactly the
        // kind of helper a later 'fix' calls again.

        public void SetSvgExtraContours(List<ShapePoint[]> contours, List<bool> closed)
        {
            _svgExtraAnchors.Clear();
            _svgExtraAnchorLengths.Clear();
            _svgExtraClosed.Clear();
            // A fresh anchor-based import supersedes any legacy baked points.
            _svgExtraPoints.Clear();
            _svgExtraLengths.Clear();
            if (contours != null)
            {
                for (int i = 0; i < contours.Count; i++)
                {
                    var c = contours[i];
                    if (c == null || c.Length < 2) continue;
                    _svgExtraAnchorLengths.Add(c.Length);
                    _svgExtraClosed.Add(closed != null && i < closed.Count && closed[i]);
                    for (int j = 0; j < c.Length; j++)
                        _svgExtraAnchors.Add(c[j]);
                }
            }
            _svgExtraFlatBuilt = false;   // force a re-flatten on the next rebuild
            _svgExtraVersion++;
        }

        // (Re)build the flattened polyline cache from the stored anchors — or fall back to legacy baked
        // points for shapes imported before anchor storage existed.  Re-runs whenever the cache is stale:
        // after import (anchors changed), a domain reload (non-serialized cache reset), or a curve-
        // resolution change — so the CURRENT flattener at the CURRENT resolution is always used without
        // re-importing.  Width/colour tweaks do NOT re-flatten (only re-chamfer), so dragging stays cheap.
        private void EnsureSvgExtraFlatCache()
        {
            int res = (shape != null) ? shape.CurveResolution : 32;
            // While conforming, the flat points are draped onto the terrain (which can move), so never serve a
            // cached copy — re-flatten + re-drape every rebuild (conform rebuilds are movement-triggered, not
            // per-frame).  Otherwise cache by curve resolution as before.
            bool conforming = lineConform && lineConformTarget != null && !pathTrajectory;
            if (!conforming && _svgExtraFlatBuilt && _svgExtraFlatRes == res) return;
            _svgExtraFlatBuilt = !conforming;   // stay "unbuilt" while conforming so it re-drapes next rebuild
            _svgExtraFlatRes   = res;
            _svgExtraFlat.Clear();
            _svgExtraFlatLengths.Clear();

            if (_svgExtraAnchorLengths.Count > 0)
            {
                if (_svgExtraTmpShape == null)
                {
                    _svgExtraTmpShape = ScriptableObject.CreateInstance<VectorShape>();
                    _svgExtraTmpShape.hideFlags = HideFlags.HideAndDontSave;
                }
                _svgExtraTmpShape.SetResolution(res);   // match the main shape's curve resolution
                int off = 0;
                for (int i = 0; i < _svgExtraAnchorLengths.Count; i++)
                {
                    int len = _svgExtraAnchorLengths[i];
                    _svgExtraSliceBuf.Clear();
                    for (int j = 0; j < len; j++)
                        _svgExtraSliceBuf.Add(_svgExtraAnchors[off + j]);
                    off += len;

                    _svgExtraTmpShape.SetPoints(_svgExtraSliceBuf);   // SetPoints COPIES → buffer reuse is safe
                    _svgExtraTmpShape.SetClosed(i < _svgExtraClosed.Count && _svgExtraClosed[i]);
                    PolylineGenerator.GenerateWithZ(_svgExtraTmpShape, _svgExtraScratch);  // scratch = temp out-buf
                    _svgExtraFlatLengths.Add(_svgExtraScratch.Count);
                    _svgExtraFlat.AddRange(_svgExtraScratch);
                }
            }
            else if (_svgExtraLengths.Count > 0)   // legacy baked points (pre-anchor imports)
            {
                _svgExtraFlat.AddRange(_svgExtraPoints);
                _svgExtraFlatLengths.AddRange(_svgExtraLengths);
            }

            // Drape the extras onto the conform surface too — the main _polylineCache is draped in Rebuild;
            // doing the extras here keeps a compound-path SVG conforming as ONE piece (without this the main
            // sat on the terrain while the extras stayed flat, and the 3D tube spiked between them).
            if (conforming && _svgExtraFlat.Count > 0)
            {
                Physics.SyncTransforms();   // flush poses so the raycasts hit the current collider positions
                for (int k = 0; k < _svgExtraFlat.Count; k++)
                {
                    Vector3 world = transform.TransformPoint(_svgExtraFlat[k]);
                    if (TryConformPoint(world, out Vector3 surf))
                        _svgExtraFlat[k] = transform.InverseTransformPoint(surf);
                }
            }
        }

        private void RebuildSvgExtraLines()
        {
            // 3D Tube takes over: the extras are swept into the combined tube mesh (RebuildTubeMesh),
            // so don't ALSO draw them as flat LineRenderers — just hide the LineRenderer children.
            if (tube3D)
            {
                if (_svgExtraGO != null) { SafeDestroy(_svgExtraGO); _svgExtraGO = null; _svgExtraLR.Clear(); }
                return;
            }

            EnsureSvgExtraFlatCache();
            int extra = _svgExtraFlatLengths.Count;
            if (extra == 0)
            {
                if (_svgExtraGO != null) { SafeDestroy(_svgExtraGO); _svgExtraGO = null; _svgExtraLR.Clear(); }
                return;
            }
            if (_lineRenderer == null) return;   // need the main renderer as the mirror template

            if (_svgExtraGO == null)
            {
                _svgExtraGO = new GameObject("__SvgExtra") { hideFlags = HideFlags.HideAndDontSave };
                _svgExtraGO.transform.SetParent(transform, false);
                _svgExtraLR.Clear();
            }

            // Pool the child LineRenderers to match the sub-path count (created once, reused).
            while (_svgExtraLR.Count < extra)
            {
                var go = new GameObject("__SvgExtraLine") { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(_svgExtraGO.transform, false);
                _svgExtraLR.Add(go.AddComponent<LineRenderer>());
            }
            for (int i = _svgExtraLR.Count - 1; i >= extra; i--)
            {
                if (_svgExtraLR[i] != null) SafeDestroy(_svgExtraLR[i].gameObject);
                _svgExtraLR.RemoveAt(i);
            }

            int offset = 0;
            for (int i = 0; i < extra; i++)
            {
                int len = _svgExtraFlatLengths[i];
                var lr  = _svgExtraLR[i];
                if (lr == null) { offset += len; continue; }

                // Mirror the main LineRenderer's look so every sub-path matches the layer exactly.
                lr.sharedMaterial    = _lineRenderer.sharedMaterial;
                lr.widthMultiplier   = _lineRenderer.widthMultiplier;
                lr.widthCurve        = _lineRenderer.widthCurve;
                lr.colorGradient     = _lineRenderer.colorGradient;
                lr.numCapVertices    = _lineRenderer.numCapVertices;
                lr.textureMode       = _lineRenderer.textureMode;
                lr.alignment         = _lineRenderer.alignment;
                lr.shadowCastingMode = _lineRenderer.shadowCastingMode;
                lr.receiveShadows    = _lineRenderer.receiveShadows;
                lr.sortingLayerID    = _lineRenderer.sortingLayerID;
                lr.sortingOrder      = _lineRenderer.sortingOrder;
                lr.useWorldSpace     = false;
                // Closed contours are ALREADY self-closed by GenerateWithZ (the wrap segment ends
                // at the start point, so last == first) — exactly like the main shape, which uses
                // loop=false.  Setting loop=true here would add a degenerate zero-length segment AND
                // render the seam as a sharp un-rounded notch (Unity's loop-join skips numCornerVertices).
                lr.loop    = false;
                // When the layer is a 3D tube the main flat LineRenderer is hidden (a tube mesh takes
                // over); hide the flat extras too so a tube'd compound layer isn't one tube + N ribbons.
                lr.enabled = !tube3D;

                int n = (offset + len <= _svgExtraFlat.Count) ? len : Mathf.Max(0, _svgExtraFlat.Count - offset);
                ChamferExtraSlice(offset, n);   // cap miter spikes at sharp tips, same as the main contour
                int m = _svgExtraScratch.Count;
                lr.numCornerVertices = SafeCornerVerts(m);   // per-contour, so a large sub-path stays under the vertex limit
                lr.positionCount = m;
                for (int j = 0; j < m; j++)
                    lr.SetPosition(j, _svgExtraScratch[j]);

                offset += len;
            }
        }

        private void DestroySvgExtraLines()
        {
            if (_svgExtraGO != null) { SafeDestroy(_svgExtraGO); _svgExtraGO = null; }
            _svgExtraLR.Clear();
            if (_svgExtraTmpShape != null) { SafeDestroy(_svgExtraTmpShape); _svgExtraTmpShape = null; }
            _svgExtraFlat.Clear();
            _svgExtraFlatLengths.Clear();
            _svgExtraFlatBuilt = false;   // force a re-flatten (with current code) on the next rebuild
        }

#if UNITY_EDITOR
        // Scene gizmo (when selected with Cast Light on): a dot at each real Point Light + a faint
        // sphere of its RANGE, so you can SEE the lights are placed along the shape — they're hidden
        // objects.  If you see the spheres but objects aren't lit, it's URP culling (see Cast Light
        // help), not a placement bug.
        /// <summary>Set by the shape editor while Edit Shape is active. These range spheres are drawn in the
        /// shape's own colour and land exactly on top of the points being edited, so they are suppressed
        /// there. (They are OUR gizmos — unticking "Light" in the Gizmos dropdown has no effect on them,
        /// which is what made them look like Unity's.)</summary>
        public static bool SuppressCastLightGizmos;
#endif

        // The members below are USED by the runtime rebuild pipeline (conform, fill, cast light), so they
        // must compile in player builds too. EditorDragPreview is only ever SET by the editor drag handler;
        // in a player it stays false, which selects the full-quality path everywhere it is checked.
        /// <summary>
        /// Set by the shape editor WHILE a point is being dragged.  The line itself is cheap to re-drape, but
        /// three stages are not, and none of them needs to be correct mid-drag:
        ///   • RefineDrapeAtBridges  — a raycast per SEGMENT on top of the drape's per-sample one
        ///   • the conformed fill    — thousands of closest-point queries for the fan
        ///   • Cast Light            — re-placing real-time lights
        /// Skipping them lets the outline follow the cursor at full rate instead of the whole pipeline
        /// running per mouse-move; the editor fires one full rebuild on release, so the end state is
        /// identical.  Nothing is DESTROYED while skipping — the previous fill/lights simply stay put.
        /// </summary>
        public static bool EditorDragPreview;


        public int OutlineCuspCount { get; private set; }
        public int OutlineCuspWorstIndex { get; private set; }

        /// <summary>
        /// Conform sample spacing, COARSENED while a point is being dragged.
        ///
        /// This is the one lever that actually reduces work rather than deferring it, and it cuts both hot
        /// paths from a single number: the drape does one raycast per sample (475 of them at detail 0.1),
        /// and the fill fan is rings x rim-points where BOTH scale with the same spacing — so 2.5x coarser
        /// is ~2.5x fewer raycasts and roughly 6x fewer fan vertices (≈6,200 -> ≈1,000).
        ///
        /// The line hugs the surface slightly less tightly mid-drag; releasing fires a full-quality rebuild
        /// (DragReleaseTick), so the committed geometry is bit-identical to what it would have been.
        /// </summary>
        private float EffectiveConformDetail
        {
            get
            {
                float d = conformDetail > 0f ? Mathf.Clamp(conformDetail, 0.01f, 5f) : 0.1f;
#if UNITY_EDITOR
                // 2.5x, NOT more.  A flat triangle spanning a curved surface sags below it by about
                // s^2/(8R) between its vertices.  At 2.5x (step 0.25 on a unit-radius target) that is
                // ~0.008 — comfortably under a typical 0.02 Surface Lift.  At 4x it reaches ~0.020, i.e.
                // the lift itself, and the model pokes through the middle of every fan quad as black
                // islands.  The vertices are still exactly on the surface; it is the span between them
                // that sinks.  Raising this again needs the lift raised with it, by that same formula.
                if (EditorDragPreview) d *= 2.5f;
#endif
                return d;
            }
        }
#if UNITY_EDITOR
        // s_lineMs was here too: a third timing bucket that was reset every report but never accumulated
        // anywhere, so it always read 0. Removed rather than wired up — conform and fill are the two costs
        // the [VSCost] line is actually used to compare.
        private static double s_conformMs, s_conformMsMax, s_fillMs; private static int s_conformSamples;
#endif

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (SuppressCastLightGizmos) return;
            if (!castLight) return;
            var clGO = transform.Find("__CastLight");
            if (clGO == null) return;
            Color cc = (useGradient && colorGradient != null) ? colorGradient.Evaluate(0.5f) : color;
            _gizmoLights.Clear();
            clGO.GetComponentsInChildren<Light>(true, _gizmoLights);   // non-allocating overload (editor gizmo runs every frame while selected)
            for (int i = 0; i < _gizmoLights.Count; i++)
            {
                var l = _gizmoLights[i];
                if (l == null) continue;
                Gizmos.color = new Color(cc.r, cc.g, cc.b, 0.9f);
                Gizmos.DrawWireSphere(l.transform.position, 0.08f);     // the light position
                Gizmos.color = new Color(cc.r, cc.g, cc.b, 0.18f);
                Gizmos.DrawWireSphere(l.transform.position, l.range);   // its reach
            }
        }
        private readonly List<Light> _gizmoLights = new List<Light>();
#endif

        // ── Helpers ──────────────────────────────────────────────────────────
        private void EnsureMaterial()
        {
            if (_lineRenderer == null) return;
            if (s_defaultShader == null) s_defaultShader = FindDefaultShader();

            if (glowEnabled || tube3D)
            {
                // VectorGlow.shader — self-contained additive neon glow (URP/HDRP/Built-in).
                // Used for flat glow lines AND 3D tubes (tube uses the fresnel path).
                // If dashEnabled is also on, the glow is clipped into dashes.
                if (s_glowShader == null) s_glowShader = Shader.Find("Dudy/VectorGlow");
                var glowShader = s_glowShader != null ? s_glowShader : s_defaultShader;
                if (glowShader == null) return;

                // Tear down the other auto-materials when switching into glow mode.
                if (_autoMaterial != null) { SafeDestroy(_autoMaterial); _autoMaterial = null; }
                if (_dashMaterial != null)
                {
                    if (_lineRenderer.sharedMaterial == _dashMaterial) _lineRenderer.sharedMaterial = null;
                    SafeDestroy(_dashMaterial); _dashMaterial = null;
                }

                if (_glowMaterial == null || _glowMaterial.shader != glowShader)
                {
                    if (_glowMaterial != null) SafeDestroy(_glowMaterial);
                    _glowMaterial = new Material(glowShader) { hideFlags = HideFlags.HideAndDontSave };
                    ConfigureMaterialForPipeline(_glowMaterial);
                }

                // Cheap SetFloat every call — drives keyframe animation through
                // OnDidApplyAnimationProperties → Rebuild() → here.
                // Glow Intensity modulates the colour. With glow OFF it is not a value the user has tuned for
                // this purpose, and a low or zero one would leave the tube dim or black. Show it at full
                // strength instead; when glow IS on, the setting applies exactly as before.
                _glowMaterial.SetFloat(k_GlowIntensity,
                    glowEnabled ? Mathf.Max(0f, glowIntensity) : 1f);
                _glowMaterial.SetFloat(k_GlowFalloff,   Mathf.Max(0.01f, glowFalloff));
                _glowMaterial.SetFloat(k_CoreBoost,     Mathf.Clamp01(glowCoreBoost));
                _glowMaterial.SetFloat(k_HaloStrength,  Mathf.Clamp(glowHalo, 0f, 2f));
                _glowMaterial.SetFloat(k_HaloWidth,     Mathf.Clamp(glowHaloWidth, 0.05f, 1f));
                _glowMaterial.SetFloat(k_TubeMode,      tube3D ? 1f : 0f);
                _glowMaterial.SetFloat(k_GroundMode,    0f);                       // ring material is never ground mode
                _glowMaterial.SetFloat(k_DashSoftCap,   Mathf.Clamp(dashSoftCap, 0f, 0.5f));
                _glowMaterial.SetFloat(k_ZTest,         (float)UnityEngine.Rendering.CompareFunction.LessEqual); // ring respects depth

                // Blend mode — output is premultiplied (col·a), so:
                //   Additive     = One, One               (neon accumulation on dark scenes)
                //   AlphaBlended = One, OneMinusSrcAlpha   (premultiplied alpha, behaves on bright bg)
                //
                // A TUBE ALONE MUST NOT IMPLY NEON.  This branch is entered for `glowEnabled || tube3D`, so a
                // tube with glow OFF was still getting Additive — and additive BLACK contributes exactly
                // zero. An imported SVG's colour comes from its fill, which is usually black, so ticking 3D
                // Tube made the layer vanish: the geometry was built correctly and then blended to nothing.
                // (ApplySvgImportLook also zeroes GlowCoreBoost, removing the white core that would have hinted
                // something was there.) With glow off the tube shows its own colour instead.
                bool neonAdditive = glowEnabled && glowBlend == GlowBlend.Additive;
                _glowMaterial.SetFloat(k_SrcBlend, (float)UnityEngine.Rendering.BlendMode.One);
                _glowMaterial.SetFloat(k_DstBlend, (float)(neonAdditive
                    ? UnityEngine.Rendering.BlendMode.One
                    : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));

                // Dash sub-pattern (only clipped when dashEnabled is also ticked).
                // For a 3D tube the dashes are real CAPPED CAPSULE geometry (see
                // AppendDashedTube), so the shader's dash-clip must stay OFF — otherwise
                // it would also clip the capsules open again. Flat lines still clip in-shader.
                _glowMaterial.SetFloat(k_DashOn,      (dashEnabled && !tube3D) ? 1f : 0f);
                _glowMaterial.SetFloat(k_DashLength,  Mathf.Max(0.001f, dashLength));   // clamp like the setters — animation/inspector bypass them
                _glowMaterial.SetFloat(k_DashGap,     Mathf.Max(0.001f, dashGap));
                _glowMaterial.SetFloat(k_DashDensity, Mathf.Clamp(dashDensity, 0.01f, 256f));

                _lineRenderer.sharedMaterial = _glowMaterial;
                _lineRenderer.textureMode    = LineTextureMode.Stretch;
                return;
            }

            // Tear down the glow material when glow is switched off.
            if (_glowMaterial != null)
            {
                if (_lineRenderer.sharedMaterial == _glowMaterial) _lineRenderer.sharedMaterial = null;
                SafeDestroy(_glowMaterial); _glowMaterial = null;
            }

            if (dashEnabled)
            {
                // VectorDash.shader has SubShaders for URP, HDRP, and Built-in RP;
                // Unity automatically picks the right one for the active pipeline.
                if (s_dashShader == null) s_dashShader = Shader.Find("Dudy/VectorDash");
                var shader = s_dashShader != null ? s_dashShader : s_defaultShader;
                if (shader == null) return;

                // Tear down the plain material when switching into dash mode.
                if (_autoMaterial != null) { SafeDestroy(_autoMaterial); _autoMaterial = null; }

                // Create the dash material once; afterwards just update the three floats.
                // No Texture2D is ever created — the dash pattern is computed on the GPU.
                if (_dashMaterial == null)
                {
                    _dashMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    ConfigureMaterialForPipeline(_dashMaterial);
                }

                // Push current parameter values every call — cheap SetFloat, no allocation.
                // This is what makes keyframe animation work: OnDidApplyAnimationProperties
                // calls Rebuild() → EnsureMaterial() → the new animated values land here.
                _dashMaterial.SetFloat(k_DashLength,  Mathf.Max(0.001f, dashLength));   // clamp like the setters — animation/inspector bypass them
                _dashMaterial.SetFloat(k_DashGap,     Mathf.Max(0.001f, dashGap));
                _dashMaterial.SetFloat(k_DashDensity, Mathf.Clamp(dashDensity, 0.01f, 256f));

                _lineRenderer.sharedMaterial = _dashMaterial;
                // Stretch: UV.x goes 0→1 across the whole path (normalised), so each vertex
                // keeps its relative UV position while the shape morphs — dashes don't slide.
                _lineRenderer.textureMode = LineTextureMode.Stretch;
            }
            else
            {
                // Tear down dash material when switching back to solid mode.
                if (_dashMaterial != null)
                {
                    if (_lineRenderer.sharedMaterial == _dashMaterial)
                        _lineRenderer.sharedMaterial = null;
                    SafeDestroy(_dashMaterial); _dashMaterial = null;
                }

                if (s_defaultShader == null) return;
                if (_lineRenderer.sharedMaterial == null)
                {
                    _autoMaterial = new Material(s_defaultShader) { hideFlags = HideFlags.HideAndDontSave };
                    ConfigureMaterialForPipeline(_autoMaterial);
                    _lineRenderer.sharedMaterial = _autoMaterial;
                }
                _lineRenderer.textureMode = LineTextureMode.Stretch;
            }
        }

        private void UpdateAppearance()
        {
            if (_lineRenderer == null) return;
            _lineRenderer.startWidth = _lineRenderer.endWidth = lineWidth;

            // Billboard vs flat: View keeps the line camera-facing (visible from every
            // angle); TransformZ lays it flat in the object's local plane (ground-decal
            // look that foreshortens and vanishes when viewed perfectly edge-on).
            // Respect Face Camera: ON = View (billboards toward the camera); OFF = TransformZ, which for
            // a path object (rotated flat to the ground) lays the ribbon FLAT in the ground plane so it
            // doesn't rotate / change angle as the camera orbits.  (A flat ribbon on a steep slope can
            // graze edge-on; the conform lift keeps a thin line clear, and you can enable Face Camera if
            // you'd rather it always face you.)
            //
            // FORCED ON while draping a PROP.  TransformZ points every quad along ONE axis — the object's
            // Z — which is exactly what makes the ground-decal look work on a roughly flat path.  A shape
            // wrapped around a prop has segments facing every direction, and no single plane follows a
            // sphere, so the sideways ones go edge-on and thin out or vanish.  In Shape Forward the flat
            // option is not a style, it is a broken picture, so the setting is ignored here and hidden in
            // the inspector rather than left available to be got wrong.  Ground mode keeps the choice.
            bool drapingProp = ConformActive() && conformDirection == ConformDir.ShapeForward;
            _lineRenderer.alignment = (faceCamera || drapingProp)
                ? LineAlignment.View : LineAlignment.TransformZ;

            // HDRP/Unlit ignores per-vertex COLOR input, so vertex-colour gradients are
            // silently lost.  As a fallback, push the average gradient colour (or the
            // solid colour) into the material's _UnlitColor property so HDRP users at
            // least get a sensibly tinted line instead of a white one.
            //
            // NOTE: PushMaterialColor is intentionally NOT called on _dashMaterial.
            // VectorDash.shader is our own custom shader that reads vertex colours
            // correctly in all three pipelines (via IN.color * _Color in the vertex
            // stage).  The LineRenderer's colorGradient already supplies the right
            // per-vertex colour, so _Color should remain white (1,1,1,1) — applying
            // PushMaterialColor would double-multiply the colour (vertex_color × _Color)
            // and make the dashes invisible or heavily tinted.
            PushMaterialColor(_autoMaterial);

            if (useGradient && colorGradient != null)
            {
                // Assign the gradient — LineRenderer maps it from start vertex to end vertex.
                // When gradientLoop is on, we derive a version whose endpoint key matches
                // the start key so closed shapes blend back seamlessly with no visible seam.
                _lineRenderer.colorGradient = gradientLoop
                    ? BuildLoopedGradient(colorGradient)
                    : colorGradient;
            }
            else
            {
                // Solid colour: explicitly replace colorGradient with a flat 2-key gradient.
                // Simply setting startColor/endColor is not enough — any previously assigned
                // multi-key gradient stays resident on the LineRenderer and keeps rendering.
                // Mobile: reuse one persistent Gradient + key arrays (mutated in place) so an
                // animated solid-colour line allocates nothing here.  LineRenderer.colorGradient
                // copies the keys into native storage, so reusing the same instance is safe.
                if (_flatGradient == null) _flatGradient = new Gradient();
                _flatCK[0] = new GradientColorKey(color, 0f);
                _flatCK[1] = new GradientColorKey(color, 1f);
                _flatAK[0] = new GradientAlphaKey(color.a, 0f);
                _flatAK[1] = new GradientAlphaKey(color.a, 1f);
                _flatGradient.SetKeys(_flatCK, _flatAK);
                _lineRenderer.colorGradient = _flatGradient;
            }
        }

        /// <summary>
        /// Returns a copy of <paramref name="src"/> whose key at t=1 is forced to the
        /// same colour and alpha as the key at t=0, so the gradient loops seamlessly.
        /// Any existing keys at t ≥ 0.99 are discarded and replaced with this anchor key.
        /// </summary>
        private static Gradient BuildLoopedGradient(Gradient src)
        {
            Color startSample = src.Evaluate(0f); // full RGBA at path start

            // ── Colour keys ──────────────────────────────────────────────────
            var srcCK = src.colorKeys;
            int  cc   = 0;
            for (int i = 0; i < srcCK.Length; i++)
                if (srcCK[i].time < 0.99f) cc++;

            var newCK = new GradientColorKey[cc + 1];
            int j = 0;
            for (int i = 0; i < srcCK.Length; i++)
                if (srcCK[i].time < 0.99f) newCK[j++] = srcCK[i];
            newCK[j] = new GradientColorKey(
                new Color(startSample.r, startSample.g, startSample.b), 1f);

            // ── Alpha keys ───────────────────────────────────────────────────
            var srcAK = src.alphaKeys;
            int  ac   = 0;
            for (int i = 0; i < srcAK.Length; i++)
                if (srcAK[i].time < 0.99f) ac++;

            var newAK = new GradientAlphaKey[ac + 1];
            j = 0;
            for (int i = 0; i < srcAK.Length; i++)
                if (srcAK[i].time < 0.99f) newAK[j++] = srcAK[i];
            newAK[j] = new GradientAlphaKey(startSample.a, 1f);

            var looped = new Gradient();
            looped.SetKeys(newCK, newAK);
            looped.mode = src.mode;
            return looped;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            // Build the baked particle / tube mesh IMMEDIATELY rather than waiting for the
            // deferred LateUpdate rebuild.  The baked mesh is HideAndDontSave (never saved
            // to the scene), so at scene-load / Play-start the MeshFilter's sharedMesh is
            // null — and a ParticleSystem emitting from it (Shape = Mesh Renderer) samples
            // that null mesh on frame 0, logging "trying to spawn on a mesh with zero
            // surface area" on every load/play/recompile.  Building here closes that race.
            // Rebuild NOW, not just queued.  This used to be conditional on a baked mesh being needed;
            // everything else waited for LateUpdate, which is what left Line Width (and the rest of the
            // appearance) stale after a disable/enable until something poked the component.  Rebuild()
            // calls MarkRebuilt(), so the queued one is consumed rather than run a second time — the cost
            // is the same rebuild, moved earlier.
            if (shape != null) Rebuild();
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            // Sync the path flag on init: a shape that already uses markers or a trajectory IS a path, so
            // unlock its controls (also migrates shapes authored before this flag existed).  Only ever raises.
            if (!pathConfigured && (markersEnabled || pathTrajectory)) pathConfigured = true;

            // CAST LIGHT: make the stored value match the value that is actually used.
            //
            // The property setters clamp, but the inspector writes the SerializedProperty directly and
            // animation writes the field — both bypass them, which is why EnsureCastLight re-clamps at the
            // use site. That kept it safe but not honest: the field could read 500 Lights while 64 were
            // placed, or a negative Height while the lights sat flush on the line (h = Max(0, height)).
            // A control that displays a number it does not use is the same trap as a control that does
            // nothing. Clamping here snaps the field to what is rendering, without changing any output.
            castLightCount     = Mathf.Clamp(castLightCount, 1, 64);
            castLightIntensity = Mathf.Max(0f, castLightIntensity);
            castLightRange     = Mathf.Max(0f, castLightRange);
            castLightHeight    = Mathf.Max(0f, castLightHeight);

            // WAVE: same reasoning. Wavelength 0 would make k = 2π/λ infinite, so both use sites already
            // clamp it — but the field could still sit at 0 (or negative) and read as a setting that does
            // something. Random is fed to Mathf.Lerp, which clamps internally, so 5 has always behaved as 1.
            noiseWavelength = Mathf.Max(0.0001f, noiseWavelength);
            noiseRandom     = Mathf.Clamp01(noiseRandom);

            // DASH: the same clamps the setters apply — and here they are load-bearing, not cosmetic.
            //
            // Dash Length 0 makes dashFrac 0, and dashFrac 0 makes EVERYTHING dash-gated vanish at once:
            // the shader clips every fragment of a flat line, AppendDashedTube skips every cycle so a 3D
            // tube sweeps to no geometry ("3D Tube produced no geometry"), the ground-glow strip collapses
            // every triangle to index 0, and every cast light switches off. Four features failing together
            // with no shared explanation — and the setter's Mathf.Max(0.001f, …) never ran, because the
            // inspector writes the SerializedProperty directly.
            dashLength  = Mathf.Max(0.001f, dashLength);
            dashGap     = Mathf.Max(0.001f, dashGap);
            dashDensity = Mathf.Clamp(dashDensity, 0.01f, 256f);
            dashSoftCap = Mathf.Clamp(dashSoftCap, 0f, 0.5f);

            _conformColliders = null;
            UpdateAppearance();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            // Hide the tube renderer before destroying its material so it doesn't flash
            // a missing-material (magenta) tube while the component is disabled.
            if (_particleMeshRenderer != null)
            {
                _particleMeshRenderer.enabled        = false;
                _particleMeshRenderer.sharedMaterial = null;
            }
            SafeDestroy(_autoMaterial); _autoMaterial = null;
            SafeDestroy(_dashMaterial); _dashMaterial = null;
            SafeDestroy(_glowMaterial); _glowMaterial = null;
            // Ground glow / fill live on separate child GOs — destroy the whole children.
            DestroyGroundGlowObject();
            DestroyFillObject();
            DestroyCastLight();
            DestroyPathMarkers();
            DestroySvgExtraLines();
        }

        private void OnDestroy()
        {
            // _particleMeshFilter and _particleMeshRenderer are components on THIS
            // same GameObject.  When Unity destroys the GO (e.g. scene unload or the
            // Asset Store Validator opening a scene) it destroys all its components
            // automatically.  Calling DestroyImmediate on them here would destroy them
            // a second time and throw "Destroying object multiple times" warnings.
            //
            // Only the standalone Mesh asset (HideAndDontSave) needs explicit cleanup —
            // it is not a component and will not be collected by the GO destruction.
            if (_particleMesh != null) { SafeDestroy(_particleMesh); _particleMesh = null; }
            // Null the references so DestroyParticleComponents (if ever called after
            // this point) is a no-op.
            _particleMeshFilter   = null;
            _particleMeshRenderer = null;

            // Ground glow / fill are on SEPARATE child GameObjects (not this GO), so they must be
            // destroyed explicitly when only the component is removed (e.g. output-mode
            // switch).  SafeDestroy's null-check handles the case where the parent GO is
            // being destroyed and Unity already collected the child.
            DestroyGroundGlowObject();
            DestroyFillObject();
            DestroyCastLight();
            DestroyPathMarkers();
            DestroySvgExtraLines();
        }
    }
}
