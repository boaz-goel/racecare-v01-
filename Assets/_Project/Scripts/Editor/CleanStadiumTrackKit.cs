using System.Collections.Generic;
using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Non-overlapping stadium kit: one road collider, adjacent kerb + grass strips, fences outside.
    /// All mesh vertices are local to the track root (no stacked layers at the same XZ).
    /// </summary>
    public static class CleanStadiumTrackKit
    {
        public const float RoadWidth = StadiumTrackDimensions.RoadWidth;
        public const float KerbWidth = StadiumTrackDimensions.KerbWidth;
        public const float GrassWidth = StadiumTrackDimensions.GrassWidth;
        public const float RoadLift = 0.12f;
        public const float GrassLift = StadiumTrackDimensions.GrassLift;
        public const float KerbLift = 0.125f;
        public const float GrassSpeedMul = 0.7f;
        public const float GrassGripMul = 0.85f;
        // 2.6m + 0.9m thick: the wall corridor DEFINES the drivable area (Boaz) —
        // no car crosses it, not even launched off a crest at 300 km/h.
        public const float BarrierHeight = 2.6f;

        public static float RoadHalf => RoadWidth * 0.5f;
        public static float KerbInner => RoadHalf;
        public static float KerbOuter => RoadHalf + KerbWidth;
        public static float GrassInner => KerbOuter;
        public static float GrassOuter => GrassInner + GrassWidth;
        public static float FenceOffset => GrassOuter + 0.6f;

        /// <summary>
        /// Minimal reliable surface for first-try success: one continuous Road + one continuous Grass.
        /// No per-segment children for the drivable area. Call this when you need a clean loop on the first build.
        /// </summary>
        public static void BuildRoadAndGrassOnly(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed = true)
        {
            BuildRoad(parent, points, closed);
            // No kerb in this mode — tuck the grass 0.4m under the road edge so there is no
            // physics gap between asphalt (RoadHalf) and grass runoff.
            BuildGrass(parent, points, closed, RoadHalf - 0.4f);
            BuildCenterLine(parent, points, closed); // thin, non-intrusive
        }

        /// <summary>
        /// F1-style widened runoff pocket: between StartFrac..EndFrac of the lap, on the given
        /// side (−1 left / +1 right of travel), the grass apron grows by ExtraWidth and the
        /// fence moves out with it. Place these where losing control is part of the design.
        /// </summary>
        public struct RunoffZone
        {
            public float StartFrac;
            public float EndFrac;
            public int Side;
            public float ExtraWidth;

            public RunoffZone(float startFrac, float endFrac, int side, float extraWidth)
            {
                StartFrac = startFrac;
                EndFrac = endFrac;
                Side = side;
                ExtraWidth = extraWidth;
            }
        }

        // Fence ramps in/out over this lap fraction at zone edges so the chain stays connected.
        private const float ZoneRampFrac = 0.02f;

        /// <summary>
        /// Full dressed loop with zero physics gaps:
        /// road → kerb (red/white, solid) → grass (tucked under the kerb, −30% speed) → connected fence.
        /// Optional runoff zones widen grass + push the fence out in designated loss areas.
        /// </summary>
        public static void Build(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed = true,
            RunoffZone[] runoffZones = null)
        {
            BuildRoad(parent, points, closed);
            BuildKerb(parent, points, closed);
            // Tuck the grass 0.4m under the kerb so road→kerb→grass is one continuous floor.
            BuildGrass(parent, points, closed, KerbOuter - 0.4f);
            BuildRunoffAprons(parent, points, runoffZones);
            BuildFences(parent, points, closed, runoffZones);
            // Lane dashes + edge lines + shoulder bands replace the old thin center line
            // (a center line between two lane separators would just be clutter).
            BuildRoadMarkings(parent, points, closed);
        }

        /// <summary>
        /// Real road graphics: two dashed lane separators split the asphalt into three lanes
        /// (long rectangles, road-line proportions), solid white edge lines, and a darker
        /// painted shoulder band inside each edge so the road rim reads rich, not bare.
        /// White paint merges to one mesh, shoulder bands to another (two draw calls total).
        /// </summary>
        private static void BuildRoadMarkings(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            float lap = LapLength(points);
            if (lap < 50f) return;

            // Dashed lane lines at ±(RoadWidth/6): dash 6m, gap 10m, width 0.55m.
            // §9 road wear: roughly every third dash is FADED (worn paint) — collected
            // into a separate dimmer mesh so the wear pattern costs one extra draw call.
            float laneOffset = RoadWidth / 6f;
            const float dashLen = 6f;
            const float dashPeriod = 16f;
            Mesh paint = null;
            Mesh fadedPaint = null;
            int dashIndex = 0;

            foreach (int side in new[] { -1, 1 })
            {
                float nextAt = dashPeriod * 0.5f;
                for (int i = 1; i < points.Length; i++)
                {
                    if (points[i].Distance < nextAt) continue;
                    int start = i;
                    int end = i;
                    while (end < points.Length - 1 && points[end].Distance - points[start].Distance < dashLen)
                        end++;
                    if (end - start >= 2)
                    {
                        var slice = new FlatLoopTrackMesh.Point[end - start + 1];
                        System.Array.Copy(points, start, slice, 0, slice.Length);
                        var m = FlatLoopTrackMesh.BuildSideStripMesh(slice, laneOffset - 0.275f,
                            laneOffset + 0.275f, side, RoadLift + 0.012f, closed: false);
                        if (m != null)
                        {
                            bool faded = dashIndex % 3 == 1; // deterministic wear pattern
                            if (faded)
                                fadedPaint = fadedPaint == null ? m : FlatLoopTrackMesh.CombineMeshes(fadedPaint, m);
                            else
                                paint = paint == null ? m : FlatLoopTrackMesh.CombineMeshes(paint, m);
                        }
                        dashIndex++;
                    }
                    nextAt += dashPeriod;
                }
            }

            if (fadedPaint != null)
            {
                fadedPaint.RecalculateBounds();
                var fadedGo = new GameObject("RoadMarkings_Worn");
                fadedGo.transform.SetParent(parent, false);
                fadedGo.AddComponent<MeshFilter>().sharedMesh = fadedPaint;
                // half-erased paint: closer to the asphalt tone, fully matte
                fadedGo.AddComponent<MeshRenderer>().sharedMaterial =
                    Lit(new Color(0.5f, 0.5f, 0.54f), 0.25f);
            }

            // Solid edge lines hugging the kerbs.
            foreach (int side in new[] { -1, 1 })
            {
                var edge = FlatLoopTrackMesh.BuildSideStripMesh(points, RoadHalf - 0.55f, RoadHalf - 0.15f,
                    side, RoadLift + 0.012f, closed);
                paint = FlatLoopTrackMesh.CombineMeshes(paint, edge);
            }

            if (paint != null)
            {
                paint.RecalculateBounds();
                var go = new GameObject("RoadMarkings");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = paint;
                go.AddComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.88f, 0.9f, 0.94f), 0.32f); // §9 matte paint
            }

            // Painted shoulder band between the edge line and the lane area — the "expensive"
            // dark rim that keeps the road margins from looking bare.
            Mesh shoulders = null;
            foreach (int side in new[] { -1, 1 })
            {
                var band = FlatLoopTrackMesh.BuildSideStripMesh(points, RoadHalf - 2.1f, RoadHalf - 0.65f,
                    side, RoadLift + 0.008f, closed);
                shoulders = FlatLoopTrackMesh.CombineMeshes(shoulders, band);
            }
            if (shoulders != null)
            {
                shoulders.RecalculateBounds();
                var go = new GameObject("RoadShoulders");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = shoulders;
                // §9 worn edges: scuffed matte rim with the asphalt grain reused at a
                // tighter scale — reads as scratched/patched margins, zero new textures.
                var shoulderMat = Lit(new Color(0.12f, 0.12f, 0.15f), 0.2f);
                shoulderMat.mainTexture = MakeAsphaltNoise(128);
                shoulderMat.mainTextureScale = new Vector2(8f, 140f);
                go.AddComponent<MeshRenderer>().sharedMaterial = shoulderMat;
            }
        }

        /// <summary>
        /// Asphalt with WEAR. Same patchy-noise base as <see cref="MakeAsphaltNoise"/>, plus
        /// the two things that separate a race surface from a grey ribbon:
        ///
        ///  · **Wheel tracks** — cars run the same two lines lap after lap and polish them
        ///    darker and smoother than the asphalt beside them. This is the single strongest
        ///    "this track gets used" cue, and it costs nothing at runtime.
        ///  · **Rim grime** — dirt and marbles collect at the road edge, so the outer strip
        ///    is dirtier than the racing surface.
        ///
        /// Requires U to map ONCE across the road (see BuildRoad) — both features are
        /// functions of position across the width, so a repeating U would tile them.
        /// </summary>

        /// <summary>
        /// Smoothness map for the road, matched to <see cref="MakeAsphaltSurface"/>: matte
        /// asphalt, POLISHED wheel tracks, dull grime at the rim. Smoothness rides in alpha,
        /// which is where URP/Lit's _MetallicGlossMap reads it from; RGB is metallic and
        /// stays black because asphalt is a dielectric.
        /// </summary>
        private static Texture2D MakeRoadGlossMap(int size)
        {
            const float TrackA = 0.34f, TrackB = 0.66f, TrackHalfWidth = 0.075f;
            const float MatteAsphalt = 0.22f, PolishedTrack = 0.62f, RimGrime = 0.10f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat
            };
            var px = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);

                    float wear = Mathf.Max(
                        1f - Mathf.Abs(u - TrackA) / TrackHalfWidth,
                        1f - Mathf.Abs(u - TrackB) / TrackHalfWidth);
                    wear = Mathf.Clamp01(wear);
                    wear = wear * wear * (3f - 2f * wear);

                    float smooth = Mathf.Lerp(MatteAsphalt, PolishedTrack, wear);

                    // Break the polish up so it reads as worn stone, not a painted stripe.
                    float mottle = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                    smooth *= Mathf.Lerp(0.82f, 1.12f, mottle);

                    float rim = Mathf.Clamp01((Mathf.Abs(u - 0.5f) - 0.42f) / 0.08f);
                    smooth = Mathf.Lerp(smooth, RimGrime, rim);

                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(smooth) * 255f), 0, 255);
                    px[y * size + x] = new Color32(0, 0, 0, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        private static Texture2D MakeAsphaltSurface(int size, bool wheelTracks)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat
            };
            var px = new Color32[size * size];

            // Wheel tracks sit either side of centre, roughly where a car's wheels fall.
            const float TrackA = 0.34f, TrackB = 0.66f, TrackHalfWidth = 0.075f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);   // across the road

                    // Base asphalt. Frequencies scaled up with the resolution so the grain
                    // stays fine rather than turning into blobs at 512.
                    // Amplitudes kept low on purpose: the old 0.72 + 0.35*patches ran past
                    // 1.0 and clipped to white across big areas, which flattened the surface
                    // AND swallowed the wear below. Range here stays inside ~0.78..0.96.
                    float patches = Mathf.PerlinNoise(x * 0.010f, y * 0.010f);
                    float grain = Mathf.PerlinNoise(x * 0.175f, y * 0.175f);
                    float v = 0.80f + patches * 0.14f + (grain - 0.5f) * 0.16f;

                    if (wheelTracks)
                    {
                        // Darken smoothly toward the centre of each wheel track.
                        float wear = Mathf.Max(
                            1f - Mathf.Abs(u - TrackA) / TrackHalfWidth,
                            1f - Mathf.Abs(u - TrackB) / TrackHalfWidth);
                        wear = Mathf.Clamp01(wear);
                        wear = wear * wear * (3f - 2f * wear);        // soft shoulders
                        v *= Mathf.Lerp(1f, 0.62f, wear);

                        // Polished tracks are also less patchy — wear evens the surface out.
                        v = Mathf.Lerp(v, v * 0.97f + 0.02f, wear);

                        // Grime at the rim: last 8% of each side gets dirtier.
                        float rim = Mathf.Clamp01((Mathf.Abs(u - 0.5f) - 0.42f) / 0.08f);
                        v *= Mathf.Lerp(1f, 0.78f, rim);
                    }

                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    px[y * size + x] = new Color32(b, b, b, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        private static Texture2D MakeAsphaltNoise(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Two octaves of patchy wear + fine speckle grain.
                    float patches = Mathf.PerlinNoise(x * 0.02f, y * 0.02f);
                    float grain = Mathf.PerlinNoise(x * 0.35f, y * 0.35f);
                    float v = 0.72f + patches * 0.35f + (grain - 0.5f) * 0.22f;
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    px[y * size + x] = new Color32(b, b, b, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // Outer edge of the regular grass ring in full-dressed mode (grass tucks 0.4 under kerb).
        private static float GrassOuterEdge => KerbOuter - 0.4f + GrassWidth;

        private static float LapLength(FlatLoopTrackMesh.Point[] points) =>
            points.Length > 1 ? points[points.Length - 1].Distance : 0f;

        private static float ZoneExtra(RunoffZone[] zones, float frac, int side)
        {
            if (zones == null) return 0f;
            float extra = 0f;
            foreach (var z in zones)
            {
                if (z.Side != side || frac < z.StartFrac || frac > z.EndFrac) continue;
                float rampIn = Mathf.InverseLerp(z.StartFrac, z.StartFrac + ZoneRampFrac, frac);
                float rampOut = Mathf.InverseLerp(z.EndFrac, z.EndFrac - ZoneRampFrac, frac);
                extra = Mathf.Max(extra, z.ExtraWidth * Mathf.Min(rampIn, rampOut));
            }
            return extra;
        }

        private static void BuildRunoffAprons(Transform parent, FlatLoopTrackMesh.Point[] points,
            RunoffZone[] zones)
        {
            if (zones == null || zones.Length == 0) return;
            float lap = LapLength(points);
            if (lap < 1f) return;

            var mat = Lit(new Color(0.52f, 0.62f, 0.26f), 0.2f); // runoff — warm mowed green-gold
            int apronIndex = 0;

            foreach (var z in zones)
            {
                // Full-width region only (fence ramps live just outside it, see BuildFenceSide).
                float s = z.StartFrac + ZoneRampFrac;
                float e = z.EndFrac - ZoneRampFrac;
                var slice = new List<FlatLoopTrackMesh.Point>();
                foreach (var pt in points)
                {
                    float frac = pt.Distance / lap;
                    if (frac >= s && frac <= e) slice.Add(pt);
                }
                if (slice.Count < 2) continue;

                // Tucks 0.4m under the grass ring outer edge — one continuous floor outward.
                var mesh = FlatLoopTrackMesh.BuildSideStripMesh(slice.ToArray(),
                    GrassOuterEdge - 0.4f, GrassOuterEdge + z.ExtraWidth, z.Side, GrassLift, closed: false);
                if (mesh == null) continue;
                mesh.RecalculateBounds();

                var go = new GameObject($"RunoffApron_{apronIndex++}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                ApplyTrackLayer(go);
                var col = go.AddComponent<MeshCollider>();
                col.sharedMesh = mesh;
                col.convex = false;
                TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Runoff, GrassSpeedMul, GrassGripMul);
            }
        }

        private static void BuildRoad(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var mesh = FlatLoopTrackMesh.BuildRoadMesh(points, RoadWidth, RoadLift, closed);
            if (mesh == null) return;

            mesh.RecalculateBounds();

            var go = new GameObject("Road");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            // Day asphalt (reference: deep blue-grey) with generated grain — never flat-smooth.
            // warm charcoal asphalt — sits in the sunset light instead of fighting it blue.
            // §9 road wear: MATTE (0.28) — the old 0.55 read shiny/fake in direct light.
            var roadMat = Lit(new Color(0.2f, 0.18f, 0.21f), 0.28f);
            // U tiles ONCE across the width now (was 3x). The markings, kerbs and grain were
            // already here — what the surface lacked was WEAR, and wear is a feature of
            // position across the road: tyres polish two tracks into the asphalt and grime
            // collects at the rim. None of that can be baked while U repeats three times,
            // because every across-width feature would repeat with it. Resolution is raised
            // to 512 to pay for the wider stretch, and the grain frequency raised with it.
            roadMat.mainTexture = MakeAsphaltSurface(512, wheelTracks: true);
            roadMat.mainTextureScale = new Vector2(1f, 60f); // grain still stretches along the lap

            // Wear has to live in SMOOTHNESS, not just albedo. The asphalt colour is
            // near-black by art direction, so darkening it further is invisible: a 38%
            // albedo drop on a 0.16-luminance surface is a couple of screen values and
            // tonemapping eats it. Verified by rendering it — the albedo-only version
            // showed nothing at all.
            //
            // Real wheel tracks are POLISHED: they reflect more than the asphalt beside
            // them. Driving smoothness instead makes the wear appear and disappear with
            // the light, which is both physically right and actually legible on a dark road.
            var glossMap = MakeRoadGlossMap(512);
            roadMat.SetTexture("_MetallicGlossMap", glossMap);
            roadMat.SetTextureScale("_MetallicGlossMap", new Vector2(1f, 60f));
            roadMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            roadMat.SetFloat("_Smoothness", 1f);   // map supplies the value; this scales it
            roadMat.SetFloat("_Metallic", 0f);
            go.AddComponent<MeshRenderer>().sharedMaterial = roadMat;

            ApplyTrackLayer(go);
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = false;
            TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Asphalt, 1f, 1f);
        }

        private static void BuildKerb(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            // Classic racing kerbs: red / white, exactly like the reference.
            var red = Lit(new Color(0.92f, 0.15f, 0.12f), 0.45f);
            var white = Lit(new Color(0.95f, 0.95f, 0.93f), 0.45f);
            BuildKerbSide(parent, "Kerb_Left", points, closed, -1, red, white);
            BuildKerbSide(parent, "Kerb_Right", points, closed, 1, red, white);
            // The striped segments above are visual-only; one continuous invisible strip per side
            // carries the physics so a wheel crossing road→kerb→grass never finds a hole.
            BuildKerbPhysicsSide(parent, "Kerb_Collider_Left", points, closed, -1);
            BuildKerbPhysicsSide(parent, "Kerb_Collider_Right", points, closed, 1);
        }

        private static void BuildKerbPhysicsSide(Transform parent, string name,
            FlatLoopTrackMesh.Point[] points, bool closed, int side)
        {
            // Tucked 0.3m under the road edge and running to the kerb's outer edge
            // (the grass tucks 0.4m under THIS strip in Build()).
            var mesh = FlatLoopTrackMesh.BuildSideStripMesh(points, RoadHalf - 0.3f, KerbOuter, side, KerbLift, closed);
            if (mesh == null) return;
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ApplyTrackLayer(go);
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = false;
            // Kerb rides almost like asphalt — a touch slower/looser so cutting has a mild cost.
            TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Asphalt, 0.95f, 0.95f);
        }

        private static void BuildKerbSide(Transform parent, string name, FlatLoopTrackMesh.Point[] points,
            bool closed, int side, Material red, Material white)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            // ~4m red/white stripes, but merged into ONE red mesh + ONE white mesh per side —
            // two draw calls instead of thousands of objects on long circuits.
            const float stripeLen = 4f;
            Mesh redMesh = null, whiteMesh = null;
            int stripeStart = 0, stripe = 0;
            float acc = 0f;
            int n = points.Length;
            int segCount = closed ? n : n - 1;

            for (int i = 1; i <= segCount; i++)
            {
                acc += Vector3.Distance(points[i - 1].Center, points[i % n].Center);
                // A strip mesh needs ≥3 points — never close a stripe after a single segment.
                if ((acc < stripeLen || i - stripeStart < 2) && i < segCount) continue;
                acc = 0f;

                int count = i - stripeStart + 1;
                var slice = new FlatLoopTrackMesh.Point[count];
                for (int k = 0; k < count; k++)
                    slice[k] = points[(stripeStart + k) % n];

                var part = FlatLoopTrackMesh.BuildSideStripMesh(slice, KerbInner, KerbOuter, side, KerbLift,
                    closed: false);
                if (part != null)
                {
                    if (stripe % 2 == 0)
                        redMesh = redMesh == null ? part : FlatLoopTrackMesh.CombineMeshes(redMesh, part);
                    else
                        whiteMesh = whiteMesh == null ? part : FlatLoopTrackMesh.CombineMeshes(whiteMesh, part);
                }

                stripeStart = i;
                stripe++;
            }

            AddKerbHalf(root.transform, "Stripes_Red", redMesh, red);
            AddKerbHalf(root.transform, "Stripes_White", whiteMesh, white);
        }

        private static void AddKerbHalf(Transform parent, string name, Mesh mesh, Material mat)
        {
            if (mesh == null) return;
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void BuildGrass(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed,
            float innerEdge = -1f)
        {
            // innerEdge < 0 → default (grass starts outside the kerb). Otherwise tuck grass under
            // the road edge to close the road→runoff physics gap in road-and-grass-only mode.
            float inner = innerEdge >= 0f ? innerEdge : GrassInner;
            float outer = innerEdge >= 0f ? innerEdge + GrassWidth : GrassOuter;

            var mat = Lit(new Color(0.3f, 0.54f, 0.2f), 0.2f); // warm cartoon grass (sunset key)
            var left = FlatLoopTrackMesh.BuildSideStripMesh(points, inner, outer, -1, GrassLift, closed);
            var right = FlatLoopTrackMesh.BuildSideStripMesh(points, inner, outer, 1, GrassLift, closed);
            var combined = FlatLoopTrackMesh.CombineMeshes(left, right);
            if (combined == null) return;

            combined.RecalculateBounds();

            var go = new GameObject("Grass");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = combined;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            ApplyTrackLayer(go);
            // Solid runoff surface — a wheel leaving the asphalt lands here (slow) instead of falling.
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = combined;
            col.convex = false;
            TrackSurfaceProfile.Configure(go, TrackSurfaceProfile.SurfaceKind.Runoff, GrassSpeedMul, GrassGripMul);

            BuildEmbankments(parent, points, closed, outer);
        }

        /// <summary>
        /// Earth embankments: sloped skirts from the grass edge down to the flat ground
        /// plane, so ELEVATED track sections (GP hills) never float in mid-air. The inner
        /// edge follows the road's elevation; the outer edge sits at ground level.
        /// Visual only — the grass collider + ground plane already handle physics.
        /// </summary>
        private static void BuildEmbankments(Transform parent, FlatLoopTrackMesh.Point[] points,
            bool closed, float innerOffset)
        {
            int n = points.Length;
            if (n < 3) return;

            float minY = float.MaxValue;
            for (int i = 0; i < n; i++) minY = Mathf.Min(minY, points[i].Center.y);
            float groundY = minY - 1.15f; // just above the DriftGround plane (builder puts it at -1.2)
            float outerOffset = innerOffset + 9f;

            var mat = Lit(new Color(0.42f, 0.32f, 0.2f), 0.15f); // warm earth
            var root = new GameObject("Embankments");
            root.transform.SetParent(parent, false);

            foreach (int side in new[] { -1, 1 })
            {
                var verts = new List<Vector3>(n * 2);
                var tris = new List<int>(n * 6);
                for (int i = 0; i < n; i++)
                {
                    var p = points[i];
                    Vector3 inner = p.Center + p.Right * (side * innerOffset);
                    inner.y = p.Center.y + GrassLift - 0.03f;
                    Vector3 outerV = p.Center + p.Right * (side * outerOffset);
                    outerV.y = groundY;
                    verts.Add(inner);   // 2i
                    verts.Add(outerV);  // 2i+1
                }
                int quads = closed ? n : n - 1;
                for (int i = 0; i < quads; i++)
                {
                    int i0 = i * 2, o0 = i * 2 + 1;
                    int i1 = ((i + 1) % n) * 2, o1 = ((i + 1) % n) * 2 + 1;
                    if (side > 0)
                    {
                        tris.AddRange(new[] { i0, o0, o1, i0, o1, i1 });
                    }
                    else
                    {
                        // mirrored side flips winding — same lesson as the side strips
                        tris.AddRange(new[] { i0, o1, o0, i0, i1, o1 });
                    }
                }

                var mesh = new Mesh { name = $"Embankment_{(side < 0 ? "L" : "R")}" };
                mesh.SetVertices(verts);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var go = new GameObject(mesh.name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        private static void BuildFences(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed,
            RunoffZone[] zones = null)
        {
            BuildFenceSide(parent, "Fence_Left", points, closed, -1, zones);
            BuildFenceSide(parent, "Fence_Right", points, closed, 1, zones);
        }

        private static void BuildFenceSide(Transform parent, string name, FlatLoopTrackMesh.Point[] points,
            bool closed, int side, RunoffZone[] zones = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            // teal masts for the big cloth flags (kept — the flags stay)
            var postMat = Lit(new Color(0.09f, 0.34f, 0.38f), 0.4f);
            // CONCRETE WALL look (Boaz: the thin rope fence was too flimsy — thick,
            // game-y barrier): light concrete body + alternating red/white cap stripe.
            var concreteMat = Lit(new Color(0.78f, 0.77f, 0.73f), 0.15f);
            var railRed = Lit(new Color(0.92f, 0.15f, 0.12f), 0.45f);
            var railWhite = Lit(new Color(0.95f, 0.95f, 0.93f), 0.45f);

            // Pass 1 — fence nodes with curvature-adaptive spacing: every ~12m on straights,
            // but as soon as the heading turns ~10° a node is forced, so the chain hugs the
            // corner arcs instead of cutting across them with long chords.
            const float straightSpacing = 12f;
            const float curveMinSpacing = 2.5f;
            const float turnAngleDeg = 10f;
            var bases = new List<Vector3>();
            float lap = LapLength(points);
            float acc = straightSpacing;
            Vector3 lastTangent = Vector3.zero;
            float lastExtra = 0f;
            int n = points.Length;
            int segCount = closed ? n : n - 1;
            for (int i = 0; i < segCount; i++)
            {
                if (i > 0)
                    acc += Vector3.Distance(points[i - 1].Center, points[i].Center);

                float extra = lap > 1f ? ZoneExtra(zones, points[i].Distance / lap, side) : 0f;
                Vector3 tangent = points[i].Tangent.sqrMagnitude > 0.01f ? points[i].Tangent.normalized : Vector3.forward;
                bool turned = lastTangent != Vector3.zero && Vector3.Angle(lastTangent, tangent) >= turnAngleDeg;
                // Extra node whenever the runoff width is changing, so the fence ramps smoothly.
                bool widthChanging = Mathf.Abs(extra - lastExtra) > 0.6f && acc >= curveMinSpacing;
                if (acc < straightSpacing && !(turned && acc >= curveMinSpacing) && !widthChanging) continue;

                acc = 0f;
                lastTangent = tangent;
                lastExtra = extra;
                bases.Add(Lateral(points[i], side * (FenceOffset + extra)));
            }
            if (bases.Count < 2) return;

            // NOTE: bases[] are in TRACK-LOCAL space (the centerline is recentered around the
            // root). Children must therefore use LOCAL position/rotation — world setters shift
            // the whole fence by the track's world offset (visible on the GP layout).
            // Flags are UNLIT flat color — cloth mesh is double-sided, lit shading breaks on it.
            var flagMat = Unlit(new Color(0.85f, 0.1f, 0.09f));
            var flagWhite = Unlit(new Color(0.95f, 0.92f, 0.82f));                 // warm cream
            var flagCyan = Unlit(new Color(0.15f, 0.75f, 0.8f));                   // the cyan pair
            for (int i = 0; i < bases.Count; i++)
            {
                // Big cloth flags waving in the wind on tall poles, all around the lap.
                if (i % 3 != 0) continue;
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pole.name = $"Post_{i}_FlagPole";
                pole.transform.SetParent(root.transform, false);
                pole.transform.localPosition = bases[i] + Vector3.up * 3.8f;
                pole.transform.localScale = new Vector3(0.14f, 6.4f, 0.14f);       // TALL masts
                pole.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                Object.DestroyImmediate(pole.GetComponent<Collider>());

                var frames = LoadFlagFrames();
                if (frames == null) continue; // FBX not imported yet — flags appear on next build
                var flag = new GameObject($"Post_{i}_Flag");
                flag.transform.SetParent(root.transform, false);
                flag.transform.localPosition = bases[i] + Vector3.up * 6.9f;
                flag.transform.localRotation = Quaternion.Euler(0f, (i * 53) % 360, 0f);
                flag.transform.localScale = Vector3.one * 4.6f; // MASSIVE banner flags
                var waving = flag.AddComponent<RacingProject.Environment.WavingFlag>();
                waving.Configure(frames, i * 3.7f); // spread phases so they don't wave in sync
                int fi = i / 3;
                flag.GetComponent<MeshRenderer>().sharedMaterial =
                    fi % 3 == 0 ? flagMat : fi % 3 == 1 ? flagCyan : flagWhite;    // red/cyan/cream
            }

            // Pass 2 — rails and walls span post-to-post (wrapping when closed), so the chain
            // has no gaps on curves: every link starts exactly where the previous one ended.
            int linkCount = closed ? bases.Count : bases.Count - 1;
            for (int i = 0; i < linkCount; i++)
            {
                Vector3 a = bases[i];
                Vector3 b = bases[(i + 1) % bases.Count];
                Vector3 dir = b - a;
                float len = dir.magnitude;
                if (len < 0.5f) continue;
                var rot = Quaternion.LookRotation(dir / len, Vector3.up);

                // THE WALL: thick concrete body — reads solid at 300 km/h. It extends
                // 1.5m BELOW its base line: fence bases ride the ROAD height, but the
                // meadow beside the road digs up to ~1m lower, which left a crawl gap
                // under the wall (cars escaped the track through it — Boaz screenshot).
                // The skirt buries into any terrain, sealing the corridor completely.
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = $"Fence_Wall_{i}";
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = (a + b) * 0.5f + Vector3.up * 0.1f;
                body.transform.localRotation = rot;
                body.transform.localScale = new Vector3(0.9f, 3.2f, len * 1.03f);
                body.GetComponent<MeshRenderer>().sharedMaterial = concreteMat;
                Object.DestroyImmediate(body.GetComponent<Collider>());

                // striped cap: alternating red/white (theme recolors hook onto "Rail_")
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = $"Rail_{i}";
                cap.transform.SetParent(root.transform, false);
                cap.transform.localPosition = (a + b) * 0.5f + Vector3.up * 1.81f;
                cap.transform.localRotation = rot;
                cap.transform.localScale = new Vector3(0.98f, 0.22f, len * 1.03f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? railRed : railWhite;
                Object.DestroyImmediate(cap.GetComponent<Collider>());

                // SPONSOR BOARD on top of the wall every ~9 links, facing the track
                if (i % 9 == 4 && len > 7f)
                {
                    var boardMat = TrackAdBoards.GetMaterial(i / 9);
                    var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    frame.name = $"Fence_AdFrame_{i}";
                    frame.transform.SetParent(root.transform, false);
                    frame.transform.localPosition = (a + b) * 0.5f + Vector3.up * 3.1f;
                    frame.transform.localRotation = rot;
                    frame.transform.localScale = new Vector3(0.28f, 2.1f, Mathf.Min(7.5f, len * 0.8f));
                    frame.GetComponent<MeshRenderer>().sharedMaterial = concreteMat;
                    Object.DestroyImmediate(frame.GetComponent<Collider>());

                    var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    face.name = $"Fence_AdFace_{i}";
                    face.transform.SetParent(frame.transform, false);
                    // quad faces its -Z viewer; push toward the track side and turn inward
                    face.transform.localPosition = new Vector3(-side * 0.62f, 0f, 0f);
                    face.transform.localRotation = Quaternion.Euler(0f, side * 90f, 0f);
                    face.transform.localScale = new Vector3(0.96f, 0.86f, 1f);
                    face.GetComponent<MeshRenderer>().sharedMaterial = boardMat;
                    Object.DestroyImmediate(face.GetComponent<Collider>());
                }

                var wall = new GameObject($"Wall_{i}");
                wall.transform.SetParent(root.transform, false);
                // collider spans 3m BELOW the base up to BarrierHeight — no under-gap
                // survives any terrain dip beside the road
                wall.transform.localPosition = a + dir * 0.5f + Vector3.up * ((BarrierHeight - 3f) * 0.5f);
                wall.transform.localRotation = rot;
                ApplyTrackLayer(wall);
                var box = wall.AddComponent<BoxCollider>();
                // 3% overlength so neighboring walls overlap at the joints instead of leaving slits.
                box.size = new Vector3(0.9f, BarrierHeight + 3f, len * 1.03f);
                TrackSurfaceProfile.Configure(wall, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f);
            }
        }

        private static void BuildCenterLine(Transform parent, FlatLoopTrackMesh.Point[] points, bool closed)
        {
            var mesh = FlatLoopTrackMesh.BuildSideStripMesh(points, -0.15f, 0.15f, 1, RoadLift + 0.02f, closed);
            if (mesh == null) return;

            var go = new GameObject("CenterLine");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            // Clean white center line, matching the bold day markings.
            go.AddComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.9f, 0.92f, 0.95f), 0.5f);
        }

        private static Vector3 Lateral(FlatLoopTrackMesh.Point pt, float lateral) =>
            pt.Center + pt.Right * lateral + Vector3.up * RoadLift;

        private static Material Lit(Color c, float smooth = 0.35f)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            mat.SetFloat("_Smoothness", smooth);
            return mat;
        }

        private static Mesh[] _flagFramesCache;

        /// <summary>Baked Blender cloth frames, sorted by name (FlagF_00..15). Null until imported.</summary>
        private static Mesh[] LoadFlagFrames()
        {
            if (_flagFramesCache != null && _flagFramesCache.Length > 0 && _flagFramesCache[0] != null)
                return _flagFramesCache;
            var assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(
                "Assets/_Project/Art/Models/RQ_FlagFrames.fbx");
            var frames = new List<Mesh>();
            foreach (var a in assets)
                if (a is Mesh m) frames.Add(m);
            if (frames.Count == 0)
            {
                Debug.LogWarning("[TRACK] RQ_FlagFrames.fbx not imported yet — fence flags skipped this build.");
                return null;
            }
            frames.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            _flagFramesCache = frames.ToArray();
            return _flagFramesCache;
        }

        private static Material Unlit(Color c)
        {
            return new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = c };
        }

        private static Material LitEmissive(Color c, float strength)
        {
            var mat = Lit(c, 0.6f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", c * strength);
            return mat;
        }

        private static void ApplyTrackLayer(GameObject go)
        {
            int layer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            if (layer >= 0) go.layer = layer;
        }
    }
}
