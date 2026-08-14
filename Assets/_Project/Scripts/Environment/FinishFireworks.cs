using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// FIREWORKS over the finish gantry when the race ends — colorful radial bursts
    /// using Kenney flare/spark sprites (procedural fallback). Fire-and-forget:
    /// spawned by RaceAnalytics at race finish, destroys itself when done.
    /// </summary>
    public class FinishFireworks : MonoBehaviour
    {
        public static void Celebrate(Vector3 basePosition)
        {
            var go = new GameObject("FinishFireworks");
            go.transform.position = basePosition;
            go.AddComponent<FinishFireworks>();
            Destroy(go, 8f);
        }

        // ART_DIRECTION §3.2 "Race finish": confetti in burn (Afterburn Amber) + lime (Redline Lime).
        private static readonly Color[] Palette =
        {
            new Color(1.0f, 0.541f, 0.0f),  // Afterburn Amber
            new Color(0.776f, 1.0f, 0.239f) // Redline Lime
        };

        private void Start()
        {
            var spark = Resources.Load<Texture2D>("FX/spark_06");
            var flare = Resources.Load<Texture2D>("FX/flare_01");
            for (int i = 0; i < 6; i++)
            {
                Vector3 offset = new Vector3(Random.Range(-14f, 14f), Random.Range(14f, 24f),
                    Random.Range(-6f, 6f));
                CreateBurst(transform.position + offset, Palette[i % Palette.Length],
                    spark != null ? spark : flare, i * 0.55f);
            }
        }

        private void CreateBurst(Vector3 pos, Color color, Texture2D tex, float delay)
        {
            var go = new GameObject("Burst");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
            main.gravityModifier = 0.55f;
            main.maxParticles = 130;
            main.startDelay = delay;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 110) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.4f),
                        new GradientColorKey(color * 0.6f, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f),
                        new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sizeOl = ps.sizeOverLifetime;
            sizeOl.enabled = true;
            sizeOl.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f)));

            // Sprites/Default reads particle vertex color/alpha (URP/Unlit does NOT)
            var mat = new Material(Shader.Find("Sprites/Default"));
            if (tex != null) mat.mainTexture = tex;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

            ps.Play();
        }
    }
}
