using System.Collections.Generic;
using RacingProject.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Grandstands that follow the road, stacked like a real stadium, with a crowd in them.
    ///
    /// Boaz, 2026-08-11, correcting my first attempt: "I didn't mean scale it 4x — I meant
    /// DUPLICATE the existing one 4 times and put them one on top of the other as a
    /// continuation, like in stadiums. And arrange them along the curve of the road. You
    /// could put loads of tiny people in different colours."
    ///
    /// He was right and I had built walls. A stand scaled 4x is a monolith; the same small
    /// deck repeated upward with a setback is a STADIUM, because the reading comes from the
    /// repeat, not the size. Same artist's rule as before — a small thing, many times —
    /// applied vertically this time.
    ///
    /// THE CROWD IS THE PERFORMANCE TRAP. ~3,600 people as separate objects would be
    /// ~3,600 draw calls against a budget of 150. They are combined into ONE mesh PER
    /// COLOUR for the whole bank, so the entire crowd costs five draw calls — the same
    /// merge-by-category lesson the RCC track pack ships its circuits with.
    /// </summary>
    public static class GrandstandBanks
    {
        private const string RootName = "Landmarks_Grandstands";

        [MenuItem("Tools/Racing Project/10 Tracks/99 · Grandstand Banks (start line)")]
        public static void Build()
        {
            var W = RacingPalette.WadiRumSunrise;

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            var wp = Object.FindAnyObjectByType<TrackPathWaypoints>();
            if (wp == null || wp.Count < 30)
            {
                Debug.LogError("[STANDS] No waypoints — install the lap first.");
                return;
            }

            var root = new GameObject(RootName);

            const int perSide = 15;
            const int decks = 4;          // Boaz: the same unit, four times, stacked
            const float sideOffset = 30f;
            // TOUCHING, NOT SPACED. Boaz 2026-08-11: "the stands need to face the track and
            // be flush against each other." A stand is 14 m wide, so a stride that lands
            // them ~14 m apart makes a continuous wall of seating the way a real main
            // straight has, instead of a row of separate huts.
            const int stride = 2;

            // Crowd colours. Kept deliberately muted and cool-leaning so three thousand
            // specks read as a CROWD rather than as confetti competing with the car.
            Color[] crowdCols =
            {
                RacingPalette.XenonWhite * 0.86f,
                Color.Lerp(RacingPalette.SlateHaze, RacingPalette.XenonWhite, 0.35f),
                Color.Lerp(RacingPalette.ElectricViolet, RacingPalette.SlateHaze, 0.55f),
                Color.Lerp(RacingPalette.AfterburnAmber, RacingPalette.SlateHaze, 0.62f),
                Color.Lerp(RacingPalette.PanelIndigo, RacingPalette.SlateHaze, 0.45f),
            };
            var crowd = new List<CombineInstance>[crowdCols.Length];
            for (int i = 0; i < crowd.Length; i++) crowd[i] = new List<CombineInstance>();
            var cubeMesh = CubeMesh();
            var rnd = new System.Random(4242);

            Color concrete = Color.Lerp(W.Structure, W.Ground, 0.42f);
            Color shade = Color.Lerp(W.Structure, RacingPalette.PlumCarbon, 0.35f);

            int stands = 0, people = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < perSide; i++)
                {
                    // Follow the LAP, not a straight line. Position and heading both come
                    // from the track's own waypoints, so the bank curves with the road the
                    // way a real circuit's does.
                    int idx = (i * stride) % wp.Count;
                    Vector3 centre = wp.GetCenter(idx);
                    Vector3 fwd = wp.GetTangent(idx); fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                    fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    Vector3 at = centre + right * (side * sideOffset);
                    var go = new GameObject($"Stand_{(side < 0 ? "L" : "R")}{i:00}");
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = at;
                    // FACE THE TRACK. The seating steps back and up AWAY from where the
                    // stand looks, so the stand's forward has to point at the road — not
                    // along it. Previously it was aligned with the track tangent, which
                    // seated three thousand people looking at the back of the next stand.
                    Vector3 lookAtTrack = -right * side;
                    go.transform.rotation = Quaternion.LookRotation(lookAtTrack, Vector3.up);

                    people += Stand(go.transform, decks, concrete, shade, W,
                                    crowd, cubeMesh, crowdCols.Length, rnd);
                    stands++;
                }
            }

            // ── the crowd, merged: one mesh per colour for the WHOLE bank ───────────
            for (int c = 0; c < crowdCols.Length; c++)
            {
                if (crowd[c].Count == 0) continue;
                var mesh = new Mesh { name = $"CrowdMerged_{c}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(crowd[c].ToArray(), true, true);
                var go = new GameObject($"Crowd_{c}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat($"MAT_Crowd_{c}", crowdCols[c]);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            int tris = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                tris += mf.sharedMesh.triangles.Length / 3;
            Debug.Log($"[STANDS] PASS — {stands} stands of {decks} stacked decks, following the " +
                      $"lap's own waypoints. {people:N0} people merged into {crowdCols.Length} meshes " +
                      $"({crowdCols.Length} draw calls, not {people:N0}). {tris:N0} triangles total.");
        }

        /// <summary>
        /// One stand = the SAME small deck repeated upward, each one set back and raised.
        /// That repeat is what reads as a stadium; scaling a single deck reads as a wall.
        /// </summary>
        private static int Stand(Transform parent, int decks, Color concrete, Color shade,
                                 RacingPalette.World W, List<CombineInstance>[] crowd,
                                 Mesh cube, int colourCount, System.Random rnd)
        {
            const float width = 14f;
            const float deckRise = 4.2f;    // one deck's height
            const float deckDepth = 5.0f;   // one deck's depth
            const int stepsPerDeck = 3;
            int people = 0;

            for (int d = 0; d < decks; d++)
            {
                float baseY = d * deckRise;
                float baseZ = -(d * deckDepth * 0.78f);   // each deck steps BACK as it rises

                for (int s = 0; s < stepsPerDeck; s++)
                {
                    float y = baseY + s * (deckRise / stepsPerDeck);
                    float z = baseZ - s * (deckDepth / stepsPerDeck);
                    Box(parent, $"D{d}S{s}", new Vector3(0f, y + 0.35f, z),
                        new Vector3(width, 0.7f, deckDepth / stepsPerDeck),
                        s % 2 == 0 ? concrete : Color.Lerp(concrete, shade, 0.3f));

                    // people on this step
                    int n = 9;
                    for (int p = 0; p < n; p++)
                    {
                        float px = -width * 0.44f + (width * 0.88f) * (p + 0.5f) / n
                                 + (float)(rnd.NextDouble() - 0.5) * 0.7f;
                        var m = Matrix4x4.TRS(
                            parent.localToWorldMatrix.MultiplyPoint3x4(
                                new Vector3(px, y + 1.25f, z + 0.1f)),
                            parent.rotation,
                            new Vector3(0.55f, 1.1f, 0.45f));
                        crowd[rnd.Next(colourCount)].Add(new CombineInstance { mesh = cube, transform = m });
                        people++;
                    }
                }

                // the front rail of each deck — the horizontal line that says "tier"
                Box(parent, $"D{d}_Rail", new Vector3(0f, baseY + deckRise - 0.4f, baseZ + 0.4f),
                    new Vector3(width, 0.8f, 0.35f),
                    Color.Lerp(RacingPalette.ElectricViolet, W.Structure, 0.5f));
            }

            // roof over the top deck only
            float topY = decks * deckRise;
            Box(parent, "Roof", new Vector3(0f, topY + 3.2f, -(decks * deckDepth * 0.78f) * 0.6f),
                new Vector3(width + 1.4f, 0.45f, decks * deckDepth * 0.7f),
                Color.Lerp(concrete, W.Fog, 0.15f));
            return people;
        }

        private static void Box(Transform parent, string name, Vector3 localPos, Vector3 size, Color col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat("MAT_Stand_" + name, col);
        }

        private static Mesh CubeMesh()
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = t.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(t);
            return m;
        }

        private static Material Mat(string name, Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Smoothness", 0.05f);
            return m;
        }
    }
}
