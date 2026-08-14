using System.Collections.Generic;
using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Builds guaranteed-simple closed loops on the XZ plane — no hand-placed splines that cross themselves.
    /// Use this before Catmull-Rom for any test/race loop where lap timing must be trustworthy.
    /// </summary>
    public static class PlanarTrackLoop
    {
        public struct LoopValidation
        {
            public bool Ok;
            public float ClosureGapM;
            public int SelfIntersections;
            public float MinClearanceM;
            public float MaxAdjacentEdgeM;
            public int FirstCrossingIndexA;
            public int FirstCrossingIndexB;

            public static LoopValidation Invalid() => new LoopValidation
            {
                Ok = false,
                MinClearanceM = 0f,
                FirstCrossingIndexA = -1,
                FirstCrossingIndexB = -1
            };
        }

        /// <summary>Rounded rectangle (stadium) — always a simple closed curve.</summary>
        public static Vector3[] BuildRoundedStadium(float halfWidth, float halfLength, float cornerRadius,
            int pointsPerCorner, int pointsPerStraight, float baseY = 3f, Vector3 center = default)
        {
            cornerRadius = Mathf.Min(cornerRadius, halfWidth - 1f, halfLength - 1f);
            float innerW = halfWidth - cornerRadius;
            float innerL = halfLength - cornerRadius;

            var arcCenters = new[]
            {
                center + new Vector3(innerW, baseY, innerL),
                center + new Vector3(-innerW, baseY, innerL),
                center + new Vector3(-innerW, baseY, -innerL),
                center + new Vector3(innerW, baseY, -innerL),
            };

            var pts = new List<Vector3>(pointsPerCorner * 4 + pointsPerStraight * 4 + 4);

            void AppendPoint(Vector3 p)
            {
                if (pts.Count > 0 && Vector3.Distance(pts[pts.Count - 1], p) < 0.001f)
                    return;
                pts.Add(p);
            }

            void AddStraight(Vector3 a, Vector3 b, int count)
            {
                count = Mathf.Max(2, count);
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)(count - 1);
                    AppendPoint(Vector3.Lerp(a, b, t));
                }
            }

            void AddArc(Vector3 c, float startAngle, int count)
            {
                count = Mathf.Max(2, count);
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)(count - 1);
                    float ang = startAngle + t * Mathf.PI * 0.5f;
                    AppendPoint(c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * cornerRadius);
                }
            }

            // Clockwise from bottom-center. Junction points lie on the outer rounded-rect edge.
            Vector3 bottomMid = center + new Vector3(0f, baseY, -halfLength);
            Vector3 bottomEast = center + new Vector3(innerW, baseY, -halfLength);
            Vector3 rightSouth = center + new Vector3(halfWidth, baseY, -innerL);
            Vector3 rightNorth = center + new Vector3(halfWidth, baseY, innerL);
            Vector3 topEast = center + new Vector3(innerW, baseY, halfLength);
            Vector3 topWest = center + new Vector3(-innerW, baseY, halfLength);
            Vector3 leftNorth = center + new Vector3(-halfWidth, baseY, innerL);
            Vector3 leftSouth = center + new Vector3(-halfWidth, baseY, -innerL);
            Vector3 bottomWest = center + new Vector3(-innerW, baseY, -halfLength);

            AddStraight(bottomMid, bottomEast, pointsPerStraight);
            AddArc(arcCenters[3], -Mathf.PI * 0.5f, pointsPerCorner);
            AddStraight(rightSouth, rightNorth, pointsPerStraight);
            AddArc(arcCenters[0], 0f, pointsPerCorner);
            AddStraight(topEast, topWest, pointsPerStraight);
            AddArc(arcCenters[1], Mathf.PI * 0.5f, pointsPerCorner);
            AddStraight(leftNorth, leftSouth, pointsPerStraight);
            AddArc(arcCenters[2], Mathf.PI, pointsPerCorner);
            AddStraight(bottomWest, bottomMid, pointsPerStraight);

            return ClosePolyline(pts);
        }

        /// <summary>Sinusoidal lateral weave on a straight section (by arc-length fraction).</summary>
        public static void ApplySlalom(ref Vector3[] loop, float startFrac, float endFrac, float amplitudeM,
            int waveCount, bool clockwise = true)
        {
            if (loop == null || loop.Length < 4 || amplitudeM <= 0f || waveCount < 1) return;

            int n = loop.Length - 1;
            float[] dist = CumulativeDistances(loop, n);
            float total = dist[n - 1];
            float s0 = startFrac * total;
            float s1 = endFrac * total;
            if (s1 <= s0) return;

            float sign = clockwise ? 1f : -1f;
            for (int i = 0; i < n; i++)
            {
                float s = dist[i];
                if (s < s0 || s > s1) continue;

                float t = (s - s0) / (s1 - s0);
                int prev = (i - 1 + n) % n;
                int next = (i + 1) % n;
                Vector3 tangent = (loop[next] - loop[prev]).normalized;
                if (tangent.sqrMagnitude < 0.01f) continue;

                Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                float wave = Mathf.Sin(t * waveCount * Mathf.PI * 2f) * amplitudeM * sign;
                loop[i] += right * wave;
            }

            loop[n] = loop[0];
        }

        /// <summary>Drift-test preset: validated stadium loop only (no slalom — reliable test track).</summary>
        public static Vector3[] BuildDriftTestPreset(float baseY = 3f, float roadHalfWidth = 16f)
        {
            return BuildRoundedStadium(
                halfWidth: 88f,
                halfLength: 118f,
                cornerRadius: 48f,
                pointsPerCorner: 14,
                pointsPerStraight: 22,
                baseY: baseY);
        }

        public readonly struct ElevationKey
        {
            public readonly float LapFraction;
            public readonly float HeightM;
            public ElevationKey(float lapFraction, float heightM)
            {
                LapFraction = lapFraction;
                HeightM = heightM;
            }
        }

        /// <summary>Regular N-gon with rounded vertices — clear geometric silhouette from top-down view.</summary>
        public static Vector3[] BuildRoundedRegularPolygon(int sides, float circumRadius, float cornerRadius,
            int pointsPerCorner, int pointsPerStraight, float baseY = 3f, Vector3 center = default,
            float rotationDeg = 0f)
        {
            sides = Mathf.Max(3, sides);
            cornerRadius = Mathf.Max(4f, Mathf.Min(cornerRadius, circumRadius * 0.35f));
            float rot = rotationDeg * Mathf.Deg2Rad;

            var vertices = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float ang = rot + i * (Mathf.PI * 2f / sides);
                vertices[i] = center + new Vector3(Mathf.Cos(ang), baseY, Mathf.Sin(ang)) * circumRadius;
            }

            float interior = (sides - 2) * Mathf.PI / sides;
            float halfExterior = (Mathf.PI - interior) * 0.5f;
            float inset = cornerRadius / Mathf.Tan(halfExterior);
            float arcRadius = cornerRadius / Mathf.Sin(halfExterior);

            var pts = new List<Vector3>(sides * (pointsPerCorner + pointsPerStraight));

            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Vector3 vi = vertices[i];
                Vector3 vj = vertices[j];
                Vector3 edgeDir = (vj - vi).normalized;

                Vector3 lineStart = vi + edgeDir * inset;
                Vector3 lineEnd = vj - edgeDir * inset;
                AddStraightPoints(pts, lineStart, lineEnd, pointsPerStraight);

                Vector3 dirIn = edgeDir;
                int k = (j + 1) % sides;
                Vector3 dirOut = (vertices[k] - vj).normalized;
                Vector3 arcStart = lineEnd;
                Vector3 arcEnd = vj + dirOut * inset;

                Vector3 bisector = (-dirIn + dirOut).normalized;
                Vector3 arcCenter = vj - bisector * arcRadius;
                AddArcPoints(pts, arcCenter, arcStart, arcEnd, pointsPerCorner, baseY);
            }

            return ClosePolyline(pts);
        }

        /// <summary>Sets Y along the loop from lap-fraction keys (smooth ramps between keys).</summary>
        public static void ApplyElevationProfile(ref Vector3[] loop, ElevationKey[] keys)
        {
            if (loop == null || loop.Length < 4 || keys == null || keys.Length < 2) return;

            int n = loop.Length - 1;
            float[] dist = CumulativeDistances(loop, n);
            float total = dist[n - 1];
            if (total < 1f) return;

            for (int i = 0; i < n; i++)
            {
                float frac = dist[i] / total;
                float y = SampleElevation(keys, frac);
                loop[i] = new Vector3(loop[i].x, y, loop[i].z);
            }

            loop[n] = loop[0];
        }

        private static float SampleElevation(ElevationKey[] keys, float frac)
        {
            frac = Mathf.Repeat(frac, 1f);
            for (int k = 0; k < keys.Length - 1; k++)
            {
                var a = keys[k];
                var b = keys[k + 1];
                if (frac < a.LapFraction || frac > b.LapFraction) continue;
                float t = (frac - a.LapFraction) / Mathf.Max(0.0001f, b.LapFraction - a.LapFraction);
                t = t * t * (3f - 2f * t);
                return Mathf.Lerp(a.HeightM, b.HeightM, t);
            }

            return keys[keys.Length - 1].HeightM;
        }

        private static void AddStraightPoints(List<Vector3> pts, Vector3 a, Vector3 b, int count)
        {
            count = Mathf.Max(2, count);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                pts.Add(Vector3.Lerp(a, b, t));
            }
        }

        private static void AddArcPoints(List<Vector3> pts, Vector3 center, Vector3 start, Vector3 end, int count,
            float baseY)
        {
            count = Mathf.Max(3, count);
            Vector3 rs = start - center;
            Vector3 re = end - center;
            rs.y = 0f;
            re.y = 0f;
            float startAng = Mathf.Atan2(rs.z, rs.x);
            float endAng = Mathf.Atan2(re.z, re.x);
            float delta = Mathf.DeltaAngle(startAng * Mathf.Rad2Deg, endAng * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float radius = rs.magnitude;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float ang = startAng + delta * t;
                var p = center + new Vector3(Mathf.Cos(ang), baseY, Mathf.Sin(ang)) * radius;
                pts.Add(p);
            }
        }

        public static LoopValidation Validate(Vector3[] loop, float roadHalfWidth = 15f)
        {
            var result = new LoopValidation
            {
                Ok = true,
                MinClearanceM = float.MaxValue,
                FirstCrossingIndexA = -1,
                FirstCrossingIndexB = -1
            };
            if (loop == null || loop.Length < 4)
            {
                result.Ok = false;
                return result;
            }

            int n = loop.Length - 1;
            if (Vector3.Distance(loop[0], loop[n]) > 0.05f)
                loop = ClosePolyline(new List<Vector3>(loop));

            result.ClosureGapM = Vector3.Distance(loop[0], loop[n]);

            float maxEdge = 0f;
            for (int i = 0; i < n; i++)
            {
                float edge = Vector3.Distance(loop[i], loop[i + 1]);
                if (edge > maxEdge) maxEdge = edge;
            }
            result.MaxAdjacentEdgeM = maxEdge;

            for (int i = 0; i < n - 1; i++)
            {
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    if (SegmentsIntersectXZ(loop[i], loop[i + 1], loop[j], loop[j + 1], out _))
                    {
                        result.SelfIntersections++;
                        if (result.FirstCrossingIndexA < 0)
                        {
                            result.FirstCrossingIndexA = i;
                            result.FirstCrossingIndexB = j;
                        }
                    }
                }
            }

            float minDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    float d = SegmentSegmentDistXZ(loop[i], loop[i + 1], loop[j], loop[j + 1]);
                    if (d < minDist) minDist = d;
                }
            }

            result.MinClearanceM = minDist;
            float maxAllowedEdge = Mathf.Max(roadHalfWidth * 4f, totalPerimeterEstimate(loop, n) / n * 4f);
            if (result.ClosureGapM > 0.1f || result.SelfIntersections > 0 || minDist < roadHalfWidth * 2.2f
                || maxEdge > maxAllowedEdge)
                result.Ok = false;

            return result;
        }

        private static float totalPerimeterEstimate(Vector3[] loop, int n)
        {
            float total = 0f;
            for (int i = 0; i < n; i++)
                total += Vector3.Distance(loop[i], loop[i + 1]);
            return total;
        }

        public static Vector3[] ClosePolyline(List<Vector3> pts)
        {
            if (pts == null || pts.Count == 0) return System.Array.Empty<Vector3>();
            if (pts.Count > 1 && Vector3.Distance(pts[0], pts[pts.Count - 1]) > 0.05f)
                pts.Add(pts[0]);
            else if (pts.Count > 1)
                pts[pts.Count - 1] = pts[0];
            return pts.ToArray();
        }

        public static Vector3[] SubsampleForControlPoints(Vector3[] closedLoop, int targetCount)
        {
            int n = closedLoop.Length - 1;
            if (n < 2) return closedLoop;
            targetCount = Mathf.Max(4, targetCount);

            float[] dist = CumulativeDistances(closedLoop, n);
            float total = dist[n - 1];
            var outPts = new List<Vector3>(targetCount + 1);

            for (int i = 0; i < targetCount; i++)
            {
                float s = (i / (float)targetCount) * total;
                int seg = 0;
                while (seg < n - 1 && dist[seg + 1] < s) seg++;
                float segLen = dist[seg + 1] - dist[seg];
                float t = segLen > 0.001f ? (s - dist[seg]) / segLen : 0f;
                outPts.Add(Vector3.Lerp(closedLoop[seg], closedLoop[seg + 1], t));
            }

            outPts.Add(outPts[0]);
            return outPts.ToArray();
        }

        /// <summary>Extra corner rounding on any closed polyline (last point must equal first).</summary>
        public static Vector3[] ChaikinSmoothClosed(Vector3[] loop, int passes = 1, float ratio = 0.25f)
        {
            if (loop == null || loop.Length < 4 || passes <= 0)
                return loop;

            ratio = Mathf.Clamp(ratio, 0.05f, 0.45f);
            var current = loop;
            for (int pass = 0; pass < passes; pass++)
            {
                int n = current.Length - 1;
                if (n < 3) break;

                var next = new List<Vector3>(n * 2 + 1);
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = current[i];
                    Vector3 b = current[(i + 1) % n];
                    next.Add(Vector3.Lerp(a, b, ratio));
                    next.Add(Vector3.Lerp(a, b, 1f - ratio));
                }
                next.Add(next[0]);
                current = next.ToArray();
            }
            return current;
        }

        private static float[] CumulativeDistances(Vector3[] pts, int n)
        {
            var dist = new float[n];
            float acc = 0f;
            for (int i = 1; i < n; i++)
            {
                acc += Vector3.Distance(pts[i - 1], pts[i]);
                dist[i] = acc;
            }
            return dist;
        }

        private static bool SegmentsIntersectXZ(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector2 hit)
        {
            hit = default;
            Vector2 p = new Vector2(a0.x, a0.z);
            Vector2 p2 = new Vector2(a1.x, a1.z);
            Vector2 p3 = new Vector2(b0.x, b0.z);
            Vector2 p4 = new Vector2(b1.x, b1.z);

            Vector2 d1 = p2 - p;
            Vector2 d2 = p4 - p3;
            float cross = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(cross) < 1e-6f) return false;

            Vector2 d3 = p3 - p;
            float t = (d3.x * d2.y - d3.y * d2.x) / cross;
            float u = (d3.x * d1.y - d3.y * d1.x) / cross;
            if (t <= 0.001f || t >= 0.999f || u <= 0.001f || u >= 0.999f) return false;

            hit = p + d1 * t;
            return true;
        }

        private static float SegmentSegmentDistXZ(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            Vector2 mA = new Vector2((a0.x + a1.x) * 0.5f, (a0.z + a1.z) * 0.5f);
            Vector2 mB = new Vector2((b0.x + b1.x) * 0.5f, (b0.z + b1.z) * 0.5f);
            return Vector2.Distance(mA, mB);
        }
    }
}
