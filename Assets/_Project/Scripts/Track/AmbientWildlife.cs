using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// AMBIENT WILDLIFE (cosmetic only — no colliders, no physics, zero effect on
    /// driving, per the animation/cosmetic rule). Procedural bird flocks circle
    /// above the generated world: each bird is one flattened stretched box that
    /// banks into its turn and bobs, which at distance reads perfectly as a
    /// soaring bird. Deterministic per seed. Secondary animation: constant orbit
    /// + bob + bank; nothing is ever static.
    /// </summary>
    public class AmbientWildlife : MonoBehaviour
    {
        [SerializeField] private int _flocks = 3;
        [SerializeField] private int _birdsPerFlock = 5;
        [SerializeField] private float _spreadRadius = 320f;  // flock anchors around this object
        [SerializeField] private float _minHeight = 28f;
        [SerializeField] private float _maxHeight = 70f;
        [SerializeField] private int _seed = 7;

        private static float Rand(System.Random rng, float min, float max) =>
            (float)(min + rng.NextDouble() * (max - min));

        private Transform[] _birds;
        private Vector3[] _anchors;
        private float[] _orbitR, _speed, _phase, _bobPhase;

        private void Start()
        {
            var rng = new System.Random(_seed);
            int total = _flocks * _birdsPerFlock;
            _birds = new Transform[total];
            _anchors = new Vector3[total];
            _orbitR = new float[total];
            _speed = new float[total];
            _phase = new float[total];
            _bobPhase = new float[total];

            // near-black palette neutral (APEX #0B0812) — silhouettes, never meaning-hues
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.043f, 0.031f, 0.071f)
            };

            for (int f = 0; f < _flocks; f++)
            {
                float ax = Rand(rng, -_spreadRadius, _spreadRadius);
                float az = Rand(rng, -_spreadRadius, _spreadRadius);
                float ay = Rand(rng, _minHeight, _maxHeight);
                var anchor = transform.position + new Vector3(ax, ay, az);
                for (int b = 0; b < _birdsPerFlock; b++)
                {
                    int i = f * _birdsPerFlock + b;
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = $"Bird_{f}_{b}";
                    Destroy(go.GetComponent<Collider>()); // cosmetic: nothing to hit
                    go.transform.SetParent(transform, worldPositionStays: false);
                    go.transform.localScale = new Vector3(1.7f, 0.08f, 0.5f); // wingspan silhouette
                    go.GetComponent<MeshRenderer>().sharedMaterial = mat;

                    _birds[i] = go.transform;
                    _anchors[i] = anchor + new Vector3(Rand(rng, -8f, 8f), Rand(rng, -4f, 4f), Rand(rng, -8f, 8f));
                    _orbitR[i] = Rand(rng, 18f, 45f);
                    _speed[i] = Rand(rng, 0.25f, 0.5f) * (rng.Next(2) == 0 ? 1f : -1f);
                    _phase[i] = Rand(rng, 0f, Mathf.PI * 2f);
                    _bobPhase[i] = Rand(rng, 0f, Mathf.PI * 2f);
                }
            }
        }

        private void Update()
        {
            if (_birds == null) return;
            float t = Time.time;
            for (int i = 0; i < _birds.Length; i++)
            {
                var tr = _birds[i];
                if (tr == null) continue;
                float a = _phase[i] + t * _speed[i];
                float bob = Mathf.Sin(t * 1.7f + _bobPhase[i]) * 1.6f;
                var pos = _anchors[i] + new Vector3(
                    Mathf.Cos(a) * _orbitR[i], bob, Mathf.Sin(a) * _orbitR[i]);
                // face along the orbit tangent, bank into the turn
                var tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(_speed[i]);
                tr.SetPositionAndRotation(pos,
                    Quaternion.LookRotation(tangent) *
                    Quaternion.Euler(0f, 0f, 18f * Mathf.Sign(_speed[i]) + Mathf.Sin(t * 3.1f + _bobPhase[i]) * 8f));
            }
        }
    }
}
