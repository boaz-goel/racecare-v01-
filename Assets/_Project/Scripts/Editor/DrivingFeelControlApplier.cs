using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Data;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Stable ~150 km/h handling for the flat driving-feel test circuit (not 300 km/h forest preset).
    /// </summary>
    public static class DrivingFeelControlApplier
    {
        public static void ApplyToScene()
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null)
            {
                Debug.LogWarning("[DRIVE] No PlayerCar for driving-feel tuning.");
                return;
            }

            var controller = car.GetComponent<VehicleController>();
            var rb = car.GetComponent<Rigidbody>();
            if (controller == null || rb == null) return;

            var data = AssetDatabase.LoadAssetAtPath<VehicleData>(
                $"Assets/_Project/Data/Vehicles/{HandlingBaselineCheckpoint.TuningAssetName}.asset");
            if (data == null)
            {
                Debug.LogError("[DRIVE] Missing tuning asset.");
                return;
            }

            var dataField = typeof(VehicleController).GetField("_data",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            dataField?.SetValue(controller, data);

            var dataSo = new SerializedObject(data);
            dataSo.FindProperty("maxSpeed").floatValue = HandlingBaselineCheckpoint.MaxSpeedMs;
            dataSo.FindProperty("accelerationForce").floatValue = HandlingBaselineCheckpoint.AccelerationForce;
            dataSo.FindProperty("highSpeedSteerReduction").floatValue =
                HandlingBaselineCheckpoint.HighSpeedSteerReduction;
            dataSo.ApplyModifiedPropertiesWithoutUndo();

            rb.mass = RealisticControlBaseline.Mass;
            rb.linearDamping = HandlingBaselineCheckpoint.LinearDamping;
            rb.angularDamping = RealisticControlBaseline.AngularDamping;
            rb.centerOfMass = new Vector3(0f, RealisticControlBaseline.CenterOfMassY, 0f);
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            var ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("_linearDamping").floatValue = HandlingBaselineCheckpoint.LinearDamping;
            ctrlSo.FindProperty("_arcadeDriveGain").floatValue = HandlingBaselineCheckpoint.ArcadeDriveGain;
            ctrlSo.FindProperty("_steerResponse").floatValue = 12f;
            ctrlSo.FindProperty("_throttleResponse").floatValue = 3.2f;
            ctrlSo.FindProperty("_maxSteerAngle").floatValue = 28f;
            // THE FLOAT FIX (Boaz phone test — car floats on Tropicana/beach, fine on the
            // flat Aphrodite track): this applier is what the Tropicana build runs, and it
            // was NEVER baking downforce — so the car kept the old weak value (11-14) and
            // caught air on the fast descent. Bake the strong baseline (55) here too, so a
            // Tropicana rebuild plants the car. Root cause: two appliers, only one set it.
            ctrlSo.FindProperty("_downforce").floatValue = RealisticControlBaseline.Downforce;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            if (car.GetComponent<VehicleResetController>() == null)
                car.AddComponent<VehicleResetController>();

            controller.RebuildWheels();
            PurgeExtraBotCars();

            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(rb);
            EditorSceneManager.MarkSceneDirty(car.scene);
            Debug.Log("[DRIVE] Driving-feel handling — ~150 km/h cap, stable on flat stadium.");
        }

        public static void PurgeExtraBotCars()
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int kept = 0;
            foreach (var t in all)
            {
                if (t == null || t.name != "BotCar") continue;
                if (kept == 0)
                {
                    t.gameObject.SetActive(false);
                    kept++;
                    continue;
                }
                Object.DestroyImmediate(t.gameObject);
            }
        }
    }
}
