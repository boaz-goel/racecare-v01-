using UnityEngine;

namespace RacingProject.CameraRig
{
    /// <summary>Racing-game camera archetypes — offset is local to the car (X right, Y up, Z forward).</summary>
    public readonly struct ChaseCameraPreset
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly Vector3 LocalOffset;
        public readonly float FollowLag;
        public readonly float RotationLag;
        public readonly float LookAheadScale;
        public readonly float TunnelScale;
        public readonly float FovScale;

        public ChaseCameraPreset(string id, string displayName, Vector3 localOffset,
            float followLag, float rotationLag, float lookAheadScale, float tunnelScale, float fovScale)
        {
            Id = id;
            DisplayName = displayName;
            LocalOffset = localOffset;
            FollowLag = followLag;
            RotationLag = rotationLag;
            LookAheadScale = lookAheadScale;
            TunnelScale = tunnelScale;
            FovScale = fovScale;
        }
    }

    public static class ChaseCameraPresets
    {
        /// <summary>Default — higher rear chase (user request).</summary>
        public static readonly ChaseCameraPreset ElevatedChase = new(
            "elevated", "Elevated Chase",
            new Vector3(0f, 6.9f, -11.8f), 11f, 10f, 1f, 1.15f, 1f);

        public static readonly ChaseCameraPreset ArcadeBumper = new(
            "bumper", "Arcade Bumper",
            new Vector3(0f, 2.1f, -5.8f), 14f, 13f, 0.75f, 1.45f, 1.08f);

        public static readonly ChaseCameraPreset RallyHelmet = new(
            "rally", "Rally Helmet",
            new Vector3(1.6f, 5.4f, -8.2f), 12f, 11f, 1.05f, 1.1f, 1.02f);

        public static readonly ChaseCameraPreset BroadcastTv = new(
            "broadcast", "Broadcast TV",
            new Vector3(0f, 14.5f, -19f), 8f, 8f, 1.35f, 0.65f, 0.92f);

        public static readonly ChaseCameraPreset WideApex = new(
            "apex", "Wide Apex",
            new Vector3(0f, 10.2f, -15.5f), 9.5f, 9f, 1.25f, 0.9f, 1.12f);

        public static readonly ChaseCameraPreset[] All =
        {
            ElevatedChase, ArcadeBumper, RallyHelmet, BroadcastTv, WideApex
        };

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return i;
            return 0;
        }
    }
}
