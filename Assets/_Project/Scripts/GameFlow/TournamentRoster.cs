namespace RacingProject.GameFlow
{
    /// <summary>
    /// The Ignition Cup starting cast — one entry per baked grid slot (Bot_0 fastest →
    /// Bot_11 backmarker, matching BotGridBuilder's tier order). Canon names from
    /// STORY_WORLD §3 plus new cup regulars (appended to the §6 ledger). X-10 is the
    /// headline rival: the test-lab prototype bot, top of the ace tier — and the same
    /// profile that drives the player car when the X-10 autopilot is on.
    /// </summary>
    public static class TournamentRoster
    {
        public readonly struct Rival
        {
            public readonly string Name;
            public readonly string Line;
            public Rival(string name, string line) { Name = name; Line = line; }
        }

        /// <summary>Index = bot grid slot (Bot_0..Bot_11), fastest tier first.</summary>
        public static readonly Rival[] Cast =
        {
            new Rival("X-10", "Telemetry says you hesitated at turn 4."),
            new Rival("Dana \"Apex\" Ruiz", "Clean race. Try braking later at 3."),
            new Rival("\"Granny\" Okafor", "In my day the cliff section was uphill."),
            new Rival("T-BONE", "RECALCULATING. YOU WERE FASTER. IMPOSSIBLE."),
            new Rival("Bo Willems", "I regret nothing. Rematch?"),
            new Rival("Juno Vale", "Still warming up."),
            new Rival("Rex Marlow", "Doors were closed. All of them."),
            new Rival("Sable Cruz", "Daylight slows me down."),
            new Rival("Petra Stahl", "The model predicted P7. Insulting."),
            new Rival("Twitch Ramos", "Those corners came out of nowhere."),
            new Rival("Milo Beck", "Personal best. Again."),
            new Rival("Lap-One Lonnie", "Wait till lap one ends."),
        };

        public const string PlayerName = "YOU";
        public const string AutopilotPlayerName = "YOU (X-10 PILOT)";
    }
}
