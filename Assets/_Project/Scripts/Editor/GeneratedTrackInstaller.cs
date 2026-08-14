using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// One-click install of the AI-generated lap (tools-blender/generate_lap.ps1 output).
    /// Replaces any previous install, wires colliders + TrackSurfaceProfiles by child
    /// name (Road=Asphalt, Terrain=Runoff, Rocks=Barrier, Water=decor-only), puts the
    /// player on the start line and saves the scene.
    /// </summary>
    public static class GeneratedTrackInstaller
    {
        private const string TrackDir = "Assets/_Project/Art/TrackPieces/";

        /// <summary>
        /// Which generated track to install. Set RQ_TRACK to a spec's "name" to install that
        /// one; empty keeps the historical shared slot.
        ///
        /// Tracks used to share ONE output name, so generating a second world silently
        /// overwrote the first — and any scene referencing that FBX by GUID kept its
        /// reference while its geometry changed underneath it. That is how the lava world
        /// became a pirate island without its scene being touched (2026-08-05).
        /// </summary>
        /// <summary>
        /// Which generated track to install. Resolution order matters and is the fix for the
        /// worst bug of 2026-08-09.
        ///
        /// THE BUG: this used to be `RQ_TRACK ?? "Custom_Lap"`. RQ_TRACK is set by the headless
        /// driver but NEVER by the editor, so clicking menu 90 always installed
        /// GEO_Track_Custom_Lap.fbx. Meanwhile the generator writes whatever the spec's "name"
        /// says -- GEO_Track_PirateIsland.fbx for the flagship. The two never met. A whole day
        /// of generator work (water clearance, smooth shading, dense kerbs, frame furniture, the
        /// vertex-colour bake) went into a file the editor never opened, while Boaz kept
        /// reporting "still square" against a four-day-old track and I kept re-diagnosing the
        /// geometry instead of checking that the file reached the game at all.
        ///
        /// So: prefer what was ACTUALLY GENERATED LAST. generate_lap.ps1 writes the resolved
        /// layout to Temp/lap_params.json including its "name", so that file is the honest
        /// record of what is on disk. Env var still wins for the headless driver, and
        /// Custom_Lap remains the last resort for a project with no generation history.
        /// </summary>
        private static string TrackName
        {
            get
            {
                var n = System.Environment.GetEnvironmentVariable("RQ_TRACK");
                if (!string.IsNullOrEmpty(n)) return n;

                try
                {
                    string p = System.IO.Path.Combine(
                        System.IO.Directory.GetParent(Application.dataPath).FullName,
                        "Temp", "lap_params.json");
                    if (System.IO.File.Exists(p))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(
                            System.IO.File.ReadAllText(p), "\"name\"\\s*:\\s*\"([^\"]+)\"");
                        if (m.Success)
                        {
                            string name = m.Groups[1].Value.Trim();
                            // only trust it if the FBX it names is really on disk
                            if (name.Length > 0 &&
                                System.IO.File.Exists(TrackDir + "GEO_Track_" + name + ".fbx"))
                                return name;
                        }
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[Install] could not read the last generated track name " +
                                     $"({e.GetType().Name}) — falling back to Custom_Lap.");
                }
                return "Custom_Lap";
            }
        }

        private static string PrefabPath => TrackDir + "GEO_Track_" + TrackName + ".fbx";
        private static readonly Vector3 InstallPos = new Vector3(2000f, 0f, 2000f);

        // Every root name any manual builder creates (stadium, desert, Caribbean,
        // forest, myth...). ONE SCENE, ONE TOPOLOGY is an invariant, not a menu step:
        // Install() sweeps these automatically on every run.
        private static readonly string[] OldTopologyPrefixes =
        {
            "Track_", "Checkpoints", "RaceGrid", "Scenery_", "Forest_Scenery",
            "ThemeAmbientFx", "BotPath", "DuneField", "LargeAssets", "MediumAssets",
            "SmallAssets", "ParallaxLayers", "SandWind", "DriftGround", "BoulderGroup",
            "BeachSplitLane", "StartGantry", "StartFinishLine", "BroadcastHeli",
            "LightPoles", "Summit_", "LavaLake", "RockArch", "TrackSurface_",
            "RoadMarkings", "RoadShoulders", "CenterLine", "SkillZones",
            "SkillSections", "SkillHighlights", "Embankments",
        };

        /// <summary>
        /// Enforce ONE SCENE, ONE TOPOLOGY.
        ///
        /// The name list above is a convenience, NOT the guarantee: it only catches roots
        /// somebody remembered to name conventionally. Installing into a baked race scene
        /// (Race_TropicanaDownhill etc.) left the old circuit standing and dropped the new
        /// lap on top of it — two tracks in the same volume, which produces "Invalid
        /// worldAABB" spam and a car that cannot find a sane surface to drive on.
        ///
        /// So the real rule is behavioural: a root that carries a DRIVABLE SURFACE is a
        /// track, whatever it is called, and there may only be one. Names are the fallback
        /// for purely cosmetic scenery, which has no component to detect.
        /// </summary>
        private static int SweepOldTopologies()
        {
            var toDestroy = new List<GameObject>();
            var reasons = new List<string>();

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("GEO_Track_")) continue;   // any generated lap

                // 1. Behavioural: does this root contain drivable surface anywhere below it?
                if (root.GetComponentsInChildren<TrackSurfaceProfile>(true).Length > 0)
                {
                    toDestroy.Add(root);
                    reasons.Add($"{root.name} (drivable surface)");
                    continue;
                }

                // 2. Name fallback, for cosmetic scenery with nothing to detect.
                foreach (var prefix in OldTopologyPrefixes)
                {
                    if (root.name.StartsWith(prefix))
                    {
                        toDestroy.Add(root);
                        reasons.Add($"{root.name} (name)");
                        break;
                    }
                }
            }

            foreach (var go in toDestroy)
                Object.DestroyImmediate(go);

            if (reasons.Count > 0)
                Debug.Log("[GEN-TRACK] swept " + reasons.Count + " old root(s): " +
                          string.Join(", ", reasons));
            return toDestroy.Count;
        }

        /// <summary>Manual sweep — normally unnecessary: Install() sweeps automatically.</summary>
        [MenuItem("Tools/Racing Project/89 · Clear Old Tracks (Keep Generated)")]
        public static void ClearOldTracks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[GEN-TRACK] Stop Play mode first, then run this again.");
                return;
            }
            int removed = SweepOldTopologies();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[GEN-TRACK] Cleared {removed} old track root(s) — scene now holds only the generated world. " +
                      "Run 00 · Quick Play Setup any time to rebuild the stadium.");
        }

        /// <summary>
        /// Headless install: open a scene, install the generated lap, save, and VERIFY.
        ///
        /// Exists because the editor path needs a human to click a menu item, and when the
        /// scene is already broken that human cannot tell whether the click worked. This
        /// runs the same Install() and then asserts the outcome — exactly one track root,
        /// a PlayerCar, and the car standing on the new surface — so a silent failure
        /// cannot be mistaken for success.
        ///
        ///   Unity -batchmode -executeMethod
        ///     RacingProject.EditorTools.GeneratedTrackInstaller.InstallHeadless -quit
        ///
        /// Scene defaults to Race_TropicanaDownhill; override with RQ_SCENE.
        /// </summary>
        public static void InstallHeadless()
        {
            string sceneName = System.Environment.GetEnvironmentVariable("RQ_SCENE");
            if (string.IsNullOrEmpty(sceneName)) sceneName = "Race_TropicanaDownhill";
            string scenePath = $"Assets/_Project/Scenes/{sceneName}.unity";

            if (!File.Exists(scenePath))
            {
                Debug.LogError($"[HEADLESS] scene not found: {scenePath}");
                EditorApplication.Exit(2);
                return;
            }

            // FORCE A FRESH FBX IMPORT WITH COLOURS (2026-08-08). The first headless run
            // instantiated a STALE import -- the .meta predated the vertex-colour bake, so
            // Unity's cached mesh had no colours and the smooth ground silently skipped.
            // Re-importing here guarantees the mesh the installer instantiates is the one
            // that was just generated, colours and all.
            EnsureFbxVertexColours(PrefabPath);

            Debug.Log($"[HEADLESS] opening {scenePath}");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            Install();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HEADLESS] saved {scenePath}");

            // A scene the player can select but that is not in Build Settings ships as a
            // crash on tap. Register it here so the two can never drift apart.
            var builds = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!builds.Exists(s => s.path == scenePath))
            {
                builds.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = builds.ToArray();
                Debug.Log($"[HEADLESS] added to Build Settings (index {builds.Count - 1})");
            }
            else
            {
                Debug.Log("[HEADLESS] already in Build Settings");
            }

            // ── verify, do not assume ────────────────────────────────────────────
            int trackRoots = 0, generatedRoots = 0;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                bool drivable = root.GetComponentsInChildren<TrackSurfaceProfile>(true).Length > 0;
                if (drivable) trackRoots++;
                if (root.name.StartsWith("GEO_Track_")) generatedRoots++;
            }

            var car = GameObject.Find("PlayerCar");
            string carPos = car != null ? car.transform.position.ToString("F1") : "MISSING";

            Debug.Log($"[HEADLESS] VERIFY drivableRoots={trackRoots} generatedRoots={generatedRoots} " +
                      $"playerCar={carPos}");

            if (trackRoots != 1 || generatedRoots != 1 || car == null)
            {
                Debug.LogError("[HEADLESS] FAILED: expected exactly 1 drivable root, 1 generated " +
                               "root and a PlayerCar. The scene is still not playable.");
                EditorApplication.Exit(3);
                return;
            }
            Debug.Log("[HEADLESS] OK — scene holds exactly one track and a car on it.");
        }

        [MenuItem("Tools/Racing Project/90 · Install Generated Lap")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[GEN-TRACK] Stop Play mode first, then run this again.");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[GEN-TRACK] FBX not found at " + PrefabPath +
                               " — run tools-blender/generate_lap.ps1 first.");
                return;
            }

            // THE INVARIANT: one scene, one topology. The player must never spawn
            // on some other track after an install — sweep them all, every time.
            // Collect-then-destroy: DestroyImmediate inside a foreach skips items.
            var oldLaps = new List<GameObject>();
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("GEO_Track_"))
                    oldLaps.Add(root);
            foreach (var go in oldLaps)
                Object.DestroyImmediate(go);

            int sweptOld = SweepOldTopologies();

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = InstallPos;

            int trackLayer = LayerMask.NameToLayer("TrackSurface");
            int colliders = 0;
            foreach (var mf in instance.GetComponentsInChildren<MeshFilter>())
            {
                var go = mf.gameObject;
                // COSMETIC ONLY — must never affect driving. Anything NOT listed here falls
                // through to the blanket AddComponent<MeshCollider>() below, so a new
                // decorative mesh that forgets to register lands 100+ solid obstacles beside
                // the racing line. "Landmarks" (lap_landmarks frame furniture) is deliberately
                // placed 4-16 m off the tarmac with gate pillars right at the edge — exactly
                // the geometry that would be unplayable with colliders on.
                if (go.name == "Water" || go.name == "Props" || go.name == "Kerbs" ||
                    go.name == "Flora" || go.name == "EdgeLines" || go.name == "Billboards" ||
                    go.name == "Clouds" || go.name == "Nessie" || go.name == "Fissures" ||
                    go.name == "Landmarks" || go.name == "Horizon")
                    continue;

                // Light fixtures are the one family that CANNOT be merged into a single
                // cosmetic mesh: Unity drives each one individually (flicker, colour, dead
                // units), so they arrive as ~140 separate objects. That is exactly the case
                // the warning above describes — without this they would each take a
                // MeshCollider and hang a solid obstacle off every ceiling.
                //
                // Prefix, not exact name, because the name IS the behaviour contract the
                // Blender build writes: LIGHT_<AMB|MARK|DEAD>_<level>_<index> (+ _Rod).
                if (go.name.StartsWith("LIGHT_"))
                    continue;

                if (go.name == "Runoff")
                {
                    // gravel/sand slow-zone aprons: -20% speed, reduced grip
                    if (go.GetComponent<MeshCollider>() == null) go.AddComponent<MeshCollider>();
                    TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Runoff, 0.8f, 0.85f);
                    go.layer = trackLayer;
                    colliders++;
                    continue;
                }

                if (go.name == "Walls")
                {
                    // GP barrier walls: uncrossable, real speed penalty on contact.
                    // 2.6m tall + 3m underground skirt in the mesh seals every gap.
                    // BarrierGlide handles non-convex meshes via radial collider rays.
                    if (go.GetComponent<MeshCollider>() == null) go.AddComponent<MeshCollider>();
                    TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f);
                    colliders++;
                    continue;
                }

                if (go.name == "Obstacles")
                {
                    // deliberate on-road challenge pieces: solid bumps the wheels can
                    // ride over (Asphalt profile = normal ground rules, no glide math)
                    if (go.GetComponent<MeshCollider>() == null) go.AddComponent<MeshCollider>();
                    TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f);
                    go.layer = trackLayer;
                    colliders++;
                    continue;
                }

                if (go.GetComponent<MeshCollider>() == null) go.AddComponent<MeshCollider>();
                colliders++;
                switch (go.name)
                {
                    case "Terrain":
                        go.layer = trackLayer;
                        TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Runoff, 0.85f, 0.8f);
                        ApplyVertexColourGround(go);   // the third link — see below
                        break;
                    case "Rocks":
                        // solid scenery, NO TrackSurfaceProfile: the Barrier glide system
                        // calls Physics.ClosestPoint, which cannot work on this huge
                        // non-convex merged mesh (warning spam + broken glide normals).
                        // Rocks are ≥95m off the racing line — a plain hard crash is correct.
                        break;
                    default: // "Road", or the legacy single-mesh lap
                        go.layer = trackLayer;
                        TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f);
                        break;
                }
            }

            // ── THE STANDING RULE: NO ONE SHIPS WITH THE SQUARES ──────────────────────────
            // Boaz, 2026-08-09, as a permanent rule and not a one-off fix: "from now on we
            // NEVER leave those squares, no matter what -- by default whatever Unity builds
            // gets the colour and the shading smeared."
            //
            // Every faceted-square complaint this session came from the same shape of bug: a
            // hard per-face decision (height threshold, slope threshold, normal.z threshold)
            // applied to geometry made of discrete faces. The generator side is now banded in
            // each place we found, but "each place we found" is exactly the wrong guarantee --
            // the next new mesh will reintroduce it. So the installer enforces the outcome
            // instead of trusting the source: every generated mesh gets its per-face colour
            // mosaic relaxed into a smooth vertex-colour field, by default, whether or not
            // anyone remembered.
            //
            // EXEMPT: Road, Kerbs, EdgeLines. Their hard edges are INFORMATION -- a blurred
            // lane marking or a smeared kerb stripe is worse than a faceted hill, and the kerb
            // stripe rate is a deliberate speed cue.
            SmoothEveryGeneratedMesh(instance);

            // ambient life over the generated world (cosmetic only): circling birds
            // + the cute meadow layer (sheep, butterflies, ducks, birdsong, baa)
            if (instance.GetComponent<AmbientWildlife>() == null)
                instance.AddComponent<AmbientWildlife>();
            if (instance.GetComponent<CuteCritters>() == null)
                instance.AddComponent<CuteCritters>();
            // the loch monster: give her the swim (cosmetic only, no collider)
            foreach (var tr in instance.GetComponentsInChildren<Transform>())
                if (tr.name == "Nessie" && tr.GetComponent<NessieSwim>() == null)
                    tr.gameObject.AddComponent<NessieSwim>();

            // per-theme atmosphere. The FBX carries geometry but not which world it
            // is, so the pipeline leaves the RESOLVED theme name in a sidecar.
            string themePath = Path.Combine(Directory.GetCurrentDirectory(),
                TrackDir + "GEO_Track_" + TrackName + "_theme.txt");
            string[] themeLines = File.Exists(themePath)
                ? File.ReadAllLines(themePath) : System.Array.Empty<string>();
            string theme = themeLines.Length > 0 ? themeLines[0].Trim() : "";

            ApplyThemeFog(themeLines);

            // Embers suit any world with visible fire in it. The pirate island earns them
            // the same way the lava world does: it carries a horizon volcano and 18 lit
            // braziers, so wind-blown sparks are a consequence of the scenery rather than
            // decoration bolted on (Boaz 2026-08-05: "let the wind blow embers").
            if (theme == "volcano_lava" || theme == "pirate_shore")
            {
                // Two components because one ThemeAmbientFx drives one mode: a constant
                // drift of embers near the car, plus eruptions out on the horizon.
                var embers = new GameObject("ThemeAmbientFx_Embers");
                embers.transform.SetParent(instance.transform, false);
                embers.AddComponent<RacingProject.Environment.ThemeAmbientFx>()
                      .Configure(RacingProject.Environment.ThemeAmbientFx.Mode.Embers,
                                 new Color(1f, 0.58f, 0.16f, 0.95f),   // hot orange
                                 new Color(1f, 0.26f, 0.06f, 0.65f));  // cooling red
                                 // NOT the default Embers palette: its pale-blue soul
                                 // wisps belong to HADES and read as wrong-world here.

                var bursts = new GameObject("ThemeAmbientFx_LavaBursts");
                bursts.transform.SetParent(instance.transform, false);
                bursts.AddComponent<RacingProject.Environment.ThemeAmbientFx>()
                      .Configure(RacingProject.Environment.ThemeAmbientFx.Mode.LavaBursts);

                Debug.Log($"[Install] {theme}: ember drift + horizon eruptions added");
            }

            // racing-line waypoints from the pipeline's exact centreline sidecar —
            // resets resume from the nearest point instead of teleporting to limbo
            string wpPath = Path.Combine(Directory.GetCurrentDirectory(),
                TrackDir + "GEO_Track_" + TrackName + "_waypoints.txt");
            int wpCount = 0;
            if (File.Exists(wpPath))
            {
                var pts = new List<Vector3>();
                foreach (var line in File.ReadAllLines(wpPath))
                {
                    var p = line.Split(' ');
                    if (p.Length < 3) continue;
                    if (float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float bx) &&
                        float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float by) &&
                        float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float bz))
                        pts.Add(new Vector3(-bx, bz, -by)); // Blender (x fwd-right, y fwd, z up) -> Unity local
                }
                if (pts.Count >= 2)
                {
                    var wp = instance.GetComponent<TrackPathWaypoints>();
                    if (wp == null) wp = instance.AddComponent<TrackPathWaypoints>();
                    wp.SetFromCenters(pts.ToArray());
                    wpCount = pts.Count;
                }
            }

            var player = GameObject.Find("PlayerCar");
            if (player != null)
            {
                player.transform.SetPositionAndRotation(
                    InstallPos + new Vector3(0f, 2f, -10f), Quaternion.Euler(0f, 180f, 0f));
                // jump skill economy: clean airtime landings charge the battery
                if (player.GetComponent<RacingProject.Vehicle.EnergyBattery>() != null &&
                    player.GetComponent<RacingProject.Vehicle.JumpFlowReward>() == null)
                    player.AddComponent<RacingProject.Vehicle.JumpFlowReward>();

                // generated worlds legally dive far below y=0 (sea beds, bridge chasms)
                // — the stadium's -5m fall limit false-triggers "fell off track" there.
                // -25 keeps beach/valley driving alive while bridge plunges still rescue.
                var reset = player.GetComponent<RacingProject.Vehicle.VehicleResetController>();
                if (reset != null)
                {
                    var rso = new SerializedObject(reset);
                    var prop = rso.FindProperty("_minWorldY");
                    if (prop != null)
                    {
                        prop.floatValue = -25f;
                        rso.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
            else
            {
                Debug.LogWarning("[GEN-TRACK] PlayerCar not found — car not moved to start line.");
            }

            // WINDING IS SACRED (HANDOFF-2026-07-16 lesson #1): Blender/AI FBXs can
            // arrive with down-facing triangles that physics raycasts miss (hover/jump
            // bug). Always doctor the fresh install BEFORE saving so no generated
            // track can ever ship flipped. Runs BEFORE the race flow below — its
            // checkpoint gates raycast the road, and flipped triangles are invisible.
            int windingFixed = RoadWindingDoctor.ScanAndFix(instance);

            // THE OLD-TRACK RACE FLOW, now standard on every generated world (Boaz
            // 2026-07-24): broadcast intro cinematic → F1 start lights → checkpointed
            // laps → results screen. Without checkpoints a generated track had no
            // finish — you could drive forever but never WIN.
            int gates = BuildRaceFlow(instance, player);

            // ONE BUTTON, WHOLE EXPERIENCE (Boaz 2026-07-24: "couldn't find 65"): the
            // afternoon atmosphere (sun/bloom that turns the theme's sun ball into
            // light-through-clouds) now applies automatically — no second menu step.
            AfternoonAtmosphereKit.ApplyAfternoon();

            // Clear stale ghost lap from previous track (same scene name = same ghost file)
            string ghostPath = Path.Combine(Application.persistentDataPath,
                $"ghost_{SceneManager.GetActiveScene().name}.bytes");
            if (File.Exists(ghostPath))
            {
                File.Delete(ghostPath);
                Debug.Log("[GEN-TRACK] Cleared stale ghost lap from previous track.");
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[GEN-TRACK] PASS — lap installed at {InstallPos} with {colliders} collider meshes, " +
                      $"{windingFixed} down-facing triangles winding-fixed, " +
                      $"{wpCount} waypoints, {gates} checkpoint gates + race flow (intro/lights/results), " +
                      $"{sweptOld} other track topolog{(sweptOld == 1 ? "y" : "ies")} swept, " +
                      "car on start line, scene saved. This is now the ONLY track in the scene.");
        }

        /// <summary>Ports the manual-track race experience onto the generated lap:
        /// checkpoint gates from the waypoint centreline (finish + 3 sectors, wired
        /// into the RaceManager's LapTracker), plus the intro cinematic, countdown
        /// lights, minimap and results screen the old builders always added.
        /// Everything is parented under the track instance so a reinstall sweeps it.</summary>
        private static int BuildRaceFlow(GameObject instance, GameObject player)
        {
            var path = instance.GetComponent<TrackPathWaypoints>();
            int gateCount = 0;

            if (path != null && path.Count >= 8)
            {
                var cpRoot = new GameObject("Checkpoints");
                cpRoot.transform.SetParent(instance.transform, false);
                float lap = path.LapLength;
                int trackLayer = LayerMask.NameToLayer("TrackSurface");
                int mask = trackLayer >= 0 ? (1 << trackLayer) : ~0;
                int[] fracs = { 0, 25, 50, 75 };
                var gates = new Checkpoint[fracs.Length];

                for (int i = 0; i < fracs.Length; i++)
                {
                    float target = lap * (fracs[i] / 100f);
                    int idx = 0;
                    while (idx < path.Count - 1 && path.GetDistance(idx) < target) idx++;

                    Vector3 center = path.GetCenter(idx);
                    // seat the gate 1.5m above the REAL road surface (the reset system's
                    // CheckpointGateHeightAboveRoad contract), not the raw centreline
                    if (Physics.Raycast(center + Vector3.up * 12f, Vector3.down,
                            out RaycastHit hit, 60f, mask, QueryTriggerInteraction.Ignore))
                        center = hit.point;
                    Vector3 fwd = path.GetTangent(idx);
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;

                    var gate = new GameObject(i == 0 ? "Checkpoint_0_Finish" : $"Checkpoint_{i}");
                    gate.transform.SetParent(cpRoot.transform, true);
                    gate.transform.SetPositionAndRotation(center + Vector3.up * 1.5f,
                        Quaternion.LookRotation(fwd.normalized, Vector3.up));

                    var box = gate.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    // generated roads are ~45m wide + kerb aprons; tall enough to catch jumps
                    box.size = new Vector3(52f, 10f, 3f);

                    var cp = gate.AddComponent<Checkpoint>();
                    var cpSo = new SerializedObject(cp);
                    cpSo.FindProperty("_index").intValue = i;
                    cpSo.FindProperty("_isFinishLine").boolValue = i == 0;
                    cpSo.ApplyModifiedPropertiesWithoutUndo();
                    gates[i] = cp;
                }
                gateCount = gates.Length;

                // RaceManager + LapTracker: reuse the scene's if it survives, else create.
                var rm = GameObject.Find("RaceManager");
                if (rm == null) rm = new GameObject("RaceManager");
                var tracker = rm.GetComponent<LapTracker>();
                if (tracker == null) tracker = rm.AddComponent<LapTracker>();
                var so = new SerializedObject(tracker);
                var arr = so.FindProperty("_checkpoints");
                arr.arraySize = gates.Length;
                for (int i = 0; i < gates.Length; i++)
                    arr.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
                if (player != null)
                    so.FindProperty("_playerCollider").objectReferenceValue =
                        player.GetComponent<BoxCollider>();
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tracker);
            }
            else
            {
                Debug.LogWarning("[GEN-TRACK] No waypoint centreline — checkpoints skipped, " +
                                 "laps won't count on this install (regenerate with the sidecar).");
            }

            // The cinematic quartet the old builders always added — identical recipe.
            var intro = new GameObject("RaceIntro");
            intro.transform.SetParent(instance.transform, false);
            intro.AddComponent<RacingProject.CameraRig.RaceIntroCinematic>();

            var countdown = new GameObject("RaceCountdown");
            countdown.transform.SetParent(instance.transform, false);
            countdown.AddComponent<RacingProject.UI.RaceCountdownHud>();

            var minimap = new GameObject("TrackMinimap");
            minimap.transform.SetParent(instance.transform, false);
            minimap.AddComponent<RacingProject.UI.TrackMinimapHud>();

            var raceFlow = new GameObject("RaceFlow");
            raceFlow.transform.SetParent(instance.transform, false);
            raceFlow.AddComponent<RaceAnalytics>();
            raceFlow.AddComponent<RacingProject.UI.RaceResultsScreen>();

            return gateCount;
        }

        /// <summary>
        /// THE THIRD LINK — assign the vertex-colour shader to the terrain (2026-08-08).
        ///
        /// The generator bakes a smooth sand→green→cliff blend into the terrain's vertex
        /// colours (lap_theme._bake_terrain_vertex_colors) precisely because per-face
        /// material assignment can NEVER blend — it is quantised to triangle edges, which
        /// is the stepped shoreline and the hard colour joins Boaz kept reporting. But the
        /// FBX still imports with its four per-face materials, so Unity drew the old hard
        /// version and the smooth bake never reached the game. This is the wiring that
        /// finally shows it.
        ///
        /// Chain, all three links now closed:
        ///   1. Blender bakes the "Col" attribute        (lap_theme)
        ///   2. FBX exports it (colors_type=LINEAR)       (create_track_pieces.export_fbx)
        ///   3. THIS assigns RaceQuest/StylizedSurface with _VERTEXCOLOR_ON, which reads it
        ///
        /// SAFE FALLBACK: if the shader is missing or the mesh carries no vertex colours,
        /// it leaves the terrain exactly as it was. The wiring can only improve the frame,
        /// never break it — nobody has to trust it blind.
        /// </summary>
        /// <summary>
        /// Re-import the track FBX so its just-baked vertex colours actually reach Unity.
        /// Turns OFF vertex welding (which can merge coloured verts at material seams) and
        /// forces the import, then logs whether the terrain mesh ended up with colours so a
        /// broken link is loud, not silent.
        /// </summary>
        private static void EnsureFbxVertexColours(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[HEADLESS] no ModelImporter for {fbxPath} — cannot force colours.");
                return;
            }
            if (importer.weldVertices)
            {
                importer.weldVertices = false;   // keep every coloured vertex distinct
                importer.SaveAndReimport();
            }
            else
            {
                AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            }

            // Report what the terrain sub-mesh actually carries now. ASK THE VERTEX-ATTRIBUTE
            // API, not just Mesh.colors (2026-08-09): Unity imports FBX colours into a Color32
            // channel, and `Mesh.colors` can read back empty while the channel is genuinely
            // present -- which would make "0 vertex colours" a LIE and block a feature that
            // already works. HasVertexAttribute is the ground truth; print all three so the
            // next reader can tell a real miss from a read-back quirk.
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is Mesh m && m.name.StartsWith("Terrain"))
                {
                    bool chan = m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color);
                    Debug.Log($"[HEADLESS] FBX reimported: terrain mesh '{m.name}' verts={m.vertexCount:N0} " +
                              $"colourChannel={chan} colors={m.colors.Length:N0} colors32={m.colors32.Length:N0}");
                    return;
                }
            }
            Debug.Log("[HEADLESS] FBX reimported (no mesh named Terrain found to report).");
        }

        /// <summary>
        /// Turn the terrain's per-face colour mosaic into a SMOOTH vertex-colour field, inside
        /// Unity, with no dependency on the FBX colour channel.
        ///
        /// WHY THIS EXISTS. The stepped shoreline and hard colour joins Boaz keeps reporting
        /// ("everything is still very square") are not a resolution problem -- they are what
        /// per-face material assignment always looks like, because a face gets exactly one
        /// material and the boundary can only ever follow triangle edges. The generator already
        /// bakes a smooth blend into Blender vertex colours, and the FBX provably carries it,
        /// but Unity's importer drops it. So we reconstruct the blend from what DID survive.
        ///
        /// THE TRICK: we do not need the palette or the height/slope thresholds. The mosaic
        /// already encodes the right colour per face -- it is just quantised. So:
        ///   1. give every vertex the average colour of the faces touching it, then
        ///   2. relax that colour field over the vertex graph a few times (Laplacian smoothing).
        /// Step 1 alone already kills the hard edges; step 2 widens the blend to metres. No
        /// world-specific constants, so this works for every theme automatically and cannot
        /// drift out of sync with the Blender palettes.
        ///
        /// The result is written to a NEW mesh asset -- never to the imported FBX mesh, which
        /// Unity would overwrite on the next reimport.
        /// </summary>
        private static Mesh BakeSmoothGroundColours(MeshFilter mf, MeshRenderer mr)
        {
            var src = mf.sharedMesh;
            var mats = mr.sharedMaterials;
            if (src == null || mats == null || mats.Length == 0) return null;
            if (src.subMeshCount < 2)
            {
                // one material = nothing to blend between; the mosaic isn't the problem here
                Debug.Log("[Install] terrain has a single material — no mosaic to smooth.");
                return null;
            }

            var verts = src.vertices;
            int n = verts.Length;
            var accum = new Vector4[n];
            var weight = new float[n];

            // ── 1. per-vertex average of the touching faces' material colours ──
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var m = s < mats.Length ? mats[s] : null;
                Color c = (m != null && m.HasProperty("_BaseColor")) ? m.GetColor("_BaseColor")
                        : (m != null && m.HasProperty("_Color")) ? m.GetColor("_Color")
                        : Color.grey;
                var tris = src.GetTriangles(s);
                for (int i = 0; i < tris.Length; i++)
                {
                    int v = tris[i];
                    accum[v] += new Vector4(c.r, c.g, c.b, 1f);
                    weight[v] += 1f;
                }
            }

            var col = new Color[n];
            for (int i = 0; i < n; i++)
            {
                if (weight[i] > 0f)
                    col[i] = new Color(accum[i].x / weight[i], accum[i].y / weight[i],
                                       accum[i].z / weight[i], 1f);
                else
                    col[i] = Color.grey;      // orphan vertex — never rendered, keep it sane
            }

            // ── 2. relax over the edge graph so the blend spans metres, not one triangle ──
            // Vertices are welded by POSITION, not index: the FBX splits the mesh at every
            // material seam, so index-adjacency alone would refuse to blend across exactly the
            // boundaries we are trying to soften -- the one place it matters.
            var byPos = new Dictionary<Vector3, List<int>>(n);
            for (int i = 0; i < n; i++)
            {
                var key = new Vector3(Mathf.Round(verts[i].x * 20f) / 20f,
                                      Mathf.Round(verts[i].y * 20f) / 20f,
                                      Mathf.Round(verts[i].z * 20f) / 20f);
                if (!byPos.TryGetValue(key, out var list)) byPos[key] = list = new List<int>(2);
                list.Add(i);
            }
            // merge colours across coincident vertices first
            foreach (var group in byPos.Values)
            {
                if (group.Count < 2) continue;
                Color sum = Color.black;
                foreach (int i in group) sum += col[i];
                Color avg = sum / group.Count;
                foreach (int i in group) col[i] = avg;
            }

            var nbr = BuildNeighbours(src, verts, byPos, n);
            const int Iterations = 4;         // ≈ a few metres of blend at this terrain density
            var next = new Color[n];
            for (int it = 0; it < Iterations; it++)
            {
                for (int i = 0; i < n; i++)
                {
                    var list = nbr[i];
                    if (list == null || list.Count == 0) { next[i] = col[i]; continue; }
                    Color sum = col[i];
                    for (int k = 0; k < list.Count; k++) sum += col[list[k]];
                    next[i] = sum / (list.Count + 1);
                }
                var swap = col; col = next; next = swap;
            }

            // ── MACRO VARIATION: multi-scale value noise over the smoothed field ──────────
            // The showcase-lighting A/B (2026-08-09) proved the flatness is not a lighting
            // problem: a large smooth single-colour mass returns a smooth gradient under ANY
            // sun. What a surface needs for light to have something to do is VALUE VARIATION,
            // and with textures banned by the style law the only place to put it is the
            // vertex-colour field itself. Two octaves, both multiplying VALUE only (hue and
            // saturation untouched, so the locked palette survives):
            //   · ~45 m wavelength at ±6% — reads as terrain-scale patchiness: damp hollows,
            //     sun-bleached rises. This is the one that kills the "vinyl sheet" look.
            //   · ~9 m wavelength at ±3.5% — fine grain that keeps the near field alive.
            // Deterministic (hash of vertex position), zero draw calls, zero texture memory.
            for (int i = 0; i < n; i++)
            {
                float nx = verts[i].x, nz = verts[i].z;
                float macro = ValueNoise(nx * 0.022f, nz * 0.022f);        // ~45 m
                float fine = ValueNoise(nx * 0.11f + 57.3f, nz * 0.11f);   // ~9 m
                float v = 1f + (macro - 0.5f) * 0.12f + (fine - 0.5f) * 0.07f;
                col[i] = new Color(Mathf.Clamp01(col[i].r * v),
                                   Mathf.Clamp01(col[i].g * v),
                                   Mathf.Clamp01(col[i].b * v), 1f);
            }

            // ── write to a fresh asset; never touch the imported FBX mesh ──
            var baked = Object.Instantiate(src);
            // Name the asset after the SOURCE MESH, not a constant. The pass now runs over
            // every generated mesh, and a fixed filename meant each one overwrote the last --
            // so only whichever ran final would have kept its colours.
            baked.name = mf.gameObject.name + "_SmoothColour";
            baked.colors = col;
            const string dir = "Assets/_Project/Art/TrackPieces/Generated";
            if (!AssetDatabase.IsValidFolder(dir))
                AssetDatabase.CreateFolder("Assets/_Project/Art/TrackPieces", "Generated");
            string path = dir + "/" + baked.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(baked, path);
            mf.sharedMesh = baked;

            Debug.Log($"[Install] terrain: smooth ground BAKED IN UNITY — {n:N0} verts, " +
                      $"{src.subMeshCount} material zones blended over {Iterations} relax passes.");
            return baked;
        }

        /// <summary>Deterministic 2D value noise in [0,1]: hashed lattice corners, smoothstep
        /// interpolation. No texture, no allocation — safe to call per vertex at import.</summary>
        private static float ValueNoise(float x, float y)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float H(int xi, int yi)
            {
                unchecked
                {
                    uint h = (uint)(xi * 374761393 + yi * 668265263);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
                }
            }
            float a = H(x0, y0), b = H(x0 + 1, y0), c = H(x0, y0 + 1), d = H(x0 + 1, y0 + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Adjacency over the welded vertex graph: triangle edges, then extended through
        /// coincident-position groups so colour can cross a material seam.</summary>
        private static List<int>[] BuildNeighbours(Mesh src, Vector3[] verts,
                                                   Dictionary<Vector3, List<int>> byPos, int n)
        {
            var nbr = new List<int>[n];
            void Link(int a, int b)
            {
                (nbr[a] ??= new List<int>(6)).Add(b);
                (nbr[b] ??= new List<int>(6)).Add(a);
            }
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    Link(tris[i], tris[i + 1]);
                    Link(tris[i + 1], tris[i + 2]);
                    Link(tris[i + 2], tris[i]);
                }
            }
            foreach (var group in byPos.Values)
            {
                if (group.Count < 2) continue;
                for (int a = 0; a < group.Count; a++)
                    for (int b = a + 1; b < group.Count; b++)
                        Link(group[a], group[b]);
            }
            return nbr;
        }

        /// <summary>
        /// Enforce the no-squares rule across the whole generated track. See the call site for
        /// why this is an installer-side guarantee rather than a generator-side convention.
        /// </summary>
        private static readonly System.Collections.Generic.HashSet<string> KeepCrisp =
            new System.Collections.Generic.HashSet<string>
            {
                // hard edges here carry INFORMATION, not style
                "Road", "Kerbs", "EdgeLines", "Terrain",  // Terrain has its own dedicated path
                // Water joined the list 2026-08-10 (Boaz: "the water has only one colour").
                // Its four authored depth bands ARE its entire read — shallow turquoise to
                // deep drop-off. The relax pass averaged them into one flat teal, which is
                // strictly worse than the quantised bands: for water the banding is the look.
                "Water",
            };

        /// <summary>
        /// Distance fog from the generator's own atmosphere (sidecar lines after the theme
        /// name). THE GAME HAD NONE: the Blender look-sheets render per-theme fog, the scene
        /// never set RenderSettings.fog, and that omission is most of why the device build
        /// reads flatter than the renders — far hills arrive at the eye fully saturated
        /// instead of dissolving toward the sky. Fog on mobile tile GPUs is close to free
        /// (a per-fragment lerp), which makes it the cheapest depth we can buy.
        ///
        /// The fog colour IS the theme's horizon colour: fading distant geometry toward the
        /// same value the sky meets the ground at is what makes ridges dissolve INTO the sky
        /// rather than grey out in front of it.
        /// </summary>
        private static void ApplyThemeFog(string[] sidecarLines)
        {
            Color fogColor = new Color(0.83f, 0.72f, 0.62f);   // neutral warm haze fallback
            float density = 0.0016f;
            foreach (var line in sidecarLines)
            {
                if (line.StartsWith("fog_color_linear="))
                {
                    var p = line.Substring("fog_color_linear=".Length)
                                .Split(' ');
                    if (p.Length >= 3 &&
                        float.TryParse(p[0], out var r) &&
                        float.TryParse(p[1], out var g) &&
                        float.TryParse(p[2], out var b))
                        // generator writes LINEAR floats; RenderSettings expects sRGB
                        fogColor = new Color(r, g, b).gamma;
                }
                else if (line.StartsWith("fog_density=") &&
                         float.TryParse(line.Substring("fog_density=".Length), out var d))
                    density = d;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;   // matches the generator's 1/m falloff
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = density;
            Debug.Log($"[Install] theme fog: density {density:F5}/m, colour " +
                      $"#{ColorUtility.ToHtmlStringRGB(fogColor)} (the horizon colour).");
        }

        private static void SmoothEveryGeneratedMesh(GameObject instance)
        {
            int done = 0, skipped = 0;
            foreach (var mf in instance.GetComponentsInChildren<MeshFilter>())
            {
                var go = mf.gameObject;
                if (KeepCrisp.Contains(go.name)) { skipped++; continue; }
                var mr = go.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null) continue;
                if (mf.sharedMesh.subMeshCount < 2) { skipped++; continue; }  // nothing to blend

                // Reuse the terrain path wholesale: it bakes the smooth colour field AND
                // swaps in the vertex-colour material. Baking alone would be invisible --
                // vertex colours do nothing unless the shader reads them.
                int before = mr.sharedMaterials.Length;
                ApplyVertexColourGround(go);
                if (mr.sharedMaterials.Length != before || mf.sharedMesh.name.EndsWith("_SmoothColour"))
                    done++;

                // THE BACKDROP IS FOG-EXEMPT (Boaz 2026-08-10: "there are no depth layers").
                // The horizon rings sit 1.5-2 km out, where fog transmittance is ~7% -- the
                // runtime fog erased them completely. But their aerial perspective is BAKED
                // (each ring pre-tinted toward the horizon colour), so they don't need the
                // runtime fog to read as distant; they need to survive it. A sliver of live
                // fog (15%) keeps them breathing with the scene without dissolving them.
                if (go.name == "Horizon" && mr.sharedMaterial != null &&
                    mr.sharedMaterial.HasProperty("_FogStrength"))
                    mr.sharedMaterial.SetFloat("_FogStrength", 0.15f);
            }
            Debug.Log($"[Install] no-squares pass: {done} mesh(es) smoothed, {skipped} left crisp " +
                      $"(road markings, kerbs, and the terrain's own path).");
        }

        private static void ApplyVertexColourGround(GameObject go)
        {
            var mf = go.GetComponent<MeshFilter>();
            var mr = go.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return;

            // No colours imported -> the export or import link is broken; leave the per-face
            // materials alone so the ground still renders as before. Gate on the ATTRIBUTE
            // channel first (see EnsureFbxVertexColours): Mesh.colors can read back empty on a
            // Color32 channel, and gating on it alone silently skipped a working feature.
            var gm = mf.sharedMesh;
            bool hasColourChannel = gm.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)
                                    || (gm.colors != null && gm.colors.Length > 0)
                                    || (gm.colors32 != null && gm.colors32.Length > 0);
            if (!hasColourChannel)
            {
                // BAKE THEM HERE INSTEAD OF GIVING UP (2026-08-09). The Blender bake and the
                // FBX are both proven good -- the file carries LayerElementColor on Terrain,
                // ByPolygonVertex/IndexToDirect, the standard encoding -- and Unity's importer
                // still lands 0. Rather than keep fighting a black box, derive the colours in
                // Unity from what is already on the mesh. See BakeSmoothGroundColours.
                gm = BakeSmoothGroundColours(mf, mr);
                if (gm == null)
                {
                    Debug.LogWarning("[Install] terrain has no vertex colours and the in-Unity " +
                                     "bake could not run — per-face materials kept.");
                    return;
                }
            }

            var shader = Shader.Find("RaceQuest/StylizedSurface");
            if (shader == null)
            {
                Debug.LogWarning("[Install] RaceQuest/StylizedSurface not found — smooth " +
                                 "ground skipped. Check the shader compiled.");
                return;
            }

            var mat = new Material(shader) { name = "MAT_TerrainVertexColour" };
            mat.SetColor("_BaseColor", Color.white);          // vertex colour IS the colour
            if (mat.HasProperty("_UseVertexColor")) mat.SetFloat("_UseVertexColor", 1f);
            mat.EnableKeyword("_VERTEXCOLOR_ON");
            // gentle, grounded numbers for terrain: a little vertical gradient for depth,
            // contact darkening in the hollows, no shine.
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
            if (mat.HasProperty("_GradStrength")) mat.SetFloat("_GradStrength", 0.25f);
            if (mat.HasProperty("_CavityStrength")) mat.SetFloat("_CavityStrength", 0.28f);

            // ONE material replaces the per-face ones. Fill the array to subMeshCount rather
            // than assigning a single entry: a renderer with fewer materials than submeshes has
            // undefined-to-surprising behaviour (trailing submeshes fall back to the last
            // material or drop out entirely), which would silently delete parts of the ground.
            // Same material instance in every slot, so it still batches as one.
            int slots = Mathf.Max(1, gm.subMeshCount);
            var fill = new Material[slots];
            for (int i = 0; i < slots; i++) fill[i] = mat;
            mr.sharedMaterials = fill;
            Debug.Log($"[Install] terrain: smooth vertex-colour ground applied " +
                      $"({Mathf.Max(gm.colors.Length, gm.colors32.Length):N0} coloured verts, " +
                      $"4 materials -> 1).");
        }
    }
}
