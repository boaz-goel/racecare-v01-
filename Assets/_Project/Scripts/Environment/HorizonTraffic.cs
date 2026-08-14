using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// Tiny colored cars endlessly cruising a distant ring road — background motion that
    /// makes the world feel inhabited. Cars are generated procedurally (two boxes each)
    /// and just orbit; parallax does the rest.
    /// </summary>
    public class HorizonTraffic : MonoBehaviour
    {
        private const int CarCount = 9;
        private const float RingRadius = 330f;

        private readonly float[] _angles = new float[CarCount];
        private readonly float[] _speeds = new float[CarCount];
        private readonly Transform[] _cars = new Transform[CarCount];

        private void Start()
        {
            var colors = new[]
            {
                new Color(0.9f, 0.3f, 0.2f), new Color(0.95f, 0.8f, 0.2f), new Color(0.3f, 0.55f, 0.9f),
                new Color(0.9f, 0.9f, 0.92f), new Color(0.35f, 0.75f, 0.4f), new Color(0.8f, 0.4f, 0.7f)
            };
            var rng = new System.Random(17);
            for (int i = 0; i < CarCount; i++)
            {
                var car = new GameObject($"MiniCar_{i}").transform;
                car.SetParent(transform, false);

                var bodyGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(bodyGo.GetComponent<Collider>());
                bodyGo.transform.SetParent(car, false);
                bodyGo.transform.localScale = new Vector3(2.2f, 1.1f, 4.6f);
                bodyGo.transform.localPosition = Vector3.up * 0.6f;
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = colors[i % colors.Length]
                };
                bodyGo.GetComponent<MeshRenderer>().sharedMaterial = mat;

                var cab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(cab.GetComponent<Collider>());
                cab.transform.SetParent(car, false);
                cab.transform.localScale = new Vector3(1.9f, 0.9f, 2.2f);
                cab.transform.localPosition = new Vector3(0f, 1.5f, -0.3f);
                cab.GetComponent<MeshRenderer>().sharedMaterial = mat;

                _angles[i] = (float)(rng.NextDouble() * Mathf.PI * 2f);
                _speeds[i] = (0.014f + (float)rng.NextDouble() * 0.012f) * (i % 2 == 0 ? 1f : -1f);
                _cars[i] = car;
            }
        }

        private void Update()
        {
            for (int i = 0; i < CarCount; i++)
            {
                if (_cars[i] == null) continue;
                _angles[i] += _speeds[i] * Time.deltaTime * 60f * 0.02f;
                float a = _angles[i];
                _cars[i].localPosition = new Vector3(Mathf.Cos(a) * RingRadius, 0f, Mathf.Sin(a) * RingRadius);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(_speeds[i]);
                _cars[i].localRotation = Quaternion.LookRotation(tangent, Vector3.up);
            }
        }
    }
}
