using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// One crowd minifig: tints the shirt with a personal color and bounces/sways on a
    /// personal rhythm so a scattered crowd never moves in lockstep. Cheap transform-only
    /// animation — safe for dozens of spectators on mobile.
    /// </summary>
    public class CrowdSpectator : MonoBehaviour
    {
        [SerializeField] private Color _shirtColor = Color.white;
        [SerializeField] private float _phase;
        [SerializeField] private float _energy = 1f; // clappers bounce harder than photographers

        private Vector3 _baseScale;
        private Quaternion _baseRotation;

        public void Configure(Color shirtColor, float phase, float energy)
        {
            _shirtColor = shirtColor;
            _phase = phase;
            _energy = energy;
        }

        private void Start()
        {
            _baseScale = transform.localScale;
            _baseRotation = transform.localRotation;

            // Tint the shirt slot (material named CR_Shirt in the FBX).
            var renderer = GetComponentInChildren<MeshRenderer>();
            if (renderer == null) return;
            var mats = renderer.materials; // instances — per-person color
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.Contains("Shirt"))
                    mats[i].color = _shirtColor;
            }
            renderer.materials = mats;
        }

        private void Update()
        {
            float t = Time.time * (2.6f + _energy) + _phase;
            float bounce = Mathf.Abs(Mathf.Sin(t)) * 0.06f * _energy;
            float sway = Mathf.Sin(t * 0.6f + _phase) * 2.2f * _energy;
            transform.localScale = new Vector3(
                _baseScale.x, _baseScale.y * (1f + bounce), _baseScale.z);
            transform.localRotation = _baseRotation * Quaternion.Euler(0f, 0f, sway);
        }
    }
}
