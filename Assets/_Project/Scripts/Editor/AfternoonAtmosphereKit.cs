using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// AFTERNOON ATMOSPHERE (Boaz, Build 010): run AFTER any track build to lay the
    /// mood on top of the theme —
    ///  • 16:00 sun: warm, ~34° elevation, long readable shadows
    ///  • colorful sky: teal dome falling to a peach horizon, shine boosted
    ///  • partly cloudy: the sky's clouds grow into BIG heavy cumulus
    ///  • broadcast heli stays, its lights killed (no light circles on the ground)
    ///  • black&amp;white chevron boards on the outside of every sharp turn
    /// Cosmetic only — never touches physics, colliders or the racing line.
    /// </summary>
    public static class AfternoonAtmosphereKit
    {
        private struct Preset
        {
            public string Name;
            public Vector3 SunEuler; public Color SunColor; public float SunIntensity, ShadowStrength;
            public Color SkyTint, GroundTint, AmbSky, AmbEq, AmbGround; public float Atmosphere;
            public Color Fog; public float FogStart, FogEnd;
            public float BloomIntensity;
            public bool LampsOn;
        }

        private static Preset Afternoon() => new Preset
        {
            // THE canonical Sunset Circuit look (ART_DIRECTION §1.1/§1.3): peach sky
            // over a teal horizon, warm ~4500K key sun at 35°, cool teal fill,
            // indigo shadows, fog tinting toward Sunset Peach (§2.4).
            Name = "SUNSET CIRCUIT",
            SunEuler = new Vector3(35f, -142f, 0f), SunColor = new Color(1f, 0.86f, 0.7f),
            SunIntensity = 1.25f, ShadowStrength = 0.7f,
            SkyTint = new Color(1f, 0.722f, 0.42f),      // Sunset Peach dome #FFB86B
            GroundTint = new Color(0.18f, 0.77f, 0.71f), // Horizon Teal band #2EC4B6
            AmbSky = new Color(0.55f, 0.78f, 0.76f),     // cool teal fill
            AmbEq = new Color(1f, 0.8f, 0.58f),          // warm equator
            AmbGround = new Color(0.275f, 0.259f, 0.353f), // indigo bounce #46425A
            Atmosphere = 0.75f,
            Fog = new Color(1f, 0.722f, 0.42f), FogStart = 420f, FogEnd = 3400f,
            BloomIntensity = 1.05f, LampsOn = false
        };

        private static Preset Morning() => new Preset
        {
            Name = "MORNING",
            SunEuler = new Vector3(22f, 55f, 0f), SunColor = new Color(1f, 0.97f, 0.88f),
            SunIntensity = 1.15f, ShadowStrength = 0.6f,
            SkyTint = new Color(0.55f, 0.75f, 0.92f), GroundTint = new Color(0.95f, 0.92f, 0.8f),
            AmbSky = new Color(0.72f, 0.82f, 0.94f), AmbEq = new Color(0.9f, 0.9f, 0.82f),
            AmbGround = new Color(0.52f, 0.52f, 0.46f), Atmosphere = 0.65f,
            Fog = new Color(0.88f, 0.92f, 0.94f), FogStart = 280f, FogEnd = 2600f,
            BloomIntensity = 0.85f, LampsOn = false
        };

        private static Preset Evening() => new Preset
        {
            Name = "EVENING GOLDEN",
            SunEuler = new Vector3(12f, -150f, 0f), SunColor = new Color(1f, 0.68f, 0.42f),
            SunIntensity = 1.15f, ShadowStrength = 0.85f,
            SkyTint = new Color(0.45f, 0.4f, 0.65f), GroundTint = new Color(1f, 0.6f, 0.35f),
            AmbSky = new Color(0.6f, 0.5f, 0.7f), AmbEq = new Color(0.95f, 0.6f, 0.4f),
            AmbGround = new Color(0.4f, 0.3f, 0.28f), Atmosphere = 0.9f,
            Fog = new Color(0.92f, 0.66f, 0.5f), FogStart = 300f, FogEnd = 2800f,
            BloomIntensity = 1.25f, LampsOn = true
        };

        private static Preset Night() => new Preset
        {
            Name = "NIGHT",
            SunEuler = new Vector3(40f, 30f, 0f), SunColor = new Color(0.55f, 0.65f, 0.95f),
            SunIntensity = 0.35f, ShadowStrength = 0.5f, // moonlight
            SkyTint = new Color(0.06f, 0.09f, 0.2f), GroundTint = new Color(0.16f, 0.14f, 0.28f),
            AmbSky = new Color(0.16f, 0.2f, 0.36f), AmbEq = new Color(0.2f, 0.2f, 0.3f),
            AmbGround = new Color(0.08f, 0.08f, 0.14f), Atmosphere = 0.35f,
            Fog = new Color(0.08f, 0.1f, 0.2f), FogStart = 200f, FogEnd = 2200f,
            BloomIntensity = 1.6f, LampsOn = true // the lamps carry the night
        };

        private static Preset NeonFuture() => new Preset
        {
            // Boaz's reference image: deep blue-purple dusk, dense mood, glow everywhere
            Name = "NEON FUTURE",
            SunEuler = new Vector3(28f, -60f, 0f), SunColor = new Color(0.5f, 0.45f, 0.85f),
            SunIntensity = 0.55f, ShadowStrength = 0.6f,
            SkyTint = new Color(0.10f, 0.10f, 0.26f), GroundTint = new Color(0.4f, 0.16f, 0.42f),
            AmbSky = new Color(0.24f, 0.22f, 0.45f), AmbEq = new Color(0.35f, 0.2f, 0.4f),
            AmbGround = new Color(0.1f, 0.08f, 0.18f), Atmosphere = 0.5f,
            Fog = new Color(0.16f, 0.13f, 0.3f), FogStart = 140f, FogEnd = 1800f, // dense mood
            BloomIntensity = 2.0f, LampsOn = true // neon carries the world
        };

        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/70 · Atmosphere — Neon Future", priority = 180)]
        public static void ApplyNeonFuture() => Apply(NeonFuture());

        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/65 · Atmosphere — Afternoon (16:00)", priority = 175)]
        public static void ApplyAfternoon() => Apply(Afternoon());
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/66 · Atmosphere — Morning", priority = 176)]
        public static void ApplyMorning() => Apply(Morning());
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/67 · Atmosphere — Evening (Golden)", priority = 177)]
        public static void ApplyEvening() => Apply(Evening());
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/68 · Atmosphere — Night", priority = 178)]
        public static void ApplyNight() => Apply(Night());

        private static void Apply(Preset p)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[ATMO] Exit Play Mode first.");
                return;
            }

            // ---- SUN ----
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(p.SunEuler);
                    l.color = p.SunColor;
                    l.intensity = p.SunIntensity;
                    l.shadowStrength = p.ShadowStrength;
                    l.shadows = LightShadows.Soft;
                }

            // ---- COLORFUL SKY + SHINE ----
            var sky = Object.FindAnyObjectByType<RacingProject.Environment.CartoonSkyEnvironment>();
            if (sky != null)
            {
                sky.SetPalette(
                    skyTint: p.SkyTint,
                    groundTint: p.GroundTint,
                    atmosphere: p.Atmosphere,
                    ambientSky: p.AmbSky,
                    ambientEquator: p.AmbEq,
                    ambientGround: p.AmbGround);
                EditorUtility.SetDirty(sky);

                // ---- BIG HEAVY CLOUDS: grow every cloud billboard, lower them a bit ----
                int grown = 0;
                foreach (var t in sky.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Cloud"))
                    {
                        t.localScale = t.localScale * 1.9f;
                        t.localPosition += Vector3.down * (t.localPosition.y * 0.12f);
                        grown++;
                    }
                Debug.Log($"[ATMO] {grown} clouds grown into heavy cumulus.");
            }

            // ---- GLOW BOOST: crank the shared mood-volume bloom so emissives
            // (start lights, energy wheel pulse, brake lights) actually SHINE ----
            var moodProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(
                "Assets/_Project/Art/SceneMoodProfile.asset");
            if (moodProfile != null)
            {
                moodProfile.components.RemoveAll(c => c == null);
                if (!moodProfile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom))
                    bloom = moodProfile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
                bloom.threshold.Override(0.92f);
                bloom.intensity.Override(p.BloomIntensity);
                bloom.scatter.Override(0.65f);
                if (!moodProfile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments colAdj))
                    colAdj = moodProfile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
                colAdj.saturation.Override(22f);
                colAdj.postExposure.Override(0.12f);
                colAdj.colorFilter.Override(new Color(1f, 0.95f, 0.88f));
                EditorUtility.SetDirty(moodProfile);
                AssetDatabase.SaveAssets();
                Debug.Log("[ATMO] bloom boosted — emissives glow now.");
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = p.FogStart;
            RenderSettings.fogEndDistance = p.FogEnd;
            RenderSettings.fogColor = p.Fog;

            // ---- HELI: keep the chopper, kill its ground lights ----
            var heli = Object.FindAnyObjectByType<RacingProject.Environment.BroadcastHelicopter>();
            if (heli != null)
            {
                int off = 0;
                foreach (var hl in heli.GetComponentsInChildren<Light>(true))
                {
                    hl.enabled = false;
                    off++;
                }
                Debug.Log($"[ATMO] heli present, {off} light(s) switched off.");
            }
            else
                Debug.Log("[ATMO] no BroadcastHelicopter in this scene (track-specific prop).");

            // ---- CHEVRON TURN SIGNS ----
            int signs = BuildTurnSigns();

            // ---- BLENDER SCENE PACK: real modeled trees + rocks from the pipeline ----
            int props = ScatterBlenderScenery();
            props += PlaceRoadLamps(p.LampsOn);
            props += PlaceBackgroundWorld();

            // ---- FINAL SWEEP, always LAST: anything that reached the road since the
            // build (horizon mountains, city blocks, late scatter) gets removed. The
            // gray-blocks-on-the-road bug was scenery added AFTER the build's sweep.
            var trackRoot = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (trackRoot != null)
            {
                int swept = RoadIntrusionSweep.Sweep(trackRoot.transform);
                if (swept > 0) Debug.Log($"[ATMO] final sweep removed {swept} road intruder(s).");
            }

            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[ATMO] {p.Name} applied — {signs} sign(s), {props} prop(s), " +
                      $"lamps {(p.LampsOn ? "ON" : "off")}. Saved.");
        }

        /// <summary>Black&amp;white chevron boards on the OUTSIDE of sharp turns, facing
        /// the incoming driver — the familiar rally warning language.</summary>
        private static int BuildTurnSigns()
        {
            var path = Object.FindFirstObjectByType<TrackPathWaypoints>();
            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (path == null || path.Count < 12 || root == null) return 0;

            // clear previous run
            var old = new List<GameObject>();
            foreach (Transform c in root.transform)
                if (c.name.StartsWith("Scenery_TurnSign")) old.Add(c.gameObject);
            foreach (var g in old) Object.DestroyImmediate(g);

            var texL = MakeChevronTexture(true);
            var texR = MakeChevronTexture(false);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            int placed = 0;
            float sinceLast = 999f;

            for (int i = 0; i < path.Count && placed < 14; i++)
            {
                sinceLast += Vector3.Distance(path.GetCenter(i),
                    path.GetCenter((i - 1 + path.Count) % path.Count));

                // turn sharpness: heading change over a 4-sample window
                Vector3 t0 = path.GetTangent((i - 2 + path.Count) % path.Count);
                Vector3 t1 = path.GetTangent((i + 2) % path.Count);
                float ang = Vector3.SignedAngle(
                    new Vector3(t0.x, 0f, t0.z), new Vector3(t1.x, 0f, t1.z), Vector3.up);
                if (Mathf.Abs(ang) < 26f || sinceLast < 90f) continue;

                bool rightTurn = ang > 0f;
                Vector3 center = path.GetCenter(i);
                Vector3 tangent = new Vector3(t0.x, 0f, t0.z).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, tangent);
                // outside of the turn: LEFT side for a right-hander, RIGHT for a left
                Vector3 outside = rightTurn ? -right : right;
                Vector3 pos = center + outside * 17f;
                if (Physics.Raycast(pos + Vector3.up * 60f, Vector3.down, out var hit, 200f,
                        ~0, QueryTriggerInteraction.Ignore))
                    pos.y = hit.point.y;
                else
                    pos.y = center.y;

                var sign = new GameObject($"Scenery_TurnSign_{placed}");
                sign.transform.SetParent(root.transform, false);
                sign.transform.position = pos;
                sign.transform.rotation = Quaternion.LookRotation(-tangent, Vector3.up);

                // two short posts + wide board — the classic rally chevron rack
                var postMat = new Material(lit) { color = new Color(0.25f, 0.25f, 0.27f) };
                for (int px = -1; px <= 1; px += 2)
                {
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(post.GetComponent<Collider>());
                    post.transform.SetParent(sign.transform, false);
                    post.transform.localPosition = new Vector3(px * 1.5f, 0.75f, 0f);
                    post.transform.localScale = new Vector3(0.12f, 0.75f, 0.12f);
                    post.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                }
                var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(board.GetComponent<Collider>());
                board.transform.SetParent(sign.transform, false);
                board.transform.localPosition = new Vector3(0f, 2.05f, 0f);
                board.transform.localScale = new Vector3(4.2f, 1.35f, 0.1f);
                var bm = new Material(lit) { mainTexture = rightTurn ? texR : texL };
                bm.SetTexture("_BaseMap", rightTurn ? texR : texL);
                bm.SetFloat("_Smoothness", 0.1f);
                board.GetComponent<MeshRenderer>().sharedMaterial = bm;

                sinceLast = 0f;
                placed++;
            }
            return placed;
        }

        /// <summary>Scatter the Blender-made tree/rock pack around the track: real
        /// modeled meshes replacing primitive-sphere vegetation. Deterministic, ≥30m
        /// from the racing line, ground-snapped, budgeted for phone.</summary>
        private static int ScatterBlenderScenery()
        {
            var path = Object.FindFirstObjectByType<TrackPathWaypoints>();
            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (path == null || root == null) return 0;

            string dir = "Assets/_Project/Art/Models/";
            var trees = new List<GameObject>();
            foreach (var n in new[] { "RQ_TreeRound", "RQ_TreeTall", "RQ_TreeWide", "RQ_Bush" })
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(dir + n + ".fbx");
                if (p != null) trees.Add(p);
            }
            var rocks = new List<GameObject>();
            foreach (var n in new[] { "RQ_RockSmall", "RQ_RockMid", "RQ_RockBig" })
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(dir + n + ".fbx");
                if (p != null) rocks.Add(p);
            }
            if (trees.Count == 0 && rocks.Count == 0)
            {
                Debug.LogWarning("[ATMO] Blender pack not imported yet — rerun 65 after Unity finishes importing.");
                return 0;
            }

            // clear previous scatter
            var old = new List<GameObject>();
            foreach (Transform c in root.transform)
                if (c.name.StartsWith("Scenery_RqProp")) old.Add(c.gameObject);
            foreach (var g in old) Object.DestroyImmediate(g);

            // track bounds + flattened line for clearance checks
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            var flat = new Vector3[path.Count];
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 p = path.GetCenter(i);
                flat[i] = new Vector3(p.x, 0f, p.z);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            const float Margin = 200f, Clearance = 30f;
            minX -= Margin; maxX += Margin; minZ -= Margin; maxZ += Margin;

            int placed = 0;
            for (int i = 0; i < 900 && placed < 120; i++)
            {
                float x = Mathf.Lerp(minX, maxX, (Hash(i, 3) % 1000) / 999f);
                float z = Mathf.Lerp(minZ, maxZ, (Hash(i, 4) % 1000) / 999f);
                var cand = new Vector3(x, 0f, z);
                bool tooClose = false;
                for (int k = 0; k < flat.Length; k++)
                    if ((flat[k] - cand).sqrMagnitude < Clearance * Clearance) { tooClose = true; break; }
                if (tooClose) continue;

                if (!Physics.Raycast(new Vector3(x, 400f, z), Vector3.down, out var hit, 1200f,
                        ~0, QueryTriggerInteraction.Ignore)) continue;

                bool rock = (Hash(i, 5) % 10) > 6 && rocks.Count > 0; // ~30% rocks
                var pool = rock ? rocks : trees;
                if (pool.Count == 0) continue;
                var prefab = pool[Hash(i, 6) % pool.Count];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                go.name = $"Scenery_RqProp_{placed}";
                go.transform.position = hit.point;
                go.transform.rotation = Quaternion.Euler(0f, Hash(i, 7) % 360, 0f);
                go.transform.localScale = Vector3.one * (1.6f + (Hash(i, 8) % 14) * 0.09f);
                if (!rock) // MOVEMENT LAYER: vegetation breathes in the global wind
                    go.AddComponent<RacingProject.Environment.WindSway>();
                ApplyToyFinish(go);
                placed++;
            }

            placed += PlaceSkyClouds(root.transform);
            placed += PlaceStartArch(root.transform);
            return placed;
        }

        /// <summary>Puffy 3D cumulus ring — replaces the flat billboard sky. Clouds
        /// drift slowly downwind and wrap, so the sky is never static.</summary>
        private static int PlaceSkyClouds(Transform root)
        {
            string dir = "Assets/_Project/Art/Models/";
            var clouds = new List<GameObject>();
            foreach (var n in new[] { "RQ_CloudA", "RQ_CloudB" })
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(dir + n + ".fbx");
                if (p != null) clouds.Add(p);
            }
            if (clouds.Count == 0) return 0;

            int made = 0;
            for (int i = 0; i < 14; i++)
            {
                float ang = i / 14f * Mathf.PI * 2f + (Hash(i, 41) % 100) * 0.004f;
                float rad = 380f + Hash(i, 42) % 420;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(clouds[i % clouds.Count], root);
                go.name = $"Scenery_RqCloud_{i}";
                go.transform.position = new Vector3(Mathf.Cos(ang) * rad,
                    95f + Hash(i, 43) % 70, Mathf.Sin(ang) * rad);
                go.transform.rotation = Quaternion.Euler(0f, Hash(i, 44) % 360, 0f);
                go.transform.localScale = Vector3.one * (14f + Hash(i, 45) % 12);
                var drift = go.AddComponent<RacingProject.Environment.WindSway>();
                drift.Motion = RacingProject.Environment.WindSway.Mode.Drift;
                drift.DriftSpeed = 2.5f + (Hash(i, 46) % 10) * 0.35f;
                drift.LoopRadius = 950f;
                ApplyToyFinish(go, 0.35f); // clouds: soft sheen, not shiny plastic
                made++;
            }
            return made;
        }

        /// <summary>The Blender RACEQUEST start arch takes over the start line; the
        /// old primitive gantry keeps its logic but stops rendering.</summary>
        private static int PlaceStartArch(Transform root)
        {
            var arch = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Art/Models/RQ_StartArch.fbx");
            var gantry = GameObject.Find("StartGantry");
            if (arch == null || gantry == null) return 0;

            var old = GameObject.Find("Scenery_RqStartArch");
            if (old != null) Object.DestroyImmediate(old);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(arch, root);
            go.name = "Scenery_RqStartArch";
            go.transform.SetPositionAndRotation(gantry.transform.position, gantry.transform.rotation);
            go.transform.localScale = Vector3.one * 2.2f; // spans the 28m road
            ApplyToyFinish(go);
            foreach (var r in gantry.GetComponentsInChildren<MeshRenderer>())
                r.enabled = false; // logic (lights rig etc.) stays alive, visuals retire
            return 1;
        }

        /// <summary>LIVING LANDSCAPE (Boaz): huge mountains ringing the valley + a very
        /// tall viaduct arc in the distance with a toy TRAIN forever circling it.</summary>
        private static int PlaceBackgroundWorld()
        {
            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root == null) return 0;
            string dir = "Assets/_Project/Art/Models/";

            var old = new List<GameObject>();
            foreach (Transform c in root.transform)
                if (c.name.StartsWith("Scenery_RqBg")) old.Add(c.gameObject);
            foreach (var g in old) Object.DestroyImmediate(g);

            int made = 0;
            // mountains — 7 giants at 550-850m, mixed variants and scales
            var mA = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "RQ_MountainA.fbx");
            var mB = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "RQ_MountainB.fbx");
            if (mA != null && mB != null)
                for (int i = 0; i < 7; i++)
                {
                    float ang = i / 7f * Mathf.PI * 2f + (Hash(i, 51) % 100) * 0.006f;
                    float rad = 560f + Hash(i, 52) % 290;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(i % 2 == 0 ? mA : mB, root.transform);
                    go.name = $"Scenery_RqBgMountain_{i}";
                    go.transform.position = new Vector3(Mathf.Cos(ang) * rad, -6f, Mathf.Sin(ang) * rad);
                    go.transform.rotation = Quaternion.Euler(0f, Hash(i, 53) % 360, 0f);
                    go.transform.localScale = Vector3.one * (1f + (Hash(i, 54) % 7) * 0.09f);
                    made++;
                }

            // viaduct arc — VERY tall (×3 = 66m legs), 11 spans across the far side
            var span = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "RQ_ViaductSpan.fbx");
            const float ViaductRadius = 640f, ViaductScale = 3f;
            if (span != null)
                for (int i = 0; i < 11; i++)
                {
                    float ang = Mathf.Deg2Rad * (100f + i * 8.2f);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(span, root.transform);
                    go.name = $"Scenery_RqBgViaduct_{i}";
                    go.transform.position = new Vector3(Mathf.Cos(ang) * ViaductRadius, 0f,
                        Mathf.Sin(ang) * ViaductRadius);
                    // deck tangent to the circle
                    go.transform.rotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                    go.transform.localScale = Vector3.one * ViaductScale;
                    ApplyToyFinish(go);
                    made++;
                }

            // the train — orbits the full circle at deck height, forever
            var train = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "RQ_Train.fbx");
            if (train != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(train, root.transform);
                go.name = "Scenery_RqBgTrain";
                go.transform.localScale = Vector3.one * ViaductScale;
                ApplyToyFinish(go);
                var orbit = go.AddComponent<RacingProject.Environment.WindSway>();
                orbit.Motion = RacingProject.Environment.WindSway.Mode.Orbit;
                orbit.OrbitRadius = ViaductRadius;
                orbit.OrbitSpeed = 26f;
                orbit.OrbitHeight = 23.6f * ViaductScale; // on the deck
                made++;
            }
            return made;
        }

        /// <summary>CITY STREET PACK (Boaz): buildings organized like STREETS along the
        /// road — window-grid towers, shops with signs, traffic lights at corners,
        /// cranes, mixer trucks, bins, tire stacks, gardens. All cute plastic. Run on
        /// the City track (works anywhere). The road sweep protects the racing line.</summary>
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/69 · City Street Pack", priority = 179)]
        public static void CityStreetPack()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[CITY] Exit Play Mode first."); return; }
            var path = Object.FindFirstObjectByType<TrackPathWaypoints>();
            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (path == null || root == null) { Debug.LogWarning("[CITY] Build a track first."); return; }
            string dir = "Assets/_Project/Art/Models/";

            var old = new List<GameObject>();
            foreach (Transform c in root.transform)
                if (c.name.StartsWith("Scenery_RqCity")) old.Add(c.gameObject);
            foreach (var g in old) Object.DestroyImmediate(g);

            GameObject Load(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(dir + n + ".fbx");
            var lots = new[] { Load("RQ_BuildingA"), Load("RQ_BuildingB"), Load("RQ_Shop") };
            var deco = new[] { Load("RQ_TrashBin"), Load("RQ_TireStack"), Load("RQ_Garden") };
            var crane = Load("RQ_Crane"); var mixer = Load("RQ_MixerTruck");
            var tlight = Load("RQ_TrafficLight");

            int made = 0;
            float walked = 999f;
            int lot = 0;
            for (int i = 0; i < path.Count && made < 110; i++)
            {
                walked += Vector3.Distance(path.GetCenter(i),
                    path.GetCenter((i - 1 + path.Count) % path.Count));
                if (walked < 30f) continue;
                walked = 0f;
                lot++;

                Vector3 center = path.GetCenter(i);
                Vector3 tangent = new Vector3(path.GetTangent(i).x, 0f, path.GetTangent(i).z).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, tangent);

                foreach (float side in new[] { -1f, 1f })
                {
                    // street rhythm: building, building, gap, shop…
                    int slot = (lot + (side > 0 ? 0 : 2)) % 4;
                    GameObject prefab =
                        slot == 3 ? null :
                        slot == 2 ? lots[2] : lots[Hash(lot, (int)side + 5) % 2];
                    if (prefab == null)
                    {
                        // the gap gets life: crane / mixer / deco
                        int pick = Hash(lot, (int)side + 9) % 6;
                        prefab = pick == 0 ? crane : pick == 1 ? mixer :
                                 deco[pick % deco.Length];
                        if (prefab == null) continue;
                    }
                    Vector3 pos = center + right * (side * (38f + Hash(lot, 61) % 8));
                    if (!Physics.Raycast(pos + Vector3.up * 120f, Vector3.down, out var hit, 400f,
                            ~0, QueryTriggerInteraction.Ignore)) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    go.name = $"Scenery_RqCity_{made}";
                    go.transform.position = hit.point;
                    // buildings FACE the street — aligned to the road, tiny jitter
                    go.transform.rotation = Quaternion.LookRotation(-right * side, Vector3.up) *
                        Quaternion.Euler(0f, (Hash(lot, 62) % 7) - 3f, 0f);
                    ApplyToyFinish(go);
                    made++;
                }

                // traffic lights on sharp corners, road-side
                Vector3 t0 = path.GetTangent((i - 2 + path.Count) % path.Count);
                Vector3 t1 = path.GetTangent((i + 2) % path.Count);
                float turnAng = Vector3.Angle(new Vector3(t0.x, 0, t0.z), new Vector3(t1.x, 0, t1.z));
                if (turnAng > 22f && tlight != null)
                {
                    Vector3 pos = center + right * 18f;
                    if (Physics.Raycast(pos + Vector3.up * 60f, Vector3.down, out var hit2, 200f,
                            ~0, QueryTriggerInteraction.Ignore))
                    {
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(tlight, root.transform);
                        go.name = $"Scenery_RqCityLight_{made}";
                        go.transform.position = hit2.point;
                        go.transform.rotation = Quaternion.LookRotation(-tangent, Vector3.up);
                        ApplyToyFinish(go);
                        made++;
                    }
                }
            }

            int swept = RoadIntrusionSweep.Sweep(root.transform);
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[CITY] street pack: {made} pieces placed, {swept} road intruder(s) swept. Saved.");
        }

        private static int Hash(int a, int b)
        {
            unchecked { return Mathf.Abs(a * 73856093 ^ b * 19349663); }
        }

        /// <summary>Road lamps along both sides; at evening/night the gold heads GLOW
        /// (emissive + bloom) and carry the scene.</summary>
        private static int PlaceRoadLamps(bool lit)
        {
            var path = Object.FindFirstObjectByType<TrackPathWaypoints>();
            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            var lamp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/RQ_Lamp.fbx");
            if (path == null || root == null || lamp == null || path.Count < 8) return 0;

            var old = new List<GameObject>();
            foreach (Transform c in root.transform)
                if (c.name.StartsWith("Scenery_RqLamp")) old.Add(c.gameObject);
            foreach (var g in old) Object.DestroyImmediate(g);

            int made = 0;
            float walked = 999f;
            int side = 1;
            for (int i = 0; i < path.Count && made < 26; i++)
            {
                walked += Vector3.Distance(path.GetCenter(i),
                    path.GetCenter((i - 1 + path.Count) % path.Count));
                if (walked < 130f) continue;
                walked = 0f;
                side = -side; // alternate sides — street rhythm

                Vector3 center = path.GetCenter(i);
                Vector3 tangent = path.GetTangent(i);
                Vector3 right = Vector3.Cross(Vector3.up, new Vector3(tangent.x, 0, tangent.z).normalized);
                Vector3 pos = center + right * (17f * side);
                if (Physics.Raycast(pos + Vector3.up * 60f, Vector3.down, out var hit, 200f,
                        ~0, QueryTriggerInteraction.Ignore))
                    pos.y = hit.point.y;

                var go = (GameObject)PrefabUtility.InstantiatePrefab(lamp, root.transform);
                go.name = $"Scenery_RqLamp_{made}";
                go.transform.position = pos;
                go.transform.rotation = Quaternion.LookRotation(-right * side, Vector3.up);
                go.transform.localScale = Vector3.one * 1.4f;
                ApplyToyFinish(go);

                if (lit)
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (mats[m] == null || !mats[m].name.Contains("TrophyGold")) continue;
                            var glow = new Material(mats[m]);
                            glow.EnableKeyword("_EMISSION");
                            glow.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.32f) * 2.6f);
                            mats[m] = glow;
                        }
                        r.sharedMaterials = mats;
                    }
                made++;
            }
            return made;
        }

        // PLASTIC TOY FINISH (Boaz: "plastic feel and toy look"): the Blender FBX
        // materials import matte; this gives every kit prop the glossy toy-plastic
        // sheen the cars already have. Cached per source material.
        private static readonly Dictionary<Material, Material> _toyCache = new Dictionary<Material, Material>();
        private static void ApplyToyFinish(GameObject go, float smooth = 0.62f)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (!_toyCache.TryGetValue(mats[i], out var toy))
                    {
                        toy = new Material(mats[i]);
                        toy.SetFloat("_Smoothness", smooth);
                        toy.SetFloat("_Metallic", 0.04f);
                        _toyCache[mats[i]] = toy;
                    }
                    mats[i] = toy;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>The familiar rally chevron: white board, three fat black arrows.</summary>
        private static Texture2D MakeChevronTexture(bool pointLeft)
        {
            const int W = 256, H = 96;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int xx = pointLeft ? W - 1 - x : x;
                // three chevrons, each 70px wide with a 45° elbow
                float local = (xx % 85) / 85f;                 // 0..1 inside one chevron cell
                float vy = Mathf.Abs(y / (float)H - 0.5f) * 2f; // 0 center → 1 edge
                bool black = local > vy * 0.5f + 0.18f && local < vy * 0.5f + 0.52f;
                px[y * W + x] = black ? new Color32(12, 12, 14, 255) : new Color32(245, 245, 245, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
