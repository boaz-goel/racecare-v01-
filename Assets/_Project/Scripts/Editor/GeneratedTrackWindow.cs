using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// One-click AI track builder: type a prompt, press the button — the local AI
    /// designs the lap, Blender builds the themed world, Unity imports and installs
    /// it with the car on the start line. Wraps tools-blender/generate_lap.ps1.
    /// </summary>
    public class GeneratedTrackWindow : EditorWindow
    {
        private static readonly string[] Themes = { "(let AI pick)", "snow_mountain", "pirate_shore", "dragon_nest" };
        private static readonly string[] Surfaces = { "(theme default)", "asphalt", "cement", "stone", "sand", "snow" };

        private string _prompt = "A fun challenging mountain lap with sharp turns, deep dives and hard climbs";
        private int _theme;
        private int _surface;
        private int _seed = 7;
        private string _log = "";
        private Vector2 _scroll;

        [MenuItem("Tools/Racing Project/91 · Generate Track (AI)…")]
        public static void Open()
        {
            GetWindow<GeneratedTrackWindow>("AI Track Builder");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Describe the track and world:", EditorStyles.boldLabel);
            _prompt = EditorGUILayout.TextArea(_prompt, GUILayout.MinHeight(50));
            _theme = EditorGUILayout.Popup("Theme", _theme, Themes);
            _surface = EditorGUILayout.Popup("Road surface", _surface, Surfaces);
            _seed = EditorGUILayout.IntField("World seed", _seed);

            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button("GENERATE + INSTALL", GUILayout.Height(36)))
                Run();
            EditorGUI.EndDisabledGroup();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorGUILayout.HelpBox("Stop Play mode to build a track.", MessageType.Info);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.TextArea(_log, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void Run()
        {
            string script = Path.Combine(Directory.GetCurrentDirectory(), "tools-blender", "generate_lap.ps1");
            if (!File.Exists(script))
            {
                _log = "generate_lap.ps1 not found at " + script;
                return;
            }

            var args = new StringBuilder();
            args.Append("-NoProfile -ExecutionPolicy Bypass -File \"").Append(script).Append("\"");
            args.Append(" -Prompt \"").Append(_prompt.Replace("\"", "'")).Append("\"");
            if (_theme > 0) args.Append(" -Theme ").Append(Themes[_theme]);
            args.Append(" -Seed ").Append(_seed);
            // surface is chosen by the AI; a manual pick overrides via env var read below
            if (_surface > 0) args.Append(" -Surface ").Append(Surfaces[_surface]);

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = args.ToString(),
                WorkingDirectory = Directory.GetCurrentDirectory(),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };

            _log = "Running: generate_lap.ps1 …\n";
            try
            {
                EditorUtility.DisplayProgressBar("AI Track Builder", "Local AI + Blender are building the world…", 0.4f);
                using (var p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(300000);
                    _log += stdout;
                    if (!string.IsNullOrEmpty(stderr)) _log += "\n[stderr]\n" + stderr;
                    if (p.ExitCode != 0)
                    {
                        _log += $"\nFAILED (exit {p.ExitCode}) — see output above.";
                        Debug.LogError("[GEN-TRACK] generation failed — open the AI Track Builder window for the log.");
                        return;
                    }
                }

                EditorUtility.DisplayProgressBar("AI Track Builder", "Importing FBX…", 0.8f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                GeneratedTrackInstaller.Install();
                _log += "\nDONE — track installed, car on the start line. Press Play!";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
