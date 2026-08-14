using UnityEngine;

namespace RacingProject.Network
{
    /// <summary>
    /// Moves a car from host state snapshots (20 Hz) using a SNAPSHOT BUFFER rendered
    /// ~1.5 intervals in the past — the standard "interpolation delay" scheme. Real
    /// Wi-Fi delivers 20 Hz packets 30–80 ms apart; chasing the newest snapshot from
    /// its arrival time (the old scheme) turns that jitter into visible speed-up /
    /// freeze / teleport steps. Rendering slightly in the past means there are almost
    /// always two REAL snapshots to interpolate between, so remote cars glide.
    /// Used on clients for ALL cars (including the local player's own car —
    /// host-authoritative, per the spec's anti-cheat rule) and on the host for
    /// nothing (host cars are real physics).
    /// </summary>
    public class RemoteVehicleProxy : MonoBehaviour
    {
        public byte PlayerId;

        private const float SnapshotInterval = 1f / LanProtocol.StateSendRate;
        private const float InterpDelay = SnapshotInterval * 1.5f; // render this far in the past
        private const float MaxExtrapolation = 0.25f;              // then hold, never run away
        private const float PosSmoothRate = 14f;                   // exp smoothing, fps-independent
        private const float TeleportDistance = 15f;                // respawn/reset snaps instantly

        private struct Snap
        {
            public Vector3 Pos;
            public Vector3 Vel;
            public float Yaw;
            public float T; // arrival time
        }

        private readonly Snap[] _buf = new Snap[16]; // ring buffer, newest at _head
        private int _head = -1;
        private int _count;
        private bool _hasState;

        public void Configure(byte id)
        {
            PlayerId = id;

            // Physics off — the host owns the truth. Keep colliders for checkpoint
            // triggers (local lap timing) but never fight the snapshots.
            if (TryGetComponent(out Rigidbody rb))
                rb.isKinematic = true;
            if (TryGetComponent(out Vehicle.VehicleController vc))
                vc.enabled = false;
            var bot = GetComponent<Vehicle.SplineFollowBotDriver>();
            if (bot != null) bot.enabled = false;
        }

        public void ApplySnapshot(in LanProtocol.CarState s)
        {
            // teleport guard — respawn/reset on the host snaps instantly
            if (_hasState && (s.Position - Newest().Pos).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                _head = -1;
                _count = 0;
                transform.SetPositionAndRotation(s.Position, Quaternion.Euler(0f, s.YawDeg, 0f));
            }

            _head = (_head + 1) % _buf.Length;
            _buf[_head] = new Snap { Pos = s.Position, Vel = s.Velocity, Yaw = s.YawDeg, T = Time.time };
            if (_count < _buf.Length) _count++;

            if (!_hasState)
            {
                transform.SetPositionAndRotation(s.Position, Quaternion.Euler(0f, s.YawDeg, 0f));
                _hasState = true;
            }
        }

        private Snap Newest() => _buf[_head];

        private Snap At(int stepsBack) =>
            _buf[(_head - stepsBack + _buf.Length * 2) % _buf.Length];

        private void Update()
        {
            if (!_hasState || _count == 0) return;

            float renderT = Time.time - InterpDelay;
            Vector3 targetPos;
            float targetYaw;

            var newest = Newest();
            if (renderT >= newest.T)
            {
                // Buffer ran dry (late packet / loss) — extrapolate along the last
                // velocity, capped, then hold. No hard freeze mid-interval.
                float over = Mathf.Min(renderT - newest.T, MaxExtrapolation);
                targetPos = newest.Pos + newest.Vel * over;
                targetYaw = newest.Yaw;
            }
            else
            {
                // Find the two snapshots bracketing renderT (newest → oldest).
                targetPos = At(_count - 1).Pos;
                targetYaw = At(_count - 1).Yaw;
                for (int back = 0; back < _count - 1; back++)
                {
                    Snap b = At(back), a = At(back + 1);
                    if (renderT >= a.T)
                    {
                        float u = b.T - a.T > 0.0001f ? Mathf.Clamp01((renderT - a.T) / (b.T - a.T)) : 1f;
                        targetPos = Vector3.Lerp(a.Pos, b.Pos, u);
                        targetYaw = Mathf.LerpAngle(a.Yaw, b.Yaw, u);
                        break;
                    }
                }
            }

            // Frame-rate independent smoothing toward the interpolated target (the old
            // fixed 0.6-per-frame lerp was fps-dependent and traced the 20 Hz staircase).
            float k = 1f - Mathf.Exp(-PosSmoothRate * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, targetPos, k);
            float yaw = Mathf.LerpAngle(transform.eulerAngles.y, targetYaw, k);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
