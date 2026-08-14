using System.Collections.Generic;
using UnityEngine;

namespace Dudy.VectorTool
{
    public static class ShapePresets
    {
        /// <summary>
        /// Resample a closed shape to a target number of points, distributing them
        /// evenly along the contour by arc length. Normalizes winding to clockwise
        /// and starts from the top-most position for consistent morphing.
        /// </summary>
        public static List<ShapePoint> ResampleToCount(List<ShapePoint> points, int targetCount)
        {
            if (points == null || points.Count < 2 || targetCount < 2)
                return points != null ? new List<ShapePoint>(points) : new List<ShapePoint>();

            var normalized = EnsureClockwise(points);
            int n = normalized.Count;

            if (n == targetCount)
                return normalized;

            int samplesPerSeg = 64;

            var samplePos = new List<Vector2>();
            var sampleDeriv = new List<Vector2>();
            var sampleArc = new List<float>();
            var sampleIsCurved = new List<bool>();
            float totalArc = 0f;

            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Vector2 p0 = (Vector2)normalized[i].position;
                Vector2 p1 = normalized[i].OutTangentWorld;
                Vector2 p2 = normalized[next].InTangentWorld;
                Vector2 p3 = (Vector2)normalized[next].position;

                bool isBezier = (p1 - p0).sqrMagnitude > 0.0001f ||
                                (p2 - p3).sqrMagnitude > 0.0001f;
                int steps = isBezier ? samplesPerSeg : 8;

                for (int s = 0; s <= steps; s++)
                {
                    if (s == 0 && i > 0) continue;

                    float t = (float)s / steps;
                    Vector2 pos = isBezier
                        ? BezierUtility.EvaluateCubic(p0, p1, p2, p3, t)
                        : Vector2.Lerp(p0, p3, t);
                    Vector2 deriv = isBezier
                        ? BezierUtility.EvaluateCubicDerivative(p0, p1, p2, p3, t)
                        : (p3 - p0);

                    if (samplePos.Count > 0)
                        totalArc += Vector2.Distance(samplePos[samplePos.Count - 1], pos);

                    samplePos.Add(pos);
                    sampleDeriv.Add(deriv);
                    sampleArc.Add(totalArc);
                    sampleIsCurved.Add(isBezier);
                }
            }

            if (samplePos.Count < 2) return new List<ShapePoint>(normalized);

            totalArc += Vector2.Distance(samplePos[samplePos.Count - 1], samplePos[0]);

            float startArc = FindTopStartArc(samplePos, sampleArc);

            float arcPerPoint = totalArc / targetCount;
            float handleScale = arcPerPoint / 3f;

            var result = new List<ShapePoint>();
            for (int j = 0; j < targetCount; j++)
            {
                float targetArcLen = (startArc + totalArc * j / targetCount) % totalArc;

                int lo = 0, hi = samplePos.Count - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (sampleArc[mid] < targetArcLen) lo = mid + 1;
                    else hi = mid;
                }

                Vector2 pos;
                Vector2 tangentDir;
                bool curved;
                if (lo == 0)
                {
                    pos = samplePos[0];
                    tangentDir = sampleDeriv[0].normalized;
                    curved = sampleIsCurved[0];
                }
                else
                {
                    float prevArc = sampleArc[lo - 1];
                    float nextArc = sampleArc[lo];
                    float frac = (nextArc > prevArc)
                        ? (targetArcLen - prevArc) / (nextArc - prevArc)
                        : 0f;
                    pos = Vector2.Lerp(samplePos[lo - 1], samplePos[lo], frac);
                    tangentDir = Vector2.Lerp(sampleDeriv[lo - 1], sampleDeriv[lo], frac).normalized;
                    curved = sampleIsCurved[lo];
                }

                if (curved)
                {
                    if (tangentDir.sqrMagnitude < 0.0001f)
                        tangentDir = Vector2.right;

                    result.Add(new ShapePoint(
                        pos,
                        -tangentDir * handleScale,
                        tangentDir * handleScale,
                        PointMode.Symmetric
                    ));
                }
                else
                {
                    result.Add(new ShapePoint(pos));
                }
            }

            return result;
        }

        /// <summary>
        /// Pad a closed shape to a target number of points while preserving ALL
        /// original vertices. Extra points are inserted along edges proportionally
        /// to edge length. The shape's visual appearance is exactly preserved.
        /// Normalizes winding to clockwise and rotates to start from the top-most vertex.
        /// </summary>
        public static List<ShapePoint> PadToCount(List<ShapePoint> points, int targetCount)
        {
            if (points == null || points.Count < 2 || targetCount < 2)
                return points != null ? new List<ShapePoint>(points) : new List<ShapePoint>();

            var normalized = EnsureClockwise(points);
            int n = normalized.Count;

            int topIdx = 0;
            float bestY = float.MinValue;
            float bestAbsX = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float y = normalized[i].position.y;
                float absX = Mathf.Abs(normalized[i].position.x);
                if (y > bestY + 0.001f || (Mathf.Abs(y - bestY) < 0.001f && absX < bestAbsX))
                {
                    bestY = y;
                    bestAbsX = absX;
                    topIdx = i;
                }
            }

            if (topIdx != 0)
            {
                var rotated = new List<ShapePoint>(n);
                for (int i = 0; i < n; i++)
                    rotated.Add(normalized[(i + topIdx) % n]);
                normalized = rotated;
            }

            if (n >= targetCount)
                return normalized;

            int extras = targetCount - n;

            float[] edgeLens = new float[n];
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Vector2 p0 = (Vector2)normalized[i].position;
                Vector2 p1 = normalized[i].OutTangentWorld;
                Vector2 p2 = normalized[next].InTangentWorld;
                Vector2 p3 = (Vector2)normalized[next].position;

                bool isBezier = (p1 - p0).sqrMagnitude > 0.0001f ||
                                (p2 - p3).sqrMagnitude > 0.0001f;

                if (isBezier)
                {
                    float len = 0f;
                    Vector2 prev = p0;
                    for (int s = 1; s <= 32; s++)
                    {
                        float t = s / 32f;
                        Vector2 cur = BezierUtility.EvaluateCubic(p0, p1, p2, p3, t);
                        len += Vector2.Distance(prev, cur);
                        prev = cur;
                    }
                    edgeLens[i] = len;
                }
                else
                {
                    edgeLens[i] = Vector2.Distance(p0, p3);
                }
            }

            int[] extrasPerEdge = new int[n];
            for (int e = 0; e < extras; e++)
            {
                float maxRatio = -1f;
                int bestEdge = 0;
                for (int i = 0; i < n; i++)
                {
                    float ratio = edgeLens[i] / (extrasPerEdge[i] + 1);
                    if (ratio > maxRatio)
                    {
                        maxRatio = ratio;
                        bestEdge = i;
                    }
                }
                extrasPerEdge[bestEdge]++;
            }

            var modifiedOutTangent = new Dictionary<int, Vector2>();
            var modifiedInTangent = new Dictionary<int, Vector2>();

            for (int i = 0; i < n; i++)
            {
                if (extrasPerEdge[i] <= 0) continue;

                int next = (i + 1) % n;
                Vector2 cp0 = (Vector2)normalized[i].position;
                Vector2 cp1 = normalized[i].OutTangentWorld;
                Vector2 cp2 = normalized[next].InTangentWorld;
                Vector2 cp3 = (Vector2)normalized[next].position;

                bool isBezier = (cp1 - cp0).sqrMagnitude > 0.0001f ||
                                (cp2 - cp3).sqrMagnitude > 0.0001f;

                if (!isBezier) continue;

                int divisions = extrasPerEdge[i] + 1;
                var subCurves = SplitBezierEvenly(cp0, cp1, cp2, cp3, divisions);

                modifiedOutTangent[i] = subCurves[0].c1 - subCurves[0].c0;
                modifiedInTangent[next] = subCurves[subCurves.Count - 1].c2
                    - subCurves[subCurves.Count - 1].c3;
            }

            var result = new List<ShapePoint>();
            for (int i = 0; i < n; i++)
            {
                var pt = normalized[i];
                if (modifiedOutTangent.ContainsKey(i))
                    pt.outTangent = modifiedOutTangent[i];
                if (modifiedInTangent.ContainsKey(i))
                    pt.inTangent = modifiedInTangent[i];
                result.Add(pt);

                if (extrasPerEdge[i] <= 0) continue;

                int next = (i + 1) % n;
                Vector2 cp0 = (Vector2)normalized[i].position;
                Vector2 cp1 = normalized[i].OutTangentWorld;
                Vector2 cp2 = normalized[next].InTangentWorld;
                Vector2 cp3 = (Vector2)normalized[next].position;

                bool isBezier = (cp1 - cp0).sqrMagnitude > 0.0001f ||
                                (cp2 - cp3).sqrMagnitude > 0.0001f;
                int divisions = extrasPerEdge[i] + 1;

                if (isBezier)
                {
                    var subCurves = SplitBezierEvenly(cp0, cp1, cp2, cp3, divisions);
                    for (int e = 0; e < extrasPerEdge[i]; e++)
                    {
                        var seg = subCurves[e];
                        var nextSeg = subCurves[e + 1];
                        Vector2 pos = seg.c3;
                        Vector2 inTan = seg.c2 - seg.c3;
                        Vector2 outTan = nextSeg.c1 - nextSeg.c0;
                        result.Add(new ShapePoint(pos, inTan, outTan, PointMode.Smooth));
                    }
                }
                else
                {
                    for (int e = 1; e <= extrasPerEdge[i]; e++)
                    {
                        float t = (float)e / divisions;
                        result.Add(new ShapePoint(
                            Vector2.Lerp((Vector2)normalized[i].position, (Vector2)normalized[next].position, t)));
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Find the best rotation offset for shape B so that its points align
        /// optimally with shape A, minimizing total squared displacement.
        /// Both shapes must have the same number of points.
        /// Returns the offset to apply: B_aligned[i] = B[(i + offset) % N].
        /// </summary>
        public static int FindBestRotationOffset(List<ShapePoint> shapeA, List<ShapePoint> shapeB)
        {
            if (shapeA == null || shapeB == null) return 0;
            int n = shapeA.Count;
            if (n != shapeB.Count || n == 0) return 0;

            int bestOffset = 0;
            float bestDist = float.MaxValue;

            for (int k = 0; k < n; k++)
            {
                float dist = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector2 diff = (Vector2)shapeA[i].position - (Vector2)shapeB[(i + k) % n].position;
                    dist += diff.sqrMagnitude;
                    if (dist >= bestDist) break;
                }
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestOffset = k;
                }
            }

            return bestOffset;
        }

        /// <summary>
        /// Rotate a shape's point order by the given offset.
        /// Result[i] = source[(i + offset) % N].
        /// </summary>
        public static List<ShapePoint> RotatePoints(List<ShapePoint> points, int offset)
        {
            if (points == null || points.Count == 0 || offset == 0) return points;
            int n = points.Count;
            offset = ((offset % n) + n) % n;
            if (offset == 0) return new List<ShapePoint>(points);

            var result = new List<ShapePoint>(n);
            for (int i = 0; i < n; i++)
                result.Add(points[(i + offset) % n]);
            return result;
        }

        /// <summary>
        /// Ensure the point list has clockwise winding (standard for rendering).
        /// Uses the shoelace formula to compute signed area.
        /// </summary>
        private static List<ShapePoint> EnsureClockwise(List<ShapePoint> points)
        {
            float signedArea = 0f;
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = (Vector2)points[i].position;
                Vector2 b = (Vector2)points[(i + 1) % n].position;
                signedArea += (b.x - a.x) * (b.y + a.y);
            }

            if (signedArea < 0f)
            {
                var reversed = new List<ShapePoint>(n);
                for (int i = n - 1; i >= 0; i--)
                {
                    var pt = points[i];
                    var swap = pt.inTangent;
                    pt.inTangent = pt.outTangent;
                    pt.outTangent = swap;
                    reversed.Add(pt);
                }
                return reversed;
            }

            return new List<ShapePoint>(points);
        }

        /// <summary>
        /// Find the arc length at the top-most sample point (max Y, prefer x closest to 0).
        /// </summary>
        private static float FindTopStartArc(List<Vector2> samplePos, List<float> sampleArc)
        {
            int bestIdx = 0;
            float bestY = float.MinValue;
            float bestAbsX = float.MaxValue;

            for (int i = 0; i < samplePos.Count; i++)
            {
                float y = samplePos[i].y;
                float absX = Mathf.Abs(samplePos[i].x);
                if (y > bestY + 0.001f || (Mathf.Abs(y - bestY) < 0.001f && absX < bestAbsX))
                {
                    bestY = y;
                    bestAbsX = absX;
                    bestIdx = i;
                }
            }

            return sampleArc[bestIdx];
        }

        private struct BezierSegment
        {
            public Vector2 c0, c1, c2, c3;
        }

        /// <summary>
        /// Split a cubic bezier into N equal-parameter sub-curves using
        /// De Casteljau's algorithm. Returns exactly N sub-curves that together
        /// reproduce the original curve with mathematical precision.
        /// </summary>
        private static List<BezierSegment> SplitBezierEvenly(
            Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int divisions)
        {
            var subCurves = new List<BezierSegment>();
            Vector2 rp0 = p0, rp1 = p1, rp2 = p2, rp3 = p3;

            for (int k = 0; k < divisions - 1; k++)
            {
                float t = 1f / (divisions - k);
                BezierUtility.SplitCubic(rp0, rp1, rp2, rp3, t,
                    out Vector2 l0, out Vector2 l1, out Vector2 l2, out Vector2 l3,
                    out Vector2 r0, out Vector2 r1, out Vector2 r2, out Vector2 r3);

                subCurves.Add(new BezierSegment { c0 = l0, c1 = l1, c2 = l2, c3 = l3 });
                rp0 = r0; rp1 = r1; rp2 = r2; rp3 = r3;
            }

            subCurves.Add(new BezierSegment { c0 = rp0, c1 = rp1, c2 = rp2, c3 = rp3 });
            return subCurves;
        }

        public static List<ShapePoint> CreateRectangle(float width = 1f, float height = 1f)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            return new List<ShapePoint>
            {
                new ShapePoint(new Vector2(-hw, -hh)),
                new ShapePoint(new Vector2(hw, -hh)),
                new ShapePoint(new Vector2(hw, hh)),
                new ShapePoint(new Vector2(-hw, hh))
            };
        }

        /// <summary>
        /// Approximate a circle using 4 cubic bezier curves.
        /// Uses the standard kappa constant (~0.5523) for circle approximation.
        /// </summary>
        public static List<ShapePoint> CreateCircle(float radius = 0.5f)
        {
            float k = radius * 0.5523f;

            return new List<ShapePoint>
            {
                new ShapePoint(
                    new Vector2(0, radius),
                    new Vector2(-k, 0), new Vector2(k, 0),
                    PointMode.Symmetric
                ),
                new ShapePoint(
                    new Vector2(radius, 0),
                    new Vector2(0, k), new Vector2(0, -k),
                    PointMode.Symmetric
                ),
                new ShapePoint(
                    new Vector2(0, -radius),
                    new Vector2(k, 0), new Vector2(-k, 0),
                    PointMode.Symmetric
                ),
                new ShapePoint(
                    new Vector2(-radius, 0),
                    new Vector2(0, -k), new Vector2(0, k),
                    PointMode.Symmetric
                )
            };
        }

        /// <summary>
        /// Create a rounded rectangle with bezier-curved corners.
        /// Uses 8 points (2 per corner) with tangents that form quarter-circle arcs.
        /// </summary>
        public static List<ShapePoint> CreateRoundedRectangle(float width = 1f, float height = 1f, float cornerRadius = 0.1f)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            float r = Mathf.Min(cornerRadius, Mathf.Min(hw, hh));
            float k = r * 0.5523f;

            return new List<ShapePoint>
            {
                // bottom-right corner
                new ShapePoint(new Vector2(hw - r, -hh), new Vector2(-k, 0), new Vector2(k, 0), PointMode.Corner),
                new ShapePoint(new Vector2(hw, -hh + r), new Vector2(0, -k), new Vector2(0, k), PointMode.Corner),

                // top-right corner
                new ShapePoint(new Vector2(hw, hh - r), new Vector2(0, -k), new Vector2(0, k), PointMode.Corner),
                new ShapePoint(new Vector2(hw - r, hh), new Vector2(k, 0), new Vector2(-k, 0), PointMode.Corner),

                // top-left corner
                new ShapePoint(new Vector2(-hw + r, hh), new Vector2(k, 0), new Vector2(-k, 0), PointMode.Corner),
                new ShapePoint(new Vector2(-hw, hh - r), new Vector2(0, k), new Vector2(0, -k), PointMode.Corner),

                // bottom-left corner
                new ShapePoint(new Vector2(-hw, -hh + r), new Vector2(0, k), new Vector2(0, -k), PointMode.Corner),
                new ShapePoint(new Vector2(-hw + r, -hh), new Vector2(-k, 0), new Vector2(k, 0), PointMode.Corner),
            };
        }

        public static List<ShapePoint> CreatePolygon(int sides, float radius = 0.5f)
        {
            sides = Mathf.Max(3, sides);
            var points = new List<ShapePoint>();
            for (int i = 0; i < sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides - Mathf.PI * 0.5f;
                points.Add(new ShapePoint(new Vector2(
                    Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius
                )));
            }
            return points;
        }

        public static List<ShapePoint> CreateStar(int points, float outerRadius = 0.5f, float innerRadius = 0.25f)
        {
            points = Mathf.Max(3, points);
            var shapePoints = new List<ShapePoint>();
            int totalPoints = points * 2;
            for (int i = 0; i < totalPoints; i++)
            {
                float angle = 2f * Mathf.PI * i / totalPoints - Mathf.PI * 0.5f;
                float r = (i % 2 == 0) ? outerRadius : innerRadius;
                shapePoints.Add(new ShapePoint(new Vector2(
                    Mathf.Cos(angle) * r,
                    Mathf.Sin(angle) * r
                )));
            }
            return shapePoints;
        }
    }
}
