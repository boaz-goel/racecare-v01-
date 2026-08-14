using UnityEngine;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>Shared spline-follow logic for bots — forward-biased waypoints, adaptive lookahead, stuck recovery.</summary>
    public static class BotPathFollowCore
    {
        public struct DriveCommand
        {
            public float Throttle;
            public float Steer;
        }

        public struct FollowConfig
        {
            public float LookaheadMeters;
            public float SteerGain;
            public float TargetSpeedKmh;
            public float CornerSpeedScale;
            public float ThrottleCruise;
            public float ThrottleAccelScale;
            public int ForwardSearchSteps;
        }

        public static int FindNearestForwardIndex(TrackPathWaypoints path, Vector3 position, Vector3 forward,
            int hintIndex, int forwardSearchSteps = 24)
        {
            if (path == null || path.Count < 2) return 0;

            int count = path.Count;
            hintIndex = Mathf.Clamp(hintIndex, 0, count - 1);
            Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
            flatFwd.Normalize();

            int bestIdx = hintIndex;
            float bestScore = float.MaxValue;

            for (int step = 0; step <= forwardSearchSteps; step++)
            {
                int i = (hintIndex + step) % count;
                Vector3 to = path.GetCenter(i) - position;
                Vector3 flatTo = Vector3.ProjectOnPlane(to, Vector3.up);
                float distSq = flatTo.sqrMagnitude;
                if (distSq < 0.01f)
                    return i;

                float dot = Vector3.Dot(flatFwd, flatTo.normalized);
                float score = distSq;
                score += step * step * 4f;
                if (dot < 0f) score += 800f + (-dot * 400f);
                if (dot < -0.35f && step > 2) continue;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        public static Vector3 FindLookaheadPoint(TrackPathWaypoints path, int nearestIdx, float lookaheadMeters)
        {
            if (path == null || path.Count < 2) return Vector3.zero;

            int count = path.Count;
            float startDist = path.GetDistance(nearestIdx);
            float goal = startDist + Mathf.Max(4f, lookaheadMeters);

            for (int step = 1; step < count; step++)
            {
                int i = (nearestIdx + step) % count;
                if (path.GetDistance(i) >= goal || step >= count - 1)
                    return path.GetCenter(i);
            }

            return path.GetCenter((nearestIdx + 8) % count);
        }

        public static float AdaptiveLookahead(float speedMs, float baseMeters)
        {
            float kmh = speedMs * 3.6f;
            return baseMeters + Mathf.Clamp(kmh * 0.14f, 0f, 18f);
        }

        public static float ComputeCornerSpeedCap(TrackPathWaypoints path, int nearestIdx, float baseKmh,
            float cornerSpeedScale, int sampleSteps = 10)
        {
            if (path == null || path.Count < 4) return baseKmh;

            int count = path.Count;
            int i0 = nearestIdx;
            int i1 = (nearestIdx + sampleSteps) % count;
            int i2 = (nearestIdx + sampleSteps * 2) % count;

            Vector3 a = path.GetCenter(i0);
            Vector3 b = path.GetCenter(i1);
            Vector3 c = path.GetCenter(i2);
            float turn = Vector3.Angle((b - a).normalized, (c - b).normalized);
            return Mathf.Max(52f, Mathf.Lerp(baseKmh, baseKmh * cornerSpeedScale, turn / 48f));
        }

        public static DriveCommand ComputeDrive(VehicleController vehicle, Transform transform, Vector3 targetWorld,
            in FollowConfig config, ref float stuckTimer)
        {
            var cmd = new DriveCommand();
            if (vehicle == null || transform == null) return cmd;

            Vector3 local = transform.InverseTransformPoint(targetWorld);
            float steer = Mathf.Clamp(local.x / Mathf.Max(Mathf.Abs(local.z), 5f) * config.SteerGain, -1f, 1f);
            cmd.Steer = steer;

            float wantKmh = config.TargetSpeedKmh;
            float curKmh = vehicle.CurrentSpeed * 3.6f;

            if (curKmh < wantKmh - 3f)
                cmd.Throttle = Mathf.Clamp01((wantKmh - curKmh) / config.ThrottleAccelScale);
            else if (curKmh > wantKmh + 12f)
                cmd.Throttle = -0.35f;
            else
                cmd.Throttle = config.ThrottleCruise;

            float dt = Time.fixedDeltaTime;
            if (vehicle.CurrentSpeed < 1.8f && cmd.Throttle > 0.35f && Mathf.Abs(steer) > 0.35f)
                stuckTimer += dt;
            else if (vehicle.CurrentSpeed < 1.2f && cmd.Throttle > 0.45f)
                stuckTimer += dt;
            else
                stuckTimer = Mathf.Max(0f, stuckTimer - dt * 0.5f);

            if (stuckTimer > 1.4f && cmd.Throttle > 0f)
            {
                cmd.Throttle = Mathf.Max(cmd.Throttle, 0.85f);
                cmd.Steer = Mathf.Clamp(steer * 0.65f, -0.7f, 0.7f);
            }

            if (stuckTimer > 3.2f)
            {
                vehicle.SnapToGround();
                stuckTimer = 0f;
            }

            return cmd;
        }
    }
}
