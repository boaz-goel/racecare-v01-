using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Cheap primitives, because Unity's are not.
    ///
    /// A default Sphere is ~760 triangles and a default Cylinder ~80. An arm carries
    /// seventeen spheres, so six arms cost 86,568 triangles — and forty would be 650k
    /// against a 300k budget. At the scale these are seen, a 10-sided tube and a
    /// 42-triangle ball are indistinguishable from the smooth ones, and they are an
    /// order of magnitude cheaper.
    ///
    /// Meshes are cached and shared, so a hundred arms reference two mesh assets.
    /// </summary>
    public static class LowPoly
    {
        private static Mesh _tube, _ball;

        /// <summary>Unit tube, radius 0.5, height 1, centred — matches Unity's Cylinder
        /// convention except that Unity's is height 2. 10 sides, 40 triangles.</summary>
        public static Mesh Tube()
        {
            if (_tube != null) return _tube;
            const int sides = 10;
            var v = new Vector3[sides * 2 + 2];
            var t = new int[sides * 12];
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                v[i] = d + Vector3.down * 0.5f;
                v[i + sides] = d + Vector3.up * 0.5f;
            }
            v[sides * 2] = Vector3.down * 0.5f;
            v[sides * 2 + 1] = Vector3.up * 0.5f;

            int k = 0;
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                t[k++] = i; t[k++] = i + sides; t[k++] = n + sides;
                t[k++] = i; t[k++] = n + sides; t[k++] = n;
                t[k++] = sides * 2; t[k++] = n; t[k++] = i;                 // bottom cap
                t[k++] = sides * 2 + 1; t[k++] = i + sides; t[k++] = n + sides; // top cap
            }
            _tube = new Mesh { name = "LP_Tube" };
            _tube.vertices = v; _tube.triangles = t;
            _tube.RecalculateNormals(); _tube.RecalculateBounds();
            return _tube;
        }

        /// <summary>Unit ball, radius 0.5. Octahedron subdivided once — 32 triangles.</summary>
        public static Mesh Ball()
        {
            if (_ball != null) return _ball;
            var baseV = new[]
            {
                Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back
            };
            var faces = new[]
            {
                (0,2,4),(0,4,3),(0,3,5),(0,5,2),
                (1,4,2),(1,3,4),(1,5,3),(1,2,5)
            };
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            foreach (var f in faces)
            {
                Vector3 a = baseV[f.Item1], b = baseV[f.Item2], c = baseV[f.Item3];
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                void Tri(Vector3 p, Vector3 q, Vector3 r)
                {
                    int i = verts.Count;
                    verts.Add(p * 0.5f); verts.Add(q * 0.5f); verts.Add(r * 0.5f);
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                }
                Tri(a, ab, ca); Tri(ab, b, bc); Tri(ca, bc, c); Tri(ab, bc, ca);
            }
            _ball = new Mesh { name = "LP_Ball" };
            _ball.SetVertices(verts); _ball.SetTriangles(tris, 0);
            _ball.RecalculateNormals(); _ball.RecalculateBounds();
            return _ball;
        }
    }
}
