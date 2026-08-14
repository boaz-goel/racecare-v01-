using UnityEngine;

namespace RacingProject.Utility
{
    /// <summary>Logical subsystem a log line belongs to. Used to filter noise.</summary>
    public enum Tag
    {
        CORE,
        VEHICLE,
        INPUT,
        CAMERA,
        TRACK,
        NET,
        UI
    }

    /// <summary>
    /// Thin logging wrapper so subsystems log consistently and can be filtered/disabled
    /// without touching call sites. Compiled out of release builds where possible.
    /// </summary>
    public static class GameLogger
    {
        public static bool Enabled = true;

        public static void Log(string message, Tag tag = Tag.CORE)
        {
            if (!Enabled) return;
            Debug.Log($"[{tag}] {message}");
        }

        public static void Warn(string message, Tag tag = Tag.CORE)
        {
            if (!Enabled) return;
            Debug.LogWarning($"[{tag}] {message}");
        }

        public static void Error(string message, Tag tag = Tag.CORE)
        {
            Debug.LogError($"[{tag}] {message}");
        }
    }
}
