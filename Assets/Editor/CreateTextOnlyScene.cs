using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;

public class CreateTextOnlyScene
{
    [MenuItem("Build/Create Text-Only Scene & Build")]
    public static void CreateAndBuild()
    {
        Debug.Log("Creating text-only scene...");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Minimal camera - no post-processing
        var cameraGO = new GameObject("MainCamera");
        var camera = cameraGO.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.fieldOfView = 60;
        cameraGO.transform.position = new Vector3(0, 0, -10);
        cameraGO.AddComponent<AudioListener>();

        // No canvas - just text mesh in world space
        var textGO = new GameObject("StatusText");
        var textMesh = textGO.AddComponent<TextMesh>();
        textMesh.text = "City Car Racing\nV0.1\nLoading...";
        textMesh.fontSize = 40;
        textMesh.alignment = TextAlignment.Center;
        textMesh.color = new Color(0, 0.8f, 1f, 1f);
        textGO.transform.position = new Vector3(0, 0, 0);

        EditorSceneManager.SaveScene(scene, "Assets/_Project/Scenes/TextOnlyScene.unity");

        Debug.Log("✅ Scene created - building now...");

        string[] scenes = new string[] { "Assets/_Project/Scenes/TextOnlyScene.unity" };

        var buildOptions = new BuildPlayerOptions();
        buildOptions.scenes = scenes;
        buildOptions.locationPathName = "Build/RaceQuest.exe";
        buildOptions.target = BuildTarget.StandaloneWindows64;
        buildOptions.options = BuildOptions.None;

        var report = BuildPipeline.BuildPlayer(buildOptions);

        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.Log("✅✅✅ BUILD SUCCESSFUL - Game should display text!");
        }
    }
}
