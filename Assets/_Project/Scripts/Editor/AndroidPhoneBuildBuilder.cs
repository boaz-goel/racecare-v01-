using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>Builds a landscape APK for on-device testing (e.g. Galaxy S23 Ultra + BT gamepad).</summary>
    public static class AndroidPhoneBuildBuilder
    {
        // 018 ships: the Dudy vector shaders force-included (they were stripped, which is why
        // the shoulder pulses and the car electricity were invisible on device), 400 km/h
        // turbo, a helicopter pass over the grid, and a finish beat before the results.
        // 017 shipped: the 333 ms countdown hitch (bots no longer build ten particle systems
        // each), richer player wheel dust, and a top speed of 300 km/h that can actually be
        // reached rather than merely configured.
        private const string ApkRelativePath = "Builds/Android/RaceQuest-026.apk";
        private const string PackageId = "com.racequest.game";

        [MenuItem(RacingProjectMenuOrder.Root + "50 · Build Android APK (Phone Test)", priority = 500)]
        public static void BuildFromMenu() => BuildInternal(showDialog: true);

        /// <summary>
        /// A shareable RELEASE build, from the menu.
        ///
        /// Boaz, 2026-08-11: "I want to make an APK — build it and send it to my Drive."
        /// An APK that leaves this machine should not be a development build: those carry
        /// the profiler and script debugging, run measurably slower, and would make the
        /// game look worse than it is to whoever opens it.
        ///
        /// Release was already supported, but only via the RQ_RELEASE environment variable,
        /// which is read at build time from the EDITOR's environment — and there is no way
        /// to inject a variable into an editor that is already running. So the only route to
        /// a release APK was a headless command-line build, which cannot run while the
        /// project is open here. A menu item costs three lines and removes that whole trap.
        /// </summary>
        [MenuItem(RacingProjectMenuOrder.Root + "50r · Build Android APK (RELEASE, shareable)", priority = 501)]
        public static void BuildReleaseFromMenu()
        {
            // NO DIALOG. This build is always run from automation — the APK is copied to
            // Drive and installed by script the moment it lands — and the "APK built
            // successfully" modal blocks Unity's main thread until someone clicks OK.
            // That froze the editor bridge for a stretch today and produced a run of
            // timeouts I spent time diagnosing as a hung editor. Unity was fine; it was
            // waiting on a button nobody was there to press. The log line is the report.
            _forceRelease = true;
            try { BuildInternal(showDialog: false); }
            finally { _forceRelease = false; }
        }

        private static bool _forceRelease;

        /// <summary>Set RQ_RELEASE=1, or use menu 50r, to build a shareable release APK.</summary>
        private static bool ReleaseRequested =>
            _forceRelease || System.Environment.GetEnvironmentVariable("RQ_RELEASE") == "1";

        public static void BuildFromCommandLine()
        {
            if (!BuildInternal(showDialog: false))
                EditorApplication.Exit(1);
            EditorApplication.Exit(0);
        }

        private static bool BuildInternal(bool showDialog)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[ANDROID] Exit Play Mode before building.");
                return false;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Racing Project", "Preparing phone build…", 0.1f);
                // DO NOT bootstrap here! RunFullBootstrap rebuilt a basic stadium over
                // whatever scene Boaz prepared (GP circuit, giant world, dressing) and
                // saved it — APKs shipped WITHOUT his world. The build must package the
                // scene exactly as saved. Guard: just verify a track exists.
                if (Object.FindFirstObjectByType<RacingProject.Track.TrackPathWaypoints>() == null)
                    Debug.LogWarning("[ANDROID] No track found in the open scene — did you run " +
                                     "33 + 18 + 34 + 36 and Ctrl+S? Building anyway, as saved.");

                EditorUtility.DisplayProgressBar("Racing Project", "Switching to Android…", 0.35f);
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(
                            BuildTargetGroup.Android, BuildTarget.Android))
                    {
                        Debug.LogError("[ANDROID] Could not switch to Android. Install Android Build Support in Unity Hub.");
                        return false;
                    }
                }

                ApplyAndroidPlayerSettings();

                string apkPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ApkRelativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(apkPath));

                string[] scenes = EditorBuildSettings.scenes
                    .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                    .Select(s => s.path)
                    .ToArray();
                if (scenes.Length == 0)
                    scenes = new[] { PlayableBootstrap.PrototypeScenePath };

                EditorUtility.DisplayProgressBar("Racing Project", "Building APK…", 0.7f);
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = apkPath,
                    target = BuildTarget.Android,
                    // RELEASE builds (RQ_RELEASE=1) drop the Development flag: no
                    // "Development Build" watermark burned on screen, no debugging hooks,
                    // full optimisation. That is what you hand to someone else — a dev
                    // build makes the game look slower and less finished than it is.
                    options = ReleaseRequested
                        ? BuildOptions.None
                        : BuildOptions.Development | BuildOptions.AllowDebugging
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError($"[ANDROID] Build failed: {report.summary.result}");
                    return false;
                }

                Debug.Log($"[ANDROID] APK ready: {apkPath}");
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("Phone test build",
                        "APK built successfully.\n\n" +
                        $"File:\n{apkPath}\n\n" +
                        "Flow: Boot → Menu → Garage → Race\n\n" +
                        "Install on phone:\n" +
                        "1. Copy APK (USB / cloud)\n" +
                        "2. Open file → allow install\n" +
                        "3. Launch — landscape, touch + gamepad",
                        "OK");
                }

                return true;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>"Builds/Android/RaceQuest-026.apk" -> "026". Falls back to the raw path
        /// rather than to a fixed string, because a stamp that quietly reports the wrong
        /// number is worse than one that reports something obviously odd.</summary>
        private static string ExtractBuildNumber(string apkPath)
        {
            var m = System.Text.RegularExpressions.Regex.Match(apkPath, @"(\d+)\.apk$");
            return m.Success ? m.Groups[1].Value : System.IO.Path.GetFileNameWithoutExtension(apkPath);
        }

        private static void ApplyAndroidPlayerSettings()
        {
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);
            PlayerSettings.productName = "RaceQuest";
            // THE BUILD NUMBER TRAVELS WITH THE APK. Boaz asked for the build to say which
            // build it is, and BuildStamp reads Application.version to do it — so the number
            // has to be stamped here, from the one place that already knows it: the output
            // filename. Hard-coding "0.0.3" made every APK claim to be the same version,
            // which is precisely how a day was spent reading build 018's telemetry while
            // believing it was 019.
            PlayerSettings.bundleVersion = ExtractBuildNumber(ApkRelativePath);
            PlayerSettings.Android.bundleVersionCode = PlayerSettings.Android.bundleVersionCode + 1;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.development = !ReleaseRequested;
        }
    }
}
