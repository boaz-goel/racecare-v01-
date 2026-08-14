using System.Linq;
using System.Text;
using RacingProject.Track;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Reads the scene's atmosphere back as NUMBERS and scores it against
    /// TRACK_QUALITY_BAR.
    ///
    /// `TERRAIN §3.8` calls for "the instrument" and marks it PLANNED, "do this
    /// first" — and it was never built. Without it every look decision is an argument
    /// about a screenshot: I claim a palette landed, Boaz says it looks the same, and
    /// neither of us can prove anything. The bar rows this covers (A2, A4, A5, A7,
    /// A11) are all measurable, so they should be measured.
    ///
    /// It changes nothing. It only reports.
    /// </summary>
    public static class AtmosphereAudit
    {
        [MenuItem("Tools/Racing Project/70 Diagnostics/96 · Atmosphere Audit")]
        public static void Run()
        {
            var sb = new StringBuilder("\n[ATMO-AUDIT] ===================================\n");

            // ── fog ───────────────────────────────────────────────────────────────
            sb.AppendLine($"fog          : {(RenderSettings.fog ? "ON" : "OFF")}  mode={RenderSettings.fogMode}");
            sb.AppendLine($"fog colour   : {Hex(RenderSettings.fogColor)}   lum {Lum(RenderSettings.fogColor):F2}");
            if (RenderSettings.fogMode == FogMode.Linear)
                sb.AppendLine($"fog range    : {RenderSettings.fogStartDistance:F0} m -> {RenderSettings.fogEndDistance:F0} m");
            else
                sb.AppendLine($"fog density  : {RenderSettings.fogDensity:F5}/m");

            // ── ambient ───────────────────────────────────────────────────────────
            sb.AppendLine($"ambient mode : {RenderSettings.ambientMode}");
            sb.AppendLine($"ambient sky  : {Hex(RenderSettings.ambientSkyColor)}   " +
                          $"eq {Hex(RenderSettings.ambientEquatorColor)}   " +
                          $"gnd {Hex(RenderSettings.ambientGroundColor)}");

            // ── sun: BAR A7 wants exactly one, elevation 25-35 ────────────────────
            var suns = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                             .Where(l => l.type == LightType.Directional && l.enabled).ToArray();
            sb.AppendLine($"\ndirectional lights: {suns.Length}   (A7 wants exactly 1)");
            foreach (var s in suns)
            {
                float elev = s.transform.rotation.eulerAngles.x;
                if (elev > 180f) elev -= 360f;
                bool ok = elev >= RacingPalette.SunElevationMin && elev <= RacingPalette.SunElevationMax;
                sb.AppendLine($"  {s.name,-22} elev {elev,6:F1}°  {(ok ? "PASS" : "FAIL - want 25-35°")}" +
                              $"   colour {Hex(s.color)}  intensity {s.intensity:F2}  shadows {s.shadows}");
            }

            // ── the ground surfaces, and the A4/A5 separation as a number ─────────
            sb.AppendLine("\nground / road surfaces (A11 wants >= 3 distinguishable):");
            var interesting = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.sharedMaterial != null)
                .Where(r => { string n = r.name;
                              return n.Contains("Road") || n.Contains("Ground") || n.Contains("Runoff")
                                     || n.Contains("Grass") || n.Contains("Terrain") || n.Contains("Shoulder"); })
                .GroupBy(r => r.name)
                .Select(g => (name: g.Key, count: g.Count(), col: g.First().sharedMaterial.color))
                .OrderByDescending(x => x.count)
                .Take(10).ToArray();

            foreach (var s in interesting)
                sb.AppendLine($"  {s.name,-22} x{s.count,-4} {Hex(s.col)}  lum {Lum(s.col):F2}");

            // Exact "Road" first. The first version of this matched by Contains and picked
            // RoadMarkings_Worn as the road surface, which made the separation read 0.05
            // when the real figure was 0.23 - an instrument that lies is worse than none.
            var road = interesting.FirstOrDefault(s => s.name == "Road");
            if (road.name == null)
                road = interesting.FirstOrDefault(s => s.name.Contains("Road")
                                                       && !s.name.Contains("Marking")
                                                       && !s.name.Contains("Shoulder"));
            var around = interesting.FirstOrDefault(s => s.name.Contains("Ground") || s.name.Contains("Runoff")
                                                        || s.name.Contains("Grass"));
            if (road.name != null && around.name != null)
            {
                float sep = Mathf.Abs(Lum(road.col) - Lum(around.col));
                sb.AppendLine($"\nA4/A5 grayscale separation: {sep:F2}   " +
                              $"({(sep >= 0.40f ? "PASS" : "FAIL - bar wants >= 0.40")})");
                sb.AppendLine($"  road '{road.name}' lum {Lum(road.col):F2} vs '{around.name}' lum {Lum(around.col):F2}");
                if (Lum(road.col) > Lum(around.col))
                    sb.AppendLine("  NOTE: the road is LIGHTER than its surroundings. TERRAIN §3.6 wants the " +
                                  "surroundings to carry the lighter value against a near-black road.");
            }

            // distinguishable = luminance apart by at least 0.10
            int distinct = 0;
            for (int i = 0; i < interesting.Length; i++)
                if (!interesting.Take(i).Any(o => Mathf.Abs(Lum(o.col) - Lum(interesting[i].col)) < 0.10f))
                    distinct++;
            sb.AppendLine($"A11 distinguishable ground treatments: {distinct}   " +
                          $"({(distinct >= 3 ? "PASS" : "FAIL - bar wants >= 3")})");

            // ── horizon integrity: does the ground run out before the fog hides it? ──
            // A visible ground-plane edge breaks the illusion instantly. Linear fog must
            // reach full strength BEFORE the furthest ground vertex, or the player sees
            // the world end.
            var biggest = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.bounds.size.x > 200f || r.bounds.size.z > 200f)
                .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z)
                .Take(3).ToArray();
            sb.AppendLine("\nhorizon integrity:");
            foreach (var b in biggest)
                sb.AppendLine($"  {b.name,-22} extent {b.bounds.size.x:F0} x {b.bounds.size.z:F0} m   " +
                              $"half-diagonal {(b.bounds.size.magnitude * 0.5f):F0} m");
            if (biggest.Length > 0 && RenderSettings.fogMode == FogMode.Linear)
            {
                float reach = biggest[0].bounds.size.magnitude * 0.5f;
                bool hidden = RenderSettings.fogEndDistance <= reach;
                sb.AppendLine($"  fog ends at {RenderSettings.fogEndDistance:F0} m, ground reaches {reach:F0} m -> " +
                              $"{(hidden ? "PASS - the edge is inside full fog" : "FAIL - the ground edge is VISIBLE past the fog")}");
            }

            // ── what is shouting? saturation is what the eye goes to first ───────────
            sb.AppendLine("\nloudest colours in the scene (saturation, top 8):");
            var loud = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.sharedMaterial != null)
                .GroupBy(r => r.name)
                .Select(g => (name: g.Key, col: g.First().sharedMaterial.color))
                .Select(x => (x.name, x.col, sat: Sat(x.col)))
                .OrderByDescending(x => x.sat)
                .Take(8);
            foreach (var l in loud)
                sb.AppendLine($"  {l.name,-24} {Hex(l.col)}  sat {l.sat:F2}  lum {Lum(l.col):F2}" +
                              $"{(l.sat > 0.55f ? "   <- louder than anything in the palette" : "")}");

            sb.AppendLine("===================================================");
            Debug.Log(sb.ToString());
        }

        private static float Lum(Color c) => c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;

        private static float Sat(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return max <= 0.0001f ? 0f : (max - min) / max;
        }

        private static string Hex(Color c) =>
            $"#{Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255):X2}" +
            $"{Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255):X2}" +
            $"{Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255):X2}";
    }
}
