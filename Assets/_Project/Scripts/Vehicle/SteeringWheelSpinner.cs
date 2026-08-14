using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Spins the kart's visible steering wheel with the player's actual steering input —
    /// on an open kart this is the most readable "the driver is driving" animation there is.
    /// </summary>
    public class SteeringWheelSpinner : MonoBehaviour
    {
        private const float TurnsPerFullLock = 1.6f;

        private VehicleController _vc;
        private Quaternion _baseRotation;

        private void Start()
        {
            _vc = GetComponentInParent<VehicleController>();
            _baseRotation = transform.localRotation;
        }

        private void Update()
        {
            if (_vc == null) return;
            transform.localRotation = _baseRotation *
                Quaternion.AngleAxis(-_vc.VisualSteerAngle * TurnsPerFullLock, Vector3.up);
        }
    }
}
