using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// A single ordered checkpoint gate. Phase 1 client-side validation only; in multiplayer
    /// the authoritative server validates checkpoint order/progression (see netcode-fusion2 rule).
    /// Requires a trigger Collider.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Order of this checkpoint along the lap, starting at 0.")]
        [SerializeField] private int _index;

        [Tooltip("True if this gate is also the start/finish line.")]
        [SerializeField] private bool _isFinishLine;

        public int Index => _index;
        public bool IsFinishLine => _isFinishLine;

        public System.Action<Checkpoint, Collider> Passed;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            Passed?.Invoke(this, other);
        }
    }
}
