using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Large rolling hazard — stays on the track, respawns if it falls off, occasional nudge to keep rolling.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TrackRollingBall : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _rollNudge = 5f;
        [SerializeField] private float _respawnYBelow = -25f;
        [SerializeField, Min(0f)] private float _crossLaneSpeed = 3.5f;

        private Rigidbody _rb;
        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private Vector3 _crossDir;
        private float _crossSign;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
            _crossDir = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            if (_crossDir.sqrMagnitude < 0.01f) _crossDir = Vector3.right;
            _crossSign = Random.value > 0.5f ? 1f : -1f;
        }

        private void FixedUpdate()
        {
            if (transform.position.y < _respawnYBelow)
                Respawn();

            if (_rb.linearVelocity.magnitude < 1.2f)
                _rb.AddForce(_crossDir * (_crossSign * _rollNudge), ForceMode.Force);

            if (_crossLaneSpeed > 0f)
            {
                Vector3 vel = _rb.linearVelocity;
                Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
                Vector3 desired = _crossDir * (_crossSign * _crossLaneSpeed);
                _rb.AddForce((desired - horiz) * _rb.mass * 0.35f, ForceMode.Force);
            }
        }

        private void Respawn()
        {
            _rb.position = _spawnPos;
            _rb.rotation = _spawnRot;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
    }
}
