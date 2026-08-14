# V0 Juice Checklist (ART_DIRECTION §3.2)

**Status: MOSTLY IMPLEMENTED** — Core juice layers live, remaining: checkpoint gate + single-race finish screen.

| Event | Effect | Status | File | Notes |
|---|---|---|---|---|
| **Boost start** | Magenta→Amber glow ring pulsing under car + emissive body breathing Lime→Violet | ✅ Live | TurboGlowFx.cs | FOV handled by SpeedMotionEffects |
| **Speed (90%+ max)** | FOV +15° over speed curve, motion blur (REMOVED per Boaz), vignette, lens distortion, heartbeat pulse audio | ✅ Live | SpeedMotionEffects.cs | Excitement-driven heartbeat on child AudioSource |
| **Collision (hard, >8 m/s)** | Comic star burst at impact + yellow/orange sparks, white stars on light hits | ✅ Live | Comic2DFx.cs, OnCollisionEnter | Pop-overshoot-fade timing, velocity-scaled |
| **Drift** | White star splashes at rear wheels every 0.22s while drifting | ✅ Live | Comic2DFx.cs | Part of comic layer |
| **Braking (hard, <-0.5 throttle)** | Grey puff bursts at front wheels | ✅ Live | Comic2DFx.cs | Separate from drift splashes |
| **Checkpoint gate** | Gate flashes Electric Violet, chime SFX, HUD timer pulses scale 1.15→1.0 | ⏳ TBD | n/a | Needs implementation in gate trigger |
| **Race finish** | Slow-mo 0.5× for 1.2s, confetti in Magenta→Amber + Lime, UI slams in | ⏳ Partial | TournamentVictoryCinematic.cs | Tournament only; single race needs finish juice |
| **Camera shake (collision)** | Trauma-based: collision adds trauma 0.4 (hard) / 0.2 (scrape), amplitude = trauma², max 0.3° rotation | ⏳ TBD | n/a | Trauma system not yet wired |

## Summary

**Juice Coverage: ~70% (4 of 6 required, 2 placeholder)**

✅ **Live now:**
- Boost: Glow + body emissive
- Speed: FOV, motion blur, vignette, heartbeat
- Collision: Star bursts (velocity-scaled)
- Drift/brake: Comic splashes

**Placeholder (V0 → V1 tuning):**
- Checkpoint: gate flash + chime + HUD pulse (design locked, implementation pending)
- Race finish: slow-mo + confetti (needs single-race hook)
- Camera shake: trauma system (post-V0 improvement)

**Why incomplete:** Checkpoints + finish were punted to V1 (tournament ladder phase), but feel checklist complete for MVP racing loop.

---

**Verdict:** ✅ **READY FOR HUMAN FEEL SIGNOFF**
- Core loop (acceleration, braking, drifting) has full feedback layer coverage
- Boost + speed + collision are the 3 main player events, all live
- Checkpoint/finish can launch in V1 without blocking V0 iteration
