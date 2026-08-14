using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Data;
using RacingProject.GameFlow;

namespace RacingProject.EditorTools
{
    /// <summary>Builds Boot → Loading → MainMenu → Garage scenes and registers build order.</summary>
    public static class GameFlowSceneBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string ResourcesFolder = "Assets/_Project/Resources";
        private const string DataFolder = "Assets/_Project/Data/Vehicles";
        private const string SplashPath = "Assets/_Project/Art/UI/loading_splash.png";
        private const string SettingsAssetPath = ResourcesFolder + "/GameFlowSettings.asset";

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/01 · Build Game Flow (Menu + Garage)", priority = RacingProjectMenuOrder.BuildGameFlow)]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[FLOW] Exit Play Mode first.");
                return;
            }

            BuildInternal(showDialog: true);
        }

        public static void BuildSilent() => BuildInternal(showDialog: false);

        private static void BuildInternal(bool showDialog)
        {
            EnsureFolders();
            var settings = CreateOrUpdateSettings();
            CreateLoadingSplashTexture();
            settings.loadingSplash = AssetDatabase.LoadAssetAtPath<Texture2D>(SplashPath);

            BuildBootScene();
            BuildLoadingScene();
            BuildMainMenuScene();
            BuildGarageScene();
            EnsureRaceBootstrapInPrototype();

            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[FLOW] Game flow scenes built. Build order: Boot → Loading → MainMenu → Garage → Prototype.");
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Racing Project",
                    "Game flow ready.\n\n" +
                    "Boot → Loading → Main Menu → Garage → Race\n\n" +
                    "Press Play from Boot scene, or build APK (starts at Boot).",
                    "OK");
            }
        }

        public static void EnsureBuiltSilent()
        {
            if (!File.Exists(SettingsAssetPath) || !File.Exists($"{ScenesFolder}/Boot.unity"))
                BuildSilent();
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art"))
                AssetDatabase.CreateFolder("Assets/_Project", "Art");
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/UI"))
                AssetDatabase.CreateFolder("Assets/_Project/Art", "UI");
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
        }

        private static GameFlowSettings CreateOrUpdateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GameFlowSettings>(SettingsAssetPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<GameFlowSettings>();
                AssetDatabase.CreateAsset(settings, SettingsAssetPath);
            }

            settings.apexSpeedster = LoadVehicle("ApexSpeedster");
            settings.corneringSpecialist = LoadVehicle("CorneringSpecialist");
            settings.gtHybrid = LoadVehicle("GTHybrid");
            settings.realisticTuning = LoadVehicle("_Tuning_RealisticControl");
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static VehicleData LoadVehicle(string name) =>
            AssetDatabase.LoadAssetAtPath<VehicleData>($"{DataFolder}/{name}.asset");

        private static void CreateLoadingSplashTexture()
        {
            const int w = 1280;
            const int h = 720;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    var c = Color.Lerp(new Color(0.05f, 0.08f, 0.14f), new Color(0.1f, 0.28f, 0.38f), v);
                    c = Color.Lerp(c, new Color(0.35f, 0.75f, 0.95f), Mathf.Exp(-Mathf.Pow((u - 0.5f) * 2.8f, 2f)) * 0.35f);
                    if (v > 0.55f && v < 0.72f)
                        c = Color.Lerp(c, new Color(0.25f, 0.3f, 0.34f), 0.55f);
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            File.WriteAllBytes(SplashPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SplashPath);
            var importer = AssetImporter.GetAtPath(SplashPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }

        private static void BuildBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = CreateCamera(new Vector3(0f, 2f, -6f), Color.black);
            cam.clearFlags = CameraClearFlags.SolidColor;
            var flow = new GameObject("GameFlow");
            flow.AddComponent<BootLoader>();
            SaveScene("Boot");
        }

        private static void BuildLoadingScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera(new Vector3(0f, 1f, -5f), new Color(0.05f, 0.08f, 0.12f));
            var flow = new GameObject("GameFlow");
            flow.AddComponent<LoadingScreenController>();
            SaveScene("Loading");
        }

        private static void BuildMainMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateMenuLighting();
            CreateCamera(new Vector3(0f, 3f, -10f), new Color(0.04f, 0.06f, 0.1f));
            var flow = new GameObject("GameFlow");
            flow.AddComponent<MainMenuScreen>();
            SaveScene("MainMenu");
        }

        private static void BuildGarageScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateGarageLighting();
            // ABOVE THE CAR, FRONTAL, WITH A PINCH OF ROTATION. Boaz, 2026-08-13: the garage
            // camera "isn't positioned right — it should be above the car, frontal, with a
            // touch of rotation."
            //
            // It was at (0, 2.2, -7.5) looking at (0, 0.6, 0): a 12-degree pitch from seven
            // and a half metres back. That is nearly eye level and far away, so the car read
            // small and flat — the one place in the game whose entire job is to make the car
            // look good was framing it worse than the race does.
            //
            // (1.7, 4.3, -6.0) gives a 29-degree look-down and about 16 degrees of yaw. The
            // yaw is the "pinch": dead-on frontal flattens a car into a symmetrical shape
            // with no length, while a few degrees off-axis reveals the flank and reads as
            // three-quarter — which is why every car advert ever shot uses it.
            var cam = CreateCamera(new Vector3(1.7f, 4.3f, -6.0f), new Color(0.03f, 0.04f, 0.07f));
            cam.transform.LookAt(new Vector3(0f, 0.7f, 0f));

            var root = new GameObject("Garage");
            var selector = root.AddComponent<GarageCarSelector>();

            var slotA = CreateShowcaseCar(root.transform, "Slot_Apex", new Vector3(-4.5f, 0f, 0f),
                new Color(0.95f, 0.25f, 0.2f));
            var slotB = CreateShowcaseCar(root.transform, "Slot_Corner", new Vector3(0f, 0f, 0f),
                new Color(0.2f, 0.85f, 0.45f));
            var slotC = CreateShowcaseCar(root.transform, "Slot_GT", new Vector3(4.5f, 0f, 0f),
                new Color(0.35f, 0.75f, 1f));

            CreatePodium(slotA, 0.35f);
            CreatePodium(slotB, 0.35f);
            CreatePodium(slotC, 0.35f);

            var so = new SerializedObject(selector);
            so.FindProperty("_slotApex").objectReferenceValue = slotA;
            so.FindProperty("_slotCorner").objectReferenceValue = slotB;
            so.FindProperty("_slotGt").objectReferenceValue = slotC;
            so.ApplyModifiedPropertiesWithoutUndo();

            SaveScene("Garage");
        }

        private static void EnsureRaceBootstrapInPrototype()
        {
            if (!File.Exists($"{ScenesFolder}/Prototype.unity"))
            {
                Debug.LogWarning("[FLOW] Prototype.unity missing — run Quick Play Setup after this.");
                return;
            }

            var scene = EditorSceneManager.OpenScene($"{ScenesFolder}/Prototype.unity", OpenSceneMode.Single);
            if (Object.FindAnyObjectByType<RaceSessionBootstrap>() == null)
            {
                var go = new GameObject("RaceSessionBootstrap");
                go.AddComponent<RaceSessionBootstrap>();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        private static void UpdateBuildSettings()
        {
            var scenes = new[]
            {
                $"{ScenesFolder}/Boot.unity",
                $"{ScenesFolder}/Loading.unity",
                $"{ScenesFolder}/MainMenu.unity",
                $"{ScenesFolder}/Garage.unity",
                $"{ScenesFolder}/Prototype.unity"
            };

            var list = new EditorBuildSettingsScene[scenes.Length];
            for (int i = 0; i < scenes.Length; i++)
                list[i] = new EditorBuildSettingsScene(scenes[i], true);

            EditorBuildSettings.scenes = list;
            Debug.Log("[FLOW] Build settings: Boot is index 0 (APK entry).");
        }

        private static Camera CreateCamera(Vector3 pos, Color bg)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            go.transform.position = pos;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.fieldOfView = 55f;
            return cam;
        }

        private static void CreateMenuLighting()
        {
            var sun = new GameObject("Directional Light");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.95f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
        }

        private static void CreateGarageLighting()
        {
            CreateMenuLighting();

            void Spot(Vector3 pos, Color c, float intensity)
            {
                var go = new GameObject("Spot");
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = c;
                l.intensity = intensity;
                l.range = 14f;
                l.spotAngle = 55f;
            }

            Spot(new Vector3(-4.5f, 5f, -2f), new Color(1f, 0.5f, 0.35f), 2.2f);
            Spot(new Vector3(0f, 5.5f, -2f), new Color(0.6f, 0.9f, 1f), 2.4f);
            Spot(new Vector3(4.5f, 5f, -2f), new Color(0.5f, 0.8f, 1f), 2.2f);

            var fill = new GameObject("Fill");
            var fillL = fill.AddComponent<Light>();
            fillL.type = LightType.Point;
            fillL.intensity = 0.6f;
            fillL.range = 18f;
            fill.transform.position = new Vector3(0f, 1.5f, 3f);
        }

        private static Transform CreateShowcaseCar(Transform parent, string name, Vector3 localPos, Color bodyColor)
        {
            var car = new GameObject(name);
            car.transform.SetParent(parent, false);
            car.transform.localPosition = localPos;

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(car.transform, false);
            body.transform.localScale = new Vector3(1.7f, 0.55f, 3.4f);
            body.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            ApplyColor(body, bodyColor);

            foreach (var off in new[] { new Vector3(-0.75f, 0.28f, 1.1f), new Vector3(0.75f, 0.28f, 1.1f),
                         new Vector3(-0.75f, 0.28f, -1.1f), new Vector3(0.75f, 0.28f, -1.1f) })
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.transform.SetParent(car.transform, false);
                wheel.transform.localScale = new Vector3(0.55f, 0.18f, 0.55f);
                wheel.transform.localPosition = off;
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                ApplyColor(wheel, new Color(0.12f, 0.12f, 0.14f));
            }

            return car.transform;
        }

        private static void CreatePodium(Transform car, float height)
        {
            var podium = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            podium.name = "Podium";
            podium.transform.SetParent(car.parent, false);
            podium.transform.position = new Vector3(car.position.x, height * 0.5f, car.position.z);
            podium.transform.localScale = new Vector3(2.4f, height, 2.4f);
            ApplyColor(podium, new Color(0.18f, 0.2f, 0.26f));
        }

        private static void ApplyColor(GameObject go, Color c)
        {
            var rend = go.GetComponent<Renderer>();
            if (rend == null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            rend.sharedMaterial = new Material(shader) { color = c };
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static void SaveScene(string sceneName)
        {
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), $"{ScenesFolder}/{sceneName}.unity");
        }
    }
}
