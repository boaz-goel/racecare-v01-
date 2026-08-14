using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// The Loch Ness monster swims a slow, lazy circle in her loch — gentle bob,
    /// occasional deeper dive of the humps. COSMETIC ONLY (animation rule): no
    /// collider, no physics, never affects driving. The installer adds this to
    /// the generated track's "Nessie" child; the circle is centred on wherever
    /// the theme placed her.
    /// </summary>
    public class NessieSwim : MonoBehaviour
    {
        [SerializeField] private float _radius = 16f;
        [SerializeField] private float _speed = 0.1f;      // radians/sec — stately
        [SerializeField] private float _bob = 0.3f;
        [SerializeField] private float _diveDepth = 1.4f;  // periodic deep glide
        [SerializeField] private float _yawOffset = 0f;    // model-forward trim

        private Vector3 _center;
        private float _a;

        private void Start()
        {
            _center = transform.position;
            _a = Random.value * Mathf.PI * 2f;
        }

        private void Update()
        {
            _a += _speed * Time.deltaTime;
            float bob = Mathf.Sin(_a * 2.3f) * _bob;
            // slow sink-and-rise cycle: she glides lower, then the humps resurface
            float dive = (Mathf.Sin(_a * 0.35f) - 1f) * 0.5f * _diveDepth;
            Vector3 pos = _center + new Vector3(
                Mathf.Cos(_a) * _radius, bob + dive, Mathf.Sin(_a) * _radius);
            Vector3 fwd = new Vector3(-Mathf.Sin(_a), 0f, Mathf.Cos(_a));
            transform.SetPositionAndRotation(pos,
                Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, _yawOffset, 0f));
        }
    }
}
