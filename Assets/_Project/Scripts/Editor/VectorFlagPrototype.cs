using Dudy.VectorTool;
using RacingProject.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// ONE waving flag, built with Vector Shape Tool, so it can be looked at before
    /// fifty of them exist.
    ///
    /// Boaz, 2026-08-11: "make a square in vector and give it the flexibility and
    /// behaviour of a waving flag, and ONLY if it looks good replace the others."
    /// That order is the whole point — building all of them first and judging after is
    /// exactly how the car park went wrong.
    ///
    /// KNOWN COST, stated before anyone measures it: the wave is driven by
    /// NoiseWaveSpeed, and VectorShapeLine calls Rebuild() EVERY FRAME while that is
    /// non-zero. The package author's own comment calls it "the most expensive path in
    /// the package". One flag is free; fifty may not be. This prototype answers both
    /// questions at once — does it look right, and what does it cost.
    /// </summary>
    public static class VectorFlagPrototype
    {
        private const string RootName = "VectorFlag_Prototype";
        private const string AssetDir = "Assets/_Project/Art/TrackPieces/Generated";

        [MenuItem("Tools/Racing Project/10 Tracks/98 · Vector Flag — ONE prototype")]
        public static void Build()
        {
            var W = RacingPalette.WadiRumSunrise;

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            Vector3 at = SpotNearStart();

            var root = new GameObject(RootName);
            root.transform.position = at;

            // ── the pole ──────────────────────────────────────────────────────────
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pole.name = "Flag_Pole";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 3f, 0f);
            pole.transform.localScale = new Vector3(0.18f, 6f, 0.18f);
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.GetComponent<MeshRenderer>().sharedMaterial =
                Mat("MAT_Flag_Pole", Color.Lerp(W.Structure, W.Ground, 0.3f));

            // ── the cloth: a square, authored in the shape's XY plane ─────────────
            var shape = ScriptableObject.CreateInstance<VectorShape>();
            shape.name = "VS_FlagSquare";
            const float w = 2.4f, h = 1.5f;
            shape.SetPoints(new System.Collections.Generic.List<ShapePoint>
            {
                new ShapePoint(new Vector3(0f, 0f, 0f)),
                new ShapePoint(new Vector3(w,  0f, 0f)),
                new ShapePoint(new Vector3(w,  h,  0f)),
                new ShapePoint(new Vector3(0f, h,  0f)),
            });
            shape.SetClosed(true);
            // Resolution is what the wave has to bend. A 4-point square with no
            // subdivision cannot ripple — it can only tilt.
            shape.SetResolution(14);
            System.IO.Directory.CreateDirectory(AssetDir);
            AssetDatabase.CreateAsset(shape, $"{AssetDir}/VS_FlagSquare.asset");

            var cloth = new GameObject("Flag_Cloth");
            cloth.transform.SetParent(root.transform, false);
            cloth.transform.localPosition = new Vector3(0.1f, 4.2f, 0f);
            cloth.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var line = cloth.AddComponent<VectorShapeLine>();
            line.Shape = shape;

            // Fill makes it cloth rather than an outline.
            line.FillEnabled = true;
            line.FillInheritColor = false;
            line.FillOpacity = 1f;
            line.FillColor = Color.Lerp(RacingPalette.ElectricViolet, W.Structure, 0.35f);

            // A thin bright edge so the silhouette survives at speed (§3.2). This is the
            // one place a meaning hue is allowed to stay bright: it is a MARKER.
            line.LineWidth = 0.10f;
            line.Color = RacingPalette.ElectricViolet;
            line.Tube3D = false;
            line.FaceCamera = false;

            // Glow is cheap here (a shader on the existing quad) and the sunrise sky is
            // light, so keep it low or it will wash out - additive needs a darker background.
            line.GlowEnabled = true;
            line.GlowIntensity = 1.6f;
            line.GlowFalloff = 2.4f;
            line.GlowCoreBoost = 0.15f;   // NOT near 1: that burns the hue to white

            // ── the wave: this is the flag, and it is the expensive path ──────────
            line.NoiseEnabled = true;
            line.NoiseAmplitude = 0.22f;
            line.NoiseWavelength = 1.15f;
            line.NoiseWaveSpeed = 2.1f;   // non-zero => Rebuild() every frame
            line.NoiseRandom = 0.25f;
            // IN-PLANE ONLY. The first attempt waved on Z as well, which is what actually
            // makes cloth ripple — and the tool answered with
            //   "Fill: a region could not be fully triangulated ... self-intersecting art".
            // The fill is a 2D triangulation of the outline, so pushing that outline out of
            // its own plane makes it cross itself in projection and the fill breaks.
            //
            // So a FILLED shape cannot ripple out of plane. In-plane wave keeps the fill
            // valid: the top and bottom edges flutter, the sheet itself stays flat. Whether
            // that reads as cloth is exactly the question this prototype exists to answer —
            // and if it does not, the honest alternative is an outline-only neon flag with
            // no fill, which is the shape this tool is actually best at.
            line.NoiseAxisX = false;
            line.NoiseAxisY = true;
            line.NoiseAxisZ = false;

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();

            Debug.Log($"[VFLAG] ONE prototype at {at}. Cloth {w}x{h} m, curve resolution 14, " +
                      $"wave amp {line.NoiseAmplitude} / speed {line.NoiseWaveSpeed} on Y+Z. " +
                      $"Wave speed is non-zero, so this object rebuilds its mesh EVERY FRAME — " +
                      $"fine for one, measure before fifty.");
        }

        /// <summary>Somewhere the camera is already looking: the start line if there is
        /// one, otherwise just off the road.</summary>
        private static Vector3 SpotNearStart()
        {
            foreach (var n in new[] { "StartFinishLine", "StartGantry", "RaceGrid" })
            {
                var go = GameObject.Find(n);
                if (go != null) return go.transform.position + new Vector3(6f, 0f, 0f);
            }
            var road = GameObject.Find("Road");
            if (road != null && road.TryGetComponent(out MeshRenderer mr))
                return new Vector3(mr.bounds.center.x, 0f, mr.bounds.min.z + 20f);
            return Vector3.zero;
        }

        private static Material Mat(string name, Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }
    }
}
