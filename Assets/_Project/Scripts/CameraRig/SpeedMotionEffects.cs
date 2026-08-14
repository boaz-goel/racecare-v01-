using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RacingProject.Vehicle;

namespace RacingProject.CameraRig
{
    /// <summary>
    /// Speed-driven FOV + motion blur + vignette using SpeedFeel curves.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SpeedMotionEffects : MonoBehaviour
    {
        [SerializeField] private VehicleController _target;

        [Header("FOV")]
        [SerializeField] private float _baseFov = 58f;
        [SerializeField] private float _fovResponse = 11f;

        [Header("Motion blur")]
        [SerializeField] private bool _enableMotionBlur = true;
        [SerializeField] private float _blurAtLowSpeed = 0.04f;
        // Boaz: stronger sense of speed. URP motion blur streaks the world radially as the
        // camera flies forward; the low clamp was throttling it, so at speed the edges now
        // smear far more (center stays readable).
        [SerializeField] private float _blurAtHighSpeed = 1.0f;
        [SerializeField] private float _blurResponse = 16f;
        [SerializeField] private float _blurClampLow = 0.12f;
        [SerializeField] private float _blurClampHigh = 0.32f;

        private Camera _cam;
        private Volume _globalVolume;
        private MotionBlur _motionBlur;
        private ChromaticAberration _chromatic;
        private Vignette _vignette;
        private LensDistortion _lensDistortion;
        private DepthOfField _dof;
        private ColorAdjustments _colorAdjust;
        private Bloom _bloom;
        private float _blurCurrent;
        private float _machine01;
        private float _machineFovBonus;
        private float _machineBlurBonus;
        private float _machineLensDistortion;
        private float _profileBaseFov = 58f;
        private float _fovScale = 1f;

        public void SetMachineLayer(float machine01, float fovBonus, float blurBonus, float lensDistortion,
            float profileBaseFov)
        {
            _machine01 = machine01;
            _machineFovBonus = fovBonus;
            _machineBlurBonus = blurBonus;
            _machineLensDistortion = lensDistortion;
            _profileBaseFov = profileBaseFov;
        }

        public void SetFovScale(float scale) => _fovScale = Mathf.Max(0.7f, scale);

        private RacingProject.GameFlow.HeartbeatPulse _heartbeat;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.fieldOfView = _baseFov;
            EnsureVolumeAndMotionBlur();

            // Excitement heartbeat rides on its own child so its AudioSource can't
            // collide with anything else living on the camera.
            var hb = new GameObject("HeartbeatPulse");
            hb.transform.SetParent(transform, false);
            hb.AddComponent<AudioSource>();
            _heartbeat = hb.AddComponent<RacingProject.GameFlow.HeartbeatPulse>();
        }

        private void LateUpdate()
        {
            if (_target == null) return;

            // ABSOLUTE, not relative to this car's cap — see SpeedFeel.EvaluateAbsolute01.
            // Dividing by the car's own maxSpeed made 200km/h on Easy look identical to
            // 300km/h on Hard, which is exactly why raising the limit never felt faster.
            float speed01 = SpeedFeel.EvaluateAbsolute01(_target.CurrentSpeed);
            // ENERGY BURST lens layer — the smoothed ramp from the battery drives the
            // most extreme look in the game on top of the regular speed layer.
            float burst01 = _target.EnergyBurst01;

            // 112 cap: HELI cam's fisheye scale × speed × burst layers can stack past
            // usable — everything above ~112 is smeared soup, not excitement.
            float targetFov = Mathf.Min(112f, (_profileBaseFov + SpeedFeel.FovBoost(speed01) +
                SpeedFeel.EnergyBurstFovBonus * burst01 + _machineFovBonus * _machine01) * _fovScale);
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, _fovResponse * Time.deltaTime);

            // THE KICK. Applied AFTER the smoothing on purpose: _fovResponse is a lerp built
            // to make speed changes feel weighty, and running a punch through it would sand
            // off exactly the sharpness that makes it a punch. This is added straight to the
            // camera so it arrives on the frame of the press.
            //
            // EnergyBurstFovBonus above stays at ZERO, deliberately. Boaz ruled sustained
            // widening out in build 011 — "in turbo keep the car-camera distance the SAME as
            // a normal drive" — and that still holds. A transient is a different thing from
            // a state: this is gone in half a second, so the turbo never settles into a
            // wider frame, it just gets hit.
            float fovPunch = RacingProject.Track.ElectricBus.Punch;
            if (fovPunch > 0.001f)
                _cam.fieldOfView = Mathf.Min(118f, _cam.fieldOfView + fovPunch * 16f);

            // Thrill formula: heartbeat wakes past ~55% of max and pounds inside the drama band.
            if (_heartbeat != null)
                _heartbeat.SetExcitement(SpeedFeel.Excitement01(speed01));

            // MOTION BLUR REMOVED (Boaz: "just remove this effect — can't see in front of
            // the car"): the smear blurred the car and the road ahead and added nothing.
            // Forced off every frame regardless of the serialized toggle/volume value.
            if (_motionBlur != null)
            {
                _motionBlur.intensity.overrideState = true;
                _motionBlur.intensity.value = 0f;
                _motionBlur.active = false;
            }

            // THE PUNCH. Boaz, 2026-08-13: "a corridor that comes from camera distortion...
            // fast, in a moment, like a camera strapped to a bullet." Everything below was
            // already driven by burst01, which is a LEVEL — it rises and falls with the
            // charge, so it reads as a gradual increase rather than as a hit. The transient
            // in ElectricBus.Punch is what supplies the violence, and it rides on top.
            float punch = RacingProject.Track.ElectricBus.Punch;

            if (_chromatic != null)
            {
                float chroma = _machineLensDistortion * _machine01 + speed01 * 0.22f +
                    SpeedFeel.EnergyBurstChromatic * burst01 + punch * 0.85f;
                _chromatic.intensity.overrideState = true;
                _chromatic.intensity.value = chroma;
            }

            if (_lensDistortion != null)
            {
                // The motorcycle-tunnel warp: the frame edges stretch outward as speed climbs —
                // this is what makes straight-line speed feel violent, not just "faster FOV".
                // The Energy burst pushes the warp past anything raw speed can reach.
                // Boaz 2026-07-23: "reduce the fisheye stretching by half" — the whole
                // warp stack (speed + burst + machine layer) at 50%.
                const float WarpScale = 0.5f;
                float totalWarp = (SpeedFeel.LensWarp(speed01) + SpeedFeel.EnergyBurstLensWarp * burst01) * WarpScale;
                float warp = -totalWarp - _machineLensDistortion * _machine01 * 0.6f * WarpScale;
                _lensDistortion.intensity.overrideState = true;
                _lensDistortion.intensity.value = warp;
                _lensDistortion.scale.overrideState = true;
                _lensDistortion.scale.value = 1f + totalWarp * 0.25f;
            }

            if (_vignette != null)
            {
                _vignette.intensity.overrideState = true;
                _vignette.intensity.value = Mathf.Min(0.25f,
                    SpeedFeel.VignetteIntensity(speed01) + SpeedFeel.EnergyBurstVignette * burst01);
                _vignette.smoothness.overrideState = true;
                _vignette.smoothness.value = 0.35f;
            }

            // BACKGROUND BLUR (Boaz: "background become blurry" at speed) — inverted from
            // the old "diorama relaxes with speed" behavior, which made the world get
            // SHARPER at speed (backwards from what he wants). Now: gaussianStart stays
            // close-in and roughly constant so the road and car directly ahead are ALWAYS
            // crisp (this is what "motion blur removed, can't see in front of the car" was
            // about — that mistake must not come back here), while gaussianEnd pulls closer
            // as speed rises so the background melts away more the faster you go. NITRO
            // pulls it in further still — a distinct extra tier of speed sensation.
            if (_dof != null)
            {
                float start = Mathf.Lerp(95f, 130f, speed01);
                float end = Mathf.Lerp(650f, 240f, speed01);
                end = Mathf.Max(150f, end - burst01 * 90f);
                _dof.gaussianStart.value = start;
                _dof.gaussianEnd.value = end;
            }
        }

        private void EnsureVolumeAndMotionBlur()
        {
            // ALWAYS a private runtime volume. Reusing a found volume meant injecting runtime
            // overrides into the SAVED SceneMoodProfile asset — they died on Play exit and the
            // asset kept referencing destroyed components (the Bloom MissingReferenceException).
            var go = new GameObject("SpeedEffectsVolume");
            _globalVolume = go.AddComponent<Volume>();
            _globalVolume.isGlobal = true;
            _globalVolume.priority = 10f; // above the mood volume (1) — speed effects win
            _globalVolume.weight = 1f;
            _globalVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();

            if (!_globalVolume.profile.TryGet(out _motionBlur))
                _motionBlur = _globalVolume.profile.Add<MotionBlur>(true);

            if (!_globalVolume.profile.TryGet(out _chromatic))
                _chromatic = _globalVolume.profile.Add<ChromaticAberration>(true);

            if (!_globalVolume.profile.TryGet(out _vignette))
                _vignette = _globalVolume.profile.Add<Vignette>(true);

            if (!_globalVolume.profile.TryGet(out _lensDistortion))
                _lensDistortion = _globalVolume.profile.Add<LensDistortion>(true);

            _motionBlur.active = false; // REMOVED (Boaz) — see the per-frame override below
            _motionBlur.quality.overrideState = true;
            _motionBlur.quality.value = MotionBlurQuality.High;

            // MINIATURE WORLD (Boaz: "toy diorama + insane speed = the WOW"): the
            // tilt-shift recipe — distance blur melting the far world + punchy
            // saturation/contrast. Makes the whole track read as a hand-built model.
            if (!_globalVolume.profile.TryGet(out _dof))
                _dof = _globalVolume.profile.Add<DepthOfField>(true);
            _dof.mode.overrideState = true;
            _dof.mode.value = DepthOfFieldMode.Gaussian;
            _dof.gaussianStart.overrideState = true;
            _dof.gaussianStart.value = 85f;
            _dof.gaussianEnd.overrideState = true;
            _dof.gaussianEnd.value = 320f;
            _dof.gaussianMaxRadius.overrideState = true;
            _dof.gaussianMaxRadius.value = 1.1f;
            _dof.highQualitySampling.overrideState = true;
            _dof.highQualitySampling.value = true;

            // ── BLOOM (2026-08-03) ────────────────────────────────────────────
            // The game had NO bloom anywhere: both URP renderer assets ship with
            // `m_RendererFeatures: []`, the on-disk Volume profiles are untouched Unity
            // templates, and this runtime volume never added it. So every emissive
            // surface in a game themed "Neon Metropolis" — all ten AnimatedSkin liveries,
            // the nitro glow, the Redline Lime UI — had nothing to glow into.
            //
            // Threshold sits above 1.0 so only genuinely HDR-bright pixels bloom: the
            // emission masks and the boost flare, not the sky or white paint. Intensity
            // is deliberately restrained — this is the difference between "lit" and
            // "smeared", and the mobile fill cost scales with it. Re-check against
            // TEST_LAB §6 on device before raising it.
            if (!_globalVolume.profile.TryGet(out _bloom))
                _bloom = _globalVolume.profile.Add<Bloom>(true);
            _bloom.threshold.overrideState = true;
            _bloom.threshold.value = 1.1f;
            _bloom.intensity.overrideState = true;
            _bloom.intensity.value = 0.9f;
            _bloom.scatter.overrideState = true;
            _bloom.scatter.value = 0.62f;
            _bloom.tint.overrideState = true;
            _bloom.tint.value = new Color(1f, 0.93f, 1f); // a hair toward the violet end
            _bloom.highQualityFiltering.overrideState = true;
            _bloom.highQualityFiltering.value = !Application.isMobilePlatform;

            if (!_globalVolume.profile.TryGet(out _colorAdjust))
                _colorAdjust = _globalVolume.profile.Add<ColorAdjustments>(true);
            _colorAdjust.saturation.overrideState = true;
            _colorAdjust.saturation.value = 22f;   // candy world
            _colorAdjust.contrast.overrideState = true;
            _colorAdjust.contrast.value = 8f;
        }
    }
}
