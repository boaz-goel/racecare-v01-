using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// TEMPORARY Phase 0 diagnostics — logs the drive state twice a second so we can see
    /// exactly why the car misbehaves (wheel ground contact, speed, throttle, teleports).
    /// Attach via Tools → Racing Project → 90 Advanced → Attach Drive Diagnostics.
    /// Remove once G0 is green.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(VehicleController))]
    public class VehicleDriveDiagnostics : MonoBehaviour
    {
        // This component ended up saved onto every car (player + all 12 bots) in
        // Prototype and all four Race_*.unity scenes — Debug.Log with a full stack
        // trace, twice a second, times 13 cars, every race. That's a real, constant
        // frame-time cost, not just an editor-only nuisance (Debug.Log isn't stripped
        // from device builds by default). Default OFF so the leftover components are
        // inert; VehicleDiagnosticsAttacher flips this on for an actual debug session.
        public static bool Enabled = false;

        private const float LogInterval = 0.5f;
        private const float TeleportThresholdM = 2f;

        private VehicleController _vc;
        private Rigidbody _rb;
        private BoxCollider _box;
        private float _nextLog;
        private Vector3 _lastPos;
        private bool _hasLastPos;

        private void Awake()
        {
            _vc = GetComponent<VehicleController>();
            _rb = GetComponent<Rigidbody>();
            _box = GetComponent<BoxCollider>();
        }

        private void FixedUpdate()
        {
            if (!Enabled) return;

            // Teleport detector — any jump > 2m in one physics step is a snap/reset, not driving.
            if (_hasLastPos)
            {
                float jump = Vector3.Distance(transform.position, _lastPos);
                if (jump > TeleportThresholdM)
                    Debug.LogWarning($"[DIAG] TELEPORT {jump:F1}m in one step! from {_lastPos} to {transform.position}");
            }
            _lastPos = transform.position;
            _hasLastPos = true;

            if (Time.time < _nextLog) return;
            _nextLog = Time.time + LogInterval;

            // What is under each wheel right now?
            var wheelsRoot = transform.Find("WheelColliders");
            string wheelInfo = "";
            int grounded = 0;
            if (wheelsRoot != null)
            {
                foreach (Transform wt in wheelsRoot)
                {
                    var wc = wt.GetComponent<WheelCollider>();
                    if (wc == null) continue;
                    bool hit = wc.GetGroundHit(out WheelHit h);
                    if (hit) grounded++;
                    wheelInfo += hit
                        ? $"[{wt.name}:{(h.collider != null ? h.collider.name : "?")}] "
                        : $"[{wt.name}:AIR] ";
                }
            }

            Debug.Log(
                $"[DIAG] thr={_vc.InputThrottle:F2} speed={_vc.CurrentSpeed * 3.6f:F0}km/h " +
                $"grounded={grounded}/4 vel={_rb.linearVelocity.magnitude:F1} " +
                $"pos=({transform.position.x:F1},{transform.position.y:F2},{transform.position.z:F1}) " +
                $"boxTrigger={(_box != null ? _box.isTrigger.ToString() : "none")} " +
                $"kinematic={_rb.isKinematic} wheels: {wheelInfo}");
        }
    }
}
