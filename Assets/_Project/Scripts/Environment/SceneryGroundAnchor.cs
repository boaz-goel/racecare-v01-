using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.Environment
{
    /// <summary>Snaps decor to track/terrain on load so trees and signs sit on the ground.</summary>
    public class SceneryGroundAnchor : MonoBehaviour
    {
        [SerializeField] private float _raycastHeight = 80f;
        [SerializeField] private float _maxDrop = 120f;
        [SerializeField] private float _surfaceOffset = 0f;

        private void Start() => SnapToGround();

        public void SnapToGround()
        {
            Physics.SyncTransforms();
            int trackLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.TrackSurface);
            int mask = trackLayer >= 0 ? (1 << trackLayer) : ~0;

            Vector3 origin = transform.position + Vector3.up * _raycastHeight;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, _maxDrop + _raycastHeight, mask,
                    QueryTriggerInteraction.Ignore))
            {
                if (!Physics.Raycast(origin, Vector3.down, out hit, _maxDrop + _raycastHeight, ~0,
                        QueryTriggerInteraction.Ignore))
                    return;
            }

            transform.position = hit.point + hit.normal * _surfaceOffset;
        }
    }
}
