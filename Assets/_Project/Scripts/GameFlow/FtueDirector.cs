using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// FTUE: 3 calibration races → Elo placement (GAME_DESIGN §3).
    /// Race 1 = easy bot  → player almost always wins (confidence).
    /// Race 2 = clean bot → ~50/50 (calibration).
    /// Race 3 = fast bot  → ceiling probe (player may lose).
    /// Placement: 3W→1350 Silver / 2W→1250 Bronze-top / 1W→1150 / 0W→1050.
    /// K=40 for first 20 races (fast placement), K=16 after.
    /// </summary>
    public static class FtueDirector
    {
        private const string RaceKey  = "rq_ftue_race";   // 0=not started, 1-3=in FTUE, 4=complete
        private const string WinsKey  = "rq_ftue_wins";
        private const string EloKey   = "rq_elo";
        private const string KCntKey  = "rq_elo_races";   // lifetime races counted for K-factor

        public static bool IsComplete  => PlayerPrefs.GetInt(RaceKey, 0) >= 4;
        public static bool IsActive    => !IsComplete;
        public static int  CurrentRace => Mathf.Clamp(PlayerPrefs.GetInt(RaceKey, 0), 1, 3);
        public static int  Wins        => PlayerPrefs.GetInt(WinsKey, 0);

        /// <summary>Call on main-menu load: arms FTUE if the player has never run it.</summary>
        public static void EnsureStarted()
        {
            if (PlayerPrefs.GetInt(RaceKey, 0) == 0)
                PlayerPrefs.SetInt(RaceKey, 1);
        }

        /// <summary>Skip remaining FTUE races and mark placement complete.</summary>
        public static void ForceComplete()
        {
            if (IsComplete) return;
            PlayerPrefs.SetInt(RaceKey, 4);
            if (!PlayerPrefs.HasKey(EloKey))
                PlayerPrefs.SetInt(EloKey, 1200);
            PlayerPrefs.Save();
            Debug.Log("[FTUE] Force-completed — calibration races skipped.");
        }

        public static void RecordResult(bool playerWon)
        {
            if (IsComplete) return;
            if (playerWon)
                PlayerPrefs.SetInt(WinsKey, Wins + 1);

            int next = CurrentRace + 1;
            PlayerPrefs.SetInt(RaceKey, next);

            if (next > 3) FinalizeElo();
            PlayerPrefs.Save();
        }

        private static void FinalizeElo()
        {
            int wins = Wins;
            int elo;
            if (wins >= 3)      elo = 1350;
            else if (wins == 2) elo = 1250;
            else if (wins == 1) elo = 1150;
            else                elo = 1050;

            PlayerPrefs.SetInt(EloKey,  elo);
            PlayerPrefs.SetInt(KCntKey, 0);
            Debug.Log($"[FTUE] Placement: {wins}/3 wins → Elo {elo} ({LeagueName(elo)} League)");

            RacingProject.Backend.BackendService.LogEvent("ftue_complete",
                ("wins",   wins),
                ("elo",    elo),
                ("league", LeagueName(elo)));
        }

        public static int    GetElo()    => PlayerPrefs.GetInt(EloKey, 1200);
        public static int    GetKRaces() => PlayerPrefs.GetInt(KCntKey, 0);
        public static float  GetK()      => GetKRaces() < 20 ? 40f : 16f;
        public static string LeagueName(int elo) => elo >= 1300 ? "Silver" : "Bronze";

        // ── Bot profiles (placeholder names — update per STORY_WORLD §6) ──────────
        public struct BotProfile
        {
            public string BotName;
            public float  TargetSpeedKmh;
            public float  CornerSpeedScale;
            public float  LookaheadMeters;
            public float  SteerGain;
            public float  Messiness;
            public bool   PerfectLine;
        }

        public static BotProfile GetBotProfile(int race)
        {
            switch (race)
            {
                case 1: return new BotProfile
                {
                    BotName = "Rookie Rex",
                    TargetSpeedKmh = 120f, CornerSpeedScale = 0.62f,
                    LookaheadMeters = 22f, SteerGain = 1.1f,
                    Messiness = 0.70f, PerfectLine = false
                };
                case 3: return new BotProfile
                {
                    BotName = "Flash Farida",
                    TargetSpeedKmh = 135f, CornerSpeedScale = 0.78f,
                    LookaheadMeters = 30f, SteerGain = 1.40f,
                    Messiness = 0.15f, PerfectLine = true
                };
                default: return new BotProfile    // race 2
                {
                    BotName = "Steady Sam",
                    TargetSpeedKmh = 128f, CornerSpeedScale = 0.70f,
                    LookaheadMeters = 26f, SteerGain = 1.28f,
                    Messiness = 0.40f, PerfectLine = false
                };
            }
        }
    }
}
