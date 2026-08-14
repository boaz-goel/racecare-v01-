using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Environment;
using RacingProject.Track;
using RacingProject.UI;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Forest Skill Circuit v4 — Mountain Descent Adventure: summit start, wide drift road,
    /// switchbacks down to valley, climb back to peak (research.md §4.1, design-feel.md).
    /// </summary>
    public static class ForestSkillCircuitBuilder
    {
        private const string TrackRootName = "Track_ForestSkill";
        private const string LegacyTrackName = "Track_TestDrive";

        // CEI tuned for _Tuning_RealisticControl (maxSpeed 83.33 m/s / 300 km/h).
        private const float MaxCeilSpeed = 83.33f;
        private const float LateralGripG = 0.92f;
        private const int SamplesPerSegment = 36;
        private const float RoadWidth = 32f;
        private const float MinCornerRadius = 48f;
        private const int ControlPointSmoothPasses = 3;
        private const float ShoulderWidth = 4.5f;
        private const float RumbleWidth = 2f;
        private const float BarrierWidth = 0.45f;
        private const float BarrierHeight = 1.55f;
        private const float SurfaceLift = 0.05f;
        private const float StripOverlap = 1.06f;

        private static float RoadHalfWidth => RoadWidth * 0.5f;
        private static float FullPavedHalfWidth => RoadHalfWidth + ShoulderWidth + RumbleWidth;
        private static float OuterBarrierOffset => RoadHalfWidth + ShoulderWidth + RumbleWidth + BarrierWidth * 0.5f;

        // Runoff speed caps (arcade bleed — up to ~40% on rumble, symmetric L/R).
        private const float RunoffSpeedMul = 0.88f;
        private const float RunoffGripMul = 0.94f;
        private const float RumbleSpeedMul = 0.62f;
        private const float RumbleGripMul = 0.86f;

        /// <summary>Summit → switchback descent → valley drift straights → gentle climb back to peak.</summary>
        private static readonly Vector3[] ForestControlPoints =
        {
            new Vector3(0f, 100f, 0f),        // start/finish — flattened summit
            new Vector3(32f, 98f, 105f),      // launch straight off the peak
            new Vector3(-20f, 90f, 220f),     // first drop-in
            new Vector3(-105f, 74f, 295f),    // switchback 1
            new Vector3(-215f, 56f, 265f),    // traverse ridge
            new Vector3(-305f, 40f, 165f),    // long descending sweeper (drift)
            new Vector3(-330f, 26f, 45f),     // mid-mountain esses
            new Vector3(-275f, 14f, -75f),    // tightening descent
            new Vector3(-165f, 6f, -175f),     // valley approach
            new Vector3(-35f, 3f, -230f),     // wide valley straight (drift)
            new Vector3(120f, 4f, -210f),     // valley speed run
            new Vector3(265f, 8f, -120f),     // valley sweeper
            new Vector3(330f, 16f, 10f),      // climb entry
            new Vector3(275f, 32f, 85f),       // wide climb sweeper (no sharp switchback)
            new Vector3(175f, 52f, 100f),     // forest climb arc
            new Vector3(75f, 78f, 55f),       // ridge approach
            new Vector3(10f, 99f, 6f),        // summit straight — smooth loop close
        };

        /// <summary>Menu: Tools/RacingProject/Build Forest Skill Circuit (declared in TestDriveTrackBuilder).</summary>
        public static void BuildForestSkillCircuit() => BuildInternal();

        /// <summary>Called from TestDriveTrackBuilder menu alias.</summary>
        public static void BuildAsHandlingTestTrack() => BuildInternal();

        public static SkillCircuitSpline.Sample[] GetForestSamples() => BuildForestSamples();

        public static float RoadWidthMeters => RoadWidth;
        public static float SurfaceLiftMeters => SurfaceLift;

        /// <summary>Road, runoff, barriers, checkpoints — no skill markers.</summary>
        public static GameObject BuildCoreTrackGeometry(string rootName, SkillCircuitSpline.Sample[] samples,
            bool forestDecor = true)
        {
            int n = SkillCircuitSpline.MeshSampleCount(samples);
            bool closed = SkillCircuitSpline.IsClosedLoop(samples);
            var parent = new GameObject(rootName);
            var asphaltMat = CreateArcadeAsphaltMaterial();
            var dirtMat = CreateDirtMaterial();
            var rumbleRed = CreateRumbleMaterial(new Color(0.92f, 0.22f, 0.18f));
            var rumbleWhite = CreateRumbleMaterial(new Color(0.95f, 0.94f, 0.9f));
            var edgeMat = CreateArcadeEdgeMaterial();

            BuildRoadStrip(parent.transform, "Road", samples, n, RoadWidth, SurfaceLift, asphaltMat, null, 0f, 0f, closed);
            BuildUnifiedTrackCollision(parent.transform, samples, n, closed);
            BuildCenterLine(parent.transform, samples, n, SurfaceLift + 0.02f, closed);
            BuildArcadeEdgeLines(parent.transform, samples, n, SurfaceLift + 0.018f, edgeMat, closed);
            BuildSymmetricRunoffVisuals(parent.transform, samples, n, dirtMat, rumbleRed, rumbleWhite, closed);

            float fenceOff = OuterBarrierOffset;
            BuildWoodenGuardrail(parent.transform, "Fence_Left", samples, n, fenceOff, -1f);
            BuildWoodenGuardrail(parent.transform, "Fence_Right", samples, n, fenceOff, 1f);

            BuildBarrierPhysics(parent.transform, samples, n);
            BuildFallSafetySkirt(parent.transform, samples, n, closed);

            if (forestDecor)
            {
                BuildForestTrees(parent.transform, samples, n, fenceOff + 3f);
                BuildCeilSpeedSigns(parent.transform, samples);
                CreateForestPad(parent.transform);
            }

            CreateCheckpoints(parent.transform, samples);
            BakePathWaypoints(parent, samples);
            return parent;
        }

        public static void BakePathWaypoints(GameObject trackRoot, SkillCircuitSpline.Sample[] samples)
        {
            var wp = trackRoot.GetComponent<TrackPathWaypoints>();
            if (wp == null) wp = trackRoot.AddComponent<TrackPathWaypoints>();
            wp.SetFromSamples(samples, stride: 4);
            EditorUtility.SetDirty(wp);
        }

        public static void FinalizeTrackAndPlayer(GameObject trackRoot, SkillCircuitSpline.Sample[] samples)
        {
            WireLapTracker(trackRoot);
            DisableLegacyCheckpoints(trackRoot);
            EnsureEncouragementHud();
            PlacePlayerCar(samples);
            RealisticControlApplier.ApplyToScene();
        }

        private static void BuildInternal()
        {
            TrackSceneCleanup.DestroyAll(TrackRootName);
            TrackSceneCleanup.DestroyAll(LegacyTrackName);
            TrackSceneCleanup.SetAllActive("Track_DriftTest", false);
            TrackSceneCleanup.SetAllActive("Track_Experiment_CasualKart", false);

            var oval = GameObject.Find("Track_Oval");
            if (oval != null) oval.SetActive(false);
            var ground = GameObject.Find("Ground");
            if (ground != null) ground.SetActive(false);

            var samples = BuildForestSamples();
            LogCeilSpeedProfile(samples);

            var parent = BuildCoreTrackGeometry(TrackRootName, samples, forestDecor: true);
            CreateSkillSectionMarkers(parent.transform, samples);
            CreateSkillZones(parent.transform, samples);
            CreateBoostAndDriftHighlights(parent.transform, samples);
            BuildSummitStartBanner(parent.transform, samples);
            FinalizeTrackAndPlayer(parent, samples);
            ForestRaceSetupBuilder.SetupBotOpponentAndRaceHud(parent, samples);

            EditorSceneManager.MarkSceneDirty(parent.scene);
            EditorSceneManager.SaveScene(parent.scene);
            float lapM = samples[samples.Length - 1].Distance;
            CartoonSkyEnvironment.EnsureInScene(new Vector3(40f, 0f, 35f));
            Debug.Log($"[TRACK] Mountain Descent Circuit built — lap ~{lapM:F0}m, wide drift road (W={RoadWidth}m), summit→valley adventure.");
        }

        private readonly struct SlowdownProfile
        {
            public readonly float Bleed, Scale, PlantG;
            public SlowdownProfile(float bleed, float scale, float plantG)
            {
                Bleed = bleed; Scale = scale; PlantG = plantG;
            }
        }

        private static void LogCeilSpeedProfile(SkillCircuitSpline.Sample[] samples)
        {
            float minR = float.MaxValue;
            float minCeil = float.MaxValue;
            int minIdx = 0;
            for (int i = 0; i < samples.Length - 1; i++)
            {
                if (samples[i].Radius < minR && samples[i].Radius > 5f) { minR = samples[i].Radius; minIdx = i; }
                if (samples[i].CeilSpeed < minCeil) minCeil = samples[i].CeilSpeed;
            }
            Debug.Log($"[TRACK CEI] Tightest R≈{minR:F0}m (idx {minIdx}) → ceil {samples[minIdx].CeilSpeed:F1} m/s ({samples[minIdx].CeilSpeed * 3.6f:F0} km/h)");
        }

        private static Material CreateArcadeAsphaltMaterial()
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.28f, 0.3f, 0.34f)
            };
            mat.SetFloat("_Smoothness", 0.32f);
            return mat;
        }

        private static Material CreateArcadeEdgeMaterial()
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.55f, 0.92f, 1f)
            };
            mat.SetFloat("_Smoothness", 0.65f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.12f, 0.35f, 0.42f));
            return mat;
        }

        private static Material CreateWornAsphaltMaterial() => CreateArcadeAsphaltMaterial();

        private static Material CreateDirtMaterial()
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.48f, 0.4f, 0.28f)
            };
            mat.SetFloat("_Smoothness", 0.12f);
            return MakeDoubleSided(mat);
        }

        private static Material CreateRumbleMaterial(Color c)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            mat.SetFloat("_Smoothness", 0.06f);
            return MakeDoubleSided(mat);
        }

        private static Material MakeDoubleSided(Material mat)
        {
            mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            return mat;
        }

        /// <summary>Brown shoulder + red/white rumble + kerb wall — mirrored on both road edges.</summary>
        private static void BuildSymmetricRunoffVisuals(Transform parent, SkillCircuitSpline.Sample[] samples,
            int count, Material dirtMat, Material rumbleRed, Material rumbleWhite, bool closedLoop = false)
        {
            BuildRoadStrip(parent, "Shoulder_Left", samples, count, ShoulderWidth, SurfaceLift, dirtMat,
                null, -1f, RoadHalfWidth, closedLoop);
            BuildRoadStrip(parent, "Shoulder_Right", samples, count, ShoulderWidth, SurfaceLift, dirtMat,
                null, 1f, RoadHalfWidth, closedLoop);

            float rumbleInner = RoadHalfWidth + ShoulderWidth;
            BuildContinuousRumble(parent, "Rumble_Left", samples, count, rumbleRed, rumbleWhite, -1f, rumbleInner, closedLoop);
            BuildContinuousRumble(parent, "Rumble_Right", samples, count, rumbleRed, rumbleWhite, 1f, rumbleInner, closedLoop);

            BuildRumbleBarrierWall(parent, "BarrierWall_Left", samples, count, rumbleRed, rumbleWhite, -1f, closedLoop);
            BuildRumbleBarrierWall(parent, "BarrierWall_Right", samples, count, rumbleRed, rumbleWhite, 1f, closedLoop);
        }

        /// <summary>Per-segment rumble — no gaps (old chunk strips left holes at corners).</summary>
        private static void BuildContinuousRumble(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            int count, Material red, Material white, float side, float innerEdge, bool closedLoop = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            int segments = closedLoop ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                int next = closedLoop ? (i + 1) % count : i + 1;
                var seg = new[] { samples[i], samples[next] };
                bool isRed = i % 2 == 0;
                BuildRoadStrip(root.transform, $"Seg_{i}", seg, 2, RumbleWidth, SurfaceLift,
                    isRed ? red : white, null, side, innerEdge);
            }
        }

        private const float RumbleWallHeight = 0.68f;
        private const float RumbleWallThickness = 0.16f;

        /// <summary>Low red/white kerb — one panel per road segment for smooth alignment.</summary>
        private static void BuildRumbleBarrierWall(Transform parent, string name,
            SkillCircuitSpline.Sample[] samples, int count, Material red, Material white, float side, bool closedLoop = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            float offset = RoadHalfWidth + ShoulderWidth + RumbleWidth - RumbleWallThickness * 0.5f;
            int segments = closedLoop ? count : count - 1;

            for (int i = 0; i < segments; i++)
            {
                int next = closedLoop ? (i + 1) % count : i + 1;
                var a = samples[i];
                var b = samples[next];
                Vector3 up = BlendSampleUp(samples, i, count, closedLoop);
                Vector3 fwd = BlendSegmentForward(samples, i, count, closedLoop);
                if (fwd.sqrMagnitude < 0.01f) continue;

                Vector3 pa = SurfacePoint(a, up, side * offset);
                Vector3 pb = SurfacePoint(b, up, side * offset);
                float len = Vector3.Distance(pa, pb);
                if (len < 0.05f) continue;

                Vector3 mid = (pa + pb) * 0.5f + up * (RumbleWallHeight * 0.5f);

                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = $"Panel_{i}";
                panel.transform.SetParent(root.transform, false);
                panel.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up));
                panel.transform.localScale = new Vector3(RumbleWallThickness, RumbleWallHeight, len * StripOverlap);
                panel.GetComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? red : white;
                Object.DestroyImmediate(panel.GetComponent<Collider>());
            }
        }

        [MenuItem(RacingProjectMenuOrder.Root + "98 Legacy/22 · Rebuild Forest Runoff Visuals", priority = RacingProjectMenuOrder.LegacyRoot + 10)]
        public static void RebuildForestRunoffVisuals()
        {
            var track = GameObject.Find(TrackRootName);
            if (track == null)
            {
                Debug.LogError("[CORE] Track_ForestSkill not found — build the forest circuit first.");
                return;
            }

            foreach (var childName in new[]
            {
                "Shoulder_Left", "Shoulder_Right", "Rumble_Left", "Rumble_Right",
                "BarrierWall_Left", "BarrierWall_Right",
                "Shoulder_Left_Triggers", "Shoulder_Right_Triggers"
            })
                DestroyPhysicsChild(track.transform, childName);

            var samples = BuildForestSamples();
            var dirtMat = CreateDirtMaterial();
            var rumbleRed = CreateRumbleMaterial(new Color(0.75f, 0.18f, 0.12f));
            var rumbleWhite = CreateRumbleMaterial(new Color(0.88f, 0.86f, 0.8f));
            BuildSymmetricRunoffVisuals(track.transform, samples, samples.Length, dirtMat, rumbleRed, rumbleWhite);
            RebuildForestTrackPhysics();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[CORE] Forest runoff visuals rebuilt — brown shoulder + red/white rumble on BOTH road sides.");
        }

        private static SkillCircuitSpline.Sample[] BuildForestSamples()
        {
            var smoothed = SkillCircuitSpline.SmoothControlPoints(ForestControlPoints, ControlPointSmoothPasses, true);
            var samples = SkillCircuitSpline.Build(smoothed, SamplesPerSegment, true,
                LateralGripG, MaxCeilSpeed, bankStrength: 0.72f, minCornerRadius: MinCornerRadius);
            LogTrackValidation(samples, "Forest");
            return samples;
        }

        internal static void LogTrackValidation(SkillCircuitSpline.Sample[] samples, string trackName)
        {
            var v = SkillCircuitSpline.ValidateSamples(samples, true);
            if (v.Ok)
            {
                Debug.Log($"[TRACK] {trackName} validation OK — worst step turn {v.WorstTurnDeg:F1}° @ idx {v.WorstTurnIndex}.");
                return;
            }

            Debug.LogWarning(
                $"[TRACK] {trackName} validation issues — flipped frames: {v.FlippedFrames}, " +
                $"sharp steps: {v.SharpTurns}, worst turn {v.WorstTurnDeg:F1}° @ idx {v.WorstTurnIndex}. " +
                "Mesh may fold; simplify control points in that region.");
        }

        private static void BuildRoadStrip(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            int count, float stripWidth, float lift, Material mat, SlowdownProfile? slowdown, float side, float roadHalfWidth,
            bool closedLoop = false)
        {
            int vertCount = count * 2;
            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            int segmentCount = closedLoop ? count : count - 1;
            var triangles = new List<int>(segmentCount * 6);

            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                Vector3 c = s.Center + s.Up * lift;
                int v = i * 2;
                if (side != 0f)
                {
                    float inner = roadHalfWidth;
                    float innerOff = side < 0f ? -inner : inner;
                    float outerOff = side < 0f ? -(inner + stripWidth) : (inner + stripWidth);
                    vertices[v] = c + s.Right * innerOff;
                    vertices[v + 1] = c + s.Right * outerOff;
                }
                else
                {
                    Vector3 half = s.Right * (stripWidth * 0.5f);
                    vertices[v] = c - half;
                    vertices[v + 1] = c + half;
                }
                normals[v] = s.Up;
                normals[v + 1] = s.Up;
                float u = s.Distance * 0.04f;
                uvs[v] = new Vector2(0f, u);
                uvs[v + 1] = new Vector2(1f, u);
            }

            FillStripTrianglesSafe(triangles, vertices, count, side < 0f, closedLoop);
            var mesh = CreateMesh(name + "Mesh", vertices, normals, uvs, triangles.ToArray());
            var go = CreateMeshObject(parent, name, mesh, mat);

            if (slowdown.HasValue && side != 0f)
                BuildShoulderBoxTriggers(go.transform, samples, count, stripWidth, lift, side, roadHalfWidth, slowdown.Value);
        }

        /// <summary>Box triggers along shoulder — Unity does not support concave mesh triggers.</summary>
        private static void BuildShoulderBoxTriggers(Transform visualStrip, SkillCircuitSpline.Sample[] samples,
            int count, float stripWidth, float lift, float side, float roadHalfWidth, SlowdownProfile slowdown)
        {
            var triggerRoot = new GameObject(visualStrip.name + "_Triggers");
            triggerRoot.transform.SetParent(visualStrip.parent, false);

            float midOffset = side < 0f ? -(roadHalfWidth + stripWidth * 0.5f) : (roadHalfWidth + stripWidth * 0.5f);

            for (int i = 0; i < count - 1; i++)
            {
                var a = samples[i];
                var b = samples[i + 1];
                Vector3 pa = a.Center + a.Up * lift + a.Right * midOffset;
                Vector3 pb = b.Center + b.Up * lift + b.Right * midOffset;
                float len = Vector3.Distance(pa, pb);
                if (len < 0.05f) continue;

                Vector3 mid = (pa + pb) * 0.5f;
                Vector3 fwd = (pb - pa).normalized;

                var seg = new GameObject($"Seg_{i}");
                seg.transform.SetParent(triggerRoot.transform, false);
                seg.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, a.Up));

                var box = seg.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(stripWidth, 1f, len * 1.02f);

                var slow = seg.AddComponent<TrackShoulderSlowdown>();
                var so = new SerializedObject(slow);
                so.FindProperty("_speedBleedPerSecond").floatValue = slowdown.Bleed;
                so.FindProperty("_speedScalePerStep").floatValue = slowdown.Scale;
                so.FindProperty("_plantingForceG").floatValue = slowdown.PlantG;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildAlternatingRumble(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            int count, Material red, Material white, float side, float innerEdge)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            const int segLen = 6;
            for (int start = 0; start < count - 1; start += segLen)
            {
                int end = Mathf.Min(start + segLen, count - 1);
                if (end - start < 2) break;
                var sub = new SkillCircuitSpline.Sample[end - start + 1];
                for (int i = 0; i < sub.Length; i++) sub[i] = samples[start + i];
                bool isRed = (start / segLen) % 2 == 0;
                BuildRoadStrip(root.transform, $"Strip_{start}", sub, sub.Length, RumbleWidth, SurfaceLift,
                    isRed ? red : white, null, side, innerEdge);
            }
        }

        private static void BuildRoadMeshCollider(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            int count, float roadWidth)
        {
            int vertCount = count * 2;
            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var triangles = new int[(count - 1) * 6];

            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                Vector3 c = s.Center + s.Up * SurfaceLift;
                int v = i * 2;
                Vector3 half = s.Right * (roadWidth * 0.5f);
                vertices[v] = c - half;
                vertices[v + 1] = c + half;
                normals[v] = s.Up;
                normals[v + 1] = s.Up;
            }

            FillStripTriangles(triangles, count);
            var mesh = CreateMesh(name + "Mesh", vertices, normals, null, triangles);

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0) root.layer = trackLayer;
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var collider = root.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = false;
        }

        private const float CheckpointGateHeightAboveRoad = 1.5f;

        /// <summary>Replaces segmented box runoff with one mesh snapped to road+shoulder+rumble.</summary>
        [MenuItem(RacingProjectMenuOrder.Root + "98 Legacy/21 · Rebuild Forest Track Physics", priority = RacingProjectMenuOrder.LegacyRoot + 9)]
        public static void RebuildForestTrackPhysics()
        {
            var track = GameObject.Find(TrackRootName);
            if (track == null)
            {
                Debug.LogError("[CORE] Track_ForestSkill not found — build the forest circuit first.");
                return;
            }

            DestroyPhysicsChild(track.transform, "RoadPhysics");
            DestroyPhysicsChild(track.transform, "RunoffPhysics");
            DestroyPhysicsChild(track.transform, "BarrierPhysics");
            DestroyPhysicsChild(track.transform, "FallSafetySkirt");
            DestroyLegacyShoulderTriggers(track.transform);

            var samples = BuildForestSamples();
            BuildUnifiedTrackCollision(track.transform, samples, samples.Length);
            BuildBarrierPhysics(track.transform, samples, samples.Length);
            BuildFallSafetySkirt(track.transform, samples, samples.Length);
            DisableForestFloorCollider(track.transform);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[CORE] Forest track physics rebuilt — unified surface + barriers + fall skirt.");
        }

        private static void DestroyPhysicsChild(Transform parent, string childName)
        {
            var old = parent.Find(childName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        private static void DestroyLegacyShoulderTriggers(Transform track)
        {
            foreach (var name in new[] { "Shoulder_Left_Triggers", "Shoulder_Right_Triggers" })
            {
                var t = track.Find(name);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
        }

        private static void DisableForestFloorCollider(Transform track)
        {
            var floor = track.Find("ForestFloor");
            if (floor == null) return;
            var col = floor.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }

        public static void EnsureRoadMeshPhysics(GameObject trackRoot)
        {
            if (trackRoot == null) return;
            var samples = BuildForestSamples();
            DestroyPhysicsChild(trackRoot.transform, "RoadPhysics");
            DestroyPhysicsChild(trackRoot.transform, "RunoffPhysics");
            BuildUnifiedTrackCollision(trackRoot.transform, samples, samples.Length);
        }

        private static Vector3 SurfacePoint(SkillCircuitSpline.Sample s, Vector3 up, float lateralOffset) =>
            s.Center + up * SurfaceLift + s.Right * lateralOffset;

        /// <summary>One continuous mesh collider: asphalt + shoulders + rumble — no gaps at corners.</summary>
        private static void BuildUnifiedTrackCollision(Transform parent, SkillCircuitSpline.Sample[] samples, int count,
            bool closedLoop = false)
        {
            DestroyPhysicsChild(parent, "TrackSurface_Collision");

            float half = FullPavedHalfWidth;
            int vertCount = count * 2;
            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var triangles = new List<int>((closedLoop ? count : count - 1) * 6);

            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                Vector3 up = s.Up.sqrMagnitude > 0.01f ? s.Up : Vector3.up;
                Vector3 c = SurfacePoint(s, up, 0f);
                int v = i * 2;
                vertices[v] = c - s.Right * half;
                vertices[v + 1] = c + s.Right * half;
                normals[v] = up;
                normals[v + 1] = up;
            }

            FillStripTrianglesSafe(triangles, vertices, count, false, closedLoop);
            var mesh = CreateMesh("TrackSurfaceCollisionMesh", vertices, normals, null, triangles.ToArray());

            var go = new GameObject("TrackSurface_Collision");
            go.transform.SetParent(parent, false);
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0) go.layer = trackLayer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = false;
            TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f);

            var road = parent.Find("Road");
            if (road != null)
            {
                var roadCol = road.GetComponent<MeshCollider>();
                if (roadCol != null) Object.DestroyImmediate(roadCol);
            }
        }

        /// <summary>Wide catch mesh below the circuit — stops infinite falls if you leave the edge.</summary>
        private static void BuildFallSafetySkirt(Transform parent, SkillCircuitSpline.Sample[] samples, int count,
            bool closedLoop = false)
        {
            DestroyPhysicsChild(parent, "FallSafetySkirt");
            const float dropMeters = 5f;
            const float extraWidth = 6f;
            float half = FullPavedHalfWidth + extraWidth;

            int vertCount = count * 2;
            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var triangles = new List<int>((closedLoop ? count : count - 1) * 6);

            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                Vector3 up = s.Up.sqrMagnitude > 0.01f ? s.Up : Vector3.up;
                Vector3 c = SurfacePoint(s, up, 0f) - up * dropMeters;
                int v = i * 2;
                vertices[v] = c - s.Right * half;
                vertices[v + 1] = c + s.Right * half;
                normals[v] = up;
                normals[v + 1] = up;
            }

            FillStripTrianglesSafe(triangles, vertices, count, false, closedLoop);
            var mesh = CreateMesh("FallSkirtMesh", vertices, normals, null, triangles.ToArray());

            var go = new GameObject("FallSafetySkirt");
            go.transform.SetParent(parent, false);
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0) go.layer = trackLayer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = false;
            TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Runoff, 0.7f, 0.85f);

            var rend = go.AddComponent<MeshRenderer>();
            rend.enabled = false;
        }

        private static void ConfigureRoadMeshPhysics(Transform trackRoot)
        {
            var samples = BuildForestSamples();
            BuildUnifiedTrackCollision(trackRoot, samples, samples.Length);
        }

        private static void BuildRoadBoxColliders(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            int count, float roadWidth)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0)
                root.layer = trackLayer;

            for (int i = 0; i < count - 1; i++)
            {
                var a = samples[i];
                var b = samples[i + 1];
                Vector3 pa = a.Center + a.Up * SurfaceLift;
                Vector3 pb = b.Center + b.Up * SurfaceLift;
                float len = Vector3.Distance(pa, pb);
                if (len < 0.05f) continue;

                Vector3 up = BlendSampleUp(samples, i, count);
                Vector3 fwd = BlendSegmentForward(samples, i, count);
                if (fwd.sqrMagnitude < 0.01f) continue;

                const float boxHeight = 1.1f;
                Vector3 mid = (pa + pb) * 0.5f - up * (boxHeight * 0.5f);
                var seg = new GameObject($"Seg_{i}");
                seg.transform.SetParent(root.transform, false);
                seg.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up));
                if (trackLayer >= 0)
                    seg.layer = trackLayer;
                var box = seg.AddComponent<BoxCollider>();
                box.size = new Vector3(roadWidth, boxHeight, len * 1.38f);
                TrackSurfaceProfile.Configure(seg, TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f);
            }
        }

        private static void BuildRunoffPhysics(Transform parent, SkillCircuitSpline.Sample[] samples, int count)
        {
            var root = new GameObject("RunoffPhysics");
            root.transform.SetParent(parent, false);
            float roadHalf = RoadWidth * 0.5f;

            BuildLateralStripPhysics(root.transform, "Runoff_Left", samples, count, ShoulderWidth, SurfaceLift,
                -1f, roadHalf + ShoulderWidth * 0.5f,
                TrackSurfaceProfile.SurfaceKind.Runoff, RunoffSpeedMul, RunoffGripMul);
            BuildLateralStripPhysics(root.transform, "Runoff_Right", samples, count, ShoulderWidth, SurfaceLift,
                1f, roadHalf + ShoulderWidth * 0.5f,
                TrackSurfaceProfile.SurfaceKind.Runoff, RunoffSpeedMul, RunoffGripMul);

            float rumbleInner = roadHalf + ShoulderWidth;
            BuildLateralStripPhysics(root.transform, "Rumble_Left", samples, count, RumbleWidth, SurfaceLift,
                -1f, rumbleInner + RumbleWidth * 0.5f,
                TrackSurfaceProfile.SurfaceKind.Rumble, RumbleSpeedMul, RumbleGripMul);
            BuildLateralStripPhysics(root.transform, "Rumble_Right", samples, count, RumbleWidth, SurfaceLift,
                1f, rumbleInner + RumbleWidth * 0.5f,
                TrackSurfaceProfile.SurfaceKind.Rumble, RumbleSpeedMul, RumbleGripMul);
        }

        private static void BuildBarrierPhysics(Transform parent, SkillCircuitSpline.Sample[] samples, int count)
        {
            var root = new GameObject("BarrierPhysics");
            root.transform.SetParent(parent, false);
            float offset = OuterBarrierOffset;

            BuildLateralStripPhysics(root.transform, "Wall_Left", samples, count, BarrierWidth, SurfaceLift,
                -1f, offset, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f, BarrierHeight);
            BuildLateralStripPhysics(root.transform, "Wall_Right", samples, count, BarrierWidth, SurfaceLift,
                1f, offset, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f, BarrierHeight);
        }

        private static void BuildLateralStripPhysics(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            int count, float stripWidth, float lift, float side, float offsetFromCenter,
            TrackSurfaceProfile.SurfaceKind kind, float speedMul, float gripMul, float boxHeight = 0.8f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0) root.layer = trackLayer;

            for (int i = 0; i < count - 1; i++)
            {
                var a = samples[i];
                var b = samples[i + 1];
                Vector3 up = BlendSampleUp(samples, i, count);
                Vector3 fwd = BlendSegmentForward(samples, i, count);
                if (fwd.sqrMagnitude < 0.01f) continue;

                Vector3 pa = SurfacePoint(a, up, side * offsetFromCenter);
                Vector3 pb = SurfacePoint(b, up, side * offsetFromCenter);
                float len = Vector3.Distance(pa, pb);
                if (len < 0.05f) continue;

                Vector3 mid = (pa + pb) * 0.5f;
                if (kind == TrackSurfaceProfile.SurfaceKind.Barrier)
                    mid += up * (boxHeight * 0.5f);
                else
                    mid -= up * (boxHeight * 0.5f);

                var seg = new GameObject($"Seg_{i}");
                seg.transform.SetParent(root.transform, false);
                seg.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up));
                if (trackLayer >= 0) seg.layer = trackLayer;

                var box = seg.AddComponent<BoxCollider>();
                box.size = new Vector3(stripWidth, boxHeight, len * StripOverlap);
                TrackSurfaceProfile.Configure(seg, kind, speedMul, gripMul);
            }
        }

        private static Vector3 BlendSampleUp(SkillCircuitSpline.Sample[] samples, int i, int count, bool closed = false)
        {
            int im = closed ? (i - 1 + count) % count : Mathf.Max(0, i - 1);
            int ip = closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1);
            Vector3 up = (samples[im].Up + samples[i].Up + samples[ip].Up).normalized;
            return up.sqrMagnitude > 0.01f ? up : Vector3.up;
        }

        private static Vector3 BlendSegmentForward(SkillCircuitSpline.Sample[] samples, int i, int count, bool closed = false)
        {
            int ip = closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1);
            Vector3 a = samples[i].Center;
            Vector3 b = samples[ip].Center;
            Vector3 fwd = (b - a).normalized;
            if (fwd.sqrMagnitude > 0.01f) return fwd;
            return samples[i].Tangent;
        }

        private static void BuildCenterLine(Transform parent, SkillCircuitSpline.Sample[] samples, int count, float lift,
            bool closedLoop = false)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(1f, 0.88f, 0.15f)
            };
            mat.SetFloat("_Smoothness", 0.45f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.35f, 0.28f, 0.04f));
            const float lineHalf = 0.22f;
            int vertCount = count * 2;
            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var triangles = new List<int>((closedLoop ? count : count - 1) * 6);

            for (int i = 0; i < count; i++)
            {
                var s = samples[i];
                Vector3 c = s.Center + s.Up * lift;
                int v = i * 2;
                vertices[v] = c - s.Right * lineHalf;
                vertices[v + 1] = c + s.Right * lineHalf;
                normals[v] = s.Up;
                normals[v + 1] = s.Up;
            }

            FillStripTrianglesSafe(triangles, vertices, count, false, closedLoop);
            var mesh = CreateMesh("CenterLineMesh", vertices, normals, null, triangles.ToArray());
            CreateMeshObject(parent, "CenterLine", mesh, mat);
        }

        /// <summary>Cyan edge highlights — arcade kart read for track limits.</summary>
        private static void BuildArcadeEdgeLines(Transform parent, SkillCircuitSpline.Sample[] samples, int count,
            float lift, Material mat, bool closedLoop = false)
        {
            float roadHalf = RoadWidth * 0.5f - 0.35f;
            const float edgeHalf = 0.14f;
            BuildRoadStrip(parent, "EdgeLine_Left", samples, count, edgeHalf * 2f, lift, mat, null, -1f, roadHalf, closedLoop);
            BuildRoadStrip(parent, "EdgeLine_Right", samples, count, edgeHalf * 2f, lift, mat, null, 1f, roadHalf, closedLoop);
        }

        private static void BuildWoodenGuardrail(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            int count, float outerOffset, float side)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var postMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.92f, 0.2f, 0.18f)
            };
            var railMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.95f, 0.93f, 0.88f)
            };
            postMat.SetFloat("_Smoothness", 0.35f);
            railMat.SetFloat("_Smoothness", 0.4f);

            const float spacing = 10f;
            float acc = 0f;
            int postIdx = 0;
            for (int i = 0; i < count - 1; i++)
            {
                if (i > 0) acc += Vector3.Distance(samples[i - 1].Center, samples[i].Center);
                if (i > 0 && acc < spacing) continue;
                acc = 0f;

                Vector3 up = BlendSampleUp(samples, i, count);
                Vector3 fwd = BlendSegmentForward(samples, i, count);
                if (fwd.sqrMagnitude < 0.01f) continue;

                var s = samples[i];
                Vector3 basePt = SurfacePoint(s, up, side * outerOffset);
                Vector3 postPos = basePt;

                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = $"BarrierPost_{postIdx}";
                post.transform.SetParent(root.transform, false);
                post.transform.SetPositionAndRotation(postPos + up * 0.7f, Quaternion.LookRotation(fwd, up));
                post.transform.localScale = new Vector3(0.2f, 1.4f, 0.2f);
                post.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                Object.DestroyImmediate(post.GetComponent<Collider>());

                int iNext = Mathf.Min(i + 2, count - 1);
                var sn = samples[iNext];
                Vector3 nextBase = SurfacePoint(sn, up, side * outerOffset);
                Vector3 railMid = (postPos + nextBase) * 0.5f + up * 1.05f;
                Vector3 railDir = (nextBase - postPos).normalized;
                float railLen = Vector3.Distance(postPos, nextBase);
                if (railLen > 0.2f)
                {
                    var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rail.name = $"BarrierRail_{postIdx}";
                    rail.transform.SetParent(root.transform, false);
                    rail.transform.SetPositionAndRotation(railMid, Quaternion.LookRotation(railDir, up));
                    rail.transform.localScale = new Vector3(0.12f, 0.1f, railLen * 1.02f);
                    rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
                    Object.DestroyImmediate(rail.GetComponent<Collider>());
                }
                postIdx++;
            }
        }

        private static void BuildForestTrees(Transform parent, SkillCircuitSpline.Sample[] samples, int count, float treeOffset)
        {
            var root = new GameObject("Forest_Scenery");
            root.transform.SetParent(parent, false);

            var trunkMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.32f, 0.22f, 0.12f)
            };
            var leafDark = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.18f, 0.48f, 0.2f)
            };
            var leafMid = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.28f, 0.62f, 0.26f)
            };
            var bushMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.22f, 0.5f, 0.18f)
            };

            const float spacing = 16f;
            float acc = 0f;
            int treeIdx = 0;
            var rng = new System.Random(77);

            for (int i = 0; i < count; i += 2)
            {
                if (i > 0) acc += Vector3.Distance(samples[i - 2].Center, samples[i].Center);
                if (acc < spacing) continue;
                acc = 0f;

                var s = samples[i];
                Vector3 flatTan = Vector3.ProjectOnPlane(s.Tangent, Vector3.up);
                if (flatTan.sqrMagnitude < 0.01f) flatTan = Vector3.forward;
                flatTan.Normalize();
                Vector3 flatRight = Vector3.Cross(Vector3.up, flatTan).normalized;

                for (int side = -1; side <= 1; side += 2)
                {
                    float jitter = (float)(rng.NextDouble() * 3f);
                    float lateral = treeOffset + 10f + jitter;
                    Vector3 pos = s.Center + flatRight * (side * lateral);
                    pos.y = s.Center.y;
                    float yaw = (float)(rng.NextDouble() * 360f);

                    int archetype = rng.Next(0, 3);
                    if (archetype == 0)
                        CreateRoundTree(root.transform, $"Tree_{treeIdx}", pos, yaw, trunkMat, leafMid, rng);
                    else if (archetype == 1)
                        CreatePineTree(root.transform, $"Pine_{treeIdx}", pos, yaw, trunkMat, leafDark, rng);
                    else
                        CreateBushCluster(root.transform, $"Bush_{treeIdx}", pos, bushMat, rng);

                    treeIdx++;
                }
            }
        }

        private static void CreateRoundTree(Transform parent, string name, Vector3 pos, float yawDeg,
            Material trunkMat, Material leafMat, System.Random rng)
        {
            float scale = 0.85f + (float)rng.NextDouble() * 0.45f;
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = name + "_Trunk";
            trunk.transform.SetParent(parent, false);
            trunk.transform.SetPositionAndRotation(pos + Vector3.up * 1.1f * scale, rot);
            trunk.transform.localScale = new Vector3(0.42f * scale, 1.15f * scale, 0.42f * scale);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMat;
            Object.DestroyImmediate(trunk.GetComponent<Collider>());

            var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown.name = name + "_Crown";
            crown.transform.SetParent(parent, false);
            crown.transform.SetPositionAndRotation(pos + Vector3.up * 2.9f * scale, rot);
            crown.transform.localScale = Vector3.one * (2.4f * scale);
            crown.GetComponent<MeshRenderer>().sharedMaterial = leafMat;
            Object.DestroyImmediate(crown.GetComponent<Collider>());
        }

        private static void CreatePineTree(Transform parent, string name, Vector3 pos, float yawDeg,
            Material trunkMat, Material leafMat, System.Random rng)
        {
            float scale = 0.9f + (float)rng.NextDouble() * 0.35f;
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = name + "_Trunk";
            trunk.transform.SetParent(parent, false);
            trunk.transform.SetPositionAndRotation(pos + Vector3.up * 1.4f * scale, rot);
            trunk.transform.localScale = new Vector3(0.32f * scale, 1.5f * scale, 0.32f * scale);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMat;
            Object.DestroyImmediate(trunk.GetComponent<Collider>());

            for (int layer = 0; layer < 3; layer++)
            {
                var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.name = $"{name}_Layer{layer}";
                cone.transform.SetParent(parent, false);
                float y = 2.2f + layer * 0.9f;
                cone.transform.SetPositionAndRotation(pos + Vector3.up * y * scale, rot);
                float w = (2.2f - layer * 0.45f) * scale;
                cone.transform.localScale = new Vector3(w, 0.55f * scale, w);
                cone.GetComponent<MeshRenderer>().sharedMaterial = leafMat;
                Object.DestroyImmediate(cone.GetComponent<Collider>());
            }
        }

        private static void CreateBushCluster(Transform parent, string name, Vector3 pos,
            Material bushMat, System.Random rng)
        {
            for (int b = 0; b < 3; b++)
            {
                var bush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bush.name = $"{name}_{b}";
                bush.transform.SetParent(parent, false);
                Vector3 off = new Vector3(
                    (float)(rng.NextDouble() * 2f - 1f),
                    0f,
                    (float)(rng.NextDouble() * 2f - 1f));
                bush.transform.position = pos + off + Vector3.up * (0.35f + (float)rng.NextDouble() * 0.4f);
                float sc = 0.7f + (float)rng.NextDouble() * 0.5f;
                bush.transform.localScale = new Vector3(sc * 1.3f, sc * 0.8f, sc);
                bush.GetComponent<MeshRenderer>().sharedMaterial = bushMat;
                Object.DestroyImmediate(bush.GetComponent<Collider>());
            }
        }

        private static void BuildCeilSpeedSigns(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            var root = new GameObject("CEI_BrakeHints");
            root.transform.SetParent(parent, false);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.9f, 0.75f, 0.2f)
            };

            float prevCeil = MaxCeilSpeed;
            for (int i = 1; i < samples.Length - 1; i++)
            {
                float drop = prevCeil - samples[i].CeilSpeed;
                if (drop > 8f && samples[i].CeilSpeed < 28f)
                {
                    var s = samples[i];
                    var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sign.name = $"BrakeHint_{i}_Ceil{(int)samples[i].CeilSpeed}";
                    sign.transform.SetParent(root.transform, false);
                    sign.transform.SetPositionAndRotation(
                        s.Center + s.Right * (-RoadWidth * 0.5f - 2f) + s.Up * 2.5f,
                        Quaternion.LookRotation(-s.Tangent, s.Up));
                    sign.transform.localScale = new Vector3(0.08f, 1.2f, 0.6f);
                    sign.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    Object.DestroyImmediate(sign.GetComponent<Collider>());
                }
                prevCeil = samples[i].CeilSpeed;
            }
        }

        private static void CreateForestPad(Transform parent)
        {
            var pad = GameObject.CreatePrimitive(PrimitiveType.Plane);
            pad.name = "ForestFloor";
            pad.transform.SetParent(parent, false);
            pad.transform.position = new Vector3(40f, -2f, 35f);
            pad.transform.localScale = new Vector3(95f, 1f, 95f);
            var grass = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.28f, 0.58f, 0.22f)
            };
            grass.SetFloat("_Smoothness", 0.08f);
            pad.GetComponent<MeshRenderer>().sharedMaterial = grass;
            var floorCol = pad.GetComponent<Collider>();
            if (floorCol != null) Object.DestroyImmediate(floorCol);
        }

        private static void CreateSkillSectionMarkers(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            var root = new GameObject("SkillSections");
            root.transform.SetParent(parent, false);
            foreach (var def in SectionDefinitions)
            {
                var s = SampleAtLapFraction(samples, def.Frac);
                var m = new GameObject(def.Id);
                m.transform.SetParent(root.transform, false);
                m.transform.SetPositionAndRotation(s.Center + s.Up * 3f, Quaternion.LookRotation(s.Tangent, s.Up));
            }
        }

        private readonly struct SectionDef
        {
            public readonly string Id;
            public readonly float Frac;
            public readonly string Message;
            public readonly bool BoostWindow;
            public readonly bool DriftZone;
            public SectionDef(string id, float frac, string message, bool boost = false, bool drift = false)
            {
                Id = id; Frac = frac; Message = message; BoostWindow = boost; DriftZone = drift;
            }
        }

        private static readonly SectionDef[] SectionDefinitions =
        {
            new SectionDef("01_Summit_Launch", 0.02f, "Summit launch — full send"),
            new SectionDef("02_Cliff_Drop", 0.1f, "Cliff edge — commit to the drop"),
            new SectionDef("03_Switchback", 0.2f, "Switchback — brake and rotate"),
            new SectionDef("04_Mountain_Sweeper", 0.32f, "Mountain sweeper — hold a drift", drift: true),
            new SectionDef("05_Mid_Esses", 0.44f, "Esses — rhythm and precision", drift: true),
            new SectionDef("06_Valley_Straight", 0.56f, "Valley straight — longest slide window", drift: true),
            new SectionDef("07_Floor_Sprint", 0.66f, "Floor sprint — find top speed"),
            new SectionDef("08_Valley_Sweeper", 0.76f, "Valley sweeper — late apex", drift: true),
            new SectionDef("09_Climb_Punish", 0.88f, "Climb — stay planted on the way up"),
            new SectionDef("10_ENERGY_Return", 0.94f, "Energy window before summit", boost: true),
        };

        private static void BuildSummitStartBanner(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            if (samples == null || samples.Length == 0) return;
            var s = samples[0];
            var root = new GameObject("Summit_StartBanner");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(
                s.Center + s.Right * (RoadHalfWidth + 5f) + s.Up * 2.8f,
                Quaternion.LookRotation(s.Tangent, s.Up));

            var poleMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.75f, 0.78f, 0.82f)
            };
            var bannerMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.95f, 0.82f, 0.15f)
            };
            bannerMat.EnableKeyword("_EMISSION");
            bannerMat.SetColor("_EmissionColor", new Color(0.25f, 0.18f, 0.02f));

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localScale = new Vector3(0.18f, 1.1f, 0.18f);
            pole.transform.localPosition = new Vector3(-1.4f, 1.1f, 0f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;
            Object.DestroyImmediate(pole.GetComponent<Collider>());

            var pole2 = Object.Instantiate(pole, root.transform);
            pole2.transform.localPosition = new Vector3(1.4f, 1.1f, 0f);

            var banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            banner.name = "Banner";
            banner.transform.SetParent(root.transform, false);
            banner.transform.localScale = new Vector3(3.4f, 0.9f, 0.12f);
            banner.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            banner.GetComponent<MeshRenderer>().sharedMaterial = bannerMat;
            Object.DestroyImmediate(banner.GetComponent<Collider>());
        }

        private static void CreateSkillZones(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            var root = new GameObject("SkillZones");
            root.transform.SetParent(parent, false);

            foreach (var def in SectionDefinitions)
            {
                if (def.Frac <= 0.001f) continue;

                var s = SampleAtLapFraction(samples, def.Frac);
                var zone = new GameObject($"Zone_{def.Id}");
                zone.transform.SetParent(root.transform, false);
                zone.transform.SetPositionAndRotation(s.Center + s.Up * 1.2f, Quaternion.LookRotation(s.Tangent, s.Up));

                var box = zone.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(RoadWidth + 2f, 4f, 16f);

                var section = zone.AddComponent<SkillSectionZone>();
                var so = new SerializedObject(section);
                so.FindProperty("_message").stringValue = def.Message;
                so.FindProperty("_isEnergyWindow").boolValue = def.BoostWindow;
                so.FindProperty("_isDriftZone").boolValue = def.DriftZone;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void CreateBoostAndDriftHighlights(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            var root = new GameObject("SkillHighlights");
            root.transform.SetParent(parent, false);

            var boostMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.15f, 0.72f, 0.32f)
            };
            boostMat.SetFloat("_Smoothness", 0.35f);

            var driftMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.9f, 0.42f, 0.08f)
            };
            driftMat.SetFloat("_Smoothness", 0.2f);

            BuildHighlightStrip(root.transform, "Drift_Mountain_Sweeper", samples, 0.28f, 0.38f, driftMat, 4.2f);
            BuildHighlightStrip(root.transform, "Drift_Valley_Straight", samples, 0.52f, 0.62f, driftMat, 4.5f);
            BuildHighlightStrip(root.transform, "Drift_Valley_Sweeper", samples, 0.72f, 0.8f, driftMat, 3.8f);
            BuildHighlightStrip(root.transform, "Energy_Summit_Return", samples, 0.9f, 0.97f, boostMat, 4f);
        }

        private static void BuildHighlightStrip(Transform parent, string name, SkillCircuitSpline.Sample[] samples,
            float fracStart, float fracEnd, Material mat, float stripWidth)
        {
            float lap = samples[samples.Length - 1].Distance;
            float d0 = lap * fracStart;
            float d1 = lap * fracEnd;

            var subset = new System.Collections.Generic.List<SkillCircuitSpline.Sample>();
            for (int i = 0; i < samples.Length; i++)
            {
                if (samples[i].Distance >= d0 && samples[i].Distance <= d1)
                    subset.Add(samples[i]);
            }
            if (subset.Count < 2) return;

            var arr = subset.ToArray();
            BuildRoadStrip(parent, name, arr, arr.Length, stripWidth, SurfaceLift + 0.02f, mat, null, 0f, 0f);
        }

        public static SkillCircuitSpline.Sample GetSampleAtLapFraction(SkillCircuitSpline.Sample[] samples, float frac) =>
            SampleAtLapFraction(samples, frac);

        private static SkillCircuitSpline.Sample SampleAtLapFraction(SkillCircuitSpline.Sample[] samples, float frac)
        {
            float lap = samples[samples.Length - 1].Distance;
            float target = lap * frac;
            for (int i = 0; i < samples.Length; i++)
            {
                if (samples[i].Distance >= target) return samples[i];
            }
            return samples[0];
        }

        private static void EnsureEncouragementHud()
        {
            if (Object.FindAnyObjectByType<DriveEncouragementHud>() != null) return;

            var go = new GameObject("DriveEncouragementHud");
            var hud = go.AddComponent<DriveEncouragementHud>();
            var car = RealisticControlApplier.FindPlayerCar();
            if (car != null)
            {
                var so = new SerializedObject(hud);
                so.FindProperty("_vehicle").objectReferenceValue = car.GetComponent<VehicleController>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(hud);
        }

        private static void CreateCheckpoints(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            var root = new GameObject("Checkpoints_ForestSkill");
            root.transform.SetParent(parent, false);
            int[] fracs = { 0, 25, 50, 75 };
            float lap = samples[samples.Length - 1].Distance;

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
                gate.transform.SetParent(root.transform, false);
                gate.transform.SetPositionAndRotation(s.Center + s.Up * 1.5f, Quaternion.LookRotation(s.Tangent, s.Up));

                var box = gate.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(RoadWidth, 6f, 2.5f);

                var cp = gate.AddComponent<Checkpoint>();
                var so = new SerializedObject(cp);
                so.FindProperty("_index").intValue = i;
                so.FindProperty("_isFinishLine").boolValue = i == 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void PlacePlayerCar(SkillCircuitSpline.Sample[] samples)
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null) return;
            VehicleSpawnPlacement.PlaceOnSample(car, samples[0], lateralOffset: 0f, SurfaceLift);
        }

        private static void WireLapTracker(GameObject trackRoot)
        {
            var gates = trackRoot.GetComponentsInChildren<Checkpoint>();
            System.Array.Sort(gates, (a, b) => a.Index.CompareTo(b.Index));
            var rm = GameObject.Find("RaceManager");
            if (rm == null) return;
            var tracker = rm.GetComponent<LapTracker>();
            if (tracker == null) return;
            var so = new SerializedObject(tracker);
            var arr = so.FindProperty("_checkpoints");
            arr.arraySize = gates.Length;
            for (int i = 0; i < gates.Length; i++)
                arr.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];

            var playerCar = RealisticControlApplier.FindPlayerCar();
            if (playerCar != null)
            {
                var playerCollider = playerCar.GetComponent<BoxCollider>();
                so.FindProperty("_playerCollider").objectReferenceValue = playerCollider;

                // Do NOT touch playerCollider.isTrigger here. By design the car body BoxCollider is
                // a TRIGGER shell (only WheelColliders touch the track); VehicleController.ApplyBodySettings()
                // enforces isTrigger = true at Play. Forcing it false here started a build-vs-Play tug-of-war.
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tracker);
        }

        /// <summary>Disable orphan checkpoint roots — never the active track's own gates.</summary>
        private static void DisableLegacyCheckpoints(GameObject activeTrackRoot)
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var t in all)
            {
                if (t.name != "Checkpoints") continue;
                if (activeTrackRoot != null && t.IsChildOf(activeTrackRoot.transform)) continue;
                t.gameObject.SetActive(false);
            }
        }

        private static void FillStripTriangles(int[] triangles, int count, bool flipWinding = false, bool closed = false)
        {
            var list = new List<int>(triangles.Length);
            FillStripTrianglesSafe(list, null, count, flipWinding, closed, skipFoldCheck: true);
            for (int i = 0; i < list.Count && i < triangles.Length; i++)
                triangles[i] = list[i];
        }

        private static void FillStripTrianglesSafe(List<int> triangles, Vector3[] vertices, int count,
            bool flipWinding, bool closed, bool skipFoldCheck = false)
        {
            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                int next = closed ? (i + 1) % count : i + 1;
                int v0 = i * 2;
                int v1 = v0 + 1;
                int v2 = next * 2;
                int v3 = v2 + 1;

                if (!skipFoldCheck && vertices != null && IsQuadFolded(vertices[v0], vertices[v1], vertices[v2], vertices[v3]))
                    continue;

                if (!flipWinding)
                {
                    triangles.Add(v0);
                    triangles.Add(v2);
                    triangles.Add(v1);
                    triangles.Add(v1);
                    triangles.Add(v2);
                    triangles.Add(v3);
                }
                else
                {
                    triangles.Add(v0);
                    triangles.Add(v1);
                    triangles.Add(v2);
                    triangles.Add(v1);
                    triangles.Add(v3);
                    triangles.Add(v2);
                }
            }
        }

        private static bool IsQuadFolded(Vector3 left0, Vector3 right0, Vector3 left1, Vector3 right1)
        {
            Vector3 n1 = Vector3.Cross(right0 - left0, left1 - left0);
            Vector3 n2 = Vector3.Cross(right1 - right0, left1 - right0);
            if (n1.sqrMagnitude < 1e-6f || n2.sqrMagnitude < 1e-6f) return true;
            return Vector3.Dot(n1.normalized, n2.normalized) < 0.25f;
        }

        private static Mesh CreateMesh(string meshName, Vector3[] verts, Vector3[] normals, Vector2[] uvs, int[] tris)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.normals = normals;
            if (uvs != null) mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static GameObject CreateMeshObject(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
