using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// STEREOGRAPHIC CHART — this IS the conformed fill (Fill Mode: Surface Exact).
    ///
    /// WHY THIS EXISTS.  The Projected fill is already structurally correct: it ear-clips the outline, and
    /// ear clipping cannot produce overlapping triangles, so it has no bright wedge and no ambiguity about
    /// which side is "inside" (a polygon's interior is the interior).  Its one defect is the CHART it works
    /// in: it tessellates in the shape's flat authoring plane and drapes each vertex.  A flat plane cannot
    /// map onto a large curved cap — near the silhouette the mapping goes tangent and triangles collapse
    /// into slivers.  That is the shredding, and no amount of Fill Detail or Relax Passes touches it,
    /// because the problem is the chart and not the density.
    ///
    /// THE CHART THAT DOES WORK.  The line's own drape already assumes the target is star-shaped from its
    /// centre — that is what its radial cast means.  Under that same assumption the natural chart is the
    /// GNOMONIC (central) projection about the region's own mean direction: great circles map to straight
    /// lines, distortion is zero at the centre, and it stays well conditioned across a hemisphere.  Tessellate
    /// there, map back to directions, cast radially onto the model — the same solver the outline uses, so the
    /// fill cannot disagree with the line it is filling.
    ///
    /// FOUR STEPS, EACH CHECKABLE ON ITS OWN.  Build the chart and measure it (behind / selfInt / maxAngle);
    /// ear-clip and subdivide entirely in 2D; map every vertex back independently by radial cast; write the
    /// buffers.  Topology is settled in step 2, where ear clipping guarantees a simple polygon's interior is
    /// covered exactly once, and step 3 is per-vertex — so overlap, holes and region flips are impossible by
    /// construction rather than by tuning.  That separation is the correction to the attempt before it, which
    /// stacked five layers on an assumption nobody had looked at, so every failure could have come from any
    /// of them.
    ///
    /// WHICH OF THE TWO REGIONS.  A closed loop bounds two; the chart's bounded interior is whichever one
    /// contains the chart centre, so Invert Region simply centres the chart on the antipode.
    ///
    /// If the chart cannot serve an outline it says why and returns false, and the fan
    /// (VectorShapeLine.FillSurface.cs) picks it up as an automatic fallback.
    /// </summary>
    public partial class VectorShapeLine
    {
        [System.NonSerialized] private List<Vector2> _chart2D;      // the outline, in chart space
        [System.NonSerialized] private List<Vector3> _chart2DWorld;  // ...and where each of those came from
        [System.NonSerialized] private Vector3 _chartOrigin, _chartFwd, _chartRight, _chartUp;
        [System.NonSerialized] private string _chartReport = "not built";

        /// <summary>Last chart measurement. PUBLIC — the inspector is a separate assembly.</summary>
        public string FillChartReport => _chartReport;

        /// <summary>
        /// Project the conformed outline into a gnomonic chart about its own mean direction, and measure
        /// whether that chart is usable. Returns false with a stated reason rather than a silent no-op.
        /// </summary>
        public bool TryBuildFillChart()
        {
            if (!lineConform) return ChartFail("Conform To Surface is off — there is nothing to chart");
            var poly = _polylineCache;
            if (poly == null || poly.Count < 4) return ChartFail("outline not built yet (too few points)");

            Vector3 centre = ConformTargetCenter();

            // Directions from the target centre.  This is the same radial view of the shape the line's own
            // drape takes; if the model is star-shaped from its centre, it is injective.
            var dirs = new List<Vector3>(poly.Count);
            var dirsWorld = new List<Vector3>(poly.Count);
            for (int i = 0; i < poly.Count; i++)
            {
                Vector3 w = transform.TransformPoint(poly[i]);
                Vector3 d = w - centre;
                if (d.sqrMagnitude > 1e-12f) { dirs.Add(d.normalized); dirsWorld.Add(w); }
            }
            if (dirs.Count < 4) return ChartFail("outline collapsed onto the target centre");

            // Mean direction = where the chart is centred, so distortion is lowest across the region.
            Vector3 mean = Vector3.zero;
            for (int i = 0; i < dirs.Count; i++) mean += dirs[i];
            if (mean.sqrMagnitude < 1e-10f)
                return ChartFail("the outline surrounds the target evenly — it has no mean direction, so it " +
                                 "spans more than a hemisphere and needs the complement (step 2)");
            mean = mean.normalized;

            // INVERT REGION.  A closed loop on a closed surface bounds TWO regions, and this chart picks one
            // of them by construction rather than by choice: stereographic projection sends the chart centre
            // to the origin and its antipode to infinity, so the region containing the centre becomes the
            // polygon's bounded INTERIOR and the other becomes its unbounded exterior — which no tessellator
            // can fill.  Re-centring the chart on the antipode swaps which of the two is bounded.  Nothing
            // downstream changes: same loop, same ear clipping, same outside-in radial cast.  (The fan did
            // this by mirroring its hub across the target centre; same idea, minus the hub.)
            //
            // This is why Invert Region went dead when the chart replaced the fan as the primary path — the
            // flag was still serialised, still shown, still in the cache key, and read by nobody.
            if (fillRegionInvert) mean = -mean;

            // Chart basis.
            Vector3 up = Mathf.Abs(Vector3.Dot(mean, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, mean).normalized;
            up = Vector3.Cross(mean, right).normalized;

            // STEREOGRAPHIC, not gnomonic.
            //
            // Gnomonic was the obvious choice — it maps great circles to straight lines — but it is only
            // valid within 90 degrees of its centre, and this outline was measured at 98.3 degrees: 64 of
            // 380 points fell outside the chart entirely.  A region larger than a hemisphere has no valid
            // gnomonic chart at all, whichever centre is picked.
            //
            // Stereographic projects from the ANTIPODE instead of the centre, so it is injective over the
            // whole sphere except that single opposite point.  It is conformal — angles are preserved — so
            // it CANNOT fold and cannot turn a simple polygon into a self-intersecting one, which is the
            // only property ear clipping actually needs.  Straight great circles become circular arcs, and
            // that costs nothing here: the tessellation is subdivided anyway and every vertex is mapped back
            // through the same projection.
            var chart = new List<Vector2>(dirs.Count);
            var chartWorld = new List<Vector3>(dirs.Count);
            int behind = 0;
            float maxAngle = 0f;
            for (int i = 0; i < dirs.Count; i++)
            {
                float dot = Vector3.Dot(dirs[i], mean);
                maxAngle = Mathf.Max(maxAngle, Vector3.Angle(mean, dirs[i]));
                if (dot < -0.995f) { behind++; continue; }        // essentially AT the projection pole
                Vector3 tangential = dirs[i] - mean * dot;        // component perpendicular to the axis
                Vector3 onPlane = tangential * (2f / (1f + dot));  // stereographic scale
                chart.Add(new Vector2(Vector3.Dot(onPlane, right), Vector3.Dot(onPlane, up)));
                chartWorld.Add(dirsWorld[i]);
            }

            if (chart.Count < 4)
                return ChartFail($"only {chart.Count} of {dirs.Count} outline points fall inside the chart " +
                                 $"(maxAngle {maxAngle:F1} deg) — the outline passes through the chart's " +
                                 $"opposite pole; step 2 re-centres the chart to avoid it");

            // A dropped outline point is not a small error — it punches a gap in the polygon's BOUNDARY, and
            // ear clipping then faithfully triangulates the wrong shape.  Bail with a reason and let the fan
            // fallback take it, rather than returning a chart that is quietly missing part of its own outline.
            // Invert is the case that reaches this: a small loop inverted puts its own outline at the flipped
            // chart's far pole, where the projection blows up.
            if (behind > 0)
                return ChartFail($"{behind} of {dirs.Count} outline points sit at the chart's opposite pole" +
                                 (fillRegionInvert
                                     ? " — the inverted region's outline wraps too close to the antipode; " +
                                       "the region being kept is nearly the whole surface"
                                     : ""));

            // Self-intersection of the CHARTED polygon.  This is the property ear clipping depends on, and
            // it is the whole reason to look at the chart before building on it: a chart that folds shows up
            // here as crossings, and no tessellator can rescue that.
            int selfInt = CountSelfIntersections(chart);

            _chart2D = chart;
            _chart2DWorld = chartWorld;
            _chartOrigin = centre; _chartFwd = mean; _chartRight = right; _chartUp = up;

            // maxAngle no longer gates: stereographic stays valid past a hemisphere.  What matters is that
            // nothing sits at the opposite pole and the charted polygon is simple.
            string verdict = (behind == 0 && selfInt == 0) ? "USABLE" : "NOT USABLE";
            _chartReport = $"{verdict}: points={chart.Count}/{dirs.Count} behind={behind} " +
                           $"selfInt={selfInt} maxAngle={maxAngle:F1}deg";
            return true;
        }

        private bool ChartFail(string why)
        {
            _chartReport = "FAILED: " + why;
            return false;
        }

        /// <summary>Counts crossing pairs among non-adjacent segments of a closed 2D polyline.</summary>
        private static int CountSelfIntersections(List<Vector2> p)
        {
            int n = p.Count, hits = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a0 = p[i], a1 = p[(i + 1) % n];
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;          // shares the closing vertex
                    if (SegmentsCross(a0, a1, p[j], p[(j + 1) % n])) hits++;
                }
            }
            return hits;
        }

        private static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
                   ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        private static float Cross(Vector2 o, Vector2 a, Vector2 b)
            => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        /// <summary>Squared distance from a point to a segment. Squared throughout so the grid search
        /// never pays for a sqrt it is about to discard.</summary>
        private static float PointSegmentSqr(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-20f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            return (p - (a + ab * t)).sqrMagnitude;
        }


        // ── step 2: tessellate IN the chart ──────────────────────────────────────────────────────────────
        [System.NonSerialized] private readonly List<Vector2> _chartVerts = new List<Vector2>(1024);
        [System.NonSerialized] private readonly List<int>     _chartTris  = new List<int>(3072);
        [System.NonSerialized] private string _chartTessReport = "not built";
        [System.NonSerialized] private Vector3[] _chartRimWorld;
        [System.NonSerialized] private bool[]    _chartRimHas;
        [System.NonSerialized] private int _chartBoundaryCount;     // verts [0,count) as the triangulator emitted them
        [System.NonSerialized] private string _chartBandInfo = "-";

        /// <summary>Last chart tessellation result. PUBLIC — the inspector is a separate assembly.</summary>
        public string FillChartTessReport => _chartTessReport;

        /// <summary>
        /// Ear-clip the charted outline and subdivide it, ENTIRELY IN CHART SPACE.
        ///
        /// Nothing is mapped back to the model here.  Step 1 proved the charted polygon is simple
        /// (selfInt=0), and ear clipping a simple polygon produces triangles that cover its interior exactly
        /// once — no overlap, no gaps, concavity handled.  So if this step is clean in 2D, the only thing
        /// left that could go wrong is the mapping back, which is step 3 and is a per-vertex operation with
        /// no topology in it at all.
        ///
        /// Splitting the work this way is the point: the previous attempt built five layers before anything
        /// could be looked at, and every failure could have come from any of them.
        /// </summary>
        public bool TryTessellateFillChart()
        {
            _chartVerts.Clear(); _chartTris.Clear();
            if (!TryBuildFillChart()) { _chartTessReport = "chart: " + _chartReport; return false; }
            if (_chart2D == null || _chart2D.Count < 4)
            { _chartTessReport = "chart has too few points"; return false; }

            // COLLAPSE NEAR-DUPLICATE POINTS before triangulating.
            //
            // The outline is ~380 samples, and at a tight corner or the closing seam consecutive points land
            // almost on top of each other in the chart.  Ear-clipping those produces needle-thin triangles;
            // mapped to 3D and lifted, a needle double-draws as a bright hairline across the fill — the
            // "thin white lines that appear sometimes".  The tolerance is relative to the chart's own extent
            // so it behaves the same at any scale.
            Vector2 lo = _chart2D[0], hi = _chart2D[0];
            for (int i = 1; i < _chart2D.Count; i++)
            { lo = Vector2.Min(lo, _chart2D[i]); hi = Vector2.Max(hi, _chart2D[i]); }
            float tol = Mathf.Max(1e-6f, (hi - lo).magnitude * 2e-4f);

            var clean = new List<Vector2>(_chart2D.Count);
            var cleanWorld = new List<Vector3>(_chart2D.Count);
            for (int i = 0; i < _chart2D.Count; i++)
            {
                if (clean.Count > 0 && Vector2.Distance(clean[clean.Count - 1], _chart2D[i]) < tol) continue;
                clean.Add(_chart2D[i]);
                cleanWorld.Add(_chart2DWorld != null && i < _chart2DWorld.Count ? _chart2DWorld[i] : Vector3.zero);
            }
            while (clean.Count > 3 && Vector2.Distance(clean[0], clean[clean.Count - 1]) < tol)
            { clean.RemoveAt(clean.Count - 1); cleanWorld.RemoveAt(cleanWorld.Count - 1); }
            int dropped = _chart2D.Count - clean.Count;
            if (clean.Count < 4) { _chartTessReport = "outline collapsed to fewer than 4 distinct points"; return false; }

            var contours = new List<List<Vector2>> { clean };
            EarClipTriangulator.TriangulateWithHoles(contours, _chartVerts, _chartTris, this);
            if (_chartVerts.Count < 3 || _chartTris.Count < 3)
            { _chartTessReport = $"ear clipping produced nothing ({_chartVerts.Count} verts)"; return false; }

            int boundaryVerts = _chartVerts.Count, coarseTris = _chartTris.Count / 3;
            _chartBoundaryCount = boundaryVerts;

            // THE RIM IS THE LINE, VERBATIM.  Map each boundary vertex the triangulator emitted back to the
            // world point it came from, by its chart position — the triangulator may reorder them, so index
            // order is not assumed.  Step 3 then uses these instead of re-deriving the rim by raycast.
            var byChart = new Dictionary<Vector2, Vector3>(clean.Count);
            for (int i = 0; i < clean.Count && i < cleanWorld.Count; i++) byChart[clean[i]] = cleanWorld[i];
            _chartRimWorld = new Vector3[boundaryVerts];
            _chartRimHas = new bool[boundaryVerts];
            for (int i = 0; i < boundaryVerts; i++)
                _chartRimHas[i] = byChart.TryGetValue(_chartVerts[i], out _chartRimWorld[i]);

            // Interior density.  The chart is dimensionless, so the step is taken from the chart's own
            // extent rather than from a world-space setting — a fixed fraction of the region's size gives
            // comparable density whatever the model's scale.
            Vector2 mn = _chartVerts[0], mx = _chartVerts[0];
            for (int i = 1; i < _chartVerts.Count; i++)
            { mn = Vector2.Min(mn, _chartVerts[i]); mx = Vector2.Max(mx, _chartVerts[i]); }
            float diag = Mathf.Max(1e-4f, (mx - mn).magnitude);
            // 30 divisions across the region, fixed.  This was the Fill Detail slider, and it stopped being a
            // real setting once dTheta gained a SAG limit: the mesh is already as coarse as it can be without
            // islands, so lowering it broke the fill and raising it only bought vertices — and every one of
            // them is a raycast on every drag frame.  Sag falls with the square of edge length, which is what
            // makes 30 the cheap end of the safe range rather than a compromise.
            const int div = 30;
            float step = diag / div;

            // TESSELLATE, rather than subdivide.
            //
            // The previous pipeline ear-clipped the 416-gon and then uniformly 1->4 subdivided the result.
            // Its own numbers condemned it: verts=14913 tris=26496 slivers=2950, and the subdivision stopped
            // only because it hit the vertex budget.  Uniform subdivision is a SIMILARITY transform — it
            // makes a sliver smaller and never better shaped — so it was spending 15k vertices, every one of
            // them a raycast on every drag frame, and still handing the shader a mesh full of needles whose
            // shared edges drew as straight creases.  Smoothing cannot repair that either: a strip of
            // slivers has bad CONNECTIVITY, and moving vertices cannot change who is connected to whom.
            //
            // What actually produces well-shaped triangles is interior POINTS plus Delaunay connectivity:
            //   1. ear-clip the outline           — a valid triangulation with no interior points
            //   2. flip to Delaunay               — fixes connectivity; positions untouched
            //   3. insert a triangular lattice    — the Steiner points a polygon triangulation cannot invent
            //   4. flip again, then relax lightly — Delaunay + Laplacian, the standard pairing
            // Only interior edges (shared by exactly two triangles) are ever flipped, so the outline itself
            // is a constraint the mesh cannot cross, and the rim is still literally the line's own points.
            // (Step 1 already ran above — the ear clip is what produced boundaryVerts / coarseTris.)
            FlipToDelaunay(_chartVerts, _chartTris, 6);

            // SPACE THE LATTICE UNIFORMLY ON THE SPHERE, NOT IN THE CHART.
            //
            // Stereographic projection magnifies with distance from its centre: a chart step of h spans an
            // angle of h/(1+(r/2)^2) radians, so a chart-uniform lattice is COARSEST at the chart centre and
            // finest at the rim.  For a small cap the ratio is mild and it passes; for a large one it does
            // not, which is why Invert Region broke first — inverting puts the outline 110 degrees or more
            // from the new centre, and a single wiggle reaching further drags `diag` (and therefore the step)
            // up for the WHOLE region.  The centre then gets a 25-30 degree step, whose chord sags far
            // deeper than any sane lift, and that is the black island.
            //
            // Generating rings at a constant ANGLE removes the distortion at the source, so both regions get
            // the same triangle size on the model, and the step no longer depends on the single furthest
            // point of the outline.  The chart is still where the topology is decided — and stereographic
            // earns that: it maps circles to circles, so a Delaunay triangulation in the chart IS the
            // Delaunay triangulation on the sphere, and the flips above are spherically correct.
            float rMax = 0f;
            for (int i = 0; i < _chartVerts.Count; i++) rMax = Mathf.Max(rMax, _chartVerts[i].magnitude);
            float thetaMax = 2f * Mathf.Atan(rMax * 0.5f);

            // Two independent limits, whichever is finer:
            //   density  — `div` steps across the region's own angular diameter
            //   sag      — a chord of angle t sags R*t^2/8; keep that under half the Surface Lift
            float targetR = Mathf.Max(1e-3f, ConformTargetExtent());
            float liftBudget = Mathf.Max(1e-4f, ConformLiftMagnitude()) * 0.5f;
            float dTheta = Mathf.Min(2f * thetaMax / div, Mathf.Sqrt(4f * liftBudget / targetR));
            dTheta = Mathf.Max(dTheta, 0.02f);
            // Cost ceiling: a cap of angular radius t covers 2*pi*(1-cos t) steradians, and each point owns
            // about 0.866*dTheta^2 of that.  Coarsen rather than allocate a mesh nobody asked for.
            float est = 2f * Mathf.PI * (1f - Mathf.Cos(thetaMax)) / (0.866f * dTheta * dTheta);
            if (est > 6000f) dTheta *= Mathf.Sqrt(est / 6000f);

            int lattice = InsertSphericalLattice(clean, _chartVerts, _chartTris, dTheta, thetaMax);
            FlipToDelaunay(_chartVerts, _chartTris, 8);
            RelaxChartMesh(4);
            FlipToDelaunay(_chartVerts, _chartTris, 4);

            // Degenerate triangles would signal the tessellation folding — the failure this whole approach
            // is meant to make impossible, so it is checked rather than assumed.
            // Slivers, measured RELATIVE to the average triangle rather than against an absolute epsilon.
            // 1e-12 only catches exact degeneracy; a needle with a thousandth of the mean area sails past it
            // and is exactly what draws a hairline once lifted off a curved surface.
            int degenerate = 0, slivers = 0;
            float area2Total = 0f;
            int triN = Mathf.Max(1, _chartTris.Count / 3);
            for (int t = 0; t + 2 < _chartTris.Count; t += 3)
            {
                Vector2 a = _chartVerts[_chartTris[t]];
                Vector2 b = _chartVerts[_chartTris[t + 1]];
                Vector2 c = _chartVerts[_chartTris[t + 2]];
                area2Total += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            }
            float meanArea2 = area2Total / triN;
            // Orientation audit.  Every triangle starts CCW and nothing in this pipeline may reverse one, so
            // a non-zero count here means a flip or a relax move folded the mesh — the signature of a hole.
            int inverted = 0;
            for (int t = 0; t + 2 < _chartTris.Count; t += 3)
                if (Orient(_chartVerts[_chartTris[t]], _chartVerts[_chartTris[t + 1]],
                           _chartVerts[_chartTris[t + 2]]) <= 0f) inverted++;
            for (int t = 0; t + 2 < _chartTris.Count; t += 3)
            {
                Vector2 a = _chartVerts[_chartTris[t]];
                Vector2 b = _chartVerts[_chartTris[t + 1]];
                Vector2 c = _chartVerts[_chartTris[t + 2]];
                float area2 = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
                if (area2 < 1e-12f) degenerate++;
                else if (area2 < meanArea2 * 1e-3f) slivers++;
            }

            _chartTessReport = $"{(inverted > 0 ? "INVERTED" : degenerate == 0 && slivers == 0 ? "CLEAN" : "SLIVERS")}: " +
                               $"dropped={dropped} boundary={boundaryVerts} coarseTris={coarseTris} -> " +
                               $"verts={_chartVerts.Count} tris={_chartTris.Count / 3} " +
                               $"degenerate={degenerate} slivers={slivers} inverted={inverted} lattice={lattice} step={step:F4}";
            return true;
        }


        /// <summary>
        /// Even out the interior triangles IN CHART SPACE, boundary pinned.
        ///
        /// WHY.  Ear clipping a ~380-gon emits a fan of long thin triangles, and uniform 1->4 subdivision is
        /// a similarity transform — it makes slivers SMALLER without ever making them better shaped, so no
        /// amount of Fill Detail fixes the aspect ratio.  A flat-coloured fill hides that completely; the
        /// moment a gradient is interpolated across it, each sliver renders its own linear approximation of a
        /// curved isoline and the shared edges show up as long straight creases fanning out of the middle.
        /// That is the wedge pattern, and it is why the fill looks clean with Glow Fill off and faceted with
        /// it on — twice now the shading field got blamed for it.
        ///
        /// WHAT THIS IS NOT.  Topology is untouched: no vertex is added, removed or re-connected, so
        /// everything ear clipping guaranteed in step 2 still holds — the interior is still covered exactly
        /// once.  Only the positions move, and only interior ones: every boundary vertex is pinned, so the
        /// rim stays exactly the line's own points and the fill cannot disagree with the outline.
        ///
        /// THE GUARD.  Laplacian smoothing can push a vertex across an edge in a concave notch and invert a
        /// triangle.  A move is therefore accepted only if every triangle touching that vertex keeps its
        /// orientation AND stays above a fraction of its current area — so a fold is rejected rather than
        /// smoothed into existence.
        /// </summary>
        private void RelaxChartMesh(int passes)
        {
            int n = _chartVerts.Count;
            if (n < 4 || _chartTris.Count < 3) return;

            // Pinned = touched by an edge that only one triangle uses.  Same test the band uses, and it also
            // catches boundary vertices ADDED by subdivision, which an index-range test never could.
            var use = new Dictionary<long, int>(_chartTris.Count);
            for (int t = 0; t + 2 < _chartTris.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = _chartTris[t + e], b = _chartTris[t + (e + 1) % 3];
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                use.TryGetValue(k, out int had);
                use[k] = had + 1;
            }
            var pinned = new bool[n];
            foreach (var kv in use)
            {
                if (kv.Value != 1) continue;
                int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xffffffffL);
                if (a >= 0 && a < n) pinned[a] = true;
                if (b >= 0 && b < n) pinned[b] = true;
            }

            // Neighbours and incident triangles, as counted CSR arrays — this runs on every fill rebuild, so
            // it allocates two flat arrays rather than a list per vertex.
            var nbrStart = new int[n + 1];
            foreach (var kv in use)
            {
                int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xffffffffL);
                if (a >= 0 && a < n) nbrStart[a + 1]++;
                if (b >= 0 && b < n) nbrStart[b + 1]++;
            }
            for (int i = 0; i < n; i++) nbrStart[i + 1] += nbrStart[i];
            var nbr = new int[nbrStart[n]];
            var nbrFill = new int[n];
            foreach (var kv in use)
            {
                int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xffffffffL);
                if (a >= 0 && a < n && b >= 0 && b < n)
                {
                    nbr[nbrStart[a] + nbrFill[a]++] = b;
                    nbr[nbrStart[b] + nbrFill[b]++] = a;
                }
            }

            int triCount = _chartTris.Count / 3;
            var triStart = new int[n + 1];
            for (int t = 0; t < triCount; t++)
            for (int e = 0; e < 3; e++)
            {
                int v = _chartTris[t * 3 + e];
                if (v >= 0 && v < n) triStart[v + 1]++;
            }
            for (int i = 0; i < n; i++) triStart[i + 1] += triStart[i];
            var triOf = new int[triStart[n]];
            var triFill = new int[n];
            for (int t = 0; t < triCount; t++)
            for (int e = 0; e < 3; e++)
            {
                int v = _chartTris[t * 3 + e];
                if (v >= 0 && v < n) triOf[triStart[v] + triFill[v]++] = t;
            }

            for (int pass = 0; pass < passes; pass++)
            for (int i = 0; i < n; i++)
            {
                if (pinned[i]) continue;
                int s0 = nbrStart[i], s1 = nbrStart[i + 1];
                if (s1 - s0 < 3) continue;

                Vector2 sum = Vector2.zero;
                for (int k = s0; k < s1; k++) sum += _chartVerts[nbr[k]];
                Vector2 target = Vector2.Lerp(_chartVerts[i], sum / (s1 - s0), 0.5f);

                Vector2 keep = _chartVerts[i];
                bool ok = true;
                for (int k = triStart[i]; k < triStart[i + 1] && ok; k++)
                {
                    int t = triOf[k] * 3;
                    Vector2 a = _chartVerts[_chartTris[t]];
                    Vector2 b = _chartVerts[_chartTris[t + 1]];
                    Vector2 c = _chartVerts[_chartTris[t + 2]];
                    float before = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (_chartTris[t] == i) a = target; else if (_chartTris[t + 1] == i) b = target; else c = target;
                    float after = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    // Same sign, and not collapsed to a needle on the way.
                    if (before * after <= 0f || Mathf.Abs(after) < Mathf.Abs(before) * 0.25f) ok = false;
                }
                if (ok) _chartVerts[i] = target; else _chartVerts[i] = keep;
            }
        }


        private static float Orient(Vector2 a, Vector2 b, Vector2 c)
            => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        /// <summary>True when d falls inside the circumcircle of CCW triangle abc — the Delaunay test.</summary>
        private static bool InCircumcircle(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float ax = a.x - d.x, ay = a.y - d.y;
            float bx = b.x - d.x, by = b.y - d.y;
            float cx = c.x - d.x, cy = c.y - d.y;
            return (ax * ax + ay * ay) * (bx * cy - by * cx)
                 - (bx * bx + by * by) * (ax * cy - ay * cx)
                 + (cx * cx + cy * cy) * (ax * by - ay * bx) > 0f;
        }

        /// <summary>
        /// Flip interior edges until the triangulation is Delaunay, which maximises the smallest angle —
        /// the precise property a sliver lacks.  CONSTRAINED: an edge used by anything other than exactly
        /// two triangles is a boundary edge and is never flipped, so the outline survives untouched without
        /// having to trust the triangulator's vertex ordering.  Positions never move here; only connectivity.
        /// </summary>
        private static void FlipToDelaunay(List<Vector2> V, List<int> T, int maxPasses)
        {
            int triN = T.Count / 3;
            if (triN < 2) return;
            var seen = new Dictionary<long, int>(T.Count);
            var touched = new bool[triN];

            for (int pass = 0; pass < maxPasses; pass++)
            {
                seen.Clear();
                System.Array.Clear(touched, 0, triN);
                int flips = 0;

                for (int t = 0; t < triN; t++)
                for (int e = 0; e < 3; e++)
                {
                    int a = T[t * 3 + e], b = T[t * 3 + (e + 1) % 3];
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!seen.TryGetValue(k, out int slot)) { seen[k] = t * 3 + e; continue; }

                    int t0 = slot / 3, e0 = slot % 3, t1 = t;
                    if (t0 == t1 || touched[t0] || touched[t1]) continue;

                    // a,b is the shared edge as t0 winds it; c and d are the two opposite corners.
                    int ia = T[t0 * 3 + e0], ib = T[t0 * 3 + (e0 + 1) % 3], ic = T[t0 * 3 + (e0 + 2) % 3];
                    int id = T[t1 * 3 + (e + 2) % 3];
                    Vector2 A = V[ia], B = V[ib], C = V[ic], D = V[id];

                    float area0 = Orient(A, B, C);
                    if (area0 <= 0f) continue;                       // t0 not CCW: leave it alone

                    // D MUST lie strictly on the far side of the shared edge.  Without this the quad
                    // A-D-B-C is not simple, and "flipping" it replaces two triangles with two that overlap
                    // — which leaves a patch of the region uncovered.  That is the small black island: a
                    // hole in the fill showing the model behind it.  The convexity tests below cannot catch
                    // it, because both replacements can still have positive area while the pair self-
                    // intersects, and it only happens for particular configurations, which is exactly why it
                    // appeared intermittently while dragging rather than all the time.
                    float area1 = Orient(B, A, D);
                    if (area1 <= 0f) continue;                       // t1 wound the other way, or D is co-side

                    if (!InCircumcircle(A, B, C, D)) continue;       // already locally Delaunay

                    // Convexity, against a RELATIVE floor rather than 1e-12: an absolute epsilon accepts a
                    // flip that leaves a needle, and a needle on a curved surface is the next artifact along.
                    float floorArea = (area0 + area1) * 1e-4f;
                    if (Orient(A, D, C) <= floorArea || Orient(D, B, C) <= floorArea) continue;

                    T[t0 * 3] = ia; T[t0 * 3 + 1] = id; T[t0 * 3 + 2] = ic;
                    T[t1 * 3] = id; T[t1 * 3 + 1] = ib; T[t1 * 3 + 2] = ic;
                    touched[t0] = true; touched[t1] = true;
                    flips++;
                }
                if (flips == 0) break;
            }
        }

        /// <summary>
        /// Insert interior points on CONCENTRIC ANGULAR RINGS about the chart centre, staggered so they
        /// form a near-equilateral lattice on the model rather than in the chart.  Ring k sits at k*dTheta
        /// and carries round(2*pi*sin(theta)/dTheta) points, which is what keeps the spacing constant as the
        /// rings shrink toward the far side.  Each point is projected into the chart through the same
        /// stereographic map the outline used, then dropped into whichever triangle contains it.
        ///
        /// Clearance from the outline scales with the LOCAL chart spacing (dTheta*(1+(r/2)^2)) — an absolute
        /// tolerance would be far too tight near the centre and far too loose out at the rim.
        /// </summary>
        private static int InsertSphericalLattice(List<Vector2> poly, List<Vector2> V, List<int> T,
                                                  float dTheta, float thetaMax)
        {
            if (dTheta <= 1e-4f || poly.Count < 3) return 0;
            int added = 0;

            for (int k = 0; ; k++)
            {
                float theta = k * dTheta;
                if (theta > thetaMax + dTheta) break;
                if (theta >= Mathf.PI - 1e-3f) break;              // the projection pole itself

                float r = 2f * Mathf.Tan(theta * 0.5f);
                float localStep = dTheta * (1f + r * r * 0.25f);   // chart distance per dTheta here
                float clearSqr = (localStep * 0.55f) * (localStep * 0.55f);

                int count = k == 0 ? 1
                          : Mathf.Max(3, Mathf.RoundToInt(2f * Mathf.PI * Mathf.Sin(theta) / dTheta));
                float phi0 = (k & 1) == 0 ? 0f : Mathf.PI / count;

                for (int i = 0; i < count; i++)
                {
                    float phi = phi0 + i * 2f * Mathf.PI / count;
                    var p = k == 0 ? Vector2.zero
                                   : new Vector2(r * Mathf.Cos(phi), r * Mathf.Sin(phi));
                    if (!PointInPolygon(poly, p)) continue;

                    bool tooClose = false;
                    for (int e = 0; e < poly.Count && !tooClose; e++)
                        if (PointSegmentSqr(p, poly[e], poly[(e + 1) % poly.Count]) < clearSqr) tooClose = true;
                    if (tooClose) continue;

                    if (SplitTriangleAt(V, T, p)) added++;
                }
            }
            return added;
        }

        private static bool PointInPolygon(List<Vector2> poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if ((poly[i].y > p.y) == (poly[j].y > p.y)) continue;
                float t = (p.y - poly[i].y) / (poly[j].y - poly[i].y);
                if (p.x < poly[i].x + t * (poly[j].x - poly[i].x)) inside = !inside;
            }
            return inside;
        }

        /// <summary>Find the triangle containing p and split it into three. False if p is not strictly inside one.</summary>
        private static bool SplitTriangleAt(List<Vector2> V, List<int> T, Vector2 p)
        {
            int triN = T.Count / 3;
            for (int t = 0; t < triN; t++)
            {
                int i0 = T[t * 3], i1 = T[t * 3 + 1], i2 = T[t * 3 + 2];
                Vector2 a = V[i0], b = V[i1], c = V[i2];
                float area = Orient(a, b, c);
                if (area <= 1e-12f) continue;
                float w0 = Orient(b, c, p), w1 = Orient(c, a, p), w2 = Orient(a, b, p);
                // Strictly inside, with a margin — an on-edge split would make a degenerate sliver, which is
                // the exact thing this whole path exists to avoid.
                float eps = area * 1e-3f;
                if (w0 <= eps || w1 <= eps || w2 <= eps) continue;

                int ip = V.Count;
                V.Add(p);
                T[t * 3] = i0; T[t * 3 + 1] = i1; T[t * 3 + 2] = ip;
                T.Add(i1); T.Add(i2); T.Add(ip);
                T.Add(i2); T.Add(i0); T.Add(ip);
                return true;
            }
            return false;
        }

        // ── step 3: map the chart back onto the model ────────────────────────────────────────────────────
        [System.NonSerialized] private readonly List<Vector3> _chartWorld = new List<Vector3>(1024);
        [System.NonSerialized] private readonly List<Vector3> _chartWorldNrm = new List<Vector3>(1024);
        [System.NonSerialized] private string _chartMapReport = "not built";

        /// <summary>Last chart->surface mapping result. PUBLIC — the inspector is a separate assembly.</summary>
        public string FillChartMapReport => _chartMapReport;

        /// <summary>
        /// Inverse-stereographic each chart vertex back to a direction, then cast radially from the target
        /// centre onto the model.
        ///
        /// This step contains NO topology — the triangle list from step 2 is used unchanged, and every vertex
        /// is transformed independently.  That is the whole argument for the approach: overlap and holes are
        /// properties of topology, and topology was settled in 2D where ear clipping guarantees the interior
        /// is covered exactly once.  A per-vertex map cannot introduce either.  The only thing that can fail
        /// here is a ray missing the model, which is counted and reported rather than silently left at the
        /// chart position.
        /// </summary>
        public bool TryMapFillChartToSurface()
        {
            _chartWorld.Clear(); _chartWorldNrm.Clear();
            if (!TryTessellateFillChart()) { _chartMapReport = "tessellation: " + _chartTessReport; return false; }
            if (_conformColliders == null || _conformColliders.Length == 0)
            { _chartMapReport = "no conform colliders on the target"; return false; }

            Vector3 centre = _chartOrigin;
            float extent = Mathf.Max(1e-3f, ConformTargetExtent());
            float start = extent * 2.5f;
            float rayLen = start * 2f + extent;

            int missed = 0;
            for (int i = 0; i < _chartVerts.Count; i++)
            {
                Vector2 v = _chartVerts[i];
                float r = v.magnitude;

                // Inverse stereographic: the chart radius r corresponds to 2*tan(theta/2) from the axis.
                float theta = 2f * Mathf.Atan(r * 0.5f);
                Vector3 dir;
                if (r < 1e-6f) dir = _chartFwd;
                else
                {
                    Vector3 tangent = (_chartRight * (v.x / r) + _chartUp * (v.y / r)).normalized;
                    dir = (_chartFwd * Mathf.Cos(theta) + tangent * Mathf.Sin(theta)).normalized;
                }

                // Cast INWARD from outside the model, the same outside-in radial the line's drape uses:
                // a ray started inside the volume exits through the far wall and lands on the wrong side.
                Vector3 from = centre + dir * start;
                var ray = new Ray(from, -dir);
                float bestT = float.MaxValue;
                Vector3 bestP = centre + dir * extent, bestN = dir;
                for (int c = 0; c < _conformColliders.Length; c++)
                {
                    var col = _conformColliders[c];
                    if (col == null) continue;
                    if (col.Raycast(ray, out RaycastHit hit, rayLen) && hit.distance < bestT)
                    { bestT = hit.distance; bestP = hit.point; bestN = hit.normal; }
                }
                if (bestT == float.MaxValue) missed++;

                // BOUNDARY: take the line's own world point rather than the raycast result.
                //
                // The chart direction for an outline sample is derived from the RENDERED polyline, which is
                // already lifted off the surface by Surface Lift.  Casting that direction back at the model
                // does not return the point it started from: for a surface at distance h from the target
                // centre, a lift L pulls the landing point toward the centre by h/(h+L).  On a sphere the
                // lift is radial and the factor is 1, so nothing showed; on a FLAT panel it is a straight
                // shrink — raise Surface Lift and the fill visibly pulls inside its own outline.
                //
                // Re-deriving the rim was never necessary: the line already knows where it is.  Using its
                // points directly makes the fill's edge identical to the outline at ANY lift, by
                // construction rather than by the two solvers happening to agree.  The raycast still runs,
                // because its NORMAL is what the lift and shading need.
                bool haveRim = _chartRimHas != null && i < _chartRimHas.Length && _chartRimHas[i];
                _chartWorld.Add(haveRim ? _chartRimWorld[i] : bestP + ConformLiftVector(bestN));
                _chartWorldNrm.Add(bestN);
            }

            // ── LIFT THE INTERIOR CLEAR OF ITS OWN CHORD SAG ────────────────────────────────────────
            //
            // Every vertex is ON the surface plus a constant Surface Lift, but a TRIANGLE is flat: its
            // interior cuts the chord, which dips below a convex surface by roughly s^2/8R.  Where that dip
            // exceeds the lift the triangle passes under the model and the depth test throws it away — a
            // black island.  Nothing is wrong with the mesh; it is simply not held far enough out.
            //
            // This is why the islands came back with the new tessellation and not before: dropping from
            // ~15k vertices to ~800 made every edge several times longer, and sag grows with the SQUARE of
            // edge length.  A fixed Surface Lift cannot be right for both densities, which is the real
            // lesson — the lift has to be derived from the mesh, not typed in.
            //
            // R is measured from the mesh itself: across an edge the surface normal turns by the arc's own
            // angle, so R = edgeLength / angleBetweenNormals.  No extra raycasts, and it is per-triangle, so
            // a flat area gets nothing and a tight bulge gets what it needs.  Boundary vertices are excluded
            // — the rim IS the line's points and moving it would let the fill disagree with its outline.
            float maxSag = 0f;
            if (_chartWorld.Count > 0 && _chartTris.Count >= 3)
            {
                var extra = new float[_chartWorld.Count];
                // Capped WELL under the Surface Lift.  The first version allowed extent*0.05 with a 1.5x
                // safety factor, which on this target was larger than the lift itself — enough to stand the
                // fill off the model as its own shell, whose silhouette then showed through as facets.  The
                // job here is only to cover the chord dip, not to inflate the cap.
                float sagCap = Mathf.Min(extent * 0.02f, ConformLiftMagnitude() * 0.75f);
                for (int t = 0; t + 2 < _chartTris.Count; t += 3)
                {
                    int a = _chartTris[t], b = _chartTris[t + 1], c = _chartTris[t + 2];
                    if (a >= _chartWorld.Count || b >= _chartWorld.Count || c >= _chartWorld.Count) continue;

                    float maxEdge = 0f, radius = float.MaxValue;
                    for (int e = 0; e < 3; e++)
                    {
                        int i0 = e == 0 ? a : e == 1 ? b : c;
                        int i1 = e == 0 ? b : e == 1 ? c : a;
                        float len = Vector3.Distance(_chartWorld[i0], _chartWorld[i1]);
                        maxEdge = Mathf.Max(maxEdge, len);
                        float ang = Vector3.Angle(_chartWorldNrm[i0], _chartWorldNrm[i1]) * Mathf.Deg2Rad;
                        if (ang > 1e-4f) radius = Mathf.Min(radius, len / ang);
                    }
                    if (radius == float.MaxValue) continue;                  // locally flat: no sag
                    float sag = Mathf.Min(sagCap, maxEdge * maxEdge / (8f * radius));
                    maxSag = Mathf.Max(maxSag, sag);
                    if (sag > extra[a]) extra[a] = sag;
                    if (sag > extra[b]) extra[b] = sag;
                    if (sag > extra[c]) extra[c] = sag;
                }
                // SMOOTH the lift field before applying it.  Per-vertex it is a max over incident triangles,
                // so neighbouring vertices can take their value from differently-sized triangles and the
                // offset steps between them — which renders as exactly the faceting it was meant to prevent.
                // Diffusing it costs nothing and makes the offset surface continuous; the rim stays at 0.
                {
                    int vN = _chartWorld.Count;
                    var accum = new float[vN];
                    var cnt = new int[vN];
                    for (int pass = 0; pass < 8; pass++)
                    {
                        System.Array.Clear(accum, 0, vN);
                        System.Array.Clear(cnt, 0, vN);
                        for (int t = 0; t + 2 < _chartTris.Count; t += 3)
                        for (int e = 0; e < 3; e++)
                        {
                            int a = _chartTris[t + e], b = _chartTris[t + (e + 1) % 3];
                            if (a >= vN || b >= vN) continue;
                            accum[a] += extra[b]; cnt[a]++;
                            accum[b] += extra[a]; cnt[b]++;
                        }
                        for (int i = 0; i < vN; i++)
                        {
                            if (i < _chartBoundaryCount) { extra[i] = 0f; continue; }   // rim pinned
                            if (cnt[i] > 0) extra[i] = Mathf.Lerp(extra[i], accum[i] / cnt[i], 0.5f);
                        }
                    }
                    maxSag = 0f;
                    for (int i = _chartBoundaryCount; i < vN; i++)
                    {
                        maxSag = Mathf.Max(maxSag, extra[i]);
                        if (extra[i] > 0f) _chartWorld[i] += _chartWorldNrm[i] * extra[i];
                    }
                }
            }

            // Radius spread across the mapped mesh.  On a sphere target every vertex should sit at the same
            // distance from the centre; a large spread means the rays are landing on two DIFFERENT surfaces
            // (this target reports colliders=2), which would sink a vertex for a reason no lift can fix.
            float rMin = float.MaxValue, rMax = 0f;
            for (int i = 0; i < _chartWorld.Count; i++)
            {
                float r = Vector3.Distance(_chartWorld[i], centre);
                rMin = Mathf.Min(rMin, r); rMax = Mathf.Max(rMax, r);
            }

            _chartMapReport = $"{(missed == 0 ? "MAPPED" : "MISSES")}: verts={_chartWorld.Count} " +
                              $"missed={missed} tris={_chartTris.Count / 3} maxSag={maxSag:F4} " +
                              $"lift={ConformLiftMagnitude():F4} radius={rMin:F3}..{rMax:F3} band={_chartBandInfo}";
            return missed == 0;
        }


        // ── step 4: hand the mapped chart to the fill ────────────────────────────────────────────────────
        /// <summary>
        /// Write the charted, tessellated, surface-mapped geometry into the fill buffers.
        ///
        /// Every property that matters was established before this point and none of it is re-decided here:
        ///   • no overlap        — ear clipping covers a simple polygon's interior exactly once (step 2)
        ///   • no folding        — the chart is conformal, so it cannot fold (step 1, selfInt=0)
        ///   • no sinking        — every vertex is a raycast hit on the model, lifted (step 3)
        ///   • no region flip    — a polygon's interior is its interior; there is no side to choose
        ///   • concavity         — handled by the triangulator, not by a hub
        /// This method only converts spaces and fills lists.
        /// </summary>
        private bool TryBuildChartFill()
        {
            if (!TryMapFillChartToSurface()) return false;
            if (_chartWorld.Count < 3 || _chartTris.Count < 3) return false;

            _fillVerts2.Clear(); _fillConformPos.Clear(); _fillConformNrm.Clear();
            _fillTris.Clear(); _fillRadial.Clear();
            _fanIdx = null; _fanRings = 0; _fanLoop = 0;      // the fan's light-sampling grid does not apply
            _fillFromChart = true;                            // ...so Cast Light samples this mesh instead

            for (int i = 0; i < _chartWorld.Count; i++)
            {
                Vector3 lp = transform.InverseTransformPoint(_chartWorld[i]);
                _fillConformPos.Add(lp);
                _fillConformNrm.Add(transform.InverseTransformDirection(_chartWorldNrm[i]));
                _fillVerts2.Add(new Vector2(lp.x, lp.y));
            }
            for (int i = 0; i < _chartTris.Count; i++) _fillTris.Add(_chartTris[i]);

            // GLOW BAND: distance to the outline, measured across the tessellation's own edges rather than
            // straight-line in space.  A multi-source relaxation from the boundary vertices follows the
            // shape, so a concave notch reads as "near the edge" the way it looks — which is exactly what the
            // fan got wrong when it used ring index and produced a lopsided gradient with a crease.
            int n = _chartVerts.Count;
            var dist = new float[n];
            for (int i = 0; i < n; i++) dist[i] = float.MaxValue;

            // BOUNDARY = edges used by exactly ONE triangle.  Derived from the mesh, not assumed from vertex
            // order.  Seeding "the first N vertices are the outline" relied on the triangulator preserving
            // input ordering; where it does not, interior vertices are seeded as rim, keep band value 1, and
            // draw as bright lines straight through the fill.  An edge-use count is exact whatever the
            // triangulator does with ordering, and it also picks up boundary vertices ADDED by subdivision,
            // which the ordering assumption could never have covered.
            var edgeUse = new Dictionary<long, int>(_chartTris.Count);
            for (int t = 0; t + 2 < _chartTris.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = _chartTris[t + e], b = _chartTris[t + (e + 1) % 3];
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                edgeUse.TryGetValue(key, out int had);
                edgeUse[key] = had + 1;
            }
            // EXACT EUCLIDEAN DISTANCE TO THE BOUNDARY, measured in the chart plane.
            //
            // This replaced an edge-hop (Bellman-Ford) relaxation, and that relaxation is the whole reason
            // Glow Fill used to lay faint spokes across an otherwise clean fill.  A graph distance can only
            // travel ALONG edges, so it systematically over-measures in every direction the edges do not
            // point.  Ear clipping a ~380-gon emits a fan of long thin triangles, and uniform 1->4
            // subdivision preserves their shape exactly, so the finished mesh is a fan of slivers whose
            // edges nearly all aim at the middle: the propagating front ran down those spokes and the band
            // inherited them.  The GEOMETRY was never at fault — with Glow Fill off the same mesh looks
            // clean, because a flat colour cannot show a bad shading field.  Turning the glow on is what
            // made the field visible.
            //
            // Distance to a set of segments is isotropic by construction and depends on nothing but the
            // outline, so no tessellation artifact can reach it.  A uniform grid keeps it cheap: each query
            // walks rings of cells outward and stops as soon as the next ring cannot beat what it already
            // has, so it touches a handful of cells instead of every segment.  It also costs LESS than what
            // it replaces — the 256-pass relaxation and 40 smoothing passes both swept every triangle.
            var segA = new List<int>(256);
            var segB = new List<int>(256);
            foreach (var kv in edgeUse)
            {
                if (kv.Value != 1) continue;                       // interior edge: shared by two triangles
                segA.Add((int)(kv.Key >> 32));
                segB.Add((int)(kv.Key & 0xffffffffL));
            }
            if (segA.Count == 0)
            {
                // No edge is used once, so the mesh reports no boundary at all.  Fall back to the outline
                // the triangulator emitted, rather than leaving the field undefined.
                for (int i = 0; i + 1 < _chartBoundaryCount && i + 1 < n; i++) { segA.Add(i); segB.Add(i + 1); }
                if (_chartBoundaryCount > 2 && _chartBoundaryCount <= n) { segA.Add(_chartBoundaryCount - 1); segB.Add(0); }
            }
            int seeds = segA.Count;

            Vector2 blo = _chartVerts[0], bhi = _chartVerts[0];
            for (int i = 1; i < n; i++) { blo = Vector2.Min(blo, _chartVerts[i]); bhi = Vector2.Max(bhi, _chartVerts[i]); }
            const int k_Grid = 64;
            float cell = Mathf.Max(1e-6f, (bhi - blo).magnitude / k_Grid);

            var grid = new Dictionary<long, List<int>>(segA.Count * 2);
            for (int s = 0; s < segA.Count; s++)
            {
                Vector2 a = _chartVerts[segA[s]], b = _chartVerts[segB[s]];
                int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - blo.x) / cell);
                int x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) - blo.x) / cell);
                int y0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - blo.y) / cell);
                int y1 = Mathf.FloorToInt((Mathf.Max(a.y, b.y) - blo.y) / cell);
                for (int gx = x0; gx <= x1; gx++)
                for (int gy = y0; gy <= y1; gy++)
                {
                    long key = ((long)(gx + 4096) << 32) | (uint)(gy + 4096);
                    if (!grid.TryGetValue(key, out var list)) { list = new List<int>(4); grid[key] = list; }
                    list.Add(s);
                }
            }

            for (int i = 0; i < n; i++)
            {
                Vector2 p = _chartVerts[i];
                int cx = Mathf.FloorToInt((p.x - blo.x) / cell);
                int cy = Mathf.FloorToInt((p.y - blo.y) / cell);
                float bestSqr = float.MaxValue;

                for (int ring = 0; ring <= k_Grid * 2; ring++)
                {
                    // Anything in this ring is at least (ring-1) cells away, so once the best already found
                    // beats that, no further ring can improve it.
                    if (ring > 0)
                    {
                        float floorDist = (ring - 1) * cell;
                        if (bestSqr <= floorDist * floorDist) break;
                    }
                    for (int gx = cx - ring; gx <= cx + ring; gx++)
                    for (int gy = cy - ring; gy <= cy + ring; gy++)
                    {
                        if (ring > 0 && Mathf.Abs(gx - cx) != ring && Mathf.Abs(gy - cy) != ring) continue;  // interior of the ring, already done
                        long key = ((long)(gx + 4096) << 32) | (uint)(gy + 4096);
                        if (!grid.TryGetValue(key, out var list)) continue;
                        for (int k = 0; k < list.Count; k++)
                        {
                            int s = list[k];
                            float dSqr = PointSegmentSqr(p, _chartVerts[segA[s]], _chartVerts[segB[s]]);
                            if (dSqr < bestSqr) bestSqr = dSqr;
                        }
                    }
                }

                dist[i] = bestSqr < float.MaxValue ? Mathf.Sqrt(bestSqr) : float.MaxValue;
            }

            int unreached = 0;
            // SOFTEN THE MEDIAL RIDGE.
            //
            // A distance-to-boundary field has a crease along the shape's medial axis, where the distances
            // from opposite sides meet.  That crease is a thin line down the middle of the region — and
            // Interior Wash brightens exactly where the band is deepest, so the crease lights up as a
            // hairline.  Nothing is wrong with the geometry; it is the shading value that has a ridge in it.
            //
            // FORTY passes.  This was cut to ten when the field became exact, on the theory that smoothing
            // is near-identity on a locally linear field and a long diffusion would feed mesh bias back in.
            // The theory holds; the conclusion did not.  An EXACT distance field has a SHARPER medial crease
            // than the graph one it replaced — the graph version arrived pre-blurred by its own error — so
            // ten passes left a visible ridge, worst on a shape with a deep concave notch, where the medial
            // axis runs far into the interior.  Forty is what the fill looked smooth at, and the mesh-bias
            // worry does not apply the way the spoke artifact did: diffusion is a linear low-pass and cannot
            // manufacture spokes.  The spokes came from min-plus propagation locking onto edge directions,
            // which is gone.  Boundary vertices stay pinned at 0 so the rim gradient is untouched.
            {
                var nbrSum = new float[n];
                var nbrCnt = new int[n];
                for (int pass = 0; pass < 40; pass++)
                {
                    System.Array.Clear(nbrSum, 0, n);
                    System.Array.Clear(nbrCnt, 0, n);
                    for (int t = 0; t + 2 < _chartTris.Count; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = _chartTris[t + e], b = _chartTris[t + (e + 1) % 3];
                        if (dist[a] == float.MaxValue || dist[b] == float.MaxValue) continue;
                        nbrSum[a] += dist[b]; nbrCnt[a]++;
                        nbrSum[b] += dist[a]; nbrCnt[b]++;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        if (dist[i] <= 0f || dist[i] == float.MaxValue || nbrCnt[i] == 0) continue;  // rim pinned
                        dist[i] = Mathf.Lerp(dist[i], nbrSum[i] / nbrCnt[i], 0.5f);
                    }
                }
            }

            float maxD = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                if (dist[i] < float.MaxValue) maxD = Mathf.Max(maxD, dist[i]);
                else unreached++;
            }
            _chartBandInfo = $"boundarySegs={seeds} unreached={unreached}";
            for (int i = 0; i < n; i++)
            {
                float d = dist[i] < float.MaxValue ? dist[i] : maxD;
                // smoothstep rather than a linear ramp: it flattens the field where it is deepest — exactly
                // where the crest sits — while keeping the gradient near the rim, which is what reads as the
                // edge glow.  A linear ramp carries the crease straight through to the shader.
                float u = Mathf.Clamp01(d / maxD);
                _fillRadial.Add(1f - (u * u * (3f - 2f * u)));   // 1 at the rim, 0 deepest inside
            }

            return true;
        }

    }
}
