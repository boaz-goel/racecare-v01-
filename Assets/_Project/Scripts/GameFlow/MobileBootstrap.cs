using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>Phone runtime basics, applied before any scene loads.</summary>
    public static class MobileBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            Application.targetFrameRate = 60;            // phones default to 30 without this
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // racing with no touch input = no dimming
        }
    }
}
