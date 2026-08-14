using UnityEditor;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Prominent tuning sliders directly on PlayerCar's Inspector (easier to find than the separate window).
    /// </summary>
    [CustomEditor(typeof(VehicleController))]
    public class VehicleControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var ctrl = (VehicleController)target;
            var so = serializedObject;
            so.Update();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("═══ Live Tuning (Asphalt / Grip) ═══", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Single preset for this phase: Realistic Control (weight + steering).\n" +
                "Full window: Tools → Racing Project → Driving Feel Tuner",
                MessageType.Info);

            EditorGUILayout.PropertyField(so.FindProperty("SurfaceGripScale"),
                new GUIContent("Surface Grip (track)", "1.4+ = planted asphalt/savanna. Below 0.8 feels like ice!"));
            if (so.FindProperty("SurfaceGripScale").floatValue < 0.85f)
            {
                EditorGUILayout.HelpBox(
                    "Surface Grip too low — car will slide like on ice. For savanna/asphalt: 1.35–1.5",
                    MessageType.Warning);
            }
            EditorGUILayout.PropertyField(so.FindProperty("_frontGrip"), new GUIContent("Front Tire Grip"));
            EditorGUILayout.PropertyField(so.FindProperty("_rearGrip"), new GUIContent("Rear Tire Grip"));
            EditorGUILayout.PropertyField(so.FindProperty("_steerResponse"), new GUIContent("Steer Response"));
            EditorGUILayout.PropertyField(so.FindProperty("_throttleResponse"), new GUIContent("Throttle Response"));
            EditorGUILayout.PropertyField(so.FindProperty("_steerAssist"), new GUIContent("Steer Assist"));

            if (GUILayout.Button("Apply Realistic Control (Baseline) — recommended"))
            {
                RealisticControlApplier.ApplyToScene();
                so.Update();
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Experiments (not for this phase)", EditorStyles.miniLabel);
            EditorGUI.BeginDisabledGroup(true);
            if (GUILayout.Button("Preset: Savanna Jeep"))
            {
                so.FindProperty("SurfaceGripScale").floatValue = 1.45f;
                so.FindProperty("_frontGrip").floatValue = 1.85f;
                so.FindProperty("_rearGrip").floatValue = 1.75f;
                so.FindProperty("_steerAssist").floatValue = 1.5f;
            }

            if (GUILayout.Button("Preset: Asphalt (Planted)"))
            {
                so.FindProperty("SurfaceGripScale").floatValue = 1.15f;
                so.FindProperty("_frontGrip").floatValue = 1.55f;
                so.FindProperty("_rearGrip").floatValue = 1.45f;
            }
            EditorGUI.EndDisabledGroup();

            so.ApplyModifiedProperties();

            if (GUI.changed)
                EditorUtility.SetDirty(ctrl);
        }
    }
}
