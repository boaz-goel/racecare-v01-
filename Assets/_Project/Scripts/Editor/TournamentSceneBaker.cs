using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Bakes the four Ignition Cup round scenes so a single APK carries every venue
    /// (one scene = one topology is the project invariant — four rounds therefore need
    /// four scenes). For each round: rebuild the track in the active race scene, respawn
    /// the bot grid, save a COPY as Race_&lt;Track&gt;.unity, register it in Build
    /// Settings. Finishes by rebuilding Tropicana + grid in place so the ship scene
    /// (Prototype) leaves this sweep exactly as AllTracksValidator leaves it.
    /// Round order matches TournamentSeries.Rounds.
    /// </summary>
    public static class TournamentSceneBaker
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/36 · Bake Ignition Cup Scenes (4)", priority = 150)]
        public static void Bake()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CUP] Exit Play Mode first.");
                return;
            }

            // Batch mode starts on an empty untitled scene — the builders need the
            // ship scene's PlayerCar + race flow as the base for every round.
            string baseScene = $"{ScenesFolder}/Prototype.unity";
            if (EditorSceneManager.GetActiveScene().path != baseScene)
                EditorSceneManager.OpenScene(baseScene);
            if (GameObject.Find("PlayerCar") == null)
            {
                Debug.LogError("[CUP] Base scene has no PlayerCar — aborting bake.");
                return;
            }

            (string scene, System.Action build)[] rounds =
            {
                ("Race_StaticAlley",        TrackCityCircuit.Build),
                ("Race_VulturePass",        TrackCanyonRally.Build),
                ("Race_DriftwoodBay",       TrackTropicalSprint.Build),
                ("Race_TropicanaDownhill",  TropicanaDownhillBuilder.Build),
            };

            var report = new System.Text.StringBuilder("[CUP] ===== CUP SCENE BAKE =====\n");
            var bakedPaths = new List<string>();

            foreach (var r in rounds)
            {
                r.build();
                var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
                if (root == null)
                {
                    report.AppendLine($"  {r.scene}: FAIL — build produced no track");
                    continue;
                }
                // ONE SCENE, ONE TOPOLOGY (the project invariant): the ship scene may
                // carry a generated-FBX track the builder's purge doesn't know by name.
                // A survivor means BotGridBuilder finds the WRONG TrackPathWaypoints
                // and bakes the grid 1.7km off the new track (the Build-011 cup bug).
                foreach (var stray in Object.FindObjectsByType<Track.TrackPathWaypoints>(
                             FindObjectsSortMode.None))
                    if (stray.gameObject != root)
                    {
                        report.AppendLine($"  purged stray track: {stray.gameObject.name}");
                        Object.DestroyImmediate(stray.gameObject);
                    }
                BotGridBuilder.Spawn();

                string path = $"{ScenesFolder}/{r.scene}.unity";
                // saveAsCopy keeps the ACTIVE scene on its own path — the next round
                // keeps rebuilding the same working scene, not the copy.
                bool saved = EditorSceneManager.SaveScene(
                    EditorSceneManager.GetActiveScene(), path, saveAsCopy: true);
                report.AppendLine($"  {r.scene}: {(saved ? "SAVED" : "SAVE FAILED")} → {path}");
                if (saved) bakedPaths.Add(path);
            }

            // Leave the working scene as the validator does: Tropicana + grid, saved.
            TropicanaDownhillBuilder.Build();
            BotGridBuilder.Spawn();
            EditorSceneManager.SaveOpenScenes();

            RegisterInBuildSettings(bakedPaths, report);
            report.AppendLine($"[CUP] ===== {bakedPaths.Count}/4 round scenes baked =====");
            if (bakedPaths.Count == rounds.Length) Debug.Log(report.ToString());
            else Debug.LogError(report.ToString());
        }

        private static void RegisterInBuildSettings(
            List<string> paths, System.Text.StringBuilder report)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string path in paths)
            {
                bool present = scenes.Exists(s => s.path == path);
                if (!present)
                {
                    scenes.Add(new EditorBuildSettingsScene(path, true));
                    report.AppendLine($"  build settings + {path}");
                }
                else
                {
                    int idx = scenes.FindIndex(s => s.path == path);
                    if (!scenes[idx].enabled)
                        scenes[idx] = new EditorBuildSettingsScene(path, true);
                }
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
