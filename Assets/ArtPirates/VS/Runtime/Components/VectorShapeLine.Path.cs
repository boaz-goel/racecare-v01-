using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    // Path / navigation features of the Line output — a movement-path "preview line":
    // feed it world-space waypoints (manually, or at runtime from NavMesh / A* / click-to-move)
    // and it becomes a smooth open curve with built-in ground markers.  Lives on the SAME
    // VectorShapeLine component (no extra component to add).  Pairs with Conform To Surface +
    // Dash Flow (in the main file) and the "Configure As Path" one-click setup.
    public partial class VectorShapeLine
    {
        // ── Inspector settings (serialized as part of VectorShapeLine) ────────
        [SerializeField] private bool      pathSmooth          = false; // Catmull-Rom curve through waypoints (path mode)
        // Corner rounding: 0 = hard corners (straight segments), 1 = full Catmull-Rom round.  The path
        // is built as a lerp between the straight route and a Catmull spline through the SAME waypoints,
        // so the line is ALWAYS pinned to the waypoint markers (both coincide there) — it just rounds
        // the corners in between, with dense subdivision so the round reads smooth.  Smooth Curve = a
        // shortcut for full rounding (= 1).
        [Range(0f, 1f)]
        [SerializeField] private float     pathSmoothing       = 0f;
        [SerializeField] private bool      markersEnabled      = false;
        [SerializeField] private bool      markersInherit      = true;  // markers take the line Color
        [SerializeField] private Color     markersColor        = new Color(0.3f, 0.8f, 1f, 1f);
        [SerializeField] private float     markersSize         = 0.12f; // world radius of waypoint rings
        [SerializeField] private float     markersLift         = 0f;    // default: markers sit ON the line (raise to clear z-fighting)
        [SerializeField] private bool      markersEndpointDots = true;  // filled dot at start + end (open paths)

        // TRUE once Configure As Path is pressed (and migrated on init for shapes that already use markers /
        // trajectory).  Gates the Trajectory Arc + Show Markers inspector controls so they stay disabled until
        // a shape is actually made a path; Reset Shape & Transform clears it (a fresh shape isn't a path).
        [SerializeField, HideInInspector] private bool pathConfigured = false;

        // ── Projectile Trajectory (throw / lob arc) ──────────────────────────
        // A ballistic ARC instead of a waypoint path: flies through the AIR (not draped) from this
        // object's position to a TARGET, with a controllable Arc Height — reuses dash + glow + markers.
        [SerializeField] private bool      pathTrajectory       = false;
        [SerializeField] private Transform trajectoryTarget;                                 // landing point (world); null → use the local offset
        [SerializeField] private Vector3   trajectoryTargetLocal = new Vector3(4f, 0f, 0f);  // fallback target in this object's LOCAL space
        [SerializeField] private float     trajectoryArcHeight  = 2f;     // peak height above the start→target chord
        [Range(8, 160)]
        [SerializeField] private int       trajectoryResolution  = 48;    // samples along the arc
        [SerializeField] private bool      trajectoryGroundLand  = true;  // raycast to land ON the ground (Conform Target / Floor Layers) + drop a landing ring
        [System.NonSerialized] private Vector3  _trajectoryLanding;            // computed world landing point
        [System.NonSerialized] private bool     _trajectoryLanded;            // true if the arc actually hit a surface

        // ── Runtime state ────────────────────────────────────────────────────
        private readonly List<Vector3>    _pathLocal = new List<Vector3>(32);
        private readonly List<ShapePoint> _pathPts   = new List<ShapePoint>(32);
        private GameObject _markersGO;
        private Material   _markerMat;
        private readonly List<GameObject> _ringPool = new List<GameObject>();
        private readonly List<GameObject> _dotPool  = new List<GameObject>();
        private MaterialPropertyBlock _markerMpb;
        private static Mesh   s_markerRing, s_markerDot;
        private static Shader s_markerShader;
        private static readonly int k_MarkerColor = Shader.PropertyToID("_Color");

        // ── Public scripting API ─────────────────────────────────────────────
        public bool PathSmooth     { get => pathSmooth;     set { pathSmooth = value; Rebuild(); } }
        public float PathSmoothing { get => pathSmoothing;  set { pathSmoothing = Mathf.Clamp01(value); Rebuild(); } }
        public bool MarkersEnabled { get => markersEnabled; set { markersEnabled = value; Rebuild(); } }
        public bool PathConfigured => pathConfigured;   // true once Configure As Path ran (gates the path UI)
        public int  PathPointCount => shape != null ? shape.PointCount : 0;

        // ── Trajectory scripting API ─────────────────────────────────────────
        public bool  PathTrajectory      { get => pathTrajectory;      set { pathTrajectory = value;          Rebuild(); } }
        public float TrajectoryArcHeight { get => trajectoryArcHeight; set { trajectoryArcHeight = value;     Rebuild(); } }
        /// <summary>World point where the arc lands (its end / ground hit).  Valid after a rebuild.</summary>
        public Vector3        TrajectoryLandingPoint => _trajectoryLanding;
        /// <summary>True when Land On Ground actually hit a surface under the target (vs no collider).</summary>
        public bool           TrajectoryLanded       => _trajectoryLanded;

        /// <summary>Point the lob at a WORLD target (launch point = this object's position).  Call it as
        /// the target moves; read TrajectoryLandingPoint for the (ground-snapped) landing.</summary>
        public void SetTrajectoryTarget(Vector3 worldTarget)
        {
            trajectoryTarget = null;
            trajectoryTargetLocal = transform.InverseTransformPoint(worldTarget);
            Rebuild();
        }

        /// <summary>Replace the path with these WORLD-space points (e.g. a NavMeshPath's corners).</summary>
        public void SetPath(IList<Vector3> worldPoints)
        {
            if (worldPoints == null) { ClearPath(); return; }
            _pathLocal.Clear();
            for (int i = 0; i < worldPoints.Count; i++)
                _pathLocal.Add(transform.InverseTransformPoint(worldPoints[i]));
            ApplyPathLocal();
        }

        /// <summary>Replace the path with points already in this object's LOCAL space.</summary>
        public void SetPathLocal(IList<Vector3> localPoints)
        {
            if (localPoints == null) { ClearPath(); return; }
            _pathLocal.Clear();
            for (int i = 0; i < localPoints.Count; i++) _pathLocal.Add(localPoints[i]);
            ApplyPathLocal();
        }

        /// <summary>Remove the path (leaves a 2-point stub so the shape stays valid).</summary>
        public void ClearPath()
        {
            if (shape == null) return;
            _pathPts.Clear();
            _pathPts.Add(new ShapePoint(Vector3.zero));
            _pathPts.Add(new ShapePoint(new Vector3(0.0001f, 0f, 0f)));
            if (shape.IsClosed) shape.SetClosed(false);
            shape.SetPoints(_pathPts);
        }

        private void ApplyPathLocal()
        {
            if (shape == null) return;
            for (int i = _pathLocal.Count - 1; i > 0; i--)
                if ((_pathLocal[i] - _pathLocal[i - 1]).sqrMagnitude < 1e-8f) _pathLocal.RemoveAt(i);
            if (_pathLocal.Count < 2) { ClearPath(); return; }

            int n = _pathLocal.Count;
            _pathPts.Clear();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = _pathLocal[i];
                Vector2 inT = Vector2.zero, outT = Vector2.zero;
                if (pathSmooth)
                {
                    // Catmull-Rom → bezier tangents in the local XY (ground) plane.
                    Vector2 cur  = new Vector2(p.x, p.y);
                    Vector2 prev = i > 0     ? new Vector2(_pathLocal[i - 1].x, _pathLocal[i - 1].y) : cur;
                    Vector2 next = i < n - 1 ? new Vector2(_pathLocal[i + 1].x, _pathLocal[i + 1].y) : cur;
                    Vector2 dir  = next - prev;
                    if (dir.sqrMagnitude > 1e-10f) dir.Normalize();
                    if (i > 0)     inT  = -dir * ((cur - prev).magnitude / 3f);
                    if (i < n - 1) outT =  dir * ((next - cur).magnitude / 3f);
                }
                _pathPts.Add(new ShapePoint(p, inT, outT, pathSmooth ? PointMode.Smooth : PointMode.Corner));
            }
            if (shape.IsClosed) shape.SetClosed(false);   // a path is never closed
            shape.SetPoints(_pathPts);                     // → NotifyChanged → Rebuild() (which re-places markers)
        }

        /// <summary>
        /// One-click "path preview" look: open + dashed + glow + Conform To Surface + flowing
        /// dashes + ground markers.  Colour is left to the Color/Gradient field.
        /// </summary>
        public void ConfigureAsPath()
        {
            pathConfigured  = true;   // unlocks the Trajectory Arc + Show Markers controls in the inspector
            if (shape != null && shape.IsClosed) shape.SetClosed(false);
            tube3D          = false;
            dashEnabled     = true;
            dashLength      = 0.65f;  // dash : gap ratio (dash count comes from Density)
            dashGap         = 0.58f;
            dashDensity     = 12f;    // ~12 dashes along the whole path (NOT 1 or 90+)
            dashSoftCap     = 0f;     // hard dash ends
            dashScrollSpeed = 0f;     // static by default — set Dash > Flow Speed to make it march
            glowEnabled     = true;
            glowIntensity   = 4f;
            lineConform     = true;
            markersEnabled  = true;
            Rebuild();
        }

        // ── Smooth-path polyline ─────────────────────────────────────────────
        // Builds the path polyline as a per-sample LERP between the STRAIGHT segment (waypoint→waypoint)
        // and a Catmull-Rom spline through the same waypoints.  Two properties fall straight out of that:
        //   • PINNED TO THE WAYPOINTS — the straight line and the Catmull spline COINCIDE exactly at the
        //     segment ends (t=0 → p1, t=1 → p2), so EVERY waypoint is on the line at ANY rounding amount.
        //     The route never drifts off its markers (the corner-cutting problem of a blur).
        //   • CONTROLLABLE ROUNDING — `round` (0 = straight/hard corners, 1 = full Catmull) lerps the
        //     interior.  Smooth Curve forces full round; otherwise the Smoothness slider drives it.
        // Dense subdivision (CurveResolution, or world-length-adaptive when conforming) gives the extra
        // vertices that make a rounded corner read smooth instead of a tiny faceted chamfer.  Output is
        // LOCAL space (same as GenerateWithZ); the conform drape runs afterwards in Rebuild().
        //
        // Target world-space spacing between samples when conforming — smaller = the draped line hugs
        // bumpy terrain more tightly (less faceting), at the cost of more points.
        private const float k_ConformSampleSpacing = 0.1f;

        internal void GeneratePathPolyline()
        {
            int n = shape.PointCount;
            int baseRes = Mathf.Max(2, shape.CurveResolution);
            // Corner rounding amount: Smooth Curve = full Catmull; otherwise the Smoothness slider.
            float round = Mathf.Clamp01(pathSmooth ? 1f : pathSmoothing);
            _polylineCache.Clear();
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = shape.GetPoint(Mathf.Max(0, i - 1)).position;
                Vector3 p1 = shape.GetPoint(i).position;
                Vector3 p2 = shape.GetPoint(i + 1).position;
                Vector3 p3 = shape.GetPoint(Mathf.Min(n - 1, i + 2)).position;

                // When conforming, sample by WORLD LENGTH so the draped line follows the terrain
                // smoothly regardless of how long the segment is.  The straight LineRenderer segments
                // BETWEEN draped samples are exactly what read as jaginess on bumpy ground, so a
                // long segment needs proportionally more samples.
                int res = baseRes;
                if (lineConform)
                {
                    float worldLen = Vector3.Distance(transform.TransformPoint(p1), transform.TransformPoint(p2));
                    res = Mathf.Clamp(Mathf.CeilToInt(worldLen / k_ConformSampleSpacing), baseRes, 400);
                }

                for (int s = 0; s < res; s++)
                {
                    float t = s / (float)res;
                    Vector3 straight = Vector3.Lerp(p1, p2, t);                 // = p1 at t=0 (pinned)
                    Vector3 curved   = CatmullRom(p0, p1, p2, p3, t);           // = p1 at t=0 (pinned)
                    _polylineCache.Add(Vector3.Lerp(straight, curved, round));  // both meet at every waypoint
                }
            }
            _polylineCache.Add(shape.GetPoint(n - 1).position);   // exact final waypoint (pinned)
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1)
                + (-p0 + p2) * t
                + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // ── Projectile trajectory ────────────────────────────────────────────
        // Raycast straight DOWN onto the landing surface: the configured Conform Target / Floor Layers
        // if any (so it matches the conform setup), else ANY collider (so a trajectory lands out of the
        // box without needing the conform fields set).  Returns the raw surface hit.
        private bool TrajectoryGround(Vector3 world, out Vector3 hit)
        {
            if (lineConformTarget != null)
                return TryConformRaw(world, out hit, out _);   // drape the landing onto the Conform Target
            float up = Mathf.Max(0.01f, lineConformRayUp);
            if (Physics.Raycast(world + Vector3.up * up, Vector3.down, out RaycastHit h,
                                up + Mathf.Max(0.1f, lineConformRayDown), ~0, QueryTriggerInteraction.Ignore))
            { hit = h.point; return true; }
            hit = world; return false;
        }

        // Build the lob ARC into _polylineCache (LOCAL space) and compute the landing point.  World-space
        // math (the arc rises along world-up); converted to local at the end.  The conform DRAPE is
        // SKIPPED for a trajectory (it flies through the air); only the LANDING touches the ground.
        internal void GenerateTrajectory()
        {
            _polylineCache.Clear();

            Vector3 start  = transform.position;
            Vector3 target = trajectoryTarget != null ? trajectoryTarget.position
                                                      : transform.TransformPoint(trajectoryTargetLocal);
            int res = Mathf.Clamp(trajectoryResolution, 8, 160);

            // Lob:  P(t) = Lerp(start, landing, t) + up · 4h·t·(1−t)   (peak `arcHeight` above the chord).
            // `landed` reflects the ACTUAL ground raycast (so TrajectoryLanded is honest when Land On
            // Ground is on but nothing is under the target).  On a miss TrajectoryGround leaves `landing`
            // = the raw target, so the lob still ends at the target point.
            Vector3 landing = target;
            bool landed = trajectoryGroundLand && TrajectoryGround(target, out landing);
            _trajectoryLanding = landing;
            _trajectoryLanded  = landed;
            float h = trajectoryArcHeight;
            for (int i = 0; i <= res; i++)
            {
                float t = i / (float)res;
                Vector3 p = Vector3.Lerp(start, landing, t) + Vector3.up * (4f * h * t * (1f - t));
                _polylineCache.Add(transform.InverseTransformPoint(p));
            }
        }

        // ── Markers ──────────────────────────────────────────────────────────
        // Called from Rebuild() so they track the shape (editor authoring AND SetPath).
        private void RefreshPathMarkers()
        {
            // Trajectory: just a LANDING ring (on the ground at the impact) + a LAUNCH dot — NOT a ring
            // at every one of the arc's dozens of samples.
            if (pathTrajectory)
            {
                if (!markersEnabled) { HidePathMarkersFrom(_ringPool, 0); HidePathMarkersFrom(_dotPool, 0); return; }
                EnsureMarkersRoot();
#if UNITY_EDITOR
                if (_markersGO != null) UnityEditor.SceneVisibilityManager.instance.DisablePicking(_markersGO, true);
#endif
                Color tcol = markersInherit ? color : markersColor; tcol.a = 1f;

                var ring = GetMarkerGO(_ringPool, 0, MarkerRingMesh());
                Vector3 lpos; Quaternion lrot;
                if (!(_trajectoryLanded && ConformMarkerPlane(_trajectoryLanding, markersSize, out lpos, out lrot)))
                {
                    lpos = _trajectoryLanding + Vector3.up * Mathf.Max(0.001f, markersLift);
                    lrot = Quaternion.identity;
                }
                ring.transform.position   = lpos;
                ring.transform.rotation   = lrot;
                ring.transform.localScale = Vector3.one * Mathf.Max(0.0001f, markersSize);
                TintMarker(ring, tcol);
                ring.SetActive(true);
                HidePathMarkersFrom(_ringPool, 1);

                if (markersEndpointDots)
                {
                    var dot = GetMarkerGO(_dotPool, 0, MarkerDotMesh());
                    dot.transform.position   = transform.position + Vector3.up * Mathf.Max(0.001f, markersLift);
                    dot.transform.rotation   = Quaternion.identity;
                    dot.transform.localScale = Vector3.one * Mathf.Max(0.0001f, markersSize * 0.45f);
                    TintMarker(dot, tcol);
                    dot.SetActive(true);
                    HidePathMarkersFrom(_dotPool, 1);
                }
                else HidePathMarkersFrom(_dotPool, 0);
                return;
            }

            if (!markersEnabled || shape == null || shape.PointCount < 2)
            {
                HidePathMarkersFrom(_ringPool, 0);
                HidePathMarkersFrom(_dotPool, 0);
                return;
            }
            EnsureMarkersRoot();
#if UNITY_EDITOR
            // Force the WHOLE marker hierarchy non-pickable EVERY refresh — not just freshly
            // created GOs.  Markers that survived a domain reload (or were created before this
            // flag existed) would otherwise keep swallowing Scene-view clicks meant for the
            // point handles, which is exactly why dragging the start/end points did nothing.
            if (_markersGO != null)
                UnityEditor.SceneVisibilityManager.instance.DisablePicking(_markersGO, true);
#endif
            Color col = markersInherit ? color : markersColor;
            col.a = 1f;
            // Only matters when markers raycast the surface (conforming); keep collider poses
            // current in play mode too so markers track a moving conform target.
            if (lineConform) Physics.SyncTransforms();
            int n = shape.PointCount;
            for (int i = 0; i < n; i++)
            {
                var go = GetMarkerGO(_ringPool, i, MarkerRingMesh());
                PlaceMarker(go, i, markersSize);
                TintMarker(go, col);
                go.SetActive(true);
            }
            HidePathMarkersFrom(_ringPool, n);

            // Filled dots at the start + end of an OPEN path.
            if (markersEndpointDots && !shape.IsClosed && n >= 2)
            {
                PlaceMarkerDot(0, 0,     col);
                PlaceMarkerDot(1, n - 1, col);
                HidePathMarkersFrom(_dotPool, 2);
            }
            else HidePathMarkersFrom(_dotPool, 0);
        }

        private void PlaceMarkerDot(int slot, int pointIndex, Color col)
        {
            var go = GetMarkerGO(_dotPool, slot, MarkerDotMesh());
            PlaceMarker(go, pointIndex, markersSize * 0.45f);
            TintMarker(go, col);
            go.SetActive(true);
        }

        private readonly Vector3[] _markerProbe = new Vector3[8];   // scratch for rim sampling

        // Position + ORIENT a marker so it conforms to the target shape WITHOUT digging into it.
        // When conforming, the surface is sampled at the marker CENTRE and around its RIM:
        //   • orientation = AVERAGED normal over those samples → stable on noisy/steep terrain
        //     (a single centre-point normal could tilt the flat ring so a rim edge sinks in);
        //   • lift = enough to clear the HIGHEST rim sample above the marker plane → the flat disc
        //     never penetrates the surface on curved / steep ground, only ever rests a hair above.
        // When not conforming it follows the flat line.
        private void PlaceMarker(GameObject go, int pointIndex, float scale)
        {
            Vector3 pos;
            Quaternion rot;
            if (lineConform &&
                ConformMarkerPlane(transform.TransformPoint(shape.GetPoint(pointIndex).position), scale, out pos, out rot))
            {
                // pos + rot already set by ConformMarkerPlane
            }
            else
            {
                pos = MarkerOnLine(pointIndex);
                // Lie in the SHAPE's plane: the ring mesh is built in XZ, so rotate it into the object's
                // local XY plane (where the shape lives) — markers then tilt WITH the shape instead of
                // staying world-flat.  (Conform mode above already orients to the ground; this is the
                // no-collider / non-conforming fallback that previously used identity = world-flat.)
                rot = transform.rotation * Quaternion.Euler(90f, 0f, 0f);
            }
            go.transform.position   = pos;
            go.transform.rotation   = rot;
            go.transform.localScale = Vector3.one * Mathf.Max(0.0001f, scale);
        }

        // Fit a clip-free plane to the surface under a marker by sampling its centre + rim.
        private bool ConformMarkerPlane(Vector3 centerWorld, float radius, out Vector3 pos, out Quaternion rot)
        {
            if (!TryConformRaw(centerWorld, out Vector3 c, out Vector3 cn))
            {
                pos = centerWorld;
                rot = Quaternion.identity;
                return false;
            }

            // Average the normal over the centre + rim so the orientation doesn't whip around on a
            // noisy single-point normal.
            Vector3 nSum = cn.sqrMagnitude > 1e-6f ? cn.normalized : Vector3.up;
            int hits = 0;
            for (int k = 0; k < _markerProbe.Length; k++)
            {
                float a = (Mathf.PI * 2f) * k / _markerProbe.Length;
                Vector3 probe = c + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                if (TryConformRaw(probe, out Vector3 ph, out Vector3 pn))
                {
                    _markerProbe[hits++] = ph;
                    if (pn.sqrMagnitude > 1e-6f) nSum += pn.normalized;
                }
            }
            Vector3 normal = nSum.sqrMagnitude > 1e-6f ? nSum.normalized : Vector3.up;

            // Lift the plane (along its normal) just past the highest rim sample so the flat disc
            // clears the surface everywhere within its radius — never sunk into a slope/bump.
            float maxAbove = 0f;
            for (int i = 0; i < hits; i++)
            {
                float above = Vector3.Dot(_markerProbe[i] - c, normal);
                if (above > maxAbove) maxAbove = above;
            }

            // Base clearance = max(markersLift, the LINE's clearance) so a wide line and its markers
            // clear the surface by the same amount and don't separate on steep slopes; + maxAbove so
            // the tilted disc's own rim never spears the slope.
            float baseLift = Mathf.Max(Mathf.Max(0f, markersLift), ConformLiftMagnitude());
            pos = c + normal * (maxAbove + baseLift);
            rot = Quaternion.FromToRotation(Vector3.up, normal);
            return true;
        }

        // Snap a marker onto the LINE itself rather than conforming it independently.  The
        // (already-draped) polyline passes exactly through every waypoint, so the nearest
        // polyline vertex to a control point IS that waypoint at the line's real height —
        // markers therefore sit at the SAME level as the line no matter what the conform
        // raycast does.  (A separate raycast here used to drift the markers off the line,
        // which read as a big height gap in near-edge-on views.)  markersLift nudges them a
        // hair above so the flat disc/ring doesn't z-fight the line glow.
        private Vector3 MarkerOnLine(int pointIndex)
        {
            Vector3 local = shape.GetPoint(pointIndex).position;
            int count = _polylineCache.Count;
            if (count > 0)
            {
                Vector3 best = _polylineCache[0];
                float bestD = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    float dx = _polylineCache[i].x - local.x;
                    float dy = _polylineCache[i].y - local.y;
                    float d  = dx * dx + dy * dy;
                    if (d < bestD) { bestD = d; best = _polylineCache[i]; }
                }
                local = best;
            }
            return transform.TransformPoint(local) + Vector3.up * markersLift;
        }

        private void TintMarker(GameObject go, Color col)
        {
            if (_markerMpb == null) _markerMpb = new MaterialPropertyBlock();
            var mr = go.GetComponent<MeshRenderer>();
            mr.GetPropertyBlock(_markerMpb);
            _markerMpb.SetColor(k_MarkerColor, col);
            mr.SetPropertyBlock(_markerMpb);
        }

        private GameObject GetMarkerGO(List<GameObject> pool, int i, Mesh mesh)
        {
            while (pool.Count <= i)
            {
                var go = new GameObject("M", typeof(MeshFilter), typeof(MeshRenderer))
                    { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(_markersGO.transform, false);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial    = MarkerMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows    = false;
                mr.lightProbeUsage   = UnityEngine.Rendering.LightProbeUsage.Off;
#if UNITY_EDITOR
                // Don't let markers swallow Scene-view clicks meant for the shape's point
                // handles (the filled endpoint dots sat right over the handles).
                UnityEditor.SceneVisibilityManager.instance.DisablePicking(go, false);
#endif
                pool.Add(go);
            }
            var f = pool[i].GetComponent<MeshFilter>();
            if (f.sharedMesh != mesh) f.sharedMesh = mesh;
            return pool[i];
        }

        private static void HidePathMarkersFrom(List<GameObject> pool, int from)
        {
            for (int i = from; i < pool.Count; i++)
                if (pool[i] != null) pool[i].SetActive(false);
        }

        private void EnsureMarkersRoot()
        {
            if (_markersGO != null) return;
            var existing = transform.Find("__PathMarkers");
            if (existing != null) _markersGO = existing.gameObject;
            else
            {
                _markersGO = new GameObject("__PathMarkers") { hideFlags = HideFlags.HideAndDontSave };
                _markersGO.transform.SetParent(transform, false);
            }
        }

        private void DestroyPathMarkers()
        {
            _ringPool.Clear();
            _dotPool.Clear();
            if (_markersGO != null) SafeDestroy(_markersGO);
            _markersGO = null;
            if (_markerMat != null) SafeDestroy(_markerMat);
            _markerMat = null;
        }

        private Material MarkerMaterial()
        {
            if (_markerMat != null) return _markerMat;
            if (s_markerShader == null) s_markerShader = Shader.Find("Dudy/VectorParticleGlow");
            var sh = s_markerShader != null ? s_markerShader : Shader.Find("Sprites/Default");
            _markerMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            return _markerMat;
        }

        // ── Built-in marker meshes (flat in the XZ plane, unit-sized, white vcols) ──
        private static Mesh MarkerRingMesh()
        {
            if (s_markerRing == null) s_markerRing = BuildMarkerRing(28, 0.72f, 1.0f);
            return s_markerRing;
        }
        private static Mesh MarkerDotMesh()
        {
            if (s_markerDot == null) s_markerDot = BuildMarkerDisc(20, 1.0f);
            return s_markerDot;
        }

        private static Mesh BuildMarkerRing(int seg, float inner, float outer)
        {
            var m = new Mesh { name = "VectorPathRing", hideFlags = HideFlags.HideAndDontSave };
            var v = new Vector3[seg * 2];
            var t = new int[seg * 6];
            for (int j = 0; j < seg; j++)
            {
                float a = (Mathf.PI * 2f) * j / seg;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                v[j * 2]     = new Vector3(cx * inner, 0f, cz * inner);
                v[j * 2 + 1] = new Vector3(cx * outer, 0f, cz * outer);
            }
            int ti = 0;
            for (int j = 0; j < seg; j++)
            {
                int a = j * 2, b = ((j + 1) % seg) * 2;
                t[ti++] = a; t[ti++] = a + 1; t[ti++] = b;
                t[ti++] = b; t[ti++] = a + 1; t[ti++] = b + 1;
            }
            m.vertices = v; m.triangles = t; m.colors = MarkerWhite(v.Length); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildMarkerDisc(int seg, float radius)
        {
            var m = new Mesh { name = "VectorPathDot", hideFlags = HideFlags.HideAndDontSave };
            var v = new Vector3[seg + 1];
            var t = new int[seg * 3];
            v[0] = Vector3.zero;
            for (int j = 0; j < seg; j++)
            {
                float a = (Mathf.PI * 2f) * j / seg;
                v[j + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            int ti = 0;
            for (int j = 0; j < seg; j++)
            {
                t[ti++] = 0; t[ti++] = j + 1; t[ti++] = (j + 1) % seg + 1;
            }
            m.vertices = v; m.triangles = t; m.colors = MarkerWhite(v.Length); m.RecalculateBounds();
            return m;
        }

        private static Color[] MarkerWhite(int count)
        {
            var c = new Color[count];
            for (int i = 0; i < count; i++) c[i] = Color.white;
            return c;
        }
    }
}
