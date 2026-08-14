using System.Text;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Lists every particle system on the player car, and kills them on demand.
    ///
    /// Boaz, 2026-08-11: "I can't find the smoke menu." The F6 panel does exist, but
    /// needing to find a hotkey, give the Game view focus and hunt a toggle is three
    /// steps too many for "make this go away". This is one click.
    ///
    /// It reports FIRST, because I do not actually know which system he is looking at.
    /// The tyre smoke and exhaust are already switched off, so the puffs in his screenshot
    /// are something else — SpeedMotes was deliberately left running, and older builds
    /// baked ExhaustVfx systems straight into the car prefab where no runtime switch
    /// reaches them. Guessing which to kill would repeat this week's mistake of turning
    /// off something that was not the problem.
    /// </summary>
    public static class CarParticleAudit
    {
        [MenuItem("Tools/Racing Project/70 Diagnostics/97 · Car Particles — list")]
        public static void List() => Run(false);

        [MenuItem("Tools/Racing Project/70 Diagnostics/98 · Car Particles — DISABLE ALL")]
        public static void Disable() => Run(true);

        private static void Run(bool kill)
        {
            var car = GameObject.Find("PlayerCar");
            if (car == null) { Debug.LogError("[PFX] No PlayerCar in this scene."); return; }

            var all = car.GetComponentsInChildren<ParticleSystem>(true);
            var sb = new StringBuilder($"\n[PFX] {all.Length} particle system(s) on PlayerCar\n");

            int disabled = 0;
            foreach (var ps in all)
            {
                var em = ps.emission;
                var main = ps.main;
                float rate = em.rateOverTime.constant;
                sb.AppendLine($"  {ps.name,-18} emission={(em.enabled ? "ON " : "off")} " +
                              $"rate={rate,7:F2}  maxParticles={main.maxParticles,5}  " +
                              $"active={(ps.gameObject.activeInHierarchy ? "yes" : "no")}  " +
                              $"alive={ps.particleCount}");

                if (kill && em.enabled)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    em.enabled = false;
                    EditorUtility.SetDirty(ps);
                    disabled++;
                }
            }

            if (kill)
            {
                sb.AppendLine($"\n  DISABLED {disabled} of them. Note: WheelSmokeVfx rebuilds its " +
                              "systems in Awake, so anything it owns comes back on the next Play " +
                              "unless its SmokeSettings switch is also off — which it now is for " +
                              "both smoke and dust.");
                if (!Application.isPlaying)
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                        UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            }
            else
            {
                sb.AppendLine("\n  Nothing changed — this only reports. Use menu 98 to disable.");
            }
            Debug.Log(sb.ToString());
        }
    }
}
