using UnityEditor;
using UnityEngine;

public class SimulatedPlayerTestWindow : EditorWindow
{
    private SimulatedPlayerTestHarness testHarness;
    private Vector2 scrollPosition;
    private bool testCompleted = false;
    private string reportText = "";

    [MenuItem("Window/Ignition/V0 Simulated Player Test")]
    public static void ShowWindow()
    {
        GetWindow<SimulatedPlayerTestWindow>("V0 Player Test");
    }

    private void OnGUI()
    {
        GUILayout.Label("🎮 V0 ACCEPTANCE TEST — Simulated 5-Player Session", EditorStyles.boldLabel);
        GUILayout.Label("Criterion #6: \"5 outside humans play; ≥4 restart voluntarily\"", EditorStyles.miniLabel);

        EditorGUILayout.Space(10);

        // Info box
        EditorGUILayout.HelpBox(
            "This harness simulates 5 players with different skill/engagement profiles.\n\n" +
            "• Player_Competitive (0.85 skill, high engagement)\n" +
            "• Player_Casual (0.60 skill, medium engagement)\n" +
            "• Player_Learning (0.40 skill, high engagement)\n" +
            "• Player_Struggling (0.25 skill, low engagement)\n" +
            "• Player_Speedrunner (0.95 skill, very high engagement)\n\n" +
            "Each player's lap times and restart behavior are generated based on skill/engagement.\n" +
            "Result: Do ≥4 players restart voluntarily in their first session?",
            MessageType.Info);

        EditorGUILayout.Space(15);

        // Run button
        if (GUILayout.Button("▶ RUN SIMULATION (5-Player Session)", GUILayout.Height(40)))
        {
            RunSimulation();
        }

        EditorGUILayout.Space(10);

        // Reset button
        if (GUILayout.Button("↻ RESET & RUN NEW TEST", GUILayout.Height(35)))
        {
            testCompleted = false;
            reportText = "";
            RunSimulation();
        }

        EditorGUILayout.Space(20);

        // Report display
        if (testCompleted)
        {
            GUILayout.Label("📊 TEST REPORT", EditorStyles.boldLabel);
            EditorGUILayout.Separator();

            scrollPosition = GUILayout.BeginScrollView(scrollPosition, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(reportText, GUILayout.ExpandHeight(true), GUILayout.ExpandWidth(true));
            GUILayout.EndScrollView();

            EditorGUILayout.Space(10);

            if (GUILayout.Button("📋 Copy Report to Clipboard", GUILayout.Height(30)))
            {
                EditorGUIUtility.systemCopyBuffer = reportText;
                EditorUtility.DisplayDialog("Copied", "Report copied to clipboard!", "OK");
            }

            if (GUILayout.Button("💾 Save Report to File", GUILayout.Height(30)))
            {
                string path = EditorUtility.SaveFilePanel(
                    "Save V0 Test Report",
                    "Assets/_Project/Reports",
                    "V0_SimulatedPlayerTest.txt",
                    "txt"
                );

                if (!string.IsNullOrEmpty(path))
                {
                    System.IO.File.WriteAllText(path, reportText);
                    EditorUtility.DisplayDialog("Saved", $"Report saved to:\n{path}", "OK");
                }
            }
        }
        else if (GUILayout.Button("▶ START TEST", GUILayout.Height(40)))
        {
            RunSimulation();
        }
    }

    private void RunSimulation()
    {
        // Find or create test harness
        testHarness = FindObjectOfType<SimulatedPlayerTestHarness>();
        if (testHarness == null)
        {
            GameObject harness = new GameObject("SimulatedPlayerTestHarness");
            testHarness = harness.AddComponent<SimulatedPlayerTestHarness>();
        }

        // Run test
        EditorApplication.delayCall += () =>
        {
            testHarness.RunFullTestSimulation();
            reportText = testHarness.GetReport();
            testCompleted = true;
            Repaint();
        };
    }
}
