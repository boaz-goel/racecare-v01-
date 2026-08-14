using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// Flag animated by a BAKED Blender cloth simulation: the builder assigns a loop of
    /// frame meshes (RQ_FlagFrames.fbx) and this component flips through them at runtime.
    /// Real wind-in-cloth motion, near-zero CPU cost, unlit flat color.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WavingFlag : MonoBehaviour
    {
        [SerializeField] private Mesh[] _frames;
        [SerializeField] private float _framesPerSecond = 16f;
        [SerializeField] private float _phase;

        private MeshFilter _filter;
        private int _current = -1;

        public void Configure(Mesh[] frames, float phase)
        {
            _frames = frames;
            _phase = phase;
            _filter = GetComponent<MeshFilter>();
            if (_frames != null && _frames.Length > 0)
                _filter.sharedMesh = _frames[0]; // rest pose visible in the editor
        }

        private void Awake()
        {
            _filter = GetComponent<MeshFilter>();
        }

        private void Update()
        {
            if (_frames == null || _frames.Length < 2 || _filter == null) return;
            // Ping-pong playback: 0..N..0 — the bake isn't a perfect loop, so wrapping
            // straight from the last frame to the first caused a visible snap.
            int cycle = _frames.Length * 2 - 2;
            // Positive modulo: a negative phase made this index negative on the first frames.
            int index = ((Mathf.FloorToInt(Time.time * _framesPerSecond + _phase) % cycle) + cycle) % cycle;
            if (index >= _frames.Length) index = cycle - index;
            if (index == _current) return;
            _current = index;
            _filter.sharedMesh = _frames[index];
        }
    }
}
