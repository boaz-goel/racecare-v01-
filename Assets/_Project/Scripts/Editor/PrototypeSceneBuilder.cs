using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Reflection;
using RacingProject.Data;
using RacingProject.GameFlow;
using RacingProject.Vehicle;
using RacingProject.InputSystem;
using RacingProject.CameraRig;
using RacingProject.Track;
using RacingProject.UI;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// One-click assembler for the Phase 1 driving prototype. Builds the three vehicle
    /// presets and a playable scene (ground, car, drone camera, checkpoint loop, lap tracker,
    /// telemetry) and wires every reference. Menu: Tools > RacingProject.
    /// Deterministic and idempotent: re-running rebuilds the scene from scratch.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        private const string DataFolder = "Assets/_Project/Data/Vehicles";
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string ScenePath = ScenesFolder + "/Prototype.unity";
        private static readonly FieldInfo VehicleDataField =
            typeof(VehicleController).GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo VehicleInputSourceField =
            typeof(VehicleController).GetField("_inputSource", BindingFlags.Instance | BindingFlags.NonPublic);

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/02 · Build Prototype Scene", priority = RacingProjectMenuOrder.BuildPrototypeScene)]
        public static void BuildPrototypeScene()
        {
            CreateOrUpdatePreset("ApexSpeedster", VehicleArchetype.ApexSpeedster);
            CreateOrUpdatePreset("CorneringSpecialist", VehicleArchetype.CorneringSpecialist);
            CreateOrUpdatePreset("GTHybrid", VehicleArchetype.GTHybrid);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Reload the assets after the refresh so scene references point at persistent,
            // imported objects instead of transient instances created earlier in this method.
            VehicleData apex = LoadPreset("ApexSpeedster");
            VehicleData corner = LoadPreset("CorneringSpecialist");
            VehicleData gt = LoadPreset("GTHybrid");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateDirectionalLight();
            CreateGround();
            GameObject car = CreateCar(gt);
            VehicleController controller = car.GetComponent<VehicleController>();
            BoxCollider carCollider = car.GetComponent<BoxCollider>();

            CreateCamera(controller);
            Checkpoint[] checkpoints = CreateCheckpointLoop();
            LapTracker lapTracker = CreateRaceManager(checkpoints, carCollider);
            CreateTelemetry(controller, lapTracker);

            EnsureFolder(ScenesFolder);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            RealisticControlApplier.ApplyToScene();

            Debug.Log($"[CORE] Prototype scene built at {ScenePath}. Press Play to drive (WASD or gamepad, Space/A=drift, LeftShift/RB=Energy, F3=telemetry).");
            EditorUtility.DisplayDialog("RacingProject",
                "Prototype scene built and saved to\n" + ScenePath +
                "\n\nPress Play to drive (Input System):\nWASD/Arrows or gamepad = drive & steer\nSpace / gamepad South = drift\nLeft Shift / right shoulder = Energy (when full)\nF3 = telemetry overlay",
                "Let's race");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Attach Wheels + Suspension", priority = RacingProjectMenuOrder.AdvancedRoot)]
        public static void AttachSuspensionToCurrentCar()
        {
            // WheelCollider era: one path only — avoids legacy raycast visual fields fighting physics.
            RealisticControlApplier.ApplyToScene();
            Debug.Log("[CORE] Wheels + suspension rebuilt via Realistic Control (WheelCollider).");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Suspension/Low (Tight)", priority = RacingProjectMenuOrder.AdvancedRoot + 1)]
        private static void SetSuspensionFreedomLow() => SetSuspensionFreedom(0.35f);

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Suspension/Medium", priority = RacingProjectMenuOrder.AdvancedRoot + 2)]
        private static void SetSuspensionFreedomMedium() => SetSuspensionFreedom(0.6f);

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Suspension/High (Wild)", priority = RacingProjectMenuOrder.AdvancedRoot + 3)]
        private static void SetSuspensionFreedomHigh() => SetSuspensionFreedom(0.92f);

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Camera Calm Shake", priority = RacingProjectMenuOrder.AdvancedRoot + 4)]
        private static void CalmCameraShake()
        {
            var cam = GameObject.Find("Main Camera");
            if (cam == null) return;
            var chase = cam.GetComponent<ChaseCamera>();
            if (chase == null) return;

            var so = new SerializedObject(chase);
            so.FindProperty("_followLag").floatValue = 9f;
            so.FindProperty("_rotationLag").floatValue = 8f;
            so.FindProperty("_maxFovBoost").floatValue = 8f;
            so.FindProperty("_maxShake").floatValue = 0.01f;
            so.FindProperty("_shakeFrequency").floatValue = 1.1f;
            so.FindProperty("_shakeSmoothing").floatValue = 5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chase);

            var speedFx = cam.GetComponent<SpeedMotionEffects>();
            if (speedFx != null)
            {
                var fxSo = new SerializedObject(speedFx);
                fxSo.FindProperty("_extraFovAtMaxSpeed").floatValue = 10f;
                fxSo.FindProperty("_blurAtLowSpeed").floatValue = 0.02f;
                fxSo.FindProperty("_blurAtHighSpeed").floatValue = 0.34f;
                fxSo.FindProperty("_blurResponse").floatValue = 8f;
                fxSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(speedFx);
            }

            EditorSceneManager.MarkSceneDirty(cam.scene);
            EditorSceneManager.SaveScene(cam.scene);
            Debug.Log("[CORE] Camera shake reduced.");
        }

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Handling Preset/Realistic Control", priority = RacingProjectMenuOrder.AdvancedRoot + 10)]
        private static void ApplyHandlingPresetRealistic() => RealisticControlApplier.ApplyToScene();

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Handling Preset/Stable", priority = RacingProjectMenuOrder.AdvancedRoot + 11)]
        private static void ApplyHandlingPresetStable() => ApplyHandlingPreset(isWild: false);

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Handling Preset/Wild", priority = RacingProjectMenuOrder.AdvancedRoot + 12)]
        private static void ApplyHandlingPresetWild() => ApplyHandlingPreset(isWild: true);

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Handling Preset/Burnout Arcade", priority = RacingProjectMenuOrder.AdvancedRoot + 13)]
        private static void ApplyHandlingPresetBurnoutArcade() => ApplyBurnoutArcadeSurveyPreset();

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Handling Preset/Savanna Jeep", priority = RacingProjectMenuOrder.AdvancedRoot + 14)]
        private static void ApplyHandlingPresetSavanna() => ApplySavannaJeepGripPreset();

        private static void ApplySavannaJeepGripPreset()
        {
            WarnLegacyHandlingPreset("Savanna Jeep");
            ApplyBurnoutArcadeSurveyPreset(); // same data asset + mass; override grip for savanna feel
            var car = GameObject.Find("PlayerCar");
            if (car == null) return;
            var controller = car.GetComponent<VehicleController>();
            if (controller == null) return;

            var data = GetOrCreateTuningPreset("_Tuning_BurnoutArcade", controller.Data);
            data.gripAmount = 25f;
            EditorUtility.SetDirty(data);

            var ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("_frontGrip").floatValue = 1.85f;
            ctrlSo.FindProperty("_rearGrip").floatValue = 1.75f;
            ctrlSo.FindProperty("_steerAssist").floatValue = 0.85f;
            ctrlSo.FindProperty("_steerResponse").floatValue = 5.5f;
            ctrlSo.FindProperty("_maxSteerAngle").floatValue = 24f;
            ctrlSo.FindProperty("_steerInputExponent").floatValue = 0.72f;
            ctrlSo.FindProperty("SurfaceGripScale").floatValue = 1.45f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            controller.RebuildWheels();

            var input = car.GetComponent<RacingProject.InputSystem.PlayerVehicleInput>();
            if (input != null)
            {
                var inSo = new SerializedObject(input);
                inSo.FindProperty("_useTilt").boolValue = false;
                inSo.FindProperty("_keyboardSteerCap").floatValue = 0.68f;
                inSo.FindProperty("_keyboardSteerBuildRate").floatValue = 2.4f;
                inSo.FindProperty("_stickDeadzone").floatValue = 0.2f;
                inSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(input);
            }

            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveScene(car.scene);
            Debug.Log("[CORE] Savanna Jeep grip — planted at low speed. SurfaceGripScale=1.45");
        }

        private static void SetSuspensionFreedom(float value)
        {
            Debug.LogWarning(
                "[CORE] Suspension Freedom is legacy (pre-WheelCollider). " +
                "Use Driving Feel Tuner → Body Lean, or Repair Drive Setup to reset.");
        }

        private static void WarnLegacyHandlingPreset(string presetName)
        {
            Debug.LogWarning(
                $"[CORE] Handling preset '{presetName}' overrides Phase-1 Realistic Control. " +
                "Use Tools → RacingProject → Repair Drive Setup to restore the locked baseline.");
        }

        private static void ApplyHandlingPreset(bool isWild)
        {
            WarnLegacyHandlingPreset(isWild ? "Wild (Pra'i)" : "Stable (Yatziv)");
            var car = GameObject.Find("PlayerCar");
            if (car == null)
            {
                Debug.LogWarning("[CORE] No PlayerCar found for handling preset.");
                return;
            }

            var controller = car.GetComponent<VehicleController>();
            var suspension = car.GetComponent<VehicleSuspensionVisual>();
            var rb = car.GetComponent<Rigidbody>();
            if (controller == null || rb == null)
            {
                Debug.LogWarning("[CORE] PlayerCar missing VehicleController/Rigidbody.");
                return;
            }

            // 1) Vehicle dynamics profile (speed, grip, steer).
            // Write to a DEDICATED tuning asset, never the archetype baseline — this keeps the
            // locked baseline (GTHybrid/Apex/Cornering) pristine for comparison (see test-protocol.md).
            string presetName = isWild ? "_Tuning_Wild" : "_Tuning_Stable";
            var data = GetOrCreateTuningPreset(presetName, controller.Data);
            if (isWild)
            {
                data.maxSpeed = 54f;               // ~194 km/h
                data.accelerationForce = 28f;
                data.brakeForce = 32f;
                data.gripAmount = 9f;
                data.turnSpeed = 130f;
                data.highSpeedSteerReduction = 0.35f;
                data.driftGripMultiplier = 0.36f;
            }
            else
            {
                data.maxSpeed = 48f;               // ~173 km/h
                data.accelerationForce = 25f;
                data.brakeForce = 36f;
                data.gripAmount = 12.5f;
                data.turnSpeed = 112f;
                data.highSpeedSteerReduction = 0.42f;
                data.driftGripMultiplier = 0.44f;
            }
            EditorUtility.SetDirty(data);
            // Point the live car at the tuning preset so Play uses it without touching baselines.
            VehicleDataField?.SetValue(controller, data);

            // 2) Controller feel: high grip + instant response for powerful fast RC off-road buggy.
            // Planted and precise steering, quick throttle, strong but not glued.
            var ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("_mass").floatValue = isWild ? 1220f : 1320f;
            ctrlSo.FindProperty("_centerOfMassY").floatValue = isWild ? -0.12f : -0.28f;
            ctrlSo.FindProperty("_frontGrip").floatValue = isWild ? 1.45f : 1.55f;
            ctrlSo.FindProperty("_rearGrip").floatValue = isWild ? 1.35f : 1.45f;
            ctrlSo.FindProperty("_maxSteerAngle").floatValue = isWild ? 34f : 30f;
            ctrlSo.FindProperty("_steerResponse").floatValue = isWild ? 16f : 14f;
            ctrlSo.FindProperty("_throttleResponse").floatValue = isWild ? 5.0f : 4.5f;
            ctrlSo.FindProperty("_steerAssist").floatValue = isWild ? 2.6f : 2.4f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            controller.RebuildWheels();

            // 3) Visual wheel feel (body lean is now physical, so only wheel detail here).
            if (suspension != null)
            {
                var susSo = new SerializedObject(suspension);
                susSo.FindProperty("_insideWheelLiftStrength").floatValue = isWild ? 0.46f : 0.12f;
                susSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(suspension);
            }

            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveScene(car.scene);
            AssetDatabase.SaveAssets();
            Debug.Log(isWild
                ? "[CORE] Applied handling preset: Wild (Pra'i) -> _Tuning_Wild.asset (baseline untouched)."
                : "[CORE] Applied handling preset: Stable (Yatziv) -> _Tuning_Stable.asset (baseline untouched).");
        }

        /// <summary>
        /// Survey-driven preset: Burnout arcade playfulness + planted asphalt grip + heavy feel.
        /// See docs/driving-feel-questionnaire-mc.md (Boaz survey, Jun 2026).
        /// </summary>
        private static void ApplyBurnoutArcadeSurveyPreset()
        {
            WarnLegacyHandlingPreset("Burnout Arcade");
            var car = GameObject.Find("PlayerCar");
            if (car == null)
            {
                Debug.LogWarning("[CORE] No PlayerCar found for Burnout Arcade preset.");
                return;
            }

            var controller = car.GetComponent<VehicleController>();
            var suspension = car.GetComponent<VehicleSuspensionVisual>();
            var rb = car.GetComponent<Rigidbody>();
            if (controller == null || rb == null)
            {
                Debug.LogWarning("[CORE] PlayerCar missing VehicleController/Rigidbody.");
                return;
            }

            var data = GetOrCreateTuningPreset("_Tuning_BurnoutArcade", controller.Data);
            data.maxSpeed = 56f;                  // ~202 km/h (E2)
            data.accelerationForce = 26f;         // gentler build — E1 felt too fast
            data.brakeForce = 42f;
            data.gripAmount = 25f;
            data.turnSpeed = 82f;
            data.highSpeedSteerReduction = 0.66f;
            data.driftGripMultiplier = 0.34f;     // C5 drift only on Space
            ApplyBaselineEnergyTuning(data);
            EditorUtility.SetDirty(data);
            VehicleDataField?.SetValue(controller, data);

            var ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("_mass").floatValue = 1580f;
            ctrlSo.FindProperty("_centerOfMassY").floatValue = -0.34f;
            ctrlSo.FindProperty("_suspensionTarget").floatValue = 0.38f;
            ctrlSo.FindProperty("_maxSteerAngle").floatValue = 24f;
            ctrlSo.FindProperty("_steerResponse").floatValue = 5.5f;
            ctrlSo.FindProperty("_throttleResponse").floatValue = 2.6f;
            ctrlSo.FindProperty("_frontGrip").floatValue = 1.85f;
            ctrlSo.FindProperty("_rearGrip").floatValue = 1.75f;
            ctrlSo.FindProperty("_steerAssist").floatValue = 0.85f;
            ctrlSo.FindProperty("_steerInputExponent").floatValue = 0.72f;
            ctrlSo.FindProperty("_downforce").floatValue = 30f;
            ctrlSo.FindProperty("SurfaceGripScale").floatValue = 1.45f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            controller.RebuildWheels();

            rb.mass = 1580f;
            rb.linearDamping = 0.2f;
            rb.angularDamping = 0.85f;
            EditorUtility.SetDirty(rb);

            if (suspension != null)
            {
                var susSo = new SerializedObject(suspension);
                susSo.FindProperty("_wheelRadius").floatValue = 0.45f;
                susSo.FindProperty("_wheelWidth").floatValue = 0.20f; // thin cart-like tires
                susSo.FindProperty("_rearWheelScale").floatValue = 1.16f;
                susSo.FindProperty("_visualOvershoot").boolValue = true;
                susSo.FindProperty("_overshootPitchGain").floatValue = 2.6f;
                susSo.FindProperty("_overshootRollGain").floatValue = 3.4f;
                susSo.FindProperty("_insideWheelLiftStrength").floatValue = 0.28f;
                susSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(suspension);
            }

            var cam = GameObject.Find("Main Camera");
            if (cam != null)
            {
                var chase = cam.GetComponent<ChaseCamera>();
                if (chase != null)
                {
                    var camSo = new SerializedObject(chase);
                    camSo.FindProperty("_maxFovBoost").floatValue = 5f;
                    camSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(chase);
                }
                var speedFx = cam.GetComponent<SpeedMotionEffects>();
                if (speedFx != null)
                {
                    var fxSo = new SerializedObject(speedFx);
                    fxSo.FindProperty("_extraFovAtMaxSpeed").floatValue = 6f;
                    fxSo.FindProperty("_blurAtHighSpeed").floatValue = 0.22f;
                    fxSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(speedFx);
                }
            }

            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveScene(car.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CORE] Applied Burnout Arcade survey preset -> _Tuning_BurnoutArcade.asset");
        }

        /// <summary>Baseline Energy-battery economy (see EnergyBattery.cs): 6s burst /
        /// 20s clean recharge → a perfect driver rides the burst ~23% of race time
        /// (up to ~31% drifting hard). One place, so all presets share the rhythm.</summary>
        private static void ApplyBaselineEnergyTuning(VehicleData data)
        {
            data.energyBurstSeconds = 6f;
            data.energyCleanChargePerSecond = 0.06f;
            data.energyDriftChargePerSecond = 0.10f;
            data.energyBurstSpeedBonusKmh = 200f;
            data.energyBurstMaxSpeedKmh = 400f;
            data.energyBurstAccelBonus = 0.45f;
            data.energyHitPenalty = 0.15f;
            data.energyHitCooldownSeconds = 2.5f;
        }

        // Gets (or creates) a dedicated tuning preset asset, seeded once from the current baseline.
        // Tuning presets are separate assets so handling experiments never overwrite the locked
        // archetype baselines (GTHybrid/Apex/Cornering).
        private static VehicleData GetOrCreateTuningPreset(string name, VehicleData seed)
        {
            EnsureFolder(DataFolder);
            string path = $"{DataFolder}/{name}.asset";
            var data = AssetDatabase.LoadAssetAtPath<VehicleData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<VehicleData>();
                if (seed != null) EditorUtility.CopySerialized(seed, data);
                data.vehicleName = name;
                AssetDatabase.CreateAsset(data, path);
                AssetDatabase.SaveAssets();
                data = AssetDatabase.LoadAssetAtPath<VehicleData>(path);
            }
            return data;
        }

        private static VehicleData CreateOrUpdatePreset(string name, VehicleArchetype archetype)
        {
            EnsureFolder(DataFolder);
            string path = $"{DataFolder}/{name}.asset";
            var data = AssetDatabase.LoadAssetAtPath<VehicleData>(path);
            bool isNew = data == null;
            if (isNew) data = ScriptableObject.CreateInstance<VehicleData>();

            data.vehicleName = name;
            data.archetype = archetype;

            // Asymmetric balance (see .cursor/rules/vehicle-archetypes.mdc): each best at one thing.
            switch (archetype)
            {
                // Units: maxSpeed m/s, accel/brake m/s^2, turnSpeed deg/s, grip 1/s.
                // Locked baseline — keep in sync with docs/test-protocol.md.
                case VehicleArchetype.ApexSpeedster: // fast + accel on asphalt — still planted but the "livelier" one
                    data.maxSpeed = 58f; data.accelerationForce = 30f; data.brakeForce = 30f;
                    data.gripAmount = 12.5f; data.turnSpeed = 105f; data.highSpeedSteerReduction = 0.5f;
                    data.driftGripMultiplier = 0.34f;
                    ApplyBaselineEnergyTuning(data);
                    break;
                case VehicleArchetype.CorneringSpecialist: // best grip for sharp planted cornering on asphalt
                    data.maxSpeed = 44f; data.accelerationForce = 24f; data.brakeForce = 38f;
                    data.gripAmount = 17f; data.turnSpeed = 135f; data.highSpeedSteerReduction = 0.28f;
                    data.driftGripMultiplier = 0.5f;
                    ApplyBaselineEnergyTuning(data);
                    // the drift specialist charges Energy fastest from drifting
                    data.energyDriftChargePerSecond = 0.12f;
                    break;
                default: // GT Hybrid — powerful fast RC off-road on asphalt: very planted, short slip, instant response
                    data.maxSpeed = 55f; data.accelerationForce = 32f; data.brakeForce = 36f;
                    data.gripAmount = 18f; data.turnSpeed = 125f; data.highSpeedSteerReduction = 0.32f;
                    data.driftGripMultiplier = 0.38f;
                    ApplyBaselineEnergyTuning(data);
                    break;
            }

            if (isNew) AssetDatabase.CreateAsset(data, path);
            else EditorUtility.SetDirty(data);

            // Persist + reload so the returned reference is a fully-imported, GUID-backed asset.
            // Assigning a freshly created (not-yet-imported) ScriptableObject to a scene field
            // serializes as null ({fileID: 0}); reloading from the AssetDatabase guarantees the
            // cross-asset reference binds when the scene is saved.
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<VehicleData>(path);
        }

        private static void CreateDirectionalLight()
        {
            var go = new GameObject("Directional Light");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void CreateGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            // Large test pad so driving feel can be evaluated without immediately hitting an edge.
            ground.transform.localScale = new Vector3(60f, 1f, 60f); // 600 x 600 units

            // Basic asphalt look for the initial paved-road stage (dark, low shine).
            var asphalt = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.18f, 0.19f, 0.21f)
            };
            asphalt.SetFloat("_Smoothness", 0.15f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = asphalt;
        }

        private static GameObject CreateCar(VehicleData data)
        {
            var car = new GameObject("PlayerCar");
            car.transform.position = new Vector3(0f, 1.0f, 0f);

            var rb = car.AddComponent<Rigidbody>();
            rb.mass = 1300f;                 // real mass; VehicleController also enforces this
            rb.linearDamping = 0.1f;
            rb.angularDamping = 0.55f;        // responsive yaw when steering
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.constraints = RigidbodyConstraints.None; // real body roll from suspension

            var box = car.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.8f, 0.5f, 3.6f);
            box.center = new Vector3(0f, 0.35f, 0f);

            // Visual body (collider stripped so the car uses the root BoxCollider only).
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<BoxCollider>());
            body.transform.SetParent(car.transform, false);
            body.transform.localScale = new Vector3(2f, 1f, 4f);
            body.transform.localPosition = new Vector3(0f, -0.2f, 0f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.9f, 0.2f, 0.2f) };
            body.GetComponent<MeshRenderer>().sharedMaterial = mat;

            // Nose marker so forward direction is readable while driving.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Nose";
            Object.DestroyImmediate(nose.GetComponent<BoxCollider>());
            nose.transform.SetParent(car.transform, false);
            nose.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
            nose.transform.localPosition = new Vector3(0f, 0.5f, 2f);
            nose.GetComponent<MeshRenderer>().sharedMaterial =
                new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.white };

            var input = car.AddComponent<PlayerVehicleInput>();
            var controller = car.AddComponent<VehicleController>();
            var suspensionVisual = car.AddComponent<VehicleSuspensionVisual>();

            VehicleDataField?.SetValue(controller, data);
            VehicleInputSourceField?.SetValue(controller, input);
            EditorUtility.SetDirty(controller);

            var visSo = new SerializedObject(suspensionVisual);
            visSo.FindProperty("_vehicle").objectReferenceValue = controller;
            visSo.FindProperty("_rb").objectReferenceValue = rb;
            visSo.FindProperty("_body").objectReferenceValue = body.transform;
            visSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(suspensionVisual);

            if (car.GetComponent<PlayerSkinApplier>() == null)
                car.AddComponent<PlayerSkinApplier>();

            DriverBobbleVisual.Ensure(car, body.transform);

            // Baseline applied after scene save via RealisticControlApplier.ApplyToScene().

            return car;
        }

        private static void CreateCamera(VehicleController target)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            go.AddComponent<AudioListener>();
            go.transform.position = new Vector3(0f, 5f, -10f);

            var chase = go.AddComponent<ChaseCamera>();
            var so = new SerializedObject(chase);
            so.FindProperty("_target").objectReferenceValue = target;
            so.ApplyModifiedPropertiesWithoutUndo();

            var speedFx = go.AddComponent<SpeedMotionEffects>();
            var fxSo = new SerializedObject(speedFx);
            fxSo.FindProperty("_target").objectReferenceValue = target;
            fxSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Checkpoint[] CreateCheckpointLoop()
        {
            var parent = new GameObject("Checkpoints");

            // Wide rectangular loop with long straights for handling/traction testing.
            var defs = new (Vector3 pos, Vector3 euler)[]
            {
                (new Vector3(0f, 1f, 120f), Vector3.zero),
                (new Vector3(180f, 1f, 0f), new Vector3(0f, 90f, 0f)),
                (new Vector3(0f, 1f, -120f), Vector3.zero),
                (new Vector3(-180f, 1f, 0f), new Vector3(0f, 90f, 0f)),
            };

            var result = new Checkpoint[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                var go = new GameObject($"Checkpoint_{i}" + (i == 0 ? "_Finish" : ""));
                go.transform.SetParent(parent.transform, false);
                go.transform.position = defs[i].pos;
                go.transform.rotation = Quaternion.Euler(defs[i].euler);

                var col = go.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size = new Vector3(48f, 6f, 3f);

                var cp = go.AddComponent<Checkpoint>();
                var so = new SerializedObject(cp);
                so.FindProperty("_index").intValue = i;
                so.FindProperty("_isFinishLine").boolValue = (i == 0);
                so.ApplyModifiedPropertiesWithoutUndo();
                result[i] = cp;
            }
            return result;
        }

        private static LapTracker CreateRaceManager(Checkpoint[] checkpoints, Collider playerCollider)
        {
            var go = new GameObject("RaceManager");
            var tracker = go.AddComponent<LapTracker>();

            var so = new SerializedObject(tracker);
            so.FindProperty("_totalLaps").intValue = 3;
            so.FindProperty("_playerCollider").objectReferenceValue = playerCollider;
            var arr = so.FindProperty("_checkpoints");
            arr.arraySize = checkpoints.Length;
            for (int i = 0; i < checkpoints.Length; i++)
                arr.GetArrayElementAtIndex(i).objectReferenceValue = checkpoints[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return tracker;
        }

        private static void CreateTelemetry(VehicleController vehicle, LapTracker lapTracker)
        {
            var go = new GameObject("TelemetryOverlay");
            var overlay = go.AddComponent<TelemetryOverlay>();
            var so = new SerializedObject(overlay);
            so.FindProperty("_vehicle").objectReferenceValue = vehicle;
            so.FindProperty("_lapTracker").objectReferenceValue = lapTracker;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (Object.FindAnyObjectByType<DriveEncouragementHud>() == null)
            {
                var hudGo = new GameObject("DriveEncouragementHud");
                var hud = hudGo.AddComponent<DriveEncouragementHud>();
                var hudSo = new SerializedObject(hud);
                hudSo.FindProperty("_vehicle").objectReferenceValue = vehicle;
                hudSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static VehicleData LoadPreset(string name)
        {
            string path = $"{DataFolder}/{name}.asset";
            var data = AssetDatabase.LoadAssetAtPath<VehicleData>(path);
            if (data == null)
                throw new System.InvalidOperationException($"Missing vehicle preset at {path}.");
            return data;
        }
    }
}