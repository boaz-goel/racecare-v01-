using System.Collections.Generic;
using RacingProject.Track;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Finds geometry sitting over the tarmac by TRIANGLE, not by object.
    ///
    /// Menu 53 sweeps whole GameObjects, and on this track that cannot work: MesaScatter
    /// merges 61 rocks into 4 combined meshes so the scene draws in four calls instead of
    /// sixty-one. The sweep therefore sees four objects the size of the whole valley, each
    /// with its pivot nowhere near any particular rock, and correctly concludes that none
    /// of them "is" on the road. One rock genuinely parked on the racing line is invisible
    /// to it. That is why the rocks kept coming back after each fix: the instrument could
    /// not see the thing the fix was aimed at.
    ///
    /// This reports instead of deleting. Deleting triangles would punch holes in a rock
    /// and leave a worse artifact than the intrusion, and more importantly the fix belongs
    /// upstream — if triangles are over the road then MesaScatter's clearance test let
    /// something through, and that is what should change. This tells us whether it did,
    /// and exactly where to look.
    /// </summary>
    public static class RoadTriangleIntrusion
    {
        // Road half-width plus kerb. Deliberately generous: a rock whose skirt reaches the
        // kerb still reads as "on the road" at 200km/h even if it never touches tarmac.
        private const float RoadHalf = 14f;
        private const float Kerb     = 3.2f;

        // Only geometry the car could actually hit. Arches are meant to pass OVER the road
        // and would otherwise be reported as intrusions on every run.
        private const float MaxHeightAboveRoad = 6f;

        // MENU 53c ("CUT scenery off the road") LIVED HERE AND HAS BEEN DELETED.
        //
        // It removed exactly the triangles this tool reports, and the report was right —
        // but the repair was wrong. These meshes are 61 rocks merged into 4, and cutting
        // triangles out of a merged solid leaves ragged holes and orphaned shards floating
        // in the air. Boaz saw them within a minute: "leftovers of mesh and things in the
        // air". I had claimed the cut would be invisible because the triangles were buried
        // at ground level. That was a guess, and it was wrong.
        //
        // The fix belongs upstream, in MesaScatter's clearance margin, because the unit of
        // "move it off the road" is a whole rock. This file reports; it no longer edits.

        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/53b · Road intrusions by TRIANGLE", priority = 504)]
        public static void Run()
        {
            var wp = Object.FindFirstObjectByType<TrackPathWaypoints>();
            if (wp == null) { Debug.LogError("[TRI] No TrackPathWaypoints in this scene."); return; }

            // Cache the lap once; this is an O(triangles x waypoints) job otherwise.
            int n = wp.Count;
            var lap = new Vector3[n];
            for (int i = 0; i < n; i++) lap[i] = wp.GetCenter(i);

            float reach = RoadHalf + Kerb;
            float reach2 = reach * reach;

            var report = new List<string>();
            int totalBad = 0;

            foreach (var mf in Object.FindObjectsByType<MeshFilter>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                string nm = mf.gameObject.name;
                // The road itself, its kerbs and the waypoint markers are supposed to be there.
                if (nm.StartsWith("GEO_Track") || nm.Contains("Road") || nm.Contains("Kerb")) continue;

                var verts = mesh.vertices;
                var tris  = mesh.triangles;
                var l2w   = mf.transform.localToWorldMatrix;

                int bad = 0;
                Vector3 worst = Vector3.zero;

                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector3 c = l2w.MultiplyPoint3x4(
                        (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) / 3f);

                    for (int i = 0; i < n; i++)
                    {
                        Vector3 d = lap[i] - c;
                        float dy = c.y - lap[i].y;
                        d.y = 0f;
                        if (d.sqrMagnitude >= reach2) continue;
                        if (dy < -2f || dy > MaxHeightAboveRoad) continue;  // under road, or an arch overhead
                        bad++;
                        worst = c;
                        break;
                    }
                }

                if (bad > 0)
                {
                    totalBad += bad;
                    report.Add($"  {nm,-28} {bad,6} triangle(s) over the road, e.g. at " +
                               $"({worst.x:F0}, {worst.y:F0}, {worst.z:F0})");
                }
            }

            if (totalBad == 0) { Debug.Log("[TRI] Road is clear — no triangles over the tarmac."); return; }

            Debug.LogWarning($"[TRI] {totalBad} triangle(s) over the road:\n" + string.Join("\n", report));
        }
    }
}
