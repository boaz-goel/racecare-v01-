namespace RacingProject.EditorTools
{
    /// <summary>Single source of truth for Tools/RacingProject menu order (lower = higher in list).</summary>
    public static class RacingProjectMenuOrder
    {
        public const string Root = "Tools/Racing Project/";

        // One-click bootstrap (00)
        public const int QuickPlaySetup = 50;

        // Daily workflow (01–19)
        public const int ApplyGroundGrid = 100;
        public const int BuildPrototypeScene = 110;
        public const int BuildGameFlow = 105;
        public const int BuildForestCircuit = 120;
        public const int SetupDrivingFeelDesigner = 130;
        public const int SetupChaseTagMode = 140;

        // Repair / rebuild (20–29)
        public const int RepairDriveSetup = 200;
        public const int RebuildTrackPhysics = 210;
        public const int RebuildRunoffVisuals = 220;

        // Tuning windows (30–39)
        public const int DrivingFeelTuner = 300;

        // Experiments (40–49)
        public const int BuildCasualKartTrack = 400;
        public const int SwitchToForestTrack = 410;
        public const int BuildDriftTestTrack = 420;
        public const int SwitchToDriftTestTrack = 430;
        public const int CleanupDuplicateTracks = 435;

        // Mobile builds (50+)
        public const int BuildAndroidPhoneApk = 500;

        // Advanced / legacy (90+)
        public const int AdvancedRoot = 900;
        // All retired/experimental builders live under "98 Legacy/" (HARD RULE: not for Phase 0).
        public const int LegacyRoot = 980;
        public const int LegacyFlatStadium = 990;
    }
}
