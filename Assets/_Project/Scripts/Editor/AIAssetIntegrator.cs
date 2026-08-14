using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Wires all AI-generated assets (session 2026-08-01) into the project:
    ///  • AnimatedSkin livery materials (5 sets: hexgrid/holo/magenta/carbon/lime)
    ///  • Neon Metropolis panoramic skybox on all race scenes
    ///  • Comic2DFx FX sprites already staged under Resources/FX/
    ///  • AnimatedSkin shader added to always-included list (APK white-square guard)
    ///
    /// Run: Tools → Racing Project → 60 · Integrate AI Assets
    /// Or batch: -executeMethod RacingProject.EditorTools.AIAssetIntegrator.IntegrateAndBuild
    /// </summary>
    public static class AIAssetIntegrator
    {
        // ── Paths ──────────────────────────────────────────────────────────────
        private const string LiveryRoot   = "Assets/_Project/Art/Textures/Liveries";
        private const string ThemeRoot    = "Assets/_Project/Art/Textures/Themes/NeonMetropolis";
        private const string PatternRoot  = "Assets/_Project/Art/Textures/Patterns";
        // Materials live under Resources/Skins so PlayerSkinApplier can Resources.Load<Material> them at runtime
        private const string MatRoot      = "Assets/Resources/Skins";
        private const string SkyboxMatPath = "Assets/_Project/Materials/Skybox_NeonMetropolis.mat";

        // Race scenes to receive the Neon Metropolis skybox
        private static readonly string[] RaceScenes =
        {
            "Assets/_Project/Scenes/Race_StaticAlley.unity",
            "Assets/_Project/Scenes/Race_VulturePass.unity",
            "Assets/_Project/Scenes/Race_DriftwoodBay.unity",
            "Assets/_Project/Scenes/Race_TropicanaDownhill.unity",
        };

        // ── Livery definitions ─────────────────────────────────────────────────
        private struct LiveryDef
        {
            public string Name;
            public string Diffuse, Normal, Emission;
            public Color  TintColor;
            public Color  EmissionColor;
            public float  EmissionIntensity;
            public int    AnimMode; // 0=Pulse, 1=Flow, 2=Breathe
        }

        private static readonly LiveryDef[] Liveries =
        {
            new LiveryDef
            {
                Name = "Skin_HexgridViolet",
                Diffuse   = LiveryRoot + "/hexgrid_diffuse.png",
                Normal    = LiveryRoot + "/hexgrid_normal.png",
                Emission  = LiveryRoot + "/hexgrid_emission.png",
                TintColor = new Color(0.541f, 0.361f, 1.0f),   // electric violet
                EmissionColor = new Color(0.541f, 0.361f, 1.0f),
                EmissionIntensity = 2.5f,
                AnimMode = 1, // Flow
            },
            new LiveryDef
            {
                Name = "Skin_Holographic",
                Diffuse   = LiveryRoot + "/holo_diffuse.png",
                Normal    = LiveryRoot + "/holo_normal.png",
                Emission  = LiveryRoot + "/holo_emission.png",
                TintColor = new Color(1f, 1f, 1f),
                EmissionColor = new Color(0.8f, 0.6f, 1.0f),
                EmissionIntensity = 2.0f,
                AnimMode = 2, // Breathe
            },
            new LiveryDef
            {
                Name = "Skin_MagentaFlame",
                Diffuse   = LiveryRoot + "/magenta_diffuse.png",
                Normal    = LiveryRoot + "/magenta_normal.png",
                Emission  = LiveryRoot + "/magenta_emission.png",
                TintColor = new Color(1.0f, 0.122f, 0.42f),    // ignition magenta
                EmissionColor = new Color(1.0f, 0.122f, 0.42f),
                EmissionIntensity = 3.0f,
                AnimMode = 0, // Pulse
            },
            new LiveryDef
            {
                Name = "Skin_CarbonStealth",
                Diffuse   = LiveryRoot + "/carbon_diffuse.png",
                Normal    = LiveryRoot + "/carbon_normal.png",
                Emission  = LiveryRoot + "/carbon_emission.png",
                TintColor = new Color(0.08f, 0.06f, 0.12f),
                EmissionColor = new Color(0.541f, 0.361f, 1.0f),
                EmissionIntensity = 1.2f,
                AnimMode = 2, // Breathe
            },
            new LiveryDef
            {
                Name = "Skin_LimeLightning",
                Diffuse   = LiveryRoot + "/lime_diffuse.png",
                Normal    = LiveryRoot + "/lime_normal.png",
                Emission  = LiveryRoot + "/lime_emission.png",
                TintColor = new Color(0.776f, 1.0f, 0.239f),   // redline lime
                EmissionColor = new Color(0.776f, 1.0f, 0.239f),
                EmissionIntensity = 3.5f,
                AnimMode = 0, // Pulse
            },

            // ── V1 skins 6-10 (CAR_DESIGN_PIPELINE.md §6 recipe B — "no Blender
            // needed"): solid palette tint + emission, no livery texture. All
            // colors come straight from the locked APEX palette (ART_DIRECTION §1.1).
            new LiveryDef
            {
                Name = "Skin_AmberBlaze",
                TintColor = new Color(1.0f, 0.541f, 0.0f),      // afterburn amber
                EmissionColor = new Color(1.0f, 0.122f, 0.42f), // ignition magenta
                EmissionIntensity = 3.0f,
                AnimMode = 0, // Pulse
            },
            new LiveryDef
            {
                Name = "Skin_XenonPulse",
                TintColor = new Color(0.961f, 0.941f, 1.0f),    // xenon white
                EmissionColor = new Color(1.0f, 0.541f, 0.0f),  // afterburn amber
                EmissionIntensity = 2.2f,
                AnimMode = 1, // Flow
            },
            new LiveryDef
            {
                Name = "Skin_SlatePhantom",
                TintColor = new Color(0.431f, 0.384f, 0.533f),  // slate haze
                EmissionColor = new Color(0.776f, 1.0f, 0.239f),// redline lime
                EmissionIntensity = 1.8f,
                AnimMode = 2, // Breathe
            },
            new LiveryDef
            {
                Name = "Skin_VioletAmber",
                TintColor = new Color(0.541f, 0.361f, 1.0f),    // electric violet
                EmissionColor = new Color(1.0f, 0.541f, 0.0f),  // afterburn amber
                EmissionIntensity = 2.8f,
                AnimMode = 1, // Flow
            },
            new LiveryDef
            {
                Name = "Skin_NoirMagenta",
                TintColor = new Color(0.043f, 0.031f, 0.071f),  // near-black
                EmissionColor = new Color(1.0f, 0.122f, 0.42f), // ignition magenta
                EmissionIntensity = 2.5f,
                AnimMode = 0, // Pulse
            },
        };

        // ── Entry points ───────────────────────────────────────────────────────
        [MenuItem(RacingProjectMenuOrder.Root + "60 · Integrate AI Assets", priority = 600)]
        public static void Integrate()
        {
            Debug.Log("[AI-INTEGRATE] Starting asset integration...");

            AssetDatabase.Refresh();
            Directory.CreateDirectory(MatRoot);
            // Ensure Resources root exists so Unity treats it as a Resources folder
            Directory.CreateDirectory("Assets/Resources");

            FixNormalMaps();
            CreateLiveryMaterials();
            CreateSkyboxMaterial();
            ApplySkyboxToScenes();
            ApplyLiveryToPlayerCars();
            EnsureAnimatedSkinIncluded();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AI-INTEGRATE] Done. All AI assets wired. Run '50 · Build Android APK' next.");
        }

        /// <summary>Integrate and immediately build — for batch mode.</summary>
        public static void IntegrateAndBuild()
        {
            Integrate();
            AndroidPhoneBuildBuilder.BuildFromCommandLine();
        }

        // ── Step 1: Fix texture import settings ───────────────────────────────
        private static void FixNormalMaps()
        {
            string[] normals =
            {
                LiveryRoot + "/hexgrid_normal.png",
                LiveryRoot + "/holo_normal.png",
                LiveryRoot + "/magenta_normal.png",
                LiveryRoot + "/carbon_normal.png",
                LiveryRoot + "/lime_normal.png",
            };
            foreach (string p in normals)
            {
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                if (imp.textureType == TextureImporterType.NormalMap) continue;
                imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }

            // Skybox panorama: mark as Lightmap (no gamma correction, full latitude)
            var skyImp = AssetImporter.GetAtPath(ThemeRoot + "/skybox_panoramic.png") as TextureImporter;
            if (skyImp != null && skyImp.textureShape != TextureImporterShape.Texture2D)
            {
                skyImp.textureShape = TextureImporterShape.Texture2D;
                skyImp.mipmapEnabled = false;
                skyImp.maxTextureSize = 2048;
                skyImp.SaveAndReimport();
            }

            Debug.Log("[AI-INTEGRATE] Normal maps and skybox texture import settings fixed.");
        }

        // ── Step 2: AnimatedSkin livery materials ─────────────────────────────
        private static void CreateLiveryMaterials()
        {
            var shader = Shader.Find("Ignition/AnimatedSkin");
            if (shader == null)
            {
                Debug.LogError("[AI-INTEGRATE] Ignition/AnimatedSkin shader not found — check AnimatedSkin.shader.");
                return;
            }

            foreach (var def in Liveries)
            {
                string matPath = MatRoot + "/" + def.Name + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                var mat = existing != null ? existing : new Material(shader);
                mat.shader = shader;

                var diffuse  = string.IsNullOrEmpty(def.Diffuse)  ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(def.Diffuse);
                var normal   = string.IsNullOrEmpty(def.Normal)   ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(def.Normal);
                var emission = string.IsNullOrEmpty(def.Emission) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(def.Emission);

                if (diffuse  != null) mat.SetTexture("_BaseMap",      diffuse);
                if (normal   != null) mat.SetTexture("_BumpMap",      normal);
                if (emission != null) mat.SetTexture("_EmissionMask", emission);

                mat.SetColor("_TintColor",     def.TintColor);
                mat.SetColor("_EmissionColor", def.EmissionColor * def.EmissionIntensity);
                mat.SetFloat("_EmissionIntensity", def.EmissionIntensity);
                mat.SetFloat("_Metallic",   0.25f);
                mat.SetFloat("_Smoothness", 0.55f);
                mat.SetFloat("_AnimSpeed",  1.0f);
                mat.SetFloat("_FlowX", 1.0f);
                mat.SetFloat("_FlowY", 0.0f);

                // Set animation mode keyword
                mat.DisableKeyword("_ANIMMODE_PULSE");
                mat.DisableKeyword("_ANIMMODE_FLOW");
                mat.DisableKeyword("_ANIMMODE_BREATHE");
                switch (def.AnimMode)
                {
                    case 1: mat.EnableKeyword("_ANIMMODE_FLOW");    break;
                    case 2: mat.EnableKeyword("_ANIMMODE_BREATHE"); break;
                    default: mat.EnableKeyword("_ANIMMODE_PULSE");  break;
                }
                mat.EnableKeyword("_EMISSION");

                if (existing == null)
                    AssetDatabase.CreateAsset(mat, matPath);
                else
                    EditorUtility.SetDirty(mat);

                Debug.Log($"[AI-INTEGRATE] Material created: {matPath}");
            }
        }

        // ── Step 3: Neon Metropolis panoramic skybox material ─────────────────
        private static void CreateSkyboxMaterial()
        {
            var skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ThemeRoot + "/skybox_panoramic.png");
            if (skyTex == null)
            {
                Debug.LogWarning("[AI-INTEGRATE] Skybox panoramic texture not found — skybox skipped.");
                return;
            }

            var shader = Shader.Find("Skybox/Panoramic");
            if (shader == null) shader = Shader.Find("Skybox/6 Sided");
            if (shader == null) { Debug.LogWarning("[AI-INTEGRATE] No skybox shader found."); return; }

            var existing = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            var mat = existing != null ? existing : new Material(shader);
            mat.shader = shader;
            mat.SetTexture("_MainTex", skyTex);
            mat.SetFloat("_Exposure", 1.2f);

            if (existing == null)
                AssetDatabase.CreateAsset(mat, SkyboxMatPath);
            else
                EditorUtility.SetDirty(mat);

            Debug.Log($"[AI-INTEGRATE] Skybox material: {SkyboxMatPath}");
        }

        // ── Step 4: Apply skybox to all race scenes ───────────────────────────
        private static void ApplySkyboxToScenes()
        {
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (skyMat == null) { Debug.LogWarning("[AI-INTEGRATE] Skybox mat not found — skipping scene pass."); return; }

            foreach (string scenePath in RaceScenes)
            {
                if (!File.Exists(scenePath)) continue;
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                RenderSettings.skybox = skyMat;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[AI-INTEGRATE] Skybox applied to {scenePath}");
            }
        }

        // ── Step 5: Apply first livery to player car in each race scene ───────
        private static void ApplyLiveryToPlayerCars()
        {
            var hexgridMat = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/Skin_HexgridViolet.mat");
            if (hexgridMat == null) { Debug.LogWarning("[AI-INTEGRATE] Hexgrid skin not found — skipping car pass."); return; }

            foreach (string scenePath in RaceScenes)
            {
                if (!File.Exists(scenePath)) continue;
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                var playerCar = GameObject.Find("PlayerCar");
                if (playerCar == null)
                {
                    var ctrl = Object.FindAnyObjectByType<RacingProject.Vehicle.VehicleController>();
                    if (ctrl != null) playerCar = ctrl.gameObject;
                }
                if (playerCar == null) { Debug.LogWarning($"[AI-INTEGRATE] No PlayerCar in {scenePath}"); continue; }

                // Find the body renderer (has the most submeshes / the paint material)
                var renderers = playerCar.GetComponentsInChildren<MeshRenderer>(true);
                MeshRenderer bodyRenderer = null;
                int mostMats = 0;
                foreach (var r in renderers)
                {
                    if (r.sharedMaterials.Length > mostMats)
                    {
                        mostMats = r.sharedMaterials.Length;
                        bodyRenderer = r;
                    }
                }

                if (bodyRenderer != null)
                {
                    var mats = bodyRenderer.sharedMaterials;
                    mats[0] = hexgridMat; // slot 0 is always body paint
                    bodyRenderer.sharedMaterials = mats;
                    EditorUtility.SetDirty(bodyRenderer);
                    Debug.Log($"[AI-INTEGRATE] Hexgrid livery on PlayerCar in {scenePath}");
                }

                EditorSceneManager.SaveScene(scene);
            }
        }

        // ── Step 6: Always-include AnimatedSkin shader for APK build ─────────
        private static void EnsureAnimatedSkinIncluded()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;

            foreach (string name in new[]
            {
                "Ignition/AnimatedSkin",
                "Skybox/Panoramic",
                "Universal Render Pipeline/Unlit",
                "Universal Render Pipeline/Lit",
                "Sprites/Default",
            })
            {
                var sh = Shader.Find(name);
                if (sh == null) continue;
                bool found = false;
                for (int i = 0; i < arr.arraySize; i++)
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { found = true; break; }
                if (!found)
                {
                    int idx = arr.arraySize;
                    arr.InsertArrayElementAtIndex(idx);
                    arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    Debug.Log($"[AI-INTEGRATE] Added to always-included shaders: {name}");
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
