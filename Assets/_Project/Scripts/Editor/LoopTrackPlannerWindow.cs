using UnityEditor;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>Sliders + validate + build — stadium loops for driving feel tests.</summary>
    public class LoopTrackPlannerWindow : EditorWindow
    {
        private float _halfWidth = 145f;
        private float _halfLength = 210f;
        private float _cornerRadius = 24f;
        private float _baseY = 0f;
        private string _status = "Adjust sliders, then Validate or Build.";

        // menu attribute moved here from MinimalLoopTrackBuilder (deleted legacy file)
        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/05 · Track Planner Window", priority = 105)]
        public static void ShowWindow()
        {
            var w = GetWindow<LoopTrackPlannerWindow>(false, "Track Planner", true);
            w.minSize = new Vector2(320f, 300f);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Stadium loop (driving feel test)", EditorStyles.boldLabel);

            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Exit Play Mode before BUILD.\nTracks are Editor-only — Play cannot create road meshes.",
                    MessageType.Warning);
            }

            EditorGUILayout.HelpBox(
                "Min size for 40 m road: half width/length ≥ 50 m.\n" +
                "BUILD: clean layers (road→kerb→grass→fence) + drivability auto-check.",
                MessageType.Info);

            _halfWidth = EditorGUILayout.Slider("Half width (m)", _halfWidth, 50f, 180f);
            _halfLength = EditorGUILayout.Slider("Half length (m)", _halfLength, 60f, 240f);
            _cornerRadius = EditorGUILayout.Slider("Corner radius (m)", _cornerRadius, 18f, 60f);

            float maxR = Mathf.Min(_halfWidth - 4f, _halfLength - 4f);
            if (_cornerRadius > maxR)
                _cornerRadius = maxR;

            _baseY = EditorGUILayout.Slider("Track height Y", _baseY, 0f, 20f);

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(_status, EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("Validate loop", GUILayout.Height(28f)))
                RunValidate();

            GUI.enabled = !EditorApplication.isPlaying;
            if (GUILayout.Button("BUILD — driving feel track", GUILayout.Height(36f)))
            {
                bool ok = DrivingTestTrackBuilder.BuildSilent(_halfWidth, _halfLength, _cornerRadius, _baseY);
                if (ok)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
                    _status = "Built + drivability PASS — saved. Exit Play, then press Play.";
                }
                else
                    _status = "BUILD FAILED — drivability check. Widen loop or lower corner radius.";
            }
            GUI.enabled = true;
        }

        private void RunValidate()
        {
            var loop = PlanarTrackLoop.BuildRoundedStadium(
                _halfWidth, _halfLength, _cornerRadius,
                pointsPerCorner: 14, pointsPerStraight: 24, baseY: _baseY);

            var v = PlanarTrackLoop.Validate(loop, DrivingTestCircuitPreset.RoadHalfWidthM);
            float minHalf = DrivingTestCircuitPreset.RoadHalfWidthM * 2.2f;
            _status = v.Ok
                ? $"OK — clearance {v.MinClearanceM:F0}m (need ≥{minHalf:F0}m), gap {v.ClosureGapM:F3}m"
                : $"FAIL — clearance {v.MinClearanceM:F1}m (need ≥{minHalf:F0}m). " +
                  $"Increase half width/length or lower corner radius.";
        }
    }
}
