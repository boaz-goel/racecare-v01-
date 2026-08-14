using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Slow, heavy, flowing motion for a chain of joints — coral or kelp in deep water.
    ///
    /// Boaz, 2026-08-11: "animate them moving back and forth like coral in water, slow
    /// and heavy but flowing, with a light finger movement."
    ///
    /// The single thing that separates flowing from rigid is PHASE LAG DOWN THE CHAIN.
    /// If every joint swings together the whole limb moves like a windscreen wiper. If
    /// each joint lags the one before it, the bend travels outward as a wave and the limb
    /// reads as something heavy being pushed by a current. Amplitude also grows toward
    /// the tip, because a base buried in sand cannot move much and a fingertip can.
    ///
    /// Two sine terms at unrelated frequencies, so the motion never visibly repeats.
    /// </summary>
    [ExecuteAlways]
    public sealed class CoralSway : MonoBehaviour
    {
        [Tooltip("Joints in order from the planted base out to the tip.")]
        public Transform[] chain;

        [Tooltip("Degrees at the tip. The base gets a fraction of this.")]
        public float amplitude = 7f;

        [Tooltip("Seconds per full sway. Big and slow reads as heavy.")]
        public float period = 11f;

        [Tooltip("Seconds of lag between one joint and the next — the wave travel time.")]
        public float lagPerJoint = 0.55f;

        [Tooltip("Per-instance offset so a field of these never moves in unison.")]
        public float phase;

        [Tooltip("Axis the sway bends around, in each joint's local space.")]
        public Vector3 axis = Vector3.right;

        private Quaternion[] _rest;

        private void OnEnable() => CacheRest();

        private void CacheRest()
        {
            if (chain == null) return;
            _rest = new Quaternion[chain.Length];
            for (int i = 0; i < chain.Length; i++)
                if (chain[i] != null) _rest[i] = chain[i].localRotation;
        }

        private void LateUpdate()
        {
            if (chain == null || _rest == null || _rest.Length != chain.Length) { CacheRest(); return; }

            float t = Time.time;
#if UNITY_EDITOR
            // so the sway can be judged without entering Play mode
            if (!Application.isPlaying) t = (float)UnityEditor.EditorApplication.timeSinceStartup;
#endif
            float w = Mathf.PI * 2f / Mathf.Max(0.01f, period);

            for (int i = 0; i < chain.Length; i++)
            {
                if (chain[i] == null) continue;

                // grows toward the tip: the buried base barely moves, the tip travels
                float reach = (i + 1) / (float)chain.Length;
                float lagged = t - i * lagPerJoint + phase;

                float a = Mathf.Sin(lagged * w) * 0.75f
                        + Mathf.Sin(lagged * w * 1.618f + 1.1f) * 0.25f;   // never repeats visibly

                chain[i].localRotation = _rest[i] *
                    Quaternion.AngleAxis(a * amplitude * reach * reach, axis);
            }
        }
    }
}
