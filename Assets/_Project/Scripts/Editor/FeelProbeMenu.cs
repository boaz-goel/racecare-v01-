using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Launches the FeelTelemetryProbe: arms a one-shot flag and enters Play mode.
    /// The probe replaces the player's input with a perfect-line bot for 100s and
    /// writes rq_feel_telemetry.csv + rq_feel_summary.txt to the project root.
    /// </summary>
    public static class FeelProbeMenu
    {
        [MenuItem("Tools/Racing Project/70 Diagnostics/95 · Feel Telemetry Probe (Bot 100s)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PROBE] Stop Play mode first, then run the probe.");
                return;
            }
            SessionState.SetBool("rq_feel_probe", true);
            EditorApplication.isPlaying = true;
        }
    }
}
