using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    // ── CONFORMED FILL — PHASE 2: SURFACE REGION EXTRACTION ─────────────────────────────────────────
    //
    // Phase 1 ("subdivide & drape", VectorShapeLine.FillConform.cs) tessellates the shape in its AUTHORING
    // PLANE and projects every vertex onto the target.  That is a mapping from a flat polygon to a curved
    // surface, and it has hard mathematical limits that no amount of fixing removes:
    //
    //   • past ~a hemisphere of coverage the projection folds (many xy map to one surface point);
    //   • interior vertices pass near the target's centre, where the projection direction is undefined;
    //   • a flat triangle is a CHORD of a curved surface, sagging below it by ~L^2/8R — so any stretched
    //     triangle sinks into the model no matter how the lift is tuned.
    //
    // This phase does not project anything.  The fill IS a piece of the model's own surface:
    //
    //   1. Snap the closed line to a cycle of MESH VERTICES (nearest vertex per sample, then a shortest
    //      edge path between consecutive ones so the cycle is guaranteed CONNECTED and CLOSED).
    //   2. Treat that cycle's edges as a WALL and flood the triangle graph across every non-wall edge.
    //   3. A closed wall on a closed surface must split it into EXACTLY TWO components.  That is a
    //      self-check: any other count means the wall leaked, and we fall back to Phase 1 rather than
    //      render garbage.
    //   4. Emit the chosen component's triangles verbatim, then pull the rim vertices onto the line so the
    //      fill's boundary coincides with the outline exactly.
    //
    // Consequences: arbitrary topology (wraps, concave, ribbed) works by construction, the fill can never
    // sink into the model because it IS the surface, and cost is O(mesh) rather than O(subdivision).
    // Requires a READABLE mesh — that is the one hard prerequisite.
    public partial class VectorShapeLine
    {

        // SurfaceExact is the default and falls back to Projected automatically when the mesh is unreadable
        // or the wall fails to split the surface.  Projected forces the Phase 1 path.
        // Which of the two regions the closed loop bounds is "inside".  A loop on a closed surface bounds two
        // valid regions and neither is inherently correct, so the smaller is used by default and this flips it.
        [SerializeField] private bool fillRegionInvert = false;

        public bool            FillRegionInvert { get => fillRegionInvert; set { fillRegionInvert = value; Rebuild(); } }

        // The fan's (ring, angle) grid, kept so other features can sample the filled AREA rather than just
        // its outline — Cast Light uses it to spread lights over the region.
        private int   _fanRings, _fanLoop;
        private int[] _fanIdx;                       // (rings+1) * loop, ring-major; ring 0 = centre
        internal bool FillFanReady => _fanIdx != null && _fanRings > 0 && _fanLoop > 0 &&
                                      _fillConformPos.Count > 0;

        /// <summary>
        /// Evenly-spread sample over the FILLED AREA (local space), for lighting the region rather than its
        /// edge.  Uses a Vogel/sunflower spiral — radius sqrt(k/N) with the golden angle — which distributes
        /// points by EQUAL AREA rather than equal radius, so the middle doesn't end up over-lit while the rim
        /// starves (a plain ring-and-spoke grid does exactly that).
        /// </summary>
        [System.NonSerialized] internal bool _fillFromChart;
        [System.NonSerialized] private int[]   _fillLightPick;
        [System.NonSerialized] private float[] _fillLightNearest;   // scratch for BuildFillLightPicks

        /// <summary>
        /// Choose `total` interior vertices spread as evenly as possible over the fill, by farthest-point
        /// sampling: start at the vertex nearest the centroid, then repeatedly take whichever candidate is
        /// furthest from everything chosen so far.  O(total x candidates) with total &lt;= 64, so a few tens of
        /// thousands of distance tests once per rebuild.
        /// </summary>
        private bool BuildFillLightPicks(int total)
        {
            int cnt = _fillConformPos.Count;
            int first = Mathf.Clamp(_chartBoundaryCount, 0, cnt);
            if (cnt - first < 1) first = 0;                       // no interior yet: use the whole mesh
            int candidates = cnt - first;
            if (candidates < 1 || total < 1) { _fillLightPick = null; return false; }

            if (_fillLightPick == null || _fillLightPick.Length != total) _fillLightPick = new int[total];

            Vector3 centroid = Vector3.zero;
            for (int i = first; i < cnt; i++) centroid += _fillConformPos[i];
            centroid /= candidates;

            int best = first;
            float bestD = float.MaxValue;
            for (int i = first; i < cnt; i++)
            {
                float d = (_fillConformPos[i] - centroid).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            _fillLightPick[0] = best;

            // Running nearest-chosen distance per candidate, updated as each pick lands.
            //
            // REUSED, not reallocated.  This ran `new float[candidates]` on every rebuild, and `candidates`
            // is the chart's interior vertex count — thousands on a dense fill.  Cast Light rebuilds
            // whenever the shape moves, so a wave or a drag turned that into a multi-kilobyte allocation
            // per frame, purely to be overwritten immediately.  Only [0, candidates) is ever touched, so an
            // over-sized buffer from a previous, denser fill is safe to keep.
            if (_fillLightNearest == null || _fillLightNearest.Length < candidates)
                _fillLightNearest = new float[candidates];
            var nearest = _fillLightNearest;
            for (int i = 0; i < candidates; i++)
                nearest[i] = (_fillConformPos[first + i] - _fillConformPos[best]).sqrMagnitude;

            for (int p = 1; p < total; p++)
            {
                int pick = 0; float far = -1f;
                for (int i = 0; i < candidates; i++)
                    if (nearest[i] > far) { far = nearest[i]; pick = i; }

                int vi = first + pick;
                _fillLightPick[p] = vi;
                for (int i = 0; i < candidates; i++)
                {
                    float d = (_fillConformPos[first + i] - _fillConformPos[vi]).sqrMagnitude;
                    if (d < nearest[i]) nearest[i] = d;
                }
            }
            return true;
        }


        /// <summary>
        /// A point spread over the FILL'S AREA, for Cast Light's "Light The Fill".
        ///
        /// Two meshes can arrive here.  The FAN has an explicit (ring, angle) grid, so it is sampled on a
        /// golden-angle spiral through that grid.  The CHART has no such grid — it nulls _fanIdx, because a
        /// Delaunay mesh has no rings — and this method used to simply return false there, silently dropping
        /// Light The Fill back to walking the OUTLINE.  That is why two shapes with identical settings placed
        /// their lights differently: whichever one the chart built got edge placement and the other got area
        /// placement.  Same class of bug as Invert Region — a feature that kept working only on the path that
        /// stopped being the default.
        ///
        /// The chart needs no grid: its lattice is near-uniform ON THE SURFACE by construction, so walking
        /// the interior vertices with a low-discrepancy (golden-ratio) step is already an even area sample.
        /// Boundary vertices are skipped — they are the outline, which is precisely what this is not.
        /// </summary>
        internal bool TryFillLightSample(int k, int total, out Vector3 localPos, out Vector3 localNrm)
        {
            localPos = default; localNrm = Vector3.forward;
            if (total <= 0) return false;

            if (_fillFromChart)
            {
                // FARTHEST-POINT SAMPLING, not a walk over the vertex list.
                //
                // The first attempt stepped through the interior vertices by a golden-ratio fraction of the
                // INDEX.  That assumes index order carries no structure, and here it carries a lot: the
                // lattice is appended ring by ring from the centre outwards, so an index fraction is really a
                // RADIUS, and four lights came out at four radii with whatever angles the ring order happened
                // to give — bunched, which is the regression.
                //
                // Farthest-point sampling asks the only question that matters: put each light as far as
                // possible from the ones already placed.  It reads actual positions, so it cannot be fooled
                // by vertex ordering, mesh density or the chart's distortion, and it is deterministic.
                // Built once per rebuild (k == 0) and reused for the rest of the lights.
                if (k == 0 && !BuildFillLightPicks(total)) return false;
                if (_fillLightPick == null || k >= _fillLightPick.Length) return false;
                int cv = _fillLightPick[k];
                if (cv < 0 || cv >= _fillConformPos.Count) return false;
                localPos = _fillConformPos[cv];
                localNrm = _fillConformNrm[cv];
                return true;
            }

            if (!FillFanReady) return false;
            float rr = total == 1 ? 0f : Mathf.Sqrt((k + 0.5f) / total);
            float th = k * 2.39996323f;                       // golden angle
            int ring = Mathf.Clamp(Mathf.RoundToInt(rr * _fanRings), 0, _fanRings);
            int ang  = ((Mathf.RoundToInt(th / (Mathf.PI * 2f) * _fanLoop) % _fanLoop) + _fanLoop) % _fanLoop;
            int vi   = _fanIdx[ring * _fanLoop + ang];
            if (vi < 0 || vi >= _fillConformPos.Count) return false;
            localPos = _fillConformPos[vi];
            localNrm = _fillConformNrm[vi];
            return true;
        }

        // Mesh-graph scratch, rebuilt per fill (cheap next to the flood itself).
        private readonly Dictionary<long, List<int>> _srEdgeTris = new Dictionary<long, List<int>>(2048);
        private readonly Dictionary<int, int>        _srVertMap  = new Dictionary<int, int>(2048);

        /// <summary>Logs WHY the surface path declined and returns false.  Every exit routes through here —
        /// a silent `return false` here is indistinguishable from "the feature isn't running", which is
        /// exactly the confusion that cost a full test cycle.</summary>
        private bool SurfaceBail(string reason)
        {
            if (conformDebugLog && !EditorDragPreview)
                Debug.LogWarning($"[VSConform] fill SurfaceExact DECLINED: {reason} — using Projected.", this);
            return false;
        }

        private static long EdgeKey(int a, int b)
            => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        /// <summary>The conform target's mesh and the transform it lives in.  Prefers the rendered mesh (a
        /// primitive's collider carries no mesh at all), falling back to a MeshCollider's.</summary>
        private bool TryGetConformMesh(out Mesh mesh, out Transform meshTf, out string why)
        {
            mesh = null; meshTf = null; why = null;
            Transform t = lineConformTarget;
            if (t == null) { why = "Conform Target is not set"; return false; }

            var mf = t.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) { mesh = mf.sharedMesh; meshTf = mf.transform; }
            else
            {
                var mc = t.GetComponentInChildren<MeshCollider>();
                if (mc != null && mc.sharedMesh != null) { mesh = mc.sharedMesh; meshTf = mc.transform; }
            }
            if (mesh == null || meshTf == null)
            { why = $"no MeshFilter or MeshCollider mesh found under '{t.name}'"; return false; }
            if (!mesh.isReadable)
            { why = $"mesh '{mesh.name}' is not readable — enable Read/Write in its import settings"; return false; }
            return true;
        }

        /// <summary>
        /// Builds the fill by SWEEPING THE CONFORMED CURVE INWARD across the surface — the approach a 3ds Max
        /// user would reach for, and the one the user asked for.
        ///
        /// WHY NOT CLASSIFY.  Every earlier attempt asked "is this mesh vertex inside the loop?" for tens of
        /// thousands of vertices — via nearest-segment binormals, solid angle, connected components, seeded
        /// floods.  Each was a real algorithm and each failed differently, because a single misjudged vertex
        /// punches a visible hole and there are 23,468 chances to be wrong.
        ///
        /// This asks nothing.  The rim IS the conformed line (already correct and smooth), interior rings are
        /// interpolated from the line toward the region's centre, and every generated point is pushed onto the
        /// true surface by closest-point.  Properties that follow BY CONSTRUCTION, not by tuning:
        ///   • no holes — the topology is a fan of quads, generated, never selected;
        ///   • the boundary is exactly the outline, so fill and line cannot disagree;
        ///   • every vertex lies on the model, so nothing can sink into it;
        ///   • resolution comes from Conform Detail, not from the model's tessellation.
        /// The one real limit: the region must be star-shaped about its centre (a severely concave loop can
        /// overlap near the middle). That is a far milder failure than a hole in the middle of the fill.
        /// </summary>
        private bool BuildSurfaceRegionFill()
        {
            _fillFromChart = false;      // this path DOES build the (ring, angle) grid
            if (_polylineCache == null || _polylineCache.Count < 4)
                return SurfaceBail($"polyline has {(_polylineCache?.Count ?? 0)} points");
            if (!TryGetConformMesh(out Mesh mesh, out Transform meshTf, out string meshWhy))
                return SurfaceBail(meshWhy);
            var query = MeshSurfaceQuery.Get(mesh);
            if (query == null)
                return SurfaceBail($"mesh '{mesh.name}' could not be prepared for closest-point queries");

            // ── the conformed curve, in mesh-local space ──────────────────────────────────────────────
            var loop = new List<Vector3>(_polylineCache.Count);
            for (int i = 0; i < _polylineCache.Count; i++)
                loop.Add(meshTf.InverseTransformPoint(transform.TransformPoint(_polylineCache[i])));
            // Drop a closing point that merely REPEATS the first, measured against the loop's own spacing.
            //
            // A fixed 1e-6 epsilon was effectively never met: the polyline's own cull only compares
            // CONSECUTIVE points, so the closing point can sit a whole cull-threshold away from the first and
            // still survive.  The fan then builds two nearly-coincident spokes; the band between them has
            // near-zero width, so the quads on either side overlap and additive blending draws that overlap
            // as a bright line running from the centre to the rim.  Invisible on a flat fill, obvious the
            // moment the glow gradient is switched on.
            if (loop.Count > 3)
            {
                float meanSeg = 0f;
                for (int i = 1; i < loop.Count; i++) meanSeg += Vector3.Distance(loop[i - 1], loop[i]);
                meanSeg /= (loop.Count - 1);
                if (Vector3.Distance(loop[0], loop[loop.Count - 1]) < meanSeg * 0.5f)
                    loop.RemoveAt(loop.Count - 1);
            }
            int L = loop.Count;
            if (L < 3) return SurfaceBail($"loop collapsed to {L} points");

            // SELF-INTERSECTION SENTINEL.  An over-long tangent handle makes the curve double back on itself;
            // the loop then crosses, and every downstream stage inherits it — the fill's rings cross, additive
            // blending draws the overlap as a bright streak, and nothing in the fill can fix it because the
            // fill is faithfully following a bad outline.  A reversal between consecutive segment directions
            // catches exactly that, in one O(N) pass, and names the real cause instead of leaving it to be
            // chased through the renderer.
            // Runs ALWAYS, not just under Debug Log: this is the single most common authoring mistake with
            // the fill, it is O(N) and trivially cheap, and burying it in a log the user has (rightly) turned
            // off means the streak looks like a fill bug every time.  The result drives an inspector warning.
            {
                int cusps = 0; int worstAt = -1; float worstDot = 1f;
                for (int i = 0; i < L; i++)
                {
                    Vector3 d0 = loop[(i + 1) % L] - loop[i];
                    Vector3 d1 = loop[(i + 2) % L] - loop[(i + 1) % L];
                    if (d0.sqrMagnitude < 1e-12f || d1.sqrMagnitude < 1e-12f) continue;
                    float dot = Vector3.Dot(d0.normalized, d1.normalized);
                    if (dot < -0.5f) { cusps++; if (dot < worstDot) { worstDot = dot; worstAt = i; } }
                }
                OutlineCuspCount = cusps;                 // read by the inspector to show a visible warning
                OutlineCuspWorstIndex = worstAt;
                if (cusps > 0 && conformDebugLog && !EditorDragPreview)
                    Debug.LogWarning($"[VSConform] the OUTLINE doubles back on itself at {cusps} place(s) " +
                                     $"(sharpest reversal {worstDot:F2} near point {worstAt} of {L}). That is " +
                                     "almost always a tangent handle longer than its segment. The fill follows " +
                                     "the outline, so it will show a bright crossing streak until the handle " +
                                     "is shortened — the fill itself is not at fault.", this);
            }

            // Centre of the region, pulled onto the surface.  For a cap that wraps past the equator the raw
            // centroid sits near the model's core where it is meaningless, so it is pushed out along the mean
            // ring normal before snapping.
            Vector3 c = Vector3.zero;
            for (int i = 0; i < L; i++) c += loop[i];
            c /= L;
            float meanR = 0f;
            for (int i = 0; i < L; i++) meanR += Vector3.Distance(loop[i], c);
            meanR /= L;
            // The raw centroid is projected straight onto the surface.  An earlier version pushed it out along
            // the loop's ring normal first, to cope with a cap wrapping past the equator — but that sign comes
            // from the loop's winding, so when it points inward the centre lands on the WRONG side and the fan
            // sweeps the complement.  This loop's mean angular radius is well under a hemisphere, so the push
            // bought nothing and risked everything; Invert Region covers the wrap case explicitly instead.
            Vector3 bcen = mesh.bounds.center;
            Vector3 seedC = c;
            if (fillRegionInvert) seedC = bcen - (c - bcen);   // antipodal side => the other region

            if (!query.ClosestPoint(seedC, out Vector3 centreOnSurf, out Vector3 centreNrm))
                return SurfaceBail("region centre does not project onto the mesh");

            // POLE OF INACCESSIBILITY — the interior point FURTHEST from the outline.
            //
            // The centroid is a bad hub for anything concave: on a deep C it sits IN the notch, close to the
            // boundary, so spokes running to rim points on either side of the notch cross each other.  Where
            // two fan triangles overlap, additive blending doubles up and draws a bright seam — the straight
            // streaks across the fill.  Maximising clearance from the outline pushes the hub into the thick
            // part of the shape, which is where the fewest spokes cross.
            {
                float bestClear = Vector3.Distance(centreOnSurf, NearestOnLoop(loop, centreOnSurf));
                int stride = Mathf.Max(1, L / 48);          // ~48 directions is plenty; keeps this cheap
                for (int i = 0; i < L; i += stride)
                for (int uStep = 1; uStep <= 4; uStep++)
                {
                    float u = uStep * 0.18f;                // 0.18 .. 0.72 along centre -> rim
                    Vector3 cand = bcen + Vector3.Slerp(centreOnSurf - bcen, loop[i] - bcen, u);
                    if (!query.ClosestPoint(cand, out Vector3 cp, out Vector3 cn)) continue;
                    float clear = Vector3.Distance(cp, NearestOnLoop(loop, cp));
                    if (clear > bestClear) { bestClear = clear; centreOnSurf = cp; centreNrm = cn; }
                }
            }


            // ── rings ────────────────────────────────────────────────────────────────────────────────
            // RING resolution deliberately follows the user's Conform Detail even mid-drag — it is NOT
            // coarsened with the drape.  Ring count is what keeps the fan well formed: with too few rings
            // the Slerp'd points land far apart, closest-point snapping lets neighbours cross, and the
            // inverted triangles read as black islands in the fill.  The rim point count still drops with
            // the drape (the fan is rings x rim), so a drag is still markedly cheaper — just not at the
            // cost of the fan's validity.  (Two guessed coarsening factors and a vertex-offset "fix" that
            // inflated the patch all failed here before this was understood.)
            float step = Mathf.Max(1e-4f, (conformDetail > 0f ? Mathf.Clamp(conformDetail, 0.01f, 5f) : 0.1f));
            float maxR = 0f;
            for (int i = 0; i < L; i++) maxR = Mathf.Max(maxR, Vector3.Distance(loop[i], centreOnSurf));
            // Ring count follows Conform Detail — the user's own resolution control.  (An experiment tying
            // it to the rim's sampling density instead was reverted: it multiplied the geometry up to 7x,
            // one closest-point query per vertex, and measurably did not fix the streak it was aimed at.
            // That streak was a SELF-INTERSECTING loop from an over-long tangent handle, not tessellation.)
            int rings = Mathf.Clamp(Mathf.CeilToInt(maxR / step), 2, 96);


            _fillVerts2.Clear(); _fillConformPos.Clear(); _fillConformNrm.Clear(); _fillTris.Clear();

            // `alreadyLifted` matters: the loop comes from _polylineCache, which is the RENDERED line and so
            // already carries the surface lift.  Adding ConformLiftVector to those points again pushed the rim
            // one extra lift along the normal — on a curved target that also grows the silhouette, which is
            // why the fill spilled past its own outline.  Rim points are emitted verbatim; only points derived
            // from closest-point queries (centre and interior rings, which are ON the surface) get lifted.
            // Distance from the region centre to the outline — the normaliser for the interior gradient.
            float centreDist = Mathf.Max(1e-4f, Vector3.Distance(centreOnSurf, NearestOnLoop(loop, centreOnSurf)));

            // `radial` is the glow's band coordinate, and it is derived from DISTANCE TO THE OUTLINE rather
            // than from the ring index.  Ring index is a property of how the fan was built, not of the shape:
            // on a deep C the centroid sits near the notch, so ring number bears no relation to how far a
            // point actually is from the line — which produced a lopsided gradient with a hard crease running
            // out of the centre.  Distance-to-outline hugs the line everywhere, including inside a notch.
            int loopHalf = Mathf.Max(24, L / 8);        // window for the per-vertex nearest-loop search
            int Emit(Vector3 pm, Vector3 nm, bool alreadyLifted = false, int hintIdx = -1)
            {
                Vector3 pw = meshTf.localToWorldMatrix.MultiplyPoint3x4(pm);
                Vector3 nw = nm.sqrMagnitude > 1e-12f
                    ? meshTf.localToWorldMatrix.MultiplyVector(nm).normalized
                    : (pw - meshTf.position).normalized;
                Vector3 lp = transform.InverseTransformPoint(alreadyLifted ? pw : pw + ConformLiftVector(nw));
                int oi = _fillConformPos.Count;
                _fillConformPos.Add(lp);
                _fillConformNrm.Add(transform.InverseTransformDirection(nw));
                _fillVerts2.Add(new Vector2(lp.x, lp.y));
                float dLoop = Vector3.Distance(pm, NearestOnLoopNear(loop, pm, hintIdx, loopHalf));
                float radial = 1f - Mathf.Clamp01(dLoop / centreDist);   // 1 at rim, 0 deep inside
                _fillRadial.Add(radial);
                return oi;
            }

            int centreIdx = Emit(centreOnSurf, centreNrm);
            // ring[r][i], r = 1..rings, with r == rings landing exactly on the line
            var ringIdx = new int[rings + 1][];
            for (int r = 1; r <= rings; r++)
            {
                float u = (float)r / rings;
                ringIdx[r] = new int[L];
                for (int i = 0; i < L; i++)
                {
                    Vector3 pm;
                    Vector3 nm;
                    if (r == rings)
                    {
                        // The rim is the LINE ITSELF — emitted verbatim, no re-projection and no second lift,
                        // so the fill's edge and the outline are literally the same points.
                        pm = loop[i];
                        nm = query.ClosestPoint(pm, out _, out Vector3 rn) ? rn : centreNrm;
                        ringIdx[r][i] = Emit(pm, nm, true, i);
                        continue;
                    }

                    // ARC around the model's centre rather than lerping straight from the region centre to
                    // the rim.  A straight chord passes through the interior, and for an INVERTED region —
                    // whose centre is antipodal — it passes right through the core, where closest-point is
                    // meaningless and the rings collapse into noise.  Slerp keeps every intermediate point out
                    // near the surface, so the snap that follows only has to make a small correction.  It is
                    // also more accurate in the normal case: on a sphere this traces the great-circle arc.
                    Vector3 guess = bcen + Vector3.Slerp(centreOnSurf - bcen, loop[i] - bcen, u);
                    if (query.ClosestPoint(guess, out Vector3 cp, out Vector3 cn)) { pm = cp; nm = cn; }
                    else { pm = guess; nm = centreNrm; }
                    ringIdx[r][i] = Emit(pm, nm, false, i);
                }
            }

            // NOTE: a per-spoke "medial-axis clamp" was tried here to stop the fan's spokes crossing at a
            // concave notch, and REMOVED — it made things worse.  Freezing a spoke in isolation ignores the
            // quad it shares with its neighbour: when spoke i stops at ring 5 and spoke i+1 runs on to ring 1,
            // the quad between them shears from near-rim to deep interior, producing huge stretched triangles
            // and gaps.  Any fix here has to move a whole RING coherently (a true inset / offset curve of the
            // boundary), not individual spokes.

            // The OUTER HALO — extra rings past the rim carrying band 1..2 into the shader's outer
            // falloff — was removed along with its four inspector knobs.  It only ever existed on this fan,
            // and the fan stopped being the fill when the chart took over, so on the live path the halo
            // controls had nothing to act on: the chart emits band 0..1 and never reaches the outer band at
            // all.  Bloom is what carries the glow past the silhouette now, and it does it in the air rather
            // than smeared across the model.
            // Keep the (ring, angle) grid for area sampling (Cast Light).
            _fanRings = rings; _fanLoop = L;
            if (_fanIdx == null || _fanIdx.Length != (rings + 1) * L) _fanIdx = new int[(rings + 1) * L];
            for (int i = 0; i < L; i++) _fanIdx[i] = centreIdx;                       // ring 0 = centre
            for (int r = 1; r <= rings; r++)
                for (int i = 0; i < L; i++) _fanIdx[r * L + i] = ringIdx[r][i];

            // ── SMOOTH THE BAND COORDINATE ACROSS THE MEDIAL AXIS ────────────────────────────────────
            // Distance-to-outline is the right coordinate (it hugs the line everywhere, unlike ring index),
            // but EVERY distance field has a RIDGE on the medial axis — the points equidistant from two
            // different parts of the boundary.  The distance is continuous there; its GRADIENT is not, so
            // shading built on it shows a crease running through the middle of the shape.
            //
            // A few Laplacian passes over the (ring, angle) grid round that ridge off.  The rim and the centre
            // are PINNED, so the bright band stays exactly on the outline and the centre stays darkest —
            // only the interior gradient is relaxed.  Shading-only: no vertex moves.
            if (rings >= 2)
            {
                var band = new float[(rings + 1) * L];
                for (int pass = 0; pass < 4; pass++)
                {
                    for (int r = 0; r <= rings; r++)
                        for (int i = 0; i < L; i++) band[r * L + i] = _fillRadial[_fanIdx[r * L + i]];
                    for (int r = 1; r < rings; r++)          // pin ring 0 (centre) and ring `rings` (rim)
                        for (int i = 0; i < L; i++)
                        {
                            float avg = (band[(r - 1) * L + i] + band[(r + 1) * L + i]
                                       + band[r * L + ((i - 1 + L) % L)] + band[r * L + ((i + 1) % L)]) * 0.25f;
                            int vi = _fanIdx[r * L + i];
                            _fillRadial[vi] = Mathf.Lerp(_fillRadial[vi], avg, 0.5f);
                        }
                }
            }

            // innermost fan
            for (int i = 0; i < L; i++)
            {
                _fillTris.Add(centreIdx);
                _fillTris.Add(ringIdx[1][i]);
                _fillTris.Add(ringIdx[1][(i + 1) % L]);
            }
            // quad bands
            for (int r = 1; r < rings; r++)
            for (int i = 0; i < L; i++)
            {
                int a = ringIdx[r][i], b = ringIdx[r][(i + 1) % L];
                int cIdx = ringIdx[r + 1][i], d = ringIdx[r + 1][(i + 1) % L];
                _fillTris.Add(a); _fillTris.Add(cIdx); _fillTris.Add(d);
                _fillTris.Add(a); _fillTris.Add(d);    _fillTris.Add(b);
            }

            if (_fillTris.Count < 3) return SurfaceBail("fan produced no triangles");

            if (conformDebugLog && !EditorDragPreview)
            {
                // rimErr: distance between each emitted rim vertex and the LINE's own point.  Must be ~0 —
                // they are meant to be the same points.  bulge: how far the furthest INTERIOR vertex sits
                // from the centre compared with the rim along the same spoke; > 1 means the fan overshoots
                // its own boundary.  These separate "the rim is wrong" from "the interior is wrong", which
                // are different bugs in different places.
                float rimErr = 0f, bulge = 0f;
                for (int i = 0; i < L; i++)
                {
                    Vector3 want = transform.InverseTransformPoint(
                        meshTf.localToWorldMatrix.MultiplyPoint3x4(loop[i]));
                    rimErr = Mathf.Max(rimErr, Vector3.Distance(_fillConformPos[ringIdx[rings][i]], want));
                    float rimD = Vector3.Distance(_fillConformPos[ringIdx[rings][i]], _fillConformPos[centreIdx]);
                    if (rimD < 1e-6f) continue;
                    for (int r = 1; r < rings; r++)
                        bulge = Mathf.Max(bulge,
                            Vector3.Distance(_fillConformPos[ringIdx[r][i]], _fillConformPos[centreIdx]) / rimD);
                }
                // FOLDED TRIANGLES = the fan overlapping ITSELF.  A fan is star-shaped by construction; a
                // concave region is not, so spokes either side of a notch can cross.  Where they do, two
                // triangles cover the same surface and ADDITIVE blending draws that overlap as a bright
                // seam — which no shading change can remove, because the geometry really is drawn twice.
                // A triangle whose winding-normal opposes its own surface normal has folded over.
                // Two candidates remain, and they need different fixes — so measure both.
                //   radialJump : the biggest step in the glow's band value between NEIGHBOURING vertices.
                //                A crease in the SHADING shows up here (the band is meant to vary smoothly).
                //   spokeMin   : the smallest distance between neighbouring spokes on a ring.  Near zero
                //                means two spokes sit on top of each other, i.e. a GEOMETRY degeneracy.
                // Separated, each against a KNOWN baseline — the previous version summed them into one number
                // where both looked normal and neither meant anything:
                //   angJump  : band step BETWEEN NEIGHBOURS AROUND a ring.  Baseline ~0 — the band is a
                //              function of distance-to-outline, which barely changes along a ring.  Anything
                //              large is a genuine shading discontinuity, and its index says WHICH spoke.
                //   ringJump : band step from one ring to the next.  Baseline ~1/rings, so ~0.125 here.
                //   gapMax   : biggest POSITIONAL gap between neighbours around a ring, as a multiple of the
                //              median.  Baseline ~1.  A big value means the mesh stretches somewhere.
                float rimSeg = 0f;
                for (int i = 0; i < L; i++) rimSeg += Vector3.Distance(loop[i], loop[(i + 1) % L]);
                rimSeg /= L;
                float angJump = 0f, ringJump = 0f; int angAtRing = -1, angAtIdx = -1;
                float gapMax = 0f, gapMedian = 0f;
                if (_fanRings > 0 && _fanLoop > 1 && _fanIdx != null)
                {
                    var gaps = new List<float>(_fanRings * _fanLoop);
                    for (int r = 1; r <= _fanRings; r++)
                    for (int i = 0; i < _fanLoop; i++)
                    {
                        int v0 = _fanIdx[r * _fanLoop + i];
                        int v1 = _fanIdx[r * _fanLoop + ((i + 1) % _fanLoop)];
                        if (v0 >= _fillRadial.Count || v1 >= _fillRadial.Count) continue;
                        float aj = Mathf.Abs(_fillRadial[v0] - _fillRadial[v1]);
                        if (aj > angJump) { angJump = aj; angAtRing = r; angAtIdx = i; }
                        gaps.Add(Vector3.Distance(_fillConformPos[v0], _fillConformPos[v1]));
                        int vr = _fanIdx[(r - 1) * _fanLoop + i];
                        if (vr < _fillRadial.Count)
                            ringJump = Mathf.Max(ringJump, Mathf.Abs(_fillRadial[v0] - _fillRadial[vr]));
                    }
                    if (gaps.Count > 0)
                    {
                        gaps.Sort();
                        gapMedian = gaps[gaps.Count / 2];
                        gapMax    = gaps[gaps.Count - 1];
                    }
                }

                int folded = 0, checkedTris = 0;
                for (int t = 0; t + 2 < _fillTris.Count; t += 3)
                {
                    Vector3 fa = _fillConformPos[_fillTris[t]];
                    Vector3 fb = _fillConformPos[_fillTris[t + 1]];
                    Vector3 fc = _fillConformPos[_fillTris[t + 2]];
                    Vector3 fn = Vector3.Cross(fb - fa, fc - fa);
                    if (fn.sqrMagnitude < 1e-16f) continue;          // degenerate: no meaningful winding
                    Vector3 sn = _fillConformNrm[_fillTris[t]]
                               + _fillConformNrm[_fillTris[t + 1]]
                               + _fillConformNrm[_fillTris[t + 2]];
                    if (sn.sqrMagnitude < 1e-16f) continue;
                    checkedTris++;
                    if (Vector3.Dot(fn.normalized, sn.normalized) < 0f) folded++;
                }
                Debug.Log($"[VSConform] fill SurfaceFan BUILD=41 mesh='{mesh.name}' loopPts={L} rings={rings} " +
                          $"meanRadius={meanR:F3} maxRadius={maxR:F3} step={step:F3} rimSeg={rimSeg:F4} " +
                          $"rimErr={rimErr:F4} bulge={bulge:F3} invert={fillRegionInvert} " +
                          $"outVerts={_fillConformPos.Count} outTris={_fillTris.Count / 3} " +
                          $"| folded={folded}/{checkedTris} " +
                          $"({(checkedTris > 0 ? 100f * folded / checkedTris : 0f):F1}%) " +
                          $"angJump={angJump:F4}@ring{angAtRing}/i{angAtIdx} ringJump={ringJump:F4} " +
                          $"gapMax={gapMax:F4} gapMedian={gapMedian:F4} " +
                          $"ratio={(gapMedian > 1e-6f ? gapMax / gapMedian : 0f):F1}x", this);
            }
            return true;
        }

        /// <summary>Nearest point on the closed loop polyline (mesh-local), used to pull rim vertices onto
        /// the line so the fill's boundary coincides with the outline instead of stepping along mesh edges.</summary>
        /// <summary>
        /// Nearest point on the loop, searching only a WINDOW of segments around a known-good index.
        ///
        /// This is the fill's hot path and it was quadratic: Emit runs per vertex and called the full-loop
        /// NearestOnLoop, so a rebuild cost O(vertices x loopPoints) — about 2.9 MILLION segment projections
        /// at full detail (6,200 x 475).  No amount of coarsening fixes an O(N^2); this does.
        ///
        /// Safe because of how the fan is BUILT: every ring/halo vertex on spoke i is interpolated from rim
        /// point i, so the nearest loop point is near index i by construction.  The window is generous
        /// (an eighth of the loop each side) to absorb concave cases.  Worst case the value is a slight
        /// OVER-estimate of the distance, which only shades the glow band — it moves no geometry.
        /// </summary>
        private static Vector3 NearestOnLoopNear(List<Vector3> loop, Vector3 p, int hint, int half)
        {
            int n = loop.Count;
            if (hint < 0 || n < 3 || half * 2 + 1 >= n) return NearestOnLoop(loop, p);
            Vector3 best = loop[((hint % n) + n) % n]; float bestSq = float.MaxValue;
            for (int k = -half; k <= half; k++)
            {
                int i = (((hint + k) % n) + n) % n;
                Vector3 a = loop[i], b = loop[(i + 1) % n];
                Vector3 ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-12f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
                Vector3 cq = a + ab * t;
                float d = (cq - p).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = cq; }
            }
            return best;
        }

        private static Vector3 NearestOnLoop(List<Vector3> loop, Vector3 p)
        {
            Vector3 best = loop[0]; float bestSq = float.MaxValue;
            for (int i = 0; i < loop.Count; i++)
            {
                Vector3 a = loop[i], b = loop[(i + 1) % loop.Count];
                Vector3 ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-12f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
                Vector3 c = a + ab * t;
                float d = (c - p).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = c; }
            }
            return best;
        }

        /// <summary>Shortest edge path between two mesh vertices (Dijkstra by edge length), so the wall is a
        /// connected chain rather than a set of disconnected nearest-vertex hits.</summary>
        private static bool ShortestVertPath(List<int>[] adj, List<Vector3> verts, int from, int to, List<int> outPath)
        {
            outPath.Clear();
            if (from == to) { outPath.Add(from); return true; }

            var dist = new Dictionary<int, float> { [from] = 0f };
            var prev = new Dictionary<int, int>();
            var open = new List<int> { from };          // small frontier: samples are ~Detail apart
            const int k_MaxVisited = 4096;
            int visited = 0;

            while (open.Count > 0 && visited++ < k_MaxVisited)
            {
                int bi = 0;
                for (int i = 1; i < open.Count; i++)
                    if (dist[open[i]] < dist[open[bi]]) bi = i;
                int cur = open[bi];
                open.RemoveAt(bi);

                if (cur == to)
                {
                    var rev = new List<int>();
                    int c = to;
                    rev.Add(c);
                    while (prev.TryGetValue(c, out int p)) { c = p; rev.Add(c); }
                    for (int i = rev.Count - 1; i >= 0; i--) outPath.Add(rev[i]);
                    return true;
                }

                var nbrs = adj[cur];
                if (nbrs == null) continue;
                float dc = dist[cur];
                for (int i = 0; i < nbrs.Count; i++)
                {
                    int nb = nbrs[i];
                    float nd = dc + Vector3.Distance(verts[cur], verts[nb]);
                    if (dist.TryGetValue(nb, out float old) && old <= nd) continue;
                    dist[nb] = nd; prev[nb] = cur;
                    if (!open.Contains(nb)) open.Add(nb);
                }
            }
            return false;
        }
    }
}
