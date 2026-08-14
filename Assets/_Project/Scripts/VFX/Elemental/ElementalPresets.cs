using UnityEngine;

namespace RacingProject.VFX.Elemental
{
    /// <summary>
    /// THE ELEMENT LIBRARY. One recipe per element; add an element by adding a case here and
    /// a value to <see cref="ElementType"/>.
    ///
    /// Every colour is drawn from the locked APEX palette family (ART_DIRECTION §1.1) so the
    /// elements read as part of this game rather than a bought asset pack.
    ///
    /// The design rule behind every recipe: an element is a *stack of behaviours at different
    /// timescales*, not a colour. Fire is a fast white core + a slower flame body + smoke that
    /// outlives both + embers that ignore the airflow + a light that wavers. Remove any one
    /// and it stops reading as fire. That is why these are multi-layer.
    /// </summary>
    public static class ElementalPresets
    {
        // APEX palette
        static readonly Color Amber   = new Color(1.000f, 0.541f, 0.000f);
        static readonly Color Magenta = new Color(1.000f, 0.122f, 0.420f);
        static readonly Color Violet  = new Color(0.541f, 0.361f, 1.000f);
        static readonly Color Lime    = new Color(0.776f, 1.000f, 0.239f);
        static readonly Color Xenon   = new Color(0.961f, 0.941f, 1.000f);
        static readonly Color Cyan    = new Color(0.400f, 0.850f, 1.000f);
        static readonly Color Soil    = new Color(0.520f, 0.380f, 0.240f);
        static readonly Color Dust    = new Color(0.680f, 0.560f, 0.420f);

        public static ElementalRecipe For(ElementType t) => t switch
        {
            ElementType.Fire        => Fire(),
            ElementType.Water       => Water(),
            ElementType.Earth       => Earth(),
            ElementType.Wind        => Wind(),
            ElementType.Electricity => Electricity(),
            ElementType.Nature      => Nature(),
            ElementType.Lava        => Lava(),
            _                       => default,
        };

        // ── SMOKE ────────────────────────────────────────────────────────────────
        // Deliberately NOT an ElementType value. Adding one means the enum in the compiled
        // assembly and the enum in source disagree until Unity recompiles, so the change
        // cannot be verified before handing it over — and this session has already shipped
        // enough unverified changes. Exposed as a recipe instead and applied directly via
        // ElementalEffect.Apply, which needs no enum at all.
        public static ElementalRecipe SmokeRecipe() => Smoke();
        // Grey tyre smoke off the rear wheels (Boaz 2026-08-07: "drop the smoke entirely
        // for now, keep wheel particles tied to fast driving, add grey wheel smoke from
        // the elements we built").
        //
        // Two layers only, and both are QUIET. The effect this replaces was a blocky white
        // column that sat in the middle of the frame and hid the car — a wheel effect has
        // to stay low, stay behind, and never compete with the road for attention. So:
        // small start size, low rate, alpha under 0.3, and it dies in a second.
        //
        // Not additive. Additive grey on a dark road turns into a bright smear, which is
        // exactly how the old smoke ended up reading as a white block.
        private static ElementalRecipe Smoke() => new ElementalRecipe
        {
            type = ElementType.None,
            layers = new[]
            {
                new LayerConfig
                {
                    name = "puffs", texture = LayerTexture.NoisePuff, shape = LayerShape.Disc,
                    additive = false, glow = 1f,
                    c0 = new Color(0.62f, 0.62f, 0.66f),
                    c1 = new Color(0.48f, 0.48f, 0.53f),
                    c2 = new Color(0.34f, 0.34f, 0.39f),
                    a0 = 0.28f, a1 = 0.18f, a2 = 0f,
                    startSize = 0.42f, sizeVar = 0.18f, sizeCurveMid = 1.9f, sizeCurveEnd = 2.8f,
                    lifetime = 0.95f, lifetimeVar = 0.3f,
                    rate = 26f, radius = 0.18f, yOffset = 0.05f,
                    speed = 0.5f, speedVar = 0.25f, gravity = -0.05f, drag = 0.9f,
                    turbulence = 0.32f, turbFrequency = 0.3f, turbScroll = 0.5f,
                },
                new LayerConfig
                {
                    // A few darker, slower cores give the cloud a bottom. Without them grey
                    // smoke reads as flat fog.
                    name = "cores", texture = LayerTexture.Puff, shape = LayerShape.Disc,
                    additive = false, glow = 1f,
                    c0 = new Color(0.40f, 0.40f, 0.45f),
                    c1 = new Color(0.30f, 0.30f, 0.35f),
                    c2 = new Color(0.22f, 0.22f, 0.27f),
                    a0 = 0.22f, a1 = 0.14f, a2 = 0f,
                    startSize = 0.30f, sizeVar = 0.12f, sizeCurveMid = 1.5f, sizeCurveEnd = 2.0f,
                    lifetime = 0.7f, lifetimeVar = 0.2f,
                    rate = 12f, radius = 0.12f, yOffset = 0.02f,
                    speed = 0.3f, gravity = -0.02f, drag = 1.1f,
                    turbulence = 0.2f, turbFrequency = 0.25f,
                },
            },
        };

        // ── FIRE ─────────────────────────────────────────────────────────────────
        // Rises, sheds heat, leaves smoke. The core is small and white; the eye reads
        // temperature from the colour ramp, so the ramp does more work than the shape.
        private static ElementalRecipe Fire() => new ElementalRecipe
        {
            type = ElementType.Fire,
            layers = new[]
            {
                new LayerConfig
                {
                    name = "core", texture = LayerTexture.FlameBook, shape = LayerShape.Cone,
                    additive = true, glow = 4.0f,
                    c0 = Xenon, c1 = Amber, c2 = Magenta,
                    a0 = 0.95f, a1 = 0.75f, a2 = 0f,
                    startSize = 1.05f, sizeVar = 0.22f, sizeCurveMid = 0.9f, sizeCurveEnd = 0.35f,
                    lifetime = 0.65f, lifetimeVar = 0.18f,
                    rate = 46f, radius = 0.17f, coneAngle = 9f,
                    speed = 2.6f, speedVar = 0.7f, gravity = -0.55f, drag = 0.25f,
                    turbulence = 0.55f, turbFrequency = 0.9f, turbScroll = 1.1f,
                    flipbook = true, flipbookCycles = 1f,
                },
                new LayerConfig
                {
                    name = "body", texture = LayerTexture.FlameBook, shape = LayerShape.Cone,
                    additive = true, glow = 1.9f,
                    c0 = Amber, c1 = Magenta, c2 = new Color(0.35f, 0.05f, 0.10f),
                    a0 = 0.70f, a1 = 0.45f, a2 = 0f,
                    startSize = 1.85f, sizeVar = 0.38f, sizeCurveMid = 1.05f, sizeCurveEnd = 0.5f,
                    lifetime = 1.05f, lifetimeVar = 0.28f, startDelay = 0.05f,
                    rate = 28f, radius = 0.28f, coneAngle = 15f,
                    speed = 1.7f, speedVar = 0.5f, gravity = -0.35f, drag = 0.5f,
                    turbulence = 0.75f, turbFrequency = 0.55f, turbScroll = 0.8f,
                    flipbook = true, flipbookCycles = 1f,
                },
                new LayerConfig
                {
                    // Smoke is what makes fire look hot rather than decorative — but only if
                    // it arrives late. Emitted with the flame it reads as dirty fog.
                    name = "smoke", texture = LayerTexture.NoisePuff, shape = LayerShape.Cone,
                    additive = false, glow = 1f,
                    c0 = new Color(0.16f, 0.14f, 0.17f), c1 = new Color(0.11f, 0.10f, 0.13f),
                    c2 = new Color(0.07f, 0.07f, 0.09f),
                    a0 = 0f, a1 = 0.34f, a2 = 0f,
                    startSize = 1.1f, sizeVar = 0.3f, sizeCurveMid = 1.8f, sizeCurveEnd = 2.8f,
                    lifetime = 2.4f, lifetimeVar = 0.6f, startDelay = 0.30f,
                    rate = 11f, radius = 0.30f, coneAngle = 19f,
                    speed = 1.15f, speedVar = 0.35f, gravity = -0.16f, drag = 0.9f,
                    turbulence = 0.42f, turbFrequency = 0.35f, turbScroll = 0.5f,
                    rotSpeed = 26f, rotVar = 34f,
                },
                new LayerConfig
                {
                    // Embers obey their own physics — that independence is what makes the
                    // whole thing feel like a real process instead of one animation.
                    name = "embers", texture = LayerTexture.Streak, shape = LayerShape.Cone,
                    additive = true, glow = 5.0f,
                    c0 = Xenon, c1 = Amber, c2 = Magenta,
                    a0 = 1f, a1 = 0.85f, a2 = 0f,
                    startSize = 0.13f, sizeVar = 0.06f, sizeCurveMid = 0.8f, sizeCurveEnd = 0.15f,
                    lifetime = 1.5f, lifetimeVar = 0.6f,
                    rate = 16f, radius = 0.20f, coneAngle = 26f,
                    speed = 3.5f, speedVar = 1.6f, gravity = -0.75f, drag = 0.35f,
                    turbulence = 1.5f, turbFrequency = 1.5f, turbScroll = 1.4f,
                    stretch = 2.4f, trail = true, trailWidth = 0.05f, trailTime = 0.22f,
                },
                new LayerConfig
                {
                    name = "ground", texture = LayerTexture.Puff, shape = LayerShape.Disc,
                    additive = true, glow = 2.2f,
                    c0 = Amber, c1 = Magenta, c2 = Magenta,
                    a0 = 0.5f, a1 = 0.3f, a2 = 0f,
                    startSize = 1.5f, sizeVar = 0.3f, sizeCurveMid = 1.15f, sizeCurveEnd = 0.8f,
                    lifetime = 0.7f, lifetimeVar = 0.2f,
                    rate = 9f, radius = 0.22f, yOffset = 0.03f,
                    speed = 0.05f, gravity = 0f, drag = 1.5f,
                },
            },
            lightColor = new Color(1f, 0.60f, 0.22f),
            lightRange = 7.5f, lightIntensity = 4.2f,
            lightFlicker = 0.42f, lightFlickerHz = 6.5f,
        };

        // ── WATER ────────────────────────────────────────────────────────────────
        // Falls, scatters, mists. Droplets are the readable part; the mist gives it mass.
        private static ElementalRecipe Water() => new ElementalRecipe
        {
            type = ElementType.Water,
            layers = new[]
            {
                new LayerConfig
                {
                    name = "droplets", texture = LayerTexture.Streak, shape = LayerShape.Cone,
                    additive = false, glow = 1.6f,
                    c0 = Xenon, c1 = Cyan, c2 = Violet,
                    a0 = 0.95f, a1 = 0.8f, a2 = 0f,
                    startSize = 0.20f, sizeVar = 0.08f, sizeCurveMid = 0.95f, sizeCurveEnd = 0.7f,
                    lifetime = 1.25f, lifetimeVar = 0.35f,
                    rate = 60f, radius = 0.13f, coneAngle = 24f,
                    speed = 4.6f, speedVar = 1.5f, gravity = 1.55f, drag = 0.1f,
                    turbulence = 0.12f, turbFrequency = 0.6f,
                    stretch = 2.2f, trail = true, trailWidth = 0.035f, trailTime = 0.12f,
                },
                new LayerConfig
                {
                    name = "spray", texture = LayerTexture.Puff, shape = LayerShape.Cone,
                    additive = false, glow = 1f,
                    c0 = Xenon, c1 = Cyan, c2 = Cyan,
                    a0 = 0.30f, a1 = 0.18f, a2 = 0f,
                    startSize = 0.42f, sizeVar = 0.14f, sizeCurveMid = 1.5f, sizeCurveEnd = 2.1f,
                    lifetime = 1.5f, lifetimeVar = 0.4f,
                    rate = 26f, radius = 0.2f, coneAngle = 32f,
                    speed = 1.9f, speedVar = 0.6f, gravity = 0.35f, drag = 1.4f,
                    turbulence = 0.3f, turbFrequency = 0.4f, turbScroll = 0.3f,
                },
                new LayerConfig
                {
                    // The splash ring is what tells you the water hit something. Without a
                    // ground event, falling droplets just leave the frame.
                    name = "splash", texture = LayerTexture.Ring, shape = LayerShape.Ring,
                    additive = true, glow = 2.0f,
                    c0 = Xenon, c1 = Cyan, c2 = Violet,
                    a0 = 0.8f, a1 = 0.4f, a2 = 0f,
                    startSize = 0.5f, sizeVar = 0.15f, sizeCurveMid = 2.2f, sizeCurveEnd = 3.4f,
                    lifetime = 0.75f, lifetimeVar = 0.2f,
                    rate = 13f, radius = 0.28f, yOffset = 0.04f,
                    speed = 0.1f, gravity = 0f, drag = 2f,
                },
                new LayerConfig
                {
                    name = "mist", texture = LayerTexture.Puff, shape = LayerShape.Disc,
                    additive = false, glow = 1f,
                    c0 = Cyan, c1 = Violet, c2 = Violet,
                    a0 = 0.12f, a1 = 0.08f, a2 = 0f,
                    startSize = 1.0f, sizeVar = 0.3f, sizeCurveMid = 1.5f, sizeCurveEnd = 2.0f,
                    lifetime = 2.2f, lifetimeVar = 0.5f,
                    rate = 7f, radius = 0.5f, yOffset = 0.05f,
                    speed = 0.3f, gravity = -0.04f, drag = 1.6f,
                    turbulence = 0.2f, turbFrequency = 0.25f,
                },
            },
            lightColor = new Color(0.45f, 0.80f, 1f),
            lightRange = 4.0f, lightIntensity = 0.7f,
            lightFlicker = 0.12f, lightFlickerHz = 2.0f,
        };

        // ── EARTH ────────────────────────────────────────────────────────────────
        // Thrown out, then settles. Heavy things fall out of the cloud first; the dust
        // hangs. That separation of timescales is the whole read.
        private static ElementalRecipe Earth() => new ElementalRecipe
        {
            type = ElementType.Earth,
            layers = new[]
            {
                new LayerConfig
                {
                    name = "chunks", texture = LayerTexture.NoisePuff, shape = LayerShape.Cone,
                    additive = false, glow = 1f,
                    c0 = new Color(0.62f, 0.46f, 0.30f), c1 = Soil, c2 = new Color(0.26f, 0.20f, 0.15f),
                    a0 = 1f, a1 = 1f, a2 = 0.6f,
                    startSize = 0.34f, sizeVar = 0.14f, sizeCurveMid = 0.95f, sizeCurveEnd = 0.85f,
                    lifetime = 1.5f, lifetimeVar = 0.45f,
                    rate = 52f, radius = 0.18f, coneAngle = 42f,
                    speed = 3.4f, speedVar = 1.5f, gravity = 1.75f, drag = 0.15f,
                    rotSpeed = 150f, rotVar = 220f,
                },
                new LayerConfig
                {
                    name = "dust", texture = LayerTexture.NoisePuff, shape = LayerShape.Cone,
                    additive = false, glow = 1f,
                    c0 = Dust, c1 = new Color(0.50f, 0.42f, 0.33f), c2 = new Color(0.35f, 0.30f, 0.25f),
                    // Thinner than instinct suggests: dust that reads as a solid cloud hides
                    // the chunks, and the chunks are what make it look like impact.
                    a0 = 0.03f, a1 = 0.26f, a2 = 0f,
                    startSize = 0.8f, sizeVar = 0.26f, sizeCurveMid = 1.7f, sizeCurveEnd = 2.6f,
                    lifetime = 2.1f, lifetimeVar = 0.6f, startDelay = 0.08f,
                    rate = 16f, radius = 0.3f, coneAngle = 50f,
                    speed = 1.5f, speedVar = 0.6f, gravity = 0.06f, drag = 1.5f,
                    turbulence = 0.35f, turbFrequency = 0.3f, turbScroll = 0.35f,
                    rotSpeed = 22f, rotVar = 40f,
                },
                new LayerConfig
                {
                    name = "grit", texture = LayerTexture.Streak, shape = LayerShape.Cone,
                    additive = false, glow = 1f,
                    c0 = new Color(0.62f, 0.50f, 0.36f), c1 = Soil, c2 = Soil,
                    a0 = 1f, a1 = 0.7f, a2 = 0f,
                    startSize = 0.09f, sizeVar = 0.04f, sizeCurveMid = 0.9f, sizeCurveEnd = 0.6f,
                    lifetime = 1.1f, lifetimeVar = 0.35f,
                    rate = 40f, radius = 0.14f, coneAngle = 55f,
                    speed = 4.6f, speedVar = 2.0f, gravity = 2.1f, drag = 0.1f,
                    stretch = 1.7f,
                },
                new LayerConfig
                {
                    name = "ground", texture = LayerTexture.Puff, shape = LayerShape.Disc,
                    additive = false, glow = 1f,
                    c0 = Dust, c1 = Dust, c2 = new Color(0.3f, 0.26f, 0.22f),
                    a0 = 0.02f, a1 = 0.30f, a2 = 0f,
                    startSize = 1.2f, sizeVar = 0.35f, sizeCurveMid = 1.9f, sizeCurveEnd = 2.8f,
                    lifetime = 1.9f, lifetimeVar = 0.5f,
                    rate = 16f, radius = 0.42f, yOffset = 0.04f,
                    speed = 1.3f, speedVar = 0.5f, gravity = 0f, drag = 1.9f, radialOut = 0.8f,
                    rotSpeed = 18f, rotVar = 30f,
                },
            },
        };

        // ── WIND ─────────────────────────────────────────────────────────────────
        // Invisible by nature, so it is read entirely through what it carries and the
        // shape of its motion. Orbital velocity does the heavy lifting here.
        private static ElementalRecipe Wind() => new ElementalRecipe
        {
            type = ElementType.Wind,
            layers = new[]
            {
                new LayerConfig
                {
                    name = "streaks", texture = LayerTexture.Streak, shape = LayerShape.Disc,
                    additive = false, glow = 1.2f,
                    c0 = Xenon, c1 = Xenon, c2 = Xenon,
                    a0 = 0f, a1 = 0.30f, a2 = 0f,
                    startSize = 0.5f, sizeVar = 0.2f, sizeCurveMid = 1.2f, sizeCurveEnd = 1.5f,
                    lifetime = 2.0f, lifetimeVar = 0.6f,
                    rate = 30f, radius = 0.75f, yOffset = 0.15f,
                    speed = 0.5f, speedVar = 0.3f, gravity = -0.06f, drag = 0.25f,
                    turbulence = 0.55f, turbFrequency = 0.35f, turbScroll = 0.7f,
                    orbital = 2.6f, radialOut = -0.25f,
                    stretch = 3.2f,
                },
                new LayerConfig
                {
                    name = "haze", texture = LayerTexture.Puff, shape = LayerShape.Disc,
                    additive = false, glow = 1f,
                    c0 = Xenon, c1 = new Color(0.85f, 0.87f, 1f), c2 = Xenon,
                    a0 = 0f, a1 = 0.10f, a2 = 0f,
                    startSize = 1.1f, sizeVar = 0.4f, sizeCurveMid = 1.4f, sizeCurveEnd = 1.8f,
                    lifetime = 2.6f, lifetimeVar = 0.7f,
                    rate = 14f, radius = 0.85f, yOffset = 0.3f,
                    speed = 0.35f, gravity = -0.03f, drag = 0.6f,
                    turbulence = 0.4f, turbFrequency = 0.22f, turbScroll = 0.4f,
                    orbital = 1.7f,
                },
                new LayerConfig
                {
                    // Debris is the trick: you cannot see air, so you show it moving things.
                    name = "debris", texture = LayerTexture.Leaf, shape = LayerShape.Disc,
                    additive = false, glow = 1f,
                    c0 = new Color(0.75f, 0.78f, 0.85f), c1 = new Color(0.6f, 0.64f, 0.72f),
                    c2 = new Color(0.5f, 0.54f, 0.62f),
                    a0 = 0.6f, a1 = 0.5f, a2 = 0f,
                    startSize = 0.17f, sizeVar = 0.07f, sizeCurveMid = 1f, sizeCurveEnd = 0.9f,
                    lifetime = 2.4f, lifetimeVar = 0.7f,
                    rate = 13f, radius = 0.8f, yOffset = 0.1f,
                    speed = 0.6f, speedVar = 0.4f, gravity = -0.10f, drag = 0.2f,
                    turbulence = 0.8f, turbFrequency = 0.5f, turbScroll = 0.9f,
                    orbital = 3.0f, radialOut = -0.3f,
                    rotSpeed = 260f, rotVar = 320f,
                },
            },
        };

        // ── ELECTRICITY ──────────────────────────────────────────────────────────
        // Bolts carry the shape; particles only carry the aftermath. The stutter in the
        // light matters as much as the geometry — electricity is not a smooth process.
        private static ElementalRecipe Electricity() => new ElementalRecipe
        {
            type = ElementType.Electricity,
            layers = new[]
            {
                new LayerConfig
                {
                    name = "flash", texture = LayerTexture.Puff, shape = LayerShape.Sphere,
                    additive = true, glow = 5.5f,
                    c0 = Xenon, c1 = Cyan, c2 = Violet,
                    a0 = 0.9f, a1 = 0.5f, a2 = 0f,
                    startSize = 0.55f, sizeVar = 0.2f, sizeCurveMid = 0.7f, sizeCurveEnd = 0.2f,
                    lifetime = 0.22f, lifetimeVar = 0.08f,
                    rate = 40f, radius = 0.14f,
                    speed = 0.6f, speedVar = 0.4f, drag = 1f,
                },
                new LayerConfig
                {
                    name = "sparks", texture = LayerTexture.Streak, shape = LayerShape.Sphere,
                    additive = true, glow = 6.0f,
                    c0 = Xenon, c1 = Cyan, c2 = Violet,
                    a0 = 1f, a1 = 0.8f, a2 = 0f,
                    startSize = 0.11f, sizeVar = 0.05f, sizeCurveMid = 0.8f, sizeCurveEnd = 0.1f,
                    lifetime = 0.55f, lifetimeVar = 0.25f,
                    rate = 55f, radius = 0.2f,
                    speed = 6.5f, speedVar = 3.0f, gravity = 0.55f, drag = 0.5f,
                    turbulence = 1.9f, turbFrequency = 2.2f, turbScroll = 2.0f,
                    stretch = 3.0f, trail = true, trailWidth = 0.04f, trailTime = 0.12f,
                },
                new LayerConfig
                {
                    name = "crackle", texture = LayerTexture.Ring, shape = LayerShape.Ring,
                    additive = true, glow = 3.2f,
                    c0 = Xenon, c1 = Violet, c2 = Violet,
                    a0 = 0.85f, a1 = 0.35f, a2 = 0f,
                    startSize = 0.6f, sizeVar = 0.2f, sizeCurveMid = 2.4f, sizeCurveEnd = 3.6f,
                    lifetime = 0.45f, lifetimeVar = 0.15f,
                    rate = 12f, radius = 0.2f, yOffset = 0.03f,
                    speed = 0.1f, drag = 2f,
                },
            },
            lightColor = new Color(0.60f, 0.80f, 1f),
            lightRange = 8.0f, lightIntensity = 5.5f,
            lightFlicker = 0.95f, lightFlickerHz = 13f,
            bolts = true, boltColor = new Color(0.72f, 0.86f, 1f), boltGlow = 4.5f,
            boltCount = 3, boltLength = 1.9f, boltJitter = 0.30f, boltHz = 14f,
        };

        // ── NATURE ───────────────────────────────────────────────────────────────
        // The only calm element. Everything is slow, weightless and translucent; the
        // glowing motes are what keep it from reading as "green dust".
        private static ElementalRecipe Nature() => new ElementalRecipe
        {
            type = ElementType.Nature,
            layers = new[]
            {
                new LayerConfig
                {
                    name = "leaves", texture = LayerTexture.Leaf, shape = LayerShape.Disc,
                    additive = false, glow = 1.1f,
                    c0 = Lime, c1 = new Color(0.45f, 0.78f, 0.25f), c2 = new Color(0.30f, 0.55f, 0.18f),
                    a0 = 0f, a1 = 0.75f, a2 = 0f,
                    startSize = 0.24f, sizeVar = 0.09f, sizeCurveMid = 1f, sizeCurveEnd = 0.95f,
                    lifetime = 3.4f, lifetimeVar = 0.9f,
                    rate = 12f, radius = 0.55f, yOffset = 0.05f,
                    speed = 0.5f, speedVar = 0.3f, gravity = -0.07f, drag = 0.3f,
                    turbulence = 0.55f, turbFrequency = 0.28f, turbScroll = 0.4f,
                    orbital = 0.7f,
                    rotSpeed = 90f, rotVar = 150f,
                },
                new LayerConfig
                {
                    name = "motes", texture = LayerTexture.Puff, shape = LayerShape.Sphere,
                    additive = true, glow = 3.0f,
                    c0 = Lime, c1 = Lime, c2 = new Color(0.55f, 0.9f, 0.3f),
                    a0 = 0f, a1 = 0.85f, a2 = 0f,
                    startSize = 0.075f, sizeVar = 0.035f, sizeCurveMid = 1.2f, sizeCurveEnd = 0.5f,
                    lifetime = 3.0f, lifetimeVar = 1.1f,
                    rate = 26f, radius = 0.6f, yOffset = 0.35f,
                    speed = 0.3f, speedVar = 0.2f, gravity = -0.05f, drag = 0.5f,
                    turbulence = 0.42f, turbFrequency = 0.3f, turbScroll = 0.45f,
                    orbital = 0.5f,
                },
                new LayerConfig
                {
                    name = "haze", texture = LayerTexture.Puff, shape = LayerShape.Disc,
                    additive = true, glow = 1.4f,
                    c0 = Lime, c1 = new Color(0.5f, 0.85f, 0.3f), c2 = Lime,
                    a0 = 0f, a1 = 0.10f, a2 = 0f,
                    startSize = 1.2f, sizeVar = 0.4f, sizeCurveMid = 1.35f, sizeCurveEnd = 1.7f,
                    lifetime = 3.2f, lifetimeVar = 0.8f,
                    rate = 7f, radius = 0.6f, yOffset = 0.18f,
                    speed = 0.22f, gravity = -0.03f, drag = 0.8f,
                    turbulence = 0.25f, turbFrequency = 0.2f, turbScroll = 0.25f,
                },
            },
            lightColor = new Color(0.65f, 1f, 0.35f),
            lightRange = 4.5f, lightIntensity = 1.1f,
            lightFlicker = 0.2f, lightFlickerHz = 1.2f,
        };

        // ── LAVA ─────────────────────────────────────────────────────────────────
        // An eruption, not a bonfire. Fire is a steady process; lava is an EVENT — a hard
        // burst of molten rock thrown on ballistic arcs, a slow smoke column that outlives
        // it, and a glowing pool left behind. The read depends on the burst: a constant
        // emission rate would turn an eruption into a fountain.
        //
        // Molten rock is opaque and self-lit, so the chunks are alpha-blended with a high
        // glow rather than additive — additive would make them read as flame, and the whole
        // point is that they have mass and fall.
        private static ElementalRecipe Lava() => new ElementalRecipe
        {
            type = ElementType.Lava,
            layers = new[]
            {
                new LayerConfig
                {
                    // Ballistic molten chunks. Low drag + high gravity = a real arc, which is
                    // what makes it read as thrown rock instead of a particle spray.
                    name = "ejecta", texture = LayerTexture.NoisePuff, shape = LayerShape.Cone,
                    additive = false, glow = 3.4f,
                    c0 = new Color(1f, 0.95f, 0.65f), c1 = Amber, c2 = new Color(0.42f, 0.06f, 0.03f),
                    a0 = 1f, a1 = 1f, a2 = 0.85f,
                    startSize = 0.30f, sizeVar = 0.16f, sizeCurveMid = 0.95f, sizeCurveEnd = 0.75f,
                    lifetime = 2.1f, lifetimeVar = 0.7f,
                    rate = 14f, burst = 26, radius = 0.22f, coneAngle = 34f,
                    speed = 6.4f, speedVar = 2.6f, gravity = 2.4f, drag = 0.05f,
                    rotSpeed = 120f, rotVar = 200f,
                    trail = true, trailWidth = 0.07f, trailTime = 0.30f,
                },
                new LayerConfig
                {
                    name = "blast", texture = LayerTexture.FlameBook, shape = LayerShape.Cone,
                    additive = true, glow = 4.5f,
                    c0 = new Color(1f, 0.98f, 0.85f), c1 = Amber, c2 = Magenta,
                    a0 = 0.95f, a1 = 0.6f, a2 = 0f,
                    startSize = 1.5f, sizeVar = 0.4f, sizeCurveMid = 1.25f, sizeCurveEnd = 0.5f,
                    lifetime = 0.7f, lifetimeVar = 0.2f,
                    rate = 16f, burst = 10, radius = 0.3f, coneAngle = 22f,
                    speed = 3.6f, speedVar = 1.2f, gravity = -0.5f, drag = 0.6f,
                    turbulence = 0.8f, turbFrequency = 0.8f, turbScroll = 1.2f,
                    flipbook = true, flipbookCycles = 1f,
                },
                new LayerConfig
                {
                    // A tall, slow, dark column. This is the layer that gives the eruption
                    // scale — the eye reads size from how long the smoke keeps rising.
                    name = "plume", texture = LayerTexture.NoisePuff, shape = LayerShape.Cone,
                    additive = false, glow = 1f,
                    c0 = new Color(0.22f, 0.17f, 0.16f), c1 = new Color(0.14f, 0.11f, 0.11f),
                    c2 = new Color(0.08f, 0.07f, 0.07f),
                    a0 = 0f, a1 = 0.45f, a2 = 0f,
                    startSize = 1.4f, sizeVar = 0.45f, sizeCurveMid = 2.2f, sizeCurveEnd = 3.6f,
                    lifetime = 3.4f, lifetimeVar = 0.9f, startDelay = 0.22f,
                    rate = 15f, radius = 0.36f, coneAngle = 17f,
                    speed = 2.0f, speedVar = 0.7f, gravity = -0.30f, drag = 0.8f,
                    turbulence = 0.55f, turbFrequency = 0.3f, turbScroll = 0.55f,
                    rotSpeed = 20f, rotVar = 36f,
                },
                new LayerConfig
                {
                    name = "sparks", texture = LayerTexture.Streak, shape = LayerShape.Cone,
                    additive = true, glow = 6.5f,
                    c0 = new Color(1f, 0.98f, 0.8f), c1 = Amber, c2 = Magenta,
                    a0 = 1f, a1 = 0.9f, a2 = 0f,
                    startSize = 0.14f, sizeVar = 0.07f, sizeCurveMid = 0.85f, sizeCurveEnd = 0.1f,
                    lifetime = 1.7f, lifetimeVar = 0.7f,
                    rate = 26f, burst = 30, radius = 0.2f, coneAngle = 46f,
                    speed = 7.5f, speedVar = 3.5f, gravity = 1.1f, drag = 0.25f,
                    turbulence = 1.4f, turbFrequency = 1.6f, turbScroll = 1.5f,
                    stretch = 2.8f, trail = true, trailWidth = 0.05f, trailTime = 0.25f,
                },
                new LayerConfig
                {
                    name = "shock", texture = LayerTexture.Ring, shape = LayerShape.Ring,
                    additive = true, glow = 3.0f,
                    c0 = new Color(1f, 0.9f, 0.6f), c1 = Amber, c2 = Magenta,
                    a0 = 0.9f, a1 = 0.35f, a2 = 0f,
                    startSize = 0.7f, sizeVar = 0.2f, sizeCurveMid = 3.0f, sizeCurveEnd = 4.6f,
                    lifetime = 0.8f, lifetimeVar = 0.2f,
                    rate = 7f, burst = 2, radius = 0.25f, yOffset = 0.04f,
                    speed = 0.1f, drag = 2f,
                },
                new LayerConfig
                {
                    // The pool left behind. Long-lived and barely moving, so the ground still
                    // glows after the burst has gone - that afterglow is what sells "molten".
                    name = "pool", texture = LayerTexture.NoisePuff, shape = LayerShape.Disc,
                    additive = true, glow = 2.6f,
                    c0 = Amber, c1 = new Color(1f, 0.35f, 0.10f), c2 = new Color(0.5f, 0.08f, 0.03f),
                    a0 = 0.55f, a1 = 0.45f, a2 = 0f,
                    startSize = 1.7f, sizeVar = 0.5f, sizeCurveMid = 1.2f, sizeCurveEnd = 1.0f,
                    lifetime = 2.6f, lifetimeVar = 0.8f,
                    rate = 12f, radius = 0.45f, yOffset = 0.03f,
                    speed = 0.25f, gravity = 0f, drag = 1.8f, radialOut = 0.35f,
                    turbulence = 0.18f, turbFrequency = 0.25f, turbScroll = 0.2f,
                    rotSpeed = 12f, rotVar = 22f,
                },
            },
            lightColor = new Color(1f, 0.45f, 0.14f),
            lightRange = 11f, lightIntensity = 6.5f,
            lightFlicker = 0.5f, lightFlickerHz = 5.0f,
        };
    }
}
