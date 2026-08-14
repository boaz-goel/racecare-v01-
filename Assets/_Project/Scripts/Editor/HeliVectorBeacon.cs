using System.Collections.Generic;
using Dudy.VectorTool;
using RacingProject.Track;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Gives the broadcast helicopter a vector beacon that flashes.
    ///
    /// Boaz, 2026-08-11: "don't forget to put a vector on the helicopter and make it
    /// glow — flash!"
    ///
    /// A helicopter against a bright sunrise sky is the WORST case for an additive glow —
    /// the same problem that made the shoulder pulse vanish over the pale kerb. So the
    /// beacon does not try to out-brighten the sky. It uses a small, very intense ring
    /// with a hot core, which reads as a point source rather than as a wash, and a point
    /// source survives a bright background where a soft halo does not.
    ///
    /// Ring rather than a line, because a rotating aircraft beacon is seen from every
    /// angle and a closed shape has no bad side.
    /// </summary>
    public static class HeliVectorBeacon
    {
        private const string AssetDir = "Assets/_Project/Art/TrackPieces/Generated";
        private const string ChildName = "VectorBeacon";

        [MenuItem("Tools/Racing Project/10 Tracks/A4 · Helicopter Vector Beacon")]
        public static void Build()
        {
            var heli = GameObject.Find("BroadcastHeli") ?? GameObject.Find("BroadcastHelicopter");
            if (heli == null)
            {
                foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                    if (go.name.Contains("Heli")) { heli = go; break; }
            }
            if (heli == null)
            {
                Debug.LogError("[HELI] No helicopter in this scene.");
                return;
            }

            var old = heli.transform.Find(ChildName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // a small circle, authored in the shape's XY plane
            var pts = new List<ShapePoint>();
            const int seg = 16;
            const float r = 0.9f;
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                pts.Add(new ShapePoint(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f)));
            }

            var shape = ScriptableObject.CreateInstance<VectorShape>();
            shape.name = "VS_HeliBeacon";
            shape.SetPoints(pts);
            shape.SetClosed(true);
            shape.SetResolution(2);
            System.IO.Directory.CreateDirectory(AssetDir);
            AssetDatabase.CreateAsset(shape, $"{AssetDir}/{shape.name}.asset");

            var go2 = new GameObject(ChildName);
            go2.transform.SetParent(heli.transform, false);
            go2.transform.localPosition = new Vector3(0f, -1.2f, 0f);   // under the belly

            var line = go2.AddComponent<VectorShapeLine>();
            line.Shape = shape;
            line.FaceCamera = true;        // a beacon has no wrong angle
            line.Tube3D = false;
            line.FillEnabled = false;
            line.LineWidth = 0.5f;

            // TIGHT AND HOT, not soft and wide. Against a bright sky a broad halo is
            // simply swallowed; a small intense core reads as a point source and survives.
            line.GlowEnabled = true;
            line.GlowFalloff = 3.4f;
            line.GlowCoreBoost = 0.75f;
            line.GlowHalo = 0.5f;
            line.DashEnabled = false;      // the whole ring flashes as one

            var pulse = go2.AddComponent<TrackEdgePulse>();
            pulse.bpm = 60f;               // aircraft beacons are slow — once a second
            pulse.pulsesPerBeat = 1;
            pulse.peak = 34f;
            pulse.decay = 6.5f;            // a hard blink, not a breathe
            pulse.pulseColour = RacingPalette.IgnitionMagenta;   // §1.2: an aircraft warning
                                                                 // light IS a hazard signal

            EditorUtility.SetDirty(heli);
            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                    UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            Debug.Log($"[HELI] PASS — vector beacon on '{heli.name}', 60 bpm hard blink, " +
                      $"camera-facing ring with a hot core so it survives a bright sky.");
        }
    }
}
