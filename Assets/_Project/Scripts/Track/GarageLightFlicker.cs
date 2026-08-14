using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Drives one ceiling fixture in the garage circuit.
    ///
    /// The Blender build encodes behaviour in the object NAME
    /// (LIGHT_&lt;AMB|MARK|DEAD&gt;_&lt;level&gt;_&lt;index&gt;) and the theme installer reads it into
    /// <see cref="kind"/>. That split is deliberate: geometry stays dumb and cheap, and
    /// everything that moves lives here where it can be tuned without a re-export.
    ///
    /// Boaz, 2026-08-11: "random for background, fixed for markers". Ambient units are
    /// allowed to be random because they only carry mood. A MARKER light points at a
    /// decision — the ramp entry, the tunnel mouth — so it must be learnable, which means
    /// a fixed period. GAME_DESIGN's no-RNG-in-outcomes rule is about exactly this
    /// difference: chance may decorate, it may never inform.
    ///
    /// Emission is pushed through a MaterialPropertyBlock, so all 71 fixtures still share
    /// one material and one draw call instead of instantiating 71 copies.
    /// </summary>
    [ExecuteAlways]
    public sealed class GarageLightFlicker : MonoBehaviour
    {
        public enum Kind { Ambient, Marker, Dead }

        [SerializeField] private Kind kind = Kind.Ambient;
        [SerializeField] private Color emissive = Color.white;
        [SerializeField] private float intensity = 3.5f;

        /// <summary>Marker period in seconds. Fixed, so a player can learn it.</summary>
        [SerializeField] private float markerPeriod = 1.6f;

        /// <summary>Per-fixture offset so a row of lamps does not blink in unison.</summary>
        [SerializeField] private float seed;

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock _mpb;
        private Renderer _renderer;

        public void Configure(Kind k, Color colour, float seedValue)
        {
            kind = k;
            emissive = colour;
            seed = seedValue;
        }

        private void OnEnable()
        {
            _renderer = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
            Apply(kind == Kind.Dead ? 0f : 1f);
        }

        private void Update()
        {
            if (_renderer == null) return;

            switch (kind)
            {
                case Kind.Dead:
                    return;                        // set once in OnEnable, never touched again

                case Kind.Marker:
                    // A clean, fixed pulse. Mathf.PingPong on a constant period is the whole
                    // point — same rhythm every lap, every session, every player.
                    float t = Mathf.PingPong((Time.time + seed) * (2f / markerPeriod), 1f);
                    Apply(0.35f + 0.65f * t);
                    return;

                default:
                    // Ambient: mostly steady with occasional stutter, the way a tired tube
                    // fitting behaves. Perlin rather than Random.value so it drifts instead
                    // of buzzing, and the seed keeps neighbours out of step.
                    float n = Mathf.PerlinNoise(seed, Time.time * 7f);
                    float stutter = n < 0.28f ? Mathf.PerlinNoise(seed * 3f, Time.time * 40f) : 1f;
                    Apply(Mathf.Clamp01(0.55f + 0.45f * n) * stutter);
                    return;
            }
        }

        private void Apply(float level)
        {
            if (_renderer == null) return;
            _mpb ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionColor, emissive * (intensity * level));
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
