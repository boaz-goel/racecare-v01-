using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// MeshColliders on BOTH Road and Grass so a wheel leaving the asphalt still finds ground
    /// (grass is a slow runoff surface, not a hole). Only the CenterLine decal stays visual-only.
    /// Called after every stadium build.
    /// </summary>
    public static class TrackRoadColliderBaker
    {
        public static void FinalizeStadiumTrack(GameObject trackRoot)
        {
            if (trackRoot == null) return;

            // CenterLine is a thin painted decal — it must never have physics.
            StripCollider(trackRoot.transform, "CenterLine");

            // Both drivable surfaces get a solid collider (Grass added by CleanStadiumTrackKit,
            // but re-baked here defensively in case it was built without one).
            BakeSurfaceCollider(trackRoot.transform.Find("Road"));
            BakeSurfaceCollider(trackRoot.transform.Find("Grass"));

            foreach (var col in trackRoot.GetComponentsInChildren<Collider>())
            {
                col.gameObject.isStatic = true;
                if (col is MeshCollider meshCol && meshCol.sharedMesh != null)
                {
                    meshCol.convex = false;
                    Physics.BakeMesh(meshCol.sharedMesh.GetInstanceID(), convex: false);
                }
            }

            Physics.SyncTransforms();
        }

        private static void BakeSurfaceCollider(Transform surface)
        {
            if (surface == null) return;

            surface.gameObject.isStatic = true;
            var meshFilter = surface.GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null) return;

            var meshCol = surface.GetComponent<MeshCollider>();
            if (meshCol == null)
                meshCol = surface.gameObject.AddComponent<MeshCollider>();

            meshCol.sharedMesh = meshFilter.sharedMesh;
            meshCol.convex = false;
            Physics.BakeMesh(meshFilter.sharedMesh.GetInstanceID(), convex: false);
        }

        private static void StripCollider(Transform parent, string childName)
        {
            var t = parent.Find(childName);
            if (t == null) return;
            var col = t.GetComponent<Collider>();
            if (col != null)
                Object.DestroyImmediate(col);
        }
    }
}
