using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// Desert wind: huge soft sand puffs drifting sideways near the ground across the
    /// whole valley — the heavy, dust-laden air. One area emitter, very low alpha.
    /// </summary>
    public class SandWind : MonoBehaviour
    {
        private void Start()
        {
            var ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(9f, 22f);
            main.startColor = new Color(0.82f, 0.66f, 0.44f, 0.06f); // barely-there dust
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.rateOverTime = 9f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(420f, 3f, 420f);
            shape.position = new Vector3(0f, 2.5f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(6f, 11f);   // steady side wind
            vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            vel.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f),
                        new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var tex = MakeSoft(96);
            // Sprites/Default reads particle vertex color/alpha (URP/Unlit does NOT)
            var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

            ps.Play();
        }

        private static Texture2D MakeSoft(int s)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[s * s];
            Vector2 c = new Vector2(s / 2f, s / 2f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / (s / 2f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels32(px); t.Apply();
            return t;
        }
    }
}
