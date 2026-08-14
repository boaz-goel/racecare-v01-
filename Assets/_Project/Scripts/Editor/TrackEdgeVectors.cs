using System.Collections.Generic;
using Dudy.VectorTool;
using RacingProject.Track;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Lays a Vector Shape line down each shoulder of the track and wires it to the beat.
    ///
    /// Boaz, 2026-08-11: "make a long vector along both shoulders, make it invisible, and
    /// run really fast pulses in time with the music."
    ///
    /// The shape is built from the lap's own waypoints, offset left and right, so the
    /// lines follow the road exactly rather than approximating it. It is a shoulder, not
    /// decoration placed near a shoulder.
    ///
    /// VectorShape authors points in its XY plane and interpolates Z, so the line lies
    /// flat by rotating the object -90 on X and feeding track X/Z into shape X/Y. Track
    /// height goes into the shape's Z, which is the one axis it interpolates linearly —
    /// exactly right for a road that rises and falls.
    /// </summary>
    public static class TrackEdgeVectors
    {
        private const string RootName = "EdgeLines_Pulse";
        private const string AssetDir = "Assets/_Project/Art/TrackPieces/Generated";

        [MenuItem("Tools/Racing Project/10 Tracks/A3 · Track Edge Pulse (vector shoulders)")]
        public static void Build()
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            var wp = Object.FindAnyObjectByType<TrackPathWaypoints>();
            if (wp == null || wp.Count < 20)
            {
                Debug.LogError("[EDGE] No waypoints — install the lap first.");
                return;
            }

            // ON THE ASPHALT, NOT ON THE KERB. Boaz: "it runs next to the bright kerb
            // background and then there is no colour contrast." That is additive blending
            // doing what it does — it ADDS to what is behind, so a pale kerb swallows it.
            // Moving the line inboard onto the near-black road (#231A38) gives it the dark
            // background the glow shader needs, and costs nothing.
            const float halfRoad = 11.2f;
            const float lift = 0.35f;       // clear of the tarmac so it never z-fights
            // One sample every few waypoints: the shape's own curve resolution smooths
            // the rest, and fewer points means a cheaper rebuild if anything ever forces one.
            const int stride = 3;

            var root = new GameObject(RootName);
            System.IO.Directory.CreateDirectory(AssetDir);

            int made = 0, points = 0;
            foreach (int side in new[] { -1, 1 })
            {
                var pts = new List<ShapePoint>();
                for (int i = 0; i < wp.Count; i += stride)
                {
                    Vector3 c = wp.GetCenter(i);
                    Vector3 t = wp.GetTangent(i); t.y = 0f;
                    if (t.sqrMagnitude < 0.0001f) continue;
                    t.Normalize();
                    Vector3 r = Vector3.Cross(Vector3.up, t).normalized;
                    Vector3 p = c + r * (side * halfRoad) + Vector3.up * lift;

                    // world X/Z -> shape X/Y, world height -> shape Z (the interpolated axis)
                    //
                    // NOTE THE MINUS. Rotating -90 about X maps (x,y,z) -> (x, z, -y), so
                    // feeding world Z straight into shape Y came back NEGATED and the whole
                    // shoulder was built mirrored across the track — present, lit, pulsing,
                    // and nowhere near the road. Pre-negating cancels it.
                    pts.Add(new ShapePoint(new Vector3(p.x, -p.z, p.y)));
                }
                if (pts.Count < 4) continue;

                // WORKS DURING PLAY MODE. AssetDatabase.CreateAsset throws
                // "This cannot be used during play mode", and this builder kept dying on it
                // mid-session while the game was running — which is exactly when you want to
                // retune a live effect. Reuse the asset if it exists, and fall back to an
                // in-memory shape rather than refusing to run.
                string shapeName = $"VS_Edge_{(side < 0 ? "L" : "R")}";
                string path = $"{AssetDir}/{shapeName}.asset";
                var shape = AssetDatabase.LoadAssetAtPath<VectorShape>(path);
                bool isNew = shape == null;
                if (isNew) shape = ScriptableObject.CreateInstance<VectorShape>();
                shape.name = shapeName;
                shape.SetPoints(pts);
                shape.SetClosed(true);        // a lap is a loop, so the pulse never restarts
                shape.SetResolution(2);       // straight between samples; the samples ARE the curve
                if (isNew && !Application.isPlaying) AssetDatabase.CreateAsset(shape, path);
                else if (!isNew) EditorUtility.SetDirty(shape);

                var go = new GameObject($"Edge_{(side < 0 ? "L" : "R")}");
                go.transform.SetParent(root.transform, false);
                go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // lay the plane flat

                var line = go.AddComponent<VectorShapeLine>();
                line.Shape = shape;
                line.Tube3D = false;
                line.FaceCamera = false;
                line.FillEnabled = false;
                line.LineWidth = 0.55f;

                // INVISIBLE UNTIL IT PULSES. Short dashes with big gaps mean the shoulder
                // is dark most of the time and a travelling dash reads as a surge rather
                // than as a lit strip.
                // Density is per-UV, and this line is kilometres long, so 26 made every
                // dash microscopic — invisible even when fully lit. Wider width and a much
                // lower density give pulses you can actually see travelling.
                // FEWER, LONGER, BRIGHTER. It read as a flicker because the dashes were
                // short, dense and fast — the eye integrates that into noise. Long dashes
                // with big gaps travelling slower read as a SURGE, which is the thing.
                // A THIN WIRE. Boaz: "they read and they work, but they're far too strong
                // and take all the attention — can you make them a thin thread?"
                //
                // The previous pass over-corrected: 2.6 m wide with a 1.2 halo is a light
                // BAR, and a bar competes with the road. A thin bright filament reads as
                // MORE electrical, not less — the eye reads current as fine and intense,
                // never as broad and soft. Width and halo come down hard; the timing that
                // finally worked stays untouched.
                line.LineWidth = 0.35f;
                line.DashEnabled = true;
                line.DashLength = 2.4f;
                line.DashGap = 9f;
                line.DashDensity = 1.6f;
                line.DashSoftCap = 0.45f;      // head and tail on each pulse

                line.GlowEnabled = true;
                line.GlowFalloff = 3.2f;       // tighter falloff = filament, not wash
                line.GlowCoreBoost = 0.55f;    // the brightness lives in the CORE now
                line.GlowHalo = 0.25f;
                line.GlowHaloWidth = 0.25f;
                line.NoiseEnabled = false;     // never the wave path - it rebuilds every frame

                var pulse = go.AddComponent<TrackEdgePulse>();
                pulse.bpm = 128f;
                pulse.pulsesPerBeat = 1;
                pulse.peak = 7f;               // was 26 — it should punctuate, not dominate
                pulse.decay = 3.2f;

                made++;
                points += pts.Count;
            }

            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                    UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());

            Debug.Log($"[EDGE] PASS — {made} shoulder line(s), {points} points total, built from " +
                      $"the lap's own waypoints. Dark until it pulses; dash flow only, so it " +
                      $"costs one SetFloat per frame and never rebuilds. BPM 128, 2 pulses/beat — " +
                      $"assign an AudioSource to TrackEdgePulse.follow to drive it from the music itself.");
        }
    }
}
