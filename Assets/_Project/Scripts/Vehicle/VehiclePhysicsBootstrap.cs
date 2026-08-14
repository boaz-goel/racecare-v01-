using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>Vehicle-vs-vehicle hard collision off — chase mode uses soft separation instead of jamming.</summary>
    public static class VehiclePhysicsBootstrap
    {
        private static bool _applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoApply() => Apply();

        public static void Apply()
        {
            if (_applied) return;
            int vehicle = LayerMask.NameToLayer(VehiclePhysicsLayers.Vehicle);
            if (vehicle < 0) return;
            Physics.IgnoreLayerCollision(vehicle, vehicle, true);
            _applied = true;
        }
    }
}
