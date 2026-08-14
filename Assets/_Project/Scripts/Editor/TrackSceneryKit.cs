using UnityEditor;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Blender-made scenery, auto-placed by rules on every track build (hybrid pipeline:
    /// track shape stays procedural, world dressing comes from sculpted assets):
    /// 1. Finish arch spanning the road at the start line.
    /// 2. Grandstand outside the fence early on the main straight, facing the track.
    /// 3. Trees scattered outside the fence around the whole lap (deterministic jitter).
    /// Everything is a prefab instance under the track root — rebuilt cleanly every time,
    /// and re-exporting the FBX in Blender updates all placed copies.
    /// </summary>
    public static class TrackSceneryKit
    {
        private const string ModelsDir = "Assets/_Project/Art/Models/";
        // Dense forest in three depth bands (near/mid/far) = natural parallax as you drive.
        private const int TreeCount = 72;

        public static void BuildAll(Transform trackRoot, SkillCircuitSpline.Sample[] samples)
        {
            if (trackRoot == null || samples == null || samples.Length < 8) return;

            var tree = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Tree.fbx");
            var stand = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Grandstand.fbx");
            var arch = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Arch.fbx");
            if (tree == null || stand == null || arch == null)
            {
                Debug.LogWarning("[SCENERY] Blender scenery FBX not imported yet — rebuild the track once import finishes.");
                return;
            }

            float lap = samples[samples.Length - 1].Distance;

            // 1. Finish arch — the FBX pivot is the ground center of the span (symmetric,
            //    mirror-proof), so it drops straight onto the start line with no offsets.
            var s0 = samples[0];
            var archGo = (GameObject)PrefabUtility.InstantiatePrefab(arch, trackRoot);
            archGo.name = "Scenery_FinishArch";
            archGo.transform.localRotation = Quaternion.LookRotation(s0.Tangent, Vector3.up);
            archGo.transform.localPosition = s0.Center + Vector3.up * CleanStadiumTrackKit.RoadLift;

            // 2. Grandstands — three around the lap, seats FACING the track (the stand's tiers
            //    recede along its local +Z, so looking TOWARD the track puts the crowd front-on).
            float[] standFracs = { 0.05f, 0.42f, 0.72f };
            for (int gi = 0; gi < standFracs.Length; gi++)
            {
                var sg = SampleAt(samples, lap * standFracs[gi]);
                int standSide = gi % 2 == 0 ? -1 : 1;
                Vector3 away = sg.Right * standSide;
                var standGo = (GameObject)PrefabUtility.InstantiatePrefab(stand, trackRoot);
                standGo.name = $"Scenery_Grandstand_{gi}";
                standGo.transform.localRotation = Quaternion.LookRotation(-away, Vector3.up);
                standGo.transform.localPosition = sg.Center + away * (CleanStadiumTrackKit.FenceOffset + 9f) +
                    Vector3.up * 0.5f;
            }

            // 3. Real topography, sector by sector: a glass-tower CITY on one quarter of the
            //    horizon, a VILLAGE (gable houses on hills) on another, mountains for the rest.
            var mtn = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Mountain_A.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Mountain_B.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Mountain_C.fbx")
            };
            var hills = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Hill_A.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Hill_B.fbx")
            };
            var towers = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Tower_A.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Tower_B.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Tower_C.fbx")
            };
            var house = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_House.fbx");

            if (mtn[0] != null && hills[0] != null && towers[0] != null && house != null)
            {
                const int slots = 30;
                for (int i = 0; i < slots; i++)
                {
                    float angle = i * (Mathf.PI * 2f / slots) + (Hash(i, 7) % 100) * 0.002f;
                    float sector = angle / (Mathf.PI * 2f); // 0..1 around the horizon
                    GameObject variant;
                    float radius, scale;
                    if (sector < 0.25f)          // city quarter — glass skyline
                    {
                        variant = towers[Hash(i, 9) % 3];
                        radius = 460f + (Hash(i, 8) % 120);
                        scale = 26f + (Hash(i, 10) % 22);
                    }
                    else if (sector < 0.45f)     // village — houses scattered on soft hills
                    {
                        bool isHouse = Hash(i, 9) % 2 == 0;
                        variant = isHouse ? house : hills[Hash(i, 9) % 2];
                        radius = isHouse ? 360f + (Hash(i, 8) % 90) : 520f + (Hash(i, 8) % 160);
                        scale = isHouse ? 7f + (Hash(i, 10) % 5) : 45f + (Hash(i, 10) % 35);
                    }
                    else                          // mountain range with hill foothills
                    {
                        bool isHill = Hash(i, 9) % 3 == 2;
                        variant = isHill ? hills[Hash(i, 9) % 2] : mtn[Hash(i, 9) % 3];
                        radius = 560f + (Hash(i, 8) % 240);
                        scale = isHill ? 45f + (Hash(i, 10) % 35) : 50f + (Hash(i, 10) % 32);
                    }

                    var piece = (GameObject)PrefabUtility.InstantiatePrefab(variant, trackRoot);
                    piece.name = $"Scenery_Horizon_{i}";
                    piece.transform.localPosition = new Vector3(
                        Mathf.Cos(angle) * radius, -3f, Mathf.Sin(angle) * radius);
                    piece.transform.localRotation = Quaternion.Euler(0f, Hash(i, 11) % 360, 0f);
                    piece.transform.localScale = Vector3.one * scale;
                }
            }
            else
            {
                Debug.LogWarning("[SCENERY] Horizon FBX set not fully imported yet — skipped this build.");
            }

            // 3b. Roadside life: cute bushes near the fence and parked service vans.
            var bush = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Bush.fbx");
            var van = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Van.fbx");
            if (bush != null)
            {
                for (int i = 0; i < 44; i++)
                {
                    float frac = (i + 0.5f) / 44f;
                    var s = SampleAt(samples, lap * frac);
                    int side = Hash(i, 31) % 2 == 0 ? -1 : 1;
                    float lateral = CleanStadiumTrackKit.FenceOffset + 1.5f + (Hash(i, 32) % 60) * 0.1f;
                    var b = (GameObject)PrefabUtility.InstantiatePrefab(bush, trackRoot);
                    b.name = $"Scenery_Bush_{i}";
                    b.transform.localPosition = s.Center + s.Right * (side * lateral);
                    b.transform.localRotation = Quaternion.Euler(0f, Hash(i, 33) % 360, 0f);
                    b.transform.localScale = Vector3.one * (0.9f + (Hash(i, 34) % 60) * 0.02f);
                }
            }
            if (van != null)
            {
                // (The 9 randomly scattered fence-side vans are GONE — they read as
                // floating junk with no story. Organized paddock + the new industrial
                // zone / parking lots carry the "lived-in" feel instead.)

                // Paddock: a lot of team vans parked in two neat rows behind the first stand.
                var sp = SampleAt(samples, lap * 0.05f);
                Vector3 paddockDir = -sp.Right; // same side as grandstand 0
                for (int i = 0; i < 6; i++)
                {
                    int row = i / 3;
                    int slot = i % 3;
                    var v = (GameObject)PrefabUtility.InstantiatePrefab(van, trackRoot);
                    v.name = $"Scenery_PaddockVan_{i}";
                    v.transform.localPosition = sp.Center +
                        paddockDir * (CleanStadiumTrackKit.FenceOffset + 20f + row * 5.5f) +
                        sp.Tangent * (slot * 4.2f - 4.2f);
                    v.transform.localRotation = Quaternion.LookRotation(paddockDir, Vector3.up) *
                        Quaternion.Euler(0f, (Hash(i, 41) % 10) - 5f, 0f);
                }
            }

            // Corner protection: tire stacks at the sharpest turns (like real kart tracks).
            var stack = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_TireStack.fbx");
            if (stack != null)
                BuildTireStacks(trackRoot, samples, stack);

            BuildIndustrialAndMotion(trackRoot, samples, lap);
            BuildOrganicClutter(trackRoot, samples, lap);
            BuildSkylineBuildings(trackRoot, samples);
        }

        /// <summary>
        /// THE GOLDEN RULE OF PLACEMENT: nothing that isn't the race may stand on or near the
        /// asphalt. Every free-position prop must pass this check (fence-relative props are
        /// safe by construction).
        /// </summary>
        private static bool FarFromTrack(SkillCircuitSpline.Sample[] samples, Vector3 localPos, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < samples.Length; i += 4)
            {
                Vector3 d = samples[i].Center - localPos;
                d.y = 0f;
                if (d.sqrMagnitude < sq) return false;
            }
            return true;
        }

        /// <summary>
        /// Mid-distance buildings at varied heights bridging fence and horizon — every one
        /// checked against the track so NOTHING ever stands on the asphalt. (River retired.)
        /// </summary>
        private static void BuildSkylineBuildings(Transform trackRoot, SkillCircuitSpline.Sample[] samples)
        {
            GameObject Load(string n) =>
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + n + ".fbx");

            var midPool = new[] { Load("RQ_Tower_A"), Load("RQ_Tower_B"), Load("RQ_Tower_C"), Load("RQ_House") };
            if (midPool[0] == null || midPool[3] == null) return;
            int placed = 0;
            for (int i = 0; i < 40 && placed < 14; i++)
            {
                float a = (i * 37f + Hash(i, 94) % 20) * Mathf.Deg2Rad;
                float radius = 170f + Hash(i, 96) % 180;
                Vector3 pos = new Vector3(Mathf.Cos(a) * radius, -1f, Mathf.Sin(a) * radius);
                if (!FarFromTrack(samples, pos, 70f)) continue; // golden rule

                var variant = midPool[Hash(i, 95) % 4];
                var m = (GameObject)PrefabUtility.InstantiatePrefab(variant, trackRoot);
                m.name = $"Scenery_MidBuilding_{placed}";
                m.transform.localPosition = pos;
                m.transform.localRotation = Quaternion.Euler(0f, Hash(i, 97) % 360, 0f);
                bool house = variant.name.Contains("House");
                m.transform.localScale = Vector3.one * (house
                    ? 5f + Hash(i, 98) % 4
                    : 8f + Hash(i, 98) % 22);
                placed++;
            }
        }

        /// <summary>
        /// The anti-sterile pass: skid marks where players actually drift, dirt patches and
        /// grass tufts breaking the clean lawn, flower spots of color, work cones (some knocked
        /// over), and hue variation on the foliage — the hand-placed, lived-in look.
        /// </summary>
        private static void BuildOrganicClutter(Transform trackRoot,
            SkillCircuitSpline.Sample[] samples, float lap)
        {
            GameObject Load(string n) =>
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + n + ".fbx");

            // 1. Skid marks: short dark half-transparent strips through the sharp corners.
            var skidMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.05f, 0.05f, 0.06f, 0.45f)
            };
            skidMat.SetFloat("_Surface", 1f);
            skidMat.renderQueue = 2460;
            int skids = 0;
            const int step = 6;
            float lastAt = -100f;
            for (int i = step; i < samples.Length - step && skids < 30; i += step)
            {
                float turn = Vector3.SignedAngle(samples[i - step].Tangent, samples[i + step].Tangent, Vector3.up);
                float arc = samples[i + step].Distance - samples[i - step].Distance;
                if (arc < 1f || Mathf.Abs(turn / arc) < 0.9f) continue;
                if (samples[i].Distance - lastAt < 14f) continue;
                lastAt = samples[i].Distance;

                for (int m = 0; m < 2; m++)
                {
                    var mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    mark.name = $"Scenery_Skid_{skids}_{m}";
                    Object.DestroyImmediate(mark.GetComponent<Collider>());
                    mark.transform.SetParent(trackRoot, false);
                    var s = samples[Mathf.Clamp(i + m * 3 - 1, 0, samples.Length - 1)];
                    float lateral = (Hash(skids * 2 + m, 61) % 100) * 0.06f - 3f;
                    mark.transform.localPosition = s.Center + s.Right * lateral +
                        Vector3.up * (CleanStadiumTrackKit.RoadLift + 0.005f);
                    mark.transform.localRotation =
                        Quaternion.LookRotation(Vector3.down,
                            Quaternion.Euler(0f, (Hash(skids, 62) % 24) - 12f, 0f) * s.Tangent);
                    mark.transform.localScale = new Vector3(0.4f, 5f + (Hash(skids, 63) % 40) * 0.1f, 1f);
                    mark.GetComponent<MeshRenderer>().sharedMaterial = skidMat;
                }
                skids++;
            }

            // 2. Dirt patches: flattened dark blobs staining the lawn.
            var dirtMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.3f, 0.26f, 0.16f)
            };
            for (int i = 0; i < 18; i++)
            {
                var blob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                blob.name = $"Scenery_Dirt_{i}";
                Object.DestroyImmediate(blob.GetComponent<Collider>());
                blob.transform.SetParent(trackRoot, false);
                var s = SampleAt(samples, lap * ((i + 0.3f) / 18f));
                int side = Hash(i, 64) % 2 == 0 ? -1 : 1;
                float lateral = CleanStadiumTrackKit.KerbOuter + 1.5f + (Hash(i, 65) % 40) * 0.1f;
                blob.transform.localPosition = s.Center + s.Right * (side * lateral) + Vector3.up * 0.1f;
                blob.transform.localScale = new Vector3(
                    1.6f + (Hash(i, 66) % 30) * 0.1f, 0.06f, 2.2f + (Hash(i, 67) % 30) * 0.1f);
                blob.transform.localRotation = Quaternion.Euler(0f, Hash(i, 68) % 360, 0f);
                blob.GetComponent<MeshRenderer>().sharedMaterial = dirtMat;
            }

            // 3. Grass tufts + flower patches — organic speckle near the play area.
            var tuft = Load("RQ_GrassTuft");
            var flowers = Load("RQ_FlowerPatch");
            for (int i = 0; i < 60; i++)
            {
                var prefab = (i % 3 == 0 && flowers != null) ? flowers : tuft;
                if (prefab == null) break;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, trackRoot);
                g.name = $"Scenery_Tuft_{i}";
                var s = SampleAt(samples, lap * ((i + 0.5f) / 60f));
                int side = Hash(i, 71) % 2 == 0 ? -1 : 1;
                float lateral = CleanStadiumTrackKit.KerbOuter + 0.8f + (Hash(i, 72) % 55) * 0.1f;
                g.transform.localPosition = s.Center + s.Right * (side * lateral) + Vector3.up * 0.08f;
                g.transform.localRotation = Quaternion.Euler(0f, Hash(i, 73) % 360, 0f);
                g.transform.localScale = Vector3.one * (0.8f + (Hash(i, 74) % 70) * 0.01f);
            }

            // 4. Work cones near the kerbs — every third one knocked over. Racing is messy.
            var cone = Load("RQ_Cone");
            if (cone != null)
            {
                for (int i = 0; i < 10; i++)
                {
                    var c = (GameObject)PrefabUtility.InstantiatePrefab(cone, trackRoot);
                    c.name = $"Scenery_Cone_{i}";
                    var s = SampleAt(samples, lap * ((i + 0.7f) / 10f));
                    int side = Hash(i, 75) % 2 == 0 ? -1 : 1;
                    c.transform.localPosition = s.Center +
                        s.Right * (side * (CleanStadiumTrackKit.KerbOuter + 1f + (Hash(i, 76) % 15) * 0.1f)) +
                        Vector3.up * 0.08f;
                    bool tipped = i % 3 == 0;
                    c.transform.localRotation = tipped
                        ? Quaternion.Euler(90f, Hash(i, 77) % 360, 0f)
                        : Quaternion.Euler(0f, Hash(i, 77) % 360, 0f);
                }
            }

            // 5. Foliage hue variation: 3 leaf-tint variants shared across trees/bushes so the
            //    greenery reads hand-painted, not cloned (shared materials keep batching alive).
            // Greens + AUTUMN: a third of the foliage turns orange/gold/rust — painterly variety.
            var tints = new[]
            {
                new Color(0.2f, 0.55f, 0.22f), new Color(0.32f, 0.62f, 0.24f), new Color(0.26f, 0.5f, 0.32f),
                new Color(0.85f, 0.55f, 0.15f), new Color(0.9f, 0.72f, 0.2f), new Color(0.75f, 0.38f, 0.18f)
            };
            var tintMats = new Material[tints.Length];
            int idx = 0;
            foreach (Transform child in trackRoot)
            {
                if (!child.name.StartsWith("Scenery_Tree") && !child.name.StartsWith("Scenery_Bush"))
                    continue;
                var r = child.GetComponentInChildren<MeshRenderer>();
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null || !mats[m].name.Contains("Leaf")) continue;
                    int t = Hash(idx, 81) % tints.Length;
                    if (tintMats[t] == null)
                    {
                        tintMats[t] = new Material(mats[m]) { color = tints[t] };
                    }
                    mats[m] = tintMats[t];
                }
                r.sharedMaterials = mats;
                idx++;
            }

            // subtle LEAF MOTTLE texture — kills the flat "plastic" read without any
            // real cost (one shared 256px texture, tiled, same materials/batches)
            var mottle = EnsureLeafMottleTexture();
            if (mottle != null)
            {
                foreach (var tm in tintMats)
                {
                    if (tm == null) continue;
                    tm.mainTexture = mottle;
                    tm.mainTextureScale = new Vector2(3.5f, 3.5f);
                    tm.SetTexture("_BaseMap", mottle);
                }
            }

            BuildIndustrialAndParking(trackRoot, samples, lap);
        }

        /// <summary>
        /// Soft clumpy light/dark blotches — multiplies over the leaf tint so canopies
        /// read as MASSES OF LEAVES instead of smooth plastic balls.
        /// </summary>
        private static Texture2D EnsureLeafMottleTexture()
        {
            const string path = "Assets/_Project/Art/LeafMottle.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // two octaves of tileable-ish clumps + fine speckle
                float n = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.6f +
                          Mathf.PerlinNoise(x * 0.13f + 31f, y * 0.13f + 7f) * 0.4f;
                float v = 0.78f + 0.22f * n;                      // 0.78..1.0 — SUBTLE
                if (Mathf.PerlinNoise(x * 0.5f, y * 0.5f) > 0.72f) v -= 0.06f; // leaf speckle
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
        /// CHARACTER pass: an industrial zone (trucks lined up by the warehouses) and two
        /// public parking lots full of ordinary Kenney cars — the world reads inhabited.
        /// Everything far off-track, ground-snapped by raycast onto the meadow.
        /// </summary>
        private static void BuildIndustrialAndParking(Transform trackRoot,
            SkillCircuitSpline.Sample[] samples, float lap)
        {
            const string kdir = "Assets/_Project/Art/Models/Kenney/";
            string[] civilian = { "sedan", "suv", "taxi", "hatchback-sports", "police", "van", "delivery" };
            string[] industrial = { "truck", "truck-flat", "delivery", "van" };

            GameObject LoadK(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(kdir + n + ".fbx");
            if (LoadK("truck") == null)
            {
                Debug.LogWarning("[SCENERY] Kenney vehicles not imported yet — rerun 33 after import.");
                return;
            }

            void PlaceGrounded(GameObject prefab, string name, Vector3 localPos, float yaw, float scale)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, trackRoot);
                g.name = name;
                g.transform.localPosition = localPos;
                g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                g.transform.localScale = Vector3.one * scale;
                Vector3 world = trackRoot.TransformPoint(localPos);
                if (Physics.Raycast(world + Vector3.up * 300f, Vector3.down, out var hit, 900f,
                        ~0, QueryTriggerInteraction.Ignore))
                    g.transform.position = new Vector3(world.x, hit.point.y, world.z);
            }

            // INDUSTRIAL ZONE at 62% of the lap, far side: two neat truck rows
            var si = SampleAt(samples, lap * 0.62f);
            Vector3 baseInd = si.Center - si.Right * (CleanStadiumTrackKit.FenceOffset + 55f);
            for (int i = 0; i < 8; i++)
            {
                var prefab = LoadK(industrial[Hash(i, 91) % industrial.Length]);
                int row = i / 4, slot = i % 4;
                PlaceGrounded(prefab, $"Scenery_IndTruck_{i}",
                    baseInd - si.Right * (row * 9f) + si.Tangent * (slot * 7.5f - 11f),
                    (Hash(i, 92) % 14) - 7f + (row == 0 ? 0f : 180f), 2.1f);
            }

            // PARKING LOTS at 25% and 80%: grids of ordinary cars, slightly messy angles
            foreach (var (frac, tag) in new[] { (0.25f, "A"), (0.80f, "B") })
            {
                var sp = SampleAt(samples, lap * frac);
                int side = tag == "A" ? 1 : -1;
                Vector3 baseLot = sp.Center + sp.Right * (side * (CleanStadiumTrackKit.FenceOffset + 38f));
                for (int i = 0; i < 12; i++)
                {
                    var prefab = LoadK(civilian[Hash(i + (tag == "A" ? 0 : 50), 93) % civilian.Length]);
                    int row = i / 6, slot = i % 6;
                    PlaceGrounded(prefab, $"Scenery_Parked{tag}_{i}",
                        baseLot + sp.Right * (side * row * 6f) + sp.Tangent * (slot * 4.4f - 11f),
                        90f + (Hash(i, 94) % 16) - 8f + row * 180f, 1.7f);
                }
            }
        }

        /// <summary>
        /// Frame-filling depth pass (portrait play shows a LOT of world): tower crane with its
        /// jib over the road, race-control tower, ad billboards, a power-pole line with wires,
        /// big space-filling bushes — plus MOTION: horizon ring traffic and a banner plane.
        /// </summary>
        private static void BuildIndustrialAndMotion(Transform trackRoot,
            SkillCircuitSpline.Sample[] samples, float lap)
        {
            GameObject Load(string n) =>
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + n + ".fbx");

            var crane = Load("RQ_Crane");
            if (crane != null)
            {
                float[] craneFracs = { 0.3f, 0.66f };
                for (int ci = 0; ci < craneFracs.Length; ci++)
                {
                    var s = SampleAt(samples, lap * craneFracs[ci]);
                    int side = ci % 2 == 0 ? -1 : 1;
                    var c = (GameObject)PrefabUtility.InstantiatePrefab(crane, trackRoot);
                    c.name = $"Scenery_Crane_{ci}";
                    // Mast outside the fence, scaled so the jib reaches OVER the asphalt.
                    c.transform.localPosition = s.Center + s.Right * (side * (CleanStadiumTrackKit.FenceOffset + 2f));
                    c.transform.localRotation = side < 0
                        ? Quaternion.LookRotation(s.Tangent, Vector3.up)
                        : Quaternion.LookRotation(-s.Tangent, Vector3.up);
                    c.transform.localScale = Vector3.one * (1.3f - ci * 0.15f);
                }

                // Industrial yard: three simple warehouses near the second crane.
                var wallMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                { color = new Color(0.72f, 0.74f, 0.78f) };
                var roofMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                { color = new Color(0.35f, 0.42f, 0.55f) };
                var sw = SampleAt(samples, lap * 0.66f);
                for (int wi = 0; wi < 3; wi++)
                {
                    var wh = new GameObject($"Scenery_Warehouse_{wi}");
                    wh.transform.SetParent(trackRoot, false);
                    wh.transform.localPosition = sw.Center +
                        sw.Right * (CleanStadiumTrackKit.FenceOffset + 22f + wi * 3f) +
                        sw.Tangent * (wi * 22f - 22f);
                    wh.transform.localRotation = Quaternion.LookRotation(sw.Tangent, Vector3.up);
                    var hall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(hall.GetComponent<Collider>());
                    hall.transform.SetParent(wh.transform, false);
                    hall.transform.localScale = new Vector3(12f, 7f, 18f);
                    hall.transform.localPosition = Vector3.up * 3.5f;
                    hall.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
                    var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(roof.GetComponent<Collider>());
                    roof.transform.SetParent(wh.transform, false);
                    roof.transform.localScale = new Vector3(12.6f, 0.5f, 18.6f);
                    roof.transform.localPosition = Vector3.up * 7.2f;
                    roof.GetComponent<MeshRenderer>().sharedMaterial = roofMat;
                }
            }

            var tower = Load("RQ_ControlTower");
            if (tower != null)
            {
                var s = SampleAt(samples, lap * 0.985f);
                var t = (GameObject)PrefabUtility.InstantiatePrefab(tower, trackRoot);
                t.name = "Scenery_ControlTower";
                t.transform.localPosition = s.Center + s.Right * (CleanStadiumTrackKit.FenceOffset + 9f);
                t.transform.localRotation = Quaternion.LookRotation(-s.Right, Vector3.up);
            }

            var billboard = Load("RQ_Billboard");
            if (billboard != null)
            {
                float[] fracs = { 0.12f, 0.35f, 0.6f, 0.88f };
                for (int i = 0; i < fracs.Length; i++)
                {
                    var s = SampleAt(samples, lap * fracs[i]);
                    int side = i % 2 == 0 ? 1 : -1;
                    var b = (GameObject)PrefabUtility.InstantiatePrefab(billboard, trackRoot);
                    b.name = $"Scenery_Billboard_{i}";
                    b.transform.localPosition = s.Center + s.Right * (side * (CleanStadiumTrackKit.FenceOffset + 6f));
                    // Panel face is local -Z: looking AWAY from the track turns the ad toward it.
                    b.transform.localRotation = Quaternion.LookRotation(s.Right * side, Vector3.up);
                }
            }

            // POWER POLES REMOVED (Boaz: visual clutter). Asset stays on disk.
            GameObject pole = null;
            if (pole != null)
            {
                Vector3 prevTop = Vector3.zero;
                var wireMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.08f, 0.08f, 0.1f)
                };
                for (int i = 0; i < 8; i++)
                {
                    var s = SampleAt(samples, lap * (0.6f + i * 0.022f));
                    var p = (GameObject)PrefabUtility.InstantiatePrefab(pole, trackRoot);
                    p.name = $"Scenery_PowerPole_{i}";
                    p.transform.localPosition = s.Center - s.Right * (CleanStadiumTrackKit.FenceOffset + 13f);
                    p.transform.localRotation = Quaternion.LookRotation(s.Tangent, Vector3.up);
                    Vector3 top = p.transform.localPosition + Vector3.up * 7.2f;
                    if (i > 0)
                    {
                        var wire = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wire.name = $"Scenery_PowerWire_{i}";
                        Object.DestroyImmediate(wire.GetComponent<Collider>());
                        wire.transform.SetParent(trackRoot, false);
                        Vector3 mid = (prevTop + top) * 0.5f + Vector3.down * 0.35f; // sag
                        wire.transform.localPosition = mid;
                        wire.transform.localRotation = Quaternion.LookRotation((top - prevTop).normalized, Vector3.up);
                        wire.transform.localScale = new Vector3(0.04f, 0.04f, Vector3.Distance(prevTop, top));
                        wire.GetComponent<MeshRenderer>().sharedMaterial = wireMat;
                    }
                    prevTop = top;
                }
            }

            var bigBush = Load("RQ_BushBig");
            if (bigBush != null)
            {
                for (int i = 0; i < 14; i++)
                {
                    float frac = (i + 0.5f) / 14f;
                    var s = SampleAt(samples, lap * frac);
                    int side = Hash(i, 51) % 2 == 0 ? -1 : 1;
                    var b = (GameObject)PrefabUtility.InstantiatePrefab(bigBush, trackRoot);
                    b.name = $"Scenery_BushBig_{i}";
                    b.transform.localPosition = s.Center +
                        s.Right * (side * (CleanStadiumTrackKit.FenceOffset + 6f + (Hash(i, 52) % 80) * 0.1f));
                    b.transform.localRotation = Quaternion.Euler(0f, Hash(i, 53) % 360, 0f);
                    b.transform.localScale = Vector3.one * (2f + (Hash(i, 54) % 12) * 0.1f);
                }
            }

            // Motion in the frame: ring traffic on the horizon + a banner plane overhead.
            var traffic = new GameObject("Scenery_HorizonTraffic");
            traffic.transform.SetParent(trackRoot, false);
            traffic.AddComponent<RacingProject.Environment.HorizonTraffic>();

            var plane = Load("RQ_Plane");
            if (plane != null)
            {
                for (int pi = 0; pi < 2; pi++)
                {
                    var pl = (GameObject)PrefabUtility.InstantiatePrefab(plane, trackRoot);
                    pl.name = $"Scenery_BannerPlane_{pi}";
                    var flyer = pl.AddComponent<RacingProject.Environment.SkyPlaneFlyer>();
                    var fso = new SerializedObject(flyer);
                    fso.FindProperty("_radius").floatValue = 300f + pi * 130f;
                    fso.FindProperty("_height").floatValue = 68f + pi * 22f;
                    fso.FindProperty("_degPerSec").floatValue = pi == 0 ? 4.5f : -3.2f; // opposite ways
                    fso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            BuildCrowd(trackRoot, samples, lap);

            // 5. Trees — deterministic pseudo-random ring outside the fence, both sides.
            var tree = Load("RQ_Tree");
            if (tree == null) return;
            for (int i = 0; i < TreeCount; i++)
            {
                float frac = (i + 0.5f) / TreeCount;
                if (frac < 0.09f) continue;                    // keep the start area clean
                if (Mathf.Abs(frac - 0.05f) < 0.04f) continue; // grandstand zone

                var s = SampleAt(samples, lap * frac);
                int side = Hash(i, 1) % 2 == 0 ? -1 : 1;
                // Depth bands: near hedge (8-20m), mid grove (25-60m), far woods (70-140m).
                int band = i % 3;
                float lateral = CleanStadiumTrackKit.FenceOffset + band switch
                {
                    0 => 8f + (Hash(i, 2) % 120) * 0.1f,
                    1 => 25f + (Hash(i, 2) % 350) * 0.1f,
                    _ => 70f + (Hash(i, 2) % 700) * 0.1f
                };
                float scale = 0.8f + (Hash(i, 3) % 60) * 0.01f + band * 0.25f; // far trees bigger

                var t = (GameObject)PrefabUtility.InstantiatePrefab(tree, trackRoot);
                t.name = $"Scenery_Tree_{i}";
                // Pivot is the trunk center, 1.2 (x scale) above the base.
                t.transform.localPosition = s.Center + s.Right * (side * lateral) +
                    Vector3.up * (1.2f * scale - 0.1f);
                t.transform.localRotation = Quaternion.Euler(0f, Hash(i, 4) % 360, 0f);
                t.transform.localScale = Vector3.one * scale;
            }
        }

        private static readonly Color[] ShirtPalette =
        {
            new Color(0.9f, 0.25f, 0.2f), new Color(0.98f, 0.8f, 0.2f), new Color(0.25f, 0.55f, 0.95f),
            new Color(0.4f, 0.8f, 0.35f), new Color(0.95f, 0.5f, 0.15f), new Color(0.8f, 0.35f, 0.75f),
            new Color(0.95f, 0.95f, 0.95f), new Color(0.2f, 0.75f, 0.75f)
        };

        /// <summary>Clusters of cheering minifigs along the margins, always facing the track.</summary>
        private static void BuildCrowd(Transform trackRoot, SkillCircuitSpline.Sample[] samples, float lap)
        {
            var fans = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Fan_Clap.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Fan_Photo.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Fan_Cheer.fbx"),
                AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Fan_Wave.fbx")
            };
            foreach (var f in fans)
                if (f == null)
                {
                    Debug.LogWarning("[SCENERY] Fan FBX not imported yet — crowd skipped this build.");
                    return;
                }

            const int clusters = 40;
            int person = 0;
            for (int k = 0; k < clusters; k++)
            {
                float frac = (k + 0.5f) / clusters;
                if (frac < 0.03f || frac > 0.97f) continue; // keep the gantry area clear
                var s = SampleAt(samples, lap * frac);
                int side = Hash(k, 21) % 2 == 0 ? -1 : 1;
                int groupSize = 3 + Hash(k, 22) % 4;

                for (int p = 0; p < groupSize; p++)
                {
                    person++;
                    float lateral = CleanStadiumTrackKit.FenceOffset + 2.2f + (Hash(person, 23) % 35) * 0.1f;
                    float along = (Hash(person, 24) % 50) * 0.06f - 1.5f;
                    var variant = fans[Hash(person, 25) % fans.Length];

                    var fan = (GameObject)PrefabUtility.InstantiatePrefab(variant, trackRoot);
                    fan.name = $"Scenery_Fan_{person}";
                    fan.transform.localPosition = s.Center + s.Right * (side * lateral) +
                        s.Tangent * along;
                    // Face the track with a personal ±20° twist.
                    Vector3 toTrack = -s.Right * side;
                    fan.transform.localRotation =
                        Quaternion.LookRotation(toTrack, Vector3.up) *
                        Quaternion.Euler(0f, Hash(person, 26) % 40 - 20f, 0f);
                    fan.transform.localScale = Vector3.one * (0.92f + (Hash(person, 27) % 16) * 0.01f);

                    var spectator = fan.AddComponent<RacingProject.Environment.CrowdSpectator>();
                    bool photographer = variant.name.Contains("Photo");
                    spectator.Configure(
                        ShirtPalette[Hash(person, 28) % ShirtPalette.Length],
                        Hash(person, 29) % 628 * 0.01f,
                        photographer ? 0.35f : 1f); // photographers hold steadier
                }
            }
        }

        /// <summary>
        /// Finds the sharpest corners by heading change per meter and lines the OUTSIDE of
        /// each with tire-stack barriers — kart-track corner protection where you'd crash.
        /// </summary>
        private static void BuildTireStacks(Transform trackRoot, SkillCircuitSpline.Sample[] samples,
            GameObject stack)
        {
            int placed = 0;
            float lastPlacedDistance = -100f;
            const int step = 6;
            for (int i = step; i < samples.Length - step && placed < 18; i += step)
            {
                float turn = Vector3.SignedAngle(samples[i - step].Tangent, samples[i + step].Tangent, Vector3.up);
                float arc = samples[i + step].Distance - samples[i - step].Distance;
                if (arc < 1f) continue;
                float degPerMeter = turn / arc;
                if (Mathf.Abs(degPerMeter) < 1.1f) continue;                       // not a real corner
                if (samples[i].Distance - lastPlacedDistance < 30f) continue;      // spread them out
                lastPlacedDistance = samples[i].Distance;

                int outside = degPerMeter > 0f ? -1 : 1; // turning right → outside is the left
                for (int k = -1; k <= 1; k++)
                {
                    int idx = Mathf.Clamp(i + k * 4, 0, samples.Length - 1);
                    var s = samples[idx];
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(stack, trackRoot);
                    t.name = $"Scenery_TireStack_{placed}_{k + 1}";
                    t.transform.localPosition = s.Center +
                        s.Right * (outside * (CleanStadiumTrackKit.KerbOuter + 2.5f));
                    t.transform.localRotation = Quaternion.LookRotation(s.Tangent, Vector3.up);
                }
                placed++;
            }
        }

        private static SkillCircuitSpline.Sample SampleAt(SkillCircuitSpline.Sample[] samples, float distance)
        {
            for (int j = 0; j < samples.Length; j++)
                if (samples[j].Distance >= distance)
                    return samples[j];
            return samples[samples.Length - 1];
        }

        // Small deterministic hash so tree placement never changes between rebuilds.
        private static int Hash(int i, int salt)
        {
            unchecked
            {
                int h = i * 374761393 + salt * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return Mathf.Abs(h ^ (h >> 16));
            }
        }
    }
}
