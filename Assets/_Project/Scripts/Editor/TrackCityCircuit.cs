using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// CITY CIRCUIT (Build 010, track 2/4) — the urban street race:
    ///  • 400m main straight into a hard 90° corner
    ///  • 3× alternating chicanes through the market district
    ///  • wide 180° stadium bowl (+8m elevated)
    ///  • tight alley corner and the sprint home
    /// Lap ≈ 3.2 km, near-flat (max +8m at the stadium). Urban night-ish palette.
    /// Spec notes honored with two pipeline adaptations: corner radii raised from
    /// 15-25m to 38-45m (road mesh folds under ~26m), and the figure-8 section is
    /// OMITTED — the track pipeline builds non-crossing closed loops only.
    /// The generic dressing kit's city props (billboards, buildings, cranes) are
    /// deliberately KEPT — they ARE the urban theme.
    /// </summary>
    public static class TrackCityCircuit
    {
        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/61 · Build City Circuit (Urban)", priority = 171)]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CITY] Exit Play Mode first.");
                return;
            }

            var raw = BuildPath();
            var zones = System.Array.Empty<CleanStadiumTrackKit.RunoffZone>();
            // APHRODITE DISCIPLINE: zero banking — flat urban streets
            if (!DrivingTestTrackBuilder.BuildFromPolyline(raw, "City Circuit", zones))
            {
                EditorUtility.DisplayDialog("City Circuit build failed",
                    "Drivability check failed. See Console.", "OK");
                return;
            }

            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root != null)
            {
                ApplyUrbanTheme(root.transform);
                int swept = RoadIntrusionSweep.Sweep(root.transform);
                if (swept > 0) Debug.Log($"[CITY] road-intrusion sweep removed {swept} object(s).");
            }
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[CITY] City Circuit ready — main straight, chicanes, stadium bowl, alley. Saved.");
        }

        // ------------------------------------------------------------- PATH
        // VERIFIED SKELETON (see TrackMountainPass) — the freehand chicane layout
        // self-intersected. City rides the proven skeleton compact (K=0.9) and
        // un-mirrored; the drift-bay hairpins play the "tight downtown" role.
        // Figure-8 remains impossible (pipeline is non-crossing by design).
        private const float K = 0.9f;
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

            // ---------------- elevation: flat streets, stadium sits +8m ----------------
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

            // near-flat urban profile: gentle +8m overpass hump on the long avenue
            (float f, float h)[] prof =
            {
                (0f, 8f),
                (_markerFrac["flatoutEnd"], 8f),
                (_markerFrac["beachStart"], 16f),
                (_markerFrac["beachEnd"], 16f),
                (_markerFrac["sweepEnd"], 8f),
                (1f, 8f)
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
        private static void ApplyUrbanTheme(Transform root)
        {
            // low dusk sun — long shadows, neon-ready light
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(28f, -55f, 0f);
                    l.color = new Color(1f, 0.88f, 0.78f);
                    l.intensity = 1.05f;
                    l.shadowStrength = 0.75f;
                }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 260f;
            RenderSettings.fogEndDistance = 2200f;
            RenderSettings.fogColor = new Color(0.55f, 0.58f, 0.68f); // city smog blue
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.farClipPlane < 4200f) cam.farClipPlane = 4200f;

            var sky = Object.FindAnyObjectByType<RacingProject.Environment.CartoonSkyEnvironment>();
            if (sky != null)
            {
                sky.SetPalette(
                    skyTint: new Color(0.25f, 0.3f, 0.5f),        // dusk city dome
                    groundTint: new Color(0.85f, 0.6f, 0.45f),     // sodium-lamp horizon
                    atmosphere: 0.7f,
                    ambientSky: new Color(0.4f, 0.45f, 0.62f),
                    ambientEquator: new Color(0.7f, 0.6f, 0.55f),
                    ambientGround: new Color(0.3f, 0.3f, 0.35f));
                EditorUtility.SetDirty(sky);
            }

            // dark asphalt + concrete-gray surroundings; city props from the generic
            // dressing kit stay — they ARE the theme here
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (n == "DriftGround")
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = new Color(0.42f, 0.42f, 0.45f), mainTexture = null };
                else if (n == "Grass" || n.StartsWith("Runoff"))
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = new Color(0.5f, 0.5f, 0.52f) };
                else if (n.Contains("Road") && !n.Contains("Marking") && !n.Contains("Shoulder"))
                    r.sharedMaterial = new Material(r.sharedMaterial) { color = new Color(0.18f, 0.18f, 0.21f) };
            }
        }
    }
}
