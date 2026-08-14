using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// TROPICAL SPRINT (Build 010, track 4/4) — the fun beach dash:
    ///  • 600m flat-out beach straight along a turquoise sea
    ///  • smooth palm-lined sweepers, gently banked 10° — accessible flow
    ///  • short jungle rhythm section, waterside viewpoint at +20m
    ///  • final sprint back onto the sand
    /// Lap ≈ 3.0 km, rolling (max 30m variation). The lightweight sister of the
    /// big Tropicana Downhill (menu 39) — same palette family, quarter the size,
    /// no heavy jungle scatter so it stays fast on the phone.
    /// </summary>
    public static class TrackTropicalSprint
    {
        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/63 · Build Tropical Sprint (Beach)", priority = 173)]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[SPRINT] Exit Play Mode first.");
                return;
            }

            var raw = BuildPath();
            var zones = System.Array.Empty<CleanStadiumTrackKit.RunoffZone>();
            // gentle 10° lean into the beach approach (flat ground — the safe pattern)
            var banked = new (float startFrac, float endFrac, float maxBankDeg, float widthBoost)[]
            {
                (_markerFrac["driftEnd"], _markerFrac["beachStart"], 10f, 0.15f),
            };
            if (!DrivingTestTrackBuilder.BuildFromPolyline(raw, "Tropical Sprint", zones, banked))
            {
                EditorUtility.DisplayDialog("Tropical Sprint build failed",
                    "Drivability check failed. See Console.", "OK");
                return;
            }

            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root != null)
            {
                ApplyBeachTheme(root.transform);
                int swept = RoadIntrusionSweep.Sweep(root.transform);
                if (swept > 0) Debug.Log($"[SPRINT] road-intrusion sweep removed {swept} object(s).");
            }
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[SPRINT] Tropical Sprint ready — beach straight, palm sweepers, waterside peak. Saved.");
        }

        // ------------------------------------------------------------- PATH
        // VERIFIED SKELETON (see TrackMountainPass) — the freehand layout crossed
        // itself. Tropical Sprint rides the proven skeleton compact (K=0.95) and
        // MIRRORED, so it flows opposite Tropicana and feels like its own place.
        private const float K = 0.95f;
        private const float M = -1f; // mirrored — turns flipped, verification holds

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

            // ---------------- elevation: rolling, beach at 10, viewpoint 30 ----------------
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

            // rolling holiday profile: gentle 30m hill early, beach flat at 10,
            // soft rise home — Aphrodite-gentle everywhere (~3-4% max)
            (float f, float h)[] prof =
            {
                (0f, 24f),
                (_markerFrac["summitEnd"], 26f),
                (_markerFrac["descentMid"], 30f),
                (_markerFrac["descentEnd"], 18f),
                (_markerFrac["flatoutEnd"], 12f),
                (_markerFrac["driftEnd"], 10f),
                (_markerFrac["beachStart"], 10f),
                (_markerFrac["beachEnd"], 10f),
                (_markerFrac["sweepEnd"], 14f),
                (0.985f, 23f),
                (1f, 24f)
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
        private static void ApplyBeachTheme(Transform root)
        {
            // bright tropical noon
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(52f, -40f, 0f);
                    l.color = new Color(1f, 0.97f, 0.9f);
                    l.intensity = 1.35f;
                    l.shadowStrength = 0.65f;
                }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 380f;
            RenderSettings.fogEndDistance = 3200f;
            RenderSettings.fogColor = new Color(0.8f, 0.9f, 0.86f);
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.farClipPlane < 4200f) cam.farClipPlane = 4200f;

            var sky = Object.FindAnyObjectByType<RacingProject.Environment.CartoonSkyEnvironment>();
            if (sky != null)
            {
                sky.SetPalette(
                    skyTint: new Color(0.3f, 0.72f, 0.8f),        // lagoon dome
                    groundTint: new Color(0.95f, 0.88f, 0.72f),    // sand horizon
                    atmosphere: 0.62f,
                    ambientSky: new Color(0.62f, 0.84f, 0.86f),
                    ambientEquator: new Color(0.85f, 0.78f, 0.62f),
                    ambientGround: new Color(0.45f, 0.52f, 0.34f));
                EditorUtility.SetDirty(sky);
            }

            // white sand + warm asphalt
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (n == "DriftGround")
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = new Color(0.93f, 0.88f, 0.74f), mainTexture = null };
                else if (n == "Grass" || n.StartsWith("Runoff"))
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = new Color(0.9f, 0.84f, 0.66f) };
                else if (n.Contains("Road") && !n.Contains("Marking") && !n.Contains("Shoulder"))
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = new Color(0.32f, 0.29f, 0.33f) };
            }

            // THE SEA — turquoise plane just below sand level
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

            // purge industrial/urban clutter — beach world only
            string[] doomedPrefixes =
            {
                "Scenery_Billboard", "Scenery_Crane", "Scenery_Warehouse",
                "Scenery_Horizon", "Scenery_MidBuilding", "Scenery_ControlTower",
                "Scenery_IndTruck", "Scenery_Parked", "Scenery_PaddockVan",
                "Scenery_PowerPole", "Scenery_PowerWire"
            };
            var doomed = new List<GameObject>();
            foreach (Transform c in root)
                foreach (var p in doomedPrefixes)
                    if (c.name.StartsWith(p)) { doomed.Add(c.gameObject); break; }
            foreach (var g in doomed) Object.DestroyImmediate(g);
        }
    }
}
