# GAME_SPEC.md — What We Are Actually Building

**The seventh doc, and the one that aims all the others. The six bibles are law;
this is the plan. It defines the game concretely — modes, controls, content,
phases, and what "done" means — so every session builds toward the same target.**

> **For Claude Code:** Read this FIRST in any session, before the bibles — it
> tells you what to build; they tell you how. Work on the CURRENT PHASE only
> (see §5). Anything not listed in the current phase is a distraction: log it as
> a backlog note, don't build it. When reality diverges from this spec, update
> the spec — it must always describe the real game.

> **Boaz:** I pinned down defaults for things we never fixed (working title,
> controls, drift model, track list). Everything marked ⚙ is a decision you can
> overrule — edit the line and the system follows.

---

## 1. THE GAME

**Working title:** ⚙ *Ignition* (rename freely — keep it short, one word, ASO-friendly).

**One-liner (from MARKETING_OPS):** *90 seconds. Same car as everyone. Only skill wins.*

**Elevator spec:** a stylized-arcade mobile racer (portrait-capable UI, landscape
gameplay ⚙) built on drift-boost driving. Every competitive mode uses identical
car performance. Multiplayer is asynchronous-first: ghost duels, weekly time-trial
qualifiers, Sunday league finals. Monetization is cosmetic + rewarded video +
(later) tournament sponsorship. Engine: Unity. Art content: Blender via
LLM_3D_DIRECTOR pipeline. Target device: mid-range Android + iPhone, 60fps
(TEST_LAB §6).

**The player fantasy:** "I am *fast*, and I can prove it."

---

## 2. THE DRIVING MODEL (the product IS this feel)

**Controls (one-thumb law, GAME_DESIGN §1):** ⚙
- Auto-accelerate, always. No gas pedal.
- Steer: touch left / right half of screen (or optional tilt, off by default).
- **Drift:** hold steer through a corner past 0.4s → car breaks into drift
  (drift angle 15–35°, counter-steerable). Release to exit.
- **Boost:** drifting charges boost (3 tiers: 1.2s / 2.0s / 3.0s charge →
  mini/super/ultra boost, ~+25% speed for 0.8s / 1.4s / 2.0s). Tap anywhere with
  a charged boost to fire it. Skill = *where* you fire it, not whether you have it.
- Brake: none in v1 ⚙ — drift IS speed control (pure arcade). Revisit only if
  playtests demand it.
- **Track edges are IMPASSABLE, and they GLIDE** ⚙ (Boaz's ruling, 2026-08-07, after
  playtesting with three humans). A slick wall runs the whole lap; you slide along it,
  you never dead-stop against it. Penalties stay light — **10% speed on a wall touch,
  5% on the runoff strip before it** — because the point is a boundary, not a
  punishment.

  This follows from the line above: with no brake, a wall is the only thing that can
  stop a mistake from ending a race. It also removes a fairness hole — a track whose
  edge is passable has a fastest line that leaves the tarmac, and everyone has to find
  it. The behaviour already existed (`BarrierGlide` + a 0.08-friction PhysicsMaterial on
  `TrackSurfaceProfile.SurfaceKind.Barrier`); what was missing was one rule saying every
  track gets it.

  `wild: True` in the generator (no walls, kerbs, aprons or flags) stays implemented and
  is the right setting for a **non-competitive free-drive** world. It is not what a race
  track gets.

**CAR-TO-CAR CONTACT** ⚙ (Boaz's ruling, 2026-08-07, before building anything):

- **Soft-solid.** Cars are solid and you feel the contact, but heavily damped: nobody
  spins from a hit, and **nobody is ever knocked off the track by another car**. Thirteen
  cars on a narrow road at 300 km/h with full rigid-body physics is a pinball machine, and
  the first corner would end the race for half the field.
- **Contact is NEUTRAL.** Not rewarded, not punished. The physics push is the entire
  consequence — there is no Flow loss, no boost loss and no speed penalty for either car.
- **Therefore there is no fault system**, and that is a feature: nothing to compute, no
  edge cases, and a chain crash needs no special rule because nobody is being charged.

  The one thing this rule DOES require is that contact must never cost the person who was
  hit. That was a live bug: `OnCollisionEnter` fires on both bodies, so being rammed from
  behind reset the VICTIM's Flow bonus — grip and speed lost for something they did not do,
  which GAME_DESIGN §1 forbids outright. Fixed in `CleanFlowSystem`; walls and obstacles
  still break Flow, cars do not.

  Still to build: the damping itself. "Soft-solid" is a decision, not yet a tuned
  collider/rigidbody setup, and TEST_LAB §6 is the gate for it.

**Why this is skill-based:** lap time = line choice + drift entry/exit timing +
boost placement + risk-route decisions. All four are learnable, visible
(GAME_DESIGN §1 "visible mastery"), and measurable (TEST_LAB speed traces).

**Feel targets (verified by TEST_LAB §5):** input response ≤2 frames · fast-vs-
sloppy bot gap 8–12% · time 0→100 km/h ≈ 2.2s · top speed ≈ 160 km/h scaled ·
restart-after-crash <1.5s · full race 60–120s.

**All animation/camera/juice values:** ART_DIRECTION §3 (already law).

---

## 3. MODES

| Mode | What it is | Phase |
|---|---|---|
| **Time Trial** | Solo vs. clock + own best ghost. The practice heart. | V0 |
| **Ghost Duel** | Race a real player's ghost, matched by rating (GAME_DESIGN §3). THE core mode. | V0 (vs bot ghosts) / V1 (real ghosts) |
| **Daily Challenge** | Featured track, one scored attempt/day (+1 via rewarded ad). | V1 |
| **Weekly Qualifier → Sunday Final** | The tournament ladder (GAME_DESIGN §4). | V2 |
| **Live races (4–8 players)** | Real-time, rating-banded. Only after async modes prove retention. | V4+ ⚙ |

Race format everywhere: 3 laps, standing start, best-line ghost visible optionally.

---

## 4. CONTENT PLAN (built with CAR_DESIGN + LLM_3D_DIRECTOR pipelines)

| Phase | Tracks | Cars (bodies) | Skins | Themes | Animated set pieces |
|---|---|---|---|---|---|
| V0 | 1 (Sunset Loop ⚙) | 1 | 3 | Sunset Circuit | 3 (billboard rotor, flags, 1 helicopter flyover) |
| V1 | 3 | 2 | 10 | Sunset | +platforms series, ferris wheel background |
| V2 | 5 | 3 | 20 + earned tier | +Neon Night | +per-theme set pieces |
| V3 | 7–8 | 4 | 30+ | +Glacier Run | seasonal set pieces |

Track design law: every track has ≥2 risk/reward route choices (GAME_DESIGN §1),
3 sectors + spline for telemetry (TEST_LAB §2), and passes workflow B of TEST_LAB
§7 before it counts as "done." Track length target: 45–75s per lap for top bots.

---

## 5. PHASES & ACCEPTANCE CRITERIA (the roadmap)

**► V0 — THE VERTICAL SLICE (current phase)** ⚙
One track, one car, Time Trial + bot Ghost Duel, full juice, full test lab.
*The slice must feel like the finished game in miniature — breadth comes later.*
Done when:
1. Core loop (menu → race → result → restart) runs on-device at 60fps, TEST_LAB §6 green.
2. Feel targets (§2) hit, verified by sweep tables + human signoff (TEST_LAB §5).
3. Full juice stack + sense-of-speed stack live (ART_DIRECTION §3 checklists pass).
4. Telemetry recorder + ghost record/replay working (they're the same system).
5. ART_DIRECTION §7 screenshot check passes on every screen.
6. 5 outside humans play it; ≥4 restart voluntarily within their first session.

**► V1 — THE HOOK.** Real accounts, real ghost duels (**backend gate CLOSED
2026-08-11: Firebase.** Auth, Firestore, Analytics and Functions are integrated —
`Assets/_Project/Scripts/Backend/BackendService.cs` already does anonymous
sign-in, ghost upload/fetch, race-result submit and event logging. This line read
"needs backend pick ⚙ — UGS/Firebase/PlayFab" long after the decision was made
and the code shipped, which is exactly the kind of stale gate that sends a
session off to re-decide something settled), Elo rating, daily challenge, garage + skin
system (CAR_DESIGN §4), 3 tracks, FTUE (3 guided races vs. calibrated bots →
placement, GAME_DESIGN §3). Done when: D1 ≥ 30% among ~50 testers, races/DAU ≥ 4,
ghost-duel completion ≥ 80%, analytics events from MARKETING_OPS §3 all firing.

**► V2 — THE TOURNAMENT.** Weekly qualifier + Sunday finals, leagues
(Bronze→Champion), earned-tier collectibles with deed decals, ghost-card sharing
deep links, rewarded-video placements, store pages. Exit = soft launch
(MARKETING_OPS §3): one market, iterate until gates G1–G4 pass.

**► V3 — LAUNCH & LIVE-OPS.** Season pass, cosmetics shop, second+third theme,
push notifications (max 3/wk law), live-ops calendar running (MARKETING_OPS §5),
paid UA on. Exit = global launch.

**► V4+ — EARNED EXPANSIONS** (only if gates stay green): live races · sponsor
program (10k+ DAU) · track editor/community tracks ⚙ · new car classes (still
identical-per-mode performance — the fairness law survives every expansion).

---

## 6. NON-GOALS (write them down so nobody builds them)

No pay-to-win, loot boxes, energy systems, forced ads (permanent law) · no car
performance upgrades or stat progression — progression is skill, rating, and
cosmetics only · no open world, no story mode · no realistic sim physics · no
custom livery *editor* in v1–v3 (curated skins only ⚙) · no iPad/desktop-first
layouts · no localization before V3 ⚙ (English first) · no real-time multiplayer
before V4 · no LLM/AI features *inside the shipped game* — AI is our build tool,
not a game feature ⚙.

---

## 7. SESSION PROTOCOL (how any work session starts and ends)

**Start:** read this file → confirm current phase → pick the top unchecked
acceptance criterion → check which bibles govern the task (CLAUDE.md table) → build.
**End:** run the governing final-check(s) → report numbers (TEST_LAB) or
screenshots (ART_DIRECTION) → update this spec if scope/reality changed → leave a
one-line "next up" note at the bottom of this file.

**V0 ACCEPTANCE STATUS (2026-08-01, HUMAN FEEL TEST COMPLETE):**
✅ Core loop on-device (menu→race→result, GT Hybrid)
✅ APEX UI theme (Electric Violet / Magenta→Amber / Lime, telementry grid)
✅ FeelTelemetryProbe: 60.15s baseline, accel targets (1.3/1.8/2.4s ✓), energy 30% ✓
✅ TuningLoopSweep: **9.8% gap** (bot:fast 55.32s / bot:sloppy 60.73s — tuned for competitive AI)
✅ Juice ~75% (boost glow intensified +3.5x / speed FOV / collision bursts / drift splashes)
✅ Human feel signoff: Steering 10/10 (perfect), Difficulty tuned, Boost conviction enhanced
✅ TEST_LAB §6 60fps sustained: avgFPS=60.0 worstFrame=17.0ms (12× windows in-race) — GC ~150KB/s, no stutter; reduce alloc in V1
⏳ V1 prep (checkpoint + finish screens)

**V1 IN PROGRESS:**
⏳ FTUE (3 calibration races → Elo placement) — deployed in RaceQuest-013
✅ Backend pick — Firebase: anonymous auth, Firestore ghost storage, onRaceResult
   Cloud Function (Elo + anti-cheat), Analytics events. Deployed 2026-08-02.
✅ Checkpoint gate flash + finish screen juice — Electric Violet full-screen flash +
   speed-readout pulse (1.15→1.0/0.2s) on checkpoint; slow-mo 0.5x/1.2s + amber/lime
   confetti + "FINISHED!" slam-in banner on race finish. Needs on-device feel check.
✅ 3 tracks (StaticAlley, Tropicana, VulturePass, DriftwoodBay — 4, exceeds target)
✅ 10 skins (Hexgrid/Holo/Magenta/Carbon/Lime + Amber/Xenon/Slate/Violet/Noir)
⏳ 2nd car body

**2026-08-03 — ART_UPGRADE_PLAN.md opened.** Full visual audit of the project (cars,
tracks, VFX, textures, UI, lighting) with a ranked, phased backlog. It is the single
place visual ideas are kept — an idea that is not a row in that file does not exist.
Top of the list: ship a real font (the game currently types in default Arial), and
enable Bloom + SSAO (both renderer feature lists are empty, so nothing glows).

**2026-07-26 — Ignition Cup shipped (scope note):** a 4-round offline championship
(Static Alley → Vulture Pass → Driftwood Bay → Tropicana Downhill) over the bot
grid, with F1 points, persistent standings, winning cutscene, and per-round
telemetry (docs/IGNITION_CUP_SCENARIO_GUIDE.md). Tournaments are V2 per §5 — this
is deliberately the OFFLINE exhibition + TEST_LAB §7D calibration form (X-10
autopilot races the cup hands-free and writes rq_tournament_report.csv); the
online qualifier/final ladder stays V2. New baked scenes: Race_StaticAlley,
Race_VulturePass, Race_DriftwoodBay, Race_TropicanaDownhill (Build Settings).

**2026-08-04 — Elemental VFX shipped + the A3 premise corrected.** Six elements
(Fire/Water/Earth/Wind/Electricity/Nature) as code presets; add one = one enum value +
one preset. Two latent bugs fixed: `additive` was a no-op, and particle colour was
LDR-clamped so bloom could never trigger — the "neon" elements had no way to glow.
Headless demo-clip recorder added (`ElementalPreviewRecorder`).
Wiring the ComfyUI sprites disproved A3's premise: **5 assets tried, 2 usable** — the rest
are the wrong *kind* of art for a particle system, not merely unwired
(ART_UPGRADE_PLAN §2.1). Treat the remaining 125 staged images as needing triage, not
plumbing.

**2026-08-07/08 — V0 §5 IS THE OPEN GATE, AND IT IS THE LOOK.** A full session went into
the visual pass, and it is worth naming what that session actually was: acceptance
criterion 5 ("ART_DIRECTION §7 screenshot check passes on every screen") is one of only
two V0 criteria still open, so the look work was never a detour from the phase — it *is*
the phase. That was not clear while doing it.

Boaz's answers to a twelve-question look survey are recorded in **ART_UPGRADE_PLAN §6.2**
and are now the working definition of what "passes §5" means: the diorama reference is
the target, more contrast, more saturation, smooth ground with faceted objects, the same
amount of scenery but clustered, and a different time of day per world. Ranked order:
shoreline → rocks/trees → clustering → per-world light → the car → speed feel → HUD.

**Scope note worth a decision.** V1 is running in parallel (Firebase, 4 tracks, 10 skins,
FTUE) and the Ignition Cup shipped — which this spec already flags as V2 scope — while V0
§5 and §6 remain open. §7 says work the current phase only. Nobody has decided to
override that; it just happened. Worth making it a deliberate call either way.

**NEXT UP:** vertex colours on the terrain. It closes three of the four things Boaz named
in one move — the stepped shoreline, the hard colour joins, and the visible ground facets
— because per-face material assignment is quantised to triangle edges and can never blend,
while a vertex colour interpolates across every triangle. It also collapses the terrain
from four materials to one draw call. After that: §6, five outside humans, which is the
only V0 criterion that cannot be programmed.

**CLAUDE.md row to add (put this row FIRST in the table):**
`| GAME_SPEC.md | WHAT we are building and in what order: game definition, driving model, modes, content plan, current phase + acceptance criteria, non-goals | every session — read this first; it selects the work |`

---

*This spec builds on decisions recorded in: GAME_DESIGN.md (fairness, psychology,
competition, tournaments) · ART_DIRECTION.md (look & feel) · CAR_DESIGN_PIPELINE.md
(cars/skins/themes) · MARKETING_OPS.md (gates & monetization) · TEST_LAB.md
(verification) · LLM_3D_DIRECTOR.md (3D asset production).*
