using RacingProject.Track;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Hangs the boost arcs under the player car, and retunes the shoulder pulse to fire
    /// on the turbo instead of on a beat.
    ///
    /// One menu item for both because they are one idea: the boost lights the car AND the
    /// track it is standing on.
    /// </summary>
    public static class BoostArcInstaller
    {
        [MenuItem("Tools/Racing Project/10 Tracks/A5 · Boost Electricity (car + shoulders)")]
        public static void Build()
        {
            var car = GameObject.Find("PlayerCar");
            if (car == null)
            {
                Debug.LogError("[BOOST] No PlayerCar in this scene.");
                return;
            }

            var old = car.transform.Find("BoostArcs");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var host = new GameObject("BoostArcs");
            host.transform.SetParent(car.transform, false);
            // at the rear axle, where a car actually puts its power down
            host.transform.localPosition = new Vector3(0f, 0f, -1.1f);
            var arcs = host.AddComponent<BoostGroundArcs>();
            arcs.arcCount = 4;

            // the shoulder lines switch from beat to boost
            int retuned = 0;
            foreach (var p in Object.FindObjectsByType<TrackEdgePulse>(FindObjectsSortMode.None))
            {
                p.driveFromBoost = true;
                // it can afford to be loud now: it only fires when the player asks for it,
                // where the constant beat version had to stay dim to be bearable
                p.peak = 16f;
                p.decay = 2.2f;
                EditorUtility.SetDirty(p);
                retuned++;
            }

            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                    UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());

            Debug.Log($"[BOOST] PASS — 4 ground arcs under the rear axle, and {retuned} shoulder " +
                      $"line(s) switched from beat to boost. Nothing renders until the turbo is " +
                      $"lit, and nothing rebuilds while it is off.");
        }
    }
}
