using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Environment;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Clean flat stadium for driving-feel tests. One collider per surface type, local coordinates,
    /// automatic drivability validation before save.
    /// </summary>
    public static class DrivingTestTrackBuilder
    {
        private const int SubdivisionsPerEdge = 8; // denser ribbon = smoother edges, fewer visual kinks

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/09 · Build Driving Feel Test Circuit", priority = 21)]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TRACK] Exit Play Mode first.");
                return;
            }
            if (!BuildSilent())
                EditorUtility.DisplayDialog("Track build failed",
                    "Drivability check failed. See Console for details.", "OK");
            else
                EditorSceneManager.SaveOpenScenes();
        }

        public static bool BuildSilent()
        {
            // Preferred: a large but well-sampled flat oval that usually passes on first try.
            if (TryBuild(135f, 195f, 52f, 0f))
                return true;

            Debug.LogWarning("[TRACK] Large oval had issues — trying a smaller, denser fallback (known good proportions).");
            // Reliable fallback: smaller, more points relative to size, very safe clearance.
            return TryBuild(95f, 140f, 42f, 0f);
        }

        public static bool BuildSilent(float halfWidth, float halfLength, float cornerRadius, float baseY)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TRACK] Exit Play Mode before building.");
                return false;
            }

            return TryBuild(halfWidth, halfLength, cornerRadius, baseY);
        }

        private static bool TryBuild(float halfWidth, float halfLength, float cornerRadius, float baseY)
        {
            var polyline = DrivingTestCircuitPreset.ResolveStadiumPolyline(
                halfWidth, halfLength, cornerRadius, baseY,
                out var loopValidation, out string label);

            if (!loopValidation.Ok)
                Debug.LogWarning($"[TRACK] Layout '{label}' marginal — clearance {loopValidation.MinClearanceM:F1}m.");

            return BuildFromPolyline(polyline, label, null, allow3D: false);
        }

        /// <summary>
        /// Shared build pipeline for ANY closed flat centerline polyline: surfaces + colliders,
        /// checkpoints, dressing rules, validation, car placement, countdown. Used by the stadium
        /// presets and by GpCircuitTrackBuilder — new layouts should always come through here.
        /// </summary>
        public static bool BuildFromPolyline(Vector3[] polyline, string label,
            CleanStadiumTrackKit.RunoffZone[] runoffZones,
            (float startFrac, float endFrac, float maxBankDeg, float widthBoost)[] bankedZones = null,
            bool allow3D = true)
        {
            var points = FlatLoopTrackMesh.DeduplicateClosedPoints(
                FlatLoopTrackMesh.BuildPoints(polyline, SubdivisionsPerEdge, allow3D: allow3D));
            Vector3 worldOffset = FlatLoopTrackMesh.RecenterPoints(ref points);
            // COSMETICS §7: banked sections — the road plane rolls and widens, the
            // terrain stays put. Applied before meshing so every layer (road, kerbs,
            // paint, samples for bots/gates) shares the same banked frame.
            if (bankedZones != null)
                foreach (var z in bankedZones)
                    FlatLoopTrackMesh.ApplyBankingZone(points, z.startFrac, z.endFrac,
                        z.maxBankDeg, z.widthBoost, CleanStadiumTrackKit.RoadHalf);
            var samples = FlatLoopTrackMesh.ToSamples(points, closed: true);

            TrackSceneCleanup.PurgeAllTrackContent();
            // Extra visual hygiene: kill any leftover segmented junk from previous fancy builds
            DestroyObjectsWithNamePrefix("Seg_", "Kerb_", "Post_", "Rail_", "Wall_", "Fence_", "Rumble_", "Shoulder_",
                "StartBanner", "StartFinishLine", "StartGantry", "MarshalPost_", "BroadcastHeli", "Scenery_");

            var root = new GameObject(DriftTestCircuitBuilder.TrackRootName);
            root.transform.position = worldOffset;

            // Full dressed loop: road → red/white kerb (solid) → grass runoff (−30% speed,
            // tucked under the kerb) → connected red/white fence. Zero physics gaps by design.
            CleanStadiumTrackKit.Build(root.transform, points, closed: true, runoffZones);
            TrackRoadColliderBaker.FinalizeStadiumTrack(root);
            BuildGround(root.transform, samples);
            BuildCheckpoints(root.transform, samples);
            // Racing identity per the dressing rules: checkered line, start gantry with the
            // big light rig, marshal posts, broadcast helicopter (see TrackDressingKit).
            TrackDressingKit.BuildAll(root.transform, samples);
            // Blender-made world dressing: finish arch, grandstand, tree ring (TrackSceneryKit).
            TrackSceneryKit.BuildAll(root.transform, samples);

            var wp = root.AddComponent<TrackPathWaypoints>();
            wp.SetFromSamples(samples, stride: 4);
            EditorUtility.SetDirty(wp);

            var driveReport = TrackDrivabilityValidator.Validate(root, points, worldOffset);
            if (!driveReport.Drivable)
            {
                Debug.LogError($"[TRACK] DRIVABILITY FAIL — {driveReport.Summary}");
                Object.DestroyImmediate(root);
                return false;
            }

            var worldSamples = ToWorldSamples(samples, worldOffset);
            DrivingFeelControlApplier.ApplyToScene();
            ForestSkillCircuitBuilder.FinalizeTrackAndPlayer(root, worldSamples);
            var car = RealisticControlApplier.FindPlayerCar();
            if (car != null)
                VehicleSpawnPlacement.PlaceOnSample(car, worldSamples[0], 0f, CleanStadiumTrackKit.RoadLift);
            DisableChaseBotForDrivingTest();

            // Broadcast intro (3 camera cuts around the grid) → then the start lights.
            var intro = new GameObject("RaceIntro");
            intro.transform.SetParent(root.transform, false);
            intro.AddComponent<RacingProject.CameraRig.RaceIntroCinematic>();

            // F1-style start lights: grid locked until green, lap timing starts at lights-out.
            var countdown = new GameObject("RaceCountdown");
            countdown.transform.SetParent(root.transform, false);
            countdown.AddComponent<RacingProject.UI.RaceCountdownHud>();

            // Bottom-left minimap: baked track outline + live car dots.
            var minimap = new GameObject("TrackMinimap");
            minimap.transform.SetParent(root.transform, false);
            minimap.AddComponent<RacingProject.UI.TrackMinimapHud>();

            // Race end flow: local analytics/leaderboard + results screen with restart/menu.
            var raceFlow = new GameObject("RaceFlow");
            raceFlow.transform.SetParent(root.transform, false);
            raceFlow.AddComponent<RacingProject.Track.RaceAnalytics>();
            raceFlow.AddComponent<RacingProject.UI.RaceResultsScreen>();
            CartoonSkyEnvironment.EnsureInScene(worldOffset);
            SceneMoodKit.Apply();
            EditorSceneManager.MarkSceneDirty(root.scene);

            float lap = samples[samples.Length - 1].Distance;
            Debug.Log(
                $"[TRACK] Built '{label}' — lap ~{lap:F0}m. {driveReport.Summary} SAVE SCENE (Ctrl+S).");
            return true;
        }

        private static void DisableChaseBotForDrivingTest() =>
            DrivingFeelControlApplier.PurgeExtraBotCars();

        /// <summary>
        /// ROLLING MEADOW ground: perlin hills instead of the dead-flat plane. Terrain is
        /// perfectly flat inside a 26m corridor around the track (road + dressing stay
        /// clean — golden rule), then swells into gentle mounds farther out. Giant World's
        /// snap-to-ground plants trees and props ON the mounds.
        /// </summary>
        private static void BuildGround(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            float minY = float.MaxValue, minX = float.MaxValue, maxX = float.MinValue,
                  minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var s in samples)
            {
                minY = Mathf.Min(minY, s.Center.y);
                minX = Mathf.Min(minX, s.Center.x); maxX = Mathf.Max(maxX, s.Center.x);
                minZ = Mathf.Min(minZ, s.Center.z); maxZ = Mathf.Max(maxZ, s.Center.z);
            }
            float groundY = minY - 1.2f;
            const float padM = 420f;
            minX -= padM; maxX += padM; minZ -= padM; maxZ += padM;

            const int N = 96;
            var verts = new Vector3[N * N];
            for (int iz = 0; iz < N; iz++)
            for (int ix = 0; ix < N; ix++)
            {
                float x = Mathf.Lerp(minX, maxX, ix / (float)(N - 1));
                float z = Mathf.Lerp(minZ, maxZ, iz / (float)(N - 1));

                // distance to the centerline AND the road's height there — the ground must
                // FOLLOW the road's elevation beside it (trees were planting ~9m below
                // elevated sections, and the road floated over a disconnected field).
                float d2 = float.MaxValue;
                float roadY = 0f;
                for (int s = 0; s < samples.Length; s += 3)
                {
                    float dx = samples[s].Center.x - x, dz = samples[s].Center.z - z;
                    float dd = dx * dx + dz * dz;
                    if (dd < d2) { d2 = dd; roadY = samples[s].Center.y; }
                }
                float t = Mathf.Clamp01((Mathf.Sqrt(d2) - 26f) / 90f);
                t = t * t * (3f - 2f * t); // road-hugging shelf → open landscape

                // near: a shelf just under the road — a GENTLE 0.35m lip, not the old
                // 1m cliff (the cliff opened a crawl-gap under the wall AND made
                // off-road excursions a flight: drop off the edge at speed = airborne).
                float nearY = roadY - 0.35f;
                // far: rolling mounds with only a HINT of terracing. The old 2.4m
                // hard steps were launch ramps at 170 km/h (FloatProbe: repeated
                // 1.5-3.6s flights over 'DriftGround'). 1.2m steps at 25% blend keep
                // the topographic look but drive like washboard, not ski jumps.
                // dune drama is DISTANCE-GATED: within ~160m of the road the meadow is
                // gentle swells you can actually drive (probe still caught +4m launches
                // at the 170 km/h off-road cap on full-size mounds); the big terraced
                // dunes only rise far away, where they're scenery, not a ski jump.
                float terrOn = Mathf.Clamp01((Mathf.Sqrt(d2) - 160f) / 80f);
                float amp = Mathf.Lerp(0.35f, 1f, terrOn);
                float mounds = (Mathf.PerlinNoise(x * 0.006f + 13.7f, z * 0.006f + 7.1f) * 7f +
                                Mathf.PerlinNoise(x * 0.025f + 3.1f, z * 0.025f + 9.4f) * 1.6f) * amp;
                float farTerraced = groundY + Mathf.Round(mounds / 1.2f) * 1.2f;
                float farY = Mathf.Lerp(groundY + mounds, farTerraced, 0.25f * terrOn);

                verts[iz * N + ix] = new Vector3(x, Mathf.Lerp(nearY, farY, t), z);
            }

            var tris = new int[(N - 1) * (N - 1) * 6];
            int w = 0;
            for (int iz = 0; iz < N - 1; iz++)
            for (int ix = 0; ix < N - 1; ix++)
            {
                int a = iz * N + ix, b = a + 1, c = a + N, d = c + 1;
                tris[w++] = a; tris[w++] = c; tris[w++] = b;
                tris[w++] = b; tris[w++] = c; tris[w++] = d;
            }

            var mesh = new Mesh { name = "MeadowGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var pad = new GameObject("DriftGround"); // historic name — cleanup relies on it
            pad.transform.SetParent(parent, false);
            pad.AddComponent<MeshFilter>().sharedMesh = mesh;
            pad.AddComponent<MeshRenderer>().sharedMaterial =
                new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    // warm gold-green meadow — harmonized with the sunset key light
                    color = new Color(0.38f, 0.52f, 0.22f)
                };

            // Collider doubles as the off-track catch surface AND the Giant World snap target.
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0) pad.layer = trackLayer;
            pad.AddComponent<MeshCollider>().sharedMesh = mesh;
            TrackSurfaceProfile.Configure(pad, TrackSurfaceProfile.SurfaceKind.Runoff, 0.45f, 0.7f);
        }

        private static void BuildCheckpoints(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            var cpRoot = new GameObject("Checkpoints");
            cpRoot.transform.SetParent(parent, false);
            float lap = samples[samples.Length - 1].Distance;
            int[] fracs = { 0, 25, 50, 75 };
            // WIDE gates (Ignition Cup soak finding): at road+2m wide / 4m tall / 3m
            // deep, the ace line's corner cuts (up to ~11m inside the centerline) and
            // crest jumps slipped PAST gates — laps registered only every 2-3 circuits,
            // and one track never registered at all (a 5-hour "lap 1"). Triggers are
            // invisible; generous margins cost nothing: full cut range wide, jump-proof
            // tall, high-speed-proof deep.
            float gateWidth = CleanStadiumTrackKit.RoadWidth + 26f;

            for (int i = 0; i < fracs.Length; i++)
            {
                float target = lap * (fracs[i] / 100f);
                int idx = 0;
                for (int j = 0; j < samples.Length; j++)
                {
                    if (samples[j].Distance >= target) { idx = j; break; }
                }

                var s = samples[idx];
                var gate = new GameObject(i == 0 ? "Checkpoint_0_Finish" : $"Checkpoint_{i}");
                gate.transform.SetParent(cpRoot.transform, false);
                gate.transform.localPosition = s.Center + Vector3.up * (CleanStadiumTrackKit.RoadLift + 1.5f);
                gate.transform.localRotation = Quaternion.LookRotation(s.Tangent, Vector3.up);

                var box = gate.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(gateWidth, 14f, 8f);

                var cp = gate.AddComponent<Checkpoint>();
                var so = new SerializedObject(cp);
                so.FindProperty("_index").intValue = i;
                so.FindProperty("_isFinishLine").boolValue = i == 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static SkillCircuitSpline.Sample[] ToWorldSamples(SkillCircuitSpline.Sample[] local, Vector3 offset)
        {
            var world = new SkillCircuitSpline.Sample[local.Length];
            for (int i = 0; i < local.Length; i++)
            {
                world[i] = local[i];
                world[i].Center += offset;
            }
            return world;
        }

        private static void DestroyObjectsWithNamePrefix(params string[] prefixes)
        {
            var all = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            foreach (var go in all)
            {
                if (go == null) continue;
                string n = go.name;
                foreach (var p in prefixes)
                {
                    if (n.StartsWith(p))
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                        break;
                    }
                }
            }
        }
    }
}
