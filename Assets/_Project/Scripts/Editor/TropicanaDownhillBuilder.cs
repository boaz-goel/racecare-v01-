using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// TROPICANA DOWNHILL — the mountain-to-beach scene (Boaz spec):
    ///  • starts at the summit with ONE long FAST flowing descent (the star):
    ///    wide sweepers taken nearly flat-out, drop front-loaded ~10%
    ///  • a flat-out straight into two WIDE drift hairpins (91m/104m radius)
    ///  • a white-sand BEACH run along a turquoise sea with palm groves
    ///  • flowing switchbacks climb home (~7%)
    /// Lap ≈ 2 minutes. Tangent-continuous "turtle" path, layout verified offline
    /// (closure error 3%, min self-separation 158m). Elevation/split/fence-bulge all
    /// ride section MARKERS so reshaping the layout can't desync them.
    /// Rainforest-mountain horizon + jungle ambience slots; banana-leaf tree v2,
    /// stilt huts + hopping monkeys arrive in the next Blender layer.
    /// </summary>
    public static class TropicanaDownhillBuilder
    {
        private const string ModelsDir = "Assets/_Project/Art/Models/";

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/39 · Build Tropicana Downhill (Beach)", priority = 152)]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TROPIC] Exit Play Mode first.");
                return;
            }

            var raw = BuildPath();
            // beach-split placement comes from the ACTUAL layout (section markers),
            // so the fence bulge and the lane can never drift apart from the path
            float bs = _markerFrac["beachStart"], be = _markerFrac["beachEnd"];
            _splitF0 = Mathf.Lerp(bs, be, 0.10f);
            _splitF1 = Mathf.Lerp(bs, be, 0.90f);
            var zones = new[] { new CleanStadiumTrackKit.RunoffZone(_splitF0 - 0.012f, _splitF1 + 0.012f, 1, 34f) };
            // COSMETICS §7 (Boaz: "add a 45° road angle like the GP bowl"): the fast LEFT
            // sweeper off the drift bay onto the beach (driftEnd → beachStart) becomes a
            // ~45° banked bowl — the road plane rolls into the turn and widens +35%, the
            // terrain untouched. Positive bank raises the outer (right) edge, which is the
            // correct camber for this counterclockwise left-hander; it eases in/out so the
            // beach straight stays flat. Sits on flat ground (h≈2-3m) so it never fights
            // the descent's elevation.
            var banked = new (float startFrac, float endFrac, float maxBankDeg, float widthBoost)[]
            {
                (_markerFrac["driftEnd"], _markerFrac["beachStart"], 45f, 0.35f),
            };
            if (!DrivingTestTrackBuilder.BuildFromPolyline(raw, "Tropicana Downhill", zones, banked))
            {
                EditorUtility.DisplayDialog("Tropicana build failed",
                    "Drivability check failed. See Console.", "OK");
                return;
            }

            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root != null)
            {
                ApplyTropicalTheme(root.transform, raw);
                BuildBeachSplit(root.transform, raw);
                BuildStoryProps(root.transform, raw);
                ApplyBrazilColors(root.transform);
                int swept = RoadIntrusionSweep.Sweep(root.transform);
                if (swept > 0) Debug.Log($"[TROPIC] road-intrusion sweep removed {swept} object(s).");
            }
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[TROPIC] Tropicana Downhill ready — summit drop, drift bay, beach run. Saved.");
        }

        // ------------------------------------------------------------- PATH (turtle)
        // world-spread factor: all lengths/radii ×1.3 — the layout numbers below are
        // pre-K; final footprint ≈ 2.3km × 0.9km, lap ≈ 5.9km
        private const float K = 1.3f;

        private static Vector3[] BuildPath()
        {
            var pts = new List<Vector3>();
            Vector2 pos = Vector2.zero;
            float heading = 0f; // radians, +X forward
            float turned = 0f;  // accumulated turn in degrees

            void Straight(float rawLen)
            {
                float len = rawLen * K;
                int n = Mathf.Max(2, Mathf.CeilToInt(len / 14f));
                for (int i = 1; i <= n; i++)
                {
                    var d = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
                    pts.Add(new Vector3(pos.x + d.x * (len * i / n), 0f, pos.y + d.y * (len * i / n)));
                }
                pos += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * len;
            }

            void Turn(float rawRadius, float degrees)
            {
                float radius = rawRadius * K;
                int n = Mathf.Max(4, Mathf.CeilToInt(radius * Mathf.Abs(degrees) * Mathf.Deg2Rad / 12f));
                float sign = Mathf.Sign(degrees);
                Vector2 centerDir = new Vector2(-Mathf.Sin(heading), Mathf.Cos(heading)) * sign;
                Vector2 center = pos + centerDir * radius;
                float a0 = Mathf.Atan2(pos.y - center.y, pos.x - center.x);
                for (int i = 1; i <= n; i++)
                {
                    float a = a0 + sign * Mathf.Abs(degrees) * Mathf.Deg2Rad * i / n;
                    pts.Add(new Vector3(center.x + Mathf.Cos(a) * radius, 0f,
                                        center.y + Mathf.Sin(a) * radius));
                }
                heading += degrees * Mathf.Deg2Rad;
                turned += degrees;
                float aEnd = a0 + sign * Mathf.Abs(degrees) * Mathf.Deg2Rad;
                pos = center + new Vector2(Mathf.Cos(aEnd), Mathf.Sin(aEnd)) * radius;
            }

            var markIdx = new Dictionary<string, int>();
            void Mark(string key) => markIdx[key] = pts.Count - 1;

            // LAYOUT v2 (verified offline: closure error 190m ≈ 3% of lap, min
            // self-separation 158m — no section can crowd another; tightest corner
            // 91m radius vs 25.8m road furniture, so the inner edge can never fold).
            // Counterclockwise loop: east descent → north drift → west beach → SW climb.
            pts.Add(Vector3.zero);
            Straight(160f);                 // summit plateau
            Turn(120f, -40f);               // over the edge
            Mark("summitEnd");
            // THE DESCENT — fast flowing weave, wide radii, curvature never stops
            Turn(240f, 55f);
            Turn(280f, -55f);
            Mark("descentMid");
            Turn(200f, 60f);
            Turn(280f, -60f);
            Turn(200f, 55f);
            Mark("descentEnd");
            Turn(150f, 75f);                // corner onto the flat-out
            Straight(260f);                 // flat-out into heavy braking
            Mark("flatoutEnd");
            // DRIFT ZONE — two WIDE hairpins (91m / 104m radius)
            Turn(70f, -140f);
            Straight(50f);
            Turn(80f, 130f);
            Mark("driftEnd");
            Turn(130f, 95f);                // corner onto the sea
            Mark("beachStart");
            Straight(430f);                 // BEACH RUN along the water
            Mark("beachEnd");
            Turn(120f, 30f);                // gentle sweeper into the hills
            Mark("sweepEnd");
            // CLIMB — flowing WSW switchbacks home
            Turn(70f, -60f);
            Straight(170f);
            Turn(70f, 80f);
            Straight(110f);
            Turn(70f, -70f);
            Straight(160f);
            Turn(70f, 80f);
            Straight(100f);
            Turn(70f, -70f);
            Straight(170f);
            Turn(70f, 70f);
            Straight(110f);

            // close the loop: rotate whatever is left of the 360 and distribute the
            // positional error across the whole path (spiral correction)
            float remaining = 360f - Mathf.Repeat(turned, 360f);
            if (remaining > 180f) remaining -= 360f;
            Turn(90f, remaining);
            Vector3 error = pts[0] - pts[pts.Count - 1];
            for (int i = 0; i < pts.Count; i++)
                pts[i] += error * (i / (float)(pts.Count - 1));

            // ---------------- elevation profile over cumulative distance ----------------
            float total = 0f;
            var cum = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++)
            {
                total += Vector3.Distance(pts[i - 1], pts[i]);
                cum[i] = total;
            }
            _markerFrac = new Dictionary<string, float>();
            foreach (var kv in markIdx)
                _markerFrac[kv.Key] = total > 0f ? cum[kv.Value] / total : 0f;

            // FAST DESCENT (Boaz v2): still a 150m mountain, but the drop is front-
            // loaded (~10%) into wide sweepers you take nearly flat-out — speed thrill
            // instead of brake fear. Climb home eases to ~7%. Anchors ride the section
            // markers, so reshaping the layout can never desync the heights again.
            (float f, float h)[] prof =
            {
                (0f, 150f), (_markerFrac["summitEnd"], 150f),
                (_markerFrac["descentMid"], 62f),
                (_markerFrac["descentEnd"], 12f),
                (_markerFrac["flatoutEnd"], 6f),
                (_markerFrac["driftEnd"], 3f),
                (_markerFrac["beachStart"], 2f),
                (_markerFrac["beachEnd"], 2f),
                (_markerFrac["sweepEnd"], 4f),
                (0.985f, 150f), (1f, 150f)
            };
            for (int i = 0; i < pts.Count; i++)
            {
                float f = total > 0f ? cum[i] / total : 0f;
                float h = prof[prof.Length - 1].h;
                for (int k = 0; k < prof.Length - 1; k++)
                {
                    if (f >= prof[k].f && f <= prof[k + 1].f)
                    {
                        float t = Mathf.InverseLerp(prof[k].f, prof[k + 1].f, f);
                        h = Mathf.Lerp(prof[k].h, prof[k + 1].h, Mathf.SmoothStep(0f, 1f, t));
                        break;
                    }
                }
                pts[i] = new Vector3(pts[i].x, h, pts[i].z);
            }
            pts[pts.Count - 1] = pts[0]; // exact closure
            return pts.ToArray();
        }

        // ------------------------------------------------------------------ THEME
        private static void ApplyTropicalTheme(Transform root, Vector3[] raw)
        {
            // bright tropical noon-ish sun, light sea haze
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(52f, -40f, 0f);
                    l.color = new Color(1f, 0.97f, 0.9f);
                    l.intensity = 1.35f;
                    l.shadowStrength = 0.65f;
                }
            // fog pushed out so the mountain rings read as layered green horizon, not
            // washed-out pyramids; color matches the sky-gradient horizon band
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 380f;
            RenderSettings.fogEndDistance = 3200f;
            RenderSettings.fogColor = new Color(0.8f, 0.9f, 0.86f); // warm palm-haze
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.farClipPlane < 4200f) cam.farClipPlane = 4200f;

            // SKY GRADIENT on the game palette (Boaz): lagoon-turquoise dome falling
            // to a warm sand horizon — persists through play because the palette lives
            // on the CartoonSkyEnvironment component itself.
            var sky = Object.FindAnyObjectByType<RacingProject.Environment.CartoonSkyEnvironment>();
            if (sky != null)
            {
                sky.SetPalette(
                    skyTint: new Color(0.3f, 0.72f, 0.8f),        // lagoon dome
                    groundTint: new Color(0.95f, 0.88f, 0.72f),    // sand horizon band
                    atmosphere: 0.62f,
                    ambientSky: new Color(0.62f, 0.84f, 0.86f),
                    ambientEquator: new Color(0.85f, 0.78f, 0.62f),
                    ambientGround: new Color(0.45f, 0.52f, 0.34f));
                EditorUtility.SetDirty(sky);
            }

            // WHITE SAND ground + GRUNGY asphalt (markings stay crisp — the grunge
            // goes only on the Road surface itself, never on RoadMarkings/Shoulders)
            var grunge = EnsureGrungeTexture();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (n == "DriftGround")
                {
                    var m = new Material(r.sharedMaterial) { color = new Color(0.93f, 0.88f, 0.74f) };
                    m.mainTexture = null;
                    r.sharedMaterial = m;
                }
                else if (n == "Grass" || n.StartsWith("Runoff"))
                {
                    var m = new Material(r.sharedMaterial) { color = new Color(0.9f, 0.84f, 0.66f) };
                    r.sharedMaterial = m; // sandy shoulders
                }
                else if (n.Contains("Road") && !n.Contains("Marking") && !n.Contains("Shoulder"))
                {
                    // plum-tinted asphalt — the road itself joins the brand palette
                    var m = new Material(r.sharedMaterial) { color = new Color(0.30f, 0.26f, 0.34f) };
                    m.mainTexture = grunge; m.mainTextureScale = new Vector2(14f, 14f);
                    m.SetTexture("_BaseMap", grunge);
                    r.sharedMaterial = m;
                }
            }

            // THE SEA: huge turquoise plane on the beach side, just below sand level
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Scenery_Sea";
            Object.DestroyImmediate(sea.GetComponent<Collider>());
            sea.transform.SetParent(root, false);
            sea.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            sea.transform.localScale = new Vector3(400f, 1f, 400f);
            var seaMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            { color = new Color(0.1f, 0.62f, 0.72f) };
            seaMat.SetFloat("_Smoothness", 0.9f);
            sea.GetComponent<MeshRenderer>().sharedMaterial = seaMat;

            // OFF-THEME PURGE (Boaz: nothing that doesn't belong in a tropical
            // mountain meadow): old vegetation out, plus every industrial/urban prop
            // the generic dressing kit sprinkles in — billboards, cranes, warehouses,
            // power lines, city horizon, parked trucks. Race furniture stays.
            string[] doomedPrefixes =
            {
                "Scenery_Tree", "Scenery_Bush", "Scenery_FlowerPatch", "Scenery_GrassTuft",
                "Scenery_Tuft", "Scenery_Billboard", "Scenery_Crane", "Scenery_Warehouse",
                "Scenery_Horizon", "Scenery_MidBuilding", "Scenery_ControlTower",
                "Scenery_IndTruck", "Scenery_Parked", "Scenery_PaddockVan",
                "Scenery_PowerPole", "Scenery_PowerWire", "Scenery_BannerPlane",
                "Scenery_Grandstand", "Scenery_Fan", // giant plain slabs — off-language here
                // too-small clutter (Boaz): specks that read as noise, not world
                "Scenery_Dirt", "Scenery_Skid", "Scenery_Cone"
            };
            var doomed = new List<GameObject>();
            foreach (Transform c in root)
                foreach (var p in doomedPrefixes)
                    if (c.name.StartsWith(p)) { doomed.Add(c.gameObject); break; }
            foreach (var g in doomed) Object.DestroyImmediate(g);

            var palm = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_TreeTropical.fbx");
            if (palm == null)
            {
                Debug.LogWarning("[TROPIC] RQ_TreeTropical.fbx not imported yet — rerun 39 after import.");
                return;
            }

            // ONE MEADOW FULL OF BIG TROPICAL TREES (Boaz): fill the whole world
            // rectangle around the track, not a thin ring. Deterministic scatter with
            // rejection: ≥40m from the racing line (covers the beach-split lane too),
            // and only where a ground raycast actually hits — no floating trees over
            // nothing. Bigger scales than before: these are the giant banana-leaf palms.
            Vector3 off = root.position;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            var flat = new Vector3[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                Vector3 p = raw[i] - off;
                flat[i] = new Vector3(p.x, 0f, p.z);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            const float Margin = 300f, Clearance = 40f;
            minX -= Margin; maxX += Margin; minZ -= Margin; maxZ += Margin;

            // DENSE GIANT JUNGLE (Boaz: bigger trees, MANY more, packed tight):
            // every grove is now 2-3 BIG trees standing together plus 3-4 bushes —
            // a real forest mass. Trunks stay ≥40m from the racing line, but the big
            // canopies overhang the wall, which closes the world in beautifully.
            int groves = 0, treesPlaced = 0, renderersBudget = 3200;
            for (int i = 0; i < 2400 && groves < 240 && renderersBudget > 0; i++)
            {
                float x = Mathf.Lerp(minX, maxX, (Hash(i, 11) % 1000) / 999f);
                float z = Mathf.Lerp(minZ, maxZ, (Hash(i, 12) % 1000) / 999f);
                var cand = new Vector3(x, 0f, z);
                bool tooClose = false;
                for (int k = 0; k < flat.Length; k++)
                    if ((flat[k] - cand).sqrMagnitude < Clearance * Clearance) { tooClose = true; break; }
                if (tooClose) continue;

                int mains = 2 + Hash(i, 15) % 2; // 2-3 big trees per grove
                for (int mIdx = 0; mIdx < mains; mIdx++)
                {
                    float ma = (Hash(i, 90 + mIdx) % 360) * Mathf.Deg2Rad;
                    float mr = mIdx == 0 ? 0f : 9f + Hash(i, 100 + mIdx) % 10;
                    var mp = cand + new Vector3(Mathf.Cos(ma) * mr, 0f, Mathf.Sin(ma) * mr);
                    if (!SnapToGround(root, mp, out Vector3 groundPos)) continue;

                    int seed = i * 3 + mIdx;
                    int kind = Hash(seed, 13) % 10; // 0-3 canopy, 4-6 palm, 7-8 banana, 9 canopy
                    GameObject main;
                    if (kind >= 4 && kind <= 6)
                    {
                        main = (GameObject)PrefabUtility.InstantiatePrefab(palm, root);
                        RecolorPalm(main);
                        main.transform.localScale = Vector3.one * (3.2f + (Hash(seed, 50) % 16) * 0.13f);
                        renderersBudget -= 2;
                    }
                    else if (kind >= 7 && kind <= 8)
                    {
                        main = BuildBananaPlant(seed);
                        main.transform.SetParent(root, false);
                        main.transform.localScale = Vector3.one * (2.4f + (Hash(seed, 51) % 12) * 0.12f);
                        renderersBudget -= 8;
                    }
                    else
                    {
                        main = BuildCanopyTree(seed);
                        main.transform.SetParent(root, false);
                        main.transform.localScale = Vector3.one * (3.0f + (Hash(seed, 52) % 14) * 0.15f);
                        renderersBudget -= 4;
                    }
                    main.name = $"Scenery_Jungle_{treesPlaced}";
                    main.transform.position = groundPos;
                    main.transform.rotation = Quaternion.Euler(0f, Hash(seed, 40) % 360, 0f);
                    treesPlaced++;
                }

                int bushes = 3 + Hash(i, 14) % 2;
                for (int b = 0; b < bushes; b++)
                {
                    float ba = (Hash(i, 60 + b) % 360) * Mathf.Deg2Rad;
                    float br = 6f + Hash(i, 70 + b) % 12;
                    var bp = cand + new Vector3(Mathf.Cos(ba) * br, 0f, Mathf.Sin(ba) * br);
                    if (!SnapToGround(root, bp, out Vector3 bushPos)) continue;
                    var bush = BuildBush(i * 7 + b);
                    bush.name = $"Scenery_Bush_{groves}_{b}";
                    bush.transform.SetParent(root, false);
                    bush.transform.position = bushPos;
                    renderersBudget -= 1;
                }
                groves++;
            }
            Debug.Log($"[TROPIC] dense jungle: {treesPlaced} big trees in {groves} groves " +
                      $"(budget left {renderersBudget}) over {(maxX - minX):F0}×{(maxZ - minZ):F0}m");

            BuildRainforestHorizon(root, (minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f,
                Mathf.Max(maxX - minX, maxZ - minZ) * 0.5f);

            // faint jungle voices + a distant monkey screech once in a while — plays
            // only if real clips are dropped into Resources/Audio/Ambience (no synth)
            if (root.Find("JungleAmbience") == null)
            {
                var amb = new GameObject("JungleAmbience");
                amb.transform.SetParent(root, false);
                amb.AddComponent<RacingProject.Environment.JungleAmbience>();
            }
        }

        // ------------------------------------------------- VEGETATION HELPERS
        private static bool SnapToGround(Transform root, Vector3 local, out Vector3 world)
        {
            Vector3 w = root.TransformPoint(local);
            if (Physics.Raycast(w + Vector3.up * 500f, Vector3.down, out var hit, 1400f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                world = new Vector3(w.x, hit.point.y, w.z);
                return true;
            }
            world = default;
            return false; // no ground here — never float a plant over the void
        }

        private static Material _leafDeep, _leafBright, _trunkMat, _bushMat;
        private static void EnsureVegMaterials()
        {
            if (_leafDeep != null) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            _leafDeep = new Material(lit) { color = new Color(0.16f, 0.5f, 0.27f) };
            _leafBright = new Material(lit) { color = new Color(0.32f, 0.68f, 0.3f) };
            _trunkMat = new Material(lit) { color = new Color(0.5f, 0.35f, 0.22f) };
            _bushMat = new Material(lit) { color = new Color(0.42f, 0.62f, 0.3f) };
            foreach (var m in new[] { _leafDeep, _leafBright, _trunkMat, _bushMat })
            {
                m.SetFloat("_Smoothness", 0.12f);
                m.enableInstancing = true; // thousands of shared-primitive draws
            }
        }

        private static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos,
            Vector3 scale, Quaternion rot, Material mat)
        {
            var g = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.transform.localRotation = rot;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        /// <summary>Big rounded rainforest tree: trunk + 3 overlapping canopy blobs.</summary>
        private static GameObject BuildCanopyTree(int seed)
        {
            EnsureVegMaterials();
            var tree = new GameObject("CanopyTree");
            float h = 7f + Hash(seed, 80) % 5;
            Prim(PrimitiveType.Cylinder, tree.transform, new Vector3(0f, h * 0.5f, 0f),
                new Vector3(0.9f, h * 0.5f, 0.9f), Quaternion.identity, _trunkMat);
            Prim(PrimitiveType.Sphere, tree.transform, new Vector3(0f, h + 1.2f, 0f),
                new Vector3(7.5f, 5.2f, 7.5f), Quaternion.identity, _leafDeep);
            Prim(PrimitiveType.Sphere, tree.transform, new Vector3(2.4f, h + 0.2f, 1.4f),
                new Vector3(4.8f, 3.6f, 4.8f), Quaternion.identity, _leafBright);
            Prim(PrimitiveType.Sphere, tree.transform, new Vector3(-2.2f, h + 0.5f, -1.6f),
                new Vector3(4.2f, 3.2f, 4.2f), Quaternion.identity, _leafBright);
            return tree;
        }

        /// <summary>Banana plant: short trunk, giant leaves DROOPING under their own
        /// weight (Boaz: "מוטים מטה בכבדות אבל ביופי מסוים") — heavy but graceful.</summary>
        private static GameObject BuildBananaPlant(int seed)
        {
            EnsureVegMaterials();
            var plant = new GameObject("BananaPlant");
            Prim(PrimitiveType.Cylinder, plant.transform, new Vector3(0f, 1.4f, 0f),
                new Vector3(0.7f, 1.4f, 0.7f), Quaternion.identity, _trunkMat);
            int leaves = 6 + Hash(seed, 81) % 3;
            for (int l = 0; l < leaves; l++)
            {
                float yaw = l * (360f / leaves) + Hash(seed, 82 + l) % 24;
                float droop = 38f + Hash(seed, 90 + l) % 26;   // pitched heavily down
                var rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(droop, 0f, 0f);
                // leaf = long flattened ellipsoid, anchored at the crown, sagging outward
                Vector3 dir = rot * Vector3.forward;
                Vector3 pos = new Vector3(0f, 2.9f, 0f) + dir * 2.1f;
                var mat = (l % 2 == 0) ? _leafBright : _leafDeep;
                Prim(PrimitiveType.Sphere, plant.transform, pos,
                    new Vector3(1.3f, 0.22f, 4.6f), rot, mat);
            }
            return plant;
        }

        /// <summary>Local undergrowth: one squashed blob, scattered at every tree's feet.</summary>
        private static GameObject BuildBush(int seed)
        {
            EnsureVegMaterials();
            var bush = new GameObject("Bush");
            float s = 1.9f + (Hash(seed, 83) % 14) * 0.17f;
            Prim(PrimitiveType.Sphere, bush.transform, new Vector3(0f, s * 0.32f, 0f),
                new Vector3(s * 1.5f, s * 0.75f, s * 1.5f), Quaternion.identity, _bushMat);
            return bush;
        }

        /// <summary>Retint the Blender palm to the scene palette: fronds → palette
        /// jungle green, trunk → warm brown. Cached per source material.</summary>
        private static readonly Dictionary<Material, Material> _palmRetint = new Dictionary<Material, Material>();
        private static void RecolorPalm(GameObject palm)
        {
            foreach (var r in palm.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (!_palmRetint.TryGetValue(src, out var tinted))
                    {
                        Color c = src.color;
                        bool green = c.g >= c.r && c.g >= c.b;
                        Color target = green ? new Color(0.24f, 0.6f, 0.3f) : new Color(0.52f, 0.36f, 0.22f);
                        tinted = new Material(src) { color = Color.Lerp(c, target, 0.8f) };
                        _palmRetint[src] = tinted;
                    }
                    mats[i] = tinted;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>TWO layered horizon rings of ROUNDED jungle mountains — domes,
        /// rounded peaks and twin ridges (three silhouette designs, not one), the far
        /// ring taller and hazier. Together they redraw the horizon line in palette
        /// greens instead of one row of identical cones.</summary>
        private static void BuildRainforestHorizon(Transform root, float cx, float cz, float trackRad)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            void Ring(string tag, int count, float dist0, float distVar, float hMin, float hVar,
                float rMin, float rVar, Color baseCol)
            {
                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f + (Hash(i, 61) % 100) * 0.006f;
                    float rad = trackRad + dist0 + Hash(i, 62) % (int)distVar;
                    float height = hMin + Hash(i, 63) % (int)hVar;
                    float baseR = rMin + Hash(i, 64) % (int)rVar;

                    var g = new GameObject($"Scenery_JungleMountain_{tag}_{i}");
                    g.transform.SetParent(root, false);
                    g.transform.localPosition = new Vector3(cx + Mathf.Cos(ang) * rad, -6f,
                                                            cz + Mathf.Sin(ang) * rad);
                    int shape = Hash(i, 66) % 3;
                    g.AddComponent<MeshFilter>().sharedMesh = BuildMountainMesh(i, baseR, height, shape);
                    float shade = 0.85f + (Hash(i, 65) % 30) * 0.01f;
                    var m = new Material(lit) { color = baseCol * shade };
                    m.SetFloat("_Smoothness", 0.05f);
                    g.AddComponent<MeshRenderer>().sharedMaterial = m;

                    if (shape == 2) // twin ridge: second dome fused beside the first
                    {
                        var g2 = new GameObject($"Scenery_JungleMountain_{tag}_{i}b");
                        g2.transform.SetParent(g.transform, false);
                        g2.transform.localPosition = new Vector3(baseR * 0.55f, 0f, baseR * 0.2f);
                        g2.AddComponent<MeshFilter>().sharedMesh =
                            BuildMountainMesh(i + 500, baseR * 0.7f, height * 0.72f, 0);
                        g2.AddComponent<MeshRenderer>().sharedMaterial = m;
                    }
                }
            }
            // near ring: saturated palette green, clearly readable through the haze
            Ring("near", 18, 420f, 420f, 150f, 160f, 260f, 240f, new Color(0.18f, 0.46f, 0.24f));
            // far ring: taller, bluer-green — the second horizon layer
            Ring("far", 14, 950f, 550f, 280f, 240f, 420f, 320f, new Color(0.2f, 0.4f, 0.34f));
        }

        /// <summary>ROUNDED mountain (Boaz: "לעגל קצת את ההרים"): smooth cosine-profile
        /// rings instead of a straight cone. shape 0 = wide dome, 1 = rounded peak,
        /// 2 = base for a twin ridge.</summary>
        private static Mesh BuildMountainMesh(int seed, float baseR, float height, int shape)
        {
            const int SEG = 16;
            const int RINGS = 5;
            float pow = shape == 1 ? 1.35f : 0.85f;       // 1 = steeper rounded peak
            float hMul = shape == 0 ? 0.62f : 1f;         // 0 = low wide dome
            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int ring = 0; ring < RINGS; ring++)
            {
                float t = ring / (float)RINGS;
                // cosine dome profile — no straight flanks, rounded shoulders
                float r = baseR * Mathf.Pow(Mathf.Cos(t * Mathf.PI * 0.5f), pow);
                float y = height * hMul * Mathf.Sin(t * Mathf.PI * 0.5f);
                for (int i = 0; i < SEG; i++)
                {
                    float a = 2f * Mathf.PI * i / SEG;
                    float j = 0.88f + (Hash(seed, 70 + ring * SEG + i) % 24) * 0.01f;
                    verts.Add(new Vector3(Mathf.Cos(a) * r * j, y, Mathf.Sin(a) * r * j));
                }
            }
            int apex = verts.Count;
            verts.Add(new Vector3((Hash(seed, 88) % 60 - 30) * baseR * 0.003f, height * hMul,
                                  (Hash(seed, 89) % 60 - 30) * baseR * 0.003f));

            for (int ring = 0; ring < RINGS - 1; ring++)
            {
                for (int i = 0; i < SEG; i++)
                {
                    int a0 = ring * SEG + i;
                    int b0 = ring * SEG + (i + 1) % SEG;
                    int a1 = a0 + SEG, b1 = b0 + SEG;
                    tris.AddRange(new[] { a0, a1, b1, a0, b1, b0 });
                }
            }
            int top = (RINGS - 1) * SEG;
            for (int i = 0; i < SEG; i++)
                tris.AddRange(new[] { top + i, apex, top + (i + 1) % SEG });

            var mesh = new Mesh { name = $"JungleMountain_{seed}_{shape}" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Dirty tropical asphalt: oil stains, tire-worn patches, mottled
        /// weathering — multiplied under the material color, so markings built as
        /// separate meshes stay perfectly clean. Saved once as a texture asset.</summary>
        private static Texture2D EnsureGrungeTexture()
        {
            const string path = "Assets/_Project/Art/AsphaltGrunge.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // large soft stains + mid blotches + fine grain, all multiplicative
                float stain = Mathf.PerlinNoise(x * 0.018f, y * 0.018f);        // big dark patches
                float blotch = Mathf.PerlinNoise(x * 0.07f + 40f, y * 0.07f);   // oil spots
                float grain = Mathf.PerlinNoise(x * 0.35f + 90f, y * 0.35f);    // asphalt speckle
                float v = 1f;
                if (stain < 0.38f) v *= Mathf.Lerp(0.72f, 1f, stain / 0.38f);   // weathered zones
                if (blotch > 0.72f) v *= Mathf.Lerp(1f, 0.6f, (blotch - 0.72f) / 0.28f); // stains
                v *= 0.9f + 0.1f * grain;
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                px[y * S + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// THE BEACH SPLIT: a second asphalt lane forks off along the beach run and
        /// rejoins ~500m later — two fun route choices, fully fenced (the RunoffZone
        /// bows the fence outward around it). Smooth lateral taper in/out.
        /// </summary>
        private static void BuildBeachSplit(Transform root, Vector3[] raw)
        {
            // raw path is pre-recenter; convert to track-local space
            Vector3 off = root.position;
            int n = raw.Length;
            var cum = new float[n];
            float total = 0f;
            for (int i = 1; i < n; i++)
            {
                total += Vector3.Distance(raw[i - 1], raw[i]);
                cum[i] = total;
            }

            float f0 = _splitF0, f1 = _splitF1;
            const float maxLat = 22f, halfW = 5.5f;
            var center = new List<Vector3>();
            var rightD = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                float f = cum[i] / total;
                if (f < f0 || f > f1) continue;
                float t = Mathf.InverseLerp(f0, f1, f);
                float ramp = Mathf.Min(Mathf.SmoothStep(0f, 1f, t / 0.22f),
                                       Mathf.SmoothStep(0f, 1f, (1f - t) / 0.22f));
                Vector3 p = raw[i] - off;
                Vector3 nx = raw[(i + 1) % n] - off;
                Vector3 tan = (nx - p).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, tan).normalized;
                center.Add(p + right * (maxLat * ramp) + Vector3.up * 0.1f);
                rightD.Add(right);
            }
            if (center.Count < 4) return;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < center.Count; i++)
            {
                verts.Add(center[i] - rightD[i] * halfW);
                verts.Add(center[i] + rightD[i] * halfW);
            }
            for (int i = 0; i < center.Count - 1; i++)
            {
                int a = i * 2, b = i * 2 + 2;
                tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
            }
            var mesh = new Mesh { name = "BeachSplitLane" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("BeachSplitLane");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            { color = new Color(0.34f, 0.32f, 0.34f) };
            var splitGrunge = EnsureGrungeTexture();
            mat.mainTexture = splitGrunge;
            mat.mainTextureScale = new Vector2(3f, 30f);
            mat.SetTexture("_BaseMap", splitGrunge);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            int trackLayer = LayerMask.NameToLayer(RacingProject.Vehicle.VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0) go.layer = trackLayer;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f);
        }

        /// <summary>BRAND colors on the FENCE (Boaz: change the wall colors — unified
        /// language with the gods packaging): caps in plum + trophy gold. Kerbs stay
        /// classic red/white ("the red-white shoulders" are protected).</summary>
        private static void ApplyBrazilColors(Transform root)
        {
            var yellow = new Color(1f, 0.78f, 0.32f);   // trophy gold
            var blue = new Color(0.16f, 0.09f, 0.24f);  // midnight plum
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (!n.Contains("Fence") && !n.StartsWith("Post_") && !n.StartsWith("Rail"))
                    continue;
                if (n.Contains("Ad")) continue; // sponsor boards keep their own brand colors
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    Color c = mats[m].color;
                    Color target;
                    if (c.r > 0.6f && c.g < 0.4f) target = blue;        // red →
                    else if (c.r > 0.8f && c.g > 0.8f) target = yellow; // white →
                    else continue;
                    mats[m] = new Material(mats[m]) { color = target };
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }

            // ACCOMPANYING DETAILS join the palette too (Boaz: the whole scene):
            // teal flag masts/posts → deep plum; cloth flags → gold / plum / cream cycle.
            var plumDark = new Color(0.13f, 0.08f, 0.19f);
            var flagCols = new[]
            {
                new Color(1f, 0.78f, 0.32f),    // trophy gold
                new Color(0.36f, 0.2f, 0.5f),   // royal plum
                new Color(0.96f, 0.92f, 0.84f)  // cream
            };
            int flagIdx = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (n.Contains("FlagPole") || n.StartsWith("MarshalPost"))
                {
                    var m = new Material(r.sharedMaterial) { color = plumDark };
                    r.sharedMaterial = m;
                }
                else if (n.Contains("_Flag") && !n.Contains("FlagPole"))
                {
                    var m = new Material(r.sharedMaterial) { color = flagCols[flagIdx++ % 3] };
                    r.sharedMaterial = m;
                }
            }
        }

        // section fracs recorded during path build (markers → cum-length fractions)
        private static Dictionary<string, float> _markerFrac;
        private static float _splitF0, _splitF1;

        /// <summary>Track-local position + frame at a lap fraction of the raw path.</summary>
        private static void FrameAtFrac(Vector3[] raw, Vector3 off, float frac,
            out Vector3 pos, out Vector3 tangent, out Vector3 right)
        {
            int n = raw.Length;
            float total = 0f;
            var cum = new float[n];
            for (int i = 1; i < n; i++) { total += Vector3.Distance(raw[i - 1], raw[i]); cum[i] = total; }
            float target = Mathf.Clamp01(frac) * total;
            int k = 1;
            while (k < n - 1 && cum[k] < target) k++;
            float span = Mathf.Max(0.001f, cum[k] - cum[k - 1]);
            float t = (target - cum[k - 1]) / span;
            pos = Vector3.Lerp(raw[k - 1], raw[k], t) - off;
            tangent = (raw[k] - raw[k - 1]).normalized;
            right = Vector3.Cross(Vector3.up, tangent).normalized;
        }

        /// <summary>
        /// STORY LAYER (Boaz: "פרטים קטנים שיכניסו לסיפור"): the lap tells a place —
        /// braking boards before the big stop, a lived-in beach pocket inside the
        /// split (umbrellas, towels, surfboards, lifeguard tower), stilt huts beyond
        /// the wall, buoys and sailboats out on the water.
        /// </summary>
        private static void BuildStoryProps(Transform root, Vector3[] raw)
        {
            EnsureVegMaterials();
            Vector3 off = root.position;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var story = new GameObject("Scenery_Story");
            story.transform.SetParent(root, false);
            var t = story.transform;

            Material M(Color c, float smooth = 0.25f)
            {
                var m = new Material(lit) { color = c };
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            var white = M(new Color(0.95f, 0.94f, 0.9f));
            var red = M(new Color(0.9f, 0.2f, 0.16f));
            var wood = M(new Color(0.58f, 0.42f, 0.26f));
            var straw = M(new Color(0.74f, 0.62f, 0.36f));
            Color[] bright =
            {
                new Color(1f, 0.32f, 0.26f), new Color(1f, 0.78f, 0.32f),
                new Color(0.13f, 0.62f, 0.68f), new Color(0.95f, 0.4f, 0.65f)
            };

            bool Grounded(Vector3 local, out Vector3 world) => SnapToGround(root, local, out world);

            // --- BRAKING BOARDS: 3-2-1 red boards on the outside before hairpin one.
            // The hairpin turns right, so the boards stand on the LEFT edge.
            float fFlat = _markerFrac["flatoutEnd"];
            float totalLen = 0f;
            for (int i = 1; i < raw.Length; i++) totalLen += Vector3.Distance(raw[i - 1], raw[i]);
            for (int b = 0; b < 3; b++)
            {
                float back = 25f + b * 25f; // 25 / 50 / 75 m before the corner
                FrameAtFrac(raw, off, fFlat - back / totalLen, out var p, out _, out var r);
                if (!Grounded(p - r * 20f, out var w)) continue;
                var sign = new GameObject($"BrakeBoard_{b}");
                sign.transform.SetParent(t, false);
                sign.transform.position = w;
                sign.transform.rotation = Quaternion.LookRotation(r);
                Prim(PrimitiveType.Cylinder, sign.transform, new Vector3(0f, 1f, 0f),
                    new Vector3(0.14f, 1f, 0.14f), Quaternion.identity, _trunkMat);
                Prim(PrimitiveType.Cube, sign.transform, new Vector3(0f, 2.5f, 0f),
                    new Vector3(1.9f, 1.9f, 0.14f), Quaternion.identity, red);
                int stripes = 3 - b; // 3 → 2 → 1 toward the corner
                for (int s = 0; s < stripes; s++)
                {
                    float sx = (s - (stripes - 1) * 0.5f) * 0.55f;
                    Prim(PrimitiveType.Cube, sign.transform, new Vector3(sx, 2.5f, -0.09f),
                        new Vector3(0.3f, 1.5f, 0.05f), Quaternion.identity, white);
                }
            }

            // --- BEACH POCKET inside the split bulge: umbrellas + towels + surfboards
            for (int i = 0; i < 9; i++)
            {
                float f = Mathf.Lerp(_splitF0 + 0.004f, _splitF1 - 0.004f, i / 8f);
                FrameAtFrac(raw, off, f, out var p, out _, out var r);
                float lat = 34f + Hash(i, 201) % 14;
                if (!Grounded(p + r * lat, out var w)) continue;

                var spot = new GameObject($"BeachSpot_{i}");
                spot.transform.SetParent(t, false);
                spot.transform.position = w;
                spot.transform.rotation = Quaternion.Euler(0f, Hash(i, 202) % 360, 0f);

                var canopyCol = bright[Hash(i, 203) % bright.Length];
                Prim(PrimitiveType.Cylinder, spot.transform, new Vector3(0f, 1.1f, 0f),
                    new Vector3(0.08f, 1.1f, 0.08f), Quaternion.Euler(0f, 0f, 6f), white);
                Prim(PrimitiveType.Sphere, spot.transform, new Vector3(0.12f, 2.2f, 0f),
                    new Vector3(3.4f, 0.85f, 3.4f), Quaternion.identity, M(canopyCol, 0.15f));
                Prim(PrimitiveType.Cube, spot.transform, new Vector3(1.7f, 0.04f, 0.6f),
                    new Vector3(1.9f, 0.05f, 0.95f), Quaternion.Euler(0f, Hash(i, 204) % 40 - 20, 0f),
                    M(bright[(Hash(i, 205) + 1) % bright.Length], 0.1f));

                if (i % 2 == 0) // surfboard planted nose-down beside every other spot
                    Prim(PrimitiveType.Cube, spot.transform, new Vector3(-1.6f, 1f, -0.7f),
                        new Vector3(0.55f, 2.3f, 0.08f),
                        Quaternion.Euler(-8f, 25f, 10f), M(bright[Hash(i, 206) % bright.Length], 0.5f));
            }

            // --- LIFEGUARD TOWER at mid-beach, watching the split
            {
                FrameAtFrac(raw, off, (_splitF0 + _splitF1) * 0.5f, out var p, out var tan, out var r);
                if (Grounded(p + r * 50f, out var w))
                {
                    var tower = new GameObject("LifeguardTower");
                    tower.transform.SetParent(t, false);
                    tower.transform.position = w;
                    tower.transform.rotation = Quaternion.LookRotation(-r);
                    for (int lx = -1; lx <= 1; lx += 2)
                        for (int lz = -1; lz <= 1; lz += 2)
                            Prim(PrimitiveType.Cylinder, tower.transform,
                                new Vector3(lx * 1.1f, 1.5f, lz * 1.1f),
                                new Vector3(0.16f, 1.5f, 0.16f), Quaternion.identity, wood);
                    Prim(PrimitiveType.Cube, tower.transform, new Vector3(0f, 3.4f, 0f),
                        new Vector3(3f, 1.9f, 3f), Quaternion.identity, white);
                    Prim(PrimitiveType.Cube, tower.transform, new Vector3(0f, 4.55f, 0f),
                        new Vector3(3.5f, 0.16f, 3.5f), Quaternion.identity, red);
                }
            }

            // --- STILT HUTS beyond the wall: the village that watches the race
            for (int i = 0; i < 4; i++)
            {
                float f = Mathf.Lerp(_splitF0, _splitF1, 0.12f + i * 0.25f);
                FrameAtFrac(raw, off, f, out var p, out _, out var r);
                if (!Grounded(p + r * (78f + Hash(i, 210) % 18), out var w)) continue;
                var hut = new GameObject($"StiltHut_{i}");
                hut.transform.SetParent(t, false);
                hut.transform.position = w;
                hut.transform.rotation = Quaternion.Euler(0f, Hash(i, 211) % 360, 0f);
                for (int lx = -1; lx <= 1; lx += 2)
                    for (int lz = -1; lz <= 1; lz += 2)
                        Prim(PrimitiveType.Cylinder, hut.transform,
                            new Vector3(lx * 1.5f, 1.3f, lz * 1.3f),
                            new Vector3(0.22f, 1.3f, 0.22f), Quaternion.identity, wood);
                Prim(PrimitiveType.Cube, hut.transform, new Vector3(0f, 3.7f, 0f),
                    new Vector3(4.2f, 2.4f, 3.6f), Quaternion.identity, wood);
                var roof = new GameObject("Roof");
                roof.transform.SetParent(hut.transform, false);
                roof.transform.localPosition = new Vector3(0f, 4.9f, 0f);
                roof.AddComponent<MeshFilter>().sharedMesh = BuildMountainMesh(i + 900, 3.1f, 2.1f, 1);
                roof.AddComponent<MeshRenderer>().sharedMaterial = straw;
            }

            // --- SEA LIFE: buoy line + sailboats drifting off the beach
            var seaY = 0.55f;
            for (int i = 0; i < 6; i++)
            {
                float f = Mathf.Lerp(_splitF0, _splitF1, i / 5f);
                FrameAtFrac(raw, off, f, out var p, out _, out var r);
                Vector3 pos = p + r * (150f + Hash(i, 220) % 60);
                Prim(PrimitiveType.Sphere, t, new Vector3(pos.x, seaY, pos.z),
                    new Vector3(1f, 1f, 1f), Quaternion.identity, red);
            }
            for (int i = 0; i < 3; i++)
            {
                float f = Mathf.Lerp(_splitF0, _splitF1, 0.2f + i * 0.3f);
                FrameAtFrac(raw, off, f, out var p, out var tan, out var r);
                Vector3 pos = p + r * (320f + Hash(i, 221) % 200);
                var boat = new GameObject($"Sailboat_{i}");
                boat.transform.SetParent(t, false);
                boat.transform.localPosition = new Vector3(pos.x, seaY - 0.1f, pos.z);
                boat.transform.localRotation = Quaternion.Euler(0f, Hash(i, 222) % 360, 0f);
                Prim(PrimitiveType.Cube, boat.transform, new Vector3(0f, 0.5f, 0f),
                    new Vector3(1.4f, 0.8f, 4.6f), Quaternion.identity, white);
                Prim(PrimitiveType.Cylinder, boat.transform, new Vector3(0f, 3.3f, 0.3f),
                    new Vector3(0.09f, 2.6f, 0.09f), Quaternion.identity, wood);
                // sail: thin white wedge (flattened cube reads as canvas at distance)
                Prim(PrimitiveType.Cube, boat.transform, new Vector3(0f, 3.6f, -0.9f),
                    new Vector3(0.06f, 3.6f, 2f), Quaternion.Euler(0f, 0f, 4f), white);
            }
        }

        private static int Hash(int a, int b)
        {
            unchecked { return Mathf.Abs(a * 73856093 ^ b * 19349663); }
        }
    }
}
