using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// Cartoon banner plane cruising a wide lazy circle over the circuit, gently banked,
    /// propeller side up. Pure ambience — like the helicopter, it never touches the camera.
    /// </summary>
    public class SkyPlaneFlyer : MonoBehaviour
    {
        [SerializeField] private float _radius = 300f;
        [SerializeField] private float _height = 68f;
        [SerializeField] private float _degPerSec = 4.5f;

        private float _angle;

        private void Start()
        {
            _angle = Random.Range(0f, 360f);
        }

        private void Update()
        {
            _angle += _degPerSec * Time.deltaTime;
            float rad = _angle * Mathf.Deg2Rad;
            transform.localPosition = new Vector3(
                Mathf.Cos(rad) * _radius,
                _height + Mathf.Sin(Time.time * 0.4f) * 2.5f,
                Mathf.Sin(rad) * _radius);
            Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up) *
                Quaternion.Euler(0f, 0f, 14f); // banked into the circle
        }
    }
}
