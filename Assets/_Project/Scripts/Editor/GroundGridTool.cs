using System.IO;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Generates a tiled checker texture + matte URP material and applies it to the ground,
    /// so the player can read the car's speed from the moving pattern (see docs/design-feel.md:
    /// "feel the speed"). Menu: Tools > RacingProject > Apply Ground Grid.
    /// Reusable by the scene builder so rebuilds keep the textured floor.
    /// </summary>
    public static class GroundGridTool
    {
        private const string ArtFolder = "Assets/_Project/Art";
        private const string TexFolder = ArtFolder + "/Textures";
        private const string MatFolder = ArtFolder + "/Materials";
        private const string TexPath = TexFolder + "/GroundChecker.png";
        private const string MatPath = MatFolder + "/GroundGrid.mat";

        // Plane is 10 units at scale 1; the prototype ground is scaled 60 (= 600 units).
        // Tiling 100 over UV 0..1 → one checker pair every ~6 units = clear, non-shimmery cells.
        private const float Tiling = 100f;

        [MenuItem(RacingProjectMenuOrder.Root + "90 Advanced/Apply Ground Grid", priority = RacingProjectMenuOrder.AdvancedRoot + 32)]
        public static void ApplyGroundGrid()
        {
            Material mat = CreateOrUpdateGridMaterial();

            var ground = GameObject.Find("Ground");
            if (ground == null)
            {
                Debug.LogWarning("[GroundGridTool] No 'Ground' object in the open scene.");
                return;
            }

            var renderer = ground.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
                EditorUtility.SetDirty(renderer);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(ground.scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(ground.scene);
                Debug.Log("[GroundGridTool] Applied grid material to 'Ground'.");
            }
        }

        /// <summary>Creates (or refreshes) the checker texture + matte material and returns it.</summary>
        public static Material CreateOrUpdateGridMaterial()
        {
            EnsureFolder(ArtFolder);
            EnsureFolder(TexFolder);
            EnsureFolder(MatFolder);

            if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath) == null)
                GenerateCheckerTexture();

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MatPath);
            }

            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", new Vector2(Tiling, Tiling));
            mat.SetFloat("_Smoothness", 0.08f); // matte asphalt, avoids glare
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void GenerateCheckerTexture()
        {
            const int size = 256;
            const int cells = 2; // 2x2 checker per tile; world tiling handles density
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 9
            };

            Color a = new Color(0.34f, 0.36f, 0.40f); // light slab
            Color b = new Color(0.20f, 0.22f, 0.25f); // dark slab
            Color line = new Color(0.85f, 0.88f, 0.95f); // bright cell border for extra speed cue
            int cellPx = size / cells;
            const int lineW = 4;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool on = (((x / cellPx) + (y / cellPx)) & 1) == 0;
                    Color c = on ? a : b;

                    int mx = x % cellPx;
                    int my = y % cellPx;
                    if (mx < lineW || my < lineW || mx >= cellPx - lineW || my >= cellPx - lineW)
                        c = line;

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply(true);

            File.WriteAllBytes(TexPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(TexPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(TexPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 9;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
