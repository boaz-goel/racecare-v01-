using UnityEngine;

namespace RacingProject.VFX.Elemental
{
    /// <summary>
    /// The elements. Extending the system = adding a value here + a recipe in
    /// <see cref="ElementalPresets"/>. Nothing else needs to change.
    /// </summary>
    public enum ElementType
    {
        None = 0,
        Fire,
        Water,
        Earth,
        Wind,
        Electricity,
        Nature,
        Lava,
    }

    /// <summary>Which generated texture a layer draws with.</summary>
    public enum LayerTexture { Puff, NoisePuff, Streak, Ring, Leaf, FlameBook, Ribbon }

    /// <summary>
    /// Where a layer sits on the ground plane. Most layers emit from the source point;
    /// ground layers spread flat, which is what sells contact with a surface.
    /// </summary>
    public enum LayerShape { Sphere, Cone, Disc, Ring }

    /// <summary>
    /// ONE layer of an element. An element is several of these stacked — that stacking is
    /// the whole difference between "orange particles" and something that reads as fire.
    ///
    /// A single emitter can only ever express one behaviour, but a real element is several
    /// behaviours at once at different timescales: a fast bright core, a slower body, smoke
    /// that outlives both, and sparks that ignore all of them.
    /// </summary>
    [System.Serializable]
    public struct LayerConfig
    {
        public string      name;
        public LayerTexture texture;
        public LayerShape  shape;
        public bool        additive;

        // ── colour over life: three stops, so heat can actually ramp ──────────────
        public Color c0, c1, c2;      // birth / mid / death
        public float a0, a1, a2;      // alpha at each stop
        public float glow;            // HDR multiplier — >1 to reach the bloom threshold

        // ── size & time ──────────────────────────────────────────────────────────
        public float startSize, sizeVar;
        public float sizeCurveMid, sizeCurveEnd;   // ×startSize at 50% and 100% of life
        public float lifetime, lifetimeVar;
        public float startDelay;      // stagger: smoke should trail the flame, not race it

        // ── emission ─────────────────────────────────────────────────────────────
        public float rate;
        public int   burst;           // one-shot count at t=0
        public float radius;          // emitter size
        public float coneAngle;       // for Cone
        public float yOffset;

        // ── motion ───────────────────────────────────────────────────────────────
        public float speed, speedVar;
        public float gravity;
        public float drag;            // air resistance — how quickly it gives up
        public float turbulence, turbFrequency, turbScroll;
        public float orbital;         // swirl around Y — wind and vortices
        public float radialOut;       // push away from centre — blasts and rings
        public float rotSpeed, rotVar;// tumble, degrees/sec

        // ── render ───────────────────────────────────────────────────────────────
        public float stretch;         // 0 = billboard, >0 = stretched along velocity
        public bool  flipbook;        // animate the FlameBook sheet over life
        public float flipbookCycles;  // sheet plays this many times per particle life
        public bool  trail;           // ribbon behind the particle (embers, droplets)
        public float trailWidth, trailTime;
        public bool  alignToDirection;
    }

    /// <summary>
    /// A complete element: its layers, its light, and whether it draws procedural bolts.
    /// </summary>
    [System.Serializable]
    public struct ElementalRecipe
    {
        public ElementType  type;
        public LayerConfig[] layers;

        // ── the light ────────────────────────────────────────────────────────────
        // Fire and electricity are light sources. A fire that does not illuminate its
        // surroundings reads as a sticker, however good the particles are.
        public Color lightColor;
        public float lightRange;
        public float lightIntensity;
        public float lightFlicker;    // 0 = steady, 1 = violent. Fire wavers, electricity stutters.
        public float lightFlickerHz;

        // ── procedural geometry ──────────────────────────────────────────────────
        // Particles cannot draw a lightning bolt: a bolt is a connected path, not a cloud.
        public bool  bolts;
        public Color boltColor;
        public float boltGlow;
        public int   boltCount;
        public float boltLength;
        public float boltJitter;
        public float boltHz;          // regenerations per second
    }
}
