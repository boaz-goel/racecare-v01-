using System.Collections.Generic;
using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Flat XZ loop ribbon — always world-up, no Frenet flips. Use for any closed test/race loop.
    /// </summary>
    public static class FlatLoopTrackMesh
    {
        public struct Point
        {
            public Vector3 Center;
            public Vector3 Tangent;
            public Vector3 Right;
            public float Distance;
            /// <summary>COSMETICS §7: roll of the road surface around the tangent, degrees.
            /// Positive banks the OUTER (right) edge up. 0 = flat (default).</summary>
            public float BankDeg;
            /// <summary>Road width multiplier (banked sections widen; default 1).</summary>
            public float WidthScale;

            /// <summary>Lateral axis with banking applied.</summary>
            public Vector3 BankedRight => BankDeg == 0f ? Right
                : Quaternion.AngleAxis(-BankDeg, Tangent) * Right;
            /// <summary>Surface normal with banking applied.</summary>
            public Vector3 BankedUp => BankDeg == 0f ? Vector3.up
                : Quaternion.AngleAxis(-BankDeg, Tangent) * Vector3.up;
            public float Width01 => WidthScale <= 0f ? 1f : WidthScale;
        }

        /// <summary>
        /// COSMETICS §7 — bank a stretch of the lap (startFrac..endFrac of total distance)
        /// up to maxBankDeg, easing in/out. The road angle changes, NOT the terrain: the
        /// centerline also lifts by sin(bank)·halfWidth so the inner edge stays at grade
        /// (a banked bowl, not a trench). Banked sections widen per the spec.
        /// </summary>
        public static void ApplyBankingZone(Point[] points, float startFrac, float endFrac,
            float maxBankDeg, float widthBoost, float roadHalfWidth)
        {
            if (points == null || points.Length < 3) return;
            float lap = points[points.Length - 1].Distance;
            if (lap < 1f) return;

            for (int i = 0; i < points.Length; i++)
            {
                float f = points[i].Distance / lap;
                if (f < startFrac || f > endFrac) continue;
                // smooth 0→1→0 across the zone
                float z = Mathf.InverseLerp(startFrac, endFrac, f);
                float ramp = Mathf.SmoothStep(0f, 1f, Mathf.Min(z, 1f - z) * 2f);

                var p = points[i];
                p.BankDeg = maxBankDeg * ramp;
                p.WidthScale = 1f + widthBoost * ramp;
                p.Center += Vector3.up *
                    (Mathf.Sin(Mathf.Abs(p.BankDeg) * Mathf.Deg2Rad) * roadHalfWidth * p.WidthScale);
                points[i] = p;
            }
        }

        public static Point[] BuildPoints(Vector3[] closedPolyline, int subdivisionsPerEdge, bool allow3D = true)
        {
            if (closedPolyline == null || closedPolyline.Length < 4)
                return System.Array.Empty<Point>();

            int unique = closedPolyline.Length - 1;
            subdivisionsPerEdge = Mathf.Max(1, subdivisionsPerEdge);

            var list = new List<Point>(unique * subdivisionsPerEdge);
            float distance = 0f;
            Vector3 prevRight = Vector3.right;
            Vector3 prevUp = Vector3.up;

            for (int edge = 0; edge < unique; edge++)
            {
                int nextEdge = (edge + 1) % unique;
                Vector3 a = closedPolyline[edge];
                Vector3 b = closedPolyline[nextEdge];

                for (int s = 0; s < subdivisionsPerEdge; s++)
                {
                    float t = s / (float)subdivisionsPerEdge;
                    Vector3 p = Vector3.Lerp(a, b, t);

                    int prevIdx = edge;
                    int nextIdx = nextEdge;
                    if (s == 0 && edge > 0)
                        prevIdx = edge - 1;
                    if (s > 0)
                        prevIdx = edge;

                    Vector3 pPrev = closedPolyline[(prevIdx + unique) % unique];
                    Vector3 pNext = closedPolyline[(nextIdx + unique) % unique];
                    if (s > 0)
                        pPrev = Vector3.Lerp(closedPolyline[edge], closedPolyline[nextEdge], (s - 1) / (float)subdivisionsPerEdge);
                    if (s < subdivisionsPerEdge - 1)
                        pNext = Vector3.Lerp(closedPolyline[edge], closedPolyline[nextEdge], (s + 1) / (float)subdivisionsPerEdge);

                    Vector3 tangent = (pNext - pPrev);

                    // Allow 3D tangents for elevation support (allow3D=true)
                    // Fallback to flat if 3D is disabled
                    if (!allow3D)
                    {
                        tangent.y = 0f;
                    }

                    if (tangent.sqrMagnitude < 0.0001f)
                        tangent = (b - a);

                    // Only flatten fallback tangent if not allowing 3D
                    if (!allow3D)
                        tangent.y = 0f;

                    tangent.Normalize();

                    // For 3D tracks, compute Frenet frame (right perpendicular to tangent in horizontal plane)
                    Vector3 right;
                    Vector3 up;

                    if (allow3D && tangent.y != 0f)
                    {
                        // 3D case: use Frenet-like frame
                        // Right is perpendicular to tangent in the horizontal plane
                        Vector3 horizontal = new Vector3(tangent.x, 0f, tangent.z).normalized;
                        if (horizontal.sqrMagnitude < 0.0001f)
                        {
                            // Nearly vertical (helicopter-like), use previous frame
                            right = prevRight;
                            up = prevUp;
                        }
                        else
                        {
                            right = Vector3.Cross(Vector3.up, horizontal).normalized;
                            up = Vector3.Cross(tangent, right).normalized;
                        }
                    }
                    else
                    {
                        // Flat case: original logic
                        right = Vector3.Cross(Vector3.up, tangent);
                        if (right.sqrMagnitude < 0.0001f)
                            right = prevRight;
                        right.Normalize();
                        up = Vector3.up;
                    }

                    if (list.Count > 0 && Vector3.Dot(right, prevRight) < 0f)
                        right = -right;

                    if (list.Count > 0)
                        distance += Vector3.Distance(list[list.Count - 1].Center, p);

                    list.Add(new Point
                    {
                        Center = p,
                        Tangent = tangent,
                        Right = right,
                        Distance = distance
                    });
                    prevRight = right;
                    prevUp = up;
                }
            }

            return list.ToArray();
        }

        /// <summary>Remove duplicate closure point so closed mesh does not fold at start/finish.</summary>
        public static Point[] DeduplicateClosedPoints(Point[] points)
        {
            if (points == null || points.Length < 4) return points;
            if (Vector3.Distance(points[0].Center, points[points.Length - 1].Center) > 0.05f)
                return points;

            var trimmed = new Point[points.Length - 1];
            System.Array.Copy(points, trimmed, trimmed.Length);
            return trimmed;
        }

        /// <summary>Shift centerline to local space around centroid; returns world offset for track root.</summary>
        public static Vector3 RecenterPoints(ref Point[] points)
        {
            if (points == null || points.Length == 0) return Vector3.zero;

            float cx = 0f, cz = 0f;
            foreach (var p in points)
            {
                cx += p.Center.x;
                cz += p.Center.z;
            }
            cx /= points.Length;
            cz /= points.Length;
            var offset = new Vector3(cx, 0f, cz);

            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                p.Center -= offset;
                points[i] = p;
            }
            return offset;
        }

        /// <summary>Ribbon between two lateral offsets from centerline (side -1 = left, +1 = right).</summary>
        public static Mesh BuildSideStripMesh(Point[] points, float innerOffset, float outerOffset, int side,
            float lift, bool closed)
        {
            if (points == null || points.Length < 3)
                return null;

            int n = points.Length;
            int segCount = closed ? n : n - 1;
            float sign = side < 0 ? -1f : 1f;
            float lo = Mathf.Min(innerOffset, outerOffset);
            float hi = Mathf.Max(innerOffset, outerOffset);

            var vertices = new Vector3[n * 2];
            var normals = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var triangles = new int[segCount * 6];

            for (int i = 0; i < n; i++)
            {
                var pt = points[i];
                // §7 banking: side strips (kerbs/paint/shoulders) follow the banked
                // road plane, offsets scaled with the widened section.
                Vector3 right = pt.BankedRight;
                Vector3 up = pt.BankedUp;
                float w = pt.Width01;
                Vector3 c = pt.Center + up * lift;
                int v = i * 2;
                vertices[v] = c + right * (sign * lo * w);
                vertices[v + 1] = c + right * (sign * hi * w);
                normals[v] = up;
                normals[v + 1] = up;
                uvs[v] = new Vector2(0f, pt.Distance * 0.04f);
                uvs[v + 1] = new Vector2(1f, pt.Distance * 0.04f);
            }

            // Side −1 mirrors the vertex order across the centerline, which flips the winding:
            // without this, every LEFT-side strip faces DOWN — invisible AND missed by the
            // wheels' ground raycasts (backface queries are off). Flip the triangle order so
            // both sides always face up.
            bool mirrored = side < 0;
            int ti = 0;
            for (int i = 0; i < segCount; i++)
            {
                int next = closed ? (i + 1) % n : i + 1;
                int v0 = i * 2;
                int v1 = v0 + 1;
                int v2 = next * 2;
                int v3 = v2 + 1;

                if (mirrored)
                {
                    triangles[ti++] = v0;
                    triangles[ti++] = v1;
                    triangles[ti++] = v2;
                    triangles[ti++] = v1;
                    triangles[ti++] = v3;
                    triangles[ti++] = v2;
                }
                else
                {
                    triangles[ti++] = v0;
                    triangles[ti++] = v2;
                    triangles[ti++] = v1;
                    triangles[ti++] = v1;
                    triangles[ti++] = v2;
                    triangles[ti++] = v3;
                }
            }

            var mesh = new Mesh { name = "FlatLoopSideStrip" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CombineMeshes(Mesh a, Mesh b)
        {
            if (a == null) return b;
            if (b == null) return a;

            var combined = new Mesh { name = a.name + "_Combined" };
            combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            int vOff = a.vertexCount;
            var verts = new List<Vector3>(a.vertices);
            verts.AddRange(b.vertices);
            var norms = new List<Vector3>(a.normals);
            if (b.normals != null && b.normals.Length > 0)
                norms.AddRange(b.normals);
            var tris = new List<int>(a.triangles);
            foreach (int t in b.triangles)
                tris.Add(t + vOff);

            combined.SetVertices(verts);
            if (norms.Count == verts.Count)
                combined.SetNormals(norms);
            combined.SetTriangles(tris, 0);
            combined.RecalculateBounds();
            return combined;
        }

        public static Mesh BuildRoadMesh(Point[] points, float roadWidth, float lift, bool closed)
        {
            if (points == null || points.Length < 3)
                return null;

            int n = points.Length;
            int segCount = closed ? n : n - 1;
            float half = roadWidth * 0.5f;

            var vertices = new Vector3[n * 2];
            var normals = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var triangles = new int[segCount * 6];

            for (int i = 0; i < n; i++)
            {
                var pt = points[i];
                // §7 banking: the road plane rolls around the tangent and widens.
                Vector3 right = pt.BankedRight;
                Vector3 up = pt.BankedUp;
                float w = half * pt.Width01;
                Vector3 c = pt.Center + up * lift;
                int v = i * 2;
                vertices[v] = c - right * w;
                vertices[v + 1] = c + right * w;
                normals[v] = up;
                normals[v + 1] = up;
                uvs[v] = new Vector2(0f, pt.Distance * 0.04f);
                uvs[v + 1] = new Vector2(1f, pt.Distance * 0.04f);
            }

            int ti = 0;
            for (int i = 0; i < segCount; i++)
            {
                int next = closed ? (i + 1) % n : i + 1;
                int v0 = i * 2;
                int v1 = v0 + 1;
                int v2 = next * 2;
                int v3 = v2 + 1;

                // WINDING IS SACRED: (v0,v2,v1),(v1,v2,v3) faces UP. A stray edit
                // flipped this — the road rendered facing DOWN, so from above it was
                // backface-culled: invisible road, "floating" markings, wheels falling
                // through. Every track built during that window was broken.
                triangles[ti++] = v0;
                triangles[ti++] = v2;
                triangles[ti++] = v1;
                triangles[ti++] = v1;
                triangles[ti++] = v2;
                triangles[ti++] = v3;
            }

            // SELF-CHECK: if the first triangle's winding normal opposes the stored up
            // normal, the winding got flipped by an edit — flip every triangle back.
            // A downward-facing road is invisible from above and breaks wheel raycasts.
            if (triangles.Length >= 3)
            {
                Vector3 wn = Vector3.Cross(
                    vertices[triangles[1]] - vertices[triangles[0]],
                    vertices[triangles[2]] - vertices[triangles[0]]);
                if (Vector3.Dot(wn, normals[triangles[0]]) < 0f)
                {
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        int tmp = triangles[t + 1];
                        triangles[t + 1] = triangles[t + 2];
                        triangles[t + 2] = tmp;
                    }
                    Debug.LogWarning("[TRACK] Road winding was inverted — auto-corrected to face UP.");
                }
            }

            var mesh = new Mesh { name = "FlatLoopRoad" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static SkillCircuitSpline.Sample[] ToSamples(Point[] points, bool closed)
        {
            if (points == null || points.Length == 0)
                return System.Array.Empty<SkillCircuitSpline.Sample>();

            int extra = closed ? 1 : 0;
            var samples = new SkillCircuitSpline.Sample[points.Length + extra];
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                samples[i] = new SkillCircuitSpline.Sample
                {
                    Center = p.Center,
                    Tangent = p.Tangent,
                    Right = p.BankedRight, // §7: bots/gates follow the banked plane
                    Up = p.BankedUp,
                    Distance = p.Distance,
                    Radius = 9999f,
                    CeilSpeed = 83.33f
                };
            }

            if (closed && points.Length > 0)
            {
                float lap = points[points.Length - 1].Distance +
                            Vector3.Distance(points[points.Length - 1].Center, points[0].Center);
                samples[samples.Length - 1] = samples[0];
                samples[samples.Length - 1].Distance = lap;
            }

            return samples;
        }
    }
}
