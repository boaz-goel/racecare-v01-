using System.Collections.Generic;
using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// 3D Catmull-Rom spline with per-sample Frenet frame, banking, and CEI speed hints.
    /// Used by editor track builders (research.md §4.1 — PCG splines + CEI).
    /// </summary>
    public static class SkillCircuitSpline
    {
        public struct Sample
        {
            public Vector3 Center;
            public Vector3 Tangent;
            public Vector3 Right;
            public Vector3 Up;
            public float Distance;
            public float Curvature;      // 1/m
            public float Radius;         // m (inf when straight)
            public float CeilSpeed;      // m/s — max sustainable lateral grip
            public float BankDegrees;
        }

        public struct TrackValidationResult
        {
            public bool Ok;
            public int FlippedFrames;
            public int SharpTurns;
            public float WorstTurnDeg;
            public int WorstTurnIndex;
        }

        /// <summary>Chaikin-style smoothing — rounds sharp control-point corners before sampling.</summary>
        public static Vector3[] SmoothControlPoints(Vector3[] points, int iterations, bool closed)
        {
            if (points == null || points.Length < 3 || iterations <= 0) return points;

            var current = points;
            for (int iter = 0; iter < iterations; iter++)
            {
                int n = current.Length;
                var next = new List<Vector3>(n * 2);
                int segCount = closed ? n : n - 1;
                for (int i = 0; i < segCount; i++)
                {
                    Vector3 p0 = current[i];
                    Vector3 p1 = current[(i + 1) % n];
                    next.Add(Vector3.Lerp(p0, p1, 0.25f));
                    next.Add(Vector3.Lerp(p0, p1, 0.75f));
                }
                current = next.ToArray();
            }
            return current;
        }

        /// <summary>Blend frame normals so road mesh / colliders do not kink at tight samples.</summary>
        public static void SmoothSampleFrames(Sample[] samples, int passes, bool closed)
        {
            if (samples == null || samples.Length < 4 || passes <= 0) return;
            int n = closed ? samples.Length - 1 : samples.Length;

            for (int pass = 0; pass < passes; pass++)
            {
                var ups = new Vector3[n];
                var tangents = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    int im = closed ? (i - 1 + n) % n : Mathf.Max(0, i - 1);
                    int ip = closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1);
                    ups[i] = (samples[im].Up + samples[i].Up + samples[ip].Up).normalized;
                    tangents[i] = (samples[im].Tangent + samples[i].Tangent + samples[ip].Tangent).normalized;
                }

                for (int i = 0; i < n; i++)
                {
                    Vector3 up = ups[i].sqrMagnitude > 0.01f ? ups[i] : Vector3.up;
                    Vector3 tangent = tangents[i].sqrMagnitude > 0.01f ? tangents[i] : samples[i].Tangent;
                    Vector3 right = Vector3.Cross(up, tangent).normalized;
                    if (right.sqrMagnitude < 0.01f) right = samples[i].Right;
                    tangent = Vector3.Cross(right, up).normalized;

                    var s = samples[i];
                    s.Up = up;
                    s.Right = right;
                    s.Tangent = tangent;
                    samples[i] = s;
                }
            }

            if (closed && samples.Length > 1)
            {
                float lapDistance = samples[samples.Length - 1].Distance;
                samples[samples.Length - 1] = samples[0];
                samples[samples.Length - 1].Distance = lapDistance;
            }
        }

        /// <summary>
        /// Sample a pre-validated closed polyline — no Catmull-Rom overshoot (safe for lap loops).
        /// </summary>
        public static Sample[] BuildFromClosedPolyline(Vector3[] closedPolyline, int subdivisionsPerEdge, bool closed,
            float lateralGripG, float maxCeilSpeed, float bankStrength = 0.35f, float minCornerRadius = 32f)
        {
            if (closedPolyline == null || closedPolyline.Length < 4)
                return System.Array.Empty<Sample>();

            int unique = closedPolyline.Length - 1;
            if (unique < 3) unique = closedPolyline.Length;

            var dense = ResamplePolyline(closedPolyline, unique, Mathf.Max(2, subdivisionsPerEdge));
            int sampleCount = dense.Length;
            if (sampleCount < 4) return System.Array.Empty<Sample>();

            var samples = new Sample[sampleCount];
            float aLat = Mathf.Max(4f, 9.81f * lateralGripG);
            float accumulated = 0f;
            Vector3 prev = dense[0];
            int loopN = closed ? sampleCount - 1 : sampleCount;

            for (int i = 0; i < sampleCount; i++)
            {
                Vector3 p = dense[i];
                int iPrev = i == 0 ? (closed ? loopN - 1 : 0) : i - 1;
                int iNext = closed ? (i + 1) % loopN : Mathf.Min(i + 1, sampleCount - 1);
                if (!closed && i == sampleCount - 1) iNext = sampleCount - 1;

                Vector3 pPrev = dense[iPrev];
                Vector3 pNext = dense[iNext];

                Vector3 tangent = (pNext - pPrev).normalized;
                if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;

                Vector3 d1 = (pNext - pPrev) * 0.5f;
                Vector3 d2 = pNext - p * 2f + pPrev;
                float speedMag = d1.magnitude;
                float curvature = speedMag > 0.001f ? d2.magnitude / Mathf.Pow(speedMag, 3) : 0f;
                float radius = curvature > 0.0001f ? 1f / curvature : 9999f;
                if (radius < minCornerRadius)
                {
                    radius = minCornerRadius;
                    curvature = 1f / radius;
                }

                float ceil = radius > 9000f ? maxCeilSpeed : Mathf.Min(maxCeilSpeed, Mathf.Sqrt(aLat * radius));
                float bankRad = 0f;
                if (radius < 9000f && ceil > 1f)
                {
                    float vRef = Mathf.Clamp(ceil * 0.85f, 8f, maxCeilSpeed);
                    bankRad = Mathf.Atan((vRef * vRef) / (radius * 9.81f)) * bankStrength;
                    bankRad = Mathf.Clamp(bankRad, -14f * Mathf.Deg2Rad, 14f * Mathf.Deg2Rad);
                }

                if (i > 0) accumulated += Vector3.Distance(prev, p);
                prev = p;

                samples[i] = new Sample
                {
                    Center = p,
                    Tangent = tangent,
                    Right = Vector3.Cross(Vector3.up, tangent).normalized,
                    Up = Vector3.up,
                    Distance = accumulated,
                    Curvature = curvature,
                    Radius = radius,
                    CeilSpeed = ceil,
                    BankDegrees = bankRad * Mathf.Rad2Deg
                };
            }

            if (closed && sampleCount > 1)
            {
                samples[sampleCount - 1] = samples[0];
                samples[sampleCount - 1].Distance = samples[sampleCount - 2].Distance +
                    Vector3.Distance(samples[sampleCount - 2].Center, samples[0].Center);
            }

            BuildRotationMinimizingFrames(samples, closed);
            ApplyBanking(samples, closed);
            EnforceFrameContinuity(samples, closed);

            if (closed && sampleCount > 1)
            {
                float lapDistance = samples[sampleCount - 1].Distance;
                samples[sampleCount - 1] = samples[0];
                samples[sampleCount - 1].Distance = lapDistance;
            }

            return samples;
        }

        private static Vector3[] ResamplePolyline(Vector3[] pts, int uniqueCount, int subdivisionsPerEdge)
        {
            var list = new List<Vector3>(uniqueCount * subdivisionsPerEdge + 1);
            for (int i = 0; i < uniqueCount; i++)
            {
                int next = (i + 1) % uniqueCount;
                Vector3 a = pts[i];
                Vector3 b = pts[next];
                for (int s = 0; s < subdivisionsPerEdge; s++)
                {
                    float t = s / (float)subdivisionsPerEdge;
                    list.Add(Vector3.Lerp(a, b, t));
                }
            }

            if (list.Count > 0) list.Add(list[0]);
            return list.ToArray();
        }

        /// <summary>Sample a closed or open Catmull-Rom loop in 3D.</summary>
        public static Sample[] Build(Vector3[] controlPoints, int samplesPerSegment, bool closed,
            float lateralGripG, float maxCeilSpeed, float bankStrength = 0.55f, float minCornerRadius = 32f)
        {
            int segCount = closed ? controlPoints.Length : controlPoints.Length - 1;
            int sampleCount = segCount * samplesPerSegment + 1;

            var raw = new Vector3[sampleCount];
            int idx = 0;
            for (int seg = 0; seg < segCount; seg++)
            {
                for (int s = 0; s < samplesPerSegment; s++)
                {
                    float t = s / (float)samplesPerSegment;
                    raw[idx++] = CatmullRomPoint(controlPoints, seg, t, closed);
                }
            }

            raw[idx] = raw[0];

            var samples = new Sample[sampleCount];
            float aLat = Mathf.Max(4f, 9.81f * lateralGripG);
            float accumulated = 0f;
            Vector3 prev = raw[0];

            for (int i = 0; i < sampleCount; i++)
            {
                Vector3 p = raw[i];
                Vector3 pPrev = raw[i == 0 ? (closed ? sampleCount - 2 : 0) : i - 1];
                Vector3 pNext = raw[i >= sampleCount - 1 ? 1 : i + 1];

                Vector3 tangent = (pNext - pPrev).normalized;
                if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;

                Vector3 worldUp = Vector3.up;
                Vector3 right = Vector3.Cross(worldUp, tangent).normalized;
                if (right.sqrMagnitude < 0.0001f) right = Vector3.right;

                // Curvature from discrete osculating circle estimate.
                Vector3 d1 = (pNext - pPrev) * 0.5f;
                Vector3 d2 = pNext - p * 2f + pPrev;
                float speedMag = d1.magnitude;
                float curvature = speedMag > 0.001f ? d2.magnitude / Mathf.Pow(speedMag, 3) : 0f;
                float radius = curvature > 0.0001f ? 1f / curvature : 9999f;
                if (radius < minCornerRadius)
                {
                    radius = minCornerRadius;
                    curvature = 1f / radius;
                }

                float ceil = radius > 9000f ? maxCeilSpeed : Mathf.Min(maxCeilSpeed, Mathf.Sqrt(aLat * radius));
                float bankRad = 0f;
                if (radius < 9000f && ceil > 1f)
                {
                    float vRef = Mathf.Clamp(ceil * 0.85f, 8f, maxCeilSpeed);
                    bankRad = Mathf.Atan((vRef * vRef) / (radius * 9.81f)) * bankStrength;
                    bankRad = Mathf.Clamp(bankRad, -14f * Mathf.Deg2Rad, 14f * Mathf.Deg2Rad);
                }

                if (i > 0) accumulated += Vector3.Distance(prev, p);
                prev = p;

                samples[i] = new Sample
                {
                    Center = p,
                    Tangent = tangent,
                    Right = right,
                    Up = worldUp,
                    Distance = accumulated,
                    Curvature = curvature,
                    Radius = radius,
                    CeilSpeed = ceil,
                    BankDegrees = bankRad * Mathf.Rad2Deg
                };
            }

            if (closed && sampleCount > 1)
            {
                samples[sampleCount - 1] = samples[0];
                samples[sampleCount - 1].Distance = samples[sampleCount - 2].Distance +
                    Vector3.Distance(samples[sampleCount - 2].Center, samples[0].Center);
            }

            BuildRotationMinimizingFrames(samples, closed);
            ApplyBanking(samples, closed);
            EnforceFrameContinuity(samples, closed);

            if (closed && sampleCount > 1)
            {
                float lapDistance = samples[sampleCount - 1].Distance;
                samples[sampleCount - 1] = samples[0];
                samples[sampleCount - 1].Distance = lapDistance;
            }

            return samples;
        }

        /// <summary>Rotation-minimizing frames — stable road ribbon without Frenet flips.</summary>
        public static void BuildRotationMinimizingFrames(Sample[] samples, bool closed)
        {
            if (samples == null || samples.Length < 1) return;
            int n = closed ? samples.Length - 1 : samples.Length;
            if (n < 1) return;

            Vector3 t0 = samples[0].Tangent.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, t0);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.Cross(Vector3.forward, t0);
            right.Normalize();
            Vector3 up = Vector3.Cross(t0, right).normalized;

            var s0 = samples[0];
            s0.Right = right;
            s0.Up = up;
            samples[0] = s0;

            for (int i = 1; i < n; i++)
            {
                Vector3 tPrev = samples[i - 1].Tangent.normalized;
                Vector3 tCurr = samples[i].Tangent.normalized;
                right = ParallelTransportRight(samples[i - 1].Right, tPrev, tCurr);
                up = Vector3.Cross(tCurr, right).normalized;
                right = Vector3.Cross(up, tCurr).normalized;

                var s = samples[i];
                s.Right = right;
                s.Up = up;
                samples[i] = s;
            }
        }

        private static Vector3 ParallelTransportRight(Vector3 right, Vector3 fromTan, Vector3 toTan)
        {
            Vector3 axis = Vector3.Cross(fromTan, toTan);
            float sin = axis.magnitude;
            if (sin < 1e-6f)
                return (right - Vector3.Dot(right, toTan) * toTan).normalized;

            axis /= sin;
            float cos = Mathf.Clamp(Vector3.Dot(fromTan, toTan), -1f, 1f);
            float angle = Mathf.Atan2(sin, cos) * Mathf.Rad2Deg;
            Vector3 rotated = Quaternion.AngleAxis(angle, axis) * right;
            return (rotated - Vector3.Dot(rotated, toTan) * toTan).normalized;
        }

        private static void ApplyBanking(Sample[] samples, bool closed)
        {
            int n = closed ? samples.Length - 1 : samples.Length;
            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                if (Mathf.Abs(s.BankDegrees) < 0.01f) continue;

                Quaternion bank = Quaternion.AngleAxis(s.BankDegrees, s.Tangent);
                s.Up = bank * s.Up;
                s.Right = Vector3.Cross(s.Up, s.Tangent).normalized;
                s.Up = Vector3.Cross(s.Tangent, s.Right).normalized;
                samples[i] = s;
            }
        }

        /// <summary>Unique cross-sections for mesh — closed loops drop the duplicate endpoint sample.</summary>
        public static int MeshSampleCount(Sample[] samples)
        {
            if (samples == null || samples.Length == 0) return 0;
            if (samples.Length > 1 &&
                Vector3.Distance(samples[0].Center, samples[samples.Length - 1].Center) < 0.05f)
                return samples.Length - 1;
            return samples.Length;
        }

        public static bool IsClosedLoop(Sample[] samples) =>
            samples != null && samples.Length > 1 && MeshSampleCount(samples) < samples.Length;

        /// <summary>Prevents road-strip mesh folding when the Frenet frame flips between samples.</summary>
        public static void EnforceFrameContinuity(Sample[] samples, bool closed)
        {
            if (samples == null || samples.Length < 2) return;
            int n = closed ? samples.Length - 1 : samples.Length;

            for (int i = 1; i < n; i++)
                FixFlippedFrame(samples, i, samples[i - 1]);

            if (closed && n > 1)
                FixFlippedFrame(samples, 0, samples[n - 1]);
        }

        private static void FixFlippedFrame(Sample[] samples, int index, Sample reference)
        {
            var s = samples[index];
            if (Vector3.Dot(s.Right, reference.Right) >= 0f) return;

            s.Right = -s.Right;
            s.Tangent = Vector3.Cross(s.Up, s.Right).normalized;
            if (s.Tangent.sqrMagnitude < 0.01f)
                s.Tangent = reference.Tangent;
            samples[index] = s;
        }

        /// <summary>Checks loop closure quality before building road meshes.</summary>
        public static TrackValidationResult ValidateSamples(Sample[] samples, bool closed,
            float maxTurnDegPerStep = 9f)
        {
            var result = new TrackValidationResult { Ok = true, WorstTurnIndex = -1 };
            if (samples == null || samples.Length < 4) return result;

            int n = closed ? samples.Length - 1 : samples.Length - 1;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % samples.Length;
                if (!closed && i == samples.Length - 2) next = i + 1;

                var a = samples[i];
                var b = samples[next];
                if (Vector3.Distance(a.Center, b.Center) < 0.05f) continue;

                if (Vector3.Dot(a.Right, b.Right) < 0f) result.FlippedFrames++;

                float turn = Vector3.Angle(a.Tangent, b.Tangent);
                if (turn > result.WorstTurnDeg)
                {
                    result.WorstTurnDeg = turn;
                    result.WorstTurnIndex = i;
                }

                if (turn > maxTurnDegPerStep) result.SharpTurns++;
            }

            if (closed && samples.Length > 1)
            {
                float gap = Vector3.Distance(samples[0].Center, samples[n - 1].Center);
                if (gap > 40f) result.Ok = false;
            }

            if (result.WorstTurnDeg > 14f || result.FlippedFrames > 3)
                result.Ok = false;

            return result;
        }

        public static Vector3 CatmullRomPoint(Vector3[] pts, int seg, float t, bool closed)
        {
            int n = pts.Length;
            int i0 = seg - 1;
            int i1 = seg;
            int i2 = seg + 1;
            int i3 = seg + 2;
            if (closed)
            {
                i0 = (i0 + n) % n;
                i1 %= n;
                i2 %= n;
                i3 %= n;
            }
            else
            {
                i0 = Mathf.Max(0, i0);
                i2 = Mathf.Min(n - 1, i2);
                i3 = Mathf.Min(n - 1, i3);
            }

            return CatmullRom(pts[i0], pts[i1], pts[i2], pts[i3], t);
        }

        public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
