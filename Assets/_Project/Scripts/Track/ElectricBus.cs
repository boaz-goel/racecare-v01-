using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// One surge value shared by everything electrical: the shoulder pulses and the arcs
    /// under the car.
    ///
    /// Boaz, 2026-08-11: "the shoulder pulses should be stronger during the turbo, and
    /// there should be some synergy between the two."
    ///
    /// They were two effects that happened to be driven by the same input, which is not the
    /// same thing as one system. Each ran its own envelope off its own reading of the car,
    /// so their peaks did not coincide and the eye read them as unrelated. A single surge,
    /// computed once a frame and consumed by both, is what makes the track and the car look
    /// like parts of the same circuit — the shoulder brightens because the CAR is
    /// discharging, not merely at the same time as it.
    ///
    /// Two channels, because they are genuinely different things:
    ///   Surge   the whole envelope, speed baseline plus boost spike. Drives brightness.
    ///   Burst   the boost alone. Drives the things that should ONLY happen on a turbo.
    /// </summary>
    public static class ElectricBus
    {
        /// <summary>0..1+, speed baseline with the boost spiking on top.</summary>
        public static float Surge { get; private set; }

        /// <summary>0..1, the boost only.</summary>
        public static float Burst { get; private set; }

        /// <summary>
        /// THE PUNCH: a one-shot envelope fired the instant the turbo is pressed, not a
        /// level that tracks it.
        ///
        /// Boaz, 2026-08-13: "an eruption of energy, like a missile piercing the air —
        /// a sonic wave, electricity, and a corridor made by CAMERA DISTORTION. It should
        /// happen fast, in a moment, like a camera strapped to a bullet."
        ///
        /// Everything driving the boost until now was proportional to Burst, which rises
        /// and falls with the charge. Proportional reads as "increasing" — the opposite of
        /// what he is describing. A bullet leaving a barrel is a TRANSIENT: near-instant
        /// attack, then decay, and the violence lives entirely in how fast it arrives.
        /// So this is separate from Burst on purpose and rides on top of it.
        /// </summary>
        public static float Punch { get; private set; }

        // ATTACK stays instant, TAIL gets longer and softer. Boaz, 2026-08-13: "the chain of
        // events is good. I'd like to give it more depth — the kick should ramp longer, like
        // an ease-out in an animation, and feel softer at least at the end of the movement."
        //
        // The hit was right and the exit was wrong. 0.045 s to full is what makes it read as
        // a strike and is untouched. The old 0.55 s cubic fall dropped most of its energy in
        // the first fifth of a second and then hung around at almost nothing — the worst of
        // both, since it neither sustained nor cleanly ended. 0.95 s with an eased tail
        // spends longer in the readable middle and arrives at zero gently, which is what
        // "softer at the end of the movement" actually is.
        // 0.95 -> 2.6 s. Boaz, 2026-08-13: "the turbo movement is still very sharp. I want
        // to stretch this effect to, say, two and a half seconds? Or three?"
        //
        // The attack stays at 45 ms and always will — that is the hit, and softening it
        // would remove the impact rather than lengthen it. What he is asking for is the
        // FOLLOW-THROUGH, and at 0.95 s the camera had finished moving before the boost had
        // finished pushing, so the effect read as a flinch rather than as a surge that
        // carries you. At 2.6 s the movement lasts about as long as the boost itself does.
        private const float PunchAttack = 0.045f;
        private const float PunchDecay  = 2.6f;

        private static float _punchClock = -1f;
        private static bool _wasBursting;

        private static int _frame = -1;

        /// <summary>
        /// Safe to call from every consumer; the work happens once per frame. Whoever runs
        /// first pays for it, which avoids an ordering dependency between components that
        /// live on completely different objects.
        /// </summary>
        public static void Tick(Vehicle.VehicleController car)
        {
            if (_frame == Time.frameCount || car == null) return;
            _frame = Time.frameCount;

            Burst = car.EnergyBurst01;

            // Squared, so the shoulder stays quiet through slow corners and only wakes up
            // near the top end. Speed is the BASELINE — an effect that only exists during a
            // boost is invisible for most of a lap, which is the mistake the shoulder pulse
            // shipped with the first time.
            float sp = Mathf.Clamp01(car.CurrentSpeed / 60f);
            float speed01 = sp * sp * 0.42f;

            // The boost is not blended with the baseline, it is stacked on it. Boaz asked
            // for the shoulders to be STRONGER during the turbo, and max() cannot do that —
            // once the burst exceeds the baseline, taking the larger of the two throws the
            // baseline away and the surge tops out at 1. Adding keeps the speed you carried
            // INTO the boost, so a turbo at 200 km/h reads harder than one from a standstill,
            // which is both what he asked for and what is true.
            Surge = speed01 + Burst * 1.35f;

            // The transient. Fired on the RISING EDGE — the press is the event; holding it
            // is beat three's job, not this one's.
            bool bursting = Burst > 0.01f;
            if (bursting && !_wasBursting) _punchClock = 0f;
            _wasBursting = bursting;

            if (_punchClock >= 0f)
            {
                _punchClock += Time.deltaTime;
                if (_punchClock <= PunchAttack)
                {
                    Punch = _punchClock / PunchAttack;
                }
                else
                {
                    float k = (_punchClock - PunchAttack) / PunchDecay;
                    if (k >= 1f) { Punch = 0f; _punchClock = -1f; }
                    else
                    {
                        // EASE-OUT, not a cubic dive. Cubic loses ~70% of its value in the
                        // first quarter of the decay, so the effect is essentially over
                        // while the animation is still nominally running — it reads as a
                        // click rather than as a movement with a follow-through.
                        //
                        // This holds the middle far longer and then eases into zero:
                        // smoothstep gives a flat approach at both ends, and the extra
                        // (1-k) keeps the overall shape falling rather than plateauing.
                        // The result is the tail Boaz asked for — still decaying the whole
                        // time, but softest exactly where it ends.
                        float s = 1f - (k * k * (3f - 2f * k));   // smoothstep, inverted
                        Punch = s * (1f - k * 0.35f);
                    }
                }
            }
            else Punch = 0f;
        }
    }
}
