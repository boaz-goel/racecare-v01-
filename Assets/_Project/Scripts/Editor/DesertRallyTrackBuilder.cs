using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// SKULL VALLEY — the desert rally scene (track #2, alongside the GP circuit):
    ///  • serpentine drift-tech layout: almost no straights, constant winding S-flow
    ///  • EXTREME elevation: bigger climbs/drops than the GP, corner+crest combos
    ///  • theme pass: grey cracked asphalt, dry cracked sand, dusty orange air,
    ///    cacti + rocks instead of trees, camel herds, circling vultures, sand wind,
    ///    and a GIANT cartoon skull half-buried on the horizon (atmospheric fade).
    /// Same physics pipeline as every track (BuildFromPolyline) — golden rule intact.
    /// </summary>
    public static class DesertRallyTrackBuilder
    {
        private const string ModelsDir = "Assets/_Project/Art/Models/";

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/35 · Build Desert Rally (Skull Valley)", priority = 151)]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[DESERT] Exit Play Mode first.");
                return;
            }

            if (!DrivingTestTrackBuilder.BuildFromPolyline(BuildSerpentine(), "Desert Rally — Skull Valley", null))
            {
                EditorUtility.DisplayDialog("Desert build failed",
                    "Drivability check failed. See Console.", "OK");
                return;
            }

            var root = GameObject.Find(DriftTestCircuitBuilder.TrackRootName);
            if (root != null) ApplyDesertTheme(root.transform);
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[DESERT] Skull Valley ready — drift-tech serpentine, dusty air, the skull watches. Ctrl+S done.");
        }

        /// <summary>
        /// Serpentine loop: radius pulses at 3/5/8 lobes = endless linked corners, and a
        /// 4-layer elevation stack noticeably wilder than the GP circuit.
        /// </summary>
        private static Vector3[] BuildSerpentine()
        {
            const int N = 72;
            var pts = new List<Vector3>(N);
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)N;
                float a = t * Mathf.PI * 2f;
                float r = 175f + 52f * Mathf.Sin(a * 3f) + 26f * Mathf.Sin(a * 5f + 1.1f) +
                          14f * Mathf.Sin(a * 8f + 2.4f);
                // EXTREME rally elevation — crest-corner combos everywhere
                float y = 7.5f * Mathf.Sin(a * 2f) + 3.6f * Mathf.Sin(a * 4f + 1.2f) +
                          1.6f * Mathf.Sin(a * 9f + 2.5f);
                pts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            }
            pts.Add(pts[0]); // closed
            return pts.ToArray();
        }

        // ------------------------------------------------------------------ THEME
        private static void ApplyDesertTheme(Transform root)
        {
            RecolorSurfaces(root);
            DesertMood();
            SwapVegetation(root);
            PlaceDesertLife(root);
            PlaceSkull(root);

            var wind = new GameObject("SandWind");
            wind.transform.SetParent(root, false);
            wind.AddComponent<RacingProject.Environment.SandWind>();
        }

        private static void RecolorSurfaces(Transform root)
        {
            var cracked = EnsureCrackedTexture();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.gameObject.name;
                if (n.Contains("Road") && !n.Contains("Marking"))
                {
                    var m = new Material(r.sharedMaterial) { color = new Color(0.44f, 0.43f, 0.45f) };
                    m.mainTexture = cracked; m.mainTextureScale = new Vector2(10f, 10f);
                    m.SetTexture("_BaseMap", cracked);
                    r.sharedMaterial = m; // old grey asphalt, cracked in places
                }
                else if (n == "Grass" || n.StartsWith("Runoff"))
                {
                    var m = new Material(r.sharedMaterial) { color = new Color(0.86f, 0.7f, 0.46f) };
                    m.mainTexture = cracked; m.mainTextureScale = new Vector2(6f, 6f);
                    m.SetTexture("_BaseMap", cracked);
                    r.sharedMaterial = m; // dry sand shoulder
                }
                else if (n == "DriftGround")
                {
                    var m = new Material(r.sharedMaterial) { color = new Color(0.8f, 0.63f, 0.4f) };
                    m.mainTexture = cracked; m.mainTextureScale = new Vector2(40f, 40f);
                    m.SetTexture("_BaseMap", cracked);
                    r.sharedMaterial = m; // CRACKED DRY DESERT floor
                }
            }
        }

        private static void DesertMood()
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(24f, -55f, 0f);
                    l.color = new Color(1f, 0.62f, 0.3f); // harsh desert orange
                    l.intensity = 1.25f;
                    l.shadowStrength = 0.7f;
                }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 60f;   // HEAVY dusty air
            RenderSettings.fogEndDistance = 520f;
            RenderSettings.fogColor = new Color(0.85f, 0.64f, 0.4f);
        }

        private static void SwapVegetation(Transform root)
        {
            // greens out…
            var doomed = new List<GameObject>();
            foreach (Transform c in root)
                if (c.name.StartsWith("Scenery_Tree") || c.name.StartsWith("Scenery_Bush") ||
                    c.name.StartsWith("Scenery_FlowerPatch") || c.name.StartsWith("Scenery_GrassTuft"))
                    doomed.Add(c.gameObject);
            foreach (var g in doomed) Object.DestroyImmediate(g);

            // …cacti and rocks in
            var cactusA = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_CactusA.fbx");
            var cactusB = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_CactusB.fbx");
            var rockA = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_RockA.fbx");
            var rockB = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_RockB.fbx");
            if (cactusA == null)
            {
                Debug.LogWarning("[DESERT] Desert FBX set not imported yet — run 35 again after import.");
                return;
            }

            for (int i = 0; i < 60; i++)
            {
                var prefab = (i % 4) switch { 0 => cactusA, 1 => cactusB, 2 => rockA, _ => rockB };
                float ang = (i / 60f) * Mathf.PI * 2f + Hash(i, 3) % 100 * 0.01f;
                float rad = 215f + Hash(i, 4) % 140;
                PlaceGrounded(prefab, root, $"Scenery_Desert_{i}",
                    new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad),
                    Hash(i, 5) % 360, 1.6f + (Hash(i, 6) % 20) * 0.06f);
            }
        }

        private static void PlaceDesertLife(Transform root)
        {
            var camel = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Camel.fbx");
            var vulture = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_Vulture.fbx");
            if (camel != null)
            {
                foreach (var (ang, count) in new[] { (0.7f, 3), (2.6f, 2), (4.5f, 3) })
                    for (int i = 0; i < count; i++)
                        PlaceGrounded(camel, root, $"Scenery_Camel_{ang}_{i}",
                            new Vector3(Mathf.Cos(ang) * (265f + i * 9f) + i * 5f, 0f,
                                        Mathf.Sin(ang) * (265f + i * 9f)),
                            Hash(i, 21) % 360, 2.6f);
            }
            if (vulture != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    float ang = i * 1.05f;
                    var v = (GameObject)PrefabUtility.InstantiatePrefab(vulture, root);
                    v.name = $"Scenery_Vulture_{i}";
                    v.transform.localPosition = new Vector3(
                        Mathf.Cos(ang) * 150f, 38f + (i % 3) * 9f, Mathf.Sin(ang) * 150f);
                    v.transform.localScale = Vector3.one * 3f;
                    var circ = v.AddComponent<RacingProject.Environment.VultureCircler>();
                    circ.Configure(24f + i * 5f, 7f + (i % 3) * 3f, i * 60f);
                }
            }
        }

        private static void PlaceSkull(Transform root)
        {
            var skull = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "RQ_SkullHalf.fbx");
            if (skull == null) return;
            var s = (GameObject)PrefabUtility.InstantiatePrefab(skull, root);
            s.name = "Scenery_GiantSkull";
            // FAR and ENORMOUS: half-buried on the horizon, fog paints the atmospheric
            // perspective color shift automatically.
            s.transform.localPosition = new Vector3(120f, -14f, 430f);
            s.transform.localRotation = Quaternion.Euler(0f, 205f, 0f); // face the valley
            s.transform.localScale = Vector3.one * 55f;
        }

        // ---------------------------------------------------------------- helpers
        private static void PlaceGrounded(GameObject prefab, Transform root, string name,
            Vector3 localPos, float yaw, float scale)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            g.name = name;
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            g.transform.localScale = Vector3.one * scale;
            Vector3 world = root.TransformPoint(localPos);
            if (Physics.Raycast(world + Vector3.up * 300f, Vector3.down, out var hit, 900f,
                    ~0, QueryTriggerInteraction.Ignore))
                g.transform.position = new Vector3(world.x, hit.point.y, world.z);
        }

        private static Texture2D EnsureCrackedTexture()
        {
            const string path = "Assets/_Project/Art/CrackedDry.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // dry-mud crack web: dark ridges where the noise field folds
                float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                float crack = Mathf.Abs(n - 0.5f) < 0.016f ? 0.72f : 1f;
                float grain = 0.93f + 0.07f * Mathf.PerlinNoise(x * 0.3f + 9f, y * 0.3f);
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(crack * grain * 255f), 0, 255);
                px[y * S + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static int Hash(int a, int b)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663;
                return Mathf.Abs(h);
            }
        }
    }
}
