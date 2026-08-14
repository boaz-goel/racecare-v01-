using UnityEngine;
using UnityEngine.Serialization;
using RacingProject.UI;
using RacingProject.Vehicle;

namespace RacingProject.Track
{
    /// <summary>
    /// Entering a track section shows skill encouragement copy (design-feel.md — incremental mastery).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SkillSectionZone : MonoBehaviour
    {
        [FormerlySerializedAs("_messageHe")]
        [SerializeField] private string _message = "";
        [FormerlySerializedAs("_isBoostWindow")]
        [SerializeField] private bool _isEnergyWindow;
        [SerializeField] private bool _isDriftZone;
        [SerializeField, Min(1f)] private float _cooldownSeconds = 10f;

        private float _lastTriggerTime = -999f;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.GetComponentInParent<VehicleController>()) return;
            if (Time.time - _lastTriggerTime < _cooldownSeconds) return;
            _lastTriggerTime = Time.time;

            var vehicle = other.GetComponentInParent<VehicleController>();
            string message = PickMessage(vehicle);
            DriveEncouragementHud.Notify(message, _isEnergyWindow ? EncouragementKind.Energy : EncouragementKind.Section);
        }

        private string PickMessage(VehicleController vehicle)
        {
            if (_isEnergyWindow && vehicle != null && vehicle.Energy != null)
            {
                if (vehicle.Energy.HasCharge)
                    return "Energy FULL — hit it!";
                if (vehicle.Energy.Energy01 >= 0.6f)
                    return "Energy almost there — stay clean";
                if (vehicle.IsDrifting)
                    return "Nice! Drifting charges Energy fast";
                return string.IsNullOrEmpty(_message) ? "Clean driving charges your Energy" : _message;
            }

            if (_isDriftZone && vehicle != null && vehicle.IsDrifting)
                return "Hold it — keep the drift alive";

            return _message;
        }
    }
}
