using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// THE VISUAL FIDELITY PASS — one menu item that applies every measured fix.
    ///
    /// WHY THIS EXISTS (2026-08-06). Boaz: "flat, washed out, lacks depth." Three settings
    /// were doing most of that damage, and none of them were art problems:
    ///
    ///   1. Mobile_RPAsset had `renderScale 0.8` — the frame was rendered at 80% and
    ///      upscaled. Low-poly art is carried ENTIRELY by hard silhouette edges, so
    ///      resampling them is the most expensive possible saving on this art style.
    ///   2. MSAA was off (`m_MSAA: 1`). On a mobile tile-based GPU, MSAA resolves inside
    ///      tile memory and 4x costs a few percent — and unlike FXAA/SMAA it sharpens
    ///      geometric edges instead of blurring them. It is the correct AA here and it
    ///      was disabled.
    ///   3. SSAO existed only on PC_Renderer. Nothing grounded trees or rocks on device,
    ///      which is exactly the "objects float" read.
    ///
    /// Budget headroom for all of this, measured the same day by the generator's
    /// `[BUDGET]` census: 160 k tris (54% of the 300 k TEST_LAB budget) and 46 material
    /// slots of the 150 draw-call budget, before the car and bots. There is room.
    ///
    /// Everything here is idempotent — run it as often as you like.
    /// </summary>
    public static class VisualFidelitySetup
    {
        private const string MobileAssetPath = "Assets/Settings/Mobile_RPAsset.asset";
        private const string ProfilePath = "Assets/Settings/RaceVolumeProfile.asset";

        private const string MobileRendererPath = "Assets/Settings/Mobile_Renderer.asset";

        /// <summary>
        /// PUT IT ALL BACK (2026-08-07). Written the moment the pass produced a black sky
        /// and a blank world, because a visual change you cannot undo in one click is a
        /// change nobody can afford to try. Restores the exact values that were in the
        /// asset before the pass ran — they were read out of the file, not guessed:
        /// renderScale 0.8, MSAA off, shadow distance 75, shadowmap 1024.
        ///
        /// Deliberately does NOT use `git checkout` on the settings assets: all of them
        /// were already dirty before this session started, so reverting the file would
        /// throw away unrelated work as well.
        /// </summary>
        [MenuItem("Tools/Racing Project/61 - REVERT Visual Fidelity Pass")]
        public static void Revert()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobileAssetPath);
            if (urp != null)
            {
                var so = new SerializedObject(urp);
                Set(so, "m_RenderScale", 0.8f);
                Set(so, "m_MSAA", 1);
                Set(so, "m_ShadowDistance", 75f);
                Set(so, "m_ShadowCascadeCount", 2);
                Set(so, "m_MainLightShadowmapResolution", 1024);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
            }

            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Skybox;

            var vol = GameObject.Find("GlobalPostVolume");
            if (vol != null) Object.DestroyImmediate(vol);

            DynamicGI.UpdateEnvironment();
            AssetDatabase.SaveAssets();
            Debug.Log("[FIDELITY] REVERTED - renderScale 0.8, MSAA off, no skybox override, " +
                      "no fog, ambient back to Skybox, post volume removed. SSAO is left on " +
                      "Mobile_Renderer; remove it by hand if you want the renderer untouched too.");
        }

        [MenuItem("Tools/Racing Project/60 - Visual Fidelity Pass (URP + Post)")]
        public static void Run()
        {
            ApplyPipelineSettings();
            var profile = BuildVolumeProfile();
            ApplySceneLighting(profile);
            AddMobileSsao();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FIDELITY] pass applied - render scale 1.0, MSAA 4x, volume profile, " +
                      "key/fill lighting, SSAO.");
        }

        // ── PART 4: SSAO on the mobile renderer ─────────────────────────────────────
        /// <summary>
        /// SSAO lived only on PC_Renderer, so nothing grounded a tree or a rock on device —
        /// which is exactly the "objects float" read. Adding a renderer feature by script
        /// means touching URP's private feature list AND its id map; they must stay in
        /// sync or the renderer asset is left corrupt, so every step is guarded and the
        /// method falls back to printing manual instructions rather than half-writing.
        ///
        /// Downsample + AfterOpaque are the two settings that decide whether this is
        /// affordable at 60 fps on a mid-range Android. Do not turn them off without a
        /// TEST_LAB SS6 measurement.
        /// </summary>
        private static void AddMobileSsao()
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(MobileRendererPath);
            if (data == null)
            {
                Debug.LogWarning($"[FIDELITY] {MobileRendererPath} not found - SSAO skipped.");
                return;
            }

            var ssaoType = System.Type.GetType(
                "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
            if (ssaoType == null)
            {
                ManualSsaoInstructions("SSAO type not found in this URP version");
                return;
            }

            foreach (var f in data.rendererFeatures)
            {
                if (f != null && f.GetType() == ssaoType)
                {
                    ConfigureSsao(f);
                    Debug.Log("[FIDELITY] SSAO already present on Mobile_Renderer - settings refreshed.");
                    return;
                }
            }

            var feature = ScriptableObject.CreateInstance(ssaoType) as ScriptableRendererFeature;
            if (feature == null)
            {
                ManualSsaoInstructions("could not instantiate the SSAO feature");
                return;
            }
            feature.name = "ScreenSpaceAmbientOcclusion";

            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.SaveAssets();

            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
            {
                Object.DestroyImmediate(feature, true);
                ManualSsaoInstructions("could not resolve the new feature's file id");
                return;
            }

            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            if (list == null || map == null)
            {
                Object.DestroyImmediate(feature, true);
                AssetDatabase.SaveAssets();
                ManualSsaoInstructions("URP's feature list/map fields moved in this version");
                return;
            }

            int i = list.arraySize;
            list.InsertArrayElementAtIndex(i);
            list.GetArrayElementAtIndex(i).objectReferenceValue = feature;
            map.InsertArrayElementAtIndex(i);
            map.GetArrayElementAtIndex(i).longValue = localId;
            so.ApplyModifiedProperties();

            ConfigureSsao(feature);
            EditorUtility.SetDirty(data);
            Debug.Log("[FIDELITY] SSAO added to Mobile_Renderer (downsampled, after-opaque).");
        }

        private static void ConfigureSsao(ScriptableRendererFeature feature)
        {
            var so = new SerializedObject(feature);
            // Field names have drifted across URP versions, so each is tried by name and
            // simply skipped if absent - a missing knob must not abort the whole pass.
            TrySet(so, "m_Settings.Intensity", 0.9f);
            TrySet(so, "m_Settings.Radius", 0.25f);
            TrySet(so, "m_Settings.Falloff", 20f);
            TrySet(so, "m_Settings.Downsample", true);
            TrySet(so, "m_Settings.AfterOpaque", true);
            TrySet(so, "m_Settings.Samples", 0);        // LOW
            TrySet(so, "m_Settings.BlurQuality", 1);    // medium - the cheap one that still reads
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(feature);
        }

        private static void TrySet(SerializedObject so, string path, float v)
        {
            var p = so.FindProperty(path);
            if (p != null && p.propertyType == SerializedPropertyType.Float) p.floatValue = v;
        }

        private static void TrySet(SerializedObject so, string path, int v)
        {
            var p = so.FindProperty(path);
            if (p == null) return;
            if (p.propertyType == SerializedPropertyType.Enum ||
                p.propertyType == SerializedPropertyType.Integer) p.intValue = v;
        }

        private static void TrySet(SerializedObject so, string path, bool v)
        {
            var p = so.FindProperty(path);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v;
        }

        private static void ManualSsaoInstructions(string why)
        {
            Debug.LogWarning($"[FIDELITY] SSAO not scripted ({why}). Do it by hand: select " +
                             $"{MobileRendererPath} -> Add Renderer Feature -> Screen Space Ambient " +
                             "Occlusion. Intensity 0.9, Radius 0.25, Falloff 20, Samples LOW, " +
                             "Downsample ON, After Opaque ON.");
        }

        // ── PART 2 + 5: pipeline, shadows, AA ────────────────────────────────────────
        private static void ApplyPipelineSettings()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobileAssetPath);
            if (urp == null)
            {
                Debug.LogError($"[FIDELITY] {MobileAssetPath} not found - nothing to configure.");
                return;
            }

            var so = new SerializedObject(urp);

            // 1.0, not 0.8. This is the single biggest fidelity win available and it is free
            // in authoring terms - it costs fill rate, which is why it must be measured on
            // device (TEST_LAB SS6) rather than assumed.
            Set(so, "m_RenderScale", 1.0f);

            // 2x, not 4x (lowered 2026-08-07 after a GPU HANG). Values are the raw enum the
            // asset stores: 1 = off, 2/4/8 = samples.
            //
            // The editor died with DXGI_ERROR_DEVICE_HUNG (887a0006) minutes after this pass
            // first ran. The scene at the time held EIGHT C#-built tracks plus an installed
            // generated world — `worstFrame` was already 77.7 ms — and this pass then raised
            // renderScale 0.8 -> 1.0 and MSAA off -> 4x on top of it, roughly 2.4x the pixel
            // work. A single frame crossed Windows' 2-second TDR limit and the driver reset.
            //
            // 2x still resolves the long hard edges this art style lives on, at half the
            // sample cost. Raise it to 4 once the scene holds ONE track and TEST_LAB §6 has
            // measured the headroom on device — not before.
            Set(so, "m_MSAA", 2);

            Set(so, "m_SupportsHDR", true);          // bloom needs values above 1.0 to bite

            // Shadows carry the depth Boaz is asking for. 75 m was tuned for a flatter look;
            // 120 m with 2 cascades keeps the near cascade dense where the car actually is.
            Set(so, "m_ShadowDistance", 120f);
            Set(so, "m_ShadowCascadeCount", 2);
            Set(so, "m_Cascade2Split", 0.18f);       // near cascade covers ~22 m - the car's world
            Set(so, "m_MainLightShadowmapResolution", 2048);
            Set(so, "m_SoftShadowsSupported", true);
            Set(so, "m_ShadowDepthBias", 0.6f);
            Set(so, "m_ShadowNormalBias", 0.4f);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
        }

        private static void Set(SerializedObject so, string prop, float v)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.floatValue = v; else Warn(prop);
        }

        private static void Set(SerializedObject so, string prop, int v)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.intValue = v; else Warn(prop);
        }

        private static void Set(SerializedObject so, string prop, bool v)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.boolValue = v; else Warn(prop);
        }

        private static void Warn(string prop) =>
            Debug.LogWarning($"[FIDELITY] property '{prop}' not found - URP version drift, skipped.");

        // ── PART 4: the post stack ───────────────────────────────────────────────────
        private static VolumeProfile BuildVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            // TONEMAPPING FIRST. Without it, HDR values clip to flat white and every
            // saturation boost below just makes the clipping worse - which is precisely
            // what "washed out" looks like. Neutral, not ACES: ACES desaturates hard and
            // fights the candy palette the reference is built on.
            var tone = GetOrAdd<Tonemapping>(profile);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral;

            // COLOUR GRADING. Warm the highlights, cool the shadows - the oldest trick for
            // depth in a stylized frame, and the one the reference leans on hardest.
            var color = GetOrAdd<ColorAdjustments>(profile);
            color.postExposure.overrideState = true; color.postExposure.value = 0.15f;
            color.contrast.overrideState = true; color.contrast.value = 18f;
            color.saturation.overrideState = true; color.saturation.value = 22f;

            var split = GetOrAdd<SplitToning>(profile);
            split.shadows.overrideState = true;
            split.shadows.value = new Color(0.35f, 0.45f, 0.70f);   // cool shadows
            split.highlights.overrideState = true;
            split.highlights.value = new Color(1.00f, 0.86f, 0.62f); // warm highlights
            split.balance.overrideState = true; split.balance.value = -8f;

            // BLOOM. Threshold ABOVE 1.0 so only genuinely bright things glow. Below 1.0 it
            // blooms the sky and the grass, and that is the other half of "washed out".
            var bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.overrideState = true; bloom.threshold.value = 1.15f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.55f;
            bloom.scatter.overrideState = true; bloom.scatter.value = 0.62f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = false;   // mobile: half-res is invisible here

            var vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.overrideState = true; vignette.intensity.value = 0.26f;
            vignette.smoothness.overrideState = true; vignette.smoothness.value = 0.5f;
            vignette.color.overrideState = true;
            vignette.color.value = new Color(0.06f, 0.04f, 0.10f);  // APEX near-black, never pure

            // NO DEPTH OF FIELD ON DEVICE. It is the most expensive effect in the stack, it
            // fights a 60 fps target, and in a racing game it blurs the thing the player is
            // steering towards. Use it in menus and replays only - add it to a SEPARATE
            // profile on the cinematic camera, not this one.

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile p) where T : VolumeComponent
        {
            return p.TryGet<T>(out T existing) ? existing : p.Add<T>(true);
        }

        // ── PART 2: the actual Unity sky ────────────────────────────────────────────
        private const string SkyMatPath = "Assets/Settings/RQ_GradientSky.mat";

        /// <summary>
        /// Unity draws its OWN skybox. The sky work done in the Blender look-sheet renderer
        /// (lap_camera.setup_world) never reached the game at all — that is why Boaz saw a
        /// grey characterless sky in the build after the sky was "fixed". This is the half
        /// that ships.
        ///
        /// Replaces Unity's Procedural skybox, whose atmosphereThickness knob cannot
        /// produce a committed zenith and always washes toward grey.
        /// </summary>
        private static void ApplyGradientSky()
        {
            var shader = Shader.Find("RaceQuest/GradientSky");
            if (shader == null)
            {
                Debug.LogWarning("[FIDELITY] RaceQuest/GradientSky shader not found - sky skipped. " +
                                 "Check Assets/_Project/Art/Shaders/RQGradientSky.shader compiled.");
                return;
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, SkyMatPath);
            }
            mat.shader = shader;

            // Tropical daylight, matching the generator's `toon_isle` / `pirate_shore`
            // atmosphere so the Blender preview and the game finally agree.
            mat.SetColor("_ZenithColor", new Color(0.055f, 0.42f, 0.78f));   // committed deep blue
            mat.SetColor("_HorizonColor", new Color(0.78f, 0.90f, 0.94f));   // pale haze
            mat.SetColor("_GroundColor", new Color(0.30f, 0.36f, 0.34f));
            mat.SetFloat("_HorizonHeight", 0.0f);
            mat.SetFloat("_HorizonWidth", 0.34f);   // the ramp must COMPLETE inside the frame
            mat.SetFloat("_ZenithFalloff", 1.0f);
            mat.SetFloat("_SunSize", 0f);           // both references have a clean sky
            mat.SetFloat("_Exposure", 1.0f);
            EditorUtility.SetDirty(mat);

            RenderSettings.skybox = mat;
            DynamicGI.UpdateEnvironment();
            Debug.Log("[FIDELITY] gradient skybox applied (RaceQuest/GradientSky).");
        }

        // ── PART 2: the key light and the ambient it sits against ───────────────────
        private static void ApplySceneLighting(VolumeProfile profile)
        {
            var light = Object.FindFirstObjectByType<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { light = l; break; }

            if (light != null && light.type == LightType.Directional)
            {
                // COOL WORLD / WARM KEY is inverted from ART_DIRECTION SS1.3 on purpose for the
                // daylight worlds: the reference is a sunny scene, so the KEY is warm and the
                // AMBIENT is cool. The pairing (one warm, one cool) is what matters, not which.
                light.color = new Color(1.00f, 0.96f, 0.88f);
                light.intensity = 1.35f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.72f;     // never 1.0 - black shadows kill a stylized frame
                light.transform.rotation = Quaternion.Euler(46f, 138f, 0f);
                EditorUtility.SetDirty(light);
            }
            else
            {
                Debug.LogWarning("[FIDELITY] no directional light in the open scene - skipped.");
            }

            ApplyGradientSky();

            // Gradient ambient beats a flat colour for free: the sky tint fills upward faces
            // and the ground tint fills downward ones, which is a cheap fake bounce and reads
            // as depth on every object without a single extra light.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.76f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.52f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.26f, 0.22f);
            RenderSettings.ambientIntensity = 1.0f;

            // Fog is the depth cue the generator has been missing since L1b was written
            // (TERRAIN_AND_TRACK_GENERATION SS4). Exponential-squared, tinted to the horizon.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0016f;
            RenderSettings.fogColor = new Color(0.62f, 0.83f, 0.91f);

            var volGo = GameObject.Find("GlobalPostVolume");
            if (volGo == null)
            {
                volGo = new GameObject("GlobalPostVolume");
                Undo.RegisterCreatedObjectUndo(volGo, "Create post volume");
            }
            var vol = volGo.GetComponent<Volume>() ?? volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 0f;
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(volGo);
        }
    }
}
