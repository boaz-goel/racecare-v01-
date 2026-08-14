using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// THEME ENGINE v1 (Boaz: "stretch the edge of our design ability") — a track
    /// builder that takes a ThemeSpec (palette, sky, materials, props, obstacles,
    /// ambient FX, village style) and produces a complete themed world on a verified
    /// layout. First series: GREEK MYTHOLOGY —
    ///   43 · HADES      — the world of the dead: basalt road, obsidian spires,
    ///                     lava pools, ghost village, ember-souls in the air
    ///   44 · APHRODITE  — pink cloud heaven: rolling sky-waves, marble columns,
    ///                     heart gates, pastel cottages, falling rose petals
    ///   45 · ZEUS       — Olympus: a climb between GIANT boulders and temples,
    ///                     storm light, real lightning on the horizon
    /// The layout skeleton is the verified Tropicana v2 loop (closure 3%, min
    /// separation 158m) with per-theme scale/mirror/elevation — three tracks that
    /// FEEL completely different on proven geometry. Design language captured in
    /// .cursor/skills/theme-worlds/SKILL.md for the next series (12 months, weather).
    /// </summary>
    public static class MythTrackBuilders
    {
        // ------------------------------------------------------------ THEME SPEC
        private class ThemeSpec
        {
            public string Name;
            public float K;                 // layout scale
            public bool Mirror;             // negate turns — mirrored twin layout
            public Color Road, KerbDark, KerbLight, Wall, Ground, Grass;
            public bool RoadGrunge;
            public Color SkyTint, SkyGround, Fog;
            public float FogStart, FogEnd, Atmosphere;
            public Color SunColor; public float SunIntensity; public Vector3 SunEuler;
            public Color AmbientSky, AmbientEquator, AmbientGround;
            public Color MountainNear, MountainFar;
            public float MountainHeightMul;
            public Color[] VillageWalls; public Color VillageRoof;
            public RacingProject.Environment.ThemeAmbientFx.Mode Fx;
            public System.Action<Transform, ThemeCtx> Props;      // theme scatter
            public System.Action<Transform, ThemeCtx, Vector3, Vector3> Obstacle; // pinch pillar
        }

        private class ThemeCtx
        {
            public Vector3[] Raw;
            public Vector3 Off;
            public Dictionary<string, float> Frac;
            public float Total;
            public Shader Lit;
        }

        // ------------------------------------------------------------- MENUS
        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/43 · Build Myth: HADES (Underworld)", priority = 156)]
        public static void BuildHades() => Build(HadesSpec());

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/44 · Build Myth: APHRODITE (Cloud Heaven)", priority = 157)]
        public static void BuildAphrodite() => Build(AphroditeSpec());

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/45 · Build Myth: ZEUS (Olympus)", priority = 158)]
        public static void BuildZeus() => Build(ZeusSpec());

        // ------------------------------------------------------------- SPECS
        private static ThemeSpec HadesSpec() => new ThemeSpec
        {
            Name = "HADES",
            K = 1.0f,
            Mirror = true,
            Road = new Color(0.12f, 0.10f, 0.13f),
            KerbDark = new Color(0.05f, 0.05f, 0.07f),      // obsidian
            KerbLight = new Color(0.85f, 0.80f, 0.70f),     // bone
            Wall = new Color(0.16f, 0.12f, 0.18f),
            Ground = new Color(0.16f, 0.13f, 0.16f),
            Grass = new Color(0.20f, 0.15f, 0.18f),
            RoadGrunge = true,
            SkyTint = new Color(0.16f, 0.08f, 0.20f),
            SkyGround = new Color(0.35f, 0.10f, 0.12f),
            Fog = new Color(0.20f, 0.08f, 0.13f),
            FogStart = 60f, FogEnd = 900f, Atmosphere = 0.35f,
            SunColor = new Color(1f, 0.45f, 0.35f), SunIntensity = 0.7f,
            SunEuler = new Vector3(32f, -60f, 0f),
            AmbientSky = new Color(0.25f, 0.12f, 0.28f),
            AmbientEquator = new Color(0.30f, 0.12f, 0.15f),
            AmbientGround = new Color(0.12f, 0.06f, 0.10f),
            MountainNear = new Color(0.10f, 0.06f, 0.14f),
            MountainFar = new Color(0.16f, 0.08f, 0.20f),
            MountainHeightMul = 1.25f,
            VillageWalls = new[] { new Color(0.20f, 0.16f, 0.22f), new Color(0.16f, 0.13f, 0.19f) },
            VillageRoof = new Color(0.09f, 0.06f, 0.12f),
            Fx = RacingProject.Environment.ThemeAmbientFx.Mode.Embers,
            Props = HadesProps,
            Obstacle = ObsidianShard
        };

        private static ThemeSpec AphroditeSpec() => new ThemeSpec
        {
            Name = "APHRODITE",
            K = 1.15f,
            Mirror = false,
            Road = new Color(0.44f, 0.40f, 0.50f),
            KerbDark = new Color(1f, 0.50f, 0.66f),         // rose
            KerbLight = new Color(0.99f, 0.96f, 0.97f),
            Wall = new Color(0.97f, 0.90f, 0.93f),
            Ground = new Color(0.98f, 0.80f, 0.88f),
            Grass = new Color(0.96f, 0.72f, 0.84f),
            RoadGrunge = false,
            SkyTint = new Color(0.72f, 0.45f, 0.60f),
            SkyGround = new Color(1f, 0.86f, 0.90f),
            Fog = new Color(1f, 0.83f, 0.90f),
            FogStart = 250f, FogEnd = 2200f, Atmosphere = 0.5f,
            SunColor = new Color(1f, 0.92f, 0.93f), SunIntensity = 1.15f,
            SunEuler = new Vector3(38f, -25f, 0f),
            AmbientSky = new Color(0.95f, 0.75f, 0.85f),
            AmbientEquator = new Color(0.98f, 0.82f, 0.86f),
            AmbientGround = new Color(0.85f, 0.65f, 0.75f),
            MountainNear = new Color(1f, 0.90f, 0.94f),     // cloud stacks, not rock
            MountainFar = new Color(0.98f, 0.84f, 0.92f),
            MountainHeightMul = 0.7f,
            VillageWalls = new[] { new Color(0.80f, 0.95f, 0.88f), new Color(1f, 0.95f, 0.75f),
                                   new Color(1f, 0.80f, 0.86f) },
            VillageRoof = new Color(0.99f, 0.97f, 0.96f),
            Fx = RacingProject.Environment.ThemeAmbientFx.Mode.Petals,
            Props = AphroditeProps,
            Obstacle = HeartColumn
        };

        private static ThemeSpec ZeusSpec() => new ThemeSpec
        {
            Name = "ZEUS",
            K = 1.25f,
            Mirror = true,
            Road = new Color(0.55f, 0.55f, 0.58f),
            KerbDark = new Color(1f, 0.80f, 0.20f),         // olympian gold
            KerbLight = new Color(0.97f, 0.97f, 0.95f),
            Wall = new Color(0.86f, 0.86f, 0.88f),          // marble
            Ground = new Color(0.45f, 0.48f, 0.42f),
            Grass = new Color(0.50f, 0.53f, 0.45f),
            RoadGrunge = true,
            SkyTint = new Color(0.35f, 0.45f, 0.60f),
            SkyGround = new Color(0.75f, 0.78f, 0.80f),
            Fog = new Color(0.70f, 0.75f, 0.82f),
            FogStart = 300f, FogEnd = 2600f, Atmosphere = 0.85f,
            SunColor = new Color(0.95f, 0.97f, 1f), SunIntensity = 1.2f,
            SunEuler = new Vector3(55f, 20f, 0f),
            AmbientSky = new Color(0.60f, 0.68f, 0.80f),
            AmbientEquator = new Color(0.62f, 0.65f, 0.68f),
            AmbientGround = new Color(0.35f, 0.38f, 0.34f),
            MountainNear = new Color(0.42f, 0.44f, 0.48f),
            MountainFar = new Color(0.55f, 0.58f, 0.65f),
            MountainHeightMul = 2.3f, // Boaz enlarged them by hand and loved it — baked in
            VillageWalls = new[] { new Color(0.94f, 0.93f, 0.90f), new Color(0.88f, 0.87f, 0.84f) },
            VillageRoof = new Color(0.75f, 0.35f, 0.22f),   // terracotta
            Fx = RacingProject.Environment.ThemeAmbientFx.Mode.Storm, // rain + lightning
            Props = ZeusProps,
            Obstacle = BoulderGate
        };

        // ------------------------------------------------------------- PIPELINE
        private static void Build(ThemeSpec spec)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning($"[MYTH] Exit Play Mode first.");
                return;
            }

            var frac = new Dictionary<string, float>();
            var raw = BuildLayout(spec.K, spec.Mirror, spec.Name, frac);
            if (!DrivingTestTrackBuilder.BuildFromPolyline(raw, $"Myth: {spec.Name}", null))
            {
                EditorUtility.DisplayDialog($"{spec.Name} build failed",
                    "Drivability check failed. See Console.", "OK");
                return;
            }

            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root == null) return;

            // OFF-THEME PURGE (Boaz: "remove the buildings from the myth tracks") —
            // the generic dressing kit sprinkles city scenery on every build; none of
            // it belongs on Olympus or in the underworld.
            string[] doomed =
            {
                "Scenery_Billboard", "Scenery_Crane", "Scenery_Warehouse", "Scenery_Horizon",
                "Scenery_MidBuilding", "Scenery_ControlTower", "Scenery_IndTruck",
                "Scenery_Parked", "Scenery_PaddockVan", "Scenery_PowerPole", "Scenery_PowerWire",
                "Scenery_BannerPlane", "Scenery_Grandstand", "Scenery_Fan", "Scenery_Tree",
                "Scenery_Bush", "Scenery_Tuft", "Scenery_FlowerPatch"
            };
            var kill = new List<GameObject>();
            foreach (Transform c in root.transform)
                foreach (var p in doomed)
                    if (c.name.StartsWith(p)) { kill.Add(c.gameObject); break; }
            foreach (var g in kill) Object.DestroyImmediate(g);
            if (kill.Count > 0) Debug.Log($"[MYTH] purged {kill.Count} off-theme objects (buildings etc).");

            var ctx = new ThemeCtx
            {
                Raw = raw,
                Off = root.transform.position,
                Frac = frac,
                Lit = Shader.Find("Universal Render Pipeline/Lit")
            };
            float total = 0f;
            for (int i = 1; i < raw.Length; i++) total += Vector3.Distance(raw[i - 1], raw[i]);
            ctx.Total = total;

            ApplyPalette(root.transform, spec);
            ApplySkyAndLight(spec);
            BuildHorizon(root.transform, spec, ctx);
            spec.Props?.Invoke(root.transform, ctx);
            BuildVillages(root.transform, spec, ctx);
            BuildPinchGates(root.transform, spec, ctx);

            var fx = new GameObject("ThemeAmbientFx");
            fx.transform.SetParent(root.transform, false);
            fx.AddComponent<RacingProject.Environment.ThemeAmbientFx>().Configure(spec.Fx);
            if (spec.Name == "ZEUS")
            {
                // volcanic Olympus: glowing lava motes in the air + eruptions on the horizon
                var fx2 = new GameObject("ThemeAmbientFx_Embers");
                fx2.transform.SetParent(root.transform, false);
                fx2.AddComponent<RacingProject.Environment.ThemeAmbientFx>()
                    .Configure(RacingProject.Environment.ThemeAmbientFx.Mode.Embers);
                var fx3 = new GameObject("ThemeAmbientFx_Eruptions");
                fx3.transform.SetParent(root.transform, false);
                fx3.AddComponent<RacingProject.Environment.ThemeAmbientFx>()
                    .Configure(RacingProject.Environment.ThemeAmbientFx.Mode.LavaBursts);
            }
            if (spec.Name == "HADES")
                BuildHadesLavaWorld(root.transform, ctx);

            int swept = RoadIntrusionSweep.Sweep(root.transform);
            if (swept > 0) Debug.Log($"[MYTH] road-intrusion sweep removed {swept} object(s).");

            int husks = MissingScriptCleaner.Clean();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[MYTH] {spec.Name} ready — themed world built, {husks} husks cleaned. Saved. Run 34 for bots.");
        }

        // ------------------------------------------------------------- LAYOUT
        // The verified Tropicana v2 skeleton (offline-checked: closure 3%, min
        // self-separation 158m). K scales it, Mirror flips it — geometrically
        // equivalent, so the drivability guarantees carry over untouched.
        private static Vector3[] BuildLayout(float k, bool mirror, string theme,
            Dictionary<string, float> fracOut)
        {
            float m = mirror ? -1f : 1f;
            var pts = new List<Vector3> { Vector3.zero };
            var markIdx = new Dictionary<string, int>();
            Vector2 pos = Vector2.zero;
            float heading = 0f, turned = 0f;

            void S(float len)
            {
                len *= k;
                int n = Mathf.Max(2, Mathf.CeilToInt(len / 14f));
                var d = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
                for (int i = 1; i <= n; i++)
                    pts.Add(new Vector3(pos.x + d.x * (len * i / n), 0f, pos.y + d.y * (len * i / n)));
                pos += d * len;
            }

            void T(float radius, float degrees)
            {
                radius *= k;
                turned += degrees;   // RAW ledger (pre-mirror) — closure math stays identical
                degrees *= m;
                int n = Mathf.Max(4, Mathf.CeilToInt(radius * Mathf.Abs(degrees) * Mathf.Deg2Rad / 12f));
                float sign = Mathf.Sign(degrees);
                Vector2 center = pos + new Vector2(-Mathf.Sin(heading), Mathf.Cos(heading)) * sign * radius;
                float a0 = Mathf.Atan2(pos.y - center.y, pos.x - center.x);
                for (int i = 1; i <= n; i++)
                {
                    float a = a0 + sign * Mathf.Abs(degrees) * Mathf.Deg2Rad * i / n;
                    pts.Add(new Vector3(center.x + Mathf.Cos(a) * radius, 0f, center.y + Mathf.Sin(a) * radius));
                }
                heading += degrees * Mathf.Deg2Rad;
                float aEnd = a0 + sign * Mathf.Abs(degrees) * Mathf.Deg2Rad;
                pos = center + new Vector2(Mathf.Cos(aEnd), Mathf.Sin(aEnd)) * radius;
            }

            void Mark(string key) => markIdx[key] = pts.Count - 1;

            S(160f); T(120f, -40f); Mark("m1");
            T(240f, 55f); T(280f, -55f); Mark("m2");
            T(200f, 60f); T(280f, -60f); T(200f, 55f); Mark("m3");
            T(150f, 75f); S(260f); Mark("m4");
            T(70f, -140f); S(50f); T(80f, 130f); Mark("m5");
            T(130f, 95f); Mark("m6");
            S(430f); Mark("m7");
            T(120f, 30f); Mark("m8");
            T(70f, -60f); S(170f); T(70f, 80f); S(110f);
            T(70f, -70f); S(160f); T(70f, 80f); S(100f);
            T(70f, -70f); S(170f); T(70f, 70f); S(110f);

            float remaining = 360f - Mathf.Repeat(turned, 360f);
            if (remaining > 180f) remaining -= 360f;
            T(90f, remaining); // T mirrors internally, matching the rest of the loop

            Vector3 err = pts[0] - pts[pts.Count - 1];
            for (int i = 0; i < pts.Count; i++)
                pts[i] += err * (i / (float)(pts.Count - 1));

            // cumulative fractions for markers + elevation
            float total = 0f;
            var cum = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++)
            {
                total += Vector3.Distance(pts[i - 1], pts[i]);
                cum[i] = total;
            }
            foreach (var kv in markIdx)
                fracOut[kv.Key] = total > 0f ? cum[kv.Value] / total : 0f;

            var prof = ProfileFor(theme, fracOut);
            for (int i = 0; i < pts.Count; i++)
            {
                float f = total > 0f ? cum[i] / total : 0f;
                float h = prof[prof.Length - 1].h;
                for (int s = 0; s < prof.Length - 1; s++)
                {
                    if (f >= prof[s].f && f <= prof[s + 1].f)
                    {
                        float t = Mathf.InverseLerp(prof[s].f, prof[s + 1].f, f);
                        h = Mathf.Lerp(prof[s].h, prof[s + 1].h, Mathf.SmoothStep(0f, 1f, t));
                        break;
                    }
                }
                // APHRODITE rides gentle sky-waves — amp/frequency kept low enough
                // that wheels stay loaded at top speed (7m waves unloaded the car:
                // "grounded 2/4" at 163 km/h felt like sudden grip loss)
                if (theme == "APHRODITE")
                    h += 4f * Mathf.Sin(f * Mathf.PI * 2f * 6f);
                pts[i] = new Vector3(pts[i].x, h, pts[i].z);
            }
            pts[pts.Count - 1] = pts[0];
            return pts.ToArray();
        }

        private static (float f, float h)[] ProfileFor(string theme, Dictionary<string, float> fr)
        {
            switch (theme)
            {
                case "HADES": // descend INTO the pit of the dead, climb back out
                    return new[]
                    {
                        (0f, 40f), (fr["m1"], 40f), (fr["m2"], 8f), (fr["m3"], -14f),
                        (fr["m4"], -18f), (fr["m5"], -21f), (fr["m6"], -23f),
                        (fr["m7"], -23f), (fr["m8"], -19f), (0.985f, 40f), (1f, 40f)
                    };
                case "ZEUS": // the CLIMB to the summit of Olympus, then dive home
                    return new[]
                    {
                        (0f, 10f), (fr["m1"], 14f), (fr["m2"], 55f), (fr["m3"], 92f),
                        (fr["m4"], 102f), (fr["m5"], 112f), (fr["m6"], 118f),
                        (fr["m7"], 126f), (fr["m8"], 135f), (0.80f, 165f), (1f, 10f)
                    };
                default: // APHRODITE floats at cloud level; the waves add the motion
                    return new[] { (0f, 30f), (1f, 30f) };
            }
        }

        // ------------------------------------------------------------- DRESSING
        private static void ApplyPalette(Transform root, ThemeSpec spec)
        {
            Texture2D grunge = spec.RoadGrunge
                ? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/AsphaltGrunge.png")
                : null;

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (n.Contains("Ad")) continue; // sponsor boards keep brand colors

                if (n.Contains("Road") && !n.Contains("Marking") && !n.Contains("Shoulder"))
                    Retint(r, spec.Road, grunge, 14f);
                else if (n == "Stripes_Red") Retint(r, spec.KerbDark);
                else if (n == "Stripes_White") Retint(r, spec.KerbLight);
                else if (n.StartsWith("Fence_Wall")) Retint(r, spec.Wall);
                else if (n.StartsWith("Rail_"))
                {
                    Color c = r.sharedMaterial != null ? r.sharedMaterial.color : Color.white;
                    bool wasRed = c.r > 0.6f && c.g < 0.4f;
                    Retint(r, wasRed ? spec.KerbDark : spec.KerbLight);
                }
                else if (n == "DriftGround") Retint(r, spec.Ground);
                else if (n == "Grass" || n.StartsWith("Runoff")) Retint(r, spec.Grass);
            }
        }

        private static void Retint(MeshRenderer r, Color c, Texture2D tex = null, float tile = 1f)
        {
            if (r.sharedMaterial == null) return;
            var m = new Material(r.sharedMaterial) { color = c };
            if (tex != null)
            {
                m.mainTexture = tex;
                m.mainTextureScale = new Vector2(tile, tile);
                m.SetTexture("_BaseMap", tex);
            }
            r.sharedMaterial = m;
        }

        private static void ApplySkyAndLight(ThemeSpec spec)
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(spec.SunEuler);
                    l.color = spec.SunColor;
                    l.intensity = spec.SunIntensity;
                }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = spec.FogStart;
            RenderSettings.fogEndDistance = spec.FogEnd;
            RenderSettings.fogColor = spec.Fog;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.farClipPlane < 4200f) cam.farClipPlane = 4200f;

            var sky = Object.FindAnyObjectByType<RacingProject.Environment.CartoonSkyEnvironment>();
            if (sky != null)
            {
                sky.SetPalette(spec.SkyTint, spec.SkyGround, spec.Atmosphere,
                    spec.AmbientSky, spec.AmbientEquator, spec.AmbientGround);
                EditorUtility.SetDirty(sky);
            }
        }

        private static void BuildHorizon(Transform root, ThemeSpec spec, ThemeCtx ctx)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in ctx.Raw)
            {
                var q = p - ctx.Off;
                minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x);
                minZ = Mathf.Min(minZ, q.z); maxZ = Mathf.Max(maxZ, q.z);
            }
            float cx = (minX + maxX) * 0.5f, cz = (minZ + maxZ) * 0.5f;
            float trackRad = Mathf.Max(maxX - minX, maxZ - minZ) * 0.5f;

            void Ring(string tag, int count, float d0, float dv, float hMin, float hVar,
                float rMin, float rVar, Color col)
            {
                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f + (Hash(i, 61) % 100) * 0.006f;
                    float rad = trackRad + d0 + Hash(i, 62) % (int)dv;
                    float height = (hMin + Hash(i, 63) % (int)hVar) * spec.MountainHeightMul;
                    float baseR = rMin + Hash(i, 64) % (int)rVar;

                    var g = new GameObject($"Scenery_MythMountain_{tag}_{i}");
                    g.transform.SetParent(root, false);
                    g.transform.localPosition = new Vector3(cx + Mathf.Cos(ang) * rad, -6f,
                                                            cz + Mathf.Sin(ang) * rad);
                    int shape = Hash(i, 66) % 3;
                    g.AddComponent<MeshFilter>().sharedMesh = MountainMesh(i, baseR, height, shape);
                    float sh = 0.85f + (Hash(i, 65) % 30) * 0.01f;
                    var mat = new Material(ctx.Lit) { color = col * sh };
                    mat.SetFloat("_Smoothness", 0.05f);
                    g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
            }
            Ring("near", 18, 420f, 420f, 150f, 160f, 260f, 240f, spec.MountainNear);
            Ring("far", 14, 950f, 550f, 280f, 240f, 420f, 320f, spec.MountainFar);
        }

        // ------------------------------------------------------------- VILLAGES
        private static void BuildVillages(Transform root, ThemeSpec spec, ThemeCtx ctx)
        {
            float[] fracs = { 0.14f, 0.46f, 0.82f };
            for (int v = 0; v < fracs.Length; v++)
            {
                FrameAt(ctx, fracs[v], out var p, out _, out var right);
                float side = v % 2 == 0 ? 1f : -1f;
                Vector3 center = p + right * (side * (95f + Hash(v, 300) % 30));

                int houses = 5 + Hash(v, 301) % 3;
                for (int h = 0; h < houses; h++)
                {
                    float a = (h / (float)houses) * Mathf.PI * 2f + (Hash(v * 9 + h, 302) % 60) * 0.01f;
                    float rr = 10f + Hash(v * 9 + h, 303) % 12;
                    var lp = center + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                    if (!Snap(root, lp, out var world)) continue;

                    var house = new GameObject($"Scenery_House_{v}_{h}");
                    house.transform.SetParent(root, false);
                    house.transform.position = world;
                    house.transform.rotation = Quaternion.Euler(0f, Hash(v * 9 + h, 304) % 360, 0f);
                    float s = 0.85f + (Hash(v * 9 + h, 305) % 10) * 0.06f;
                    house.transform.localScale = Vector3.one * s;

                    var wallCol = spec.VillageWalls[Hash(v * 9 + h, 306) % spec.VillageWalls.Length];
                    Prim(PrimitiveType.Cube, house.transform, new Vector3(0f, 1.4f, 0f),
                        new Vector3(3.4f, 2.8f, 3.0f), Quaternion.identity, Mat(ctx, wallCol));
                    var roof = new GameObject("Roof");
                    roof.transform.SetParent(house.transform, false);
                    roof.transform.localPosition = new Vector3(0f, 2.8f, 0f);
                    roof.AddComponent<MeshFilter>().sharedMesh = MountainMesh(v * 9 + h + 700, 2.5f, 1.9f, 1);
                    roof.AddComponent<MeshRenderer>().sharedMaterial = Mat(ctx, spec.VillageRoof);
                    // a warm little window — the village feels inhabited even at night
                    var win = Prim(PrimitiveType.Quad, house.transform, new Vector3(0f, 1.3f, -1.51f),
                        new Vector3(0.7f, 0.9f, 1f), Quaternion.identity, null);
                    var wm = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                    { color = new Color(1f, 0.83f, 0.45f) };
                    win.GetComponent<MeshRenderer>().sharedMaterial = wm;
                }
            }
        }

        // ------------------------------------------------------------- OBSTACLES
        // Pinch gates: theme obstacles flanking the racing line at ±8m — the center
        // stays clear (bots unaffected) but the wide line now threads the needle.
        private static void BuildPinchGates(Transform root, ThemeSpec spec, ThemeCtx ctx)
        {
            float[] fracs = { 0.10f, 0.235f, 0.36f, 0.55f, 0.66f, 0.88f };
            var gates = new GameObject("Scenery_MythGates");
            gates.transform.SetParent(root, false);
            for (int i = 0; i < fracs.Length; i++)
            {
                FrameAt(ctx, fracs[i], out var p, out var tan, out var right);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (!Snap(root, p + right * (s * 8f), out var world)) continue;
                    spec.Obstacle?.Invoke(gates.transform, ctx, world,
                        Quaternion.LookRotation(tan) * Vector3.forward);
                }
            }
        }

        private static void ObsidianShard(Transform parent, ThemeCtx ctx, Vector3 world, Vector3 tan)
        {
            var g = new GameObject("Gate_Obsidian");
            g.transform.SetParent(parent, false);
            g.transform.position = world;
            g.transform.rotation = Quaternion.Euler((Hash((int)world.x, 401) % 12) - 6f,
                Hash((int)world.z, 402) % 360, (Hash((int)world.x, 403) % 14) - 7f);
            g.AddComponent<MeshFilter>().sharedMesh = MountainMesh((int)world.x, 1.6f, 6.5f, 1);
            g.AddComponent<MeshRenderer>().sharedMaterial = Mat(ctx, new Color(0.07f, 0.05f, 0.11f), 0.6f);
            var col = g.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 2.6f, 0f); col.height = 5.6f; col.radius = 1.1f;
            TrackSurfaceProfile.Configure(g, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f);
        }

        private static void HeartColumn(Transform parent, ThemeCtx ctx, Vector3 world, Vector3 tan)
        {
            var g = new GameObject("Gate_Heart");
            g.transform.SetParent(parent, false);
            g.transform.position = world;
            var marble = Mat(ctx, new Color(0.98f, 0.96f, 0.95f), 0.35f);
            var pink = Mat(ctx, new Color(1f, 0.45f, 0.60f), 0.3f);
            Prim(PrimitiveType.Cylinder, g.transform, new Vector3(0f, 2.1f, 0f),
                new Vector3(1.0f, 2.1f, 1.0f), Quaternion.identity, marble);
            Prim(PrimitiveType.Cylinder, g.transform, new Vector3(0f, 4.25f, 0f),
                new Vector3(1.5f, 0.14f, 1.5f), Quaternion.identity, marble);
            // the heart: two spheres + a rotated cube point
            Prim(PrimitiveType.Sphere, g.transform, new Vector3(-0.4f, 5.6f, 0f),
                new Vector3(1.0f, 1.0f, 0.55f), Quaternion.identity, pink);
            Prim(PrimitiveType.Sphere, g.transform, new Vector3(0.4f, 5.6f, 0f),
                new Vector3(1.0f, 1.0f, 0.55f), Quaternion.identity, pink);
            Prim(PrimitiveType.Cube, g.transform, new Vector3(0f, 4.95f, 0f),
                new Vector3(1.05f, 1.05f, 0.5f), Quaternion.Euler(0f, 0f, 45f), pink);
            var col = g.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 2.1f, 0f); col.height = 4.4f; col.radius = 0.7f;
            TrackSurfaceProfile.Configure(g, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f);
        }

        private static void BoulderGate(Transform parent, ThemeCtx ctx, Vector3 world, Vector3 tan)
        {
            var g = new GameObject("Gate_Boulder");
            g.transform.SetParent(parent, false);
            g.transform.position = world;
            g.transform.rotation = Quaternion.Euler(0f, Hash((int)world.z, 405) % 360, 0f);
            g.AddComponent<MeshFilter>().sharedMesh = MountainMesh((int)world.x + 40, 3.4f, 4.2f, 0);
            g.AddComponent<MeshRenderer>().sharedMaterial = Mat(ctx, new Color(0.40f, 0.41f, 0.44f), 0.1f);
            var col = g.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 1.7f, 0f); col.radius = 2.2f;
            TrackSurfaceProfile.Configure(g, TrackSurfaceProfile.SurfaceKind.Barrier, 0.55f, 0.9f);
        }

        // ------------------------------------------------------------- THEME PROPS
        private static void HadesProps(Transform root, ThemeCtx ctx)
        {
            // obsidian spire clusters + glowing lava pools across the ash field
            ScatterField(root, ctx, 90, 60f, (parent, world, seed) =>
            {
                if (seed % 3 == 0)
                {
                    var pool = Prim(PrimitiveType.Cylinder, parent, Vector3.zero,
                        new Vector3(4f + seed % 5, 0.06f, 4f + seed % 5), Quaternion.identity, null);
                    pool.name = "Scenery_LavaPool";
                    pool.transform.position = world + Vector3.up * 0.08f;
                    var lava = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                    { color = new Color(1f, 0.38f, 0.06f) };
                    pool.GetComponent<MeshRenderer>().sharedMaterial = lava;
                }
                else
                {
                    var spire = new GameObject("Scenery_Spire");
                    spire.transform.SetParent(parent, false);
                    spire.transform.position = world;
                    spire.transform.rotation = Quaternion.Euler((seed % 16) - 8f, seed * 37 % 360, (seed % 12) - 6f);
                    float h = 8f + seed % 14;
                    spire.AddComponent<MeshFilter>().sharedMesh = MountainMesh(seed, 2.2f + seed % 3, h, 1);
                    spire.AddComponent<MeshRenderer>().sharedMaterial =
                        Mat(ctx, new Color(0.08f, 0.05f, 0.12f), 0.55f);
                }
            });
        }

        private static void AphroditeProps(Transform root, ThemeCtx ctx)
        {
            var cloudMat = Mat(ctx, new Color(1f, 0.93f, 0.96f), 0.1f);
            var marble = Mat(ctx, new Color(0.99f, 0.97f, 0.96f), 0.35f);
            // ground cloud puffs + floating cloud islands + marble colonnades
            ScatterField(root, ctx, 110, 55f, (parent, world, seed) =>
            {
                if (seed % 4 == 0)
                {
                    var col = new GameObject("Scenery_Column");
                    col.transform.SetParent(parent, false);
                    col.transform.position = world;
                    float h = 5f + seed % 4;
                    Prim(PrimitiveType.Cylinder, col.transform, new Vector3(0f, h * 0.5f, 0f),
                        new Vector3(1.1f, h * 0.5f, 1.1f), Quaternion.identity, marble);
                    Prim(PrimitiveType.Cylinder, col.transform, new Vector3(0f, h + 0.1f, 0f),
                        new Vector3(1.6f, 0.14f, 1.6f), Quaternion.identity, marble);
                }
                else
                {
                    var puff = new GameObject("Scenery_CloudPuff");
                    puff.transform.SetParent(parent, false);
                    float fly = seed % 3 == 1 ? 18f + seed % 26 : 0.5f; // some clouds FLOAT
                    puff.transform.position = world + Vector3.up * fly;
                    int blobs = 3 + seed % 3;
                    for (int b = 0; b < blobs; b++)
                    {
                        float sc = 3.5f + Hash(seed, 500 + b) % 5;
                        Prim(PrimitiveType.Sphere, puff.transform,
                            new Vector3((Hash(seed, 510 + b) % 7) - 3f, (Hash(seed, 520 + b) % 3) * 0.4f,
                                        (Hash(seed, 530 + b) % 5) - 2f),
                            new Vector3(sc * 1.5f, sc * 0.6f, sc), Quaternion.identity, cloudMat);
                    }
                }
            });
        }

        private static void ZeusProps(Transform root, ThemeCtx ctx)
        {
            var rock = Mat(ctx, new Color(0.40f, 0.41f, 0.44f), 0.08f);
            var marble = Mat(ctx, new Color(0.95f, 0.94f, 0.91f), 0.35f);
            var roofM = Mat(ctx, new Color(0.75f, 0.35f, 0.22f), 0.2f);
            // GIANT boulders (his words) + small marble temples on the slopes
            ScatterField(root, ctx, 85, 62f, (parent, world, seed) =>
            {
                if (seed % 5 == 0)
                {
                    var temple = new GameObject("Scenery_Temple");
                    temple.transform.SetParent(parent, false);
                    temple.transform.position = world;
                    temple.transform.rotation = Quaternion.Euler(0f, seed * 41 % 360, 0f);
                    Prim(PrimitiveType.Cube, temple.transform, new Vector3(0f, 0.3f, 0f),
                        new Vector3(7.5f, 0.6f, 5.5f), Quaternion.identity, marble);
                    for (int cx = -1; cx <= 1; cx += 2)
                        for (int cz = -1; cz <= 1; cz += 2)
                            Prim(PrimitiveType.Cylinder, temple.transform,
                                new Vector3(cx * 2.9f, 2.5f, cz * 1.9f),
                                new Vector3(0.7f, 1.9f, 0.7f), Quaternion.identity, marble);
                    Prim(PrimitiveType.Cube, temple.transform, new Vector3(0f, 4.6f, 0f),
                        new Vector3(8f, 0.5f, 6f), Quaternion.identity, marble);
                    var ped = new GameObject("Pediment");
                    ped.transform.SetParent(temple.transform, false);
                    ped.transform.localPosition = new Vector3(0f, 4.85f, 0f);
                    ped.AddComponent<MeshFilter>().sharedMesh = MountainMesh(seed + 800, 3.6f, 1.7f, 1);
                    ped.AddComponent<MeshRenderer>().sharedMaterial = roofM;
                }
                else
                {
                    var boulder = new GameObject("Scenery_Boulder");
                    boulder.transform.SetParent(parent, false);
                    boulder.transform.position = world - Vector3.up * 0.8f;
                    boulder.transform.rotation = Quaternion.Euler(0f, seed * 53 % 360, 0f);
                    float r = 6f + seed % 22; // up to GIANT
                    boulder.AddComponent<MeshFilter>().sharedMesh =
                        MountainMesh(seed + 60, r, r * (0.7f + (seed % 5) * 0.1f), 0);
                    boulder.AddComponent<MeshRenderer>().sharedMaterial = rock;
                }
            });
        }

        /// <summary>
        /// HADES LAVA WORLD (Boaz): glowing rivers of lava snaking across the ash
        /// field, and a great CRACKED LAVA LAKE — a molten disc with dark crust
        /// plates floating on it and GIANT BLACK PALMS rising from the glow.
        /// </summary>
        private static void BuildHadesLavaWorld(Transform root, ThemeCtx ctx)
        {
            var world = new GameObject("Scenery_LavaWorld");
            world.transform.SetParent(root, false);
            var lavaMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            { color = new Color(1f, 0.42f, 0.06f) };
            var lavaHot = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            { color = new Color(1f, 0.68f, 0.15f) };
            var crust = Mat(ctx, new Color(0.06f, 0.04f, 0.07f), 0.3f);

            // --- LAVA RIVERS: three winding ribbons, ground-hugging, unlit glow
            for (int rv = 0; rv < 3; rv++)
            {
                FrameAt(ctx, 0.18f + rv * 0.27f, out var start, out var tan, out var right);
                Vector3 p = start + right * (70f + Hash(rv, 601) % 40);
                float dir = (Hash(rv, 602) % 360) * Mathf.Deg2Rad;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                float width = 3.5f + Hash(rv, 603) % 3;
                Vector3 prev = p;
                for (int s = 0; s < 26; s++)
                {
                    dir += ((Hash(rv * 40 + s, 604) % 100) - 50) * 0.012f; // meander
                    Vector3 next = prev + new Vector3(Mathf.Cos(dir), 0f, Mathf.Sin(dir)) * 14f;
                    if (!Snap(root, prev, out var wA) || !Snap(root, next, out var wB)) { prev = next; continue; }
                    Vector3 flow = (wB - wA).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, flow) * width;
                    int i0 = verts.Count;
                    verts.Add(root.InverseTransformPoint(wA - side + Vector3.up * 0.12f));
                    verts.Add(root.InverseTransformPoint(wA + side + Vector3.up * 0.12f));
                    verts.Add(root.InverseTransformPoint(wB - side + Vector3.up * 0.12f));
                    verts.Add(root.InverseTransformPoint(wB + side + Vector3.up * 0.12f));
                    tris.AddRange(new[] { i0, i0 + 2, i0 + 3, i0, i0 + 3, i0 + 1 });
                    prev = next;
                }
                if (verts.Count < 8) continue;
                var mesh = new Mesh { name = $"LavaRiver_{rv}" };
                mesh.SetVertices(verts);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var g = new GameObject($"LavaRiver_{rv}");
                g.transform.SetParent(world.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = lavaMat;
            }

            // --- THE CRACKED LAKE: molten disc + dark crust plates + giant black palms
            FrameAt(ctx, 0.58f, out var lp, out _, out var lright);
            if (Snap(root, lp + lright * 150f, out var lakeW))
            {
                var lake = new GameObject("LavaLake");
                lake.transform.SetParent(world.transform, false);
                lake.transform.position = lakeW + Vector3.up * 0.15f;
                float lakeR = 55f;
                var disc = Prim(PrimitiveType.Cylinder, lake.transform, Vector3.zero,
                    new Vector3(lakeR * 2f, 0.05f, lakeR * 2f), Quaternion.identity, lavaHot);
                disc.name = "Molten";
                // crust plates: dark slabs floating on the glow — the gaps ARE the cracks
                for (int i = 0; i < 26; i++)
                {
                    float a = (Hash(i, 610) % 360) * Mathf.Deg2Rad;
                    float rr = (Hash(i, 611) % 88) * 0.01f * lakeR;
                    float s = 7f + Hash(i, 612) % 12;
                    Prim(PrimitiveType.Cube, lake.transform,
                        new Vector3(Mathf.Cos(a) * rr, 0.3f, Mathf.Sin(a) * rr),
                        new Vector3(s, 0.5f, s * (0.6f + (Hash(i, 613) % 5) * 0.1f)),
                        Quaternion.Euler(0f, Hash(i, 614) % 360, 0f), crust);
                }
                // GIANT BLACK PALMS out of the lava
                var palm = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Art/Models/RQ_TreeTropical.fbx");
                if (palm != null)
                {
                    var black = new Material(ctx.Lit) { color = new Color(0.05f, 0.03f, 0.08f) };
                    black.SetFloat("_Smoothness", 0.35f);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i / 9f * Mathf.PI * 2f + (Hash(i, 620) % 40) * 0.01f;
                        float rr = lakeR * (0.25f + (Hash(i, 621) % 55) * 0.01f);
                        var t = (GameObject)PrefabUtility.InstantiatePrefab(palm, lake.transform);
                        t.name = $"BlackPalm_{i}";
                        t.transform.localPosition = new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                        t.transform.localRotation = Quaternion.Euler(0f, Hash(i, 622) % 360, 0f);
                        t.transform.localScale = Vector3.one * (3.6f + (Hash(i, 623) % 20) * 0.12f);
                        foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                        {
                            var mats = r.sharedMaterials;
                            for (int m = 0; m < mats.Length; m++) mats[m] = black;
                            r.sharedMaterials = mats;
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------- SHARED
        private static void ScatterField(Transform root, ThemeCtx ctx, int count, float clearance,
            System.Action<Transform, Vector3, int> place)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            var flat = new Vector3[ctx.Raw.Length];
            for (int i = 0; i < ctx.Raw.Length; i++)
            {
                var q = ctx.Raw[i] - ctx.Off;
                flat[i] = new Vector3(q.x, 0f, q.z);
                minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x);
                minZ = Mathf.Min(minZ, q.z); maxZ = Mathf.Max(maxZ, q.z);
            }
            minX -= 260f; maxX += 260f; minZ -= 260f; maxZ += 260f;

            var field = new GameObject("Scenery_ThemeField");
            field.transform.SetParent(root, false);
            int placed = 0;
            for (int i = 0; i < count * 5 && placed < count; i++)
            {
                float x = Mathf.Lerp(minX, maxX, (Hash(i, 11) % 1000) / 999f);
                float z = Mathf.Lerp(minZ, maxZ, (Hash(i, 12) % 1000) / 999f);
                var cand = new Vector3(x, 0f, z);
                bool close = false;
                for (int k = 0; k < flat.Length; k++)
                    if ((flat[k] - cand).sqrMagnitude < clearance * clearance) { close = true; break; }
                if (close) continue;
                if (!Snap(root, cand, out var world)) continue;
                place(field.transform, world, Hash(i, 13));
                placed++;
            }
        }

        private static void FrameAt(ThemeCtx ctx, float frac, out Vector3 pos,
            out Vector3 tangent, out Vector3 right)
        {
            var raw = ctx.Raw;
            int n = raw.Length;
            float target = Mathf.Clamp01(frac) * ctx.Total;
            float acc = 0f;
            int k = 1;
            while (k < n - 1)
            {
                float d = Vector3.Distance(raw[k - 1], raw[k]);
                if (acc + d >= target) break;
                acc += d;
                k++;
            }
            pos = raw[k] - ctx.Off;
            tangent = (raw[k] - raw[k - 1]).normalized;
            right = Vector3.Cross(Vector3.up, tangent).normalized;
        }

        private static bool Snap(Transform root, Vector3 local, out Vector3 world)
        {
            Vector3 w = root.TransformPoint(local);
            if (Physics.Raycast(w + Vector3.up * 500f, Vector3.down, out var hit, 1400f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                world = new Vector3(w.x, hit.point.y, w.z);
                return true;
            }
            world = default;
            return false;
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
            if (mat != null) g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        private static Material Mat(ThemeCtx ctx, Color c, float smooth = 0.15f)
        {
            var m = new Material(ctx.Lit) { color = c };
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        private static Mesh MountainMesh(int seed, float baseR, float height, int shape)
        {
            const int SEG = 16;
            const int RINGS = 5;
            float pow = shape == 1 ? 1.35f : 0.85f;
            float hMul = shape == 0 ? 0.62f : 1f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int ring = 0; ring < RINGS; ring++)
            {
                float t = ring / (float)RINGS;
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
            verts.Add(new Vector3(0f, height * hMul, 0f));
            for (int ring = 0; ring < RINGS - 1; ring++)
                for (int i = 0; i < SEG; i++)
                {
                    int a0 = ring * SEG + i, b0 = ring * SEG + (i + 1) % SEG;
                    tris.AddRange(new[] { a0, a0 + SEG, b0 + SEG, a0, b0 + SEG, b0 });
                }
            int top = (RINGS - 1) * SEG;
            for (int i = 0; i < SEG; i++)
                tris.AddRange(new[] { top + i, apex, top + (i + 1) % SEG });
            var mesh = new Mesh { name = $"MythMesh_{seed}_{shape}" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int Hash(int a, int b)
        {
            unchecked { return Mathf.Abs(a * 73856093 ^ b * 19349663); }
        }
    }
}
