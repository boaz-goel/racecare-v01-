using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Data;
using RacingProject.InputSystem;
using RacingProject.Vehicle;
using RacingProject.VFX;

namespace RacingProject.EditorTools
{
    /// <summary>Applies the single Phase-1 realistic handling baseline to PlayerCar.</summary>
    public static class RealisticControlApplier
    {
        private const string DataFolder = "Assets/_Project/Data/Vehicles";

        public static void ApplyToScene()
        {
            var car = FindPlayerCar();
            if (car == null)
            {
                Debug.LogWarning("[CORE] No PlayerCar / VehicleController in active scene.");
                return;
            }

            var controller = car.GetComponent<VehicleController>();
            var rb = car.GetComponent<Rigidbody>();
            var input = car.GetComponent<PlayerVehicleInput>();
            if (controller == null || rb == null)
            {
                Debug.LogWarning("[CORE] PlayerCar missing VehicleController or Rigidbody.");
                return;
            }

            var data = AssetDatabase.LoadAssetAtPath<VehicleData>($"{DataFolder}/{RealisticControlBaseline.TuningAssetName}.asset");
            if (data == null)
            {
                Debug.LogError("[CORE] Missing _Tuning_RealisticControl.asset — run once from repo.");
                return;
            }

            var dataField = typeof(VehicleController).GetField("_data",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            dataField?.SetValue(controller, data);

            ApplySurveyVehicleData(data);

            rb.mass = RealisticControlBaseline.Mass;
            rb.linearDamping = RealisticControlBaseline.LinearDamping;
            rb.angularDamping = RealisticControlBaseline.AngularDamping;
            rb.centerOfMass = new Vector3(0f, RealisticControlBaseline.CenterOfMassY, 0f);
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            var box = car.GetComponent<BoxCollider>();
            if (box != null)
            {
                // Body stays a TRIGGER shell by design — only WheelColliders touch the track.
                // VehicleController.ConfigureBodyCollider() enforces isTrigger = true at Play;
                // matching it here keeps build-time and Play-time state identical (no tug-of-war).
                box.isTrigger = true;
                box.size = new Vector3(1.8f, 0.5f, 3.6f);
                box.center = new Vector3(0f, 0.35f, 0f);
                EditorUtility.SetDirty(box);
                Debug.Log($"[CORE] BoxCollider trigger shell — isTrigger={box.isTrigger}, size={box.size}, center={box.center}");
            }

            var ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("_mass").floatValue = RealisticControlBaseline.Mass;
            ctrlSo.FindProperty("_centerOfMassY").floatValue = RealisticControlBaseline.CenterOfMassY;
            ctrlSo.FindProperty("_linearDamping").floatValue = RealisticControlBaseline.LinearDamping;
            ctrlSo.FindProperty("_angularDamping").floatValue = RealisticControlBaseline.AngularDamping;
            ctrlSo.FindProperty("_wheelRadius").floatValue = RealisticControlBaseline.WheelRadius;
            ctrlSo.FindProperty("_suspensionDistance").floatValue = RealisticControlBaseline.SuspensionDistance;
            ctrlSo.FindProperty("_suspensionTarget").floatValue = RealisticControlBaseline.SuspensionTarget;
            ctrlSo.FindProperty("_suspensionSpring").floatValue = RealisticControlBaseline.SuspensionSpring;
            ctrlSo.FindProperty("_suspensionDamper").floatValue = RealisticControlBaseline.SuspensionDamper;
            ctrlSo.FindProperty("_wheelMass").floatValue = RealisticControlBaseline.WheelMass;
            ctrlSo.FindProperty("_maxSteerAngle").floatValue = RealisticControlBaseline.MaxSteerAngle;
            ctrlSo.FindProperty("_steerResponse").floatValue = RealisticControlBaseline.SteerResponse;
            ctrlSo.FindProperty("_steerAssist").floatValue = RealisticControlBaseline.SteerAssist;
            ctrlSo.FindProperty("_steerInputExponent").floatValue = RealisticControlBaseline.SteerInputExponent;
            ctrlSo.FindProperty("_throttleResponse").floatValue = RealisticControlBaseline.ThrottleResponse;
            ctrlSo.FindProperty("_downforce").floatValue = RealisticControlBaseline.Downforce;
            ctrlSo.FindProperty("_arcadeDriveGain").floatValue = RealisticControlBaseline.ArcadeDriveGain;
            ctrlSo.FindProperty("_driftMinSpeed").floatValue = RealisticControlBaseline.DriftMinSpeed;
            ctrlSo.FindProperty("_powerSteerCoupling").floatValue = ArcadeHandlingTuning.PowerSteerCoupling;
            ctrlSo.FindProperty("_lateralBalanceStrength").floatValue = ArcadeHandlingTuning.LateralBalanceStrength;
            ctrlSo.FindProperty("_yawBalanceStrength").floatValue = ArcadeHandlingTuning.YawBalanceStrength;
            ctrlSo.FindProperty("_frontGrip").floatValue = RealisticControlBaseline.FrontGrip;
            ctrlSo.FindProperty("_rearGrip").floatValue = RealisticControlBaseline.RearGrip;
            ctrlSo.FindProperty("SurfaceGripScale").floatValue = RealisticControlBaseline.SurfaceGripScale;
            ctrlSo.FindProperty("_rearVisualScale").floatValue = 1f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            int vehicleLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.Vehicle);
            if (vehicleLayer >= 0)
            {
                car.layer = vehicleLayer;
                foreach (Transform child in car.transform)
                    child.gameObject.layer = vehicleLayer;
            }

            if (input != null)
            {
                var inSo = new SerializedObject(input);
                inSo.FindProperty("_useTilt").boolValue = false;
                inSo.FindProperty("_keyboardSteerCap").floatValue = RealisticControlBaseline.KeyboardSteerCap;
                inSo.FindProperty("_keyboardSteerBuildRate").floatValue = RealisticControlBaseline.KeyboardSteerBuildRate;
                inSo.FindProperty("_stickDeadzone").floatValue = RealisticControlBaseline.StickDeadzone;
                inSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(input);
            }

            var suspension = car.GetComponent<VehicleSuspensionVisual>();
            if (suspension != null)
            {
                var visSo = new SerializedObject(suspension);
                // §4 feel retune: stronger readable weight transfer — classic animation
                // squash & stretch through physics-driven overshoot, not new systems.
                visSo.FindProperty("_visualOvershoot").boolValue = true;
                visSo.FindProperty("_overshootPitchGain").floatValue = 1.6f;
                visSo.FindProperty("_overshootRollGain").floatValue = 1.4f;
                visSo.FindProperty("_overshootMaxPitch").floatValue = 7f;
                visSo.FindProperty("_overshootMaxRoll").floatValue = 7f;
                visSo.FindProperty("_treadSink").floatValue = 0.018f;
                visSo.FindProperty("_rearWheelScale").floatValue = 1.06f;
                visSo.FindProperty("_bodyVisualLift").floatValue = 0f;
                visSo.FindProperty("_wheelToBodyCoupling").floatValue = 0f;
                visSo.FindProperty("_movementFreedom").floatValue = 0f;
                visSo.FindProperty("_centerSpring").floatValue = 8f;
                visSo.FindProperty("_secondaryAmplitude").floatValue = RealisticControlBaseline.BodySecondaryAmplitude;
                visSo.FindProperty("_secondaryFrequency").floatValue = 5.5f;
                visSo.FindProperty("_turnRollStrength").floatValue = 0.6f;   // §4: lean reads harder
                visSo.FindProperty("_accelPitchStrength").floatValue = 0.45f; // §4: launch squat / brake dive
                visSo.FindProperty("_wheelRadius").floatValue = RealisticControlBaseline.WheelRadius;
                visSo.FindProperty("_hubSmoothing").floatValue = 42f;
                visSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(suspension);
            }

            var body = car.transform.Find("Body");
            if (body != null)
            {
                body.localPosition = new Vector3(0f, -0.28f, 0f);
                EditorUtility.SetDirty(body);
            }

            DriverBobbleVisual.Ensure(car, body);
            VehicleExhaustVfx.Ensure(car);

            if (car.GetComponent<VehicleResetController>() == null)
                car.AddComponent<VehicleResetController>();

            var rollStabilizer = car.GetComponent<VehicleRollStabilizer>();
            if (rollStabilizer != null)
                Object.DestroyImmediate(rollStabilizer);

            controller.RebuildWheels();
            StripWheelVisualColliders(car);

            Vector3 flatFwd = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
            car.transform.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);

            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(rb);
            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveScene(car.scene);
            AssetDatabase.SaveAssets();

            Debug.Log("[CORE] Applied driving baseline — 300 km/h cap, slow top-end build, speed lines from 250 km/h.");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Restore Handling Checkpoint", priority = RacingProjectMenuOrder.AdvancedRoot + 20)]
        public static void RestoreHandlingCheckpoint()
        {
            var data = AssetDatabase.LoadAssetAtPath<VehicleData>(
                "Assets/_Project/Data/Vehicles/_Tuning_RealisticControl.asset");
            if (data != null)
            {
                var dataSo = new SerializedObject(data);
                dataSo.FindProperty("maxSpeed").floatValue = HandlingBaselineCheckpoint.MaxSpeedMs;
                dataSo.FindProperty("accelerationForce").floatValue = HandlingBaselineCheckpoint.AccelerationForce;
                dataSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
            }

            var car = FindPlayerCar();
            if (car != null)
            {
                var ctrl = car.GetComponent<VehicleController>();
                if (ctrl != null)
                {
                    var ctrlSo = new SerializedObject(ctrl);
                    ctrlSo.FindProperty("_arcadeDriveGain").floatValue = HandlingBaselineCheckpoint.ArcadeDriveGain;
                    ctrlSo.FindProperty("_linearDamping").floatValue = HandlingBaselineCheckpoint.LinearDamping;
                    ctrlSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            AssetDatabase.SaveAssets();
            ApplyToScene();
            Debug.Log($"[CORE] Restored handling checkpoint '{HandlingBaselineCheckpoint.Label}' (~150 km/h).");
        }

        private static void ApplySurveyVehicleData(VehicleData data)
        {
            var dataSo = new SerializedObject(data);
            dataSo.FindProperty("maxSpeed").floatValue = RealisticControlBaseline.MaxSpeedMs;
            dataSo.FindProperty("accelerationForce").floatValue = RealisticControlBaseline.AccelerationForce;
            dataSo.FindProperty("highSpeedSteerReduction").floatValue = RealisticControlBaseline.HighSpeedSteerReduction;
            dataSo.FindProperty("driftGripMultiplier").floatValue = RealisticControlBaseline.DriftGripMultiplier;
            dataSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }

        private static void StripWheelVisualColliders(GameObject car)
        {
            var visuals = car.transform.Find("WheelVisuals");
            if (visuals != null)
                VehicleWheelColliderSetup.StripColliders(visuals.gameObject);

            var wcRoot = car.transform.Find("WheelColliders");
            if (wcRoot == null) return;
            foreach (Transform wc in wcRoot)
            {
                foreach (Transform child in wc)
                    VehicleWheelColliderSetup.StripColliders(child.gameObject);
            }
        }

        public static GameObject FindPlayerCar()
        {
            var car = GameObject.Find("PlayerCar");
            if (car != null) return car;
            var ctrl = Object.FindAnyObjectByType<VehicleController>();
            return ctrl != null ? ctrl.gameObject : null;
        }
    }
}
