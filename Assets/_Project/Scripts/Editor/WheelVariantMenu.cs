using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>COSMETICS §10 — switch the PlayerCar between the three physical wheel
    /// variants in the editor (writes serialized fields + saves the scene, so the choice
    /// ships in the build; the phone can still cycle live via PlayerPrefs).</summary>
    public static class WheelVariantMenu
    {
        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Wheel Variant/1 · Baseline (r 0.42)")]
        private static void ApplyBaseline() => ApplyVariant(0);

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Wheel Variant/2 · Big +25% (r 0.52)")]
        private static void ApplyBig() => ApplyVariant(1);

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Wheel Variant/3 · Huge ×2 (r 0.84)")]
        private static void ApplyHuge() => ApplyVariant(2);

        private static void ApplyVariant(int index)
        {
            var car = RealisticControlApplier.FindPlayerCar();
            var vc = car != null ? car.GetComponent<VehicleController>() : null;
            if (vc == null)
            {
                Debug.LogWarning("[WHEELS] No PlayerCar / VehicleController in the scene.");
                return;
            }

            var v = WheelSizeVariants.All[index];
            var so = new SerializedObject(vc);
            so.FindProperty("_wheelRadius").floatValue = v.Radius;
            so.FindProperty("_wheelOffsetX").floatValue = v.OffsetX;
            so.FindProperty("_suspensionDistance").floatValue = v.SuspensionDistance;
            so.FindProperty("_suspensionSpring").floatValue = v.Spring;
            so.FindProperty("_suspensionDamper").floatValue = v.Damper;
            so.FindProperty("_wheelMass").floatValue = v.WheelMass;
            so.FindProperty("_wheelVisualScale").floatValue = v.VisualScale;
            so.ApplyModifiedPropertiesWithoutUndo();

            vc.RebuildWheels();
            vc.SnapToGround();
            PlayerPrefs.SetInt(WheelSizeVariants.Pref, index);
            PlayerPrefs.Save();

            EditorUtility.SetDirty(vc);
            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveScene(car.scene);
            Debug.Log($"[WHEELS] Editor variant applied + scene saved: {v.Name}");
        }
    }
}
