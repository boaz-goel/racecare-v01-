using System.IO;
using RacingProject.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Headless road close-up. Opens a scene, plants a camera low over the racing surface
    /// and renders it to a PNG.
    ///
    /// Exists because road-surface work is invisible from code review and from a top-down
    /// preview alike: wheel-track wear, paint and grain only read from a driver's eye
    /// height. Verifying by screenshot is the only honest check, and doing it headlessly
    /// means it can run per-scene without the editor open.
    ///
    ///   RQ_SCENE=Race_StaticAlley Unity -batchmode -quit \
    ///     -executeMethod RacingProject.EditorTools.RoadShotTool.Capture
    /// </summary>
    public static class RoadShotTool
    {
        private const int Width = 1280;
        private const int Height = 720;

        /// <summary>
        /// Every race scene in one editor launch. Opening Unity per scene costs more than
        /// the renders do, so a comparison set is only practical batched.
        /// </summary>
        public static void CaptureAll()
        {
            string[] scenes =
            {
                "Race_StaticAlley", "Race_VulturePass", "Race_DriftwoodBay",
                "Race_TropicanaDownhill", "Race_VolcanoLava",
            };

            int ok = 0;
            foreach (var name in scenes)
            {
                if (!File.Exists($"Assets/_Project/Scenes/{name}.unity"))
                {
                    Debug.LogWarning($"[ROADSHOT] skipping missing scene: {name}");
                    continue;
                }
                System.Environment.SetEnvironmentVariable("RQ_SCENE", name);
                System.Environment.SetEnvironmentVariable("RQ_SHOT",
                    Path.Combine(Directory.GetCurrentDirectory(), "Build", "RoadShots", name + ".png"));
                try { CaptureOne(); ok++; }
                catch (System.Exception e) { Debug.LogError($"[ROADSHOT] {name} failed: {e.Message}"); }
            }
            Debug.Log($"[ROADSHOT] captured {ok}/{scenes.Length} scene(s)");
        }

        public static void Capture() => CaptureOne();

        private static void CaptureOne()
        {
            string sceneName = System.Environment.GetEnvironmentVariable("RQ_SCENE");
            if (string.IsNullOrEmpty(sceneName)) sceneName = "Race_StaticAlley";

            string outPath = System.Environment.GetEnvironmentVariable("RQ_SHOT");
            if (string.IsNullOrEmpty(outPath))
                outPath = Path.Combine(Directory.GetCurrentDirectory(), "Build", sceneName + "_road.png");

            string scenePath = $"Assets/_Project/Scenes/{sceneName}.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogError($"[ROADSHOT] scene not found: {scenePath}");
                return;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            if (!FindRoadView(out Vector3 eye, out Vector3 look))
            {
                Debug.LogError("[ROADSHOT] could not locate a road surface in " + sceneName);
                return;
            }

            var roadDbg = FindRoadRenderer();
            Debug.Log($"[ROADSHOT] {sceneName}: eye={eye:F1} look={look:F1} " +
                      $"roadBounds={(roadDbg != null ? roadDbg.bounds.ToString("F0") : "none")}");

            var camGo = new GameObject("RoadShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 2000f;
            cam.allowHDR = true;
            var urp = cam.GetUniversalAdditionalCameraData();
            // RQ_NOPOST=1 renders without post. An emissive-heavy scene (the lava world's
            // fissures run emission 3-9) can blow the whole frame out through bloom/exposure,
            // and a white rectangle tells you nothing about the road.
            bool noPost = System.Environment.GetEnvironmentVariable("RQ_NOPOST") == "1";
            if (urp != null) urp.renderPostProcessing = !noPost;

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.DefaultHDR);
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply(false);
            RenderTexture.active = prev;

            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());

            cam.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);

            Debug.Log($"[ROADSHOT] {sceneName} -> {outPath}");
        }

        /// <summary>
        /// Driver's-eye framing. Uses the waypoint path when there is one so the shot looks
        /// ALONG the road (where wheel tracks read as lines rather than as a smudge); falls
        /// back to the Road renderer's bounds otherwise.
        /// </summary>
        private static bool FindRoadView(out Vector3 eye, out Vector3 look)
        {
            eye = look = Vector3.zero;

            var path = Object.FindFirstObjectByType<TrackPathWaypoints>();
            if (path != null && path.Count > 8)
            {
                // Try several points around the lap and take the first whose camera position
                // is in open air. On a track carved around a mountain — the volcano lap has a
                // 245m centre peak and extreme grades — the spot 7m behind a waypoint is very
                // often INSIDE the hillside, which renders a solid blown-out frame.
                int i = -1;
                Vector3 p = Vector3.zero, t = Vector3.forward;
                for (int k = 0; k < 8; k++)
                {
                    int cand = Mathf.Clamp(path.Count * (k + 1) / 9, 1, path.Count - 2);
                    Vector3 cp = path.GetCenter(cand);
                    Vector3 ct = path.GetTangent(cand).normalized;
                    if (ct.sqrMagnitude < 0.01f) ct = (path.GetCenter(cand + 1) - cp).normalized;

                    Vector3 candidateEye = cp + Vector3.up * 2.0f - ct * 7f;
                    if (Physics.CheckSphere(candidateEye, 1.5f)) continue;   // buried — try the next
                    i = cand; p = cp; t = ct;
                    break;
                }
                if (i < 0)
                {
                    Debug.LogWarning("[ROADSHOT] every sampled viewpoint was inside geometry — " +
                                     "falling back to the road mesh framing.");
                    var rr = FindRoadRenderer();
                    if (rr != null) return FrameFromRoadMesh(rr, out eye, out look);
                    i = Mathf.Clamp(path.Count / 8, 1, path.Count - 2);
                    p = path.GetCenter(i);
                    t = path.GetTangent(i).normalized;
                }

                // SANITY CHECK. The waypoint path and the road mesh must agree about where
                // the track is. On a generated lap the FBX is instantiated at an offset
                // (2000,0,2000) while the waypoint sidecar can be in its own space — put the
                // camera at a waypoint then and it lands 2km from the road, inside fog, and
                // renders a blank white frame. Verify against the actual road geometry.
                var roadRenderer = FindRoadRenderer();
                if (roadRenderer != null)
                {
                    var b = roadRenderer.bounds;
                    b.Expand(150f);
                    if (!b.Contains(p))
                    {
                        Debug.LogWarning($"[ROADSHOT] waypoint {p} is outside the road bounds " +
                                         $"{roadRenderer.bounds} — path and mesh are in different " +
                                         "spaces; using the mesh instead.");
                        return FrameFromRoadMesh(roadRenderer, out eye, out look);
                    }
                }

                eye = p + Vector3.up * 2.0f - t * 7f;
                look = p + t * 26f + Vector3.up * 0.6f;
                return true;
            }

            var road = FindRoadRenderer();
            if (road != null) return FrameFromRoadMesh(road, out eye, out look);
            return false;
        }

        private static Renderer FindRoadRenderer()
        {
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if (mf.gameObject.name == "Road")
                    return mf.GetComponent<Renderer>();
            return null;
        }

        /// <summary>
        /// Frame from the road mesh alone. A lap's bounds CENTRE sits inside the loop, off the
        /// tarmac, so aiming there would shoot across empty ground — the camera is pulled back
        /// to the bounds edge and aimed across the surface instead.
        /// </summary>
        private static bool FrameFromRoadMesh(Renderer road, out Vector3 eye, out Vector3 look)
        {
            var b = road.bounds;
            // A point on the ring rather than in the middle of it.
            Vector3 onRoad = new Vector3(b.center.x, b.center.y, b.min.z + b.size.z * 0.06f);
            eye = onRoad + new Vector3(0f, Mathf.Max(6f, b.size.y * 0.15f + 4f), -Mathf.Max(18f, b.size.z * 0.05f));
            look = onRoad + Vector3.forward * (b.size.z * 0.25f);
            return true;
        }
    }
}
