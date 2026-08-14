using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    // ── CONFORMED FILL (Phase 1: "subdivide & drape") ───────────────────────────────────────────────
    //
    // The flat fill (RebuildFillMesh in VectorShapeLine.cs) ear-clips the shape in local XY and emits every
    // vertex at z = 0.  That is correct for a flat shape and MUST stay bit-identical for one — everything
    // here is gated behind FillConformActive and is skipped entirely otherwise.
    //
    // Conforming the fill needs three things the flat path doesn't do:
    //
    //   1. INTERIOR VERTICES.  Ear clipping triangulates using only the boundary points, so a triangle
    //      spanning the shape is a straight chord.  On anything curved most of the fill would end up buried
    //      inside the model.  The interior has to be tessellated before it can be draped.
    //   2. SURFACE PLACEMENT.  Every vertex is pushed through the same conform tiers the LINE uses, so the
    //      fill and the outline can never disagree about where the surface is.
    //   3. A BOUNDARY THAT MATCHES THE LINE EXACTLY.  Re-projecting the contour from XY would land slightly
    //      off the line's own polyline (and on a wrapped shape, potentially on the wrong side).  Instead the
    //      boundary vertices are looked up in the line's already-conformed polyline by their XY key, so the
    //      rim is the line's own geometry rather than a second solve of the same problem.
    //
    // Honest limits (see the plan): the interior is tessellated in the AUTHORING PLANE and projected, so on a
    // convex blob it is one-to-one with the surface and wraps correctly, but triangles compress near the
    // silhouette and can fold past roughly a hemisphere of coverage.  Concave meshes can tear where interior
    // points jump between surfaces.  Those cases are what the later "Surface Exact" mode is for; FoldRatio
    // reports them instead of silently rendering garbage.
    public partial class VectorShapeLine
    {
        // Conform the fill onto the 3D target instead of leaving it flat.  Only has any effect while the line
        // itself is conforming (ShapeForward + a target); a flat shape ignores it completely.
        // Laplacian smoothing passes over the interior, each followed by a re-projection to the surface.
        // Evens out the compression that plane-projection causes near a silhouette.  0 disables.
        [SerializeField] private int   fillConformRelax = 2;
        // Safety cap: uniform 4:1 subdivision is exponential, so a fine detail on a big shape could otherwise
        // allocate an enormous mesh.  Subdivision stops when the next level would cross this.
        private const int k_FillVertexBudget = 24000;

        public int   FillConformRelax     { get => fillConformRelax;     set { fillConformRelax     = Mathf.Clamp(value, 0, 8); Rebuild(); } }

        private readonly List<Vector3> _fillConformPos  = new List<Vector3>(1024);
        private readonly List<Vector3> _fillConformNrm  = new List<Vector3>(1024);
        // Set by TryConformFillPoint: true when the normal came from a raycast (front face => outward by
        // construction) rather than from nearest-surface, whose sign is ambiguous.
        private bool _fillNormalTrusted;
        private readonly List<Vector3> _fillSurfW = new List<Vector3>(1024);   // world surface hit, pre-lift
        private readonly List<Vector3> _fillNrmW  = new List<Vector3>(1024);   // world normal, pre-orientation
        private readonly Dictionary<long, Vector3> _fillContourZ = new Dictionary<long, Vector3>(512);
        private readonly Dictionary<long, int>     _fillMidCache = new Dictionary<long, int>(2048);

        /// <summary>
        /// True when the fill should be draped onto the conform target rather than left flat.
        ///
        /// There is no longer a separate "Conform To Surface" toggle: a fill that stays FLAT while its own
        /// outline wraps a 3D object is a broken picture, not an option — the two would visibly disagree.
        /// So the fill conforms exactly when the line does, and the answer is derived from the line's own
        /// settings instead of a second checkbox that only ever had one sensible value.
        /// </summary>
        internal bool FillConformActive
        {
            get
            {
                if (!LineConform) return false;
                if (conformDirection != ConformDir.ShapeForward) return false;
                EnsureConformColliders();
                return _conformColliders != null && _conformColliders.Length > 0;
            }
        }

        /// <summary>
        /// Tessellates the ear-clipped fill and places every vertex on the surface.  Mutates verts2/tris
        /// (adding interior vertices) and fills <see cref="_fillConformPos"/> / <see cref="_fillConformNrm"/>
        /// in the same order.  Returns false — leaving the caller on the flat path — if anything is missing.
        /// </summary>
        private bool ConformFillGeometry(List<Vector2> verts2, List<int> tris)
        {
            if (verts2 == null || tris == null || verts2.Count < 3 || tris.Count < 3) return false;

            Vector3 ls = transform.lossyScale;
            float scaleW = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
            if (scaleW < 1e-6f) scaleW = 1f;

            // Spacing is authored in world units; the triangulation lives in local units.  This used to be
            // overridable by Fill Detail; with that gone it simply follows the line's own Conform Detail,
            // which keeps the fallback fill and the outline at a matched resolution.
            float worldStep = conformDetail > 0f ? conformDetail : 0.1f;
            float localStep = Mathf.Max(1e-4f, worldStep / scaleW);

            // Vertices that existed before subdivision are exactly the ear-clip output — i.e. the contour.
            int boundaryCount = verts2.Count;
            int preTris = tris.Count / 3;
            SubdivideFill(verts2, tris, localStep);

            BuildContourZLookup();
            EnsureConformColliders();
            Physics.SyncTransforms();
            float probe = 1.5f * ConformTargetExtent();
            if (probe < 1e-4f) probe = lineConformRayUp + lineConformRayDown;

            int failBoundary = 0, failInterior = 0, missingZ = 0, hinted = 0, flipped = 0;
            int n = verts2.Count;
            _fillConformPos.Clear(); _fillConformNrm.Clear(); _fillSurfW.Clear(); _fillNrmW.Clear();
            for (int i = 0; i < n; i++)
            { _fillConformPos.Add(Vector3.zero); _fillConformNrm.Add(Vector3.forward);
              _fillSurfW.Add(Vector3.zero);      _fillNrmW.Add(Vector3.up); }
            var resolved = new bool[n];
            var trusted  = new bool[n];
            var isRim    = new bool[n];
            var rimLocal = new Vector3[n];

            // PASS 1 — the rim, taken straight from the line's own conformed polyline.
            for (int i = 0; i < boundaryCount; i++)
            {
                if (!_fillContourZ.TryGetValue(QuantiseXY(verts2[i]), out Vector3 onLine)) { missingZ++; continue; }
                Vector3 w = transform.TransformPoint(new Vector3(verts2[i].x, verts2[i].y, 0f));
                if (TryConformFillPoint(w, probe, out Vector3 bs, out Vector3 bn, true, transform.TransformPoint(onLine)))
                { _fillSurfW[i] = bs; _fillNrmW[i] = bn; trusted[i] = _fillNormalTrusted; }
                else { _fillSurfW[i] = transform.TransformPoint(onLine); failBoundary++; }
                rimLocal[i] = onLine; isRim[i] = true; resolved[i] = true;
            }

            // PASS 2 — flood the interior OUTWARD FROM THE RIM, each vertex solved with an already-solved
            // neighbour as a continuity hint.  Records the surface hit only; the lift is applied in PASS 4,
            // after the normals have been made consistent.
            var adj = BuildFillAdjacency(tris, n);
            var queue = new Queue<int>(n);
            for (int i = 0; i < n; i++) if (resolved[i]) queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                var nbrs = adj[cur];
                if (nbrs == null) continue;
                for (int k = 0; k < nbrs.Count; k++)
                {
                    int nb = nbrs[k];
                    if (resolved[nb]) continue;
                    resolved[nb] = true;
                    Vector2 q = verts2[nb];
                    if (TryConformFillPoint(transform.TransformPoint(new Vector3(q.x, q.y, 0f)), probe,
                                            out Vector3 sw, out Vector3 sn, true, _fillSurfW[cur]))
                    { _fillSurfW[nb] = sw; _fillNrmW[nb] = sn; trusted[nb] = _fillNormalTrusted; hinted++; }
                    else { failInterior++; _fillSurfW[nb] = transform.TransformPoint(new Vector3(q.x, q.y, 0f)); }
                    queue.Enqueue(nb);
                }
            }
            for (int i = 0; i < n; i++)   // islands the rim never reached
            {
                if (resolved[i]) continue;
                resolved[i] = true;
                Vector2 q = verts2[i];
                if (TryConformFillPoint(transform.TransformPoint(new Vector3(q.x, q.y, 0f)), probe,
                                        out Vector3 sw, out Vector3 sn))
                { _fillSurfW[i] = sw; _fillNrmW[i] = sn; trusted[i] = _fillNormalTrusted; }
                else { failInterior++; _fillSurfW[i] = transform.TransformPoint(new Vector3(q.x, q.y, 0f)); }
            }

            // PASS 3 — ORIENT THE NORMALS.  THIS IS THE ONE THAT MATTERED.
            //
            // NearestSurface returns a normal whose SIGN is not guaranteed: adjacent vertices came back with
            // exactly opposite normals (verified in the diagnostics — B was A negated).  Since the lift is
            // `surf + ConformLiftVector(n)`, a flipped normal pushes that vertex the lift distance INTO the
            // model instead of out of it, so every triangle touching it is swallowed by the surface.  That,
            // not stretched geometry, is what striped the fill.
            //
            // Orientation is propagated across the mesh (each vertex made to agree with its neighbour), which
            // yields a consistent field up to one global sign.  That sign is then taken from the LINE: for rim
            // vertices the line's own lifted point minus the surface hit IS the correct outward direction, and
            // the line is known-good because it renders correctly.  Deliberately NOT the "point the normal at
            // the anchor" heuristic, which this codebase already learned flips inward for interior samples.
            var orientedFlag = new bool[n];
            var oq = new Queue<int>(n);
            for (int seed = 0; seed < n; seed++)
            {
                if (orientedFlag[seed]) continue;
                orientedFlag[seed] = true; oq.Enqueue(seed);
                while (oq.Count > 0)
                {
                    int cur = oq.Dequeue();
                    var nbrs = adj[cur];
                    if (nbrs == null) continue;
                    for (int k = 0; k < nbrs.Count; k++)
                    {
                        int nb = nbrs[k];
                        if (orientedFlag[nb]) continue;
                        orientedFlag[nb] = true;
                        // A raycast normal is already outward — flipping it to "agree" with a neighbour is
                        // wrong wherever the surface genuinely folds (a rib's far face).
                        if (!trusted[nb] && Vector3.Dot(_fillNrmW[nb], _fillNrmW[cur]) < 0f)
                        { _fillNrmW[nb] = -_fillNrmW[nb]; flipped++; }
                        oq.Enqueue(nb);
                    }
                }
            }
            // Global sign for any normals that did NOT come from a raycast.  Reference is outward-from-centre:
            // the previous version dotted against (rimPoint - surfaceHit), which separates the two points
            // mostly TANGENTIALLY, so the sum was noise — it came out negative and inverted every normal on
            // the sphere, burying the whole fill 0.02 under the surface.
            Vector3 tgtC = ConformTargetCenter();
            float vote = 0f;
            for (int i = 0; i < n; i++)
                if (!trusted[i]) vote += Vector3.Dot(_fillNrmW[i], _fillSurfW[i] - tgtC);
            if (vote < 0f)
                for (int i = 0; i < n; i++) if (!trusted[i]) { _fillNrmW[i] = -_fillNrmW[i]; flipped++; }

            // PASS 4 — lift along the now-consistent normals.  The rim keeps the line's own points verbatim.
            for (int i = 0; i < n; i++)
            {
                _fillConformNrm[i] = transform.InverseTransformDirection(_fillNrmW[i]);
                _fillConformPos[i] = isRim[i]
                    ? rimLocal[i]
                    : transform.InverseTransformPoint(_fillSurfW[i] + ConformLiftVector(_fillNrmW[i]));
            }

            if (fillConformRelax > 0)
                RelaxFillInterior(verts2, tris, boundaryCount, probe);

            if (conformDebugLog)
            {
                // Stop inferring from a single summary number: find the WORST triangle and print where its
                // vertices actually went, plus how many triangles are stretched at all.  A handful of long
                // triangles cannot produce fill-wide striping, so this also settles whether the geometry is
                // the problem or the RENDERING is.
                float maxEdge = 0f; int worst = -1, stretched = 0;
                float zMin = float.MaxValue, zMax = float.MinValue;
                for (int i = 0; i < _fillConformPos.Count; i++)
                { zMin = Mathf.Min(zMin, _fillConformPos[i].z); zMax = Mathf.Max(zMax, _fillConformPos[i].z); }
                for (int t = 0; t < tris.Count; t += 3)
                {
                    Vector3 a = _fillConformPos[tris[t]], b = _fillConformPos[tris[t + 1]], c = _fillConformPos[tris[t + 2]];
                    float e = Mathf.Max(Vector3.Distance(a, b), Mathf.Max(Vector3.Distance(b, c), Vector3.Distance(c, a)));
                    if (e > 2f * localStep) stretched++;
                    if (e > maxEdge) { maxEdge = e; worst = t; }
                }
                if (worst >= 0)
                {
                    int wa = tris[worst], wb = tris[worst + 1], wc = tris[worst + 2];
                    Debug.Log($"[VSConform] fill worst tri: stretched={stretched}/{tris.Count / 3} " +
                              $"zRange=[{zMin:F3}..{zMax:F3}]\n" +
                              $"  A xy={verts2[wa]} -> {_fillConformPos[wa]} n={_fillConformNrm[wa]}\n" +
                              $"  B xy={verts2[wb]} -> {_fillConformPos[wb]} n={_fillConformNrm[wb]}\n" +
                              $"  C xy={verts2[wc]} -> {_fillConformPos[wc]} n={_fillConformNrm[wc]}", this);
                }
                Debug.Log($"[VSConform] fill BUILD=10 wraps={_shapeConformWraps} verts={verts2.Count} (boundary={boundaryCount}) tris={preTris}->{tris.Count / 3} " +
                          $"targetStep={localStep:F3} maxEdge={maxEdge:F3} budgetHit={(verts2.Count * 4 > k_FillVertexBudget)} | " +
                          $"hinted={hinted} normalsFlipped={flipped} rayNormals={System.Array.FindAll(trusted, b => b).Length} projectFail interior={failInterior} boundary={failBoundary} rimLookupMiss={missingZ}", this);
            }
            return _fillConformPos.Count == verts2.Count;
        }

        /// <summary>
        /// Uniform 4:1 subdivision until every edge is under <paramref name="localStep"/>.  Uniform (rather
        /// than longest-edge) because splitting all three edges of every triangle can never leave a T-junction
        /// — a crack in the fill would be far more visible than the extra vertices cost.
        /// </summary>
        private void SubdivideFill(List<Vector2> verts, List<int> tris, float localStep)
        {
            var next = new List<int>(tris.Count * 4);
            for (int level = 0; level < 6; level++)
            {
                float maxEdge = 0f;
                for (int t = 0; t < tris.Count; t += 3)
                {
                    Vector2 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                    maxEdge = Mathf.Max(maxEdge, Mathf.Max((a - b).magnitude,
                                        Mathf.Max((b - c).magnitude, (c - a).magnitude)));
                }
                if (maxEdge <= localStep) break;
                // Each level quadruples the triangles and roughly quadruples the vertices.
                if (verts.Count * 4 > k_FillVertexBudget) break;

                _fillMidCache.Clear();
                next.Clear();
                for (int t = 0; t < tris.Count; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    int m01 = MidVertex(verts, i0, i1);
                    int m12 = MidVertex(verts, i1, i2);
                    int m20 = MidVertex(verts, i2, i0);
                    next.Add(i0);  next.Add(m01); next.Add(m20);
                    next.Add(m01); next.Add(i1);  next.Add(m12);
                    next.Add(m20); next.Add(m12); next.Add(i2);
                    next.Add(m01); next.Add(m12); next.Add(m20);
                }
                tris.Clear(); tris.AddRange(next);
            }
        }

        /// <summary>Shared midpoint for an edge — cached by vertex pair so neighbouring triangles reuse the
        /// same vertex and the mesh stays watertight.</summary>
        private int MidVertex(List<Vector2> verts, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (_fillMidCache.TryGetValue(key, out int existing)) return existing;
            int idx = verts.Count;
            verts.Add((verts[a] + verts[b]) * 0.5f);
            _fillMidCache[key] = idx;
            return idx;
        }

        /// <summary>Laplacian smoothing of the INTERIOR only (the boundary is the line and must not move),
        /// re-projected to the surface after each pass so smoothing can't pull the fill off the model.</summary>
        private void RelaxFillInterior(List<Vector2> verts, List<int> tris, int boundaryCount, float probe)
        {
            int n = verts.Count;
            if (n <= boundaryCount) return;

            var sum   = new Vector3[n];
            var count = new int[n];
            int passes = Mathf.Clamp(fillConformRelax, 0, 8);
            for (int pass = 0; pass < passes; pass++)
            {
                System.Array.Clear(sum, 0, n);
                System.Array.Clear(count, 0, n);
                for (int t = 0; t < tris.Count; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    sum[a] += _fillConformPos[b] + _fillConformPos[c]; count[a] += 2;
                    sum[b] += _fillConformPos[a] + _fillConformPos[c]; count[b] += 2;
                    sum[c] += _fillConformPos[a] + _fillConformPos[b]; count[c] += 2;
                }
                for (int i = boundaryCount; i < n; i++)
                {
                    if (count[i] == 0) continue;
                    Vector3 target = sum[i] / count[i];
                    if (TryConformFillPoint(transform.TransformPoint(target), probe,
                                            out Vector3 sw, out Vector3 sn,
                                            true, transform.TransformPoint(_fillConformPos[i])))
                    {
                        // Keep the orientation established in PASS 3 — a fresh query can hand back the
                        // opposite sign again, which would re-bury the vertex.
                        if (Vector3.Dot(sn, _fillNrmW[i]) < 0f) sn = -sn;
                        _fillNrmW[i] = sn;
                        _fillConformPos[i] = transform.InverseTransformPoint(sw + ConformLiftVector(sn));
                        _fillConformNrm[i] = transform.InverseTransformDirection(sn);
                    }
                }
            }
        }

        /// <summary>
        /// Surface point + normal for a fill vertex, using the SAME tiers as the line
        /// (see ConformAnchorForEditor): exact nearest-surface first, then the radial wrap cast that lets a
        /// point sit on the far hemisphere.  Returns the UNLIFTED hit — callers add the lift.
        /// </summary>
        private bool TryConformFillPoint(Vector3 world, float probe, out Vector3 surf, out Vector3 normal,
                                         bool hasHint = false, Vector3 hintWorld = default)
        {
            surf = world; normal = Vector3.up; _fillNormalTrusted = false;
            if (_conformColliders == null || _conformColliders.Length == 0) return false;

            Vector3 center = ConformTargetCenter();
            float   outerR = Mathf.Max(1e-3f, ConformTargetExtent());

            // CAST AXIS, mirroring the line's drape tiers: a WRAPPING shape follows the radial from the
            // target centroid (sphere / blob); a flat-ish shape follows its own forward axis (a panel).
            Vector3 axis;
            if (_shapeConformWraps)
            {
                Vector3 radial = world - center;
                axis = radial.sqrMagnitude > 1e-8f ? radial : transform.forward;
            }
            else axis = transform.forward;
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.forward;
            axis = axis.normalized;

            // Cast from OUTSIDE the target, from BOTH sides, keeping the hit nearest the query point.
            //
            // OUTSIDE-IN IS LOAD-BEARING.  A fill's interior vertices sit on the shape PLANE, which cuts
            // through the model, so they are INSIDE the volume — a ray started there exits through the FAR
            // wall, and nearest-surface is ill-conditioned (undefined at the centre).  Casting inward from
            // beyond the bounds always lands on the near surface.
            //
            // Deliberately NOT gated on convexity: outside-in is safe on any collider (only casting FROM an
            // interior point is dangerous), and gating it on `allConvex` is what disabled this path entirely —
            // the Sphere test reported two colliders, one non-convex, so nothing was ever raycast.
            //
            // A front-face hit also yields an OUTWARD normal by construction, which removes the sign
            // ambiguity that nearest-surface leaves behind.
            float startD = outerR * 2f + Vector3.Distance(world, center) + 0.05f;
            float rayLen = startD * 2f + outerR;

            // PICK THE SIDE, THEN CAST ONCE — no tie-break at all.
            //
            // Casting both ways and choosing between the hits is the ambiguity, not the solution.  Choosing
            // "nearest to the query point" flips wherever the two are comparable; choosing "nearest to a
            // resolved neighbour" is worse still, because one wrong vertex then poisons its whole downstream
            // region (that swap raised maxEdge from 0.358 to 1.037 and produced antipodal landings for
            // vertices sharing the same xy).
            //
            // Which side the surface is on is KNOWN, so decide it first: the sign of (reference - centre)
            // along the cast axis.  With a radial axis that is always +1 (the axis is itself outward through
            // the query), which reduces to the drape's convex tier exactly.  For a flat panel the reference
            // is the resolved neighbour / rim, which sits on the correct face.  One cast, one hit, no vote.
            // Side is measured from the QUERY POINT, not from the target centre.  Measuring against the
            // centre is wrong for a shape that wraps: surface points sit on both sides of the centre along a
            // fixed forward axis, so the sign flipped from vertex to vertex.  (sideRef - world) is local and
            // unambiguous — the resolved neighbour lies on the face we want, in the direction we want.
            // With no hint sideRef == world, the dot is 0, and >= 0 selects +axis, which is the outward
            // radial for the wrap case.
            // WRAP: the axis IS the outward radial through the query point, so the near surface is always on
            // the +axis side.  DETERMINISTIC — no reference point, so nothing can propagate.  Feeding a
            // neighbour's hit in here (twice now) turns one bad vertex into a bad region: it took `stretched`
            // from 341 to 4596 and put three vertices sharing one xy on three different parts of the sphere.
            // FLAT: the axis is the shape's forward, which has no inherent side, so the resolved neighbour
            // picks the face.  Error can propagate here in principle, but a panel has only one near face.
            float sideSign = 1f;
            if (!_shapeConformWraps)
                sideSign = Vector3.Dot((hasHint ? hintWorld : world) - world, axis) >= 0f ? 1f : -1f;

            bool got = false;
            if (RadialSurfaceCast(world + axis * (sideSign * startD), -axis * sideSign, rayLen,
                                  out Vector3 h1, out Vector3 n1))
            { surf = h1; normal = n1; got = true; }
            else if (RadialSurfaceCast(world - axis * (sideSign * startD), axis * sideSign, rayLen,
                                       out Vector3 h2, out Vector3 n2))
            { surf = h2; normal = n2; got = true; }   // that side is empty here — take the other

            if (got)
            {
                normal = normal.sqrMagnitude > 1e-8f ? normal.normalized : axis;
                _fillNormalTrusted = true;
                return true;
            }

            // Nothing along the axis (the vertex projects off the model) — fall back to nearest-surface.
            if (NearestSurface(world, probe, out Vector3 nsHit, out Vector3 nsN, out _, hasHint, hintWorld))
            { surf = nsHit; normal = nsN; return true; }
            return false;
        }

        /// <summary>Vertex -> neighbouring vertices, from the triangle list.</summary>
        private static List<int>[] BuildFillAdjacency(List<int> tris, int vertCount)
        {
            var adj = new List<int>[vertCount];
            void Link(int a, int b)
            {
                (adj[a] ??= new List<int>(6)).Add(b);
                (adj[b] ??= new List<int>(6)).Add(a);
            }
            for (int t = 0; t < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                Link(a, b); Link(b, c); Link(c, a);
            }
            return adj;
        }

        /// <summary>Maps each conformed contour point's XY back to its full 3D position, so boundary fill
        /// vertices can adopt the line's own geometry instead of being re-solved.</summary>
        private void BuildContourZLookup()
        {
            _fillContourZ.Clear();
            for (int i = 0; i < _polylineCache.Count; i++)
            {
                Vector3 p = _polylineCache[i];
                _fillContourZ[QuantiseXY(new Vector2(p.x, p.y))] = p;
            }
        }

        /// <summary>Quantised XY key (0.1mm buckets at unit scale) — the ear clipper passes contour points
        /// through unchanged, so an exact-ish match is enough to recover the third coordinate.</summary>
        private static long QuantiseXY(Vector2 p)
        {
            long x = (long)Mathf.Round(p.x * 10000f);
            long y = (long)Mathf.Round(p.y * 10000f);
            return (x << 32) ^ (y & 0xFFFFFFFFL);
        }
    }
}
