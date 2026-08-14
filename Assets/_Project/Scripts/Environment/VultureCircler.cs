using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>Vulture soaring in slow circles high over the desert — pure transform
    /// motion, zero physics. Radius/speed/phase set by the builder for variety.</summary>
    public class VultureCircler : MonoBehaviour
    {
        [SerializeField] private float _radius = 28f;
        [SerializeField] private float _degPerSec = 9f;
        [SerializeField] private float _phase;

        private Vector3 _center;

        public void Configure(float radius, float degPerSec, float phase)
        {
            _radius = radius; _degPerSec = degPerSec; _phase = phase;
        }

        private void Start() => _center = transform.position;

        private void Update()
        {
            float a = (_phase + Time.time * _degPerSec) * Mathf.Deg2Rad;
            Vector3 pos = _center + new Vector3(Mathf.Cos(a) * _radius,
                Mathf.Sin(Time.time * 0.4f + _phase) * 2.5f, Mathf.Sin(a) * _radius);
            // face along the flight direction, banked slightly into the turn
            Vector3 fwd = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            transform.SetPositionAndRotation(pos,
                Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, -12f));
        }
    }
}
