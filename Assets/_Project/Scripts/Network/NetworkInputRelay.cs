using UnityEngine;
using RacingProject.InputSystem;

namespace RacingProject.Network
{
    /// <summary>
    /// IVehicleInput fed from the network. Lives on host-side cars that represent
    /// remote players: the client's packets land here, VehicleController reads it
    /// like any other input source. If packets stop (>0.5s), inputs decay to zero
    /// so a dropped phone coasts to a stop instead of ghost-driving.
    /// </summary>
    public class NetworkInputRelay : MonoBehaviour, IVehicleInput
    {
        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public bool Drift { get; private set; }
        // LAN v1 packs drift as one flag bit — remote cars drift full-on or not at all.
        public float DriftAmount => Drift ? 1f : 0f;
        public bool EnergyActivate { get; private set; }

        private float _lastPacketTime;
        private uint _lastSeq;

        public void Apply(uint seq, in LanProtocol.NetworkInputData data)
        {
            if (seq != 0 && seq <= _lastSeq) return; // drop stale/reordered packets
            _lastSeq = seq;
            Throttle = data.Throttle;
            Steer = data.Steer;
            Drift = data.Drift;
            EnergyActivate = data.EnergyActivate;
            _lastPacketTime = Time.unscaledTime;
        }

        private void Update()
        {
            if (Time.unscaledTime - _lastPacketTime <= 0.5f) return;
            Throttle = 0f;
            Steer = 0f;
            Drift = false;
            EnergyActivate = false;
        }
    }
}
