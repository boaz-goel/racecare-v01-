using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Generates filled and stroke meshes from VectorShape data.
    /// Used by MeshRenderer, MaskableGraphic, and ParticleSystem adapters.
    /// </summary>
    public static class VectorMeshGenerator
    {
        private static readonly List<Vector2> s_polyBuf = new List<Vector2>(256);
        private static readonly List<Vector3> s_polyBufZ = new List<Vector3>(256);
        private static readonly List<int> s_triBuf = new List<int>(768);
        private static readonly List<Vector3> s_vertBuf = new List<Vector3>(256);
        private static readonly List<Vector2> s_uvBuf = new List<Vector2>(256);
        private static readonly List<float> s_lengthBuf = new List<float>(256);

        #region Allocating API (for one-off generation: SpriteGenerator, TextureGenerator)

        public static Mesh GenerateFilled(VectorShape shape)
        {
            var polyline = PolylineGenerator.Generate(shape);
            return GenerateFilledFromPolyline(polyline);
        }

        public static Mesh GenerateFilledFromPolyline(List<Vector2> polyline)
        {
            var mesh = new Mesh { name = "VectorShape" };

            if (polyline.Count < 3) return mesh;

            if (polyline.Count > 1 &&
                Vector2.Distance(polyline[0], polyline[polyline.Count - 1]) < 0.001f)
                polyline.RemoveAt(polyline.Count - 1);

            if (polyline.Count < 3) return mesh;

            var triangles = EarClipTriangulator.Triangulate(polyline);
            if (triangles.Count < 3) return mesh;

            var vertices = new Vector3[polyline.Count];
            var uv = new Vector2[polyline.Count];

            Vector2 min = polyline[0], max = polyline[0];
            for (int i = 1; i < polyline.Count; i++)
            {
                min = Vector2.Min(min, polyline[i]);
                max = Vector2.Max(max, polyline[i]);
            }

            Vector2 size = max - min;
            if (size.x < 0.0001f) size.x = 1f;
            if (size.y < 0.0001f) size.y = 1f;

            for (int i = 0; i < polyline.Count; i++)
            {
                vertices[i] = new Vector3(polyline[i].x, polyline[i].y, 0f);
                uv[i] = new Vector2(
                    (polyline[i].x - min.x) / size.x,
                    (polyline[i].y - min.y) / size.y
                );
            }

            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            return mesh;
        }

        public static Mesh GenerateStroke(VectorShape shape, float width)
        {
            var polyline = PolylineGenerator.Generate(shape);
            return GenerateStrokeFromPolyline(polyline, width, shape.IsClosed);
        }

        public static Mesh GenerateStrokeFromPolyline(List<Vector2> polyline, float width, bool closed)
        {
            var mesh = new Mesh { name = "VectorShapeStroke" };

            if (polyline.Count < 2) return mesh;

            float halfWidth = width * 0.5f;
            int count = polyline.Count;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            float totalLength = 0f;
            var lengths = new List<float> { 0f };
            for (int i = 1; i < count; i++)
            {
                totalLength += Vector2.Distance(polyline[i - 1], polyline[i]);
                lengths.Add(totalLength);
            }
            if (totalLength < 0.0001f) totalLength = 1f;

            for (int i = 0; i < count; i++)
            {
                Vector2 normal = ComputeNormal(polyline, i, count, closed);

                float u = lengths[i] / totalLength;
                vertices.Add(new Vector3(
                    polyline[i].x + normal.x * halfWidth,
                    polyline[i].y + normal.y * halfWidth, 0f));
                vertices.Add(new Vector3(
                    polyline[i].x - normal.x * halfWidth,
                    polyline[i].y - normal.y * halfWidth, 0f));

                uvs.Add(new Vector2(u, 1f));
                uvs.Add(new Vector2(u, 0f));
            }

            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % count;
                int i0 = i * 2, i1 = i * 2 + 1;
                int i2 = next * 2, i3 = next * 2 + 1;

                triangles.Add(i0); triangles.Add(i2); triangles.Add(i1);
                triangles.Add(i1); triangles.Add(i2); triangles.Add(i3);
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            return mesh;
        }

        #endregion

        #region Zero-alloc API (for runtime components that reuse meshes)

        // Reusable empty triangle array — used to clear index data without calling mesh.Clear().
        private static readonly int[] s_emptyTris = new int[0];

        public static void FillMeshFilled(Mesh mesh, VectorShape shape)
        {
            PolylineGenerator.Generate(shape, s_polyBuf);
            FillMeshFilledInternal(mesh, s_polyBuf);
        }

        public static void FillMeshStroke(Mesh mesh, VectorShape shape, float width)
        {
            PolylineGenerator.Generate(shape, s_polyBuf);
            FillMeshStrokeInternal(mesh, s_polyBuf, width, shape.IsClosed);
        }

        private static void FillMeshFilledInternal(Mesh mesh, List<Vector2> polyline)
        {
            if (polyline.Count < 3) { mesh.Clear(); return; }

            if (polyline.Count > 1 &&
                Vector2.Distance(polyline[0], polyline[polyline.Count - 1]) < 0.001f)
                polyline.RemoveAt(polyline.Count - 1);

            if (polyline.Count < 3) { mesh.Clear(); return; }

            EarClipTriangulator.Triangulate(polyline, s_triBuf);
            if (s_triBuf.Count < 3) { mesh.Clear(); return; }

            Vector2 min = polyline[0], max = polyline[0];
            for (int i = 1; i < polyline.Count; i++)
            {
                min = Vector2.Min(min, polyline[i]);
                max = Vector2.Max(max, polyline[i]);
            }

            Vector2 size = max - min;
            if (size.x < 0.0001f) size.x = 1f;
            if (size.y < 0.0001f) size.y = 1f;

            s_vertBuf.Clear();
            s_uvBuf.Clear();
            for (int i = 0; i < polyline.Count; i++)
            {
                s_vertBuf.Add(new Vector3(polyline[i].x, polyline[i].y, 0f));
                s_uvBuf.Add(new Vector2(
                    (polyline[i].x - min.x) / size.x,
                    (polyline[i].y - min.y) / size.y));
            }

            // Avoid mesh.Clear() when the mesh already has vertex data — calling Clear()
            // makes vertexCount temporarily 0, which causes Unity's ParticleSystem Shape
            // Module to log "Mesh used in PS Shape Module is not valid" warnings whenever
            // this mesh is also used as a PS emission shape.
            //
            // Instead: if vertex count is shrinking, first clear only the triangle indices
            // (keeping vertices intact so the mesh stays "valid"), then resize vertices,
            // then set the final triangles.  Growing or equal counts need no pre-clear.
            if (mesh.vertexCount == 0)
            {
                // Fresh mesh — a full Clear is safe (PS Shape Module wasn't watching it yet).
                mesh.Clear();
            }
            else if (mesh.vertexCount > s_vertBuf.Count)
            {
                // Vertex count shrinking: clear triangles first so SetVertices won't leave
                // stale out-of-bounds index references behind.
                mesh.SetTriangles(s_emptyTris, 0);
            }

            mesh.SetVertices(s_vertBuf);
            mesh.SetUVs(0, s_uvBuf);
            mesh.SetTriangles(s_triBuf, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static void FillMeshStrokeInternal(Mesh mesh, List<Vector2> polyline, float width, bool closed)
        {
            if (polyline.Count < 2) { mesh.Clear(); return; }

            float halfWidth = width * 0.5f;
            int count = polyline.Count;

            s_lengthBuf.Clear();
            s_lengthBuf.Add(0f);
            float totalLength = 0f;
            for (int i = 1; i < count; i++)
            {
                totalLength += Vector2.Distance(polyline[i - 1], polyline[i]);
                s_lengthBuf.Add(totalLength);
            }
            if (totalLength < 0.0001f) totalLength = 1f;

            s_vertBuf.Clear();
            s_uvBuf.Clear();
            for (int i = 0; i < count; i++)
            {
                Vector2 normal = ComputeNormal(polyline, i, count, closed);
                float u = s_lengthBuf[i] / totalLength;

                s_vertBuf.Add(new Vector3(
                    polyline[i].x + normal.x * halfWidth,
                    polyline[i].y + normal.y * halfWidth, 0f));
                s_vertBuf.Add(new Vector3(
                    polyline[i].x - normal.x * halfWidth,
                    polyline[i].y - normal.y * halfWidth, 0f));

                s_uvBuf.Add(new Vector2(u, 1f));
                s_uvBuf.Add(new Vector2(u, 0f));
            }

            s_triBuf.Clear();
            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % count;
                int i0 = i * 2, i1 = i * 2 + 1;
                int i2 = next * 2, i3 = next * 2 + 1;

                s_triBuf.Add(i0); s_triBuf.Add(i2); s_triBuf.Add(i1);
                s_triBuf.Add(i1); s_triBuf.Add(i2); s_triBuf.Add(i3);
            }

            // Same Clear-avoidance strategy as FillMeshFilledInternal (see comment there).
            if (mesh.vertexCount == 0)
                mesh.Clear();
            else if (mesh.vertexCount > s_vertBuf.Count)
                mesh.SetTriangles(s_emptyTris, 0);

            mesh.SetVertices(s_vertBuf);
            mesh.SetUVs(0, s_uvBuf);
            mesh.SetTriangles(s_triBuf, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        #endregion

        #region Z-aware API (for non-UI outputs: Renderer, Line, Particle)

        public static void FillMeshFilledZ(Mesh mesh, VectorShape shape)
        {
            PolylineGenerator.GenerateWithZ(shape, s_polyBufZ);
            FillMeshFilledInternalZ(mesh, s_polyBufZ);
        }

        public static void FillMeshStrokeZ(Mesh mesh, VectorShape shape, float width)
        {
            PolylineGenerator.GenerateWithZ(shape, s_polyBufZ);
            FillMeshStrokeInternalZ(mesh, s_polyBufZ, width, shape.IsClosed);
        }

        private static void FillMeshFilledInternalZ(Mesh mesh, List<Vector3> polyline3d)
        {
            if (polyline3d.Count < 3) { mesh.Clear(); return; }

            // Extract XY for ear-clip triangulation (2D algorithm).
            s_polyBuf.Clear();
            int vertCount = polyline3d.Count;

            // Trim duplicate closing vertex.
            if (vertCount > 1 &&
                Vector2.Distance(
                    new Vector2(polyline3d[0].x, polyline3d[0].y),
                    new Vector2(polyline3d[vertCount - 1].x, polyline3d[vertCount - 1].y)) < 0.001f)
            {
                vertCount--;
            }

            if (vertCount < 3) { mesh.Clear(); return; }

            for (int i = 0; i < vertCount; i++)
                s_polyBuf.Add(new Vector2(polyline3d[i].x, polyline3d[i].y));

            EarClipTriangulator.Triangulate(s_polyBuf, s_triBuf);
            if (s_triBuf.Count < 3) { mesh.Clear(); return; }

            Vector2 min = s_polyBuf[0], max = s_polyBuf[0];
            for (int i = 1; i < s_polyBuf.Count; i++)
            {
                min = Vector2.Min(min, s_polyBuf[i]);
                max = Vector2.Max(max, s_polyBuf[i]);
            }

            Vector2 size = max - min;
            if (size.x < 0.0001f) size.x = 1f;
            if (size.y < 0.0001f) size.y = 1f;

            s_vertBuf.Clear();
            s_uvBuf.Clear();
            for (int i = 0; i < vertCount; i++)
            {
                s_vertBuf.Add(polyline3d[i]);
                s_uvBuf.Add(new Vector2(
                    (polyline3d[i].x - min.x) / size.x,
                    (polyline3d[i].y - min.y) / size.y));
            }

            if (mesh.vertexCount == 0)
                mesh.Clear();
            else if (mesh.vertexCount > s_vertBuf.Count)
                mesh.SetTriangles(s_emptyTris, 0);

            mesh.SetVertices(s_vertBuf);
            mesh.SetUVs(0, s_uvBuf);
            mesh.SetTriangles(s_triBuf, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static void FillMeshStrokeInternalZ(Mesh mesh, List<Vector3> polyline3d, float width, bool closed)
        {
            if (polyline3d.Count < 2) { mesh.Clear(); return; }

            // Extract XY for normal computation.
            s_polyBuf.Clear();
            for (int i = 0; i < polyline3d.Count; i++)
                s_polyBuf.Add(new Vector2(polyline3d[i].x, polyline3d[i].y));

            float halfWidth = width * 0.5f;
            int count = polyline3d.Count;

            s_lengthBuf.Clear();
            s_lengthBuf.Add(0f);
            float totalLength = 0f;
            for (int i = 1; i < count; i++)
            {
                totalLength += Vector2.Distance(s_polyBuf[i - 1], s_polyBuf[i]);
                s_lengthBuf.Add(totalLength);
            }
            if (totalLength < 0.0001f) totalLength = 1f;

            s_vertBuf.Clear();
            s_uvBuf.Clear();
            for (int i = 0; i < count; i++)
            {
                Vector2 normal = ComputeNormal(s_polyBuf, i, count, closed);
                float u = s_lengthBuf[i] / totalLength;
                float z = polyline3d[i].z;

                s_vertBuf.Add(new Vector3(
                    s_polyBuf[i].x + normal.x * halfWidth,
                    s_polyBuf[i].y + normal.y * halfWidth, z));
                s_vertBuf.Add(new Vector3(
                    s_polyBuf[i].x - normal.x * halfWidth,
                    s_polyBuf[i].y - normal.y * halfWidth, z));

                s_uvBuf.Add(new Vector2(u, 1f));
                s_uvBuf.Add(new Vector2(u, 0f));
            }

            s_triBuf.Clear();
            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % count;
                int i0 = i * 2, i1 = i * 2 + 1;
                int i2 = next * 2, i3 = next * 2 + 1;

                s_triBuf.Add(i0); s_triBuf.Add(i2); s_triBuf.Add(i1);
                s_triBuf.Add(i1); s_triBuf.Add(i2); s_triBuf.Add(i3);
            }

            if (mesh.vertexCount == 0)
                mesh.Clear();
            else if (mesh.vertexCount > s_vertBuf.Count)
                mesh.SetTriangles(s_emptyTris, 0);

            mesh.SetVertices(s_vertBuf);
            mesh.SetUVs(0, s_uvBuf);
            mesh.SetTriangles(s_triBuf, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        #endregion

        private static Vector2 ComputeNormal(List<Vector2> polyline, int i, int count, bool closed)
        {
            if (i == 0)
            {
                Vector2 dir = (polyline[1] - polyline[0]).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x);
                if (closed)
                {
                    Vector2 prevDir = (polyline[0] - polyline[count - 1]).normalized;
                    n = (n + new Vector2(-prevDir.y, prevDir.x)).normalized;
                }
                return n;
            }

            if (i == count - 1)
            {
                Vector2 dir = (polyline[i] - polyline[i - 1]).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x);
                if (closed)
                {
                    Vector2 nextDir = (polyline[0] - polyline[i]).normalized;
                    n = (n + new Vector2(-nextDir.y, nextDir.x)).normalized;
                }
                return n;
            }

            Vector2 dir1 = (polyline[i] - polyline[i - 1]).normalized;
            Vector2 dir2 = (polyline[i + 1] - polyline[i]).normalized;
            return (new Vector2(-dir1.y, dir1.x) + new Vector2(-dir2.y, dir2.x)).normalized;
        }
    }
}
