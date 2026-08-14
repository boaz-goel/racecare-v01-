using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Live-tunable smoke parameters (Boaz 2026-08-03: "can you make me a mechanism to
    /// control some smoke parameters from inside gameplay, like the car behaviour one?").
    ///
    /// Same shape as the Driving Feel Designer: one serializable block, persisted to
    /// PlayerPrefs, edited live by <see cref="UI.SmokeDesignerHud"/> and read every frame
    /// by <see cref="WheelSmokeVfx"/>. Nothing here is baked into a build — change it on
    /// the phone mid-race and the puffs update on the next frame.
    ///
    /// LOOK vs BEHAVIOUR is deliberately split in the field order below, because they are
    /// different asks: Boaz liked the smoke's MOTION and wanted only its APPEARANCE
    /// calmed. Defaults therefore restore the original motion (rise, lifetime, speed) and
    /// keep only the appearance changes — and both presets are one button away.
    /// </summary>
    [System.Serializable]
    public class SmokeSettings
    {
        /// <summary>
        /// Master switch. Boaz, 2026-08-11: "remove the smoke from the vehicle entirely."
        ///
        /// A switch rather than zeroed rates, because the rates are a tuning surface with
        /// its own in-race panel — zeroing them would silently destroy the tuning and look
        /// like a bug the next time someone opened the SMOKE panel and found every slider
        /// at the bottom. Everything stays exactly as tuned; it just does not emit.
        /// </summary>
        [Tooltip("Master on/off for tyre smoke and exhaust.")] public bool enabled = true;

        /// <summary>
        /// Ground dust is NOT smoke and gets its own switch. Boaz asked for the smoke to
        /// go entirely and, separately, for "double the dust the car throws up while
        /// driving" — the two were sharing one master, so killing the smoke had silently
        /// killed the dust as well.
        ///
        /// They are different things doing different jobs: smoke is exhaust and tyre
        /// haze, which sat between the camera and the road; dust is thrown from the
        /// CONTACT PATCH and is one of the few cues that says the surface is loose.
        /// </summary>
        // BACK ON, 2026-08-11. It was defaulted off an hour ago on "remove the particles",
        // but that was aimed at the SQUARE exhaust puffs, which turned out to be a missing
        // sprite file rather than the particle systems. Boaz: "I want to KEEP the
        // particles and remove the square smoke." Dust was never the thing he disliked.
        [Tooltip("Ground/launch dust, independent of the smoke switch.")] public bool dustEnabled = true;

        // 2 -> 3.6, 2026-08-11. Boaz asked twice for more dust and it kept arriving thin,
        // because dust is multiplied by rateScale (0.22) as well as by this — so a nominal
        // rate of 9 was emitting under four particles a second. rateScale is the SMOKE
        // dial, lowered deliberately when tyre smoke was blanketing the frame; dust was
        // never the thing he wanted quieter and should not still be paying for that.
        [Tooltip("Extra multiplier on ground dust only.")] public float dustBoost = 3.6f;

        // ── LOOK ───────────────────────────────────────────────────────────────
        [Tooltip("Master puff size.")]                 public float sizeScale = 0.26f;
        [Tooltip("Birth opacity ceiling.")]            public float alpha = 0.34f;
        [Tooltip("Velocity-stretched puffs vs round billboards.")] public bool stretch = false;
        [Tooltip("0 = one flat hue, 1 = full violet->amber heat ramp.")] public float colorRamp = 1f;
        [Tooltip("Full hue-wheel cycle on the energy burst.")] public bool rainbowBurst = false;

        // ── BEHAVIOUR ──────────────────────────────────────────────────────────
        [Tooltip("Master emission rate.")]             public float rateScale = 0.22f;
        [Tooltip("Negative rises, positive sinks (tire/dust puffs).")] public float puffRise = -0.35f;
        [Tooltip("Negative rises, positive sinks (exhaust).")] public float exhaustRise = -0.10f;
        [Tooltip("Seconds a puff lives.")]             public float puffLife = 0.6f;
        [Tooltip("Seconds an exhaust particle lives.")] public float exhaustLife = 0.7f;
        [Tooltip("Exhaust emission, on top of the master rate.")] public float exhaustScale = 1f;
        [Tooltip("Per-system particle ceiling.")]      public int maxParticles = 70;

        // ── SUB-SYSTEM RATES ───────────────────────────────────────────────────
        public float tireRate = 5f;
        public float dustRate = 9f;
        public float launchRate = 22f;
        public float motesRate = 34f;

        // ── Persistence ────────────────────────────────────────────────────────
        private const string Key = "rq_smoke_settings";

        private static SmokeSettings _current;
        /// <summary>The live block. Loaded from PlayerPrefs on first access.</summary>
        public static SmokeSettings Current
        {
            get
            {
                if (_current == null)
                {
                    _current = new SmokeSettings();
                    string json = PlayerPrefs.GetString(Key, "");
                    if (!string.IsNullOrEmpty(json))
                    {
                        try { JsonUtility.FromJsonOverwrite(json, _current); }
                        catch { _current = new SmokeSettings(); }
                    }
                }
                return _current;
            }
        }

        /// <summary>Bumped whenever a value changes, so WheelSmokeVfx knows to
        /// re-apply the structural settings (size/gravity/lifetime) it can't poll cheaply.</summary>
        public static int Revision { get; private set; }

        public static void MarkChanged()
        {
            Revision++;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
        }

        /// <summary>The look Boaz asked for: calmer appearance, ORIGINAL motion.</summary>
        public static void PresetCalmLook()
        {
            var s = Current;
            s.sizeScale = 0.26f; s.alpha = 0.34f; s.stretch = false;
            s.colorRamp = 1f;    s.rainbowBurst = false;
            s.rateScale = 0.35f; s.exhaustScale = 1f;
            s.puffRise = -0.35f; s.exhaustRise = -0.10f;
            s.puffLife = 0.6f;   s.exhaustLife = 0.7f;
            s.maxParticles = 70;
            s.tireRate = 5f; s.dustRate = 9f; s.launchRate = 22f; s.motesRate = 34f;
            MarkChanged();
        }

        /// <summary>The pre-2026-08-03 build, exactly — big, bright, rainbow burst.</summary>
        public static void PresetOriginal()
        {
            var s = Current;
            s.sizeScale = 0.40f; s.alpha = 0.42f; s.stretch = true;
            s.colorRamp = 1f;    s.rainbowBurst = true;
            s.rateScale = 0.55f; s.exhaustScale = 1f;
            s.puffRise = -0.35f; s.exhaustRise = -0.10f;
            s.puffLife = 0.6f;   s.exhaustLife = 0.7f;
            s.maxParticles = 70;
            s.tireRate = 5f; s.dustRate = 9f; s.launchRate = 22f; s.motesRate = 34f;
            MarkChanged();
        }

        /// <summary>Minimum smoke — for when the LOW camera has to stay clear.</summary>
        public static void PresetMinimal()
        {
            var s = Current;
            s.sizeScale = 0.18f; s.alpha = 0.22f; s.stretch = false;
            s.colorRamp = 0.4f;  s.rainbowBurst = false;
            s.rateScale = 0.14f; s.exhaustScale = 0.4f;
            s.puffRise = -0.12f; s.exhaustRise = 0.10f;
            s.puffLife = 0.4f;   s.exhaustLife = 0.3f;
            s.maxParticles = 30;
            s.tireRate = 5f; s.dustRate = 7f; s.launchRate = 12f; s.motesRate = 12f;
            MarkChanged();
        }
    }
}
