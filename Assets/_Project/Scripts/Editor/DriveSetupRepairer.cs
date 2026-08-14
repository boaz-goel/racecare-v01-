using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.CameraRig;
using RacingProject.Environment;
using RacingProject.GameFlow;
using RacingProject.UI;
using RacingProject.VFX;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>One-click repair when the car won't move or wheels float.</summary>
    public static class DriveSetupRepairer
    {
        [MenuItem(RacingProjectMenuOrder.Root + "20 · Repair Drive Setup", priority = RacingProjectMenuOrder.RepairDriveSetup)]
        public static void Repair()
        {
            var drift = GameObject.Find("Track_DriftTest");
            bool driftActive = drift != null && drift.activeInHierarchy;

            if (driftActive)
                DrivingFeelControlApplier.ApplyToScene();
            else
                RealisticControlApplier.ApplyToScene();

            if (driftActive)
            {
                var forest = GameObject.Find("Track_ForestSkill");
                if (forest != null) forest.SetActive(false);
            }
            else
            {
                var forest = GameObject.Find("Track_ForestSkill");
                ForestSkillCircuitBuilder.RebuildForestRunoffVisuals();
                if (forest != null) forest.SetActive(true);
                if (drift != null) drift.SetActive(false);
            }

            var oval = GameObject.Find("Track_Oval");
            if (oval != null) oval.SetActive(false);

            var ground = GameObject.Find("Ground");
            if (ground != null) ground.SetActive(false);

            if (driftActive && drift != null)
                TrackRoadColliderBaker.FinalizeStadiumTrack(drift);

            var car = RealisticControlApplier.FindPlayerCar();
            if (car != null)
            {
                var controller = car.GetComponent<VehicleController>();
                if (controller != null)
                {
                    Transform cp = null;
                    if (driftActive)
                    {
                        var finish = GameObject.Find("Checkpoint_0_Finish");
                        if (finish != null) cp = finish.transform;
                    }
                    else
                    {
                        var start = GameObject.Find("Checkpoints_ForestSkill");
                        if (start != null && start.transform.childCount > 0)
                            cp = start.transform.GetChild(0);
                    }

                    if (cp != null)
                    {
                        Vector3 flatFwd = Vector3.ProjectOnPlane(cp.forward, Vector3.up);
                        if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
                        var rot = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);

                        PlaceOnRoadRaycast(car.transform, controller, cp.position, rot);
                        controller.SnapToGround();
                    }
                }

                EditorUtility.SetDirty(car);

                if (car.GetComponent<VehicleContactResolver>() == null)
                    car.AddComponent<VehicleContactResolver>();

                // PlayerSkinApplier is the one-owner of wheel physics + Kenney body
                // at runtime. Without it on the car, WheelSizeVariants' saved variant
                // (often Huge ×2, r=0.84) goes unchallenged → car hovers every session.
                if (car.GetComponent<PlayerSkinApplier>() == null)
                    car.AddComponent<PlayerSkinApplier>();

                DriverBobbleVisual.Ensure(car);
                VehicleExhaustVfx.Ensure(car);
            }

            EnsureWorldPresentation(car != null ? car.GetComponent<VehicleController>() : null);
            MobileTouchDriveHud.Ensure();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[CORE] Drive setup repaired — drift test track, camera, mobile HUD. Press Play.");
        }

        private static void EnsureWorldPresentation(VehicleController vehicle)
        {
            CartoonSkyEnvironment.EnsureInScene(new Vector3(40f, 0f, 35f));

            var camGo = GameObject.Find("Main Camera");
            if (camGo == null) return;

            ApplySpeedFeelCamera(vehicle, camGo);
        }

        private static void ApplySpeedFeelCamera(VehicleController vehicle, GameObject camGo = null)
        {
            if (camGo == null) camGo = GameObject.Find("Main Camera");
            if (camGo == null) return;

            var chase = camGo.GetComponent<ChaseCamera>();
            if (chase != null)
            {
                var so = new SerializedObject(chase);
                so.FindProperty("_localOffset").vector3Value = SpeedFeel.IdleCameraOffset;
                so.FindProperty("_followLag").floatValue = 11f;
                so.FindProperty("_rotationLag").floatValue = 10f;
                so.FindProperty("_shakeSmoothing").floatValue = 7f;
                if (vehicle != null)
                    so.FindProperty("_target").objectReferenceValue = vehicle;
                so.ApplyModifiedPropertiesWithoutUndo();
                chase.ApplyPreset(ChaseCameraPresets.ElevatedChase);
                EditorUtility.SetDirty(chase);
            }

            if (camGo.GetComponent<ChaseCameraCycler>() == null)
                camGo.AddComponent<ChaseCameraCycler>();

            if (camGo.GetComponent<SpeedLinesOverlay>() == null)
                camGo.AddComponent<SpeedLinesOverlay>();

            var motion = camGo.GetComponent<SpeedMotionEffects>();
            if (motion != null)
            {
                var so = new SerializedObject(motion);
                so.FindProperty("_baseFov").floatValue = 58f;
                so.FindProperty("_fovResponse").floatValue = 11f;
                so.FindProperty("_blurAtLowSpeed").floatValue = 0.04f;
                so.FindProperty("_blurAtHighSpeed").floatValue = 0.88f;
                if (vehicle != null)
                    so.FindProperty("_target").objectReferenceValue = vehicle;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(motion);

                var cam = camGo.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.fieldOfView = 58f;
                    EditorUtility.SetDirty(cam);
                }
            }
        }

        private static void PlaceOnRoadRaycast(Transform car, VehicleController controller, Vector3 near, Quaternion rot)
        {
            Physics.SyncTransforms();
            var origin = new Vector3(near.x, near.y + 60f, near.z);
            int trackMask = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            int mask = trackMask >= 0 ? (1 << trackMask) : ~0;

            RaycastHit hit = default;
            bool found = Physics.Raycast(origin, Vector3.down, out hit, 150f, mask, QueryTriggerInteraction.Ignore);
            if (!found)
                found = Physics.Raycast(origin, Vector3.down, out hit, 150f, ~0, QueryTriggerInteraction.Ignore);
            if (!found) return;

            Vector3 pos = hit.point + hit.normal * controller.GroundedOriginHeightAboveContact;
            car.SetPositionAndRotation(pos, rot);
        }
    }
}
