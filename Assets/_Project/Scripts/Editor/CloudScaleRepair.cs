using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Repairs cloud transforms already corrupted by the compounding world-space rotation in
    /// CartoonSkyEnvironment (fixed 2026-08-06). Saved scenes carry CloudBillboards at scale
    /// 536 with a position of 1e18, and every Cloud_* at scale 3.6e17 — white sprites large
    /// enough to fill the screen from anywhere in the world.
    ///
    /// The code fix stops it recurring; it cannot undo what is already serialised, so this
    /// pass rewrites the values. Puff scales are left alone: those are legitimately
    /// non-uniform and are what the drift bug fed on, not what it broke.
    /// </summary>
    public static class CloudScaleRepair
    {
        public static void Run()
        {
            var scenes = Directory.GetFiles("Assets/_Project/Scenes", "*.unity")
                                  .OrderBy(p => p).ToArray();
            int scenesFixed = 0, nodesFixed = 0;

            foreach (var path in scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int fixedHere = 0;

                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    bool isCloudRoot = t.name == "CloudBillboards";
                    bool isCloud = t.name.StartsWith("Cloud_");
                    if (!isCloudRoot && !isCloud) continue;

                    var sc = t.localScale;
                    var pos = t.localPosition;
                    bool badScale = !Sane(sc.x) || !Sane(sc.y) || !Sane(sc.z) ||
                                    Mathf.Abs(sc.x - 1f) > 0.01f;
                    bool badPos = !Sane(pos.x) || !Sane(pos.y) || !Sane(pos.z);

                    if (!badScale && !badPos) continue;

                    t.localScale = Vector3.one;
                    if (badPos)
                        t.localPosition = isCloudRoot ? new Vector3(0f, 85f, 0f) : Vector3.zero;

                    fixedHere++;
                }

                if (fixedHere > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    scenesFixed++;
                    nodesFixed += fixedHere;
                    Debug.Log($"[CLOUDFIX] {Path.GetFileNameWithoutExtension(path)}: repaired {fixedHere} transform(s)");
                }
            }

            Debug.Log($"[CLOUDFIX] done — {nodesFixed} transform(s) across {scenesFixed} scene(s)");
        }

        /// <summary>Finite, and within a sane world scale. 1e17 is neither.</summary>
        private static bool Sane(float v) =>
            !float.IsNaN(v) && !float.IsInfinity(v) && Mathf.Abs(v) < 100000f;
    }
}
