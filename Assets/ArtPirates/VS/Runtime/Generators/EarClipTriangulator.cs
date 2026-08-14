using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Ear-clipping polygon triangulation.
    /// Handles convex and concave simple polygons (no self-intersections or holes).
    /// </summary>
    public static class EarClipTriangulator
    {
        private static int[] s_vBuffer = new int[64];
        private static bool  s_warnedDegenerate;   // throttle: warn at most once per session (called every mesh rebuild)
        private static bool  s_warnedHoles;        // same, for the hole-aware path's triangulation warning
        private static bool  s_warnedFillBudget;   // same, for the hole-aware path's vertex-budget warning

        // Re-arm the once-per-session warnings at each Play-mode start — statics persist under Fast Enter Play
        // Mode (domain reload off). The s_vBuffer scratch is overwritten on use, so it needs no reset.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlayModeWarning() { s_warnedDegenerate = false; s_warnedHoles = false; s_warnedFillBudget = false; }

        public static List<int> Triangulate(List<Vector2> vertices)
        {
            var indices = new List<int>();
            Triangulate(vertices, indices);
            return indices;
        }

        public static void Triangulate(List<Vector2> vertices, List<int> outIndices)
        {
            outIndices.Clear();
            int n = vertices.Count;
            if (n < 3) return;

            if (s_vBuffer.Length < n)
                s_vBuffer = new int[Mathf.NextPowerOfTwo(n)];

            if (GetSignedArea(vertices) > 0)
            {
                for (int i = 0; i < n; i++) s_vBuffer[i] = i;
            }
            else
            {
                for (int i = 0; i < n; i++) s_vBuffer[i] = n - 1 - i;
            }

            int nv = n;
            int count = 2 * nv;

            for (int v = nv - 1; nv > 2;)
            {
                if (count-- <= 0) break;

                int u = v;
                if (u >= nv) u = 0;
                v = u + 1;
                if (v >= nv) v = 0;
                int w = v + 1;
                if (w >= nv) w = 0;

                if (IsEar(vertices, s_vBuffer, u, v, w, nv))
                {
                    outIndices.Add(s_vBuffer[u]);
                    outIndices.Add(s_vBuffer[v]);
                    outIndices.Add(s_vBuffer[w]);

                    for (int s = v, t = v + 1; t < nv; s++, t++)
                        s_vBuffer[s] = s_vBuffer[t];

                    nv--;
                    count = 2 * nv;
                }
            }

            // Degraded exit (couldn't clip down to a triangle) → likely self-intersecting / collinear input.
            // Warn ONCE per session (this runs every mesh rebuild, so unthrottled it would spam). Output unchanged.
            if (nv > 2 && !s_warnedDegenerate)
            {
                s_warnedDegenerate = true;
                Debug.LogWarning("[Dudy] EarClipTriangulator: could not fully triangulate a polygon " +
                                 "(likely self-intersecting or collinear/degenerate vertices); its fill may be incomplete.");
            }
        }

        private static bool IsEar(List<Vector2> vertices, int[] V, int u, int v, int w, int n)
        {
            Vector2 a = vertices[V[u]];
            Vector2 b = vertices[V[v]];
            Vector2 c = vertices[V[w]];

            if (Cross2D(b - a, c - a) < Mathf.Epsilon)
                return false;

            for (int p = 0; p < n; p++)
            {
                if (p == u || p == v || p == w) continue;
                if (PointInTriangle(vertices[V[p]], a, b, c))
                    return false;
            }

            return true;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross2D(b - a, p - a);
            float d2 = Cross2D(c - b, p - b);
            float d3 = Cross2D(a - c, p - c);

            bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
            bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);

            return !(hasNeg && hasPos);
        }

        private static float Cross2D(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        private static float GetSignedArea(List<Vector2> vertices)
        {
            float area = 0f;
            int n = vertices.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                area += vertices[i].x * vertices[j].y;
                area -= vertices[j].x * vertices[i].y;
            }
            return area * 0.5f;
        }

        // ─────────────────────────── Hole-aware triangulation ───────────────────────────
        // Fills a MULTI-CONTOUR region (e.g. an SVG compound path — letterforms with counters) using the
        // even-odd rule: contours contained in an EVEN number of other contours are outers, ODD are holes.
        // Each hole is spliced into its outer via a zero-width bridge at the closest mutually-VISIBLE vertex
        // pair, then the merged simple polygon is ear-clipped.  The merged polygon contains coincident
        // duplicated bridge vertices, which the classic Triangulate() above rejects (its point-in-triangle
        // test counts boundary points) — so this path runs its OWN ear loop whose containment test skips
        // points coincident with the candidate triangle's corners.  Triangulate() itself is untouched.
        // Appends verts to outVerts and triangle indices (into outVerts) to outIndices; both are CLEARED.
        // Intended for import/rebuild-time use (allocation- and O(n²)-tolerant; contours are small).
        // `context` is the component that owns the art, used ONLY so the warning below is clickable —
        // it selects the offending shape in the hierarchy. Optional, so every existing caller compiles
        // unchanged. Without it the warning names no object, and in a scene of imported SVG layers that
        // leaves the user hunting for which one has self-intersecting art.
        public static void TriangulateWithHoles(List<List<Vector2>> contours, List<Vector2> outVerts, List<int> outIndices,
                                                UnityEngine.Object context = null)
        {
            outVerts.Clear();
            outIndices.Clear();
            if (contours == null || contours.Count == 0) return;

            // 1) Clean: drop the duplicated wrap point, dedupe consecutive, reject degenerate contours.
            var clean = new List<List<Vector2>>();
            for (int c = 0; c < contours.Count; c++)
            {
                var src = contours[c];
                if (src == null || src.Count < 3) continue;
                var dst = new List<Vector2>(src.Count);
                for (int i = 0; i < src.Count; i++)
                    if (dst.Count == 0 || (src[i] - dst[dst.Count - 1]).sqrMagnitude > 1e-10f)
                        dst.Add(src[i]);
                while (dst.Count > 1 && (dst[dst.Count - 1] - dst[0]).sqrMagnitude < 1e-10f)
                    dst.RemoveAt(dst.Count - 1);
                if (dst.Count >= 3 && Mathf.Abs(GetSignedArea(dst)) > 1e-8f) clean.Add(dst);
            }
            if (clean.Count == 0) return;

            // 2) Even-odd classification by containment parity of a representative vertex (authored winding
            //    is IGNORED — exporters disagree on hole orientation, containment parity never does).
            int m = clean.Count;
            var depth = new int[m];
            for (int a = 0; a < m; a++)
                for (int b = 0; b < m; b++)
                    if (a != b && PointInPolygon(clean[a][0], clean[b])) depth[a]++;

            // 3) Assign each hole (odd depth) to its immediate outer: the smallest-|area| even-depth
            //    contour that contains it.
            var holesOf = new List<int>[m];
            for (int h = 0; h < m; h++)
            {
                if ((depth[h] & 1) == 0) continue;
                int best = -1; float bestArea = float.MaxValue;
                for (int o = 0; o < m; o++)
                {
                    if (o == h || (depth[o] & 1) != 0) continue;
                    if (!PointInPolygon(clean[h][0], clean[o])) continue;
                    float area = Mathf.Abs(GetSignedArea(clean[o]));
                    if (area < bestArea) { bestArea = area; best = o; }
                }
                if (best >= 0)
                {
                    if (holesOf[best] == null) holesOf[best] = new List<int>();
                    holesOf[best].Add(h);
                }
            }

            // 4) Per outer: normalise orientation (outer CCW, holes CW), splice holes in, ear-clip.
            var merged = new List<Vector2>(256);
            for (int o = 0; o < m; o++)
            {
                if ((depth[o] & 1) != 0) continue;   // holes are consumed by their outer
                merged.Clear();
                merged.AddRange(clean[o]);
                if (GetSignedArea(merged) < 0f) merged.Reverse();

                var holes = holesOf[o];
                if (holes != null)
                {
                    // Bridge right-most holes first, and (load-bearing) test each candidate bridge against the
                    // NOT-YET-SPLICED sibling holes too — a nearest-pair bridge chosen "visible" against only
                    // the merged polygon could pass straight through a pending sibling, making the final merge
                    // self-intersecting.
                    holes.Sort((x, y) => MaxX(clean[y]).CompareTo(MaxX(clean[x])));
                    for (int hi = 0; hi < holes.Count; hi++)
                    {
                        var hole = clean[holes[hi]];
                        if (GetSignedArea(hole) > 0f) hole.Reverse();   // holes wound opposite to the outer
                        SpliceHole(merged, hole, clean, holes, hi + 1);
                    }
                }

                int baseIdx = outVerts.Count;
                if (baseIdx + merged.Count > 65000)
                {
                    // Skip only THIS region (regions are independent) — a later, smaller one may still fit.
                    if (!s_warnedFillBudget)
                    {
                        s_warnedFillBudget = true;
                        Debug.LogWarning("[Dudy] TriangulateWithHoles: fill exceeds the vertex budget — some regions were skipped. Reduce the SVG's point count (Max Points Per Contour).");
                    }
                    continue;
                }
                outVerts.AddRange(merged);
                EarClipMerged(merged, baseIdx, outIndices, context);
            }
        }

        private static float MaxX(List<Vector2> pts)
        {
            float x = float.MinValue;
            for (int i = 0; i < pts.Count; i++) if (pts[i].x > x) x = pts[i].x;
            return x;
        }

        // Even-odd ray-cast point-in-polygon (the standard crossing test).
        private static bool PointInPolygon(Vector2 p, List<Vector2> poly)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) &&
                    p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        // Splices `hole` into `merged` with a zero-width bridge at the closest mutually-visible vertex
        // pair (the bridge segment crosses no edge of either polygon, NOR of any not-yet-spliced sibling
        // hole — pendingHoles[pendingStart..] — which would make the final merge self-intersecting).
        // Both bridge endpoints are duplicated, turning outer+hole into one simple polygon.
        private static void SpliceHole(List<Vector2> merged, List<Vector2> hole,
                                       List<List<Vector2>> clean, List<int> pendingHoles, int pendingStart)
        {
            int bestM = -1, bestH = -1; float bestD = float.MaxValue;
            for (int h = 0; h < hole.Count; h++)
                for (int mi = 0; mi < merged.Count; mi++)
                {
                    float d = (hole[h] - merged[mi]).sqrMagnitude;
                    if (d >= bestD) continue;
                    if (BridgeBlocked(hole[h], merged[mi], merged) || BridgeBlocked(hole[h], merged[mi], hole)) continue;
                    bool crossesSibling = false;
                    for (int p = pendingStart; p < pendingHoles.Count && !crossesSibling; p++)
                        crossesSibling = BridgeBlocked(hole[h], merged[mi], clean[pendingHoles[p]]);
                    if (crossesSibling) continue;
                    bestD = d; bestM = mi; bestH = h;
                }
            if (bestM < 0)   // no visible pair (touching/degenerate art) → nearest pair, unchecked (best effort)
            {
                for (int h = 0; h < hole.Count; h++)
                    for (int mi = 0; mi < merged.Count; mi++)
                    {
                        float d = (hole[h] - merged[mi]).sqrMagnitude;
                        if (d < bestD) { bestD = d; bestM = mi; bestH = h; }
                    }
                if (bestM < 0) return;
            }

            // merged[0..bestM], hole[bestH..], hole[..bestH], hole[bestH] again, merged[bestM] again, rest.
            var insert = new List<Vector2>(hole.Count + 2);
            for (int i = 0; i <= hole.Count; i++) insert.Add(hole[(bestH + i) % hole.Count]);   // ends on hole[bestH] duplicate
            insert.Add(merged[bestM]);                                                          // back to the outer (duplicate)
            merged.InsertRange(bestM + 1, insert);
        }

        // True if segment a-b properly crosses any edge of poly (shared endpoints don't count).
        private static bool BridgeBlocked(Vector2 a, Vector2 b, List<Vector2> poly)
        {
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 c = poly[j], d = poly[i];
                if (SamePoint(a, c) || SamePoint(a, d) || SamePoint(b, c) || SamePoint(b, d)) continue;
                float d1 = Cross2D(b - a, c - a);
                float d2 = Cross2D(b - a, d - a);
                float d3 = Cross2D(d - c, a - c);
                float d4 = Cross2D(d - c, b - c);
                if (((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
                    ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f)))
                    return true;
            }
            return false;
        }

        private static bool SamePoint(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-10f;

        // Ear-clips a merged (bridged) simple polygon.  Identical to Triangulate() EXCEPT the containment
        // test skips points coincident with the candidate triangle's corners — the duplicated bridge
        // vertices would otherwise sit exactly ON every neighbouring ear and block all clipping.
        private static void EarClipMerged(List<Vector2> verts, int baseIdx, List<int> outIndices,
                                          UnityEngine.Object context = null)
        {
            int n = verts.Count;
            if (n < 3) return;
            var V = new int[n];
            if (GetSignedArea(verts) > 0f) for (int i = 0; i < n; i++) V[i] = i;
            else                           for (int i = 0; i < n; i++) V[i] = n - 1 - i;

            int nv = n;
            int count = 2 * nv;
            for (int v = nv - 1; nv > 2;)
            {
                if (count-- <= 0) break;
                int u = v;     if (u >= nv) u = 0;
                v = u + 1;     if (v >= nv) v = 0;
                int w = v + 1; if (w >= nv) w = 0;

                Vector2 a = verts[V[u]], b = verts[V[v]], c = verts[V[w]];
                bool ear = Cross2D(b - a, c - a) >= Mathf.Epsilon;
                if (ear)
                {
                    for (int p = 0; p < nv; p++)
                    {
                        if (p == u || p == v || p == w) continue;
                        Vector2 q = verts[V[p]];
                        if (SamePoint(q, a) || SamePoint(q, b) || SamePoint(q, c)) continue;   // bridge duplicates
                        if (PointInTriangle(q, a, b, c)) { ear = false; break; }
                    }
                }
                if (ear)
                {
                    outIndices.Add(baseIdx + V[u]);
                    outIndices.Add(baseIdx + V[v]);
                    outIndices.Add(baseIdx + V[w]);
                    for (int s = v, t = v + 1; t < nv; s++, t++) V[s] = V[t];
                    nv--;
                    count = 2 * nv;
                }
            }

            if (nv > 2 && !s_warnedHoles)
            {
                s_warnedHoles = true;
                Debug.LogWarning($"[Dudy] Fill: a region could not be fully triangulated on "
                    + $"'{(context != null ? context.name : "(unknown shape)")}' — {nv} points were left over. "
                    + "Usually self-intersecting art: an outline that crosses itself, or a hole that pokes "
                    + "outside its outer contour. The fill will be incomplete there.", context);
            }
        }
    }
}
