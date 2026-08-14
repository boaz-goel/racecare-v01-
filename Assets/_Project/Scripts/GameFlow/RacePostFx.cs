using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE POST STACK, BUILT IN CODE AT RACE START.
    ///
    /// WHY NOT A SCENE OBJECT (2026-08-07). The colour grading was authored as a
    /// `GlobalPostVolume` GameObject by an editor tool. It then vanished — a crash, a
    /// track reinstall and a revert later, the saved scene contained ZERO of them:
    ///
    ///     grep -c GlobalPostVolume Race_PirateIsland.unity  ->  0
    ///
    /// So none of it was running, and Boaz's report was exactly right: "flat, grey, pale".
    /// The camera was fine (`m_RenderPostProcessing: 1`) — there was simply nothing to
    /// grade with. A look that lives in scene state is a look that can silently disappear,
    /// and in this project it did.
    ///
    /// This project already solved that problem elsewhere: EngineLoopAudio.Ensure and
    /// RaceMusicSynth.EnsureInRace build what they need at runtime rather than trusting a
    /// scene to still carry it. Same pattern here, same reason.
    ///
    /// Values chase Boaz's diorama reference: saturated, high contrast, warm highlights
    /// against cool shadows. Neutral tonemapping, not ACES — ACES desaturates hard and
    /// fights a candy palette.
    /// </summary>
    public sealed class RacePostFx : MonoBehaviour
    {
        private static RacePostFx _instance;

        public static void EnsureInRace()
        {
            if (_instance != null) return;
            var go = new GameObject("RacePostFx");
            _instance = go.AddComponent<RacePostFx>();
        }

        private void Awake()
        {
            _instance = this;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;

            // TONEMAPPING FIRST. Without it every HDR value clips to flat white, and each
            // saturation boost below only makes the clipping worse — which is what
            // "washed out" actually is.
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral;

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.overrideState = true; color.postExposure.value = 0.10f;
            color.contrast.overrideState = true; color.contrast.value = 20f;
            color.saturation.overrideState = true; color.saturation.value = 25f;

            // Warm highlights over cool shadows — the oldest trick for depth in a stylized
            // frame, and the one both of Boaz's references lean on hardest.
            var split = profile.Add<SplitToning>(true);
            split.shadows.overrideState = true;
            // Cool GREY, not blue-violet (Boaz 2026-08-09: "the wheels are purple"). The tint
            // was (0.32, 0.44, 0.72) with balance -10 and saturation +25 stacked on top. Split
            // toning dyes the darkest pixels hardest, and the tyres are near-black by design
            // (0.05) -- so the one object in frame with no colour of its own came out the most
            // saturated thing on screen. Desaturating the shadow tint keeps the warm/cool depth
            // separation while letting black stay black.
            split.shadows.value = new Color(0.46f, 0.53f, 0.66f);
            split.highlights.overrideState = true;
            split.highlights.value = new Color(1.00f, 0.86f, 0.60f);
            // balance 0, not -10: negative balance widens what counts as shadow, which is what
            // pulled the tyres and the tarmac into the tint in the first place.
            split.balance.overrideState = true; split.balance.value = 0f;

            // Threshold ABOVE 1.0 so only genuinely bright things glow. Under 1.0 it blooms
            // the sky and the grass, and that is the other half of "washed out".
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true; bloom.threshold.value = 1.15f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.5f;
            bloom.scatter.overrideState = true; bloom.scatter.value = 0.6f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = false;   // mobile: half-res is invisible here

            var vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true; vig.intensity.value = 0.24f;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.5f;
            vig.color.overrideState = true;
            vig.color.value = new Color(0.06f, 0.04f, 0.10f);   // APEX near-black, never pure

            // No depth of field: it is the most expensive effect in the stack and it blurs
            // the thing the player is steering towards.

            var vol = gameObject.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;          // above anything a scene might already carry
            vol.weight = 1f;
            vol.profile = profile;

            Debug.Log("[POSTFX] race grading active - neutral tonemap, sat +25, contrast +20, " +
                      "warm/cool split, bloom over 1.15, vignette.");
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
