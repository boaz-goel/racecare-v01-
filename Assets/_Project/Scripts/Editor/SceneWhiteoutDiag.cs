using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Finds what is filling the screen when a scene renders as a white sheet.
    ///
    /// A whiteout has only a few possible causes and they are hard to tell apart from a
    /// screenshot: something enormous and bright in front of the camera, a runaway emissive
    /// material, or a broken/missing shader falling back to white. This lists the biggest
    /// renderers with their shaders and colours so the culprit is named rather than guessed.
    /// </summary>
    public static class SceneWhiteoutDiag
    {
        public static void Run()
        {
            string sceneName = System.Environment.GetEnvironmentVariable("RQ_SCENE");
            if (string.IsNullOrEmpty(sceneName)) sceneName = "Race_PirateIsland";
            EditorSceneManager.OpenScene($"Assets/_Project/Scenes/{sceneName}.unity", OpenSceneMode.Single);

            var rends = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                              .Where(r => r.enabled && r.gameObject.activeInHierarchy)
                              .ToList();

            Debug.Log($"[DIAG] {sceneName}: {rends.Count} active renderer(s)");

            foreach (var r in rends.OrderByDescending(r => r.bounds.size.magnitude).Take(12))
            {
                var m = r.sharedMaterial;
                string shader = m != null && m.shader != null ? m.shader.name : "NULL-MATERIAL";
                string col = "-";
                float emissive = -1f;
                if (m != null)
                {
                    if (m.HasProperty("_BaseColor")) col = m.GetColor("_BaseColor").ToString("F2");
                    else if (m.HasProperty("_Color")) col = m.GetColor("_Color").ToString("F2");
                    if (m.HasProperty("_EmissionColor"))
                        emissive = m.GetColor("_EmissionColor").maxColorComponent;
                }
                Debug.Log($"[DIAG]   size={r.bounds.size.magnitude,9:F0}  {Path(r.transform),-42} " +
                          $"shader='{shader}' base={col} emissiveMax={emissive:F2}");
            }

            // Lighting can whiteout a scene on its own.
            Debug.Log($"[DIAG] ambientMode={RenderSettings.ambientMode} " +
                      $"ambientLight={RenderSettings.ambientLight:F2} " +
                      $"ambientIntensity={RenderSettings.ambientIntensity:F2} " +
                      $"fog={RenderSettings.fog} fogColor={RenderSettings.fogColor:F2} " +
                      $"fogDensity={RenderSettings.fogDensity:F4} fogMode={RenderSettings.fogMode}");

            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                Debug.Log($"[DIAG] light {Path(l.transform)}: type={l.type} intensity={l.intensity:F2} " +
                          $"color={l.color:F2} enabled={l.enabled}");

            var vols = Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None);
            foreach (var v in vols)
                Debug.Log($"[DIAG] volume {Path(v.transform)}: global={v.isGlobal} weight={v.weight:F2} " +
                          $"priority={v.priority} profile={(v.sharedProfile != null ? v.sharedProfile.name : "none")}");
        }

        private static string Path(Transform t)
        {
            var parts = new List<string>();
            while (t != null && parts.Count < 4) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }
    }
}
