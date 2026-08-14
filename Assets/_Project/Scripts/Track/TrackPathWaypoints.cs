using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>Baked centerline samples for AI follow — set by track builders in the editor.</summary>
    public class TrackPathWaypoints : MonoBehaviour
    {
        [SerializeField] private Vector3[] _centers;
        [SerializeField] private Vector3[] _tangents;
        [SerializeField] private float[] _distances;

        public int Count => _centers != null ? _centers.Length : 0;
        public float LapLength => Count > 0 ? _distances[Count - 1] : 0f;

        // WORLD-space accessors. Samples are baked in track-root LOCAL space, but every
        // consumer (bot drivers, grid builder, minimap, position tracker) compares against
        // world positions — on tracks whose root has an offset (GP circuit) returning the
        // raw locals put the whole bot grid on the grass beside the road.
        public Vector3 GetCenter(int index) =>
            transform.TransformPoint(_centers[Mathf.Clamp(index, 0, Count - 1)]);
        public Vector3 GetTangent(int index) =>
            transform.TransformDirection(_tangents[Mathf.Clamp(index, 0, Count - 1)]);
        public float GetDistance(int index) => _distances[Mathf.Clamp(index, 0, Count - 1)];

        /// <summary>Bake directly from local-space centreline points (generated tracks:
        /// the AI pipeline exports its exact centreline as a sidecar). Tangents and
        /// distances are derived; the loop is treated as closed.</summary>
        public void SetFromCenters(Vector3[] centers)
        {
            int n = centers.Length;
            _centers = centers;
            _tangents = new Vector3[n];
            _distances = new float[n];
            float d = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 next = centers[(i + 1) % n];
                Vector3 prev = centers[(i - 1 + n) % n];
                Vector3 t = next - prev;
                _tangents[i] = t.sqrMagnitude > 0.0001f ? t.normalized : Vector3.forward;
                if (i > 0) d += Vector3.Distance(centers[i - 1], centers[i]);
                _distances[i] = d;
            }
        }

        public void SetFromSamples(SkillCircuitSpline.Sample[] samples, int stride)
        {
            stride = Mathf.Max(1, stride);
            int n = Mathf.Max(1, (samples.Length - 1) / stride + 1);
            _centers = new Vector3[n];
            _tangents = new Vector3[n];
            _distances = new float[n];

            int w = 0;
            for (int i = 0; i < samples.Length && w < n; i += stride)
            {
                _centers[w] = samples[i].Center;
                _tangents[w] = samples[i].Tangent;
                _distances[w] = samples[i].Distance;
                w++;
            }

            if (w > 0 && w < n)
            {
                int last = samples.Length - 1;
                _centers[w - 1] = samples[last].Center;
                _tangents[w - 1] = samples[last].Tangent;
                _distances[w - 1] = samples[last].Distance;
            }
        }
    }
}
