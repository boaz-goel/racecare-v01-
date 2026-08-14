# RACEQUEST — COSMETICS & GAMEPLAY IMPROVEMENTS
## Handoff Document for Claude Code

*Author:* Boaz (voice brainstorm session, July 2026)
*Purpose:* Feature list for visual polish, control redesign, and feel improvements. Claude Code must read RACEQUEST-STUDIO-FOUNDATION.md first and follow its workflow rules: inspect actual project state via MCP Unity before proposing changes, ask clarifying questions, no unverified certainty.

> **Status note (added 2026-07-08 by Claude Code):** recovered from Boaz's paste — this document was never delivered to any prior session and none of its sections were implemented from it. See implementation-status table at the bottom. Section 11 was cut off in the paste; Boaz should complete it.

---

## SECTION 1 — HELICOPTER CINEMATICS

Dynamic helicopter appears three times per race, on a scripted spline flight path, synchronized to music/rhythm. Player keeps full control at all times except the final camera cut.

- *Start:* During/after countdown, helicopter flies in close above the cars with motion blur, fast side-to-side movement, then climbs away.
- *Mid-race:* Same flyby returns above the player mid-race.
- *Finish (dramatic):* ~10 seconds before the finish, helicopter joins the chase above the leading car. The moment the car crosses the line, camera cuts instantly to the helicopter view chasing the speeding car — fisheye, over-exaggerated perspective, comic-style speed effect with smeared background.
- *Condition:* Full finish sequence plays only for 1st–3rd place. Below 3rd: no dramatic sequence (plain, slow finish).

*Phase:* 1 (polish after core gameplay).

---

## SECTION 2 — DRIFT CONTROL REDESIGN (Mobile UX)

*Problem:* The drift button sits above the steering thumb, so the player cannot steer and drift at the same time.

*New scheme:*
- Drift zone stretches across the full width of the steering control area.
- Horizontal thumb movement = steering left/right.
- Raising the thumb = drift trigger.
- *Drift intensity = thumb lift height* (analog): half lift = partial drift, full lift = maximum drift. Height only — not duration.
- Must be tested on a real phone; feel is the acceptance criterion.

*Phase:* 0 (core control fix).

---

## SECTION 3 — EXTREME SPEED FEEDBACK (270–300 km/h)

Reaching 300 km/h must be genuinely hard — the 270→300 bridge demands skill. The reward is spectacle:

*Visual:*
- Full-screen motion blur applied to the whole world/scene (not the car).
- Fisheye/tunnel distortion pulling toward the horizon — "Fast & Furious" feel.
- Effect intensity scales with proximity to 300.

*Audio:*
- Engine pitch/volume climbs with speed; reaching the maximum engine sound is as hard as reaching 300.
- Goal: an audio feeling of endless acceleration and an engine at its absolute limit.

*Phase:* 0+ (after gameplay stabilization; check mobile shader cost first).

---

## SECTION 4 — SUSPENSION PHYSICS & CAR FEEL (Investigation Task)

*Objective:* The car must feel weighty, grounded, and dynamic — stretch/squash energy, gravity in the wheels, strong bounce on landings, alignment alive inside every frame. Apply classic animation principles (squash & stretch, secondary motion, bounce) through *physics tuning*, not new systems. This feel is the most valuable differentiator of the project.

*Claude Code must investigate first (MCP Unity):*
- Current raycast suspension parameters: spring strength, damper, rest length.
- Weight transfer under acceleration, braking, cornering.
- Bounce/settle behavior on jumps and landings.
- Grip levels per surface; consider slightly stretching grip.

*Constraint:* Parameter adjustment only — no expensive additions.

*Phase:* 0.

---

## SECTION 5 — MATERIAL-BASED COLLIDER RESPONSE

- Per-surface physics materials: softer/looser response on some surfaces, stiffer on others.
- Slightly soften the car base response to create gentle secondary animation.
- Goal: subtle life in the car from the ground it drives on.

*Phase:* 1.

---

## SECTION 6 — SMOKE EFFECT FIX

*Problem:* Drift smoke is currently far too large; it blocks the low driving view and ruins the feel.
*Fix:* Reduce smoke size significantly (density less important). Smoke = feedback, never an obstruction.

*Phase:* 0 (quick fix).

---

## SECTION 7 — BANKED ROAD SECTIONS

- Add road sections angled at ~45 degrees (banking) — change the road's angle, not the terrain.
- Widen the road on banked sections, and widen the sideways margins.
- Goal: dynamic cornering variety; also a testbed for the improved suspension.

*Phase:* 1.

---

## SECTION 8 — GHOST REPLAY ("Chase Your Coach")

- Record position, rotation, speed per frame during a lap.
- Next run on the same track: replay it as a semi-transparent ghost car.
- Pure playback, no physics on the ghost.
- Purpose: see exactly where to improve in each section; race yourself.

*Phase:* 1.

---

## SECTION 9 — ROAD MATERIAL & WEAR

*Static look (road currently too flat and fake):*
- Matte material instead of shiny.
- Scratched/worn edges and sides.
- Partially faded lane lines in places.
- Slight elevation variation of the road surface.
- Optional atmosphere touches (e.g. a small weathering/drift patch here and there).

*Dynamic wear:*
- Heavy drifts leave tire marks on the road.
- Marks persist for the current race only; erased before the next race.
- Implement via dynamic decals / texture updates — no permanent geometry.

*Phase:* 1 (material pass could start in 0 if cheap).

---

## SECTION 10 — WHEEL SIZE VARIANTS (PHYSICAL, NOT VISUAL-ONLY)

*This is a physics change, not a mesh swap.* The wheel mesh must sit on the road, the road must be handled with proper colliders, and the goal is the best possible driving feel.

*Three variants for the next test build:*
1. Current wheel size (baseline — keep as-is).
2. Slightly bigger than current.
3. Twice as big as current.

*Physical implications per variant (Claude Code must handle all of these):*
- Wheel radius change → car ride height changes; adjust so the car body sits correctly.
- Wheels may need to move slightly outward/sideways so larger wheels do not touch the car body — wheels fully outside the body is the desired look.
- Suspension geometry per wheel is a visible two-arm "triangle": one flexible suspension arm from the wheel center (or rear side) up toward the engine/body, and a second arm holding the wheel to the chassis. Both arms are flexible.
- Wheel size affects bounce/jump behavior and secondary animation — this is intentional and important; the feel should stay drivable and consistent across variants.
- Verify raycast suspension parameters (rest length, spring, damper) are re-tuned per wheel size so each variant is fair to test.

*Also in this section:*
- Current glowing-yellow wheel effect looks cheap — replace or remove.
- Explore tasteful extreme-state effects (e.g. lightning/energy around the car at top speed) — must fit the low-poly style and mobile budget.

*Acceptance:* One test build containing all three wheel variants (switchable), tested on phone by Boaz.

*Phase:* 1 (physics investigation ties into Section 4).

---

## SECTION 11 — ENVIRONMENTAL ANIMATION (Blender Cloth & Wind)

- Checkered finish-line flag with real cloth/wind animation baked in Blender.
- Fabric banners, wind-dri… **[PASTE CUT OFF HERE — Boaz: paste the rest of Section 11 to complete this file]**

---

## Implementation status vs APK RaceQuest-004 (audited 2026-07-08)

| Section | Status in 004 |
|---|---|
| 1. Helicopter cinematics | ⚠ Partial by coincidence — heli-POV intro cut + ambient BroadcastHelicopter exist; NO 3× spline flybys, NO top-3 finish chase cut |
| 2. Drift control redesign | ❌ Not implemented — drift is still a button, no lift-height analog |
| 3. Extreme speed feedback | ⚠ Partial — speed lines + tunnel/lens warp at 270–300 exist; full-scene motion blur + engine-at-limit audio not verified |
| 4. Suspension feel investigation | ⚠ Telemetry probe exists (rq_feel_summary); the retune itself not done |
| 5. Material-based collider response | ❌ Not implemented |
| 6. Smoke size fix | ❌ Not verified as fixed |
| 7. Banked roads | ❌ Not implemented |
| 8. Ghost replay | ❌ Not implemented |
| 9. Road material & wear | ❌ Not implemented |
| 10. Wheel size variants ×3 | ❌ Not implemented |
| 11. Cloth & wind animation | ⚠ Partial — baked-cloth waving flags exist (WavingFlag flipbook); section incomplete in paste |

## Status after the 2026-07-08/09 feature batch (targets APK-005)

Code = **implemented + compiles clean** (DLL rebuilt 07-09 00:22, zero CS errors).
Behavior = **validated** means checked via telemetry probe or on-device; **pending**
means it compiles but the feel/visual has not yet been confirmed in a run.

CORRECTED 2026-07-09 after phone test: several features have CODE that compiles
but a WIRING BUG that stops them running in the build. "Behavior" is the honest
truth, not the code presence.

| Section | Code | Behavior | Reality |
|---|---|---|---|
| 1. Helicopter cinematics | ✅ | ❌ BROKEN | Director bootstrap uses `AfterSceneLoad` (fires once at app start, on the MENU) — never runs in the race scene. NOT seen on phone. Fix: hook `sceneLoaded`. |
| 2. Drift control redesign | ✅ | ❓ untested | lift-to-drift analog in source; not verified on device |
| 3. Extreme speed feedback | ✅ | ❓ untested | speed-adaptive lens rebuilt; not verified |
| 4. Suspension retune | ✅ | ❌ REGRESSED | `PlayerSkinApplier` hardcodes wheel radius 0.52 but suspension stays tuned for 0.42 → car "won't hold the ground" (Boaz, phone). Same root as §10. |
| 5. Material-based collider response | ✅ | ❓ untested | per-surface materials present; not verified |
| 6. Smoke size fix | ✅ | ❓ untested | whisper-scale smoke in source |
| 7. Banked roads | ✅ | ✅ validator PASS | banking in mesh pipeline; GP circuit built banked, asphalt 214/214 |
| 8. Ghost replay | ✅ | ❓ untested | `Vehicle/GhostLapSystem.cs`; not verified |
| 9. Road material & wear | ✅ | ❓ untested | `VFX/TireMarkVfx.cs` + wear pass; not verified |
| 10. Wheel size variants ×3 | ✅ | ❌ BROKEN | `WheelSizeVariants` applier also uses `AfterSceneLoad` (never runs on phone) AND conflicts with `PlayerSkinApplier`'s hardcoded 0.52; no phone switch. "Wheels didn't change" (Boaz). |
| 11. Cloth & wind animation | ⚠ | — | unchanged; spec incomplete in the paste |

**Known bugs found on the 2026-07-09 phone test:**
- ✅ FIXED 2026-07-10 — §1 + §10 `AfterSceneLoad` bootstraps: swept the whole new-code class (`HelicopterCinematicDirector`, `WheelSizeVariants`, `TireMarkVfx`, `GhostLapSystem`) — all now hook `sceneLoaded` and re-attach in the race scene.
- ✅ FIXED 2026-07-10 — §4 + §10 radius/suspension disagreement: `WheelSizeVariants.ApplySuspensionForRadius()` interpolates suspension from the variants table for ANY radius; `PlayerSkinApplier` now routes through it before `ConfigureWheelLayout`, so radius+suspension always move together.
- ⚠ OPEN — BOTS STAND STILL when a track is rebuilt without re-running menu 34 (Spawn Bot Grid) before save — an ordering gotcha, not a code bug.
- ⚠ OPEN — mcp-unity bridge repeatedly disconnects → builds must be triggered by a manual menu click, not remotely.
- Also: minimap moved from bottom-left (collided with the steer/drift touch zone) to the TOP, centered at 70% of screen width (clear of the race timer ≲60% and the AUTO/CAM/STEER stack ≳82%).

**Also in this batch (not from this doc):** Energy battery system replacing boost
(`Vehicle/EnergyBattery.cs`), analog slide throttle + acceleration decay curve,
and the minimap moved from bottom-left (colliding with the steering/drift touch
zones) to the top-centre pocket between the speed badge and the toggle column.
