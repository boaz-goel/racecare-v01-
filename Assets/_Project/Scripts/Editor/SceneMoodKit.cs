using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// One-call scene mood: warm sun with soft shadows, gentle distance fog, and a URP
    /// post-processing volume (bloom + vignette + saturation) so emissive lights actually glow.
    /// Applied automatically by every track build; also available as a standalone menu.
    /// </summary>
    public static class SceneMoodKit
    {
        private const string ProfilePath = "Assets/_Project/Art/SceneMoodProfile.asset";
        private const string VolumeName = "SceneMoodVolume";

        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/14 · Apply Scene Mood (Sun+Fog+Glow)", priority = 42)]
        public static void ApplyFromMenu()
        {
            Apply();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[MOOD] Sun, fog and post-processing applied.");
        }

        public static void Apply()
        {
            ApplySun();
            ApplyFog();
            ApplyPostVolume();
            ApplyCameraPost();
        }

        private static void ApplySun()
        {
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null)
            {
                var go = new GameObject("Directional Light");
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // GOLDEN HOUR: low late-afternoon sun with sunset warmth — long soft shadows,
            // orange-pink light. The procedural skybox reacts to the low angle and paints
            // the horizon in sunset tones by itself.
            sun.transform.rotation = Quaternion.Euler(16f, -48f, 0f);
            sun.color = new Color(1f, 0.66f, 0.42f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f; // long shadows, but keep the track readable
            RenderSettings.sun = sun;
            EditorUtility.SetDirty(sun);
        }

        private static void ApplyFog()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            // Sunset haze: warm rose-gold distance fog — parallax layers melt into the
            // evening light instead of blue daylight.
            RenderSettings.fogStartDistance = 150f;
            RenderSettings.fogEndDistance = 700f;
            RenderSettings.fogColor = new Color(0.96f, 0.74f, 0.58f);
        }

        private static void ApplyPostVolume()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art"))
                AssetDatabase.CreateFolder("Assets/_Project", "Art");

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            // Heal the asset: runtime code once injected overrides that are now destroyed.
            profile.components.RemoveAll(c => c == null);

            // Day tuning: bloom only on true emissives (start lights, brake lights).
            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.6f);

            if (!profile.TryGet(out Vignette vignette)) vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.4f);

            if (!profile.TryGet(out ColorAdjustments color)) color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(18f);          // sunset colors pop
            color.postExposure.Override(0.08f);
            color.colorFilter.Override(new Color(1f, 0.94f, 0.86f)); // golden wash

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volGo = GameObject.Find(VolumeName);
            if (volGo == null) volGo = new GameObject(VolumeName);
            var vol = volGo.GetComponent<Volume>();
            if (vol == null) vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(volGo);
        }

        private static void ApplyCameraPost()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = GameObject.Find("Main Camera");
                if (go != null) cam = go.GetComponent<Camera>();
            }
            if (cam == null) return;

            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            EditorUtility.SetDirty(cam);
        }
    }
}
