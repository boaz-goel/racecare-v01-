using System.Collections;
using System.IO;
using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE SHOT HARNESS — drives a lap on autopilot and writes screenshots, unattended.
    ///
    /// WHY (2026-08-07). For a whole session Boaz was the only pair of eyes in the loop:
    /// every visual change I made cost him a round trip to press Play and report back, and
    /// several times I handed over something broken because I could not see it. The
    /// generator has had this instrument since L0 — `lap_camera` renders nine deterministic
    /// frames per build and `analyze_frame` scores them. The GAME had nothing equivalent,
    /// which is exactly why generator work was verified all day and Unity work was not.
    ///
    /// This is the missing half: same idea, on the real renderer, with the real HUD, the
    /// real post stack and the real VFX — the things the Blender sheet can never show.
    ///
    /// Deliberately dumb about WHEN it shoots: fixed wall-clock intervals from race start.
    /// A frame chosen by a rule ("at the apex", "on a crest") would be a better picture and
    /// a worse instrument, because the rule changes what it captures whenever the track
    /// changes. Fixed timing means two runs are comparable.
    /// </summary>
    public sealed class RaceShotCapture : MonoBehaviour
    {
        /// <summary>Set by the editor tool before entering play mode.</summary>
        public const string ArmedKey = "rq_shots_armed";
        public const string OutDirKey = "rq_shots_dir";

        private const int Shots = 6;
        private const float FirstShotAt = 3.0f;    // let the countdown clear
        private const float Interval = 4.0f;

        private string _dir;

        public static void Spawn(string outDir)
        {
            var go = new GameObject("RaceShotCapture");
            DontDestroyOnLoad(go);
            go.AddComponent<RaceShotCapture>()._dir = outDir;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);

            // Hands off the wheel. Without this the car sits on the grid and every shot is
            // the same frame — a harness that never moves is a screenshot, not a lap.
            // Retried because the track path is built by the scene's own bootstrap and may
            // not exist on the first frame.
            bool driving = false;
            for (int i = 0; i < 60 && !driving; i++)
            {
                driving = Vehicle.XTenAutopilot.Install();
                if (!driving) yield return new WaitForSeconds(0.25f);
            }
            Debug.Log(driving
                ? "[SHOTS] autopilot engaged"
                : "[SHOTS] WARNING autopilot could not start - shots will be a parked car");

            yield return new WaitForSeconds(FirstShotAt);

            for (int i = 0; i < Shots; i++)
            {
                // WaitForEndOfFrame matters: capture before it and you get the frame
                // without the HUD, which is most of what there is to look at.
                yield return new WaitForEndOfFrame();

                string path = Path.Combine(_dir, $"race_{i:00}.png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log($"[SHOTS] {path}");

                yield return new WaitForSeconds(Interval);
            }

            Debug.Log($"[SHOTS] DONE - {Shots} frames in {_dir}");

#if UNITY_EDITOR
            // Leaving play mode running would block the next compile, and the whole point
            // is that nobody has to come back and press Stop.
            yield return new WaitForSeconds(1.0f);   // let the last PNG flush to disk
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
