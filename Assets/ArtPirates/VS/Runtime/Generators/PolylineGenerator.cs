using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Evaluates a VectorShape's bezier segments into a polyline (list of Vector2 points).
    /// Used by LineRenderer, PolygonCollider2D, EdgeCollider2D, and SpriteShapeRenderer adapters.
    /// </summary>
    public static class PolylineGenerator
    {
        public static List<Vector2> Generate(VectorShape shape)
        {
            var polyline = new List<Vector2>();
            Generate(shape, polyline);
            return polyline;
        }

        public static void Generate(VectorShape shape, List<Vector2> result)
        {
            result.Clear();
            if (shape == null || shape.PointCount < 2) return;

            for (int i = 0; i < shape.SegmentCount; i++)
            {
                shape.GetSegmentPoints(i, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3);

                bool isLinear = IsLinearSegment(p0, p1, p2, p3);

                if (isLinear)
                {
                    if (i == 0) result.Add(p0);
                    result.Add(p3);
                }
                else
                {
                    int startStep = (i == 0) ? 0 : 1;
                    for (int s = startStep; s <= shape.CurveResolution; s++)
                    {
                        float t = s / (float)shape.CurveResolution;
                        result.Add(BezierUtility.EvaluateCubic(p0, p1, p2, p3, t));
                    }
                }
            }
        }

        /// <summary>
        /// Evaluates a VectorShape's bezier segments into a 3D polyline, interpolating
        /// the Z value of each point linearly along each segment. Use this instead of
        /// Generate() for output types that respect per-point Z (Renderer, Line, Particle).
        /// UI output types (Graphic, RawImage) always use the 2D Generate() to ignore Z.
        /// </summary>
        public static List<Vector3> GenerateWithZ(VectorShape shape)
        {
            var result = new List<Vector3>();
            GenerateWithZ(shape, result);
            return result;
        }

        public static void GenerateWithZ(VectorShape shape, List<Vector3> result)
        {
            result.Clear();
            if (shape == null || shape.PointCount < 2) return;

            for (int i = 0; i < shape.SegmentCount; i++)
            {
                shape.GetSegmentPoints(i, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3);
                int nextIndex = (i + 1) % shape.PointCount;
                float z0 = shape.GetPoint(i).position.z;
                float z3 = shape.GetPoint(nextIndex).position.z;

                bool isLinear = IsLinearSegment(p0, p1, p2, p3);

                if (isLinear)
                {
                    if (i == 0) result.Add(new Vector3(p0.x, p0.y, z0));
                    result.Add(new Vector3(p3.x, p3.y, z3));
                }
                else
                {
                    int startStep = (i == 0) ? 0 : 1;
                    for (int s = startStep; s <= shape.CurveResolution; s++)
                    {
                        float t = s / (float)shape.CurveResolution;
                        Vector2 xy = BezierUtility.EvaluateCubic(p0, p1, p2, p3, t);
                        float z = Mathf.Lerp(z0, z3, t);
                        result.Add(new Vector3(xy.x, xy.y, z));
                    }
                }
            }
        }

        // A cubic segment is treated as a straight line ONLY when BOTH control handles are
        // negligible RELATIVE TO THE CHORD (scale-invariant).  The old test compared handle
        // length to an ABSOLUTE world tolerance (0.0001 sqr = 0.01 units); for art normalised
        // to a small target size (e.g. an SVG imported at targetSize=1, scaled ~0.0026) that
        // cutoff sat above the bulk of real curve handles, so genuine curves collapsed to
        // chords (the skull's facets/caps rendered as polygons).  Gating on a tiny fraction of
        // the chord keeps the fast path for true straight L/H/V segments (which store ZERO
        // tangents → handle length 0) and for collinear handles, while preserving real curves
        // at any import scale.  Degenerate (zero-length chord) → linear only if both handles
        // are also ~zero, so we never divide by zero or subdivide a point.
        private static bool IsLinearSegment(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
        {
            float chordSq = (p3 - p0).sqrMagnitude;
            float h1Sq    = (p1 - p0).sqrMagnitude;
            float h2Sq    = (p2 - p3).sqrMagnitude;
            const float rel = 1e-6f;   // handle ≤ 0.1% of chord ⇒ straight
            if (chordSq < 1e-12f) return h1Sq < 1e-12f && h2Sq < 1e-12f;
            return h1Sq <= rel * chordSq && h2Sq <= rel * chordSq;
        }

        public static Vector3[] ToVector3Array(List<Vector2> polyline)
        {
            var result = new Vector3[polyline.Count];
            for (int i = 0; i < polyline.Count; i++)
                result[i] = new Vector3(polyline[i].x, polyline[i].y, 0f);
            return result;
        }

        public static void ToVector3List(List<Vector2> polyline, List<Vector3> result)
        {
            result.Clear();
            for (int i = 0; i < polyline.Count; i++)
                result.Add(new Vector3(polyline[i].x, polyline[i].y, 0f));
        }
    }
}
