using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>Attach/remove the temporary Phase 0 drive diagnostics logger on the player car.</summary>
    public static class VehicleDiagnosticsAttacher
    {
        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Attach Drive Diagnostics (temp)", priority = RacingProjectMenuOrder.AdvancedRoot + 40)]
        public static void Attach()
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null)
            {
                Debug.LogError("[DIAG] No player car found in the scene.");
                return;
            }

            if (car.GetComponent<VehicleDriveDiagnostics>() == null)
            {
                car.AddComponent<VehicleDriveDiagnostics>();
                EditorUtility.SetDirty(car);
                EditorSceneManager.MarkSceneDirty(car.scene);
            }
            VehicleDriveDiagnostics.Enabled = true;
            Debug.Log("[DIAG] Drive diagnostics attached + enabled — press Play, hold throttle ~5s, exit Play, then read the Console.");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Remove Drive Diagnostics", priority = RacingProjectMenuOrder.AdvancedRoot + 41)]
        public static void Remove()
        {
            foreach (var diag in Object.FindObjectsByType<VehicleDriveDiagnostics>(FindObjectsSortMode.None))
                Object.DestroyImmediate(diag);
            VehicleDriveDiagnostics.Enabled = false;
            Debug.Log("[DIAG] Drive diagnostics removed.");
        }
    }
}
