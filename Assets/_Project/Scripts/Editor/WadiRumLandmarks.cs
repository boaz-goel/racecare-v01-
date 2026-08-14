using System.Collections.Generic;
using RacingProject.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// The two things Vulture Pass has nothing of: something on the horizon, and
    /// something to look at. Both from Docs/Briefs/VulturePass.md.
    ///
    /// Built from primitives on purpose. Organic rock sculpting is the thing I am
    /// demonstrably bad at, and Boaz was right to doubt it — but a horizon ridge is a
    /// strip with a varying top edge, and Petra's Nabataean god-blocks (the "Djinn
    /// blocks") are literally monumental CUBES carved from the cliff. The authentic
    /// landmark for this place happens to be the one shape a parametric builder makes
    /// well. Boaz's idea, 2026-08-11.
    ///
    /// Re-runnable: it deletes its own roots and rebuilds.
    /// </summary>
    public static class WadiRumLandmarks
    {
        private const string HorizonRoot = "Horizon";      // installer's no-collider list
        private const string LandmarkRoot = "Landmarks";   // ditto

        [MenuItem("Tools/Racing Project/10 Tracks/97 · Wadi Rum — Horizon + Djinn Block")]
        public static void Build()
        {
            var W = RacingPalette.WadiRumSunrise;
            Vector3 centre = TrackCentre(out float trackRadius);

            for (int i = 0; i < 3; i++) Kill($"{HorizonRoot}_{i}");
            Kill(HorizonRoot);   // legacy single-root builds
            Kill(LandmarkRoot);

            // ── the horizon layer: three bands, three values (TERRAIN §3.1) ─────────
            // Each ring is further, lower in contrast and closer to the fog colour, which
            // is what aerial perspective IS. Silhouette only — no detail survives at
            // 400-1200 m anyway (§3.2), so paying for any would be waste.
            // Each band is its OWN root with its own follow fraction, which is the whole
            // point: a single shared root can only ever have one parallax rate, and one
            // rate is no parallax at all. Near bands copy less of the camera and so drift
            // faster against the foreground; far bands copy nearly all of it and barely
            // move. That difference between the layers IS the depth cue.
            var bands = new[]
            {
                // radius, height, jaggedness, pull toward fog, follow fraction
                (r: 760f,  h: 150f, jag: 0.60f, fog: 0.42f, follow: 0.55f),
                (r: 900f,  h: 235f, jag: 0.45f, fog: 0.66f, follow: 0.74f),
                (r: 1020f, h: 340f, jag: 0.30f, fog: 0.84f, follow: 0.90f),
            };
            for (int i = 0; i < bands.Length; i++)
            {
                var b = bands[i];
                var root = new GameObject($"{HorizonRoot}_{i}");
                root.transform.position = centre;
                root.AddComponent<HorizonFollower>().follow = b.follow;

                var go = new GameObject($"HorizonBand_{i}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = RidgeRing(b.r, b.h, b.jag, 96, 1000 + i * 37);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Flat($"MAT_Horizon_{i}",
                    RacingPalette.AtDistance(W.Structure, W.Fog, b.fog));
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // ── the Djinn block: one landmark, seen from three reveals (§7) ─────────
            var marks = new GameObject(LandmarkRoot);
            marks.transform.position = Vector3.zero;
            // Placed off the inside of the loop so it sits in frame down several
            // straights rather than being passed once. §7: one landmark seen three times
            // beats three landmarks seen once — it gives the world a centre.
            Vector3 at = centre + new Vector3(trackRadius * 0.42f, 0f, trackRadius * 0.30f);
            DjinnBlock(marks.transform, at, height: 74f, W);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[WADI] PASS — horizon: {bands.Length} silhouette bands at " +
                      $"{bands[0].r:F0}/{bands[1].r:F0}/{bands[2].r:F0} m from centre; " +
                      $"1 Djinn block 74 m tall at {at}. Centre {centre}, track radius {trackRadius:F0} m.");
        }

        /// <summary>A closed ring of quads whose TOP edge wanders. Bottom sits below the
        /// ground so no gap can show under it.</summary>
        private static Mesh RidgeRing(float radius, float height, float jag, int segments, int seed)
        {
            var rnd = new System.Random(seed);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var heights = new float[segments + 1];

            // two octaves of wander: broad massifs, then notches. Smooth-wrapped so the
            // ring has no seam.
            float p1 = (float)rnd.NextDouble() * 100f, p2 = (float)rnd.NextDouble() * 100f;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = Mathf.Sin(t * Mathf.PI * 2f * 3f + p1) * 0.6f
                        + Mathf.Sin(t * Mathf.PI * 2f * 7f + p2) * 0.4f;
                heights[i] = height * (1f - jag * 0.5f + jag * 0.5f * a);
            }
            heights[segments] = heights[0];

            for (int i = 0; i <= segments; i++)
            {
                float ang = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                verts.Add(dir * radius + Vector3.down * 40f);   // buried skirt
                verts.Add(dir * radius + Vector3.up * heights[i]);
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                // wound to face INWARD, toward the track
                tris.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
            }

            var m = new Mesh { name = $"HorizonRidge_{radius:F0}" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// A Nabataean god-block: a slightly tapered monolith with a stepped crown and a
        /// carved recess on the face. Four boxes. Real ones are ~9 m; this is 74 m because
        /// it has to read as the world's centre from several hundred metres of straight.
        /// </summary>
        private static void DjinnBlock(Transform parent, Vector3 at, float height, RacingPalette.World W)
        {
            // First attempt read as a shipping container: a near-black body under a bright
            // ORANGE lid. Two different hues on four boxes is what does that — a monolith
            // is ONE material catching light differently, never a body plus a coloured cap.
            // Every part now sits in the same rock family, separated only by VALUE, and the
            // sun does the rest.
            float w = height * 0.62f;
            Color rock = Color.Lerp(W.Structure, W.Ground, 0.45f);   // lit sandstone, not shadow

            var body = Box(parent, "DjinnBlock_Body", at + Vector3.up * (height * 0.5f - 4f),
                           new Vector3(w, height, w * 0.92f), rock);
            Taper(body, 0.86f);

            Box(parent, "DjinnBlock_Crown", at + Vector3.up * (height - 3f),
                new Vector3(w * 0.95f, height * 0.075f, w * 0.87f),
                Color.Lerp(rock, W.Fog, 0.18f));                     // one step lighter, same rock
            Box(parent, "DjinnBlock_Plinth", at + Vector3.up * 2f,
                new Vector3(w * 1.22f, 8f, w * 1.14f),
                Color.Lerp(rock, W.Structure, 0.35f));               // one step darker, same rock
            // the carved niche — the one piece of "detail", and it is a dark inset box
            Box(parent, "DjinnBlock_Niche", at + Vector3.up * (height * 0.34f) + new Vector3(0f, 0f, -w * 0.47f),
                new Vector3(w * 0.30f, height * 0.30f, 2.5f),
                Color.Lerp(W.Structure, RacingPalette.PlumCarbon, 0.7f));
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>());   // Landmarks = cosmetic
            go.GetComponent<MeshRenderer>().sharedMaterial = Flat("MAT_" + name, col);
            return go;
        }

        private static void Taper(GameObject go, float topScale)
        {
            var mf = go.GetComponent<MeshFilter>();
            var m = Object.Instantiate(mf.sharedMesh);
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++)
                if (v[i].y > 0f) { v[i].x *= topScale; v[i].z *= topScale; }
            m.vertices = v;
            m.RecalculateNormals();
            mf.sharedMesh = m;
        }

        private static Material Flat(string name, Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Smoothness", 0.05f);
            return m;
        }

        private static void Kill(string n)
        {
            var go = GameObject.Find(n);
            if (go != null) Object.DestroyImmediate(go);
        }

        private static Vector3 TrackCentre(out float radius)
        {
            var road = GameObject.Find("Road");
            if (road != null && road.TryGetComponent(out MeshRenderer mr))
            {
                radius = Mathf.Max(mr.bounds.extents.x, mr.bounds.extents.z);
                return new Vector3(mr.bounds.center.x, 0f, mr.bounds.center.z);
            }
            radius = 600f;
            return Vector3.zero;
        }
    }
}
