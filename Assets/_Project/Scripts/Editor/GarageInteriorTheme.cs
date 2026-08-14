using System.Globalization;
using RacingProject.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Turns the bare garage circuit into an interior.
    ///
    /// The generated-track installer applies SUNSET CIRCUIT to everything it touches —
    /// an outdoor preset with a #D4B89E horizon haze. On an enclosed concrete car park
    /// that reads as an orange sky leaking through the ceiling, which is why the first
    /// drive looked like nothing in particular. This replaces it.
    ///
    /// Every colour comes from the ART_DIRECTION locked palette, and the meaning-hue rule
    /// decides which lamp gets which:
    ///   · ambient fixtures are Xenon White — the palette's plain "brightest highlight",
    ///     deliberately NOT a meaning hue, because background light must not claim to mean
    ///     anything.
    ///   · marker fixtures are Electric Violet, which §1.2 reserves for "interactive /
    ///     focus ... checkpoint gates". A marker light marks a decision, so it has earned it.
    ///
    /// Re-runnable: it rebuilds its own materials and re-stamps every fixture.
    /// </summary>
    public static class GarageInteriorTheme
    {
        private const string TrackRoot = "GEO_Track_GarageCircuit";
        private const string MatDir = "Assets/_Project/Art/TrackPieces/Generated";

        // ART_DIRECTION §1.1
        private static readonly Color PlumCarbon   = Hex("#14101F");
        private static readonly Color PanelIndigo  = Hex("#231A38");
        private static readonly Color SlateHaze    = Hex("#6E6288");
        private static readonly Color XenonWhite   = Hex("#F5F0FF");
        private static readonly Color ElectricViol = Hex("#8A5CFF");

        [MenuItem("Tools/Racing Project/10 Tracks/95 · Apply Garage Interior Theme")]
        public static void Apply()
        {
            var root = GameObject.Find(TrackRoot);
            if (root == null)
            {
                Debug.LogError($"[GARAGE] No '{TrackRoot}' in the scene — install the lap first (menu 90).");
                return;
            }

            // ── 1. atmosphere: kill the outdoor preset ────────────────────────────────
            // Dense fog is not just mood here. It is the only thing that stops the far end
            // of a 90 m deck from being fully visible, and that near-view limit is what an
            // enclosed space feels like.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = PlumCarbon;
            RenderSettings.fogDensity = 0.014f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor    = PanelIndigo * 0.35f;
            RenderSettings.ambientEquatorColor = PlumCarbon * 0.8f;
            RenderSettings.ambientGroundColor  = PlumCarbon * 0.5f;
            RenderSettings.skybox = null;

            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                // A sun indoors is wrong, but zero kills every surface normal and the whole
                // thing flattens to silhouette. A dim, cool fill keeps the concrete readable.
                l.color = SlateHaze;
                l.intensity = 0.18f;
                l.transform.rotation = Quaternion.Euler(72f, 35f, 0f);
                EditorUtility.SetDirty(l);
            }

            // ── 2. concrete ───────────────────────────────────────────────────────────
            var deck   = SurfaceMat("MAT_Garage_Deck",   PanelIndigo, 0.92f);
            var struc  = SurfaceMat("MAT_Garage_Struct", PlumCarbon,  0.88f);
            int painted = 0;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.name.StartsWith("LIGHT_")) continue;
                mr.sharedMaterial = mr.name == "Road" ? deck : struc;
                painted++;
            }

            // ── 3. the fixtures ───────────────────────────────────────────────────────
            var lampAmb  = EmissiveMat("MAT_Garage_LampAmb",  XenonWhite);
            var lampMark = EmissiveMat("MAT_Garage_LampMark", ElectricViol);
            var lampDead = SurfaceMat("MAT_Garage_LampDead",  SlateHaze * 0.35f, 0.9f);

            int amb = 0, mark = 0, dead = 0;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.name;
                if (!n.StartsWith("LIGHT_")) continue;
                if (n.EndsWith("_Rod")) { mr.sharedMaterial = struc; continue; }

                GarageLightFlicker.Kind kind;
                Color colour;
                if (n.StartsWith("LIGHT_MARK")) { kind = GarageLightFlicker.Kind.Marker;  colour = ElectricViol; mr.sharedMaterial = lampMark; mark++; }
                else if (n.StartsWith("LIGHT_DEAD")) { kind = GarageLightFlicker.Kind.Dead; colour = Color.black; mr.sharedMaterial = lampDead; dead++; }
                else { kind = GarageLightFlicker.Kind.Ambient; colour = XenonWhite; mr.sharedMaterial = lampAmb; amb++; }

                var f = mr.GetComponent<GarageLightFlicker>() ?? mr.gameObject.AddComponent<GarageLightFlicker>();
                // Seed off the world position, so the pattern is stable across runs and
                // neighbours never blink together.
                Vector3 p = mr.transform.position;
                f.Configure(kind, colour, Mathf.Abs(p.x * 0.37f + p.z * 0.11f) % 97f);
                EditorUtility.SetDirty(f);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();

            Debug.Log($"[GARAGE] PASS — interior theme applied: fog #14101F @0.014, sun dimmed to 0.18, " +
                      $"{painted} structure mesh(es) recoloured, fixtures {amb} ambient / {mark} marker / {dead} dead. Saved.");
        }

        private static Material SurfaceMat(string name, Color c, float rough)
        {
            var m = Load(name) ?? Create(name);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 1f - rough);
            m.SetFloat("_Metallic", 0f);
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material EmissiveMat(string name, Color c)
        {
            var m = Load(name) ?? Create(name);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 3.5f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Load(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");

        private static Material Create(string name)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            System.IO.Directory.CreateDirectory(MatDir);
            AssetDatabase.CreateAsset(m, $"{MatDir}/{name}.mat");
            return m;
        }

        private static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            float R(int i) => int.Parse(hex.Substring(i, 2), NumberStyles.HexNumber) / 255f;
            return new Color(R(0), R(2), R(4)).linear;
        }
    }
}
