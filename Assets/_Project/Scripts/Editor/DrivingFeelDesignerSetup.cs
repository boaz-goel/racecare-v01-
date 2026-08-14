using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.UI;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    public static class DrivingFeelDesignerSetup
    {
        private const string ProfilePath = "Assets/_Project/Data/Feel/Feel_RC_Buggy_Exploration.asset";

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Setup Driving Feel Designer", priority = RacingProjectMenuOrder.AdvancedRoot + 30)]
        public static void Setup()
        {
            var profile = EnsureProfileForEditor();
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null)
            {
                Debug.LogWarning("[FEEL] No PlayerCar — open Prototype scene first.");
                return;
            }

            var applier = car.GetComponent<DrivingFeelProfileApplier>();
            if (applier == null) applier = car.AddComponent<DrivingFeelProfileApplier>();

            var so = new SerializedObject(applier);
            so.FindProperty("_profile").objectReferenceValue = profile;
            so.FindProperty("_vehicle").objectReferenceValue = car.GetComponent<VehicleController>();
            so.FindProperty("_visuals").objectReferenceValue = car.GetComponent<VehicleSuspensionVisual>();
            so.ApplyModifiedPropertiesWithoutUndo();

            var hudExisting = GameObject.Find("DrivingFeelDesignerHud");
            if (hudExisting != null) Object.DestroyImmediate(hudExisting);

            var hudGo = new GameObject("DrivingFeelDesignerHud");
            var hud = hudGo.AddComponent<DrivingFeelDesignerHud>();
            var hudSo = new SerializedObject(hud);
            hudSo.FindProperty("_applier").objectReferenceValue = applier;
            hudSo.FindProperty("_profile").objectReferenceValue = profile;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            var tele = GameObject.Find("TelemetryOverlay");
            if (tele == null)
            {
                var tGo = new GameObject("TelemetryOverlay");
                var overlay = tGo.AddComponent<TelemetryOverlay>();
                var tSo = new SerializedObject(overlay);
                tSo.FindProperty("_vehicle").objectReferenceValue = car.GetComponent<VehicleController>();
                tSo.ApplyModifiedPropertiesWithoutUndo();
            }

            profile.ApplyBaseline(car.GetComponent<VehicleController>(), car.GetComponent<VehicleSuspensionVisual>());
            EditorUtility.SetDirty(car);
            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[FEEL] Driving Feel Designer ready — Play, F4 = sliders, F3 = telemetry.");
        }

        // Profile is created automatically by Setup Driving Feel Designer (menu 11).
        public static DrivingFeelProfile EnsureProfileForEditor()
        {
            var existing = AssetDatabase.LoadAssetAtPath<DrivingFeelProfile>(ProfilePath);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data"))
                AssetDatabase.CreateFolder("Assets/_Project", "Data");
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data/Feel"))
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Feel");

            var profile = ScriptableObject.CreateInstance<DrivingFeelProfile>();
            profile.profileName = "RC Buggy Exploration";
            AssetDatabase.CreateAsset(profile, ProfilePath);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}
