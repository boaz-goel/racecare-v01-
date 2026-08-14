namespace RacingProject.Track
{
    /// <summary>Shared dimensions for clean stadium loops (road → kerb → grass → fence).</summary>
    public static class StadiumTrackDimensions
    {
        // 28m: wide enough for arcade racing lines, narrow enough that corners demand braking
        // (F1-style challenge). Total lateral extent (road+kerb+grass+fence ≈ 24.6m) must stay
        // below the smallest corner radius used by any layout (GP circuit minimum: 36m).
        public const float RoadWidth = 28f;
        public const float RoadHalf = 14f;
        // 3.2m: chunky game-y red/white shoulders (Boaz) — total lateral extent 25.8m
        // still under the smallest corner radius in use (~39m after Tropicana scaling).
        public const float KerbWidth = 3.2f;
        // Keep road+kerb+grass well under the smallest corner radius (~42m): wider strips make
        // the inner-corner offset approach the radius, which pinches and flips the strip quads.
        public const float GrassWidth = 8f;
        public const float RoadLift = 0.12f;
        public const float GrassLift = 0.10f;
        public const float GrassProbeOffset = RoadHalf + KerbWidth + GrassWidth * 0.5f;
    }
}
