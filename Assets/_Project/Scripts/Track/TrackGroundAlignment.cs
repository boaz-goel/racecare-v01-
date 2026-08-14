using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>Align ground plane and scene origin helpers to a baked centerline.</summary>
    public static class TrackGroundAlignment
    {
        public struct BoundsXZ
        {
            public float MinY;
            public float CenterX;
            public float CenterZ;
            public float ExtentM;
        }

        public static BoundsXZ FromSamples(SkillCircuitSpline.Sample[] samples, float paddingM = 100f)
        {
            if (samples == null || samples.Length == 0)
                return new BoundsXZ { MinY = 0f, ExtentM = 200f };

            float minY = float.MaxValue;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            foreach (var s in samples)
            {
                minY = Mathf.Min(minY, s.Center.y);
                minX = Mathf.Min(minX, s.Center.x);
                maxX = Mathf.Max(maxX, s.Center.x);
                minZ = Mathf.Min(minZ, s.Center.z);
                maxZ = Mathf.Max(maxZ, s.Center.z);
            }

            return new BoundsXZ
            {
                MinY = minY,
                CenterX = (minX + maxX) * 0.5f,
                CenterZ = (minZ + maxZ) * 0.5f,
                ExtentM = Mathf.Max(maxX - minX, maxZ - minZ) + paddingM
            };
        }

        public static float GroundPlaneY(SkillCircuitSpline.Sample[] samples, float belowLowestM = 0.45f) =>
            FromSamples(samples, 0f).MinY - belowLowestM;
    }
}
