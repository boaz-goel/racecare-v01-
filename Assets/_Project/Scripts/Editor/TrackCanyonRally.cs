using System.Collections.Generic;
using RacingProject.Track;      // RacingPalette — ART_DIRECTION §1.1 in code
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// CANYON RALLY (Build 010, track 3/4) — the desert plunge:
    ///  • rim start, steep technical descent −80m to the canyon floor
    ///  • flat 500m floor run into THE TURN — an aggressive 180° bowl banked 24°
    ///    (the hardest section of the whole fleet)
    ///  • long 12% climb back up past the start height, technical rim run home
    /// Lap ≈ 3.7 km. Red-rock palette, vegetation purged. Closed loop; the spec's
    /// "finish +70m above start" is impossible on a loop, so the climb overshoots
    /// to +50 and the rim section descends home instead.
    /// </summary>
    public static class TrackCanyonRally
    {
        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/62 · Build Canyon Rally (Desert)", priority = 172)]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CANYON] Exit Play Mode first.");
                return;
            }

            var raw = BuildPath();
            var zones = System.Array.Empty<CleanStadiumTrackKit.RunoffZone>();
            // THE TURN — aggressive 24° banked bowl on the canyon floor
            // APHRODITE DISCIPLINE: still THE aggressive turn, 20° banked; it sits on
            // the FLAT canyon floor (the Tropicana rule — bank only on flat ground).
            // On the skeleton, the drift-bay hairpins are the canyon bowl.
            var banked = new (float startFrac, float endFrac, float maxBankDeg, float widthBoost)[]
            {
                (_markerFrac["flatoutEnd"], _markerFrac["driftEnd"], 20f, 0.3f),
            };
            if (!DrivingTestTrackBuilder.BuildFromPolyline(raw, "Canyon Rally", zones, banked))
            {
                EditorUtility.DisplayDialog("Canyon Rally build failed",
                    "Drivability check failed. See Console.", "OK");
                return;
            }

            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root != null)
            {
                ApplyDesertTheme(root.transform);
                int swept = RoadIntrusionSweep.Sweep(root.transform);
                if (swept > 0) Debug.Log($"[CANYON] road-intrusion sweep removed {swept} object(s).");
            }
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[CANYON] Canyon Rally ready — rim plunge, banked bowl, climb home. Saved.");
        }

        // ------------------------------------------------------------- PATH
        // VERIFIED SKELETON (see TrackMountainPass) — the freehand layout folded at
        // the 180° bowl and crossed itself. Canyon rides the proven skeleton wide
        // (K=1.1) and un-mirrored: the descent weave IS the canyon plunge, the
        // drift bay is the banked bowl on the flat floor, the climb heads home.
        private const float K = 1.1f;
        private const float M = 1f;

        private static Dictionary<string, float> _markerFrac;

        private static Vector3[] BuildPath()
        {
            var pts = new List<Vector3>();
            Vector2 pos = Vector2.zero;
            float heading = 0f;
            float turned = 0f;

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

            // THE VERIFIED SKELETON (do not reshape — layout is proven non-crossing)
            pts.Add(Vector3.zero);
            Straight(160f);
            Turn(120f, -40f * M);
            Mark("summitEnd");
            Turn(240f, 55f * M);
            Turn(280f, -55f * M);
            Mark("descentMid");
            Turn(200f, 60f * M);
            Turn(280f, -60f * M);
            Turn(200f, 55f * M);
            Mark("descentEnd");
            Turn(150f, 75f * M);
            Straight(260f);
            Mark("flatoutEnd");
            Turn(70f, -140f * M);
            Straight(50f);
            Turn(80f, 130f * M);
            Mark("driftEnd");
            Turn(130f, 95f * M);
            Mark("beachStart");
            Straight(430f);
            Mark("beachEnd");
            Turn(120f, 30f * M);
            Mark("sweepEnd");
            Turn(70f, -60f * M);
            Straight(170f);
            Turn(70f, 80f * M);
            Straight(110f);
            Turn(70f, -70f * M);
            Straight(160f);
            Turn(70f, 80f * M);
            Straight(100f);
            Turn(70f, -70f * M);
            Straight(170f);
            Turn(70f, 70f * M);
            Straight(110f);

            float remaining = 360f - Mathf.Repeat(turned, 360f);
            if (remaining > 180f) remaining -= 360f;
            Turn(90f, remaining);
            Vector3 error = pts[0] - pts[pts.Count - 1];
            for (int i = 0; i < pts.Count; i++)
                pts[i] += error * (i / (float)(pts.Count - 1));

            // ---------------- elevation over cumulative distance ----------------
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

            // rim 100 → canyon floor 40 (−60) over the long descent weave → flat floor
            // through the banked bowl and the gorge run → climb home to the rim.
            // APHRODITE DISCIPLINE: grades cap ~5-6%.
            (float f, float h)[] prof =
            {
                (0f, 100f),
                (_markerFrac["summitEnd"], 98f),
                (_markerFrac["descentMid"], 72f),
                (_markerFrac["descentEnd"], 48f),
                (_markerFrac["flatoutEnd"], 40f),
                (_markerFrac["driftEnd"], 40f),
                (_markerFrac["beachStart"], 40f),
                (_markerFrac["beachEnd"], 42f),
                (_markerFrac["sweepEnd"], 50f),
                (0.985f, 98f),
                (1f, 100f)
            };
            for (int i = 0; i < pts.Count; i++)
            {
                float f = total > 0f ? cum[i] / total : 0f;
                float h = prof[prof.Length - 1].h;
                for (int k = 0; k < prof.Length - 1; k++)
                    if (f >= prof[k].f && f <= prof[k + 1].f)
                    {
                        float t = Mathf.InverseLerp(prof[k].f, prof[k + 1].f, f);
                        h = Mathf.Lerp(prof[k].h, prof[k + 1].h, Mathf.SmoothStep(0f, 1f, t));
                        break;
                    }
                pts[i] = new Vector3(pts[i].x, h, pts[i].z);
            }
            pts[pts.Count - 1] = pts[0];
            return pts.ToArray();
        }

        // ------------------------------------------------------------------ THEME
        /// <summary>
        /// Wadi Rum at sunrise, per Docs/Briefs/VulturePass.md.
        ///
        /// Every colour here used to be a hardcoded literal — ten of them, and none from
        /// the locked palette. Across the four hand-built builders there were 62 literals
        /// and zero palette references, which is the mechanical reason every track looks
        /// like every other track: each builder independently reached for "desert-ish".
        /// They now all come from RacingPalette.WadiRumSunrise.
        ///
        /// The sun was also at 58° elevation. TERRAIN §3.5 and TRACK_QUALITY_BAR A7 want
        /// 25–35°, because overhead light flattens every surface to one value and is the
        /// single commonest reason a stylized scene looks cheap.
        /// </summary>
        private static void ApplyDesertTheme(Transform root)
        {
            var W = RacingPalette.WadiRumSunrise;

            // One low sun. At sunrise it has not reached the canyon floor, so the ground
            // keeps cold night shadow while the wall tops light up — the cool world / hot
            // accent split comes from real light behaviour rather than a grade.
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(28f, -25f, 0f);   // was 58° — see A7
                    l.color = W.SunKey;
                    l.intensity = 1.25f;
                    l.shadowStrength = 0.85f;                                  // long raking shadows
                }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            // The fog has to finish BEFORE the ground runs out or the player watches the
            // world end at a straight line. Audited: DriftGround is 2816 x 1622 m, so its
            // nearest edge is only ~810 m from the middle, while fog used to reach 2600 m —
            // it stopped mattering long before the edge arrived.
            // Starting at 200 m ate the whole midground and the frame went milky. The
            // amount of fog was never the problem — WHERE IT STARTS was. Holding the first
            // 450 m clear keeps road-side contrast (§3.1's 0-60 m band is meant to carry
            // ALL the contrast) while the far field still dissolves before the ground edge
            // at ~810 m.
            RenderSettings.fogStartDistance = 450f;
            RenderSettings.fogEndDistance = 1050f;
            RenderSettings.fogColor = W.Fog;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.farClipPlane < 4200f) cam.farClipPlane = 4200f;

            var sky = Object.FindAnyObjectByType<RacingProject.Environment.CartoonSkyEnvironment>();
            if (sky != null)
            {
                // Sky is the lightest value in frame and the fog target (§3.1). Ambient is
                // deep and cool so emissives do the warming (§1.3).
                sky.SetPalette(
                    skyTint: W.Fog,
                    groundTint: RacingPalette.AtDistance(W.Structure, W.Fog, 0.55f),
                    atmosphere: 0.75f,
                    ambientSky: Color.Lerp(W.Fog, RacingPalette.ShadowCool, 0.45f),
                    ambientEquator: RacingPalette.ShadowCool,
                    ambientGround: RacingPalette.PlumCarbon);
                EditorUtility.SetDirty(sky);
            }

            // Three distinguishable ground treatments, which BAR A11 requires and this
            // track had none of: dark road, pale gravel verge, red dust floor. The verge
            // carries the lighter value on purpose — A5's named failure mode is a dark
            // road sitting on dark ground.
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (n == "DriftGround")
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = W.Ground, mainTexture = null };
                else if (n == "Grass" || n.StartsWith("Runoff"))
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = W.Verge };
                else if (n.Contains("Road") && !n.Contains("Marking") && !n.Contains("Shoulder"))
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = RacingPalette.PanelIndigo };
                else if (n.StartsWith("Scenery_"))
                    // scenery sits in the midground: pulled toward fog, saturation dropped
                    r.sharedMaterial = new Material(r.sharedMaterial)
                    { color = RacingPalette.AtDistance(W.Structure, W.Fog, 0.30f) };
                else if (n.StartsWith("Rail_") || n == "Stripes_Red")
                    // Guard rails took over as the loudest thing once the flags were fixed:
                    // #EB261F at saturation 0.87. Red-and-white IS the right language for a
                    // barrier, so these do NOT become violet — they get darkened into the
                    // world instead. Luminance drops to ~0.25 against ground at 0.54, so the
                    // rail reads as a hard dark EDGE rather than a flare, and the white
                    // stripes keep doing the signalling.
                    r.sharedMaterial = new Material(r.sharedMaterial)
                    { color = Color.Lerp(new Color(0.92f, 0.15f, 0.12f), W.Structure, 0.55f) };
                else if (n.Contains("Flag") || n == "Beacon")
                    // Audited at saturation 0.89-0.91 in near-pure red (#D91917), louder
                    // than anything in the locked palette and the single thing the eye went
                    // to in the frame. Worse, that red is the palette's DANGER / wrong-way
                    // hue, so every corner marker was signalling the wrong thing (A9).
                    //
                    // Corner flags are navigation, and §1.2 gives navigation to Electric
                    // Violet ("interactive / focus ... checkpoint gates").
                    //
                    // But full-saturation violet on FIFTY flags just swapped one shout for
                    // another — they read as debug gizmos scattered over a desert. §1.1
                    // sizes the accents at 10 PER CENT, and that is a rule about QUANTITY,
                    // not only about which hue is allowed. An accent smeared across a
                    // high-count repeated prop stops being an accent.
                    //
                    // So the flag keeps the violet identity but sits down into the world,
                    // the same way the rails did. It marks without competing.
                    r.sharedMaterial = new Material(r.sharedMaterial)
                    { color = Color.Lerp(RacingPalette.ElectricViolet, W.Structure, 0.55f) };
            }

            // OFF-THEME PURGE: green vegetation and urban clutter don't exist in the canyon
            string[] doomedPrefixes =
            {
                "Scenery_Bush", "Scenery_FlowerPatch", "Scenery_GrassTuft",
                "Scenery_Tuft", "Scenery_Billboard", "Scenery_Crane", "Scenery_Warehouse",
                "Scenery_Horizon", "Scenery_MidBuilding", "Scenery_ControlTower",
                "Scenery_IndTruck", "Scenery_Parked", "Scenery_PaddockVan",
                "Scenery_PowerPole", "Scenery_PowerWire"
            };
            var doomed = new List<GameObject>();
            foreach (Transform c in root)
                foreach (var p in doomedPrefixes)
                    if (c.name.StartsWith(p)) { doomed.Add(c.gameObject); break; }
            foreach (var g in doomed) Object.DestroyImmediate(g);

            // TREES: thinned, not purged. Boaz, 2026-08-11: "you can put trees here and
            // there." "Here and there" IS a thinning — the meadow's worth of them was the
            // problem, not the existence of any. Keeping roughly one in seven, recoloured
            // into the world, reads as scrub clinging on rather than as a lawn, and it
            // costs nothing because the geometry already exists.
            //
            // Deliberately NOT modelled from scratch: foliage is a form the eye knows, and
            // it is exactly the kind of thing I get wrong.
            var trees = new List<Transform>();
            foreach (Transform c in root)
                if (c.name.StartsWith("Scenery_Tree")) trees.Add(c);
            int keptTrees = 0;
            for (int i = 0; i < trees.Count; i++)
            {
                if (i % 7 != 0) { Object.DestroyImmediate(trees[i].gameObject); continue; }
                keptTrees++;
                foreach (var r in trees[i].GetComponentsInChildren<MeshRenderer>())
                    r.sharedMaterial = new Material(r.sharedMaterial)
                    {
                        // dark and desaturated: a desert tree is a silhouette, and a green
                        // one here would be the loudest thing in a dusty rose frame
                        color = Color.Lerp(W.Structure, RacingPalette.PlumCarbon, 0.35f)
                    };
            }
            Debug.Log($"[CANYON] trees thinned to {keptTrees} of {trees.Count} and recoloured.");
        }
    }
}
