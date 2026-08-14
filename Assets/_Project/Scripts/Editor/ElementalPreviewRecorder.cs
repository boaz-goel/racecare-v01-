using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using RacingProject.VFX.Elemental;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Records a short demo clip of every <see cref="ElementType"/> — what the effect does and
    /// what it looks like — so the elemental library can be reviewed without launching the game.
    ///
    /// Deterministic by construction: it never enters play mode. `ParticleSystem.Simulate` steps
    /// the system by an exact delta per frame and the camera is driven off the frame index, so
    /// the same commit always produces the same clip. That makes the output diffable — re-record
    /// after a preset change and the difference on screen IS the change you made.
    ///
    /// Runs headless:
    ///   Unity.exe -batchmode -projectPath "&lt;proj&gt;" -quit ^
    ///     -executeMethod RacingProject.EditorTools.ElementalPreviewRecorder.RecordAll
    /// or from the editor via Tools ▸ Racing Project ▸ VFX ▸ Record Elemental Previews.
    /// </summary>
    public static class ElementalPreviewRecorder
    {
        private const int   Width    = 1280;
        private const int   Height   = 720;
        private const int   Fps      = 30;
        private const float Duration = 5.0f;   // seconds of clip
        private const float Warmup   = 1.2f;   // let the effect establish before frame 0
        private const float OrbitDps = 20f;    // camera degrees/sec — proves it is 3D

        private static float Dt => 1f / Fps;

        private static string OutRoot =>
            Path.Combine(Directory.GetCurrentDirectory(), "Build", "ElementalPreviews");

        [MenuItem("Tools/Racing Project/VFX/Record Elemental Previews")]
        public static void RecordAllFromMenu()
        {
            // The capture needs a scene it fully controls, so it replaces the open one.
            // Never do that to unsaved work without asking.
            if (!EditorUtility.DisplayDialog(
                    "Record Elemental Previews",
                    "This closes the current scene and builds a temporary capture stage.\n\n" +
                    "Unsaved changes will be lost unless you save now. Continue?",
                    "Record", "Cancel"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RecordAll();
        }

        public static void RecordAll()
        {
            var started = DateTime.Now;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Directory.CreateDirectory(OutRoot);
            BuildStage(out var cam, out var camPivot);

            var rt  = new RenderTexture(Width, Height, 24, RenderTextureFormat.DefaultHDR);
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var produced = new List<string>();

            try
            {
                foreach (ElementType type in Enum.GetValues(typeof(ElementType)))
                {
                    if (type == ElementType.None) continue;

                    var frameDir = Path.Combine(OutRoot, type.ToString());
                    if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
                    Directory.CreateDirectory(frameDir);

                    Debug.Log($"[ElementalPreview] recording {type} ...");
                    RecordOne(type, cam, camPivot, rt, tex, frameDir);

                    var mp4 = Encode(frameDir, type.ToString());
                    if (mp4 != null) produced.Add(mp4);
                }
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }

            Debug.Log($"[ElementalPreview] done in {(DateTime.Now - started).TotalSeconds:F1}s — " +
                      $"{produced.Count} clip(s) in {OutRoot}");
        }

        private static void RecordOne(ElementType type, Camera cam, Transform camPivot,
                                      RenderTexture rt, Texture2D tex, string frameDir)
        {
            var fx = ElementalEffect.Spawn(type, new Vector3(0f, 0.12f, 0f));

            // Warm up in real steps rather than one big Simulate: the light flicker and the
            // bolt geometry advance per step, and layers have staggered start delays, so a
            // single jump would land them all in the wrong phase relative to each other.
            foreach (var ps in fx.Layers)
                ps.Simulate(0f, false, true, true);

            int warmSteps = Mathf.RoundToInt(Warmup * Fps);
            for (int i = 0; i < warmSteps; i++) fx.Advance(Dt, true);

            int frames = Mathf.RoundToInt(Duration * Fps);
            for (int i = 0; i < frames; i++)
            {
                fx.Advance(Dt, true);

                // Camera angle is a pure function of frame index — no wall-clock, no Random.
                camPivot.rotation = Quaternion.Euler(0f, 20f + i * (OrbitDps / Fps), 0f);

                cam.targetTexture = rt;
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = prev;

                File.WriteAllBytes(Path.Combine(frameDir, $"frame_{i:D4}.png"), tex.EncodeToPNG());
            }

            UnityEngine.Object.DestroyImmediate(fx.gameObject);
        }

        // ── the stage ────────────────────────────────────────────────────────────
        private static void BuildStage(out Camera cam, out Transform camPivot)
        {
            // Near-black, faintly violet: the APEX palette needs somewhere dark to glow into,
            // and a pure-black backdrop would hide the soft elements entirely.
            RenderSettings.ambientMode  = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.20f, 0.19f, 0.26f);

            var pivotGo = new GameObject("CamPivot");
            camPivot = pivotGo.transform;

            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(camPivot, false);
            camGo.transform.localPosition = new Vector3(0f, 1.9f, -4.6f);
            camGo.transform.LookAt(new Vector3(0f, 0.85f, 0f));

            cam = camGo.AddComponent<Camera>();
            cam.clearFlags      = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.050f, 0.085f);
            cam.fieldOfView     = 42f;
            cam.nearClipPlane   = 0.1f;
            cam.farClipPlane    = 60f;
            cam.allowHDR        = true;   // required, or the glow clips before bloom sees it

            var urp = cam.GetUniversalAdditionalCameraData();
            if (urp != null) urp.renderPostProcessing = true;

            // Bloom matched to the in-game values (ART_UPGRADE_PLAN A2) so a clip is an honest
            // preview of how the element reads in a race, not a glamour shot.
            var volGo = new GameObject("PreviewVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 100f;
            vol.profile  = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = vol.profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.9f);

            // A dim key light so the floor is legible and fire's point light has something to
            // pool on — without washing out the additive elements.
            var lightGo = new GameObject("FillLight");
            lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            var fill = lightGo.AddComponent<Light>();
            fill.type      = LightType.Directional;
            fill.intensity = 1.1f;
            fill.color     = new Color(0.7f, 0.72f, 0.9f);

            BuildFloor();
        }

        // A dark grid floor. It is not decoration: without a ground reference you cannot see
        // that fire rises and water falls, which is the entire point of the clips.
        private static void BuildFloor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.SetTexture("_BaseMap", MakeGridTexture(512, 64));
            mat.mainTexture = mat.GetTexture("_BaseMap");
            mat.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.68f));
            mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_BaseMap_ST"))
                mat.SetTextureScale("_BaseMap", new Vector2(4f, 4f));

            floor.GetComponent<MeshRenderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
        }

        private static Texture2D MakeGridTexture(int size, int cell)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat };

            var px = new Color32[size * size];
            var base_ = new Color32(42, 39, 56, 255);
            var line  = new Color32(96, 90, 132, 255);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = (x % cell == 0 || y % cell == 0) ? line : base_;

            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        // ── encode ───────────────────────────────────────────────────────────────
        private static string Encode(string frameDir, string name)
        {
            var outPath = Path.Combine(OutRoot, name + ".mp4");
            var pattern = Path.Combine(frameDir, "frame_%04d.png");

            var psi = new ProcessStartInfo
            {
                FileName  = "ffmpeg",
                Arguments = $"-y -loglevel error -framerate {Fps} -i \"{pattern}\" " +
                            $"-c:v libx264 -pix_fmt yuv420p -crf 20 -movflags +faststart \"{outPath}\"",
                UseShellExecute        = false,
                RedirectStandardError  = true,
                RedirectStandardOutput = true,
                CreateNoWindow         = true,
            };

            try
            {
                using (var p = Process.Start(psi))
                {
                    var err = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0)
                    {
                        Debug.LogWarning($"[ElementalPreview] ffmpeg failed for {name}: {err}");
                        return null;
                    }
                }
                return outPath;
            }
            catch (Exception e)
            {
                // Frames are still on disk, so the run is not wasted - say so plainly.
                Debug.LogWarning($"[ElementalPreview] ffmpeg unavailable ({e.Message}). " +
                                 $"PNG frames remain in {frameDir}.");
                return null;
            }
        }
    }
}
