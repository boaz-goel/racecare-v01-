using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Live tuning window — reads/writes PlayerCar. WheelCollider mode: only controller + safe visuals.
    /// </summary>
    public class DrivingFeelTuner : EditorWindow
    {
        private VehicleController _controller;
        private VehicleSuspensionVisual _suspension;

        private float _surfaceGrip = RealisticControlBaseline.SurfaceGripScale;
        private float _frontGrip = RealisticControlBaseline.FrontGrip;
        private float _rearGrip = RealisticControlBaseline.RearGrip;
        private float _steerAssist = RealisticControlBaseline.SteerAssist;
        private float _steerResponse = RealisticControlBaseline.SteerResponse;

        private float _wheelRadius = RealisticControlBaseline.WheelRadius;
        private float _rearVisualScale = 1f;
        private float _bodyLean = 2.6f;

        private Vector2 _scroll;

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Driving Feel Tuner", priority = RacingProjectMenuOrder.AdvancedRoot + 31)]
        public static void OpenWindow()
        {
            var wnd = GetWindow<DrivingFeelTuner>("Driving Feel Tuner");
            wnd.minSize = new Vector2(380, 420);
            wnd.RefreshFromScene();
        }

        private void OnEnable() => RefreshFromScene();

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Driving Feel Tuner", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "RC Buggy preset (survey): high grip, 1:1 steering, ~150 km/h.\n" +
                "Click Apply Realistic Baseline before fine-tuning.",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh / Find PlayerCar"))
                    RefreshFromScene();
                if (GUILayout.Button("Apply Realistic Baseline (recommended)"))
                {
                    RealisticControlApplier.ApplyToScene();
                    RefreshFromScene();
                }
            }

            if (_controller == null)
            {
                EditorGUILayout.HelpBox(
                    "No vehicle connected.\nOpen Prototype → Refresh or Apply Realistic Baseline.",
                    MessageType.Warning);
                EditorGUILayout.EndScrollView();
                return;
            }

            EditorGUILayout.LabelField($"Connected to: {_controller.gameObject.name}", EditorStyles.miniLabel);
            bool wheelMode = _controller.UseWheelColliders;
            if (wheelMode)
            {
                EditorGUILayout.HelpBox(
                    "Body vs Wheels / Movement Freedom — legacy system, disabled with WheelCollider.\n" +
                    "If you changed them before, click Apply Realistic Baseline to reset.",
                    MessageType.Warning);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Physics — Grip & Steering", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            _surfaceGrip = EditorGUILayout.Slider(new GUIContent("Surface Grip (track)"), _surfaceGrip, 0.9f, 2f);
            _frontGrip = EditorGUILayout.Slider("Front Tire Grip", _frontGrip, 1.2f, 2.8f);
            _rearGrip = EditorGUILayout.Slider("Rear Tire Grip", _rearGrip, 1.1f, 2.6f);
            _steerAssist = EditorGUILayout.Slider("Steer Assist (legacy — wheels only)", _steerAssist, 0f, 0.3f);
            _steerResponse = EditorGUILayout.Slider("Steer Response", _steerResponse, 2f, 12f);
            if (EditorGUI.EndChangeCheck())
                ApplyToController();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Wheel Visuals (mesh size)", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            _wheelRadius = EditorGUILayout.Slider("Wheel Radius", _wheelRadius, 0.35f, 0.5f);
            _rearVisualScale = EditorGUILayout.Slider("Rear Wheel Scale", _rearVisualScale, 0.95f, 1.12f);
            if (EditorGUI.EndChangeCheck())
                ApplyWheelVisuals();

            EditorGUI.BeginDisabledGroup(_suspension == null);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Body Lean (mesh only, not physics)", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            _bodyLean = EditorGUILayout.Slider("Overshoot Roll/Pitch", _bodyLean, 0f, 4f);
            if (EditorGUI.EndChangeCheck())
                ApplyBodyLean();
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndScrollView();
        }

        private void RefreshFromScene()
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null)
            {
                _controller = null;
                _suspension = null;
                return;
            }

            _controller = car.GetComponent<VehicleController>();
            _suspension = car.GetComponent<VehicleSuspensionVisual>();

            if (_controller == null) return;

            var so = new SerializedObject(_controller);
            _surfaceGrip = so.FindProperty("SurfaceGripScale").floatValue;
            _frontGrip = so.FindProperty("_frontGrip").floatValue;
            _rearGrip = so.FindProperty("_rearGrip").floatValue;
            _steerAssist = so.FindProperty("_steerAssist").floatValue;
            _steerResponse = so.FindProperty("_steerResponse").floatValue;
            _wheelRadius = so.FindProperty("_wheelRadius").floatValue;
            _rearVisualScale = so.FindProperty("_rearVisualScale").floatValue;

            if (_suspension != null)
            {
                var visSo = new SerializedObject(_suspension);
                _bodyLean = visSo.FindProperty("_overshootRollGain").floatValue;
            }
        }

        private void ApplyToController()
        {
            if (_controller == null) return;
            var so = new SerializedObject(_controller);
            so.FindProperty("SurfaceGripScale").floatValue = _surfaceGrip;
            so.FindProperty("_frontGrip").floatValue = _frontGrip;
            so.FindProperty("_rearGrip").floatValue = _rearGrip;
            so.FindProperty("_steerAssist").floatValue = _steerAssist;
            so.FindProperty("_steerResponse").floatValue = _steerResponse;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(_controller);
            EditorSceneManager.MarkSceneDirty(_controller.gameObject.scene);
        }

        private void ApplyWheelVisuals()
        {
            if (_controller == null) return;
            var so = new SerializedObject(_controller);
            so.FindProperty("_wheelRadius").floatValue = _wheelRadius;
            so.FindProperty("_rearVisualScale").floatValue = _rearVisualScale;
            so.ApplyModifiedPropertiesWithoutUndo();
            _controller.RebuildWheels();

            if (_suspension != null)
            {
                var visSo = new SerializedObject(_suspension);
                visSo.FindProperty("_wheelRadius").floatValue = _wheelRadius;
                visSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(_suspension);
            }

            EditorUtility.SetDirty(_controller);
            EditorSceneManager.MarkSceneDirty(_controller.gameObject.scene);
        }

        private void ApplyBodyLean()
        {
            if (_suspension == null) return;
            var visSo = new SerializedObject(_suspension);
            visSo.FindProperty("_visualOvershoot").boolValue = true;
            visSo.FindProperty("_overshootRollGain").floatValue = _bodyLean;
            visSo.FindProperty("_overshootPitchGain").floatValue = _bodyLean * 0.75f;
            visSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(_suspension);
            EditorSceneManager.MarkSceneDirty(_suspension.gameObject.scene);
        }
    }
}
