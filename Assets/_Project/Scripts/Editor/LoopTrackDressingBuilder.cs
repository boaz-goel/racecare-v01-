using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Shoulders, grass runoff, barriers, trees, and lights on top of a flat closed loop mesh.
    /// </summary>
    public static class LoopTrackDressingBuilder
    {
        public const float RoadWidth = 40f;
        public const float ShoulderWidth = 5f;
        public const float GrassWidth = 14f;
        public const float BarrierWidth = 0.5f;
        public const float BarrierHeight = 1.6f;
        public const float SurfaceLift = 0.05f;
        public const float GrassSpeedMul = 0.7f;
        public const float GrassGripMul = 0.85f;
        public const float RumbleWidth = 2f;

        public static float RoadHalf => RoadWidth * 0.5f;
        public static float GrassInner => RoadHalf + ShoulderWidth;
        public static float GrassOuter => GrassInner + GrassWidth;
        public static float BarrierOffset => GrassOuter + BarrierWidth * 0.5f;
        /// <summary>Road + shoulder + red/white rumble — no grass strip.</summary>
        public static float ModularBarrierOffset => RoadHalf + ShoulderWidth + RumbleWidth + BarrierWidth * 0.5f;

        public static void BuildAll(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed = true)
        {
            BuildRoad(parent, points, closed);
            BuildShoulders(parent, points, closed);
            BuildGrassRunoff(parent, points, closed);
            BuildBarriers(parent, points, closed);
            BuildTrees(parent, points, closed);
            BuildLightPoles(parent, points, closed);
        }

        /// <summary>Default modular kit: asphalt, shoulder, red/white kerb, guardrail fence.</summary>
        public static void BuildModularRaceEdges(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed = true)
        {
            BuildRoad(parent, points, closed);
            BuildShoulders(parent, points, closed, collider: false);
            BuildRedWhiteRumble(parent, points, closed);
            BuildBarriersAtOffset(parent, points, closed, ModularBarrierOffset);
        }

        /// <summary>Authentic race edge: shoulder, red/white kerb, grass -30%, guardrail, fall skirt.</summary>
        public static void BuildAuthenticRaceKit(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed = true)
        {
            BuildRoad(parent, points, closed);
            BuildShoulders(parent, points, closed, collider: false);
            BuildRedWhiteRumble(parent, points, closed);
            BuildGrassRunoff(parent, points, closed);
            BuildBarriers(parent, points, closed);
            BuildFallSafetySkirt(parent, points, closed);
            BuildCenterLine(parent, points, closed);
        }

        /// <summary>Driving feel test — same as authentic race kit.</summary>
        public static void BuildDrivingFeelKit(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed = true) =>
            BuildAuthenticRaceKit(parent, points, closed);

        private static void BuildCenterLine(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var mesh = FlatLoopTrackMesh.BuildSideStripMesh(points,
                -0.2f, 0.2f, 1, SurfaceLift + 0.02f, closed);
            if (mesh == null) return;
            var go = new GameObject("CenterLine");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = LitColor(new Color(1f, 0.88f, 0.15f), 0.5f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.25f, 0.2f, 0.03f));
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void BuildRedWhiteRumble(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var red = LitColor(new Color(0.92f, 0.22f, 0.18f));
            var white = LitColor(new Color(0.95f, 0.94f, 0.9f));
            float inner = RoadHalf + ShoulderWidth;
            float outer = inner + RumbleWidth;
            BuildAlternatingStrip(parent, "Rumble_Left", points, inner, outer, -1, red, white, closed);
            BuildAlternatingStrip(parent, "Rumble_Right", points, inner, outer, 1, red, white, closed);
        }

        private static void BuildAlternatingStrip(Transform parent, string name, FlatLoopTrackMesh.Point[] points,
            float inner, float outer, int side, Material red, Material white, bool closed)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            int n = points.Length;
            int segCount = closed ? n : n - 1;

            for (int i = 0; i < segCount; i++)
            {
                int next = closed ? (i + 1) % n : i + 1;
                var segPts = new[] { points[i], points[next] };
                var mesh = FlatLoopTrackMesh.BuildSideStripMesh(segPts, inner, outer, side, SurfaceLift, closed: false);
                var go = new GameObject($"Seg_{i}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? red : white;
            }
        }

        private static Material LitColor(Color c, float smooth = 0.35f)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            mat.SetFloat("_Smoothness", smooth);
            return mat;
        }

        private static void BuildRoad(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var mesh = FlatLoopTrackMesh.BuildRoadMesh(points, RoadWidth, SurfaceLift, closed);
            var go = new GameObject("Road");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = LitColor(new Color(0.28f, 0.3f, 0.34f), 0.55f);

            var colGo = new GameObject("TrackSurface_Collision");
            colGo.transform.SetParent(parent, false);
            ApplyTrackLayer(colGo);
            colGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var col = colGo.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = false;
            TrackSurfaceProfile.Configure(colGo, TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f);
        }

        private static void BuildShoulders(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed,
            bool collider = true)
        {
            var mat = LitColor(new Color(0.42f, 0.44f, 0.46f), 0.4f);
            BuildSideStrip(parent, "Shoulder_Left", points, RoadHalf, RoadHalf + ShoulderWidth, -1, mat, closed,
                TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f, collider: collider);
            BuildSideStrip(parent, "Shoulder_Right", points, RoadHalf, RoadHalf + ShoulderWidth, 1, mat, closed,
                TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f, collider: collider);
        }

        private static void BuildGrassRunoff(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var mat = LitColor(new Color(0.22f, 0.52f, 0.2f), 0.2f);
            BuildSideStrip(parent, "Grass_Left", points, GrassInner, GrassOuter, -1, mat, closed,
                TrackSurfaceProfile.SurfaceKind.Runoff, GrassSpeedMul, GrassGripMul, collider: true);
            BuildSideStrip(parent, "Grass_Right", points, GrassInner, GrassOuter, 1, mat, closed,
                TrackSurfaceProfile.SurfaceKind.Runoff, GrassSpeedMul, GrassGripMul, collider: true);
        }

        private static void BuildSideStrip(Transform parent, string name, FlatLoopTrackMesh.Point[] points,
            float inner, float outer, int side, Material mat, bool closed,
            TrackSurfaceProfile.SurfaceKind kind, float speedMul, float gripMul, bool collider)
        {
            var mesh = FlatLoopTrackMesh.BuildSideStripMesh(points, inner, outer, side, SurfaceLift, closed);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            if (!collider) return;

            var colGo = new GameObject(name + "_Collision");
            colGo.transform.SetParent(parent, false);
            ApplyTrackLayer(colGo);
            colGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var col = colGo.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = false;
            TrackSurfaceProfile.Configure(colGo, kind, speedMul, gripMul);
        }

        private static void BuildBarriers(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed) =>
            BuildBarriersAtOffset(parent, points, closed, BarrierOffset);

        private static void BuildBarriersAtOffset(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed,
            float fenceOffset)
        {
            var postMat = LitColor(new Color(0.92f, 0.2f, 0.18f));
            var railMat = LitColor(new Color(0.95f, 0.93f, 0.88f), 0.4f);

            BuildGuardrailSide(parent, "Fence_Left", points, closed, -1, postMat, railMat, fenceOffset);
            BuildGuardrailSide(parent, "Fence_Right", points, closed, 1, postMat, railMat, fenceOffset);
            BuildBarrierPhysics(parent, "BarrierPhysics_Left", points, closed, -1, fenceOffset);
            BuildBarrierPhysics(parent, "BarrierPhysics_Right", points, closed, 1, fenceOffset);
        }

        private static void BuildGuardrailSide(Transform parent, string name, FlatLoopTrackMesh.Point[] points,
            bool closed, int side, Material postMat, Material railMat, float fenceOffset)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            const float spacing = 12f;
            float acc = 0f;
            int postIdx = 0;
            int n = points.Length;
            int segCount = closed ? n : n - 1;

            for (int i = 0; i < segCount; i++)
            {
                if (i > 0)
                    acc += Vector3.Distance(points[i - 1].Center, points[i].Center);
                if (i > 0 && acc < spacing) continue;
                acc = 0f;

                var pt = points[i];
                Vector3 fwd = pt.Tangent;
                if (fwd.sqrMagnitude < 0.01f) continue;

                Vector3 basePt = LateralPoint(pt, side * fenceOffset);
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = $"BarrierPost_{postIdx}";
                post.transform.SetParent(root.transform, false);
                post.transform.SetPositionAndRotation(basePt + Vector3.up * 0.75f, Quaternion.LookRotation(fwd, Vector3.up));
                post.transform.localScale = new Vector3(0.22f, 1.45f, 0.22f);
                post.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                Object.DestroyImmediate(post.GetComponent<Collider>());

                int iNext = closed ? (i + 3) % n : Mathf.Min(i + 3, n - 1);
                Vector3 nextBase = LateralPoint(points[iNext], side * fenceOffset);
                float railLen = Vector3.Distance(basePt, nextBase);
                if (railLen > 0.3f)
                {
                    var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rail.name = $"BarrierRail_{postIdx}";
                    rail.transform.SetParent(root.transform, false);
                    Vector3 railMid = (basePt + nextBase) * 0.5f + Vector3.up * 1.1f;
                    rail.transform.SetPositionAndRotation(railMid, Quaternion.LookRotation((nextBase - basePt).normalized, Vector3.up));
                    rail.transform.localScale = new Vector3(0.14f, 0.11f, railLen * 1.02f);
                    rail.GetComponent<MeshRenderer>().sharedMaterial = railMat;
                    Object.DestroyImmediate(rail.GetComponent<Collider>());
                }
                postIdx++;
            }
        }

        private static void BuildBarrierPhysics(Transform parent, string name, FlatLoopTrackMesh.Point[] points,
            bool closed, int side, float fenceOffset)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            ApplyTrackLayer(root);

            int n = points.Length;
            int segCount = closed ? n : n - 1;
            const int stride = 4;

            for (int i = 0; i < segCount; i += stride)
            {
                int next = closed ? (i + stride) % n : Mathf.Min(i + stride, n - 1);
                var a = points[i];
                var b = points[next];
                Vector3 pa = LateralPoint(a, side * fenceOffset);
                Vector3 pb = LateralPoint(b, side * fenceOffset);
                float len = Vector3.Distance(pa, pb);
                if (len < 0.1f) continue;

                Vector3 fwd = (pb - pa).normalized;
                if (fwd.sqrMagnitude < 0.01f) fwd = a.Tangent;

                var seg = new GameObject($"Wall_{i}");
                seg.transform.SetParent(root.transform, false);
                seg.transform.SetPositionAndRotation(
                    (pa + pb) * 0.5f + Vector3.up * (BarrierHeight * 0.5f),
                    Quaternion.LookRotation(fwd, Vector3.up));
                ApplyTrackLayer(seg);
                var box = seg.AddComponent<BoxCollider>();
                box.size = new Vector3(BarrierWidth, BarrierHeight, len * 1.08f);
                TrackSurfaceProfile.Configure(seg, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f);
            }
        }

        private static void BuildTrees(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var root = new GameObject("Forest_Scenery");
            root.transform.SetParent(parent, false);

            var trunkMat = LitColor(new Color(0.32f, 0.22f, 0.12f), 0.2f);
            var leafMat = LitColor(new Color(0.25f, 0.58f, 0.24f), 0.15f);
            var bushMat = LitColor(new Color(0.22f, 0.5f, 0.18f), 0.15f);

            const float spacing = 22f;
            float acc = 0f;
            int idx = 0;
            var rng = new System.Random(91);
            int n = points.Length;

            for (int i = 0; i < n; i += 3)
            {
                if (i > 0)
                    acc += Vector3.Distance(points[i - 3].Center, points[i].Center);
                if (acc < spacing) continue;
                acc = 0f;

                var pt = points[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    float jitter = (float)(rng.NextDouble() * 5f);
                    float offset = BarrierOffset + 8f + jitter;
                    Vector3 pos = LateralPoint(pt, side * offset);
                    float scale = 0.85f + (float)rng.NextDouble() * 0.5f;

                    if (rng.Next(0, 3) == 0)
                    {
                        var bush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        bush.name = $"Bush_{idx}";
                        bush.transform.SetParent(root.transform, false);
                        bush.transform.position = pos + Vector3.up * (0.6f * scale);
                        bush.transform.localScale = Vector3.one * (1.4f * scale);
                        bush.GetComponent<MeshRenderer>().sharedMaterial = bushMat;
                        Object.DestroyImmediate(bush.GetComponent<Collider>());
                    }
                    else
                    {
                        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        trunk.name = $"Tree_{idx}";
                        trunk.transform.SetParent(root.transform, false);
                        trunk.transform.position = pos + Vector3.up * (1.2f * scale);
                        trunk.transform.localScale = new Vector3(0.35f * scale, 1.2f * scale, 0.35f * scale);
                        trunk.GetComponent<MeshRenderer>().sharedMaterial = trunkMat;
                        Object.DestroyImmediate(trunk.GetComponent<Collider>());

                        var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        crown.name = $"TreeCrown_{idx}";
                        crown.transform.SetParent(trunk.transform, false);
                        crown.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                        crown.transform.localScale = Vector3.one * 1.6f;
                        crown.GetComponent<MeshRenderer>().sharedMaterial = leafMat;
                        Object.DestroyImmediate(crown.GetComponent<Collider>());
                    }
                    idx++;
                }
            }
        }

        private static void BuildLightPoles(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var root = new GameObject("LightPoles");
            root.transform.SetParent(parent, false);

            var poleMat = LitColor(new Color(0.35f, 0.36f, 0.38f), 0.5f);
            var lampMat = LitColor(new Color(0.95f, 0.92f, 0.75f), 0.7f);
            lampMat.EnableKeyword("_EMISSION");
            lampMat.SetColor("_EmissionColor", new Color(0.4f, 0.38f, 0.22f));

            const float spacing = 48f;
            float acc = 0f;
            int poleIdx = 0;
            int n = points.Length;
            int segCount = closed ? n : n - 1;

            for (int i = 0; i < segCount; i++)
            {
                if (i > 0)
                    acc += Vector3.Distance(points[i - 1].Center, points[i].Center);
                if (i > 0 && acc < spacing) continue;
                acc = 0f;

                var pt = points[i];
                Vector3 fwd = pt.Tangent;
                if (fwd.sqrMagnitude < 0.01f) continue;

                int side = (i / 3) % 2 == 0 ? 1 : -1;
                Vector3 basePt = LateralPoint(pt, side * (GrassOuter + 2f));

                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = $"LightPole_{poleIdx}";
                pole.transform.SetParent(root.transform, false);
                pole.transform.SetPositionAndRotation(basePt + Vector3.up * 3.5f, Quaternion.LookRotation(fwd, Vector3.up));
                pole.transform.localScale = new Vector3(0.18f, 3.5f, 0.18f);
                pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;
                Object.DestroyImmediate(pole.GetComponent<Collider>());

                var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lamp.name = $"LightLamp_{poleIdx}";
                lamp.transform.SetParent(pole.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 1.05f, 0.35f);
                lamp.transform.localScale = new Vector3(0.5f, 0.25f, 0.8f);
                lamp.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
                Object.DestroyImmediate(lamp.GetComponent<Collider>());

                poleIdx++;
            }
        }

        private static Vector3 LateralPoint(FlatLoopTrackMesh.Point pt, float lateral) =>
            pt.Center + pt.Right * lateral + Vector3.up * SurfaceLift;

        /// <summary>Wide low catch mesh outside the circuit — stops infinite falls.</summary>
        private static void BuildFallSafetySkirt(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            if (points == null || points.Length < 4) return;

            const float dropMeters = 4f;
            const float extraWidth = 8f;
            float half = GrassOuter + extraWidth;
            int n = points.Length;
            int segCount = closed ? n : n - 1;

            var vertices = new Vector3[n * 2];
            var normals = new Vector3[n * 2];
            var triangles = new int[segCount * 6];
            int ti = 0;

            for (int i = 0; i < n; i++)
            {
                var pt = points[i];
                Vector3 c = pt.Center - Vector3.up * dropMeters;
                int v = i * 2;
                vertices[v] = c - pt.Right * half;
                vertices[v + 1] = c + pt.Right * half;
                normals[v] = Vector3.up;
                normals[v + 1] = Vector3.up;
            }

            for (int i = 0; i < segCount; i++)
            {
                int next = closed ? (i + 1) % n : i + 1;
                int v0 = i * 2;
                int v1 = v0 + 1;
                int v2 = next * 2;
                int v3 = v2 + 1;
                triangles[ti++] = v0;
                triangles[ti++] = v2;
                triangles[ti++] = v1;
                triangles[ti++] = v1;
                triangles[ti++] = v2;
                triangles[ti++] = v3;
            }

            var mesh = new Mesh { name = "FallSafetySkirt" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();

            var go = new GameObject("FallSafetySkirt");
            go.transform.SetParent(parent, false);
            ApplyTrackLayer(go);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = false;
            TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Runoff, GrassSpeedMul, GrassGripMul);
            var rend = go.AddComponent<MeshRenderer>();
            rend.enabled = false;
        }

        private static void ApplyTrackLayer(GameObject go)
        {
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (trackLayer >= 0) go.layer = trackLayer;
        }
    }
}
