using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    /// <summary>
    /// Shared scene-view editing utility used by all VectorShape component editors.
    /// Supports multi-point selection, grid snapping, bezier handle editing, and point add/remove.
    /// </summary>
    public static class VectorShapeEditorUtility
    {
        /// <summary>
        /// Optional projector that drapes a handle's WORLD position onto a surface (set by the
        /// inspector when the active Line has Conform To Surface enabled).  When non-null, every
        /// control-point handle, the pick test, and the green preview curve are drawn ON the
        /// referenced terrain instead of in the flat authoring plane — so moving a point looks
        /// like it rides the topology.  Null = draw flat (normal, non-conform behaviour).
        /// Point DRAGGING still happens in the authoring plane (a top-down ground move); only the
        /// DISPLAY is draped, so the height auto-follows the surface as the XY changes.
        /// </summary>
        // ─────────────────── MULTI-CONTOUR EDITING (Stage 1: foundation) ───────────────────
        //
        // A layer can own more than one contour: an SVG letter and its counter. `shape` holds exactly one,
        // so the others had no handles. Rather than re-key the selection model — `HashSet<int>`, primary
        // selection, drag snapshots, box-select, undo, all keyed on a bare point index across ~118 sites —
        // a point is addressed by a COMPOSITE index:
        //
        //     index = contour * k_ContourStride + point        contour 0 = `shape`, 1..N = the line's extras
        //
        // For a shape with one contour that is numerically IDENTICAL to the plain index it replaces, so
        // every existing code path is unchanged by construction. That is the safety property this stage is
        // built on: if Stage 1 alters any behaviour on an ordinary shape, it is a bug, not a trade-off.
        //
        // Stage 2 then only has to widen the iteration bounds — the addressing is already contour-aware.
        private const int k_ContourStride = 100000;

        /// <summary>The line whose extra contours join editing. Set by the inspector; null = single contour.</summary>
        public static VectorShapeLine ContourHost;

        internal static int ContourOf(int index)   => index / k_ContourStride;
        internal static int PointOf(int index)     => index % k_ContourStride;
        internal static int Composite(int contour, int point) => contour * k_ContourStride + point;

        /// <summary>Contours available for editing: `shape` plus the host line's extras.</summary>
        internal static int ContourCount()
            => 1 + (ContourHost != null ? ContourHost.SvgEditableExtraCount : 0);

        internal static int ContourLength(VectorShape shape, int contour)
        {
            if (contour == 0) return shape != null ? shape.PointCount : 0;
            return ContourHost != null ? ContourHost.GetSvgExtraLength(contour - 1) : 0;
        }

        internal static bool ContourClosed(VectorShape shape, int contour)
        {
            if (contour == 0) return shape != null && shape.IsClosed;
            return ContourHost != null && ContourHost.GetSvgExtraClosed(contour - 1);
        }

        internal static ShapePoint GetPt(VectorShape shape, int index)
        {
            int c = ContourOf(index), i = PointOf(index);
            if (c == 0) return shape.GetPoint(i);
            return ContourHost.GetSvgExtraPoint(c - 1, i);
        }

        internal static void SetPt(VectorShape shape, int index, ShapePoint p)
        {
            int c = ContourOf(index), i = PointOf(index);
            if (c == 0) { shape.SetPoint(i, p); return; }
            ContourHost.SetSvgExtraPoint(c - 1, i, p);
        }

        /// <summary>The next point WITHIN the same contour — never bridges into another one.</summary>
        internal static int NextIn(VectorShape shape, int index)
        {
            int c = ContourOf(index), i = PointOf(index), n = ContourLength(shape, c);
            if (n <= 0) return index;
            return Composite(c, (i + 1) % n);
        }

        /// <summary>Insert a point at a composite index, in whichever contour it addresses.</summary>
        internal static bool InsertPt(VectorShape shape, int index, ShapePoint value)
        {
            int c = ContourOf(index), i = PointOf(index);
            if (c == 0) { shape.InsertPoint(i, value); return true; }
            return ContourHost != null && ContourHost.InsertSvgExtraPoint(c - 1, i, value);
        }

        /// <summary>Remove the point at a composite index. False when the contour is at its floor.</summary>
        internal static bool RemovePt(VectorShape shape, int index)
        {
            int c = ContourOf(index), i = PointOf(index);
            if (c == 0)
            {
                if (shape.PointCount <= 3) return false;
                shape.RemovePoint(i);
                return true;
            }
            return ContourHost != null && ContourHost.RemoveSvgExtraPoint(c - 1, i);
        }

        /// <summary>The previous point WITHIN the same contour — the mirror of NextIn.</summary>
        internal static int PrevIn(VectorShape shape, int index)
        {
            int c = ContourOf(index), i = PointOf(index), n = ContourLength(shape, c);
            if (n <= 0) return index;
            return Composite(c, (i - 1 + n) % n);
        }

        /// <summary>Points in the contour this index belongs to — the per-contour PointCount.</summary>
        internal static int LengthOf(VectorShape shape, int index) => ContourLength(shape, ContourOf(index));

        /// <summary>
        /// The cubic control points of the segment STARTING at a composite index, in any contour.
        /// Contour 0 defers to VectorShape.GetSegmentPoints (Catmull-Rom modes, presets and all); an extra
        /// contour is plain bezier — tangents are offsets from their anchor, the convention the parser writes
        /// and GetSegmentPoints reads.
        /// </summary>
        internal static bool SegmentPointsAt(VectorShape shape, int index,
            out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3)
        {
            p0 = p1 = p2 = p3 = default;
            if (shape == null || !IsValidIndex(shape, index) || !HasSegmentAfter(shape, index)) return false;
            if (ContourOf(index) == 0)
            {
                shape.GetSegmentPoints(PointOf(index), out p0, out p1, out p2, out p3);
                return true;
            }
            ShapePoint a = GetPt(shape, index), b = GetPt(shape, NextIn(shape, index));
            p0 = a.position; p3 = b.position;
            p1 = p0 + a.outTangent; p2 = p3 + b.inTangent;
            return true;
        }

        /// <summary>Is this composite index a real point in a real contour?</summary>
        internal static bool IsValidIndex(VectorShape shape, int index)
        {
            if (index < 0) return false;
            int c = ContourOf(index);
            return c < ContourCount() && PointOf(index) < ContourLength(shape, c);
        }

        /// <summary>True when a segment starts at this index (i.e. it is not the open end of its contour).</summary>
        internal static bool HasSegmentAfter(VectorShape shape, int index)
        {
            int c = ContourOf(index), i = PointOf(index), n = ContourLength(shape, c);
            return i < n - 1 || ContourClosed(shape, c);
        }

        public static System.Func<Vector3, Vector3> SurfaceProjector;

        private static Vector3 ToSurface(Vector3 world)
            => SurfaceProjector != null ? SurfaceProjector(world) : world;

        /// <summary>
        /// Projector for BEZIER TANGENT handles.  Anchors snap to the rendered line (SurfaceProjector),
        /// but tangent handles are control points OFF the curve — snapping them to the nearest line point
        /// yanks them around (the "bezier jumps" bug).  Tangents use a plain directional conform
        /// projection instead, so they sit near the surface and track the cursor smoothly.  Falls back to
        /// SurfaceProjector, then identity.
        /// </summary>
        public static System.Func<Vector3, Vector3> TangentSurfaceProjector;

        /// <summary>
        /// Surface tangent FRAME at an anchor, supplied by a conforming line: world anchor + the two
        /// in-surface basis vectors (pre-scaled so one local tangent unit = one basis length).  When set, the
        /// tangent handle is drawn and dragged IN THAT FRAME — so it lies on the surface and bends the curve
        /// ALONG it, matching BuildConformSurfaceCurve exactly.  Null → the classic flat local-XY behaviour.
        /// </summary>
        public delegate bool TangentFrameProvider(int anchorIndex, out Vector3 anchorW, out Vector3 t1, out Vector3 t2);
        public static TangentFrameProvider SurfaceTangentFrame;

        /// <summary>Supplies the authored LOCAL position for a point inserted at (segment, t) on a conformed
        /// curve.  The component owns this because only it knows the surface lift and the snap — splitting on
        /// the editor's LIFTED curve places the anchor one lift off the surface, which the next rebuild then
        /// snaps down, moving the curve.</summary>
        public delegate bool ConformInsertPositionProvider(int seg, float t, out Vector3 localPos,
                                                           out float liftDelta, out float snapDist);
        public static ConformInsertPositionProvider SurfaceInsertPosition;

        /// <summary>Full split of the RUNTIME curve: new anchor position plus every affected handle as a world
        /// offset.  Preferred over SurfaceInsertPosition because it keeps the anchor and the handles on the
        /// same curve — deriving handles from the editor's lifted curve while taking the position from the
        /// unlifted one is what still nudged the shape on insert.</summary>
        public delegate bool ConformInsertSplitProvider(int seg, float t, out Vector3 localPos,
                                                        out Vector3 prevOutW, out Vector3 nextInW,
                                                        out Vector3 addedInW, out Vector3 addedOutW,
                                                        out float liftDelta, out float snapDist);
        public static ConformInsertSplitProvider SurfaceInsertSplit;

        /// <summary>
        /// World point at parameter t on a segment, evaluated with the SAME surface-frame bezier the runtime
        /// builds (BuildConformSurfaceCurve).  Returns false when no frame is available (flat shapes) so the
        /// caller keeps its classic flat-bezier path.  Without this the editor drew hover highlights and
        /// hit-tested add-points against the FLAT bezier — a different path than the rendered curve — which
        /// showed up as a jagged "ghost" line and mis-placed add points.
        /// </summary>
        private static bool TryGetSurfaceSegmentPoint(VectorShape shape, int segIndex, float t, out Vector3 world)
        {
            world = default;
            if (SurfaceTangentFrame == null) return false;
            int pc = shape.PointCount;
            if (pc < 2) return false;
            int j = (segIndex + 1) % pc;
            if (!SurfaceTangentFrame(segIndex, out Vector3 A, out Vector3 t1a, out Vector3 t2a)) return false;
            if (!SurfaceTangentFrame(j, out Vector3 B, out Vector3 t1b, out Vector3 t2b)) return false;
            var pa = shape.GetPoint(segIndex);
            var pb = shape.GetPoint(j);
            Vector3 P1 = A + pa.outTangent.x * t1a + pa.outTangent.y * t2a;
            Vector3 P2 = B + pb.inTangent.x  * t1b + pb.inTangent.y  * t2b;
            float u = 1f - t;
            world = u * u * u * A + 3f * u * u * t * P1 + 3f * u * t * t * P2 + t * t * t * B;
            return true;
        }

        /// <summary>
        /// The four WORLD control points of a segment as the runtime builds them (anchor + tangent in the
        /// anchor's surface frame), plus both frames.  Editor code that reasons about the curve must use
        /// these: `GetSegmentPoints` builds `position + tangent` in FLAT 2D, which is a different space
        /// entirely once the curve is built in surface frames — mixing them produces nonsense.
        /// </summary>
        private static bool TryGetSurfaceSegmentControls(VectorShape shape, int segIndex,
            out Vector3 P0, out Vector3 P1, out Vector3 P2, out Vector3 P3,
            out Vector3 t1a, out Vector3 t2a, out Vector3 t1b, out Vector3 t2b)
        {
            P0 = P1 = P2 = P3 = t1a = t2a = t1b = t2b = default;
            if (SurfaceTangentFrame == null) return false;
            int pc = shape.PointCount;
            if (pc < 2) return false;
            int j = (segIndex + 1) % pc;
            if (!SurfaceTangentFrame(segIndex, out P0, out t1a, out t2a)) return false;
            if (!SurfaceTangentFrame(j, out P3, out t1b, out t2b)) return false;
            var pa = shape.GetPoint(segIndex);
            var pb = shape.GetPoint(j);
            P1 = P0 + pa.outTangent.x * t1a + pa.outTangent.y * t2a;
            P2 = P3 + pb.inTangent.x  * t1b + pb.inTangent.y  * t2b;
            return true;
        }

        /// <summary>Expresses a world offset in a surface frame's (T1,T2) coordinates — the inverse of
        /// `offset = x*T1 + y*T2`.  T1/T2 are orthogonal, so a dot projection is exact.</summary>
        /// <summary>World point -> the shape's local space (the space point positions live in).</summary>
        private static Vector3 LocalFromWorld(Matrix4x4 matrix, Vector3 world)
            => matrix.inverse.MultiplyPoint3x4(world);

        private static Vector2 ToFrameCoords(Vector3 worldOffset, Vector3 t1, Vector3 t2)
        {
            float i1 = t1.sqrMagnitude > 1e-12f ? 1f / t1.sqrMagnitude : 0f;
            float i2 = t2.sqrMagnitude > 1e-12f ? 1f / t2.sqrMagnitude : 0f;
            return new Vector2(Vector3.Dot(worldOffset, t1) * i1, Vector3.Dot(worldOffset, t2) * i2);
        }

        // Scratch buffers for carrying tangent handles across a topology change (see CaptureWorldHandles).
        private static readonly List<Vector3> s_hInW  = new List<Vector3>();
        private static readonly List<Vector3> s_hOutW = new List<Vector3>();

        /// <summary>
        /// Snapshots every point's tangent handles as WORLD offsets, using the frames in effect right now.
        ///
        /// WHY THIS IS NEEDED.  A conforming shape stores each handle in its anchor's SURFACE FRAME, and those
        /// frames are CHAIN-DEPENDENT: `BuildConformSurfaceCurve` seeds each anchor's T1 from the PREVIOUS
        /// anchor's T1 (parallel transport, added so neighbouring frames stay continuous).  Insert or remove an
        /// anchor and that chain gains or loses a link, so every DOWNSTREAM frame rotates about its normal —
        /// and the unchanged stored numbers now decode to different world offsets.  The curve changes shape
        /// even though the user only added a point.
        ///
        /// World offsets are basis-independent, so capturing before the edit and re-expressing after it makes
        /// the operation an exact no-op on the rendered curve.  Returns false for flat (non-conforming) shapes,
        /// whose handles live in flat local space and are unaffected by any of this.
        /// </summary>
        private static bool CaptureWorldHandles(VectorShape shape, List<Vector3> inW, List<Vector3> outW)
        {
            inW.Clear(); outW.Clear();
            if (SurfaceTangentFrame == null || shape == null) return false;
            int pc = shape.PointCount;
            for (int i = 0; i < pc; i++)
            {
                if (!SurfaceTangentFrame(i, out _, out Vector3 t1, out Vector3 t2)) { inW.Clear(); outW.Clear(); return false; }
                var p = shape.GetPoint(i);
                inW.Add(p.inTangent.x   * t1 + p.inTangent.y   * t2);
                outW.Add(p.outTangent.x * t1 + p.outTangent.y * t2);
            }
            return true;
        }

        /// <summary>Re-expresses captured world handle offsets in whatever frames are in effect NOW.  Must run
        /// AFTER the owning line has rebuilt, so the frames match the new point count.</summary>
        private static void ReapplyWorldHandles(VectorShape shape, List<Vector3> inW, List<Vector3> outW)
        {
            if (SurfaceTangentFrame == null || shape == null) return;
            int pc = shape.PointCount;
            if (inW.Count != pc || outW.Count != pc) return;   // capture went stale — leave the shape alone
            for (int i = 0; i < pc; i++)
            {
                if (!SurfaceTangentFrame(i, out _, out Vector3 t1, out Vector3 t2)) continue;
                var p = shape.GetPoint(i);
                p.inTangent  = ToFrameCoords(inW[i],  t1, t2);
                p.outTangent = ToFrameCoords(outW[i], t1, t2);
                shape.SetPoint(i, p);
            }
        }

        // ── Conform rebuild throttle (EDITOR ONLY) ───────────────────────────────────────────────────
        // A conform rebuild re-drapes every sample: one raycast per point, plus one per segment in the
        // bridge refinement.  Unthrottled that runs on EVERY mouse-move while dragging a point or a slider,
        // which is what makes editing a conformed shape feel heavy.
        //
        // DEBOUNCE WITH A GUARANTEED TRAILING REBUILD.  Simply dropping rebuilds would be a regression: if
        // the LAST frame of a drag is the one dropped, the shape keeps stale geometry until something else
        // happens to rebuild it.  So a skipped rebuild always re-queues itself until the interval passes —
        // the worst case is the shape lagging the cursor by one interval and then landing correct.
        //
        // Deliberately scoped as narrowly as possible: editor-only, and only for shapes that are actually
        // conforming.  A flat shape takes the original immediate path, byte for byte.
        private const double k_ConformRebuildInterval = 0.066;   // ~15 Hz, same as the target-motion throttle
        private static readonly Dictionary<int, double> s_lastEditorRebuild = new Dictionary<int, double>();
        private static readonly HashSet<int>            s_rebuildQueued     = new HashSet<int>();

        // Guarantees ONE full-quality rebuild after the drag ends, whatever the last mid-drag frame did.
        // Without it the shape would keep the cheap preview (no bridge refinement, stale fill/lights) until
        // something unrelated happened to rebuild it.
        private static bool s_dragWatching;
        private static System.Action s_dragFinalRebuild;
        private static void DragReleaseTick()
        {
            if (IsDragging) return;
            EditorApplication.update -= DragReleaseTick;
            s_dragWatching = false;
            VectorShapeLine.EditorDragPreview = false;
            var final = s_dragFinalRebuild; s_dragFinalRebuild = null;
            if (final != null) { final(); SceneView.RepaintAll(); }
        }

        /// <summary>Runs <paramref name="rebuild"/> now, or debounced when <paramref name="throttle"/> is set.
        /// A debounced call is never dropped — it re-queues until it runs.</summary>
        public static void DeferRebuildThrottled(Object key, bool throttle, System.Action rebuild)
        {
            if (key == null || rebuild == null) return;
            if (!throttle)
            {
                EditorApplication.delayCall += () => { if (key != null) { rebuild(); SceneView.RepaintAll(); } };
                return;
            }

            // WHILE DRAGGING: run every time, unthrottled.  The component skips its expensive stages during a
            // drag (VectorShapeLine.EditorDragPreview), so this is a cheap re-drape and the outline can track
            // the cursor at full rate.  Throttling here is what made dragging feel laggy — the shape updated
            // at ~15 Hz while the cursor moved at 60.
            if (IsDragging)
            {
                VectorShapeLine.EditorDragPreview = true;
                s_dragFinalRebuild = rebuild;
                if (!s_dragWatching) { s_dragWatching = true; EditorApplication.update += DragReleaseTick; }
                rebuild();
                SceneView.RepaintAll();
                return;
            }

            int id = key.GetInstanceID();
            double now = EditorApplication.timeSinceStartup;
            s_lastEditorRebuild.TryGetValue(id, out double last);
            if (now - last >= k_ConformRebuildInterval)
            {
                s_lastEditorRebuild[id] = now;
                EditorApplication.delayCall += () => { if (key != null) { rebuild(); SceneView.RepaintAll(); } };
                return;
            }
            if (!s_rebuildQueued.Add(id)) return;    // one trailing rebuild pending is enough

            void Trailing()
            {
                if (key == null) { s_rebuildQueued.Remove(id); return; }
                double t = EditorApplication.timeSinceStartup;
                s_lastEditorRebuild.TryGetValue(id, out double lastT);
                if (t - lastT < k_ConformRebuildInterval)
                {
                    EditorApplication.delayCall += Trailing;   // not yet — keep it pending, never drop it
                    return;
                }
                s_rebuildQueued.Remove(id);
                s_lastEditorRebuild[id] = t;
                rebuild();
                SceneView.RepaintAll();
            }
            EditorApplication.delayCall += Trailing;
        }

        /// <summary>Raised right after the point list changes (insert/remove) so the owning line can rebuild
        /// IMMEDIATELY.  Its cached per-anchor frames are indexed by point, so until they refresh the editor
        /// falls back to the flat path for a frame — which is the "ghost" that appears after adding a point.
        /// </summary>
        public static System.Action ShapeTopologyChanged;

        // ── Bounding box visibility (editor view preference) ─────────────────────────────────────────
        // The dashed box carries the whole-shape move / rotate / scale handles.  On a shape conformed to a
        // model it sits in the flat authoring plane, so it floats off the surface and clutters the view while
        // you are editing points.  Kept in EditorPrefs rather than on the component: it is a VIEW preference,
        // not shape data — storing it per shape would dirty every asset that toggled it.
        private const string k_BoundsPrefKey = "Dudy.VectorTool.ShowBoundingBox";
        public static bool ShowBoundingBox
        {
            get => EditorPrefs.GetBool(k_BoundsPrefKey, true);
            set => EditorPrefs.SetBool(k_BoundsPrefKey, value);
        }

        /// <summary>World position of a tangent handle: in the surface frame when one is available for this
        /// anchor, else the flat local-XY position.  Single source of truth for draw AND pick.</summary>
        private static Vector3 TangentHandleWorld(Matrix4x4 matrix, int anchorIndex, Vector3 anchorLocal, Vector2 tangent)
        {
            if (SurfaceTangentFrame != null &&
                SurfaceTangentFrame(anchorIndex, out Vector3 aW, out Vector3 t1, out Vector3 t2))
                return aW + tangent.x * t1 + tangent.y * t2;
            return matrix.MultiplyPoint3x4(anchorLocal + (Vector3)tangent);
        }

        /// <summary>Set true while editing a CONFORMING line: authored point z is kept 0 (the shape stays
        /// planar; depth comes only from the conform projection), and the point-drag plane is the shape's
        /// base plane — so accumulated authored z can't scatter the projection and make the line jump.</summary>
        public static bool PlanarAuthoring;
        private static Vector3 ToSurfaceTangent(Vector3 world)
            => TangentSurfaceProjector != null ? TangentSurfaceProjector(world)
             : SurfaceProjector       != null ? SurfaceProjector(world)
             : world;

        /// <summary>
        /// Hide bezier tangent handles when the rendered curve ignores them — i.e. a path in
        /// Catmull-Rom "Smooth Curve" mode (the spline comes from point POSITIONS, not tangents),
        /// where a tangent edit would do nothing.  Set per-draw by the inspector.  In plain bezier
        /// mode the handles are shown normally (and draped onto the surface when conforming).
        /// </summary>
        public static bool SuppressTangentHandles;

        /// <summary>
        /// When set, the edit-mode PREVIEW curve is drawn from these LOCAL-space points (the line's
        /// actual rendered polyline) instead of the raw per-point bezier — so the green overlay
        /// matches the smooth, draped, Catmull-Rom line exactly.  Already final positions, so it is
        /// NOT re-projected onto the surface.  Cleared after each draw.
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<Vector3> PreviewCurveOverride;

        private static readonly HashSet<int> s_selectedPoints = new HashSet<int>();
        private static int s_primarySelection = -1;
        private static int s_hoveredSegmentIndex = -1;

        private static bool s_snapEnabled;
        private static float s_snapSize = 0.25f;

        private static bool s_isDraggingRect;
        private static Vector2 s_rectDragStart;

        private static bool s_isDraggingPoints;
        // Full 3D start positions — the surface-snap drag writes the picked depth (local z) into points
        // so they STAY on the model face they were placed on (shrink-wrap conform, see SurfaceDragRaycaster).
        private static Dictionary<int, Vector3> s_dragStartPositions = new Dictionary<int, Vector3>();
        private static Vector2 s_dragMouseStart;

        // Tangent-handle drag state (deterministic, screen-space hit-test — see DrawSingleTangent).
        private static int     s_draggingTangentPoint = -1;   // point index whose tangent is being dragged
        private static bool    s_draggingTangentOut;          // out- (true) vs in-tangent
        private static Vector2 s_tangentGrabLocal;            // plane-projected cursor pos at grab (fallback drag)
        private static Vector2 s_tangentGrabValue;            // tangent value at grab
        private static Vector2 s_tangentGrabMouse;            // screen cursor at grab (RELATIVE screen-space drag)

        // Whole-shape scale-gizmo state
        private static int s_scaleHandleDragIdx = -1;
        private static List<ShapePoint> s_scaleOrigPoints;
        private static Vector2 s_scaleOrigMin, s_scaleOrigMax;

        // Whole-shape move-gizmo state
        private static bool s_isMovingShape;
        private static List<ShapePoint> s_moveOrigPoints;
        private static Vector2 s_moveDragMouseStart;
        private static Vector2 s_moveOrigAnchoredPos; // for UI-rect move targets

        /// <summary>
        /// When set (by the inspector for UI output modes such as RawImage where shape-data
        /// movement has no visible effect), the move handle redirects its drag to this
        /// RectTransform's anchoredPosition instead of mutating the shape's point positions.
        /// Set to null to use the default shape-data behaviour (mesh modes, Graphic).
        /// </summary>
        public static RectTransform MoveTargetRectTransform { get; set; }

        /// <summary>
        /// When set (by the inspector while Conform To Surface is active), edit-mode POINT DRAGS raycast
        /// the mouse ray against the conform surface and land the point exactly where the cursor points
        /// on the model — the "draw on the model" experience — instead of sliding in the abstract shape
        /// plane.  Returns null on a miss (the drag falls back to the classic plane behaviour).
        /// Set to null for non-conforming shapes.
        /// </summary>
        public static System.Func<Ray, Vector3?> SurfaceDragRaycaster { get; set; }

        // ── Whole-shape transforms carry the EXTRA CONTOURS with them ────────────────────────────
        //
        // Move / rotate / scale each snapshot `shape` and rewrite it, and `shape` is contour 0 ONLY.  On an
        // imported SVG letter that meant dragging the "A" moved its outline and left its triangular counter
        // behind — the hole detached from the letter.  Not a rendering artifact: the extras are a separate
        // anchor store on the line, and nothing was applying the gizmo's transform to it.
        //
        // Snapshot + replay, mirroring exactly what each handler does to contour 0, so the two stay in
        // lockstep for the whole drag (replaying from the ORIGINAL each event, never accumulating).
        // Provably inert elsewhere: the capture leaves s_xfOrigExtras null unless ContourHost actually has
        // editable extras, and the apply returns immediately on null — so a native shape, a single-contour
        // SVG layer and a legacy points-only import all take exactly the path they took before.
        private static List<ShapePoint> s_xfOrigExtras;

        private static void CaptureExtrasForTransform()
        {
            s_xfOrigExtras = null;
            var host = ContourHost;
            if (host == null) return;
            int cc = host.SvgEditableExtraCount;
            if (cc <= 0) return;
            var snap = new List<ShapePoint>();
            for (int c = 0; c < cc; c++)
                for (int p = 0, n = host.GetSvgExtraLength(c); p < n; p++)
                    snap.Add(host.GetSvgExtraPoint(c, p));
            s_xfOrigExtras = snap;
        }

        // Call BEFORE shape.SetPoints: that call fires NotifyChanged, and the line's rebuild then picks up
        // the shape and the (already invalidated) extras in ONE pass instead of two.
        private static void ApplyExtrasTransform(System.Func<ShapePoint, ShapePoint> xf, string undoLabel)
        {
            if (s_xfOrigExtras == null || xf == null) return;
            var host = ContourHost;
            if (host == null) return;
            Undo.RecordObject(host, undoLabel);
            int k = 0;
            for (int c = 0, cc = host.SvgEditableExtraCount; c < cc; c++)
                for (int p = 0, n = host.GetSvgExtraLength(c); p < n; p++)
                {
                    if (k >= s_xfOrigExtras.Count) return;   // store changed under us — leave the rest alone
                    host.SetSvgExtraPoint(c, p, xf(s_xfOrigExtras[k++]));
                }
        }

        // Whole-shape rotate-gizmo state
        private static bool s_isRotating;
        private static List<ShapePoint> s_rotOrigPoints;
        private static Vector2 s_rotCenter;
        private static float s_rotStartAngle;

        public static bool IsDragging    => s_isDraggingPoints || s_isDraggingRect || s_scaleHandleDragIdx >= 0 || s_isMovingShape || s_isRotating;
        /// <summary>True while the whole-shape rotation gizmo is active (MouseDown … MouseUp).</summary>
        public static bool IsRotating     => s_isRotating;
        /// <summary>True while one of the 8 bounding-box scale handles is active.</summary>
        public static bool IsScalingShape => s_scaleHandleDragIdx >= 0;
        /// <summary>True while the centre-cross move handle is active.</summary>
        public static bool IsMovingShape  => s_isMovingShape;

        private static int s_hoveredPointIndex = -1;

        private static VectorShapeAnimatable s_activeAnimatable;
        private static Vector2 s_boundsOffset;

        public static bool SnapEnabled
        {
            get => s_snapEnabled;
            set => s_snapEnabled = value;
        }

        public static float SnapSize
        {
            get => s_snapSize;
            set => s_snapSize = Mathf.Max(0.01f, value);
        }

        public static int PrimarySelection => s_primarySelection;
        public static int SelectionCount => s_selectedPoints.Count;

        public static void ClearSelection()
        {
            s_selectedPoints.Clear();
            s_primarySelection = -1;
        }

        private static bool s_outlineWasDisabled;
        private static bool s_previousOutlineState;

        public static void DrawShapeScene(VectorShape shape, Transform transform, Vector2 boundsOffset = default)
        {
            s_activeAnimatable = transform != null ? transform.GetComponent<VectorShapeAnimatable>() : null;
            if (s_activeAnimatable != null)
                EnsureAnimatableInSync(s_activeAnimatable, shape);

            s_boundsOffset = boundsOffset;
            Matrix4x4 matrix = transform.localToWorldMatrix;
            if (boundsOffset.sqrMagnitude > 0.0001f)
                matrix *= Matrix4x4.Translate(new Vector3(boundsOffset.x, boundsOffset.y, 0f));

            DrawShapeScene(shape, matrix);
            s_boundsOffset = Vector2.zero;
            s_activeAnimatable = null;
        }

        // ── Keep edit handles visible while editing ──────────────────────────────────────
        // Unity renders a custom editor's OnSceneGUI Handles in the gizmo pass, so the Scene view's
        // master "Gizmos" toggle hides AND effectively disables a shape's edit handles.  While the
        // shape is actively being edited we force the active Scene view's gizmos ON (from a per-frame
        // editor tick that runs regardless of the toggle), so the points always stay editable.  The
        // user's gizmo preference is theirs again the moment they Stop Editing / deselect.
        private static bool s_keepGizmosOn;
        public static void KeepGizmosVisibleWhileEditing(bool editing)
        {
            if (editing == s_keepGizmosOn) return;
            s_keepGizmosOn = editing;
            // Tell the component to stop drawing its Cast Light range spheres: they are OUR gizmos
            // (OnDrawGizmosSelected), drawn in the shape's colour, and they sit exactly over the points
            // being edited.  Nothing to do with Unity's own Light gizmos.
            VectorShapeLine.SuppressCastLightGizmos = editing;
            if (editing) EditorApplication.update += ForceGizmosTick;
            else         EditorApplication.update -= ForceGizmosTick;
            SceneView.RepaintAll();
        }
        private static void ForceGizmosTick()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv != null && !sv.drawGizmos)
            {
                sv.drawGizmos = true;     // edit handles live in the gizmo pass — keep it on to edit
                sv.Repaint();
            }
        }

        public static void DrawShapeScene(VectorShape shape, Matrix4x4 matrix)
        {
            if (shape == null || shape.PointCount < 2) return;

            // Set the drag flag HERE, not in DeferRebuildThrottled.  Rebuilds during a drag do not go
            // through the throttle at all — they come from the Hub inspector's OnSceneGUI (GUI.changed ->
            // RebuildActive) and from VectorShapeBase.LateUpdate.  Both bypassed the flag, so the cheap
            // drag path never ran (the log read `dragPreview=False` while dragging).  This runs on every
            // OnSceneGUI, whichever path then rebuilds.
            VectorShapeLine.EditorDragPreview = IsDragging;

            SuppressUnitySelectionOutline();

            if (s_snapEnabled)
                DrawSnapGrid(matrix, shape);

            DrawCurves(shape, matrix);

            // Point dragging runs FIRST so a click directly ON a control point always moves
            // that point.  This matters most for PATH endpoints: the first/last points sit at
            // the extremes of the shape — right under the bounding-box CORNER scale handles —
            // so when the scale/move/rotate gizmos ran first they consumed the click and the
            // endpoints appeared frozen (interior points, being inside the box, were unaffected,
            // which is why only the ends were stuck).  The point handler consumes the event ONLY
            // on a direct hit (FindNearestPoint within 15 px → e.Use); a click on a corner with
            // no point, on an offset tangent handle, or on empty space finds nothing and passes
            // straight through to the gizmo / tangent / add-point handlers below.  Those gizmos
            // already guard with `if (s_isDraggingPoints) return;`, so once a point drag starts
            // they correctly stand down — the original last-place ordering just never let that
            // flag get set in time.
            DrawPointsAndHandleDrag(shape, matrix);

            // Tangent handles run BEFORE the whole-shape gizmos for the same reason points do:
            // a tangent handle of the selected point can sit right over a bounding-box CORNER,
            // where the rotation ring (a wide ~48 px screen zone) or a scale square would otherwise
            // consume the click via their own zone checks and the tangent would never get selected.
            // The tangent's FreeMoveHandle only grabs when it's the nearest control (the user is
            // actually on it) and then consumes the event, so a click on a bare corner still falls
            // through to the gizmos below.
            DrawTangentHandles(shape, matrix);

            // Whole-shape bounding-box handles.  Order among themselves matters:
            //     1. Scale  — tightest pick zone (≤14 px around each corner square)
            //     2. Move   — tight zone around bounding-box centre (24 px)
            //     3. Rotate — wide ring around each corner (up to 48 px)
            //   Putting Move BEFORE Rotate ensures that for small shapes (where the rotation
            //   ring may reach near the centre) a centre click still triggers move, not rotate.
            // Hidden = fully skipped, not just invisible: these also register the scale / move / rotate hit
            // targets, and leaving those live under an invisible box would swallow clicks meant for points.
            // All THREE are gated together — they are one gizmo family, and the toggle's label promises
            // move / rotate / scale.  (Gating only the dashed box left the blue move icon and the rotation
            // arcs floating with nothing to belong to.)
            if (ShowBoundingBox)
            {
                DrawShapeBoundingScaleHandles(shape, matrix);
                DrawShapeMoveHandle(shape, matrix);
                DrawShapeRotationHandles(shape, matrix);
            }
            HandleAddPoint(shape, matrix);
            HandleRectSelection(shape, matrix);
            HandleDeletePoint(shape);

            // The point/handle VISUALS above are drawn with Handles, which Unity renders in the gizmo
            // pass — so the Scene view's master "Gizmos" toggle hides them (the click interaction above
            // still runs, you just can't SEE the points).  When gizmos are OFF, draw the point markers as
            // a 2D GUI overlay (never gated) so the shape stays editable.
            DrawGizmoOffPointOverlay(shape, matrix);
        }

        // 2D fallback markers so the shape's points stay visible (and grabbable) when the Scene view's
        // Gizmos toggle is OFF.  IMGUI/GUI drawing is not part of the gizmo pass, so it always renders.
        private static void DrawGizmoOffPointOverlay(VectorShape shape, Matrix4x4 matrix)
        {
            if (Event.current.type != EventType.Repaint) return;
            var sv = SceneView.currentDrawingSceneView;
            if (sv == null || sv.drawGizmos) return;   // only when the master Gizmos toggle is OFF

            Handles.BeginGUI();
            for (int c = 0, cc = ContourCount(); c < cc; c++)
            for (int p = 0, pn = ContourLength(shape, c); p < pn; p++)
            {
                int i = Composite(c, p);   // composite: contour 0 is `shape`, 1.. are the line's extras
                Vector3 world = ToSurface(matrix.MultiplyPoint3x4(GetPt(shape, i).position));
                Vector2 g = HandleUtility.WorldToGUIPoint(world);
                const float r = 5f;
                var rect  = new Rect(g.x - r, g.y - r, r * 2f, r * 2f);
                Color fill = s_selectedPoints.Contains(i) ? HandleStyles.SelectedPointColor
                                                          : new Color(1f, 1f, 1f, 0.95f);
                EditorGUI.DrawRect(rect, fill);
                // dark 1px outline so it reads on bright terrain
                Color o = new Color(0f, 0f, 0f, 0.85f);
                EditorGUI.DrawRect(new Rect(rect.x,          rect.y,           rect.width, 1f), o);
                EditorGUI.DrawRect(new Rect(rect.x,          rect.yMax - 1f,   rect.width, 1f), o);
                EditorGUI.DrawRect(new Rect(rect.x,          rect.y,           1f, rect.height), o);
                EditorGUI.DrawRect(new Rect(rect.xMax - 1f,  rect.y,           1f, rect.height), o);
            }
            Handles.EndGUI();
        }

        public static void RestoreUnitySelectionOutline()
        {
            if (s_outlineWasDisabled)
            {
                SetAnnotationBool("showSelectionOutline", s_previousOutlineState);
                s_outlineWasDisabled = false;
            }
            if (s_wireWasDisabled)
            {
                SetAnnotationBool("showSelectionWire", s_previousWireState);
                s_wireWasDisabled = false;
            }
        }

        private static bool s_wireWasDisabled;
        private static bool s_previousWireState;

        private static void SuppressUnitySelectionOutline()
        {
            if (!s_outlineWasDisabled)
            {
                bool current = GetAnnotationBool("showSelectionOutline");
                if (current)
                {
                    s_previousOutlineState = true;
                    SetAnnotationBool("showSelectionOutline", false);
                    s_outlineWasDisabled = true;
                }
            }

            if (!s_wireWasDisabled)
            {
                bool current = GetAnnotationBool("showSelectionWire");
                if (current)
                {
                    s_previousWireState = true;
                    SetAnnotationBool("showSelectionWire", false);
                    s_wireWasDisabled = true;
                }
            }
        }

        private static bool GetAnnotationBool(string propertyName)
        {
            var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AnnotationUtility");
            if (type == null) return false;
            var prop = type.GetProperty(propertyName,
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (prop == null) return false;
            return (bool)prop.GetValue(null);
        }

        private static void SetAnnotationBool(string propertyName, bool value)
        {
            var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AnnotationUtility");
            if (type == null) return;
            var prop = type.GetProperty(propertyName,
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (prop == null) return;
            prop.SetValue(null, value);
        }

        #region Grid Snapping

        private static Vector2 SnapPosition(Vector2 pos)
        {
            if (!s_snapEnabled) return pos;
            return new Vector2(
                Mathf.Round(pos.x / s_snapSize) * s_snapSize,
                Mathf.Round(pos.y / s_snapSize) * s_snapSize
            );
        }

        private static void DrawSnapGrid(Matrix4x4 matrix, VectorShape shape)
        {
            Vector2 min = (Vector2)shape.Points[0].position;
            Vector2 max = min;
            for (int i = 1; i < shape.PointCount; i++)
            {
                min = Vector2.Min(min, (Vector2)shape.Points[i].position);
                max = Vector2.Max(max, (Vector2)shape.Points[i].position);
            }

            float padding = s_snapSize * 5f;
            min -= Vector2.one * padding;
            max += Vector2.one * padding;

            min = new Vector2(
                Mathf.Floor(min.x / s_snapSize) * s_snapSize,
                Mathf.Floor(min.y / s_snapSize) * s_snapSize
            );
            max = new Vector2(
                Mathf.Ceil(max.x / s_snapSize) * s_snapSize,
                Mathf.Ceil(max.y / s_snapSize) * s_snapSize
            );

            Handles.color = HandleStyles.SnapGridColor;
            for (float x = min.x; x <= max.x; x += s_snapSize)
            {
                Vector3 from = matrix.MultiplyPoint3x4(new Vector2(x, min.y));
                Vector3 to = matrix.MultiplyPoint3x4(new Vector2(x, max.y));
                Handles.DrawLine(from, to);
            }
            for (float y = min.y; y <= max.y; y += s_snapSize)
            {
                Vector3 from = matrix.MultiplyPoint3x4(new Vector2(min.x, y));
                Vector3 to = matrix.MultiplyPoint3x4(new Vector2(max.x, y));
                Handles.DrawLine(from, to);
            }
        }

        #endregion

        #region Curve Drawing

        private const int k_CurveSamples = 30;

        private static void DrawCurves(VectorShape shape, Matrix4x4 matrix)
        {
            var points = new List<Vector3>();

            // Prefer the line's ACTUAL rendered polyline (smooth Catmull-Rom + draped + dense) so the
            // preview matches the rendered line exactly — instead of the raw per-point bezier, which
            // is a different, often faceted curve for a "Smooth Curve" path.  Already-final positions,
            // so no ToSurface re-projection.
            if (PreviewCurveOverride != null && PreviewCurveOverride.Count >= 2)
            {
                var poly = PreviewCurveOverride;
                for (int i = 0; i < poly.Count; i++)
                    points.Add(matrix.MultiplyPoint3x4(poly[i]));
            }
            else
            {
                for (int i = 0; i < shape.SegmentCount; i++)
                {
                    shape.GetSegmentPoints(i, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3);
                    int nextIndex = NextIn(shape, i);
                    float z0 = GetPt(shape, i).position.z;
                    float z3 = GetPt(shape, nextIndex).position.z;

                    int startSample = (i == 0) ? 0 : 1;
                    for (int s = startSample; s <= k_CurveSamples; s++)
                    {
                        float t = s / (float)k_CurveSamples;
                        Vector2 pt = BezierUtility.EvaluateCubic(p0, p1, p2, p3, t);
                        points.Add(ToSurface(matrix.MultiplyPoint3x4(new Vector3(pt.x, pt.y, Mathf.Lerp(z0, z3, t)))));
                    }
                }
            }

            if (points.Count < 2) return;

            Handles.color = HandleStyles.CurveColor.linear;
            Handles.DrawAAPolyLine(Texture2D.whiteTexture, HandleStyles.CurveWidth, points.ToArray());

            // The EXTRA contours' curves. Stage 2 gave a counter real handles, but the preview curve above
            // walks shape.GetSegmentPoints — contour 0 only — so a hole's points appeared as handles floating
            // with nothing joining them. This is a separate additive pass: it re-evaluates each extra
            // contour's own cubics and draws them, touching none of the drawing above.
            DrawExtraContourCurves(shape, matrix);

            if (s_hoveredSegmentIndex >= 0 && s_hoveredSegmentIndex < shape.SegmentCount)
            {
                shape.GetSegmentPoints(s_hoveredSegmentIndex,
                    out Vector2 hp0, out Vector2 hp1, out Vector2 hp2, out Vector2 hp3);
                int hNext = NextIn(shape, s_hoveredSegmentIndex);
                float hz0 = GetPt(shape, s_hoveredSegmentIndex).position.z;
                float hz3 = GetPt(shape, hNext).position.z;

                // ── Highlight the RENDERED polyline, not a re-derived curve ──────────────────────────
                // The rendered line is bezier -> subdivide -> drape -> bridge-refine -> fillet -> dedupe.
                // Re-deriving it from the bezier (even projected to the surface) reproduces none of those
                // stages, so the highlight drifts off the line it is meant to trace.  Taking the actual
                // polyline between the segment's two conformed anchors is exact by definition.
                Vector3[] hoverPts = null;
                var rendered = PreviewCurveOverride;
                if (rendered != null && rendered.Count > 2 && SurfaceTangentFrame != null)
                {
                    int hj = NextIn(shape, s_hoveredSegmentIndex);
                    if (SurfaceTangentFrame(s_hoveredSegmentIndex, out Vector3 haW, out _, out _) &&
                        SurfaceTangentFrame(hj, out Vector3 hbW, out _, out _))
                    {
                        int ia = NearestRenderedIndex(rendered, matrix, haW);
                        int ib = NearestRenderedIndex(rendered, matrix, hbW);
                        if (ia >= 0 && ib >= 0 && ia != ib)
                        {
                            var seg = new List<Vector3>(32);
                            int n = rendered.Count;
                            // Walk FORWARD from ia to ib, wrapping for a closed shape so the seam segment
                            // highlights the short way round instead of the whole loop.
                            int steps = (ib - ia + n) % n;
                            if (steps > 0 && steps < n)
                            {
                                for (int k = 0; k <= steps; k++)
                                    seg.Add(matrix.MultiplyPoint3x4(rendered[(ia + k) % n]));
                                if (seg.Count >= 2) hoverPts = seg.ToArray();
                            }
                        }
                    }
                }

                if (hoverPts == null)
                hoverPts = BuildHoverFromCurve(shape, matrix, hp0, hp1, hp2, hp3, hz0, hz3);

                Handles.color = HandleStyles.HoverSegmentColor.linear;
                Handles.DrawAAPolyLine(Texture2D.whiteTexture, HandleStyles.CurveWidth + 1f, hoverPts);
            }
        }

        /// <summary>Index of the rendered-polyline point nearest a world position.</summary>
        private static int NearestRenderedIndex(System.Collections.Generic.IReadOnlyList<Vector3> pts,
                                                Matrix4x4 matrix, Vector3 world)
        {
            int best = -1; float bestSq = float.MaxValue;
            for (int i = 0; i < pts.Count; i++)
            {
                float d = (matrix.MultiplyPoint3x4(pts[i]) - world).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = i; }
            }
            return best;
        }

        /// <summary>Fallback hover curve for shapes with no rendered polyline to borrow (flat shapes).</summary>
        private static Vector3[] BuildHoverFromCurve(VectorShape shape, Matrix4x4 matrix,
                                                     Vector2 hp0, Vector2 hp1, Vector2 hp2, Vector2 hp3,
                                                     float hz0, float hz3)
        {
                var hoverPts = new Vector3[k_CurveSamples + 1];
                for (int s = 0; s <= k_CurveSamples; s++)
                {
                    float t = s / (float)k_CurveSamples;
                    // Follow the SURFACE-frame curve (what's actually rendered) when conforming; the flat
                    // bezier + ToSurface below is a different path and drew a jagged ghost beside the line.
                    if (TryGetSurfaceSegmentPoint(shape, s_hoveredSegmentIndex, t, out hoverPts[s]))
                    {
                        // …and then DRAPE it, exactly as the rendered line is draped.  The surface-frame
                        // bezier is only the curve BEFORE DrapeLineOntoGround: between two anchors it bows
                        // off the surface (it is a chord through a curved target), and the drape is what
                        // pulls it back down.  Sampling the un-draped curve is why the highlight sometimes
                        // swings far away from the line it is supposed to be tracing.
                        hoverPts[s] = ToSurface(hoverPts[s]);
                    }
                    else
                    {
                        Vector2 pt = BezierUtility.EvaluateCubic(hp0, hp1, hp2, hp3, t);
                        // Drape onto the conform surface so the highlighted segment sits ON the rendered
                        // (conformed) line, not on the flat shape plane below it.
                        hoverPts[s] = ToSurface(matrix.MultiplyPoint3x4(new Vector3(pt.x, pt.y, Mathf.Lerp(hz0, hz3, t))));
                    }
                }
                return hoverPts;
        }

        #endregion

        #region Point Selection, Drawing, and Dragging

        /// <summary>
        /// Custom mouse-event-driven point handling.
        /// Draws points as dots and handles selection + dragging via raw mouse events,
        /// bypassing Unity's handle system to avoid event-consumption conflicts.
        /// </summary>
        private static void DrawPointsAndHandleDrag(VectorShape shape, Matrix4x4 matrix)
        {
            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;

            // Safety net: if hotControl is 0 (released by Unity or another handler) while
            // we still think we're dragging, the MouseUp was processed out-of-band.
            // Clear the stale drag state and force a repaint so settle logic runs.
            if (s_isDraggingPoints && GUIUtility.hotControl == 0
                && e.type != EventType.MouseDown && e.type != EventType.Layout)
            {
                s_isDraggingPoints = false;
                s_dragStartPositions.Clear();
                GUI.changed = true;
                SceneView.RepaintAll();
            }

            if (e.type == EventType.Repaint)
            {
                for (int c = 0, cc = ContourCount(); c < cc; c++)
                for (int p = 0, pn = ContourLength(shape, c); p < pn; p++)
                {
                    int i = Composite(c, p);
                    Vector3 worldPos = ToSurface(matrix.MultiplyPoint3x4(GetPt(shape, i).position));
                    float size = HandleUtility.GetHandleSize(worldPos) * HandleStyles.PointHandleSize;
                    bool isSelected = s_selectedPoints.Contains(i);

                    if (isSelected)
                    {
                        Handles.color = HandleStyles.SelectedPointColor;
                        DrawFilledSquare(worldPos, size);
                    }
                    else
                    {
                        Handles.color = HandleStyles.PointColor;
                        DrawHollowSquare(worldPos, size);
                    }
                }
            }

            // Register for nearest-control detection during Layout
            if (e.type == EventType.Layout)
            {
                for (int c = 0, cc = ContourCount(); c < cc; c++)
                for (int p = 0, pn = ContourLength(shape, c); p < pn; p++)
                {
                    int i = Composite(c, p);
                    Vector3 worldPos = ToSurface(matrix.MultiplyPoint3x4(GetPt(shape, i).position));
                    float dist = HandleUtility.DistanceToCircle(worldPos,
                        HandleUtility.GetHandleSize(worldPos) * HandleStyles.PointHandleSize);
                    HandleUtility.AddControl(controlId, dist);
                }
            }

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && !e.shift && !e.alt)
                    {
                        int nearest = FindNearestPoint(shape, matrix, e.mousePosition);
                        if (nearest >= 0)
                        {
                            if (e.control || e.command)
                            {
                                if (s_selectedPoints.Contains(nearest))
                                {
                                    s_selectedPoints.Remove(nearest);
                                    s_primarySelection = s_selectedPoints.Count > 0 ? GetFirstSelected() : -1;
                                }
                                else
                                {
                                    s_selectedPoints.Add(nearest);
                                    s_primarySelection = nearest;
                                }
                            }
                            else
                            {
                                if (!s_selectedPoints.Contains(nearest))
                                {
                                    s_selectedPoints.Clear();
                                    s_selectedPoints.Add(nearest);
                                    s_primarySelection = nearest;
                                }
                            }

                            s_isDraggingPoints = true;
                            s_dragMouseStart = e.mousePosition;
                            s_dragStartPositions.Clear();
                            foreach (int idx in s_selectedPoints)
                            {
                                if (IsValidIndex(shape, idx))
                                    s_dragStartPositions[idx] = GetPt(shape, idx).position;
                            }

                            GUIUtility.hotControl = controlId;
                            e.Use();
                            GUI.changed = true;
                        }
                        else if (s_selectedPoints.Count > 0 &&
                                 !ClickNearHandle(shape, matrix, e.mousePosition, SurfaceProjector) &&
                                 !IsNearSegment(shape, matrix, e.mousePosition))
                        {
                            // Only deselect on a click that's CLEARLY empty — not a near-miss next
                            // to a point/tangent (those would otherwise lose the selection and read
                            // as "the handle won't select").
                            s_selectedPoints.Clear();
                            s_primarySelection = -1;
                            GUI.changed = true;
                        }
                    }
                    break;

                case EventType.MouseDrag:
                    if (s_isDraggingPoints && GUIUtility.hotControl == controlId)
                    {
                        Vector2 mouseDelta = e.mousePosition - s_dragMouseStart;

                        if (mouseDelta.sqrMagnitude > 0.01f && s_dragStartPositions.Count > 0)
                        {
                            Undo.RecordObject(shape, "Move Shape Points");

                            int refIdx = s_primarySelection >= 0 ? s_primarySelection : GetFirstSelected();
                            if (refIdx >= 0 && s_dragStartPositions.ContainsKey(refIdx))
                            {
                                Vector3 refOrigPos = s_dragStartPositions[refIdx];
                                // Conforming shapes author on the flat plane (z = 0): the drag plane sits at
                                // the shape's base, so depth is left entirely to the conform projection.
                                if (PlanarAuthoring) refOrigPos.z = 0f;
                                Vector3 refWorldOrig = matrix.MultiplyPoint3x4(refOrigPos);

                                Ray origRay = HandleUtility.GUIPointToWorldRay(s_dragMouseStart);
                                Ray currRay = HandleUtility.GUIPointToWorldRay(e.mousePosition);

                                Vector3 forward = matrix.GetColumn(2).normalized;
                                if (forward.sqrMagnitude < 0.001f)
                                    forward = Vector3.forward;

                                Plane plane = new Plane(forward, refWorldOrig);

                                if (plane.Raycast(origRay, out float origDist) &&
                                    plane.Raycast(currRay, out float currDist))
                                {
                                    Vector3 worldOrigHit = origRay.GetPoint(origDist);
                                    Vector3 worldCurrHit = currRay.GetPoint(currDist);

                                    // Conform surface snap ("draw on the model", shrink-wrap style): when the
                                    // shape is conforming, drag by where the MOUSE points on the MODEL
                                    // (mouse-ray vs conform colliders) rather than where it crosses the
                                    // abstract shape plane — and carry the FULL 3D delta, so the point's
                                    // local depth (z) tracks the picked surface.  Combined with the
                                    // nearest-crossing drape in TryConformRaw, the point then stays on the
                                    // exact face under the cursor — ledges and recesses included — instead
                                    // of being re-projected onto the first face along a fixed axis.
                                    // Either ray missing → classic in-plane drag.
                                    bool surfaceSnapped = false;
                                    var surfRay = SurfaceDragRaycaster;
                                    if (surfRay != null)
                                    {
                                        Vector3? so = surfRay(origRay);
                                        Vector3? sc = surfRay(currRay);

                                        // The GRAB ray is allowed to miss.  Handles sit lifted above the
                                        // surface, so for a point near an EDGE the ray through its handle
                                        // passes just outside the silhouette — requiring a hit here made those
                                        // points completely undraggable ("some points won't move").  The
                                        // anchor's own position is a perfectly good reference.
                                        Vector3 originRef = so ?? refWorldOrig;

                                        Vector3 currRef;
                                        if (sc.HasValue) currRef = sc.Value;                    // cursor on the model
                                        else if (SurfaceTangentFrame != null &&
                                                 SurfaceTangentFrame(refIdx, out Vector3 fa, out Vector3 ft1, out Vector3 ft2) &&
                                                 Vector3.Cross(ft1, ft2).sqrMagnitude > 1e-12f)
                                        {
                                            // Cursor left the model: keep sliding along the anchor's SURFACE
                                            // tangent plane instead of freezing the whole drag.  Motion stays
                                            // in the surface, so it can't rocket off the way a flat-plane
                                            // fallback did, and the drape re-projects it afterwards.
                                            var surfPlane = new Plane(Vector3.Cross(ft1, ft2).normalized, originRef);
                                            currRef = surfPlane.Raycast(currRay, out float sd)
                                                ? currRay.GetPoint(sd) : originRef;
                                        }
                                        else currRef = originRef;

                                        worldOrigHit = originRef;
                                        worldCurrHit = currRef;
                                        surfaceSnapped = true;   // always tracking now — no dead zone
                                        if (VectorShapeLine.s_conformDebugLog)
                                            Debug.Log($"[VSConform] DRAG P{refIdx} onModel={sc.HasValue} grabHit={so.HasValue} " +
                                                      $"curr={currRef.ToString("F3")}");
                                    }

                                    Vector3 localOrigHit = matrix.inverse.MultiplyPoint3x4(worldOrigHit);
                                    Vector3 localCurrHit = matrix.inverse.MultiplyPoint3x4(worldCurrHit);

                                    Vector3 localDelta = localCurrHit - localOrigHit;

                                    if (s_snapEnabled)
                                    {
                                        Vector2 snappedRef = SnapPosition((Vector2)refOrigPos + (Vector2)localDelta);
                                        Vector2 snapDelta  = snappedRef - (Vector2)refOrigPos;
                                        localDelta = new Vector3(snapDelta.x, snapDelta.y, localDelta.z);
                                    }

                                    // No freeze guard here any more.  It used to hold every point whenever the
                                    // cursor ray left the model, which also killed the drag outright when the
                                    // GRAB ray missed (edge points).  The surface-tangent-plane fallback above
                                    // keeps motion on the surface, so there's nothing left to guard against.
                                    foreach (var kvp in s_dragStartPositions)
                                    {
                                        if (!IsValidIndex(shape, kvp.Key)) continue;
                                        var pt = GetPt(shape, kvp.Key);
                                        Vector3 target = new Vector3(
                                            kvp.Value.x + localDelta.x,
                                            kvp.Value.y + localDelta.y,
                                            pt.position.z);
                                        if (surfaceSnapped)
                                        {
                                            if (kvp.Key == refIdx)
                                            {
                                                // The GRABBED point takes the EXACT picked surface position —
                                                // full 3D, straight from the camera ray's first hit — so the
                                                // vertex sits precisely on the face under the cursor.  (Mixing
                                                // delta-XY with absolute depth left the point slightly OFF the
                                                // surface on steep faces, and the re-projection could then flip
                                                // it to the other side — the above/under-face confusion.)
                                                target = localCurrHit;
                                                if (s_snapEnabled)
                                                {
                                                    Vector2 sp2 = SnapPosition((Vector2)target);
                                                    target.x = sp2.x; target.y = sp2.y;
                                                }
                                            }
                                            else
                                            {
                                                // Other selected points: keep their depth and shift in-plane —
                                                // the rebuild's conform walk re-drapes them onto the surface.
                                                // (Re-projecting them here per-frame used the long-range
                                                // projector and could yank them onto far faces.)
                                                target.z = kvp.Value.z + localDelta.z;
                                            }
                                        }
                                        if (PlanarAuthoring) target.z = 0f;   // keep conforming shapes planar
                                        pt.position = target;
                                        SetPt(shape, kvp.Key, pt);
                                        SyncPointToAnimatable(kvp.Key, pt);
                                    }
                                }
                            }
                        }

                        e.Use();
                        GUI.changed = true;
                    }
                    break;

                case EventType.MouseUp:
                    if (s_isDraggingPoints && GUIUtility.hotControl == controlId)
                    {
                        s_isDraggingPoints = false;
                        s_dragStartPositions.Clear();
                        GUIUtility.hotControl = 0;
                        e.Use();
                        // Mark changed so hub.RebuildActive() runs this frame (the last
                        // drag position is committed), then repaint so FitRectToShape /
                        // FitRectForOutput fire immediately (IsDragging is now false).
                        GUI.changed = true;
                        SceneView.RepaintAll();
                    }
                    break;
            }
        }

        private static int FindNearestPoint(VectorShape shape, Matrix4x4 matrix, Vector2 mousePos)
        {
            int nearest = -1;
            float nearestDist = HandleStyles.PickDistance;

            for (int c = 0, cc = ContourCount(); c < cc; c++)
            for (int p = 0, pn = ContourLength(shape, c); p < pn; p++)
            {
                int i = Composite(c, p);
                Vector3 worldPos = ToSurface(matrix.MultiplyPoint3x4(GetPt(shape, i).position));
                Vector2 screenPos = HandleUtility.WorldToGUIPoint(worldPos);
                float dist = Vector2.Distance(mousePos, screenPos);
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearest = i;
                }
            }

            return nearest;
        }

        /// <summary>
        /// True when the cursor is within a generous guard radius of ANY control point (draped via
        /// <paramref name="projector"/> when conforming) or the selected point's tangent handles —
        /// i.e. the click is "meant for the shape".  Used to stop a near-miss from deselecting the
        /// point OR (in the inspector) switching selection to whatever GameObject sits under the
        /// cursor — which on a conformed path is the TERRAIN that fills the view, the exact reason
        /// points "couldn't be chosen" there.
        /// </summary>
        private static bool ClickNearHandle(VectorShape shape, Matrix4x4 matrix, Vector2 mousePos,
            System.Func<Vector3, Vector3> projector)
        {
            if (shape == null) return false;
            for (int c = 0, cc = ContourCount(); c < cc; c++)
            for (int p = 0, pn = ContourLength(shape, c); p < pn; p++)
                if (NearHandle(matrix, GetPt(shape, Composite(c, p)).position, projector, mousePos)) return true;

            // Selected point's tangent handles — at their DISPLAYED positions (zero-tangent fallback
            // + min-screen extension), matching DrawSingleTangent EXACTLY.  Using the displayed spot
            // (not the raw OutTangentWorld, which sits ON the point when the tangent is zero) is what
            // lets a near-click on an endpoint's drawn handle count as "on the shape" — otherwise the
            // point is deselected here and the tangent handler bails (s_primarySelection < 0), the
            // exact reason the begin/end handles "won't grab".
            if (!SuppressTangentHandles && s_selectedPoints.Count == 1
                && IsValidIndex(shape, s_primarySelection))
            {
                if (TryGetDisplayedTangent(shape, matrix, s_primarySelection, true, out Vector3 outW)
                    && Vector2.Distance(mousePos, HandleUtility.WorldToGUIPoint(outW)) <= HandleStyles.HandleGuardDistance) return true;
                if (TryGetDisplayedTangent(shape, matrix, s_primarySelection, false, out Vector3 inW)
                    && Vector2.Distance(mousePos, HandleUtility.WorldToGUIPoint(inW)) <= HandleStyles.HandleGuardDistance) return true;
            }
            return false;
        }

        private static bool NearHandle(Matrix4x4 matrix, Vector3 localPos,
            System.Func<Vector3, Vector3> projector, Vector2 mousePos)
        {
            Vector3 w = matrix.MultiplyPoint3x4(localPos);
            if (projector != null) w = projector(w);
            return Vector2.Distance(mousePos, HandleUtility.WorldToGUIPoint(w)) <= HandleStyles.HandleGuardDistance;
        }

        /// <summary>
        /// World position (draped) where a point's tangent handle is actually DRAWN — including the
        /// zero-tangent fallback direction and the min-screen-distance extension — so the click guard
        /// and DrawSingleTangent agree on WHERE the handle is.  Returns false when that tangent isn't
        /// shown (an open endpoint's outer side).  Mirrors DrawSingleTangent's math exactly.
        /// </summary>
        private static bool TryGetDisplayedTangent(VectorShape shape, Matrix4x4 matrix, int pointIndex,
            bool isOutTangent, out Vector3 tangentWorld)
        {
            tangentWorld = default;
            if (shape == null || !IsValidIndex(shape, pointIndex)) return false;

            bool canShow = isOutTangent
                ? HasSegmentAfter(shape, pointIndex)
                : (PointOf(pointIndex) > 0 || ContourClosed(shape, ContourOf(pointIndex)));
            if (!canShow) return false;

            var point = GetPt(shape, pointIndex);
            Vector3 worldPos = ToSurfaceTangent(matrix.MultiplyPoint3x4(point.position));
            Vector2 tangent  = isOutTangent ? point.outTangent : point.inTangent;
            bool tangentIsZero = tangent.sqrMagnitude < 0.0001f;

            int neighborIdx = isOutTangent
                ? NextIn(shape, pointIndex)
                : PrevIn(shape, pointIndex);
            Vector2 neighborPos = (Vector2)GetPt(shape, neighborIdx).position;
            // Toward the NEIGHBOUR, for both sides — no negation.
            //
            // inTangent is the offset from this anchor to the incoming segment's second control point, which
            // lies between the PREVIOUS point and this one (the SVG parser writes inT = control - anchor, and
            // GetSegmentPoints reads p2 = p3 + inTangent). So the in-handle belongs on the prev side. Negating
            // it put the fallback handle on the far side of the anchor, pointing away from the shape — the
            // "wrong direction" on a corner point, and it also meant dragging it started by flipping it.
            Vector2 fallbackDir = (neighborPos - (Vector2)point.position).normalized;

            // A THIRD OF THE LEG, not a fixed 0.15 world units. 0.15 is most of a letter on an SVG fitted
            // to ~1 unit, and a speck on a large path — the classic bezier default is a third of the distance
            // to the neighbour, which is scale-free and lands where the curve would actually bend.
            float legLen = Vector2.Distance(neighborPos, (Vector2)point.position);
            Vector2 displayTangent = tangentIsZero
                ? fallbackDir * Mathf.Max(1e-4f, legLen / 3f)
                : tangent;
            tangentWorld = TangentHandleWorld(matrix, pointIndex, point.position, displayTangent);   // must match DrawSingleTangent

            Vector2 screenPoint   = HandleUtility.WorldToGUIPoint(worldPos);
            Vector2 screenTangent = HandleUtility.WorldToGUIPoint(tangentWorld);
            float   screenDist    = Vector2.Distance(screenPoint, screenTangent);
            // Clamp the FALLBACK into a comfortable screen band. Only the fallback: a real authored tangent
            // is the user's data and is never rescaled, or dragging one would fight the display.
            float clamped = Mathf.Clamp(screenDist, HandleStyles.MinTangentScreenDistance,
                                                    HandleStyles.MaxTangentScreenDistance);
            if (tangentIsZero && !Mathf.Approximately(clamped, screenDist))
            {
                float scale = clamped / Mathf.Max(screenDist, 0.01f);
                tangentWorld = TangentHandleWorld(matrix, pointIndex, point.position, displayTangent * scale);   // must match DrawSingleTangent
            }
            else if (!tangentIsZero && screenDist < HandleStyles.MinTangentScreenDistance)
            {
                float scale = HandleStyles.MinTangentScreenDistance / Mathf.Max(screenDist, 0.01f);
                tangentWorld = TangentHandleWorld(matrix, pointIndex, point.position, displayTangent * scale);
            }
            return true;
        }

        /// <summary>Inspector-facing overload: builds the same matrix DrawShapeScene uses.</summary>
        public static bool IsClickNearEditingHandle(VectorShape shape, Transform transform,
            Vector2 boundsOffset, Vector2 mousePos, System.Func<Vector3, Vector3> projector)
        {
            if (shape == null || transform == null) return false;
            Matrix4x4 matrix = transform.localToWorldMatrix;
            if (boundsOffset.sqrMagnitude > 0.0001f)
                matrix *= Matrix4x4.Translate(new Vector3(boundsOffset.x, boundsOffset.y, 0f));
            return ClickNearHandle(shape, matrix, mousePos, projector);
        }

        #region Whole-Shape Scale Gizmo

        /// <summary>
        /// Draws a bounding rectangle around the whole shape with 8 scale handles
        /// (4 corners + 4 edge midpoints). Lets the user uniformly or axis-aligned
        /// scale every point and tangent in the shape relative to the opposite
        /// corner/edge as a pivot.
        ///
        ///  • Corner handles scale on both axes (hold Shift for uniform).
        ///  • Edge handles scale on one axis only.
        ///  • Original point positions are captured at MouseDown so dragging the
        ///    bounds outward doesn't compound (which would cause exponential growth).
        ///
        /// The shape's own GameObject Transform is NOT touched — only the underlying
        /// VectorShape point data is modified, so animations, colliders, child
        /// objects, and everything else stay independent of this scaling.
        /// </summary>
        private static void DrawShapeBoundingScaleHandles(VectorShape shape, Matrix4x4 matrix)
        {
            if (shape == null || shape.PointCount < 2) return;
            if (s_isDraggingPoints || s_isDraggingRect || s_isRotating) return;

            Vector2 boundsMin, boundsMax;
            if (s_scaleHandleDragIdx >= 0 && s_scaleOrigPoints != null)
            {
                // Use captured bounds during the drag so handle positions stay stable.
                boundsMin = s_scaleOrigMin;
                boundsMax = s_scaleOrigMax;
            }
            else
            {
                ComputeShapeBounds(shape, out boundsMin, out boundsMax);
            }

            Vector2 size = boundsMax - boundsMin;
            if (size.x < 0.0001f || size.y < 0.0001f) return; // degenerate

            float midX = (boundsMin.x + boundsMax.x) * 0.5f;
            float midY = (boundsMin.y + boundsMax.y) * 0.5f;

            // 0..3 = corners (BL, BR, TR, TL), 4..7 = edge mids (B, R, T, L).
            Vector2[] handlesLocal =
            {
                new Vector2(boundsMin.x, boundsMin.y),
                new Vector2(boundsMax.x, boundsMin.y),
                new Vector2(boundsMax.x, boundsMax.y),
                new Vector2(boundsMin.x, boundsMax.y),
                new Vector2(midX,        boundsMin.y),
                new Vector2(boundsMax.x, midY),
                new Vector2(midX,        boundsMax.y),
                new Vector2(boundsMin.x, midY),
            };
            // The pivot for each handle is the opposite corner / edge midpoint.
            Vector2[] pivotsLocal =
            {
                new Vector2(boundsMax.x, boundsMax.y),
                new Vector2(boundsMin.x, boundsMax.y),
                new Vector2(boundsMin.x, boundsMin.y),
                new Vector2(boundsMax.x, boundsMin.y),
                new Vector2(midX,        boundsMax.y),
                new Vector2(boundsMin.x, midY),
                new Vector2(midX,        boundsMin.y),
                new Vector2(boundsMax.x, midY),
            };
            bool[] axisX = { true, true, true, true, false, true,  false, true  };
            bool[] axisY = { true, true, true, true, true,  false, true,  false };

            Event e = Event.current;
            int controlId = GUIUtility.GetControlID(FocusType.Passive);

            // ── Visuals ────────────────────────────────────────────────────────
            if (e.type == EventType.Repaint)
            {
                Vector3 bl = matrix.MultiplyPoint3x4(handlesLocal[0]);
                Vector3 br = matrix.MultiplyPoint3x4(handlesLocal[1]);
                Vector3 tr = matrix.MultiplyPoint3x4(handlesLocal[2]);
                Vector3 tl = matrix.MultiplyPoint3x4(handlesLocal[3]);

                Handles.color = new Color(0.35f, 0.75f, 1f, 0.65f);
                Handles.DrawDottedLine(bl, br, 4f);
                Handles.DrawDottedLine(br, tr, 4f);
                Handles.DrawDottedLine(tr, tl, 4f);
                Handles.DrawDottedLine(tl, bl, 4f);

                for (int i = 0; i < handlesLocal.Length; i++)
                {
                    Vector3 worldPos = matrix.MultiplyPoint3x4(handlesLocal[i]);
                    float h = HandleUtility.GetHandleSize(worldPos) * 0.07f;
                    Handles.color = (s_scaleHandleDragIdx == i)
                        ? new Color(1f, 0.85f, 0.2f)
                        : new Color(0.35f, 0.75f, 1f);
                    DrawFilledSquare(worldPos, h);
                }
            }

            // ── Hit registration ───────────────────────────────────────────────
            if (e.type == EventType.Layout)
            {
                for (int i = 0; i < handlesLocal.Length; i++)
                {
                    Vector3 worldPos = matrix.MultiplyPoint3x4(handlesLocal[i]);
                    float h = HandleUtility.GetHandleSize(worldPos) * 0.07f;
                    HandleUtility.AddControl(controlId, HandleUtility.DistanceToCircle(worldPos, h));
                }
            }

            // ── Mouse interaction ──────────────────────────────────────────────
            // We do NOT gate on HandleUtility.nearestControl here because Unity's
            // built-in transform-tool handles (Move/Scale gizmo) often claim the
            // nearest-control slot, which would block our input.  Instead we directly
            // compare cursor screen distance to our handles and pick if within
            // a generous threshold — same approach used by the per-point handles.
            const float pickThresholdPx = 14f;

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                int nearest = -1;
                float bestSqDist = pickThresholdPx * pickThresholdPx;
                for (int i = 0; i < handlesLocal.Length; i++)
                {
                    Vector3 worldPos = matrix.MultiplyPoint3x4(handlesLocal[i]);
                    Vector2 screenPos = HandleUtility.WorldToGUIPoint(worldPos);
                    float d = (screenPos - e.mousePosition).sqrMagnitude;
                    if (d < bestSqDist) { bestSqDist = d; nearest = i; }
                }

                if (nearest >= 0)
                {
                    s_scaleHandleDragIdx = nearest;
                    s_scaleOrigMin = boundsMin;
                    s_scaleOrigMax = boundsMax;
                    s_scaleOrigPoints = new List<ShapePoint>(shape.PointCount);
                    for (int j = 0; j < shape.PointCount; j++)
                        s_scaleOrigPoints.Add(shape.GetPoint(j));
                    CaptureExtrasForTransform();   // an SVG letter's counters scale WITH it

                    GUIUtility.hotControl = controlId;
                    e.Use();
                    GUI.changed = true;
                }
            }

            if (e.type == EventType.MouseDrag && s_scaleHandleDragIdx >= 0
                && GUIUtility.hotControl == controlId)
            {
                Vector2 center = new Vector2(midX, midY);
                ApplyScaleDrag(shape, matrix, handlesLocal, pivotsLocal, axisX, axisY,
                               s_scaleHandleDragIdx, e, center);
                e.Use();
                GUI.changed = true;
            }

            if ((e.type == EventType.MouseUp || e.type == EventType.MouseLeaveWindow)
                && s_scaleHandleDragIdx >= 0)
            {
                s_scaleHandleDragIdx = -1;
                s_scaleOrigPoints = null;
                s_xfOrigExtras    = null;
                if (GUIUtility.hotControl == controlId) GUIUtility.hotControl = 0;
                e.Use();
                GUI.changed = true;
                SceneView.RepaintAll();
            }
        }

        private static void ApplyScaleDrag(VectorShape shape, Matrix4x4 matrix,
            Vector2[] handlesLocal, Vector2[] pivotsLocal, bool[] axisX, bool[] axisY,
            int handleIdx, Event e, Vector2 boundsCenter)
        {
            Vector2 origHandle = handlesLocal[handleIdx];

            // Shift+Alt/Option = scale from bounding-box centre (Photoshop-style).
            // Alt alone also forces centre-pivot (without uniform).
            // Shift alone on a corner = uniform from opposite pivot (existing behaviour).
            bool fromCenter = e.alt;
            Vector2 pivot = fromCenter ? boundsCenter : pivotsLocal[handleIdx];

            // Project the cursor onto the shape's local plane to get a local-space hit.
            Vector3 worldOrigHandle = matrix.MultiplyPoint3x4(origHandle);
            Vector3 forward = matrix.GetColumn(2);
            forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
            Plane plane = new Plane(forward, worldOrigHandle);

            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (!plane.Raycast(ray, out float dist)) return;

            Vector3 localHit = matrix.inverse.MultiplyPoint3x4(ray.GetPoint(dist));
            Vector2 newHandle = new Vector2(localHit.x, localHit.y);

            // Scale ratio = (cursor distance from pivot) / (original handle distance from pivot).
            // This formula is identical whether the pivot is the opposite corner or the centre —
            // no multiplier needed. Using scaleRef=2 was wrong: it halved origD*, making the
            // initial ratio 0.5 and causing the shape to jump-shrink on drag start.
            float scaleX = 1f, scaleY = 1f;
            if (axisX[handleIdx])
            {
                float origDX = origHandle.x - pivot.x;
                float newDX  = newHandle.x  - pivot.x;
                if (Mathf.Abs(origDX) > 0.0001f) scaleX = newDX / origDX;
            }
            if (axisY[handleIdx])
            {
                float origDY = origHandle.y - pivot.y;
                float newDY  = newHandle.y  - pivot.y;
                if (Mathf.Abs(origDY) > 0.0001f) scaleY = newDY / origDY;
            }

            // Shift on a corner (with or without Alt) = uniform scale.
            if (e.shift && axisX[handleIdx] && axisY[handleIdx])
            {
                float s = Mathf.Abs(scaleX) > Mathf.Abs(scaleY) ? scaleX : scaleY;
                scaleX = s;
                scaleY = s;
            }

            Undo.RecordObject(shape, "Scale Vector Shape");

            var newPoints = new List<ShapePoint>(s_scaleOrigPoints.Count);
            for (int j = 0; j < s_scaleOrigPoints.Count; j++)
            {
                var pt = s_scaleOrigPoints[j];
                Vector2 delta = (Vector2)pt.position - pivot;
                pt.position = new Vector3(
                    pivot.x + delta.x * scaleX,
                    pivot.y + delta.y * scaleY,
                    pt.position.z);
                pt.inTangent = new Vector2(pt.inTangent.x * scaleX, pt.inTangent.y * scaleY);
                pt.outTangent = new Vector2(pt.outTangent.x * scaleX, pt.outTangent.y * scaleY);
                newPoints.Add(pt);
            }
            ApplyExtrasTransform(p =>
            {
                Vector2 d = (Vector2)p.position - pivot;
                p.position   = new Vector3(pivot.x + d.x * scaleX, pivot.y + d.y * scaleY, p.position.z);
                p.inTangent  = new Vector2(p.inTangent.x  * scaleX, p.inTangent.y  * scaleY);
                p.outTangent = new Vector2(p.outTangent.x * scaleX, p.outTangent.y * scaleY);
                return p;
            }, "Scale Vector Shape");
            shape.SetPoints(newPoints);

            // If a VectorShapeAnimatable is on this object, mirror the new state so
            // recording/keyframing observes the post-scale values.
            if (s_activeAnimatable != null)
            {
                Undo.RecordObject(s_activeAnimatable, "Scale Vector Shape");
                s_activeAnimatable.SyncFromShape();
                EditorUtility.SetDirty(s_activeAnimatable);
            }
        }

        // Cached polyline buffer reused across ComputeShapeBounds() calls within
        // the same scene-GUI frame.  PolylineGenerator allocates internally, so
        // calling Generate() multiple times per frame (bounding box, rotation
        // gizmo, move handle, fitting helpers) was both wasteful and a GC hot-spot.
        private static readonly List<Vector2> s_boundsPolylineCache = new List<Vector2>(128);

        /// <summary>
        /// Bounds of the *rendered* shape (curve samples), not just the anchor
        /// points.  Anchor-only bounds miss the bulge of bezier curves, which
        /// makes the editor's bounding-box visibly diverge from the rendered
        /// shape — especially after rotation, where corners no longer sit on
        /// axis-aligned positions.  Using the polyline keeps the visual gizmo
        /// in sync with what the user actually sees on screen.
        /// </summary>
        private static void ComputeShapeBounds(VectorShape shape, out Vector2 min, out Vector2 max)
        {
            PolylineGenerator.Generate(shape, s_boundsPolylineCache);

            if (s_boundsPolylineCache.Count >= 2)
            {
                min = max = s_boundsPolylineCache[0];
                for (int i = 1; i < s_boundsPolylineCache.Count; i++)
                {
                    min = Vector2.Min(min, s_boundsPolylineCache[i]);
                    max = Vector2.Max(max, s_boundsPolylineCache[i]);
                }
                return;
            }

            // Fallback: degenerate / linear-only shape — use anchor positions.
            min = max = (Vector2)shape.GetPoint(0).position;
            for (int i = 1; i < shape.PointCount; i++)
            {
                var p = (Vector2)shape.GetPoint(i).position;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
        }

        #endregion

        #region Whole-Shape Rotation Gizmo

        /// <summary>
        /// Rotation handles live in the ~20-38 px ring OUTSIDE each bounding-box corner.
        /// That zone is never claimed by the scale squares (≤14 px pick radius), so there
        /// are no input conflicts.  Hovering the zone shows Unity's RotateArrow cursor,
        /// exactly like Photoshop's Free-Transform corner behaviour.
        /// Drag to rotate all points around the bounding-box centre.
        /// Shift snaps to 15° increments.
        /// </summary>
        private static void DrawShapeRotationHandles(VectorShape shape, Matrix4x4 matrix)
        {
            if (shape == null || shape.PointCount < 2) return;
            if (s_scaleHandleDragIdx >= 0 || s_isDraggingPoints || s_isDraggingRect || s_isMovingShape) return;

            ComputeShapeBounds(shape, out Vector2 boundsMin, out Vector2 boundsMax);
            Vector2 localCenter = (boundsMin + boundsMax) * 0.5f;
            Vector3 worldCenter = matrix.MultiplyPoint3x4(localCenter);

            Vector3 fwd = matrix.GetColumn(2);
            fwd = fwd.sqrMagnitude < 0.0001f ? Vector3.forward : fwd.normalized;

            // 4 corners: BL, BR, TR, TL in local space
            Vector2[] cornersLocal =
            {
                new Vector2(boundsMin.x, boundsMin.y),
                new Vector2(boundsMax.x, boundsMin.y),
                new Vector2(boundsMax.x, boundsMax.y),
                new Vector2(boundsMin.x, boundsMax.y),
            };

            Event e = Event.current;
            int controlId = GUIUtility.GetControlID(FocusType.Passive);

            Camera cam = Camera.current;
            if (cam == null) return;

            // Screen-space corner positions (used for cursor zone & picking)
            Vector2 screenCenter = HandleUtility.WorldToGUIPoint(worldCenter);
            Vector2[] cornerScreen = new Vector2[4];
            for (int i = 0; i < 4; i++)
                cornerScreen[i] = HandleUtility.WorldToGUIPoint(matrix.MultiplyPoint3x4(cornersLocal[i]));

            // Rotation activates for any click within outerPx of a corner.
            // Scale handles (checked first, 14 px threshold) naturally consume inner clicks via
            // e.Use(), so there is no need for a donut gap — removing it makes the zone much
            // larger and easier to hit.
            const float outerPx = 48f;

            // ── Rotation cursor ────────────────────────────────────────────────
            // Activate ONLY when the mouse is on the INSIDE of a corner (between the
            // corner and the bounding-box centre).  This keeps our rotation zone away
            // from Unity's transform-tool rotation ring, which lives OUTSIDE the GO
            // bounding box — completely eliminating any visual or input confusion.
            // Distance from corner is the same as before (16..48 px ring).
            const float scaleInnerPx = 16f; // a bit larger than scale handle pick (14 px)
            int hoveredCorner = -1;
            for (int i = 0; i < 4; i++)
            {
                if (IsInsideCornerRotationZone(i, cornerScreen, screenCenter,
                                               e.mousePosition, scaleInnerPx, outerPx))
                {
                    hoveredCorner = i;
                    break;
                }
            }
            if (hoveredCorner >= 0 && (e.type == EventType.Repaint || e.type == EventType.MouseMove))
            {
                Handles.BeginGUI();
                EditorGUIUtility.AddCursorRect(
                    new Rect(e.mousePosition.x - 8f, e.mousePosition.y - 8f, 16f, 16f),
                    MouseCursor.RotateArrow);
                Handles.EndGUI();
            }

            // ── Inner-corner rotation arc handles ─────────────────────────────
            // Visible quarter-arc inside each corner so the user knows where to click.
            // Subtle by default, bright when hovered, yellow while rotating.
            if (e.type == EventType.Repaint)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 wc = matrix.MultiplyPoint3x4(cornersLocal[i]);

                    // Inward diagonal direction in world-space (from corner toward centre).
                    Vector2 inwardLocal = (localCenter - cornersLocal[i]).normalized;
                    Vector3 inwardWorld = matrix.MultiplyVector(new Vector3(inwardLocal.x, inwardLocal.y, 0f));
                    if (inwardWorld.sqrMagnitude < 0.0001f) continue;
                    inwardWorld.Normalize();

                    // Arc starts 45° clockwise of the inward diagonal and sweeps 90°
                    // → quarter-arc that bows back toward the corner, sitting inside the box.
                    Vector3 startDir = Quaternion.AngleAxis(-45f, fwd) * inwardWorld;

                    // Radius: consistent screen size (≈22 px equivalent at any zoom).
                    float r = HandleUtility.GetHandleSize(wc) * 0.22f;

                    Color col;
                    if (s_isRotating)
                        col = new Color(1f, 0.85f, 0.2f, 0.95f);
                    else if (hoveredCorner == i)
                        col = new Color(0.4f, 1f, 0.6f, 1f);
                    else
                        col = new Color(0.4f, 1f, 0.6f, 0.45f);
                    Handles.color = col;
                    Handles.DrawWireArc(wc, fwd, startDir, 90f, r, hoveredCorner == i || s_isRotating ? 2.5f : 1.6f);

                    // Small arrowhead at the CW end of the arc (only when hovered/rotating
                    // — keeps the idle state visually quiet).
                    if (hoveredCorner == i || s_isRotating)
                    {
                        Vector3 endDir  = (Quaternion.AngleAxis(45f, fwd) * inwardWorld).normalized;
                        Vector3 arcTip  = wc + endDir * r;
                        Vector3 arcPerp = Vector3.Cross(endDir, fwd).normalized;
                        float ah = r * 0.32f;
                        Vector3[] tri =
                        {
                            arcTip,
                            arcTip - endDir * ah + arcPerp * (ah * 0.6f),
                            arcTip - endDir * ah - arcPerp * (ah * 0.6f),
                        };
#if UNITY_2020_2_OR_NEWER
                        Handles.DrawAAConvexPolygon(tri);
#else
                        Handles.DrawAAPolyLine(2f, tri[0], tri[1], tri[2], tri[0]);
#endif
                    }
                }
            }

            // ── Hit registration (for HandleUtility.nearestControl, harmless) ─
            if (e.type == EventType.Layout)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 wc = matrix.MultiplyPoint3x4(cornersLocal[i]);
                    HandleUtility.AddControl(controlId,
                        HandleUtility.DistanceToCircle(wc, HandleUtility.GetHandleSize(wc) * 0.35f));
                }
            }

            // ── MouseDown: start rotation if click is in any corner's rotation ring ─
            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && !s_isRotating)
            {
                int nearest = -1;
                float bestDist = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    if (!IsInsideCornerRotationZone(i, cornerScreen, screenCenter,
                                                    e.mousePosition, scaleInnerPx, outerPx))
                        continue;
                    float d = (cornerScreen[i] - e.mousePosition).magnitude;
                    if (d < bestDist) { bestDist = d; nearest = i; }
                }

                if (nearest >= 0)
                {
                    s_isRotating = true;
                    s_rotCenter  = localCenter;

                    Plane plane = new Plane(fwd, worldCenter);
                    Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                    if (plane.Raycast(ray, out float dist))
                    {
                        Vector3 lh = matrix.inverse.MultiplyPoint3x4(ray.GetPoint(dist));
                        s_rotStartAngle = Mathf.Atan2(lh.y - localCenter.y,
                                                      lh.x - localCenter.x) * Mathf.Rad2Deg;
                    }
                    else s_rotStartAngle = 0f;

                    s_rotOrigPoints = new List<ShapePoint>(shape.PointCount);
                    for (int j = 0; j < shape.PointCount; j++)
                        s_rotOrigPoints.Add(shape.GetPoint(j));
                    CaptureExtrasForTransform();   // an SVG letter's counters rotate WITH it

                    GUIUtility.hotControl = controlId;
                    e.Use();
                    GUI.changed = true;
                }
            }

            // ── MouseDrag: apply rotation ──────────────────────────────────────
            // Gate purely on s_isRotating (state we own); don't depend on hotControl
            // because other handlers running between MouseDown and MouseDrag could
            // potentially clobber it, which would silently break rotation.
            if (e.type == EventType.MouseDrag && s_isRotating)
            {
                Plane plane = new Plane(fwd, worldCenter);
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                if (plane.Raycast(ray, out float dist))
                {
                    Vector3 lh = matrix.inverse.MultiplyPoint3x4(ray.GetPoint(dist));
                    float currentAngle = Mathf.Atan2(lh.y - s_rotCenter.y,
                                                     lh.x - s_rotCenter.x) * Mathf.Rad2Deg;
                    float delta = currentAngle - s_rotStartAngle;

                    if (e.shift) delta = Mathf.Round(delta / 15f) * 15f;

                    float rad = delta * Mathf.Deg2Rad;
                    float cos = Mathf.Cos(rad);
                    float sin = Mathf.Sin(rad);

                    Undo.RecordObject(shape, "Rotate Vector Shape");
                    var newPoints = new List<ShapePoint>(s_rotOrigPoints.Count);
                    for (int j = 0; j < s_rotOrigPoints.Count; j++)
                    {
                        var pt = s_rotOrigPoints[j];
                        Vector2 off = (Vector2)pt.position - s_rotCenter;
                        pt.position = new Vector3(
                            s_rotCenter.x + off.x * cos - off.y * sin,
                            s_rotCenter.y + off.x * sin + off.y * cos,
                            pt.position.z);
                        pt.inTangent = new Vector2(
                            pt.inTangent.x * cos - pt.inTangent.y * sin,
                            pt.inTangent.x * sin + pt.inTangent.y * cos);
                        pt.outTangent = new Vector2(
                            pt.outTangent.x * cos - pt.outTangent.y * sin,
                            pt.outTangent.x * sin + pt.outTangent.y * cos);
                        newPoints.Add(pt);
                    }
                    ApplyExtrasTransform(p =>
                    {
                        Vector2 o = (Vector2)p.position - s_rotCenter;
                        p.position   = new Vector3(s_rotCenter.x + o.x * cos - o.y * sin,
                                                   s_rotCenter.y + o.x * sin + o.y * cos, p.position.z);
                        p.inTangent  = new Vector2(p.inTangent.x  * cos - p.inTangent.y  * sin,
                                                   p.inTangent.x  * sin + p.inTangent.y  * cos);
                        p.outTangent = new Vector2(p.outTangent.x * cos - p.outTangent.y * sin,
                                                   p.outTangent.x * sin + p.outTangent.y * cos);
                        return p;
                    }, "Rotate Vector Shape");
                    shape.SetPoints(newPoints);

                    if (s_activeAnimatable != null)
                    {
                        Undo.RecordObject(s_activeAnimatable, "Rotate Vector Shape");
                        s_activeAnimatable.SyncFromShape();
                        EditorUtility.SetDirty(s_activeAnimatable);
                    }
                }

                e.Use();
                GUI.changed = true;
            }

            // ── MouseUp / leave: end rotation ─────────────────────────────────
            if ((e.type == EventType.MouseUp || e.type == EventType.MouseLeaveWindow) && s_isRotating)
            {
                s_isRotating    = false;
                s_rotOrigPoints = null;
                s_xfOrigExtras  = null;
                if (GUIUtility.hotControl == controlId) GUIUtility.hotControl = 0;
                e.Use();
                GUI.changed = true;
                // Force an immediate scene repaint so FitRectToShape / FitRectForOutput
                // run right away (hotControl is now 0) — without this the Graphic rect
                // only updates after the user triggers another input event.
                SceneView.RepaintAll();
            }
        }

        /// <summary>
        /// Returns true if <paramref name="mouseScreen"/> is in the rotation pick zone
        /// for corner <paramref name="cornerIdx"/>: between innerPx and outerPx in screen
        /// distance from the corner, AND on the INNER side of the corner (i.e. the side
        /// facing the bounding-box centre).  The inner-side requirement keeps our zone
        /// completely separate from Unity's transform-tool rotation ring, which lives
        /// outside the GO bounding box.
        /// </summary>
        private static bool IsInsideCornerRotationZone(int cornerIdx, Vector2[] cornerScreen,
                                                       Vector2 screenCenter, Vector2 mouseScreen,
                                                       float innerPx, float outerPx)
        {
            Vector2 corner = cornerScreen[cornerIdx];
            float d = (corner - mouseScreen).magnitude;
            if (d < innerPx || d > outerPx) return false;

            Vector2 outwardDir = corner - screenCenter; // points from centre → corner
            Vector2 mouseFromCorner = mouseScreen - corner;
            // Mouse is on the INNER side of the corner if the vector
            // corner→mouse points back toward the centre (negative dot with outward).
            return Vector2.Dot(mouseFromCorner, outwardDir) <= 0f;
        }

        #endregion

        #region Whole-Shape Move Gizmo

        /// <summary>
        /// Draws a move handle at the center of the shape's bounding box.
        /// Dragging it translates ALL points (and their tangents, which are relative
        /// offsets) together — effectively repositioning the shape within its local
        /// space without touching the GameObject Transform.
        ///
        /// The handle is a filled circle with a crosshair so it's visually distinct
        /// from the square scale handles.  It only appears when the shape is not
        /// being scaled or point-dragged.
        /// </summary>
        private static void DrawShapeMoveHandle(VectorShape shape, Matrix4x4 matrix)
        {
            if (shape == null || shape.PointCount < 2) return;
            if (s_scaleHandleDragIdx >= 0 || s_isDraggingPoints || s_isDraggingRect || s_isRotating) return;

            ComputeShapeBounds(shape, out Vector2 boundsMin, out Vector2 boundsMax);
            Vector2 center = (boundsMin + boundsMax) * 0.5f;

            Vector3 worldCenter = matrix.MultiplyPoint3x4(center);
            float handleSize = HandleUtility.GetHandleSize(worldCenter) * 0.22f;

            Event e = Event.current;
            int controlId = GUIUtility.GetControlID(FocusType.Passive);

            // ── Visuals ────────────────────────────────────────────────────────
            if (e.type == EventType.Repaint)
            {
                Color col = s_isMovingShape
                    ? new Color(1f, 0.85f, 0.2f)
                    : new Color(0.35f, 0.75f, 1f, 0.9f);

                Camera cam = Camera.current;
                if (cam != null)
                {
                    Vector3 r = cam.transform.right;
                    Vector3 u = cam.transform.up;
                    DrawMoveArrowIcon(worldCenter, r, u, handleSize, col);
                }
            }

            // ── Hit registration ───────────────────────────────────────────────
            if (e.type == EventType.Layout)
                HandleUtility.AddControl(controlId, HandleUtility.DistanceToCircle(worldCenter, handleSize * 1.1f));

            // ── Mouse interaction ──────────────────────────────────────────────
            const float pickThresholdPx = 24f;

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && !s_isMovingShape)
            {
                Vector2 screenPos = HandleUtility.WorldToGUIPoint(worldCenter);
                if ((screenPos - e.mousePosition).sqrMagnitude < pickThresholdPx * pickThresholdPx)
                {
                    s_isMovingShape = true;
                    s_moveDragMouseStart = e.mousePosition;

                    // Capture state for either redirect mode (rect-transform) or
                    // shape-data mode, so the same handle can do both.
                    if (MoveTargetRectTransform != null)
                        s_moveOrigAnchoredPos = MoveTargetRectTransform.anchoredPosition;

                    s_moveOrigPoints = new List<ShapePoint>(shape.PointCount);
                    for (int j = 0; j < shape.PointCount; j++)
                        s_moveOrigPoints.Add(shape.GetPoint(j));
                    CaptureExtrasForTransform();   // an SVG letter's counters move WITH it

                    GUIUtility.hotControl = controlId;
                    e.Use();
                    GUI.changed = true;
                }
            }

            if (e.type == EventType.MouseDrag && s_isMovingShape && GUIUtility.hotControl == controlId)
            {
                // Project both the drag-start and the current cursor onto the shape plane
                // to get a local-space delta, then apply it to all original positions.
                Vector3 forward = matrix.GetColumn(2);
                forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
                Plane plane = new Plane(forward, worldCenter);

                Ray startRay = HandleUtility.GUIPointToWorldRay(s_moveDragMouseStart);
                Ray currRay  = HandleUtility.GUIPointToWorldRay(e.mousePosition);

                if (plane.Raycast(startRay, out float sd) && plane.Raycast(currRay, out float cd))
                {
                    Vector3 localStart = matrix.inverse.MultiplyPoint3x4(startRay.GetPoint(sd));
                    Vector3 localCurr  = matrix.inverse.MultiplyPoint3x4(currRay.GetPoint(cd));
                    Vector2 delta = new Vector2(localCurr.x - localStart.x, localCurr.y - localStart.y);

                    if (s_snapEnabled)
                    {
                        delta.x = Mathf.Round(delta.x / s_snapSize) * s_snapSize;
                        delta.y = Mathf.Round(delta.y / s_snapSize) * s_snapSize;
                    }

                    if (MoveTargetRectTransform != null)
                    {
                        // UI redirect: move the RectTransform's anchored position.  Shape
                        // points stay untouched so subsequent texture rasterisation (RawImage)
                        // continues to fill the rect correctly with the same rasterised content.
                        Undo.RecordObject(MoveTargetRectTransform, "Move Vector Shape");
                        MoveTargetRectTransform.anchoredPosition = s_moveOrigAnchoredPos + delta;
                    }
                    else
                    {
                        Undo.RecordObject(shape, "Move Vector Shape");
                        var newPoints = new List<ShapePoint>(s_moveOrigPoints.Count);
                        for (int j = 0; j < s_moveOrigPoints.Count; j++)
                        {
                            var pt = s_moveOrigPoints[j];
                            pt.position = s_moveOrigPoints[j].position + (Vector3)delta;
                            newPoints.Add(pt);
                        }
                        ApplyExtrasTransform(p =>
                        {
                            p.position += (Vector3)delta;   // tangents are offsets — a translation leaves them alone
                            return p;
                        }, "Move Vector Shape");
                        shape.SetPoints(newPoints);

                        if (s_activeAnimatable != null)
                        {
                            Undo.RecordObject(s_activeAnimatable, "Move Vector Shape");
                            s_activeAnimatable.SyncFromShape();
                            EditorUtility.SetDirty(s_activeAnimatable);
                        }
                    }
                }

                e.Use();
                GUI.changed = true;
            }

            if ((e.type == EventType.MouseUp || e.type == EventType.MouseLeaveWindow) && s_isMovingShape)
            {
                s_isMovingShape = false;
                s_moveOrigPoints = null;
                s_xfOrigExtras   = null;
                if (GUIUtility.hotControl == controlId) GUIUtility.hotControl = 0;
                e.Use();
                GUI.changed = true;
                SceneView.RepaintAll();
            }
        }

        #endregion

        /// <summary>
        /// Draws a 4-directional move-arrow icon centred at <paramref name="center"/>.
        /// Each arm is a shaft line capped with a filled arrowhead triangle, giving a
        /// clear visual cue that the handle can be dragged in any direction.
        /// </summary>
        private static void DrawMoveArrowIcon(Vector3 center, Vector3 right, Vector3 up,
                                              float size, Color col)
        {
            float arm   = size * 1.1f;   // arm length
            float head  = size * 0.45f;  // arrowhead height
            float headW = size * 0.28f;  // arrowhead half-width

            // (direction, perpendicular) pairs for the 4 arms
            Vector3[] dirs = { up,    -up,   right,  -right };
            Vector3[] perp = { right,  right, up,     up    };

            Handles.color = new Color(col.r, col.g, col.b, 0.95f);

            for (int d = 0; d < 4; d++)
            {
                Vector3 dir  = dirs[d];
                Vector3 side = perp[d];

                Vector3 tip   = center + dir * arm;
                Vector3 shaft = center + dir * (arm - head);

                Handles.DrawAAPolyLine(2.5f, center, shaft);

                Vector3[] tri =
                {
                    tip,
                    shaft + side * headW,
                    shaft - side * headW,
                };
#if UNITY_2020_2_OR_NEWER
                Handles.DrawAAConvexPolygon(tri);
#else
                Handles.DrawAAPolyLine(2f, tri[0], tri[1], tri[2], tri[0]);
#endif
            }

            // Small centre dot
            Handles.DrawSolidDisc(center, Camera.current != null
                ? Camera.current.transform.forward : Vector3.forward, size * 0.13f);
        }

        private static void DrawHollowSquare(Vector3 center, float size)
        {
            Camera cam = Camera.current;
            if (cam == null) return;

            Vector3 right = cam.transform.right * size;
            Vector3 up = cam.transform.up * size;

            Vector3[] verts =
            {
                center - right - up,
                center + right - up,
                center + right + up,
                center - right + up
            };

            Handles.DrawSolidRectangleWithOutline(verts, Color.clear, Handles.color);
        }

        private static void DrawFilledSquare(Vector3 center, float size)
        {
            Camera cam = Camera.current;
            if (cam == null) return;

            Vector3 right = cam.transform.right * size;
            Vector3 up = cam.transform.up * size;

            Vector3[] verts =
            {
                center - right - up,
                center + right - up,
                center + right + up,
                center - right + up
            };

            Handles.DrawSolidRectangleWithOutline(verts, Handles.color, Handles.color);
        }

        private static readonly List<Vector3> s_extraCurveBuf = new List<Vector3>(256);

        /// <summary>
        /// Draw the curve of every contour beyond `shape` — the SVG holes now joining editing.
        ///
        /// Deliberately re-derived from the anchors rather than borrowed from the line's flattened cache: the
        /// cache is rebuilt on Rebuild(), so mid-drag it lags a frame and the outline would visibly trail the
        /// handles. Tangents are offsets relative to their anchor (the convention the rest of the editor and
        /// the SVG parser both use), so the cubic controls are anchor + tangent.
        /// </summary>
        private static void DrawExtraContourCurves(VectorShape shape, Matrix4x4 matrix)
        {
            if (ContourHost == null || shape == null) return;
            int cc = ContourCount();
            if (cc <= 1) return;

            Color dim = HandleStyles.CurveColor.linear;
            dim.a *= 0.9f;
            Handles.color = dim;

            for (int c = 1; c < cc; c++)
            {
                int n = ContourLength(shape, c);
                if (n < 2) continue;
                bool closed = ContourClosed(shape, c);
                int segs = closed ? n : n - 1;

                s_extraCurveBuf.Clear();
                for (int seg = 0; seg < segs; seg++)
                {
                    ShapePoint a = GetPt(shape, Composite(c, seg));
                    ShapePoint b = GetPt(shape, Composite(c, (seg + 1) % n));
                    Vector2 p0 = a.position, p3 = b.position;
                    Vector2 p1 = p0 + a.outTangent, p2 = p3 + b.inTangent;

                    const int steps = 12;
                    for (int st = (seg == 0 ? 0 : 1); st <= steps; st++)
                    {
                        float t = st / (float)steps;
                        Vector2 cp = BezierUtility.EvaluateCubic(p0, p1, p2, p3, t);
                        float z = Mathf.Lerp(a.position.z, b.position.z, t);
                        s_extraCurveBuf.Add(ToSurface(matrix.MultiplyPoint3x4(new Vector3(cp.x, cp.y, z))));
                    }
                }
                if (s_extraCurveBuf.Count > 1)
                    Handles.DrawAAPolyLine(Texture2D.whiteTexture, HandleStyles.CurveWidth,
                                           s_extraCurveBuf.ToArray());
            }
        }

        private static bool IsNearSegment(VectorShape shape, Matrix4x4 matrix, Vector2 mousePos)
        {
            for (int i = 0; i < shape.SegmentCount; i++)
            {
                shape.GetSegmentPoints(i, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3);

                for (int s = 0; s <= 20; s++)
                {
                    float t = s / 20f;
                    Vector2 curvePoint = BezierUtility.EvaluateCubic(p0, p1, p2, p3, t);
                    Vector3 worldCurvePoint = ToSurface(matrix.MultiplyPoint3x4(curvePoint));   // match the conformed line
                    Vector2 screenPoint = HandleUtility.WorldToGUIPoint(worldCurvePoint);
                    if (Vector2.Distance(mousePos, screenPoint) < HandleStyles.PickDistance)
                        return true;
                }
            }
            return false;
        }

        private static int GetFirstSelected()
        {
            foreach (int idx in s_selectedPoints)
                return idx;
            return -1;
        }

        #endregion

        #region Rectangle Selection

        private static void HandleRectSelection(VectorShape shape, Matrix4x4 matrix)
        {
            Event e = Event.current;
            int controlId = GUIUtility.GetControlID(FocusType.Passive);

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && !e.alt)
                    {
                        s_isDraggingRect = true;
                        s_rectDragStart = e.mousePosition;
                        GUIUtility.hotControl = controlId;
                        e.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (s_isDraggingRect)
                    {
                        e.Use();
                        SceneView.RepaintAll();
                    }
                    break;

                case EventType.MouseUp:
                    if (s_isDraggingRect)
                    {
                        s_isDraggingRect = false;
                        GUIUtility.hotControl = 0;

                        Rect selectionRect = GetScreenRect(s_rectDragStart, e.mousePosition);

                        if (!e.control && !e.command)
                            s_selectedPoints.Clear();

                        for (int c = 0, cc = ContourCount(); c < cc; c++)
                        for (int p = 0, pn = ContourLength(shape, c); p < pn; p++)
                        {
                            int i = Composite(c, p);
                            Vector3 worldPos = matrix.MultiplyPoint3x4(GetPt(shape, i).position);
                            Vector2 screenPos = HandleUtility.WorldToGUIPoint(worldPos);
                            if (selectionRect.Contains(screenPos))
                            {
                                s_selectedPoints.Add(i);
                                if (s_primarySelection < 0)
                                    s_primarySelection = i;
                            }
                        }

                        e.Use();
                        GUI.changed = true;
                    }
                    break;

                case EventType.Repaint:
                    if (s_isDraggingRect)
                    {
                        Rect rect = GetScreenRect(s_rectDragStart, Event.current.mousePosition);
                        Handles.BeginGUI();
                        EditorGUI.DrawRect(rect, HandleStyles.SelectionRectColor);

                        // Draw border
                        Color prev = GUI.color;
                        GUI.color = HandleStyles.SelectionRectBorderColor;
                        GUI.Box(rect, GUIContent.none);
                        GUI.color = prev;

                        Handles.EndGUI();
                    }
                    break;
            }
        }

        private static Rect GetScreenRect(Vector2 a, Vector2 b)
        {
            float x = Mathf.Min(a.x, b.x);
            float y = Mathf.Min(a.y, b.y);
            float w = Mathf.Abs(a.x - b.x);
            float h = Mathf.Abs(a.y - b.y);
            return new Rect(x, y, w, h);
        }

        #endregion

        #region Tangent Handles

        private static void DrawTangentHandles(VectorShape shape, Matrix4x4 matrix)
        {
            // Safety net: drop a stale tangent drag if its MouseUp was lost (released off-view,
            // domain reload, selection changed) so a handle never gets "stuck" to the cursor.
            if (s_draggingTangentPoint >= 0 && GUIUtility.hotControl == 0
                && Event.current.type != EventType.MouseDown && Event.current.type != EventType.Layout)
                s_draggingTangentPoint = -1;

            if (!IsValidIndex(shape, s_primarySelection)) return;
            if (s_selectedPoints.Count != 1) return;
            // Hide tangent handles ONLY when the rendered curve ignores tangents — a path in
            // Catmull-Rom "Smooth Curve" mode (spline from point POSITIONS).  In bezier mode the
            // handles show, and are draped onto the surface (below) when conforming so they stay
            // usable on terrain instead of floating off the draped point.
            if (SuppressTangentHandles) return;

            var point = GetPt(shape, s_primarySelection);
            Vector3 worldPos = ToSurfaceTangent(matrix.MultiplyPoint3x4(point.position));

            DrawSingleTangent(shape, matrix, s_primarySelection, worldPos, point, isOutTangent: true);
            DrawSingleTangent(shape, matrix, s_primarySelection, worldPos, point, isOutTangent: false);
        }

        private static void DrawSingleTangent(VectorShape shape, Matrix4x4 matrix, int pointIndex,
            Vector3 worldPos, ShapePoint point, bool isOutTangent)
        {
            bool canShow = isOutTangent
                ? HasSegmentAfter(shape, pointIndex)
                : (PointOf(pointIndex) > 0 || ContourClosed(shape, ContourOf(pointIndex)));

            if (!canShow) return;

            Vector2 tangent = isOutTangent ? point.outTangent : point.inTangent;
            bool tangentIsZero = tangent.sqrMagnitude < 0.0001f;

            int neighborIdx = isOutTangent
                ? NextIn(shape, pointIndex)
                : PrevIn(shape, pointIndex);
            Vector2 neighborPos = (Vector2)GetPt(shape, neighborIdx).position;
            // Toward the NEIGHBOUR, for both sides — no negation.
            //
            // inTangent is the offset from this anchor to the incoming segment's second control point, which
            // lies between the PREVIOUS point and this one (the SVG parser writes inT = control - anchor, and
            // GetSegmentPoints reads p2 = p3 + inTangent). So the in-handle belongs on the prev side. Negating
            // it put the fallback handle on the far side of the anchor, pointing away from the shape — the
            // "wrong direction" on a corner point, and it also meant dragging it started by flipping it.
            Vector2 fallbackDir = (neighborPos - (Vector2)point.position).normalized;

            // A THIRD OF THE LEG, not a fixed 0.15 world units. 0.15 is most of a letter on an SVG fitted
            // to ~1 unit, and a speck on a large path — the classic bezier default is a third of the distance
            // to the neighbour, which is scale-free and lands where the curve would actually bend.
            float legLen = Vector2.Distance(neighborPos, (Vector2)point.position);
            Vector2 displayTangent = tangentIsZero
                ? fallbackDir * Mathf.Max(1e-4f, legLen / 3f)
                : tangent;

            // effectiveTangent = the tangent value the handle is actually DRAWN at (after the
            // visibility extension below).  Seeding the grab with THIS (not the raw, possibly-zero
            // value) is what stops a zero/short endpoint handle from collapsing onto its point the
            // instant you start dragging — the #1 reason "begin/end handles won't grab & move".
            Vector2 effectiveTangent = displayTangent;

            // Handle position: in the anchor's SURFACE frame when conforming (so it lies on the surface and
            // its two axes are the directions that actually bend the curve along the surface), else the flat
            // local-XY position.  Same helper drives the click-pick, so draw and pick always agree.
            Vector3 tangentWorld = TangentHandleWorld(matrix, pointIndex, point.position, displayTangent);

            bool isDraggingThis = s_draggingTangentPoint == pointIndex && s_draggingTangentOut == isOutTangent;

            Vector2 screenPoint = HandleUtility.WorldToGUIPoint(worldPos);
            Vector2 screenTangent = HandleUtility.WorldToGUIPoint(tangentWorld);
            float screenDist = Vector2.Distance(screenPoint, screenTangent);

            // The min-screen-distance extension keeps a SHORT/zero handle visible at rest (it can't hide
            // under the point).  But while THIS handle is being dragged we must NOT extend it: the extension
            // pins the disc at the 40px floor, so dragging inward makes the disc STICK there and JUMP as the
            // value crosses the threshold, instead of tracking the cursor.  Skip it during the drag so the
            // disc follows the mouse 1:1 all the way to the point.
            if (screenDist < HandleStyles.MinTangentScreenDistance && !isDraggingThis)
            {
                Vector2 dir = displayTangent.normalized;
                if (dir.sqrMagnitude < 0.001f) dir = fallbackDir;

                float scale = HandleStyles.MinTangentScreenDistance / Mathf.Max(screenDist, 0.01f);
                Vector2 extendedTangent = displayTangent * scale;
                effectiveTangent = extendedTangent;
                tangentWorld = TangentHandleWorld(matrix, pointIndex, point.position, extendedTangent);
            }

            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            Vector2 handleScreen = HandleUtility.WorldToGUIPoint(tangentWorld);

            // ── Draw (line + disc; solid while dragging this one) ──
            if (e.type == EventType.Repaint)
            {
                Handles.color = HandleStyles.TangentLineColor;
                Handles.DrawAAPolyLine(HandleStyles.TangentLineWidth, worldPos, tangentWorld);

                float size = HandleUtility.GetHandleSize(tangentWorld) * HandleStyles.TangentHandleSize;
                Vector3 camN = Camera.current != null ? Camera.current.transform.forward : Vector3.forward;
                Handles.color = HandleStyles.TangentColor;
                if (isDraggingThis) Handles.DrawSolidDisc(tangentWorld, camN, size);
                else                Handles.DrawWireDisc(tangentWorld, camN, size);
            }

            // ── DETERMINISTIC screen-space pick — the key fix ──
            // The tangent now grabs its own click by direct pixel distance (≤ TangentPickDistance),
            // EXACTLY like the control points' FindNearestPoint — instead of the old FreeMoveHandle
            // that only grabbed when it happened to be Unity's global nearestControl and so lost to
            // nearby add-point / scale / rotation controls.  Runs before the whole-shape gizmos and
            // consumes the event, so the handle is selectable no matter what's around it.
            else if (e.type == EventType.Layout)
            {
                HandleUtility.AddControl(controlId,
                    Mathf.Max(0f, Vector2.Distance(e.mousePosition, handleScreen) - HandleStyles.TangentPickDistance));
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && !e.shift
                     && Vector2.Distance(e.mousePosition, handleScreen) <= HandleStyles.TangentPickDistance)
            {
                // RELATIVE drag: remember the SCREEN cursor and the tangent's value at grab, so the
                // drag moves by the cursor DELTA (not absolute mouse→point, which snapped/rotated the
                // tangent on the very first click).  Screen-space is stable at ANY view angle.
                s_draggingTangentPoint = pointIndex;
                s_draggingTangentOut   = isOutTangent;
                // Seed with the DISPLAYED tangent (effectiveTangent), not the raw value, so a
                // zero/short endpoint handle drawn at the fallback offset doesn't snap to its point.
                s_tangentGrabValue     = effectiveTangent;
                s_tangentGrabMouse     = e.mousePosition;
                ProjectMouseToShapePlane(matrix, point.position, e.mousePosition, out s_tangentGrabLocal); // for the edge-on fallback
                GUIUtility.hotControl  = controlId;
                e.Use();
            }
            else if (isDraggingThis && e.type == EventType.MouseDrag && GUIUtility.hotControl == controlId)
            {
                {
                    // Map the cursor's SCREEN delta into a shape-local XY delta via the on-screen images
                    // of the local axes — follows the mouse at ANY view angle.  (Projecting onto the shape
                    // plane went unstable when that plane turned edge-on to the camera, which is what made
                    // tangents hard to handle on a wrapped/rotated shape.)  Falls back to the plane projection
                    // only in the degenerate case where the two axes project to the same screen line.
                    // Basis = the SURFACE frame's axes when conforming (so dragging maps to the directions
                    // that bend the curve along the surface — matching the drawn handle), else local X/Y.
                    Vector2 newTangent = s_tangentGrabValue;
                    bool solved = false;
                    Vector3 pW = matrix.MultiplyPoint3x4(point.position);
                    Vector3 axis1 = matrix.GetColumn(0), axis2 = matrix.GetColumn(1);

                    if (SurfaceTangentFrame != null &&
                        SurfaceTangentFrame(pointIndex, out Vector3 fA, out Vector3 fT1, out Vector3 fT2))
                    {
                        pW = fA; axis1 = fT1; axis2 = fT2;
                        // EXACT drag: intersect the cursor ray with the anchor's surface tangent plane and read
                        // the (T1,T2) coordinates straight off the hit.  The screen-basis path below is a
                        // LINEARISATION taken at the anchor; once the handle sits far away (hundreds of px) that
                        // approximation drifts, so the disc stopped matching the cursor and the tangent needed
                        // huge drags.  A plane intersection is exact at any zoom, distance or angle.
                        Vector3 nrm = Vector3.Cross(fT1, fT2);
                        if (nrm.sqrMagnitude > 1e-12f)
                        {
                            var plane = new Plane(nrm.normalized, fA);
                            Ray r0 = HandleUtility.GUIPointToWorldRay(s_tangentGrabMouse);
                            Ray r1 = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                            if (plane.Raycast(r0, out float d0) && plane.Raycast(r1, out float d1))
                            {
                                float i1 = 1f / fT1.sqrMagnitude, i2 = 1f / fT2.sqrMagnitude;
                                Vector3 q0 = r0.GetPoint(d0) - fA, q1 = r1.GetPoint(d1) - fA;
                                Vector2 ab0 = new Vector2(Vector3.Dot(q0, fT1) * i1, Vector3.Dot(q0, fT2) * i2);
                                Vector2 ab1 = new Vector2(Vector3.Dot(q1, fT1) * i1, Vector3.Dot(q1, fT2) * i2);
                                newTangent = s_tangentGrabValue + (ab1 - ab0);
                                solved = true;
                            }
                        }
                    }

                    Vector2 sP = HandleUtility.WorldToGUIPoint(pW);
                    Vector2 sX = HandleUtility.WorldToGUIPoint(pW + axis1) - sP;
                    Vector2 sY = HandleUtility.WorldToGUIPoint(pW + axis2) - sP;
                    Vector2 dScreen = e.mousePosition - s_tangentGrabMouse;
                    float det = sX.x * sY.y - sX.y * sY.x;

                    if (!solved)
                    {
                        if (Mathf.Abs(det) > 1e-4f)
                        {
                            float a = ( dScreen.x * sY.y - dScreen.y * sY.x) / det;
                            float b = (-dScreen.x * sX.y + dScreen.y * sX.x) / det;
                            newTangent = s_tangentGrabValue + new Vector2(a, b);
                        }
                        else if (ProjectMouseToShapePlane(matrix, point.position, e.mousePosition, out Vector2 nowLocal))
                        {
                            newTangent = s_tangentGrabValue + (nowLocal - s_tangentGrabLocal);
                        }
                    }

                    // Trace the drag so we can see whether the MAPPING is exploding the value or the value is
                    // sane and it's the conform re-drape distorting the path.  Gated on the conform Debug Log.
                    if (VectorShapeLine.s_conformDebugLog)
                        Debug.Log($"[VSTangent] P{pointIndex} {(isOutTangent ? "out" : "in")} mode={point.mode} " +
                                  $"dScreen=({dScreen.x:F1},{dScreen.y:F1}) sX=({sX.x:F2},{sX.y:F2}) sY=({sY.x:F2},{sY.y:F2}) det={det:F1} " +
                                  $"grab=({s_tangentGrabValue.x:F3},{s_tangentGrabValue.y:F3}) " +
                                  $"delta=({(newTangent - s_tangentGrabValue).x:F3},{(newTangent - s_tangentGrabValue).y:F3}) " +
                                  $"new=({newTangent.x:F3},{newTangent.y:F3}) |new|={newTangent.magnitude:F3}");

                    Undo.RecordObject(shape, "Move Tangent Handle");

                    if (s_snapEnabled)
                    {
                        Vector2 snappedAbsolute = SnapPosition((Vector2)point.position + newTangent);
                        newTangent = snappedAbsolute - (Vector2)point.position;
                    }

                    var updated = point;
                    if (isOutTangent)
                    {
                        updated.outTangent = newTangent;
                        updated.EnforceMode();
                    }
                    else
                    {
                        updated.inTangent = newTangent;
                        updated.EnforceModeFromIn();
                    }

                    // COMPOSITE index — the read above used GetPt, so the write must use SetPt or a hole's
                    // point (contour 1..N) would be written to shape[100000+k]: out of range, or silently
                    // onto an unrelated point. This is what made tangent editing misbehave.
                    SetPt(shape, pointIndex, updated);
                    SyncPointToAnimatable(pointIndex, updated);
                }
                e.Use();
                GUI.changed = true;
            }
            else if (isDraggingThis && e.type == EventType.MouseUp && GUIUtility.hotControl == controlId)
            {
                s_draggingTangentPoint = -1;
                GUIUtility.hotControl   = 0;
                e.Use();
                GUI.changed = true;
            }
        }

        /// <summary>
        /// Projects the cursor onto the shape's authoring plane (the local XY plane through
        /// <paramref name="pointLocal"/>) and returns the hit in local XY (incl. bounds offset) —
        /// the same plane the point drag uses.  Used by the tangent drag for stable, relative motion.
        /// </summary>
        private static bool ProjectMouseToShapePlane(Matrix4x4 matrix, Vector3 pointLocal,
            Vector2 mousePos, out Vector2 planeXY)
        {
            Vector3 fwd = matrix.GetColumn(2).normalized;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            Plane plane = new Plane(fwd, matrix.MultiplyPoint3x4(pointLocal));
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePos);
            if (plane.Raycast(ray, out float dist))
            {
                Vector3 local = matrix.inverse.MultiplyPoint3x4(ray.GetPoint(dist));
                planeXY = new Vector2(local.x + s_boundsOffset.x, local.y + s_boundsOffset.y);
                return true;
            }
            planeXY = default;
            return false;
        }

        #endregion

        #region Add / Delete Points (Photoshop-style)

        /// <summary>
        /// Handles hover detection for both segments (add point) and points (remove point).
        /// Updates visual feedback and processes click-to-add / right-click-to-remove.
        /// </summary>
        private static void HandleAddPoint(VectorShape shape, Matrix4x4 matrix)
        {
            Event e = Event.current;
            Vector2 mousePos = e.mousePosition;

            // --- Detect hovered segment ---
            float closestSegDist = float.MaxValue;
            int closestSegment = -1;
            float closestT = 0f;

            // CONTOUR 0 ONLY — deliberately.
            //
            // Widening this to every contour made `closestSegment` a composite index, and segment work reaches
            // a long tail of consumers (surface-frame splitting, world-handle carry, SurfaceInsertSplit, the
            // "+" preview, the hover highlight). Fencing them one at a time produced a run of crashes and a
            // corrupted outline. Keeping the index PLAIN makes every one of them correct by construction
            // rather than by a guard I have to remember.
            //
            // Consequence: THIS loop covers the main contour only. Holes are handled by the self-contained
            // block below, which hit-tests them into its own locals and never writes a composite index into
            // closestSegment or s_hoveredSegmentIndex — so add-point works on a hole without any of the
            // shared state above learning about contours.
            for (int i = 0; i < shape.SegmentCount; i++)
            {
                shape.GetSegmentPoints(i, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3);
                // Segment endpoints' depth (GetSegmentPoints is 2D).  Carry it across the segment exactly
                // like the draw path (Mathf.Lerp) so the hit-test curve follows the conformed line on
                // WHATEVER side of the model it wraps to — without this z the test tracks z=0 → the near
                // hemisphere, so add/hover silently fails on points dragged to the far side.
                float segZA = GetPt(shape, i).position.z;
                float segZB = GetPt(shape, NextIn(shape, i)).position.z;

                for (int s = 0; s <= 30; s++)
                {
                    float t = s / 30f;
                    // Hit-test against the SURFACE-frame curve (what's rendered) when conforming, so hover /
                    // add land on the real line; else the flat bezier draped onto the surface.
                    if (!TryGetSurfaceSegmentPoint(shape, i, t, out Vector3 worldCurvePoint))
                    {
                        Vector2 curvePoint = BezierUtility.EvaluateCubic(p0, p1, p2, p3, t);
                        worldCurvePoint = ToSurface(matrix.MultiplyPoint3x4(
                            new Vector3(curvePoint.x, curvePoint.y, Mathf.Lerp(segZA, segZB, t))));
                    }
                    Vector2 screenPoint = HandleUtility.WorldToGUIPoint(worldCurvePoint);
                    float dist = Vector2.Distance(mousePos, screenPoint);

                    if (dist < closestSegDist)
                    {
                        closestSegDist = dist;
                        closestSegment = i;
                        closestT = t;
                    }
                }
            }

            // --- Detect hovered point ---
            int hoveredPt = -1;
            float hoveredPtDist = HandleStyles.PickDistance;
            for (int c = 0, cc = ContourCount(); c < cc; c++)
            for (int p = 0, pn = ContourLength(shape, c); p < pn; p++)
            {
                int i = Composite(c, p);
                Vector3 wp = ToSurface(matrix.MultiplyPoint3x4(GetPt(shape, i).position));
                Vector2 sp = HandleUtility.WorldToGUIPoint(wp);
                float d = Vector2.Distance(mousePos, sp);
                if (d < hoveredPtDist)
                {
                    hoveredPtDist = d;
                    hoveredPt = i;
                }
            }

            bool nearSegment = closestSegDist < HandleStyles.PickDistance && hoveredPt < 0;
            s_hoveredSegmentIndex = nearSegment ? closestSegment : -1;
            s_hoveredPointIndex = hoveredPt;

            // ── EXTRA CONTOURS: a self-contained hit-test ────────────────────────────────────────
            //
            // The previous attempt widened the MAIN detection loop, which made closestSegment and
            // s_hoveredSegmentIndex composite. Those two are read by a long tail of code — surface-frame
            // splitting, world-handle carry, SurfaceInsertSplit, the "+" preview, the hover highlight — and
            // fencing each consumer produced a run of crashes.
            //
            // So nothing composite escapes this block. closestSegment stays PLAIN (contour 0) exactly as
            // before; the extras are hit-tested into locals, and if one wins it is handled entirely here.
            // If no extra is hit, every existing path behaves precisely as it does today.
            int xSeg = -1; float xDist = float.MaxValue, xT = 0f;
            if (hoveredPt < 0 && ContourCount() > 1)
            {
                for (int xc = 1, xcc = ContourCount(); xc < xcc; xc++)
                for (int xp = 0, xpn = ContourLength(shape, xc); xp < xpn; xp++)
                {
                    int idx = Composite(xc, xp);
                    if (!SegmentPointsAt(shape, idx, out Vector2 h0, out Vector2 h1,
                                                     out Vector2 h2, out Vector2 h3)) continue;
                    float za = GetPt(shape, idx).position.z;
                    float zb = GetPt(shape, NextIn(shape, idx)).position.z;
                    for (int hs = 0; hs <= 24; hs++)
                    {
                        float t = hs / 24f;
                        Vector2 cv = BezierUtility.EvaluateCubic(h0, h1, h2, h3, t);
                        Vector3 wp = ToSurface(matrix.MultiplyPoint3x4(
                            new Vector3(cv.x, cv.y, Mathf.Lerp(za, zb, t))));
                        float d = Vector2.Distance(mousePos, HandleUtility.WorldToGUIPoint(wp));
                        if (d < xDist) { xDist = d; xSeg = idx; xT = t; }
                    }
                }
                // An extra wins only if it is in range AND nearer than contour 0's best.
                if (!(xDist < HandleStyles.PickDistance && xDist < closestSegDist)) xSeg = -1;
            }

            // When an extra wins, suppress contour 0's marker so exactly one "+" shows and exactly one
            // insert can fire. Both shared variables keep their plain contour-0 values.
            if (xSeg >= 0) { nearSegment = false; s_hoveredSegmentIndex = -1; }

            // --- Mouse move: repaint for hover feedback ---
            if (e.type == EventType.MouseMove)
            {
                SceneView.RepaintAll();
            }

            // --- Click on an EXTRA contour's segment: add point ---
            if (xSeg >= 0 && e.type == EventType.MouseDown && e.button == 0 &&
                !e.control && !e.command && !e.alt &&
                SegmentPointsAt(shape, xSeg, out Vector2 a0, out Vector2 a1, out Vector2 a2, out Vector2 a3))
            {
                BezierUtility.SplitCubic(a0, a1, a2, a3, xT,
                    out _, out Vector2 al1, out Vector2 al2, out Vector2 al3,
                    out _, out Vector2 ar1, out Vector2 ar2, out _);

                Undo.RecordObject(shape, "Add Shape Point");
                if (ContourHost != null) Undo.RecordObject(ContourHost, "Add Shape Point");

                int aNext = NextIn(shape, xSeg);
                var aPrev = GetPt(shape, xSeg);
                aPrev.outTangent = al1 - (Vector2)aPrev.position;
                SetPt(shape, xSeg, aPrev);

                var aNextPt = GetPt(shape, aNext);
                aNextPt.inTangent = ar2 - (Vector2)aNextPt.position;
                SetPt(shape, aNext, aNextPt);

                float aZ = Mathf.Lerp(aPrev.position.z, aNextPt.position.z, xT);
                var aAdded = new ShapePoint(new Vector3(al3.x, al3.y, aZ),
                                            al2 - al3, ar1 - al3, PointMode.Smooth);

                int aAt = Composite(ContourOf(xSeg), PointOf(xSeg) + 1);
                if (InsertPt(shape, aAt, aAdded))
                {
                    s_selectedPoints.Clear();
                    s_primarySelection = aAt;
                    s_selectedPoints.Add(aAt);
                }
                e.Use();
                GUI.changed = true;
                return;
            }

            // --- Click on segment: add point ---
            if (e.type == EventType.MouseDown && e.button == 0 && nearSegment &&
                !e.control && !e.command && !e.alt)
            {
                shape.GetSegmentPoints(closestSegment,
                    out Vector2 sp0, out Vector2 sp1, out Vector2 sp2, out Vector2 sp3);

                BezierUtility.SplitCubic(sp0, sp1, sp2, sp3, closestT,
                    out _, out Vector2 left1, out Vector2 left2, out Vector2 left3,
                    out _, out Vector2 right1, out Vector2 right2, out _);

                Undo.RecordObject(shape, "Add Shape Point");

                // SURFACE-SPACE SPLIT (conforming shapes).  Split the curve the runtime actually renders,
                // in world, then express every resulting handle back in its own anchor's frame.  The flat
                // path below splits `position + tangent` in 2D, which is a different space once the curve is
                // built in surface frames — that mismatch is why a new point arrived with handles pointing
                // far off the line instead of continuing it.
                if (TryGetSurfaceSegmentControls(shape, closestSegment,
                        out Vector3 wP0, out Vector3 wP1, out Vector3 wP2, out Vector3 wP3,
                        out Vector3 fT1a, out Vector3 fT2a, out Vector3 fT1b, out Vector3 fT2b))
                {
                    // Hold every handle as a world offset across the insert (frames are about to shift).
                    bool haveWorldHandles = CaptureWorldHandles(shape, s_hInW, s_hOutW);

                    float ct = closestT;
                    Vector3 Q0 = Vector3.Lerp(wP0, wP1, ct);
                    Vector3 Q1 = Vector3.Lerp(wP1, wP2, ct);
                    Vector3 Q2 = Vector3.Lerp(wP2, wP3, ct);
                    Vector3 R0 = Vector3.Lerp(Q0, Q1, ct);
                    Vector3 R1 = Vector3.Lerp(Q1, Q2, ct);
                    Vector3 S  = Vector3.Lerp(R0, R1, ct);   // the new anchor, ON the rendered curve

                    int nextIdxS = (closestSegment + 1) % shape.PointCount;
                    var prevS = shape.GetPoint(closestSegment);
                    prevS.outTangent = ToFrameCoords(Q0 - wP0, fT1a, fT2a);
                    shape.SetPoint(closestSegment, prevS);

                    var nextS = shape.GetPoint(nextIdxS);
                    nextS.inTangent = ToFrameCoords(Q2 - wP3, fT1b, fT2b);
                    shape.SetPoint(nextIdxS, nextS);

                    // Splice the split's world offsets in at the same indices (pre-insert numbering).
                    // Prefer the component's split of the RUNTIME curve; the editor's own values come from the
                    // LIFTED curve and only agree with it approximately.
                    Vector3 spPrevOut = Q0 - wP0, spNextIn = Q2 - wP3, spAddIn = R0 - S, spAddOut = R1 - S;
                    Vector3 splitLocal = default; bool haveSplit = false;
                    if (SurfaceInsertSplit != null &&
                        SurfaceInsertSplit(closestSegment, ct, out splitLocal,
                                           out Vector3 rPrevOut, out Vector3 rNextIn,
                                           out Vector3 rAddIn, out Vector3 rAddOut, out _, out _))
                    {
                        spPrevOut = rPrevOut; spNextIn = rNextIn; spAddIn = rAddIn; spAddOut = rAddOut;
                        haveSplit = true;
                    }
                    if (haveWorldHandles)
                    {
                        s_hOutW[closestSegment] = spPrevOut;
                        s_hInW[nextIdxS]        = spNextIn;
                        s_hInW.Insert(closestSegment + 1,  spAddIn);
                        s_hOutW.Insert(closestSegment + 1, spAddOut);
                    }

                    // Seeded in the segment-start anchor's basis; corrected below once the new anchor has its
                    // OWN frame.  It gets its own surface normal on the next rebuild, so this basis is only an
                    // approximation — relying on it was what bent the curve at the insert.
                    // Place the anchor on the UNLIFTED, surface-snapped curve (see SurfaceInsertPosition);
                    // LocalFromWorld(S) is the lifted-curve fallback for shapes with no provider.
                    Vector3 addedLocal;
                    if (haveSplit) addedLocal = splitLocal;
                    else if (SurfaceInsertPosition == null ||
                             !SurfaceInsertPosition(closestSegment, ct, out addedLocal, out _, out _))
                        addedLocal = VectorShapeEditorUtility.LocalFromWorld(matrix, S);

                    var addedS = new ShapePoint(
                        addedLocal,
                        ToFrameCoords(R0 - S, fT1a, fT2a),
                        ToFrameCoords(R1 - S, fT1a, fT2a),
                        PointMode.Smooth);

                    shape.InsertPoint(closestSegment + 1, addedS);
                    ResyncAnimatable(shape);
                    ShapeTopologyChanged?.Invoke();   // refresh frames NOW so no flat-path ghost frame

                    // Frames now exist for the new point count — restore every handle's world direction, then
                    // rebuild again so the rendered curve reflects the corrected handles.
                    if (haveWorldHandles)
                    {
                        ReapplyWorldHandles(shape, s_hInW, s_hOutW);
                        ShapeTopologyChanged?.Invoke();
                    }

                    s_selectedPoints.Clear();
                    s_selectedPoints.Add(closestSegment + 1);
                    s_primarySelection = closestSegment + 1;
                    e.Use();
                    GUI.changed = true;
                    return;
                }

                var prevPoint = shape.GetPoint(closestSegment);
                prevPoint.outTangent = left1 - (Vector2)prevPoint.position;
                shape.SetPoint(closestSegment, prevPoint);

                int nextIndex = (closestSegment + 1) % shape.PointCount;
                var nextPoint = shape.GetPoint(nextIndex);
                nextPoint.inTangent = right2 - (Vector2)nextPoint.position;
                shape.SetPoint(nextIndex, nextPoint);

                // Depth of the new anchor = the depth the RENDERED curve already has at this spot
                // (GenerateWithZ lerps z across the segment), so inserting a point does not change the curve.
                float insZ = Mathf.Lerp(prevPoint.position.z, nextPoint.position.z, closestT);
                Vector3 flatLocal = new Vector3(left3.x, left3.y, insZ);
                // Drop the new anchor straight onto the conform SURFACE (exactly where the "+" preview sits)
                // so it appears ON the line immediately — the flat split position only snapped into place
                // after the next drag/rebuild.  ToSurface is identity when not conforming, so flat shapes are
                // unchanged.  Tangents stay relative to the anchor's XY, preserving the local curve shape.
                Vector3 confLocal = matrix.inverse.MultiplyPoint3x4(ToSurface(matrix.MultiplyPoint3x4(flatLocal)));
                // Tangents are offsets RELATIVE TO THE ANCHOR THEY CAME FROM — i.e. the flat split point
                // (left3), NOT the conformed position.  Measuring them from the conformed anchor baked the
                // whole drape displacement into the handles, so a new point came out with huge handles
                // pointing far off the line instead of continuing it.
                var newPoint = new ShapePoint(
                    confLocal,
                    left2  - left3,
                    right1 - left3,
                    PointMode.Smooth
                );

                shape.InsertPoint(closestSegment + 1, newPoint);
                ResyncAnimatable(shape);

                s_selectedPoints.Clear();
                s_selectedPoints.Add(closestSegment + 1);
                s_primarySelection = closestSegment + 1;

                e.Use();
                GUI.changed = true;
            }

            // --- Right-click on point: remove point ---
            if ((e.type == EventType.MouseDown && e.button == 1 ||
                 e.type == EventType.ContextClick) &&
                hoveredPt >= 0 && LengthOf(shape, hoveredPt) > 3)
            {
                if (e.type == EventType.ContextClick)
                {
                    e.Use();
                }
                else
                {
                    // COMPOSITE index. hoveredPt can address an extra contour (a hole), and this used to pass
                    // it straight to shape.RemovePoint — which for contour 1..N is 100000+k and threw
                    // ArgumentOutOfRangeException. The guard was on shape.PointCount too, i.e. the wrong
                    // contour's length. RemovePt dispatches on the contour and refuses below 3 points.
                    int rc = ContourOf(hoveredPt);
                    Undo.RecordObject(shape, "Remove Shape Point");
                    if (rc != 0 && ContourHost != null) Undo.RecordObject(ContourHost, "Remove Shape Point");

                    // The world-handle carry and the animatable resync both describe `shape`'s point list, so
                    // they only apply when the removal actually happened there.
                    bool rHandles = rc == 0 && CaptureWorldHandles(shape, s_hInW, s_hOutW);
                    if (!RemovePt(shape, hoveredPt)) { e.Use(); return; }
                    int rPoint = PointOf(hoveredPt);
                    if (rHandles && rPoint >= 0 && rPoint < s_hInW.Count)
                    { s_hInW.RemoveAt(rPoint); s_hOutW.RemoveAt(rPoint); }
                    if (rc == 0) ResyncAnimatable(shape);
                    if (rHandles)
                    {
                        ShapeTopologyChanged?.Invoke();
                        ReapplyWorldHandles(shape, s_hInW, s_hOutW);
                        ShapeTopologyChanged?.Invoke();
                    }

                    s_selectedPoints.Remove(hoveredPt);
                    if (s_primarySelection == hoveredPt)
                        s_primarySelection = s_selectedPoints.Count > 0 ? GetFirstSelected() : -1;

                    var adjusted = new HashSet<int>();
                    foreach (int idx in s_selectedPoints)
                        adjusted.Add(idx > hoveredPt ? idx - 1 : idx);
                    s_selectedPoints.Clear();
                    foreach (int idx in adjusted)
                        s_selectedPoints.Add(idx);
                    if (s_primarySelection > hoveredPt)
                        s_primarySelection--;

                    s_hoveredPointIndex = -1;
                    e.Use();
                    GUI.changed = true;
                }
            }

            // --- Visual feedback ---
            if (e.type == EventType.Repaint)
            {
                // "+" preview on an EXTRA contour's segment
                if (xSeg >= 0 && SegmentPointsAt(shape, xSeg, out Vector2 m0, out Vector2 m1,
                                                              out Vector2 m2, out Vector2 m3))
                {
                    Vector2 mv = BezierUtility.EvaluateCubic(m0, m1, m2, m3, xT);
                    float mz = Mathf.Lerp(GetPt(shape, xSeg).position.z,
                                          GetPt(shape, NextIn(shape, xSeg)).position.z, xT);
                    Vector3 mw = ToSurface(matrix.MultiplyPoint3x4(new Vector3(mv.x, mv.y, mz)));
                    Handles.color = HandleStyles.AddPointColor;
                    DrawFilledSquare(mw, HandleUtility.GetHandleSize(mw) * HandleStyles.AddPointHandleSize);
                }

                // "+" preview on hovered segment
                if (nearSegment && closestSegment >= 0)
                {
                    shape.GetSegmentPoints(closestSegment,
                        out Vector2 cp0, out Vector2 cp1, out Vector2 cp2, out Vector2 cp3);
                    // The "+" marker MUST come from the same curve the hit-test used, or it renders offset
                    // from the cursor on exactly those segments where the two curves differ.
                    if (!TryGetSurfaceSegmentPoint(shape, closestSegment, closestT, out Vector3 worldAddPos))
                    {
                        Vector2 addPos = BezierUtility.EvaluateCubic(cp0, cp1, cp2, cp3, closestT);
                        float addZA = GetPt(shape, closestSegment).position.z;
                        float addZB = GetPt(shape, NextIn(shape, closestSegment)).position.z;
                        worldAddPos = ToSurface(matrix.MultiplyPoint3x4(
                            new Vector3(addPos.x, addPos.y, Mathf.Lerp(addZA, addZB, closestT))));
                    }
                    float addSize = HandleUtility.GetHandleSize(worldAddPos) * HandleStyles.AddPointHandleSize;

                    Handles.color = HandleStyles.AddPointColor;
                    DrawFilledSquare(worldAddPos, addSize);

                    Handles.BeginGUI();
                    Vector2 screenAdd = HandleUtility.WorldToGUIPoint(worldAddPos);
                    Vector2 curveNormal = GetScreenCurveNormal(cp0, cp1, cp2, cp3, closestT, matrix);
                    Vector2 labelOffset = curveNormal * 18f;
                    var labelStyle = HandleStyles.OverlayLabelStyle;
                    labelStyle.normal.textColor = HandleStyles.AddPointColor;
                    GUI.Label(new Rect(screenAdd.x + labelOffset.x - 10, screenAdd.y + labelOffset.y - 10, 20, 20),
                        "+", labelStyle);
                    Handles.EndGUI();
                }

                // "-" indicator on hovered point
                if (hoveredPt >= 0 && LengthOf(shape, hoveredPt) > 3)
                {
                    Vector3 ptWorld = ToSurface(matrix.MultiplyPoint3x4(GetPt(shape, hoveredPt).position));   // − marker on the conformed line

                    Handles.BeginGUI();
                    Vector2 screenPt = HandleUtility.WorldToGUIPoint(ptWorld);
                    Vector2 labelOff = GetScreenPointNormal(shape, hoveredPt, matrix) * 18f;
                    var labelStyle = HandleStyles.OverlayLabelStyle;
                    labelStyle.normal.textColor = HandleStyles.RemovePointColor;
                    GUI.Label(new Rect(screenPt.x + labelOff.x - 10, screenPt.y + labelOff.y - 10, 20, 20),
                        "-", labelStyle);
                    Handles.EndGUI();
                }
            }
        }

        private static Vector2 GetScreenCurveNormal(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3,
            float t, Matrix4x4 matrix)
        {
            Vector2 tangent = BezierUtility.EvaluateCubicDerivative(p0, p1, p2, p3, t);
            Vector3 worldPt = matrix.MultiplyPoint3x4(BezierUtility.EvaluateCubic(p0, p1, p2, p3, t));
            Vector3 worldTangentEnd = matrix.MultiplyPoint3x4(
                BezierUtility.EvaluateCubic(p0, p1, p2, p3, t) + tangent.normalized * 0.01f);

            Vector2 screenPt = HandleUtility.WorldToGUIPoint(worldPt);
            Vector2 screenTangentEnd = HandleUtility.WorldToGUIPoint(worldTangentEnd);
            Vector2 screenDir = (screenTangentEnd - screenPt).normalized;

            Vector2 normal = new Vector2(-screenDir.y, screenDir.x);
            return normal;
        }

        private static Vector2 GetScreenPointNormal(VectorShape shape, int pointIndex, Matrix4x4 matrix)
        {
            Vector3 worldPt = matrix.MultiplyPoint3x4(GetPt(shape, pointIndex).position);
            Vector2 screenPt = HandleUtility.WorldToGUIPoint(worldPt);

            int prevIdx = PrevIn(shape, pointIndex);
            int nextIdx = NextIn(shape, pointIndex);

            Vector3 worldPrev = matrix.MultiplyPoint3x4(GetPt(shape, prevIdx).position);
            Vector3 worldNext = matrix.MultiplyPoint3x4(GetPt(shape, nextIdx).position);

            Vector2 screenPrev = HandleUtility.WorldToGUIPoint(worldPrev);
            Vector2 screenNext = HandleUtility.WorldToGUIPoint(worldNext);

            Vector2 dir = ((screenNext - screenPt).normalized + (screenPt - screenPrev).normalized).normalized;
            Vector2 normal = new Vector2(-dir.y, dir.x);
            return normal;
        }

        private static void HandleDeletePoint(VectorShape shape)
        {
            if (s_selectedPoints.Count == 0) return;
            // NOT shape.PointCount: the selection can span contours, and a hole at its floor must not block
            // deleting from the outer (or vice versa). Each removal is checked against its OWN contour below.
            bool anyRemovable = false;
            foreach (int sel in s_selectedPoints)
                if (LengthOf(shape, sel) > 3) { anyRemovable = true; break; }
            if (!anyRemovable) return;

            Event e = Event.current;
            if (e.type == EventType.KeyDown &&
                (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace))
            {
                Undo.RecordObject(shape, "Delete Shape Points");

                // Descending order still works with composite indices: sorting ints groups them by contour
                // (contour = index / stride) and orders points descending WITHIN each contour, so removing one
                // never shifts an index still to be processed.
                var toRemove = new List<int>(s_selectedPoints);
                toRemove.Sort();
                toRemove.Reverse();

                if (ContourHost != null) Undo.RecordObject(ContourHost, "Delete Shape Points");

                bool mHandles = CaptureWorldHandles(shape, s_hInW, s_hOutW);
                bool removedFromShape = false;
                foreach (int idx in toRemove)
                {
                    if (LengthOf(shape, idx) <= 3) continue;      // that CONTOUR is at its floor
                    if (!IsValidIndex(shape, idx)) continue;
                    if (!RemovePt(shape, idx)) continue;

                    if (ContourOf(idx) == 0)
                    {
                        removedFromShape = true;
                        int p = PointOf(idx);
                        if (mHandles && p < s_hInW.Count)
                        { s_hInW.RemoveAt(p); s_hOutW.RemoveAt(p); }
                    }
                }

                // The animatable component mirrors `shape` only — resyncing after a hole-only delete would
                // rewrite it for a change it never saw.
                if (removedFromShape) ResyncAnimatable(shape);
                if (mHandles)
                {
                    ShapeTopologyChanged?.Invoke();
                    ReapplyWorldHandles(shape, s_hInW, s_hOutW);
                    ShapeTopologyChanged?.Invoke();
                }
                s_selectedPoints.Clear();
                s_primarySelection = -1;
                e.Use();
            }
        }

        #endregion

        #region Inspector GUI

        /// <summary>
        /// Draws the shared inspector GUI for shape presets, snapping, and selection info.
        /// Call from any component editor's OnInspectorGUI.
        /// When targetRect is provided, presets are scaled to fill that rect (used by UI graphics).
        /// </summary>
        public static void DrawShapeInspectorGUI(VectorShape shape, Rect? targetRect = null, bool showZ = true)
        {
            if (shape == null) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Grid Snapping", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            s_snapEnabled = EditorGUILayout.Toggle("Enable Snap", s_snapEnabled);
            EditorGUI.BeginDisabledGroup(!s_snapEnabled);
            s_snapSize = EditorGUILayout.FloatField("Snap Size", s_snapSize);
            s_snapSize = Mathf.Max(0.01f, s_snapSize);
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Shape Presets", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Rectangle"))
                ApplyPreset(shape, ShapePresets.CreateRectangle(), "Set Rectangle Preset", targetRect);
            if (GUILayout.Button("Circle"))
                ApplyPreset(shape, ShapePresets.CreateCircle(), "Set Circle Preset", targetRect);
            if (GUILayout.Button("Rounded Rect"))
                ApplyPreset(shape, ShapePresets.CreateRoundedRectangle(), "Set Rounded Rect Preset", targetRect);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Triangle"))
                ApplyPreset(shape, ShapePresets.CreatePolygon(3), "Set Triangle Preset", targetRect);
            if (GUILayout.Button("Pentagon"))
                ApplyPreset(shape, ShapePresets.CreatePolygon(5), "Set Pentagon Preset", targetRect);
            if (GUILayout.Button("Hexagon"))
                ApplyPreset(shape, ShapePresets.CreatePolygon(6), "Set Hexagon Preset", targetRect);
            if (GUILayout.Button("Star"))
                ApplyPreset(shape, ShapePresets.CreateStar(5), "Set Star Preset", targetRect);
            EditorGUILayout.EndHorizontal();

            // Selection info
            if (s_selectedPoints.Count > 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(
                    s_selectedPoints.Count == 1 ? "Selected Point" : $"Selected Points ({s_selectedPoints.Count})",
                    EditorStyles.boldLabel);

                if (s_selectedPoints.Count == 1 && IsValidIndex(shape, s_primarySelection))
                {
                    var point = GetPt(shape, s_primarySelection);

                    EditorGUI.BeginChangeCheck();
                    var newMode = (PointMode)EditorGUILayout.EnumPopup("Point Mode", point.mode);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(shape, "Change Point Mode");
                        point.mode = newMode;
                        point.EnforceMode();
                        SetPt(shape, s_primarySelection, point);
                        SyncPointToAnimatable(s_primarySelection, point);
                    }

                    // Per-corner rounding (conformed lines).  Off = follow the shape's Corner Rounding, so
                    // existing shapes are untouched; on = this corner alone, 0 for a crisp corner among
                    // rounded ones (or a round one among sharp).
                    //
                    // SHOWN ONLY WHERE IT DOES SOMETHING.  `overrideCornerRounding` is read in exactly one
                    // place — the fillet loop in VectorShapeLine.BuildConformSurfaceCurve — so it is INERT
                    // on a flat line, which is why toggling it on an imported SVG appeared to do nothing.
                    // It is also hidden outright for an imported SVG: those corners come from the file and
                    // are what "crisp like Illustrator" means, the shape-level Corner Rounding already
                    // covers a conformed SVG, and it only ever reached contour 0 anyway (a letter's
                    // counters would never match it).  Hidden ONLY when we can positively determine the
                    // case: an unknown host still shows the control, so nothing else loses it.
                    var rcHostLine = ContourHost;
                    var rcHostHub  = rcHostLine != null ? rcHostLine.GetComponent<VectorShapeHub>() : null;
                    bool rcIsSvg   = rcHostHub  != null && rcHostHub.SvgImported;
                    bool rcInert   = rcHostLine != null && !rcHostLine.LineConform;
                    if (!rcIsSvg && !rcInert)
                    {
                    EditorGUI.BeginChangeCheck();
                    bool newOverride = EditorGUILayout.Toggle(
                        new GUIContent("Round This Corner",
                            "Override the shape's Corner Rounding for THIS corner only (conformed lines)."),
                        point.overrideCornerRounding);
                    float newRounding = point.cornerRounding;
                    if (newOverride)
                    {
                        EditorGUI.indentLevel++;
                        newRounding = EditorGUILayout.Slider(
                            new GUIContent("Rounding", "0 = sharp corner, 1 = the usual round, higher = softer."),
                            Mathf.Clamp(point.cornerRounding, 0f, 1f), 0f, 1f);
                        EditorGUI.indentLevel--;
                    }
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(shape, "Change Corner Rounding");
                        point.overrideCornerRounding = newOverride;
                        point.cornerRounding = newRounding;
                        SetPt(shape, s_primarySelection, point);
                    }
                    }

                    EditorGUI.BeginChangeCheck();
                    if (showZ)
                    {
                        Vector3 newPos = EditorGUILayout.Vector3Field("Position", point.position);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(shape, "Set Point Position");
                            point.position = newPos;
                            SetPt(shape, s_primarySelection, point);
                        }
                    }
                    else
                    {
                        Vector2 newPos2D = EditorGUILayout.Vector2Field("Position", (Vector2)point.position);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(shape, "Set Point Position");
                            point.position = new Vector3(newPos2D.x, newPos2D.y, point.position.z);
                            SetPt(shape, s_primarySelection, point);
                        }
                    }
                }
                else if (s_selectedPoints.Count > 1)
                {
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Set All to Corner"))
                    {
                        SetSelectionMode(shape, PointMode.Corner);
                    }
                    if (GUILayout.Button("Set All to Smooth"))
                    {
                        SetSelectionMode(shape, PointMode.Smooth);
                    }
                    if (GUILayout.Button("Set All to Symmetric"))
                    {
                        SetSelectionMode(shape, PointMode.Symmetric);
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Click a point to select it and drag to move.\n" +
                "Ctrl/Cmd+Click to multi-select. Alt+Drag to box-select.\n" +
                "Hover a segment edge and click to add a point (+).\n" +
                "Right-click a point to remove it (-).\n" +
                "Delete/Backspace also removes selected points.\n" +
                "Drag tangent handles to create curves.\n" +
                "Drag the 4-arrow icon in the bounding box centre to move the whole shape.\n" +
                "Hover the INSIDE of any bounding-box corner (between corner and centre)\n" +
                "to see the rotation cursor; drag to rotate the whole shape.\n" +
                "  Shift while rotating = snap to 15° increments.\n" +
                "Drag the blue bounding-box handles to scale the whole shape\n" +
                "(corners = both axes, edges = one axis, Shift = uniform).\n" +
                "Hold Alt / Option while dragging a scale handle to scale from centre.\n" +
                "Shift+Alt / Shift+Option = uniform scale from centre (Photoshop-style).",
                MessageType.Info);
        }

        private static List<ShapePoint> MaybeScalePreset(List<ShapePoint> points, Rect? targetRect)
        {
            if (!targetRect.HasValue) return points;
            return ScalePointsToRect(points, targetRect.Value);
        }

        public static List<ShapePoint> ScalePointsToRect(List<ShapePoint> points, Rect rect)
        {
            if (points.Count < 2) return points;

            Vector2 min = (Vector2)points[0].position, max = min;
            for (int i = 1; i < points.Count; i++)
            {
                min = Vector2.Min(min, (Vector2)points[i].position);
                max = Vector2.Max(max, (Vector2)points[i].position);
            }

            Vector2 shapeSize = max - min;
            if (shapeSize.x < 0.0001f) shapeSize.x = 1f;
            if (shapeSize.y < 0.0001f) shapeSize.y = 1f;

            float scaleX = rect.width / shapeSize.x;
            float scaleY = rect.height / shapeSize.y;
            Vector2 shapeCenter = (min + max) * 0.5f;
            Vector2 rectCenter = rect.center;

            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                p.position = new Vector3(
                    (p.position.x - shapeCenter.x) * scaleX + rectCenter.x,
                    (p.position.y - shapeCenter.y) * scaleY + rectCenter.y,
                    p.position.z
                );
                p.inTangent = new Vector2(p.inTangent.x * scaleX, p.inTangent.y * scaleY);
                p.outTangent = new Vector2(p.outTangent.x * scaleX, p.outTangent.y * scaleY);
                points[i] = p;
            }

            return points;
        }

        private static void SetSelectionMode(VectorShape shape, PointMode mode)
        {
            Undo.RecordObject(shape, "Change Point Modes");
            foreach (int idx in s_selectedPoints)
            {
                if (!IsValidIndex(shape, idx)) continue;
                var pt = GetPt(shape, idx);
                pt.mode = mode;
                pt.EnforceMode();
                SetPt(shape, idx, pt);
                SyncPointToAnimatable(idx, pt);
            }
        }

        private static void ApplyPreset(VectorShape shape, List<ShapePoint> presetPts, string undoName, Rect? targetRect)
        {
            Undo.RecordObject(shape, undoName);

            var go = Selection.activeGameObject;
            var animatable = s_activeAnimatable;
            if (animatable == null && go != null)
                animatable = go.GetComponent<VectorShapeAnimatable>();

            bool animMode = IsAnimationRecording() && animatable != null;
            int currentCount = animMode ? animatable.PointCount : 0;
            int newCount = presetPts.Count;
            const int minMorphCount = 16;
            int targetCount = animMode
                ? Mathf.Max(Mathf.Max(currentCount, newCount), minMorphCount)
                : Mathf.Max(currentCount, newCount);

            if (animMode)
            {
                var paddedPreset = ShapePresets.PadToCount(presetPts, targetCount);

                var currentShape = new List<ShapePoint>();
                if (currentCount > 0)
                {
                    for (int i = 0; i < currentCount; i++)
                        currentShape.Add(animatable.GetPoint(i));
                    currentShape = ShapePresets.PadToCount(currentShape, targetCount);
                }

                var scaledPreset = MaybeScalePreset(new List<ShapePoint>(paddedPreset), targetRect);

                if (currentShape.Count == scaledPreset.Count && currentShape.Count > 0)
                {
                    int offset = ShapePresets.FindBestRotationOffset(currentShape, scaledPreset);
                    if (offset != 0)
                        scaledPreset = ShapePresets.RotatePoints(scaledPreset, offset);
                }

                shape.SetPoints(scaledPreset);

                if (targetCount > currentCount)
                {
                    var prevActiveAnimatable = s_activeAnimatable;
                    s_activeAnimatable = animatable;
                    BackfillExtraPointKeyframes(currentCount, targetCount);
                    s_activeAnimatable = prevActiveAnimatable;
                }

                SyncAndKeyframeAllPoints(shape, animatable.gameObject);
            }
            else
            {
                shape.SetPoints(MaybeScalePreset(presetPts, targetRect));
            }

            ClearSelection();
            GUI.changed = true;
        }

        #endregion

        #region Animation Recording Sync

        private static void EnsureAnimatableInSync(VectorShapeAnimatable animatable, VectorShape shape)
        {
            if (animatable == null || shape == null) return;
            if (animatable.PointCount == shape.PointCount) return;

            Undo.RecordObject(animatable, "Sync Animatable Points");
            animatable.SyncFromShape();
            EditorUtility.SetDirty(animatable);
        }

        private static bool s_isSyncing;

        private static void SyncPointToAnimatable(int index, ShapePoint point)
        {
            // The animatable component mirrors `shape`'s point list only. A composite index into an EXTRA
            // contour has no slot there, and writing one would land on an unrelated keyframed point.
            if (ContourOf(index) != 0) return;
            var animatable = s_activeAnimatable;
            if (animatable == null)
            {
                var go = Selection.activeGameObject;
                if (go != null) animatable = go.GetComponent<VectorShapeAnimatable>();
            }
            if (animatable == null) return;
            if (index < 0 || index >= animatable.PointCount) return;
            if (s_isSyncing) return;

            s_isSyncing = true;
            try
            {
                Undo.RecordObject(animatable, "Edit Shape Point");
                animatable.SetPoint(index, point);

                if (IsAnimationRecording())
                    SetKeyframesViaRecording(index, point);
            }
            finally
            {
                s_isSyncing = false;
            }
        }

        private static GameObject FindAnimationRoot(GameObject go)
        {
            if (go == null) return null;
            var animator = go.GetComponentInParent<Animator>();
            if (animator != null) return animator.gameObject;
            var anim = go.GetComponentInParent<Animation>();
            if (anim != null) return anim.gameObject;
            return null;
        }

        private static System.Type s_animWindowType;
        private static PropertyInfo s_animClipProp;
        private static PropertyInfo s_animTimeProp;
        private static PropertyInfo s_recordingProp;
        private static bool s_animReflectionReady;

        private static void EnsureAnimWindowReflection()
        {
            if (s_animReflectionReady) return;
            s_animReflectionReady = true;
            s_animWindowType = typeof(EditorWindow).Assembly.GetType("UnityEditor.AnimationWindow");
            if (s_animWindowType == null) return;
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            s_animClipProp = s_animWindowType.GetProperty("animationClip", flags);
            s_animTimeProp = s_animWindowType.GetProperty("time", flags);
            s_recordingProp = s_animWindowType.GetProperty("recording", flags);
        }

        private static bool IsAnimationRecording()
        {
            if (!AnimationMode.InAnimationMode()) return false;
            var window = GetAnimWindow();
            if (window == null || s_recordingProp == null) return false;
            return (bool)s_recordingProp.GetValue(window);
        }

        private static EditorWindow GetAnimWindow()
        {
            EnsureAnimWindowReflection();
            if (s_animWindowType == null) return null;
            var windows = Resources.FindObjectsOfTypeAll(s_animWindowType);
            return (windows != null && windows.Length > 0) ? windows[0] as EditorWindow : null;
        }

        private static void SetKeyframesViaRecording(int index, ShapePoint point)
        {
            if (s_activeAnimatable == null) return;

            GameObject root = FindAnimationRoot(s_activeAnimatable.gameObject);
            if (root == null) return;

            var window = GetAnimWindow();
            AnimationClip clip = window != null && s_animClipProp != null
                ? s_animClipProp.GetValue(window) as AnimationClip
                : null;

            if (clip == null)
            {
                var legacyAnim = root.GetComponent<Animation>();
                if (legacyAnim != null) clip = legacyAnim.clip;
            }

            if (clip == null) return;

            string path = AnimationUtility.CalculateTransformPath(
                s_activeAnimatable.transform, root.transform);
            float time = (window != null && s_animTimeProp != null)
                ? (s_animTimeProp.GetValue(window) is float t ? t : 0f)
                : 0f;

            var type = typeof(VectorShapeAnimatable);
            ShapePoint old = s_activeAnimatable.GetPoint(index);
            const float eps = 0.0001f;

            if (Mathf.Abs(point.position.x - old.position.x) > eps)
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PosXField(index), time, point.position.x);
            if (Mathf.Abs(point.position.y - old.position.y) > eps)
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PosYField(index), time, point.position.y);
            if (Mathf.Abs(point.position.z - old.position.z) > eps)
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PosZField(index), time, point.position.z);
            if (Mathf.Abs(point.inTangent.x - old.inTangent.x) > eps)
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.InTanXField(index), time, point.inTangent.x);
            if (Mathf.Abs(point.inTangent.y - old.inTangent.y) > eps)
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.InTanYField(index), time, point.inTangent.y);
            if (Mathf.Abs(point.outTangent.x - old.outTangent.x) > eps)
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.OutTanXField(index), time, point.outTangent.x);
            if (Mathf.Abs(point.outTangent.y - old.outTangent.y) > eps)
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.OutTanYField(index), time, point.outTangent.y);
        }

        private static void SetKeyIfNeeded(AnimationClip clip, string path, System.Type type,
            string propertyName, float time, float value)
        {
            var binding = EditorCurveBinding.FloatCurve(path, type, propertyName);
            bool curveExists = AnimationUtility.GetEditorCurve(clip, binding) != null;
            if (Mathf.Abs(value) < 0.0001f && !curveExists) return;
            SetOrCreateKey(clip, path, type, propertyName, time, value);
        }

        private static void SetOrCreateKey(AnimationClip clip, string path, System.Type type,
            string propertyName, float time, float value)
        {
            var binding = EditorCurveBinding.FloatCurve(path, type, propertyName);
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding)
                ?? new AnimationCurve();

            for (int i = curve.length - 1; i >= 0; i--)
            {
                if (Mathf.Approximately(curve.keys[i].time, time))
                {
                    curve.RemoveKey(i);
                    break;
                }
            }

            curve.AddKey(new Keyframe(time, value));
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static void ResyncAnimatable(VectorShape shape)
        {
            if (s_activeAnimatable == null || shape == null) return;
            Undo.RecordObject(s_activeAnimatable, "Sync Animatable Points");
            s_activeAnimatable.SyncFromShape();
            EditorUtility.SetDirty(s_activeAnimatable);
        }

        /// <summary>
        /// When the new preset has more points than the old one, retroactively add
        /// keyframes for the extra indices at all existing keyframe times.
        /// Reconstructs the old shape from keyframes and resamples it to the new
        /// count so extra points are distributed along the contour for smooth morphing.
        /// </summary>
        private static void BackfillExtraPointKeyframes(int oldCount, int newCount)
        {
            if (s_activeAnimatable == null || oldCount >= newCount || oldCount <= 0) return;

            GameObject root = FindAnimationRoot(s_activeAnimatable.gameObject);
            if (root == null) return;

            var window = GetAnimWindow();
            AnimationClip clip = window != null && s_animClipProp != null
                ? s_animClipProp.GetValue(window) as AnimationClip
                : null;
            if (clip == null)
            {
                var legacyAnim = root.GetComponent<Animation>();
                if (legacyAnim != null) clip = legacyAnim.clip;
            }
            if (clip == null) return;

            string path = AnimationUtility.CalculateTransformPath(
                s_activeAnimatable.transform, root.transform);
            var type = typeof(VectorShapeAnimatable);

            var existingTimes = new HashSet<float>();
            for (int i = 0; i < oldCount; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(clip,
                    EditorCurveBinding.FloatCurve(path, type, VectorShapeAnimatable.PosXField(i)));
                if (curve == null) continue;
                foreach (var key in curve.keys)
                    existingTimes.Add(key.time);
            }

            if (existingTimes.Count == 0) return;

            foreach (float t in existingTimes)
            {
                var oldShape = new List<ShapePoint>();
                for (int i = 0; i < oldCount; i++)
                {
                    float px = EvalCurve(clip, path, type, VectorShapeAnimatable.PosXField(i), t);
                    float py = EvalCurve(clip, path, type, VectorShapeAnimatable.PosYField(i), t);
                    float ix = EvalCurve(clip, path, type, VectorShapeAnimatable.InTanXField(i), t);
                    float iy = EvalCurve(clip, path, type, VectorShapeAnimatable.InTanYField(i), t);
                    float ox = EvalCurve(clip, path, type, VectorShapeAnimatable.OutTanXField(i), t);
                    float oy = EvalCurve(clip, path, type, VectorShapeAnimatable.OutTanYField(i), t);
                    oldShape.Add(new ShapePoint(
                        new Vector2(px, py),
                        new Vector2(ix, iy),
                        new Vector2(ox, oy),
                        PointMode.Corner));
                }

                var resampled = ShapePresets.PadToCount(oldShape, newCount);

                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PointCountField, t, newCount);

                for (int i = 0; i < newCount; i++)
                {
                    var rpt = resampled[i];
                    SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PosXField(i), t, rpt.position.x);
                    SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PosYField(i), t, rpt.position.y);
                    SetKeyIfNeeded(clip, path, type, VectorShapeAnimatable.PosZField(i), t, rpt.position.z);
                    SetKeyIfNeeded(clip, path, type, VectorShapeAnimatable.InTanXField(i), t, rpt.inTangent.x);
                    SetKeyIfNeeded(clip, path, type, VectorShapeAnimatable.InTanYField(i), t, rpt.inTangent.y);
                    SetKeyIfNeeded(clip, path, type, VectorShapeAnimatable.OutTanXField(i), t, rpt.outTangent.x);
                    SetKeyIfNeeded(clip, path, type, VectorShapeAnimatable.OutTanYField(i), t, rpt.outTangent.y);
                }
            }
        }

        private static float EvalCurve(AnimationClip clip, string path, System.Type type, string prop, float time)
        {
            var curve = AnimationUtility.GetEditorCurve(clip,
                EditorCurveBinding.FloatCurve(path, type, prop));
            return curve != null ? curve.Evaluate(time) : 0f;
        }

        /// <summary>
        /// Call after applying a preset shape during animation recording.
        /// Syncs the animatable and keyframes ALL fields (positions + tangents) for ALL
        /// points at the current time.  Also backfills missing keyframes on any newly
        /// created curves at every other existing keyframe time so animation interpolation
        /// works correctly when morphing between shapes with different point/tangent layouts
        /// (e.g. Square → Circle: square's zero tangents must be keyframed at frame 0 so
        /// they don't take on the circle's tangent values at frame 0).
        /// </summary>
        public static void SyncAndKeyframeAllPoints(VectorShape shape, GameObject go)
        {
            if (shape == null || go == null) return;

            var animatable = go.GetComponent<VectorShapeAnimatable>();
            if (animatable == null) return;

            Undo.RecordObject(animatable, "Sync Shape Preset");
            animatable.SyncFromShape();
            EditorUtility.SetDirty(animatable);

            if (!IsAnimationRecording()) return;

            GameObject root = FindAnimationRoot(go);
            if (root == null) return;

            var window = GetAnimWindow();
            AnimationClip clip = window != null && s_animClipProp != null
                ? s_animClipProp.GetValue(window) as AnimationClip
                : null;
            if (clip == null)
            {
                var legacyAnim = root.GetComponent<Animation>();
                if (legacyAnim != null) clip = legacyAnim.clip;
            }
            if (clip == null) return;

            string path = AnimationUtility.CalculateTransformPath(
                animatable.transform, root.transform);
            float time = (window != null && s_animTimeProp != null)
                ? (s_animTimeProp.GetValue(window) is float t ? t : 0f)
                : 0f;

            var type = typeof(VectorShapeAnimatable);
            int count = Mathf.Min(shape.PointCount, VectorShapeAnimatable.MaxPoints);

            // Discover all existing keyframe times in the clip across the animatable's
            // properties. We need this so any newly-created tangent curve gets keyed at
            // every existing time (with value 0) — otherwise it would interpolate as a
            // constant non-zero value across the entire animation, deforming the shape
            // at every other keyframe time.
            var allExistingTimes = CollectAllAnimatableTimes(clip, path, type);
            allExistingTimes.Add(time);

            SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PointCountField, time, count);

            for (int i = 0; i < count; i++)
            {
                var pt = shape.GetPoint(i);

                // Positions: always keyed at the current time.
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PosXField(i), time, pt.position.x);
                SetOrCreateKey(clip, path, type, VectorShapeAnimatable.PosYField(i), time, pt.position.y);
                SetKeyIfNeeded(clip, path, type, VectorShapeAnimatable.PosZField(i), time, pt.position.z);

                // Tangents: ALWAYS key at the current time (even if 0).  This ensures
                // the curve exists with the correct value at this frame, so subsequent
                // presets at other frames don't pollute this frame's value.
                KeyFieldWithBackfill(clip, path, type, VectorShapeAnimatable.InTanXField(i), time, pt.inTangent.x, allExistingTimes);
                KeyFieldWithBackfill(clip, path, type, VectorShapeAnimatable.InTanYField(i), time, pt.inTangent.y, allExistingTimes);
                KeyFieldWithBackfill(clip, path, type, VectorShapeAnimatable.OutTanXField(i), time, pt.outTangent.x, allExistingTimes);
                KeyFieldWithBackfill(clip, path, type, VectorShapeAnimatable.OutTanYField(i), time, pt.outTangent.y, allExistingTimes);
            }
        }

        /// <summary>
        /// Collects every distinct keyframe time across all VectorShapeAnimatable
        /// properties on the given path. Used to identify pre-existing animation
        /// frames that need backfilled keys when new curves are introduced.
        /// </summary>
        private static HashSet<float> CollectAllAnimatableTimes(AnimationClip clip, string path, System.Type type)
        {
            var times = new HashSet<float>();
            var bindings = AnimationUtility.GetCurveBindings(clip);
            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                if (b.path != path || b.type != type) continue;
                var c = AnimationUtility.GetEditorCurve(clip, b);
                if (c == null) continue;
                for (int k = 0; k < c.length; k++)
                    times.Add(c.keys[k].time);
            }
            return times;
        }

        /// <summary>
        /// Sets a key for the field at the given time. If the field's curve was newly
        /// created by this call (didn't exist before), backfills 0-value keys at every
        /// other existing animation time so the curve doesn't unexpectedly interpolate
        /// non-zero values into shapes that previously had zero for this field.
        /// </summary>
        private static void KeyFieldWithBackfill(AnimationClip clip, string path, System.Type type,
            string propertyName, float time, float value, HashSet<float> allExistingTimes)
        {
            var binding = EditorCurveBinding.FloatCurve(path, type, propertyName);
            bool curveExisted = AnimationUtility.GetEditorCurve(clip, binding) != null;

            SetOrCreateKey(clip, path, type, propertyName, time, value);

            if (!curveExisted && allExistingTimes != null)
            {
                foreach (float t in allExistingTimes)
                {
                    if (Mathf.Approximately(t, time)) continue;
                    SetOrCreateKey(clip, path, type, propertyName, t, 0f);
                }
            }
        }

        #endregion
    }
}
