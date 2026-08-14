using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Global race-start lock. While locked, every VehicleController (player AND bots)
    /// ignores throttle/steer/drift/boost — cars sit on the grid until the lights go green.
    /// RaceCountdownHud drives this; scenes without a countdown are never locked.
    /// </summary>
    public static class RaceStartGate
    {
        public static bool IsLocked { get; set; }

        // Statics survive when Domain Reload is disabled in Enter Play Mode settings —
        // reset explicitly so a race never starts pre-locked from a previous session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => IsLocked = false;
    }
}
