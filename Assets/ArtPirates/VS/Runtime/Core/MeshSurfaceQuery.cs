using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// EXACT closest-point-on-mesh query, accelerated by a uniform grid.
    ///
    /// Conform previously approximated "nearest surface" by firing 26 raycasts from fixed directions and
    /// keeping the best hit.  That is a QUANTISED answer: the error depends on how the surface happens to sit
    /// relative to those 26 directions, so it varies from sample to sample — which is what made a conformed
    /// line look subtly jagged even on a clean surface, and no amount of downstream smoothing could fix it
    /// (the input itself was noisy).
    ///
    /// This computes the true closest point on the triangle set instead:
    ///   • EXACT      — closed-form point/triangle distance, no directional sampling.
    ///   • CONTINUOUS — the result varies smoothly as the query point moves (except exactly on the medial
    ///                  axis, where two surfaces are genuinely equidistant), so neighbouring samples agree.
    ///   • FULL TOPOLOGY — recesses, bevels and curvature are all preserved; no proxy or hull needed.
    ///   • FASTER     — one grid lookup plus a few triangle tests, versus 26 raycasts per sample.
    ///
    /// Normals are barycentric-interpolated from the mesh's vertex normals when present (falling back to the
    /// face normal), which also makes the per-anchor tangent frames — and therefore the bezier handles —
    /// vary smoothly instead of stepping from facet to facet.
    ///
    /// Everything is stored and queried in the mesh's LOCAL space, so moving/rotating the target costs
    /// nothing (only the query point is transformed).  Assumes roughly uniform scale: under strongly
    /// non-uniform scale the local-space closest point is not exactly the world-space closest point.
    /// </summary>
    public sealed class MeshSurfaceQuery
    {
        private Vector3[] _verts;
        private Vector3[] _norms;          // null when the mesh has no normals
        private int[]     _tris;
        private Bounds    _bounds;         // local-space mesh bounds
        private Vector3   _cell;           // cell size
        private int       _nx, _ny, _nz;
        private List<int>[] _cells;        // triangle indices (t/3) per cell

        // One structure per mesh, shared by every shape conforming to it.
        private static readonly Dictionary<int, MeshSurfaceQuery> s_cache = new Dictionary<int, MeshSurfaceQuery>();

        /// <summary>Cached query for a mesh, or null when the mesh can't be read (Read/Write disabled).</summary>
        public static MeshSurfaceQuery Get(Mesh mesh)
        {
            if (mesh == null) return null;
            int id = mesh.GetInstanceID();
            if (s_cache.TryGetValue(id, out var cached)) return cached;   // may be null = known-unreadable
            MeshSurfaceQuery q = mesh.isReadable ? Build(mesh) : null;
            s_cache[id] = q;
            return q;
        }

        /// <summary>Drop every cached structure (call when meshes are reimported).</summary>
        public static void ClearCache() => s_cache.Clear();

        private static MeshSurfaceQuery Build(Mesh mesh)
        {
            var q = new MeshSurfaceQuery();
            q._verts = mesh.vertices;
            q._tris  = mesh.triangles;
            if (q._verts == null || q._tris == null || q._tris.Length < 3) return null;
            var n = mesh.normals;
            q._norms = (n != null && n.Length == q._verts.Length) ? n : null;

            q._bounds = mesh.bounds;
            int triCount = q._tris.Length / 3;
            // ~cbrt(triCount) cells per axis keeps a handful of triangles per cell.
            int res = Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(triCount, 1f / 3f)), 4, 48);
            q._nx = q._ny = q._nz = res;

            Vector3 size = q._bounds.size;
            q._cell = new Vector3(Mathf.Max(size.x, 1e-4f) / res,
                                  Mathf.Max(size.y, 1e-4f) / res,
                                  Mathf.Max(size.z, 1e-4f) / res);

            q._cells = new List<int>[res * res * res];
            Vector3 min = q._bounds.min;
            for (int t = 0; t < q._tris.Length; t += 3)
            {
                Vector3 a = q._verts[q._tris[t]];
                Vector3 b = q._verts[q._tris[t + 1]];
                Vector3 c = q._verts[q._tris[t + 2]];
                Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)) - min;
                Vector3 hi = Vector3.Max(a, Vector3.Max(b, c)) - min;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(lo.x / q._cell.x), 0, res - 1);
                int x1 = Mathf.Clamp(Mathf.FloorToInt(hi.x / q._cell.x), 0, res - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(lo.y / q._cell.y), 0, res - 1);
                int y1 = Mathf.Clamp(Mathf.FloorToInt(hi.y / q._cell.y), 0, res - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt(lo.z / q._cell.z), 0, res - 1);
                int z1 = Mathf.Clamp(Mathf.FloorToInt(hi.z / q._cell.z), 0, res - 1);
                int tri = t / 3;
                for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                {
                    int idx = (z * res + y) * res + x;
                    (q._cells[idx] ??= new List<int>(4)).Add(tri);
                }
            }
            return q;
        }

        /// <summary>
        /// Closest point on the mesh to <paramref name="p"/> (both in the mesh's LOCAL space).
        /// Searches outward cell-shell by cell-shell and stops as soon as the next shell cannot contain
        /// anything nearer than the best found so far, so it stays exact while touching few triangles.
        /// </summary>
        public bool ClosestPoint(Vector3 p, out Vector3 point, out Vector3 normal,
                                 float maxDist = float.MaxValue)
            => ClosestPoint(p, out point, out normal, out _, maxDist);

        /// <summary>
        /// As above, but also reports WHICH triangle the closest point lies on (index into the mesh's
        /// triangle list / 3).  Needed to walk a curve across the surface: a path is only well defined once
        /// you know the face you are standing on and can step to its neighbour.
        /// Additive — the 3-argument overload above is unchanged and still the common path.
        /// </summary>
        public bool ClosestPoint(Vector3 p, out Vector3 point, out Vector3 normal, out int triIndex,
                                 float maxDist = float.MaxValue)
        {
            point = p; normal = Vector3.up; triIndex = -1;
            if (_cells == null) return false;

            Vector3 rel = p - _bounds.min;
            int cx = Mathf.Clamp(Mathf.FloorToInt(rel.x / _cell.x), 0, _nx - 1);
            int cy = Mathf.Clamp(Mathf.FloorToInt(rel.y / _cell.y), 0, _ny - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt(rel.z / _cell.z), 0, _nz - 1);

            // maxDist bounds the search: conform samples sit near the surface, so a query that finds nothing
            // close should give up rather than sweep the whole grid.
            float bestSq = (maxDist < float.MaxValue) ? maxDist * maxDist : float.MaxValue;
            Vector3 bp = p, bn = Vector3.up;
            int bt = -1;
            bool found = false;
            float minCell = Mathf.Min(_cell.x, Mathf.Min(_cell.y, _cell.z));
            int maxRing = Mathf.Max(_nx, Mathf.Max(_ny, _nz));

            // Tests one cell's triangles against p.
            void TestCell(int x, int y, int z)
            {
                if (x < 0 || x >= _nx || y < 0 || y >= _ny || z < 0 || z >= _nz) return;
                var cell = _cells[(z * _ny + y) * _nx + x];
                if (cell == null) return;
                for (int i = 0; i < cell.Count; i++)
                {
                    int t = cell[i] * 3;
                    Vector3 a = _verts[_tris[t]], b = _verts[_tris[t + 1]], c = _verts[_tris[t + 2]];
                    Vector3 cp = ClosestPtPointTriangle(p, a, b, c, out float u, out float v, out float w);
                    float dsq = (cp - p).sqrMagnitude;
                    if (dsq >= bestSq) continue;
                    bestSq = dsq; bp = cp; bt = cell[i]; found = true;
                    if (_norms != null)
                    {
                        Vector3 nn = u * _norms[_tris[t]] + v * _norms[_tris[t + 1]] + w * _norms[_tris[t + 2]];
                        bn = nn.sqrMagnitude > 1e-12f ? nn.normalized : Vector3.Cross(b - a, c - a).normalized;
                    }
                    else bn = Vector3.Cross(b - a, c - a).normalized;
                }
            }

            for (int ring = 0; ring <= maxRing; ring++)
            {
                // Nothing in this shell or beyond can beat what we already have.
                float shellMin = (ring - 1) * minCell;
                if (found && shellMin > 0f && shellMin * shellMin > bestSq) break;
                // Whole shell is outside the grid — no larger ring can contain anything either.
                if (ring > 0 &&
                    cx - ring < 0 && cx + ring >= _nx &&
                    cy - ring < 0 && cy + ring >= _ny &&
                    cz - ring < 0 && cz + ring >= _nz)
                { if (found) break; }

                if (ring == 0) { TestCell(cx, cy, cz); continue; }

                // Visit ONLY the shell.  Iterating the full box and skipping the interior (what this did
                // before) costs O(res^3) per ring — with ~450 samples that hung the editor outright.
                int x0 = cx - ring, x1 = cx + ring;
                int y0 = cy - ring, y1 = cy + ring;
                int z0 = cz - ring, z1 = cz + ring;

                for (int x = x0; x <= x1; x++)
                {
                    bool xEdge = (x == x0 || x == x1);
                    for (int y = y0; y <= y1; y++)
                    {
                        bool yEdge = (y == y0 || y == y1);
                        if (!xEdge && !yEdge) { TestCell(x, y, z0); TestCell(x, y, z1); }   // z faces only
                        else for (int z = z0; z <= z1; z++) TestCell(x, y, z);
                    }
                }
            }

            if (found) { point = bp; normal = bn; triIndex = bt; }
            return found;
        }

        /// <summary>Closest point on triangle abc to p, with its barycentric coordinates
        /// (Ericson, Real-Time Collision Detection).</summary>
        private static Vector3 ClosestPtPointTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c,
                                                      out float u, out float v, out float w)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { u = 1f; v = 0f; w = 0f; return a; }

            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { u = 0f; v = 1f; w = 0f; return b; }

            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                float t = d1 / (d1 - d3);
                u = 1f - t; v = t; w = 0f; return a + t * ab;
            }

            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { u = 0f; v = 0f; w = 1f; return c; }

            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                float t = d2 / (d2 - d6);
                u = 1f - t; v = 0f; w = t; return a + t * ac;
            }

            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
            {
                float t = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                u = 0f; v = 1f - t; w = t; return b + t * (c - b);
            }

            float denom = 1f / (va + vb + vc);
            float vv = vb * denom, ww = vc * denom;
            u = 1f - vv - ww; v = vv; w = ww;
            return a + ab * vv + ac * ww;
        }
    }
}
