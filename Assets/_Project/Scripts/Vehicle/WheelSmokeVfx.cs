using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Cartoon wheel VFX, generated fully in code: puffy pink-white drift smoke from the rear
    /// wheels while holding drift, and teal dust when running on grass/runoff. Neon-night
    /// tinted; billboard puffs use a soft generated circle so they read as chunky cartoon
    /// clouds, not realistic smoke.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class WheelSmokeVfx : MonoBehaviour
    {
        private const float DriftMinSpeed = 7f;
        private const float DustMinSpeed = 5f;

        private VehicleController _vc;
        private ParticleSystem _smokeL;
        private ParticleSystem _smokeR;
        private ParticleSystem _dust;
        private ParticleSystem _exhaustL;
        private ParticleSystem _exhaustR;

        private const bool SmokeRemoved = false;

        // ── EVERY KNOB IS LIVE ─────────────────────────────────────────────────
        // These used to be consts, which meant "change the smoke" was always a code edit
        // plus a 15-minute APK build. They now come from SmokeSettings, editable in-race
        // from the ⚙ → SMOKE panel (works on the phone). See SmokeSettings.cs.
        private static SmokeSettings S => SmokeSettings.Current;
        private int _appliedRevision = -1;

        // Base (unscaled) puff sizes, so a live sizeScale change can rescale each system
        // without rebuilding it.
        private const float BaseTireSize    = 0.5f;
        private const float BaseDustSize    = 0.55f;
        private const float BaseExhaustSize = 0.28f;
        private const float BaseLaunchSize  = 1f;

        private void Awake()
        {
            _vc = GetComponent<VehicleController>();
            if (SmokeRemoved)
            {
                // also purge any particle system SAVED on the car from older builds
                // (ExhaustVfx mounts etc.) — "still smoke" must have zero sources
                foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    Destroy(ps.gameObject);
                }
                return; // no systems created — zero smoke, zero cost
            }
            // Load ComfyUI-generated VFX sprites; fall back to procedural if missing
            var smokeTex = Resources.Load<Texture2D>("FX/smoke_04") ?? MakeSoftCircle(128);
            var dirtTex  = Resources.Load<Texture2D>("FX/dirt_02")  ?? smokeTex;
            // Use AI-generated boost_violet sprite for the stylized neon exhaust
            // THE SQUARE SMOKE, FOUND 2026-08-11. Boaz has been asking for the "square
            // smoke" to go for most of a day, and this line is it: "FX/boost_violet" is
            // NOT in Resources/FX, so every exhaust puff fell through to MakeSoftSquare —
            // a literal square. The tyre smoke and dust never had the problem because
            // smoke_04 and dirt_02 do exist, which is why only the exhaust looked wrong.
            //
            // A missing file behind a `??` is silent by design, and that is what made it
            // survive: nothing ever logged, so it read as a look choice rather than a bug.
            // Now it falls back through real sprites first and only then to the square,
            // and it SAYS SO if it ever gets there.
            var exhaustTex = Resources.Load<Texture2D>("FX/magic_04")
                          ?? Resources.Load<Texture2D>("FX/light_02")
                          ?? Resources.Load<Texture2D>("FX/circle_05");
            if (exhaustTex == null)
            {
                Debug.LogWarning("[VFX] No exhaust sprite found in Resources/FX — falling back " +
                                 "to a generated square, which is what the old boost_violet " +
                                 "reference did silently.");
                exhaustTex = MakeSoftSquare(128);
            }
            var mat      = MakeParticleMaterial(smokeTex);
            var dirtMat  = MakeParticleMaterial(dirtTex);
            var exhaustMat = MakeParticleMaterial(exhaustTex);

            float x = _vc.WheelOffsetX * 0.9f;
            float z = -_vc.WheelOffsetZ;
            // Tire smoke kept SMALL + wispy so it never blankets the chase camera
            // (Boaz: "the smoke completely hides the frame"). It's a low ground haze at
            // the rear tires now, not a screen-filling cloud.
            // SECONDARY, NOT A STAR (Boaz 2026-08-09: "make the smoke subtler, turn it into
            // something secondary and less prominent on screen — different look, same
            // behaviour"). Pure white at 0.34 alpha is the brightest value in the frame, so the
            // eye went to the smoke instead of to the road. Behaviour (when it emits, how it
            // rises, how long it lives) is untouched on purpose — only the look changes:
            //   · cool grey instead of white, so it sits BELOW the road markings in value
            //     rather than above them (the markings are the brightest thing, as they should be)
            //   · roughly half the opacity, so it reads as haze the car leaves behind rather
            //     than as an object travelling with it
            var smokeColor = new Color(0.78f, 0.79f, 0.82f, 0.17f);
            var dustColor = new Color(0.80f, 0.75f, 0.66f, 0.26f);  // warm dust, not grey glare

            // BOTS GET DUST AND EXHAUST, NOTHING ELSE.
            //
            // On-device telemetry showed a 333 ms frame during the countdown while every
            // other frame of the lap held 16.9 ms. Thirteen cars each build ~14 particle
            // systems in Awake, all inside one frame — ~180 ParticleSystem components
            // constructed at the moment the player is being asked to react.
            //
            // Twelve of those thirteen cars are only ever seen from behind, at distance,
            // for a second or two. Tyre smoke at the contact patch, motes drifting past the
            // camera and launch dust under the chassis are detail nobody can resolve on a
            // bot. Dust and exhaust are what make a car ahead read as alive; the rest is
            // cost with no viewer. See VfxDetail for the full reasoning.
            bool distant = RacingProject.VFX.VfxDetail.IsDistantCar(gameObject);

            if (!distant)
            {
                _smokeL = CreatePuffSystem("DriftSmoke_L", new Vector3(-x, 0.02f, z), smokeColor, mat, BaseTireSize * S.sizeScale);
                _smokeR = CreatePuffSystem("DriftSmoke_R", new Vector3(x, 0.02f, z), smokeColor, mat, BaseTireSize * S.sizeScale);
            }
            _dust = CreatePuffSystem("OffroadDust", new Vector3(0f, 0.02f, z), dustColor, dirtMat, BaseDustSize * S.sizeScale);
            if (!distant) UpgradeDust(_dust);

            // ENGINE EXHAUST: twin tailpipes — neon violet tinted, uses ComfyUI boost_violet sprite.
            // Color shifts from cool violet at idle → magenta at speed → rainbow burst on boost.
            var exhaustColor = new Color(0.54f, 0.36f, 1.0f, 0.55f); // electric violet #8A5CFF
            _exhaustL = CreatePuffSystem("Exhaust_L", new Vector3(-0.35f, 0.16f, z - 0.25f), exhaustColor, exhaustMat, BaseExhaustSize * S.sizeScale);
            _exhaustR = CreatePuffSystem("Exhaust_R", new Vector3(0.35f, 0.16f, z - 0.25f), exhaustColor, exhaustMat, BaseExhaustSize * S.sizeScale);
            ConfigureExhaust(_exhaustL);
            ConfigureExhaust(_exhaustR);

            // SPEED MOTES (Boaz: "cute particles in the air to excite speed feeling"):
            // tiny pastel specks born in a wide ring ahead of the car; world-space, so
            // driving fast makes them stream past like dust in sunlight.
            if (distant) return;   // bots stop here: dust + exhaust, and nothing further

            _motes = CreatePuffSystem("SpeedMotes", new Vector3(0f, 1.2f, 6f),
                new Color(1f, 1f, 1f, 0.65f), mat, 0.07f);
            var motesMain = _motes.main;
            motesMain.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            motesMain.startSpeed = 0.05f;
            motesMain.gravityModifier = 0f;
            motesMain.maxParticles = 120;
            var motesShape = _motes.shape;
            motesShape.shapeType = ParticleSystemShapeType.Box;
            motesShape.scale = new Vector3(9f, 4f, 14f); // wide corridor ahead

            // Launch dust: a dirt cloud kicked up when standing on the gas from low speed.
            // §6: was the one UNSCALED system (size 1.0) — the biggest view-blocker. Now
            // obeys SmokeScale like everything else.
            _launchDust = CreatePuffSystem("LaunchDust", new Vector3(0f, 0.02f, z - 0.1f),
                new Color(0.8f, 0.8f, 0.8f, 0.6f), dirtMat, BaseLaunchSize * S.sizeScale);
        }

        /// <summary>
        /// The player's wheel dust, given room to actually read. Boaz, 2026-08-11, marked
        /// urgent: "improve the look of the smoke and the particles and the dust that comes
        /// off the wheels."
        ///
        /// The curves were all already here — size over lifetime, colour over lifetime,
        /// rotation, noise — which is why "add a growth curve" would have changed nothing.
        /// Two settings were strangling them, and both were deliberate decisions taken for
        /// a different problem:
        ///
        ///   maxParticleSize = 0.12 is a SCREEN-SPACE clamp. No puff may cover more than
        ///   12% of screen height, so exactly when dust should feel close and physical —
        ///   thrown up right beside the camera — it is cropped to a small flat sticker.
        ///   That clamp exists because tyre SMOKE once blanketed the frame, and it was
        ///   applied to every system rather than to the offender.
        ///
        ///   A 0.45 -> 1.35 growth curve is a 3x span in the numbers but reads as barely
        ///   any expansion, because dust disperses: it should billow outward as it slows.
        ///
        /// Both are widened here for the player's dust ONLY. That is affordable precisely
        /// because the twelve bots just gave up ten systems each — the same change applied
        /// to every car would have put the frame budget back at risk.
        /// </summary>
        private static void UpgradeDust(ParticleSystem ps)
        {
            if (ps == null) return;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null) r.maxParticleSize = 0.40f;   // was 0.12 — let close dust be close

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.25f, 1.10f),
                                   new Keyframe(1f, 2.20f)));

            // Dust is thrown, then it STOPS. Without damping every grain keeps its birth
            // speed for its whole life, which is the single most synthetic thing a puff can
            // do — real dust decelerates hard into still air and hangs.
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.45f;
            limit.limit = new ParticleSystem.MinMaxCurve(2.2f);

            // It also gets left behind. Inheriting a little of the car's velocity, then
            // damping it, is what turns a puff into a TRAIL the car drives out of.
            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);

            var main = ps.main;
            main.maxParticles = 160;                    // the ceiling was cutting the rate off
        }

        private ParticleSystem _launchDust;
        private Material[] _tireMats;
        private Color _smokeBase;
        private float _airTime; // airborne seconds — drives the landing impact-dust burst
        private ParticleSystem _motes; // SPEED MOTES — pastel specks streaming past at speed

        private void Start()
        {
            _smokeBase = new Color(0.96f, 0.96f, 0.96f, S.alpha);
            // Instance the tire materials once so the rubber can GLOW hot at extreme speed.
            var visualsRoot = transform.Find("WheelVisuals");
            if (visualsRoot == null) return;
            var mats = new System.Collections.Generic.List<Material>();
            foreach (Transform w in visualsRoot)
            {
                var r = w.GetComponent<MeshRenderer>();
                if (r == null || r.materials.Length == 0) continue;
                r.materials[0].EnableKeyword("_EMISSION");
                mats.Add(r.materials[0]);
            }
            _tireMats = mats.ToArray();
        }

        private static void ConfigureExhaust(ParticleSystem ps)
        {
            if (ps == null) return;
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;               // tight tailpipe cone
            shape.radius = 0.04f;
            shape.rotation = new Vector3(100f, 0f, 0f); // backward + slightly down (under-bumper pipe)
        }

        /// <summary>
        /// Pushes every structural SmokeSettings value into the live particle systems.
        /// Runs only when the settings revision changes, so dragging a slider updates the
        /// smoke on the next frame while normal driving costs nothing.
        /// </summary>
        private void ApplySettings()
        {
            ApplyTo(_smokeL,     BaseTireSize,    S.puffRise,    S.puffLife);
            ApplyTo(_smokeR,     BaseTireSize,    S.puffRise,    S.puffLife);
            ApplyTo(_dust,       BaseDustSize,    S.puffRise,    S.puffLife);
            ApplyTo(_launchDust, BaseLaunchSize,  S.puffRise,    S.puffLife);
            ApplyTo(_exhaustL,   BaseExhaustSize, S.exhaustRise, S.exhaustLife);
            ApplyTo(_exhaustR,   BaseExhaustSize, S.exhaustRise, S.exhaustLife);
        }

        private void ApplyTo(ParticleSystem ps, float baseSize, float rise, float life)
        {
            if (ps == null) return;

            var main = ps.main;
            float size = baseSize * S.sizeScale;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 1.15f);
            main.gravityModifier = rise;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.75f, life * 1.25f);
            main.maxParticles = Mathf.Max(4, S.maxParticles);

            // CARTOON PUFF, NOT VAPOUR (Boaz 2026-08-10: "the smoke needs an upgrade").
            // Real smoke starts big and thins; STYLIZED smoke starts as a small dense ball
            // and INFLATES as it fades — the Mario-Kart/Overcooked puff. Growth is what
            // makes a particle read as a drawn shape instead of fog, and a slow spin stops
            // the identical sprites from reading as copies. Behaviour (when it emits, how
            // it rises, lifetime) stays exactly as tuned.
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.35f, 0.9f),
                                   new Keyframe(1f, 1.35f)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-40f * Mathf.Deg2Rad, 40f * Mathf.Deg2Rad);

            // Birth opacity — the single biggest "is it a haze or a curtain" lever.
            var col = ps.colorOverLifetime;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(S.alpha, 0f),
                        new GradientAlphaKey(S.alpha * 0.55f, 0.35f),
                        new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.renderMode = S.stretch
                    ? ParticleSystemRenderMode.Stretch
                    : ParticleSystemRenderMode.Billboard;
                if (S.stretch)
                {
                    r.cameraVelocityScale = 0f;
                    r.velocityScale = 0.08f;
                    r.lengthScale = 1.25f;
                }

                // THE fix for "smoke blocks the view at low camera angles" (Boaz 2026-08-05).
                // maxParticleSize is a SCREEN-SPACE clamp as a fraction of viewport height,
                // and Unity's default is 0.5 — one puff drifting near the lens is allowed to
                // cover half the screen. Emitting less did not help because the problem is
                // proximity, not quantity: the closer a particle gets, the more of the frame
                // it owns, right up to that 50% ceiling.
                //
                // Clamping it keeps the smoke exactly as dense as before but stops any single
                // particle from curtaining the road. Distant smoke is unaffected.
                r.maxParticleSize = 0.12f;
            }
        }

        private void Update()
        {
            if (_appliedRevision != SmokeSettings.Revision)
            {
                _appliedRevision = SmokeSettings.Revision;
                ApplySettings();
            }

            // Master switch (SmokeSettings.enabled) folded into the rate multiplier.
            //
            // The first version early-returned here, and that was wrong: the TAIL of this
            // method drives _tireMats' emission colour, so returning froze the tyres on
            // whatever glow value they happened to hold. Silencing emission must not stop
            // the rest of the frame's work. Rates go to zero; everything else still runs.
            float master = S.enabled ? S.rateScale : 0f;
            // dust rides its own switch and its own boost, so "no smoke" and "more dust"
            // can both be true at once
            float dustMul = S.dustEnabled ? S.rateScale * S.dustBoost : 0f;

            // Tire smoke: a light low haze while drifting — deliberately sparse so it
            // never curtains the camera.
            // All rates at 40% of the previous pass (Boaz: cut the smoke by 60%).
            bool drifting = _vc.IsDrifting && _vc.CurrentSpeed > DriftMinSpeed && _vc.GroundedWheelCount >= 2;
            // Analog drift: a half-lift drift breathes half the smoke of a full slide.
            float driftRate = S.tireRate * master * Mathf.Max(0.35f, _vc.DriftAmount);
            SetRate(_smokeL, drifting ? driftRate : 0f);
            SetRate(_smokeR, drifting ? driftRate : 0f);

            bool offroad = _vc.SurfaceSpeedMultiplier < 0.95f && _vc.CurrentSpeed > DustMinSpeed &&
                           _vc.GroundedWheelCount >= 2;
            SetRate(_dust, offroad ? S.dustRate * dustMul : 0f);

            // HEAT: last third of the car's real top speed = engine running hot. Drives
            // both the exhaust volume and its color (grey → yellow → orange flame).
            float maxMs = (_vc.Data != null && _vc.Data.maxSpeed > 1f) ? _vc.Data.maxSpeed : 80f;
            float speed01 = Mathf.Clamp01(_vc.CurrentSpeed / maxMs);
            float heat = Mathf.Clamp01((speed01 - 0.62f) / 0.38f);

            // Engine exhaust: idle chuff → throttle plume → hot high-speed billow.
            float exhaustRate = (4f + Mathf.Abs(_vc.InputThrottle) * 18f + speed01 * 22f)
                                * 0.4f * master * S.exhaustScale;
            SetRate(_exhaustL, exhaustRate);
            SetRate(_exhaustR, exhaustRate);

            // Hard launch from (near) standstill kicks up a dirt cloud behind the rear axle.
            bool launching = Mathf.Abs(_vc.InputThrottle) > 0.6f && _vc.CurrentSpeed < 9f &&
                             _vc.GroundedWheelCount >= 2;
            SetRate(_launchDust, launching ? S.launchRate * dustMul : 0f);

            // IMPACT DUST (Build 007): landing after airtime slams a one-shot dust burst —
            // scaled by how long the car was airborne. Emit() burst, no new systems.
            bool grounded = _vc.GroundedWheelCount >= 2;
            if (!grounded) _airTime += Time.deltaTime;
            else
            {
                if (_airTime > 0.25f && _dust != null)
                    _dust.Emit(Mathf.Clamp(Mathf.RoundToInt(_airTime * 24f), 6, 30));
                _airTime = 0f;
            }

            // Speed motes wake past 45% of top speed and thicken toward the cap.
            SetRate(_motes, speed01 > 0.45f
                ? Mathf.Lerp(0f, S.motesRate, (speed01 - 0.45f) / 0.55f) : 0f);

            // EXHAUST COLOR — `colorRamp` is the "how colorful" dial (Boaz 2026-08-03:
            // "the colorfulness is a visibility problem"). At 1 it runs the full Electric
            // Violet → Afterburn Amber heat ramp; at 0 it stays one flat cool hue.
            var cool = new Color(0.54f, 0.36f, 1.00f, S.alpha);  // Electric Violet #8A5CFF
            var warm = new Color(1.00f, 0.54f, 0.00f, S.alpha);  // Afterburn Amber #FF8A00
            Color exhaustHot = Color.Lerp(cool, warm, heat * Mathf.Clamp01(S.colorRamp));

            float burst01 = _vc.EnergyBurst01;
            if (burst01 > 0.05f)
            {
                // Burst tint: the full hue wheel if rainbowBurst is on, otherwise a single
                // palette hue (Redline Lime) that still reads as "extreme state".
                Color burstCol = S.rainbowBurst
                    ? Color.HSVToRGB(Mathf.Repeat(Time.time * 0.9f, 1f), 0.7f, 1f)
                    : new Color(0.776f, 1f, 0.239f);
                burstCol.a = S.alpha;
                exhaustHot = Color.Lerp(exhaustHot, burstCol, burst01);
            }
            var exhaustShade = new ParticleSystem.MinMaxGradient(exhaustHot,
                new Color(exhaustHot.r * 0.7f, exhaustHot.g * 0.7f, exhaustHot.b * 0.76f, exhaustHot.a));
            if (_exhaustL != null) { var m = _exhaustL.main; m.startColor = exhaustShade; }
            if (_exhaustR != null) { var m = _exhaustR.main; m.startColor = exhaustShade; }

            // Tire smoke stays neutral rubber-grey (no more banana-yellow wheels),
            // shaded two-tone like the rest.
            var smokeShade = new ParticleSystem.MinMaxGradient(_smokeBase,
                new Color(_smokeBase.r * 0.72f, _smokeBase.g * 0.72f, _smokeBase.b * 0.78f, _smokeBase.a));
            if (_smokeL != null) { var m = _smokeL.main; m.startColor = smokeShade; }
            if (_smokeR != null) { var m = _smokeR.main; m.startColor = smokeShade; }

            // COSMETICS §10: the old yellow-hot wheel glow looked cheap — replaced by an
            // electric cyan pulse tied to the ENERGY BURST (the tasteful "extreme state"
            // effect the doc asks for; emission only, fits low-poly + mobile budget).
            if (_tireMats != null)
            {
                float burst = _vc.EnergyBurst01;
                Color glow = new Color(0.25f, 0.85f, 1f) *
                    (burst * (1.1f + 0.5f * Mathf.Sin(Time.time * 14f)));
                foreach (var tm in _tireMats)
                    if (tm != null) tm.SetColor("_EmissionColor", glow);
            }
        }

        private static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
        }

        private ParticleSystem CreatePuffSystem(string name, Vector3 localPos, Color color,
            Material mat, float startSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // TAIL SMOKE (Boaz spec): round puffs born at HIGH opacity that rise and
            // vanish FAST. World-space = they stay behind the moving car, so driving
            // naturally paints a dissolving tail — free secondary animation.
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f); // vanish fast
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.8f, startSize * 1.15f);
            // TWO-TONE puffs (the "smart" look): each particle is born somewhere
            // between a lit top shade and a shadowed base shade — fake volume
            // lighting that reads like real shaded smoke on an unlit shader.
            main.startColor = new ParticleSystem.MinMaxGradient(color,
                new Color(color.r * 0.7f, color.g * 0.7f, color.b * 0.76f, color.a));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            // Motion values here are just the birth state — ApplySettings() immediately
            // overrides gravity/lifetime/size/alpha from SmokeSettings on the first frame.
            main.gravityModifier = -0.35f;
            main.maxParticles = 70;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-45f * Mathf.Deg2Rad, 45f * Mathf.Deg2Rad);
            // FLUFFY pass (Boaz): more billow — stronger, slower noise folds the puffs
            // like cotton instead of drifting circles.
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.22f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.18f;

            // HIGH opacity at birth → quick clean fade (the "pop then gone" ring look)
            // Boaz: smoke caps at 70% opacity — present but never a curtain
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(S.alpha, 0f), new GradientAlphaKey(S.alpha * 0.55f, 0.35f),
                        new GradientAlphaKey(0f, 1f) });  // gentle haze, never a curtain
            col.color = grad;

            // Gentler growth: puffs no longer balloon to 1.7× (that ballooning right at
            // the rear tires, between car and chase cam, is what curtained the screen).
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.4f, 0.9f), new Keyframe(1f, 1.1f)));

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
            renderer.maxParticleSize = 0.12f;   // screen-space clamp — see ApplySettings()
            // Render mode is a live setting (Stretch = velocity smear, Billboard = round
            // puffs) — ApplySettings() sets the real one on the first frame.
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
            return ps;
        }

        /// <summary>
        /// URP-safe transparent particle material. Sprites/Default can strip on device and
        /// render every puff as an OPAQUE GREY SQUARE — the URP particle shader with an
        /// explicit transparent surface never does.
        /// </summary>
        private static Material MakeParticleMaterial(Texture2D tex)
        {
            // THE SQUARES, final diagnosis: particles carry their color+alpha as VERTEX
            // color. URP/Unlit IGNORES vertex color → every puff rendered opaque (the
            // squares Boaz reported repeatedly). Sprites/Default DOES read vertex color,
            // and since it's now force-included in Graphics Settings it survives the APK
            // build too. Both halves of the bug fixed with the same material.
            return new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        }

        private static Texture2D MakeSoftCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float r = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / r;
                    // FLUFFY cauliflower puff (Boaz: "more fluffy, smart look"):
                    // two noise octaves — big lobes fold the silhouette, fine grain
                    // breaks the rim — instead of one flat wobbled circle.
                    float lobes = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.38f;
                    float grain = Mathf.PerlinNoise(x * 0.16f + 50f, y * 0.16f) * 0.14f;
                    float a = Mathf.Clamp01(1f - d - lobes - grain + 0.18f) * 0.85f;
                    a = Mathf.Pow(a, 1.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>Stylized SQUARE puff: solid rounded-square core, edges fading out
        /// over a soft band ("slight blurring on the sides") with a whisper of grain
        /// so it still reads as smoke, not a UI sprite.</summary>
        private static Texture2D MakeSoftSquare(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            float half = size * 0.5f;
            const float Core = 0.62f;   // inside this (Chebyshev) the square is solid
            const float Edge = 0.92f;   // fully transparent beyond this — the blur band
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Chebyshev distance = square iso-lines instead of circles
                    float dx = Mathf.Abs(x + 0.5f - half) / half;
                    float dy = Mathf.Abs(y + 0.5f - half) / half;
                    float d = Mathf.Max(dx, dy);
                    float a = 1f - Mathf.InverseLerp(Core, Edge, d);
                    float grain = Mathf.PerlinNoise(x * 0.12f + 31f, y * 0.12f) * 0.12f;
                    a = Mathf.Clamp01(a - grain) * 0.85f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
