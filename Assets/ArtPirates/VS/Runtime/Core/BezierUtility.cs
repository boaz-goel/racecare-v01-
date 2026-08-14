using UnityEngine;

namespace Dudy.VectorTool
{
    public static class BezierUtility
    {
        public static Vector2 EvaluateCubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            float uu = u * u;
            float uuu = uu * u;
            float tt = t * t;
            float ttt = tt * t;
            return uuu * p0 + 3f * uu * t * p1 + 3f * u * tt * p2 + ttt * p3;
        }

        public static Vector2 EvaluateCubicDerivative(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return 3f * u * u * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * t * t * (p3 - p2);
        }

        /// <summary>
        /// Split a cubic bezier at parameter t using De Casteljau's algorithm.
        /// Returns the control points for the two resulting sub-curves.
        /// </summary>
        public static void SplitCubic(
            Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t,
            out Vector2 left0, out Vector2 left1, out Vector2 left2, out Vector2 left3,
            out Vector2 right0, out Vector2 right1, out Vector2 right2, out Vector2 right3)
        {
            Vector2 a = Vector2.Lerp(p0, p1, t);
            Vector2 b = Vector2.Lerp(p1, p2, t);
            Vector2 c = Vector2.Lerp(p2, p3, t);
            Vector2 d = Vector2.Lerp(a, b, t);
            Vector2 e = Vector2.Lerp(b, c, t);
            Vector2 f = Vector2.Lerp(d, e, t);

            left0 = p0;
            left1 = a;
            left2 = d;
            left3 = f;

            right0 = f;
            right1 = e;
            right2 = c;
            right3 = p3;
        }

        /// <summary>
        /// Find the parameter t of the closest point on a cubic bezier to a given point.
        /// Uses coarse sampling followed by refinement.
        /// </summary>
        public static float ClosestPointOnCubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector2 point, int steps = 50)
        {
            float bestT = 0f;
            float bestDist = float.MaxValue;

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float dist = (EvaluateCubic(p0, p1, p2, p3, t) - point).sqrMagnitude;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestT = t;
                }
            }

            float range = 1f / steps;
            for (int i = 0; i < 10; i++)
            {
                float tLeft = Mathf.Clamp01(bestT - range);
                float tRight = Mathf.Clamp01(bestT + range);

                if ((EvaluateCubic(p0, p1, p2, p3, tLeft) - point).sqrMagnitude <
                    (EvaluateCubic(p0, p1, p2, p3, tRight) - point).sqrMagnitude)
                    bestT = tLeft;
                else
                    bestT = tRight;

                range *= 0.5f;
            }

            return bestT;
        }
    }
}
