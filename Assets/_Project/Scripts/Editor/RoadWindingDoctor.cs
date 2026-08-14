using UnityEngine;
using UnityEditor;
using RacingProject.Track;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// WINDING IS SACRED — the installed-track version of the FlatLoopTrackMesh
    /// self-heal (HANDOFF-2026-07-16 lesson #1). Blender/AI tracks arrive as FBX
    /// meshes with no runtime guard: any triangle wound to face DOWN is invisible
    /// to physics raycasts (backface-culled), so wheels fall through that patch —
    /// the car hovers, drops, and "jumps" exactly there. This doctor scans every
    /// drivable surface (TrackSurfaceProfile, non-Barrier), reports down-facing
    /// triangles, and flips them on a corrected mesh copy (filter + collider).
    /// </summary>
    public static class RoadWindingDoctor
    {
        [MenuItem("RaceQuest/Doctor/Scan + Fix Road Winding")]
        public static void ScanAndFix() => ScanAndFix(null);

        /// <summary>Scan drivable surfaces and flip down-facing triangles. Pass a
        /// scope root to limit to its children (GeneratedTrackInstaller does), or
        /// null for the whole scene. Returns the number of triangles corrected.</summary>
        public static int ScanAndFix(GameObject scope)
        {
            var profiles = scope != null
                ? scope.GetComponentsInChildren<TrackSurfaceProfile>(true)
                : Object.FindObjectsByType<TrackSurfaceProfile>(FindObjectsSortMode.None);

            int surfaces = 0, sick = 0, flippedTotal = 0;
            foreach (var prof in profiles)
            {
                if (prof.Kind == TrackSurfaceProfile.SurfaceKind.Barrier) continue;
                var mc = prof.GetComponent<MeshCollider>();
                var mf = prof.GetComponent<MeshFilter>();
                Mesh src = mc != null ? mc.sharedMesh : (mf != null ? mf.sharedMesh : null);
                if (src == null) continue;
                if (!src.isReadable && !MakeReadable(ref src))
                { Debug.LogWarning($"[WINDING] '{prof.name}' mesh not readable and could not enable Read/Write — skipped."); continue; }
                surfaces++;

                var verts = src.vertices;
                var tris = src.triangles;
                var l2w = prof.transform.localToWorldMatrix;
                int flipped = 0;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector3 a = l2w.MultiplyPoint3x4(verts[tris[t]]);
                    Vector3 b = l2w.MultiplyPoint3x4(verts[tris[t + 1]]);
                    Vector3 c = l2w.MultiplyPoint3x4(verts[tris[t + 2]]);
                    if (Vector3.Cross(b - a, c - a).y < 0f)
                    {
                        (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
                        flipped++;
                    }
                }

                int triCount = tris.Length / 3;
                if (flipped == 0)
                {
                    Debug.Log($"[WINDING] '{prof.name}' OK — {triCount} triangles all face UP.");
                    continue;
                }

                sick++;
                flippedTotal += flipped;
                var fixedMesh = Object.Instantiate(src);
                fixedMesh.name = src.name + "_windingFixed";
                fixedMesh.triangles = tris;
                fixedMesh.RecalculateNormals();
                fixedMesh.RecalculateBounds();
                Undo.RecordObjects(new Object[] { mf, mc }, "Fix road winding");
                if (mf != null) mf.sharedMesh = fixedMesh;
                if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = fixedMesh; }
                EditorUtility.SetDirty(prof.gameObject);
                Debug.LogWarning($"[WINDING] '{prof.name}' had {flipped}/{triCount} triangles facing DOWN — flipped UP (physics fell through those patches).");
            }
            Debug.Log($"[WINDING] Doctor done: {surfaces} drivable surfaces scanned, {sick} had inverted triangles, {flippedTotal} triangles corrected.");
            return flippedTotal;
        }

        /// <summary>Track FBXs import with Read/Write off — flip it on the importer so
        /// the doctor can see the triangles, then re-resolve the mesh after reimport.</summary>
        private static bool MakeReadable(ref Mesh src)
        {
            string path = AssetDatabase.GetAssetPath(src);
            if (string.IsNullOrEmpty(path)) return false;
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return false;
            string meshName = src.name;
            importer.isReadable = true;
            importer.SaveAndReimport();
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj is Mesh m && m.name == meshName) { src = m; break; }
            Debug.Log($"[WINDING] enabled Read/Write on '{path}'.");
            return src != null && src.isReadable;
        }
    }
}
