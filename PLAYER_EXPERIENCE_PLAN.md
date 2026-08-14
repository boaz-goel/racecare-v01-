# PLAYER_EXPERIENCE_PLAN.md — From "runs" to "worth playing"

**Status:** living worklist · opened 2026-08-05 · owner: Boaz
**Source:** structured depth audit with Boaz, 2026-08-05 (24 questions, 3 topics)
**Not a bible.** The eleven docs still rule. This file is the ORDERED EXECUTION PLAN that
turns the audit into work. Where an item is visual, `ART_UPGRADE_PLAN.md` stays its owner
and this file points at it rather than duplicating it.

---

## 0. THE VERDICT

The game is not broken by one big thing. It is held back by **many small missing pieces of
feedback**, and their absence compounds: nothing tells the player they are going fast,
nothing rewards them for driving well, and nothing marks the moment they win.

Boaz's own words, from the audit:

> The game loses you **while driving**. It **feels flat**. The race **isn't satisfying**.
> The UI has **no style, no thinking, not planned**.

That is not a bug list — it is a diagnosis. And it matches the pattern already documented
five times in `ART_UPGRADE_PLAN.md` §0: **things were built and then silently switched off.**
Motion blur is dead code right now. The announcer sat unplayed for months. The intro
cinematic destroyed itself in `Awake`. Driving itself was gated behind a card that never
existed.

**So the first question for every item below is not "how do we build it" but "is it already
there and turned off".**

**Boaz's chosen first priority: ART & LIGHTING.**

---

## 1. HOW THIS DOCUMENT WORKS

Statuses: `TODO` · `DOING` · `DONE` · `DROPPED (reason)`
Effort: `S` (under an hour) · `M` (a session) · `L` (multi-session)
Every row names the doc that governs *how* it must be done, so nothing is built on taste.

**Ordering rule:** inside each track, rows are sorted by *player-visible gain ÷ effort*.
Do them top-down unless something depends otherwise.

---

## 2. TRACK A — ART & LIGHTING *(Boaz's #1 priority)*

Audit findings: shadows missing · nothing baked, no AO · no headlights/night · **all four**
art areas need work (player car, road surface, trackside scenery, sky & horizon) · visual
bugs: overlapping/floating geometry, missing textures, z-fighting/flicker.

| # | Item | Why it matters | Governed by | Effort | Status |
|---|---|---|---|---|---|
| A1 | ✅ **Intro helicopter → track overview.** It flies a POV shot that clips *through* the cars. Boaz: replace with a **top-down overview of the whole track** so the opener reads the circuit instead of the inside of a mesh. | It is the first thing a player sees, every single race. Currently it shows them geometry innards. | ART_DIRECTION §3 | S | **DONE 2026-08-05** |
| A2 | ✅ **Smoke blocks the low camera.** Tyre/exhaust smoke fills the frame at low camera angles and hides the road. | Directly stops the player seeing where they are going — a playability bug wearing a VFX costume. | ART_DIRECTION §3 | S | **DONE 2026-08-05** |
| A3 | ✅ **Turn shadows on for mobile**, raise cascades/soft where the budget allows. | Nothing is grounded to the floor; cars float. Cheapest single upgrade to "lit" from "shaded". | ART_DIRECTION §2 · TEST_LAB §6 | S | **DONE 2026-08-05 — needs a device FPS check** |
| A4 | **Ship the body font.** `UiFont` still points at Unity's default Arial. One line. | The loudest "unfinished" signal in the game. **BLOCKED: `rq_font.ttf` (Titan One) is the ONLY font in the project and was explicitly rejected for body copy — this needs a condensed face sourced, it is not a code change.** | ART_DIRECTION §5 | S | **BLOCKED (no asset)** |
| A5 | ✅ **Fix the broken pipes.** Done 2026-08-05: 5 track materials converted Built-in Standard → URP/Lit; duplicate `spark_04`/`star_07` removed so `Resources.Load` is deterministic again; `TrackV2Setup.cs.meta` had a hand-typed non-hex GUID so Unity discarded the script on EVERY import — fixed, which then exposed a real compile error (`cookForFasterSimulation`, removed from Unity years ago) that the broken GUID had been hiding. **Remaining:** `Skybox_NeonMetropolis.mat` is still a built-in skybox shader (works under URP, left alone), and z-fighting was not reproduced — needs a specific case from Boaz. | These are bugs, not art. They make finished work look broken. | — | M | **DONE 2026-08-05** |
| A6 | **Bake lighting + AO + reflection probes** per track. Nothing is baked project-wide. | Car paint reads matte because there is nothing to reflect. This is the "lit vs shaded" line. | ART_DIRECTION §2 | L | TODO |
| A7 | **A real player car body.** Default is still a decorated cube; liveries assume a UV layout the placeholder does not have. | It is the object the player stares at for the entire race. | CAR_DESIGN_PIPELINE §2–3 | L | TODO |
| A8 | ✅ **Road surface pass.** The row's premise was STALE: `CleanStadiumTrackKit` already builds dashed lane separators, solid edge lines, shoulder bands, kerbs, worn-paint variation AND an asphalt grain texture — Boaz's phone screenshot confirms it. What was missing was WEAR: added polished wheel tracks + rim grime, and fixed base noise that ran past 1.0 and clipped to white (flattening the surface and swallowing the wear). U now maps once across the width so across-road features stop tiling. **Applies to the 4 baked stadium tracks ON NEXT REBUILD; generated tracks use the Blender road paint instead.** | The surface the player looks at for 100% of the race. | ART_DIRECTION §2 | M | **DONE 2026-08-05** |
| A9 | **Retire the cube architecture** — grandstands, buildings, gantries, poles → real meshes. | Cubes at trackside are what peripheral vision reads at speed. | LLM_3D_DIRECTOR | L | TODO |
| A10 | **Sky & horizon pass** — skybox, cloud deck, far mountains, aerial haze so distance reads. | Sense of place, and depth cueing that also feeds speed perception. | ART_DIRECTION §2 | M | TODO |
| A11 | **Headlights + a night/dusk race.** Cars have no lights and there is no night to use them in. | Boaz asked for it specifically; also the single biggest mood lever available. | ART_DIRECTION §2 | L | TODO |

---

## 3. TRACK B — RACE FEEL & JUICE

Audit findings: sense of speed missing **FOV & motion blur**, **no screen effects**, **engine
audio doesn't build** · boost should be a real surge · drift should visibly reward · chaining
should build · mistakes should cost · impacts need real feedback, should cost speed but never
the race, walls should be forgiving, rivals should push back.

| # | Item | Why it matters | Governed by | Effort | Status |
|---|---|---|---|---|---|
| B1 | ~~Motion blur~~ | Investigated: NOT dead code — force-disabled every frame behind a `// REMOVED (Boaz)` comment, a deliberate past decision. **Boaz 2026-08-05: "leave it the way it is."** Do not re-open. Chromatic aberration, lens distortion and vignette remain speed-driven and stay. | ART_DIRECTION §3 | — | **DROPPED (Boaz's call)** |
| B2 | **Speed screen-effect stack** — FOV widening, vignette tightening, speed lines, edge distortion at top speed. | Boaz: "no screen effects". This is the difference between moving and *rushing*. | ART_DIRECTION §3 | M | TODO |
| B3 | **Engine audio must climb.** It sounds the same at 40 and 200. Engine loops exist and are crossfaded by rev — verify the curve actually maps to speed. | Half the sensation of speed is audio. The asset work is already done. | AUDIO_DIRECTION | M | TODO |
| B4 | **Boost = a real surge.** FOV punch, whoosh, trail, and genuine extra speed the player can feel. | Currently the reward for playing well is invisible. | ART_DIRECTION §3 | M | TODO |
| B5 | **Drift = visible reward + chaining.** Sparks/smoke, sound, a charge meter that escalates as drifts link. | Turns driving well from a private feeling into a loop with feedback. | GAME_DESIGN | M | TODO |
| B6 | **Mistakes cost.** Spin/wall/off-line drains charge and momentum, visibly. | Without a downside the reward loop has no tension. | GAME_DESIGN | S | TODO |
| B7 | **Impact feedback** — shake, sound, sparks, haptics, scaled to severity. Walls glance rather than stop. Rivals shove and get shoved. | Boaz selected all four impact options. Contact is currently a non-event. | ART_DIRECTION §3 | M | TODO |
| B8 | ~~Catch-up boost for trailing players~~ | Flagged against the skill-first law (§6.1). **Boaz 2026-08-05: agreed with the analysis, change nothing.** No rubber-banding, and slipstream is NOT being built either for now. Boost stays earned the way it already is. | GAME_DESIGN | — | **DROPPED (Boaz's call)** |

---

## 4. TRACK C — UI/UX, CONTROLS & ACCESSIBILITY

Audit findings: settings/menu text **too small** · buttons **not organised smartly** ·
minimap/next-corner unreadable · **no track selection** · **no tutorial** · **no mistake
feedback** · main menu and garage need layout rework · UI has **no style, no thinking, not
planned** · font, no panel art, colour/contrast, no icons · must be **playable without sound**.

**Controls, in Boaz's words:**
- **Boost/turbo → swipe-up gesture with a visual indicator**, replacing the current button.
- **Drift on the steering side was a bad idea → restore the previous mode, and shrink the
  drift area by 60%.**

| # | Item | Why it matters | Governed by | Effort | Status |
|---|---|---|---|---|---|
| C1 | **Drift control rollback** — restore the previous drift input, drift area −60%. | Boaz explicitly regressed on this. A control the player fights is worse than no control. | GAME_DESIGN | S | TODO |
| C2 | **Boost → swipe-up with indicator.** Gesture plus a clear on-screen affordance for charge/ready. | Makes the game's best mechanic discoverable and satisfying to trigger. | GAME_DESIGN · ART_DIRECTION §5 | M | TODO |
| C3 | **Track selection reachable on device.** The list exists in the garage code; the player cannot get to it. | Boaz has been unable to choose a track on the phone at all. | GAME_SPEC | S | TODO |
| C4 | **HUD layout system.** `HudLayout.cs` was written and never wired; 17 HUD scripts each invent their own positions. | Nothing else in UI can be fixed on top of an unmanaged layout. Layout first, art second. | ART_DIRECTION §5 | M | DOING (C2 in ART_UPGRADE_PLAN) |
| C5 | **UI scale + readable sizing** across menus and settings. | Boaz: menus and settings are too small to use. | ART_DIRECTION §5 | S | TODO |
| C6 | **Settings screen** — audio volumes (music/engine/SFX/announcer), control style & sensitivity, **vibration/haptics**, **camera view**, **difficulty**. | Five separate audit answers converge here. It is also the cheapest respect you can show a player. | GAME_DESIGN | M | TODO |
| C7 | **Results screen** — position & time, what you earned, comparison to your best, clear next actions. | Boaz selected **all four**. This is the screen that decides whether there is a next race. | GAME_DESIGN · MARKETING_OPS | M | TODO |
| C8 | **Main menu + garage layout rework.** | The two screens Boaz named. Button size, spacing, hierarchy. | ART_DIRECTION §5 | M | TODO |
| C9 | **Mistake feedback** — off-track, wall hit, wrong way, all clearly signalled. | A player who cannot tell they made a mistake cannot improve, and blames the game. | GAME_DESIGN | S | TODO |
| C10 | **Tutorial / first-run teaching** — controls, drift, boost, objective. | Nothing currently teaches any of it. FTUE exists in V1 scope but does not teach mechanics. | GAME_DESIGN §3 | L | TODO |
| C11 | **Playable without sound.** Countdown, warnings, boost-ready must all be visible, never audio-only. | Boaz's accessibility choice, and most phone play is muted anyway. | GAME_DESIGN | S | TODO |
| C12 | **UI visual system** — font, panel art, colour/contrast rules, icon set. | "No style, no thinking, not planned." Needs a system, not a repaint. Depends on C4. | ART_DIRECTION §5 | L | TODO |

---

## 5. TRACK D — WORLD, OPPONENTS & PROGRESSION

Audit findings: bots **don't feel alive, ignore you, have no personality** · want to **pick
laps & length**, **more modes**, **in-race events** · earn **cosmetics, rating/rank, tracks** ·
world needs **more themes, landmarks, denser trackside, better layout quality**.

| # | Item | Why it matters | Governed by | Effort | Status |
|---|---|---|---|---|---|
| D1 | **Bots that react.** Defend a line, respond to a close pass, make occasional mistakes. | "They ignore you" — the grid is scenery, not competition. | GAME_DESIGN | M | TODO |
| D2 | **Rival identity.** Named rivals with driving styles and history between races. | Turns 12 identical cars into opponents you remember. Cast already exists in STORY_WORLD. | STORY_WORLD · GAME_DESIGN | M | TODO |
| D3 | **Pick laps & race length** before starting. | Phone sessions are short; a fixed length is a retention tax. | GAME_SPEC | S | TODO |
| D4 | **Rating / rank that moves** and is visible after every race. | The progression Boaz wants, and V1's stated backbone. | GAME_DESIGN §3 | M | TODO |
| D5 | **Cosmetic rewards** — liveries, colours, trails earned by playing. | Skill-fair progression that respects the no-pay-to-win law. | GAME_DESIGN | M | TODO |
| D6 | **Track unlocks.** | Gives a reason to keep going. | GAME_SPEC | S | TODO |
| D7 | **Landmarks per world** — a volcano, a bridge, a statue that makes a track recognisable. | Tracks are currently distinguishable only by palette. | LLM_3D_DIRECTOR | L | TODO |
| D8 | **Denser trackside** near the road. | The single strongest contributor to perceived speed after camera effects. | ART_DIRECTION §2 | M | TODO |
| D9 | **More modes** — time attack, ghost chase, elimination. | Ghost/telemetry system already exists and is unused for modes. | GAME_SPEC | L | TODO |
| D10 | **In-race events** — eruptions, hazards, shortcuts, so laps differ. | Must never decide the outcome. See §6. | GAME_DESIGN | M | TODO |
| D11 | **Track layout quality** — corner rhythm and flow, not just scenery. | A track that is dull to drive cannot be rescued by art. | GAME_SPEC | M | TODO |

---

## 6. FLAGGED — DESIGN CONFLICTS TO SETTLE BEFORE BUILDING

### 6.1 Catch-up boost for trailing players

**Boaz asked for:** more ways to earn boost, and a system where the last places get more
turbo time / more action.

**The conflict:** `GAME_DESIGN.md` is skill-first, and `CLAUDE.md` rule 5 forbids mechanics
that decide race outcomes for the player. A flat "last place gets more boost" is classic
rubber-banding: it hands speed to the player for being slow, which means the finishing order
is partly the system's choice, not the driver's.

**Two compliant ways to get what Boaz actually wants — an exciting, close race:**

| Option | How it works | Fairness |
|---|---|---|
| **A — Slipstream *(recommended)*** | Driving in another car's wake builds real boost charge. Being behind gives you *more opportunity* to earn, but you still have to hold the line to collect it. | ✅ Fully skill-based. Being behind is an opportunity, not a gift. Standard in real racing. |
| **B — Declared handicap mode** | An explicit, labelled assist the player opts into, never on in rated races. | ✅ Legal because it is disclosed and excluded from rating. |

**SETTLED — Boaz, 2026-08-05: agreed with the analysis, and "do not change nothing."**
No rubber-band assist, and slipstream is not being built for now either. Boost stays earned
exactly as it is today. The fairness law holds, and this row is closed — do not re-open it
without a new instruction from Boaz.

### 6.2 In-race events (D10)

Hazards and eruptions are fine as **spectacle and as a fixed, learnable part of the track**.
They must not be random and outcome-affecting — that is RNG in outcomes, also forbidden.
Rule: if it can cost you a position, it must be predictable and the same for everyone.

---

## 7. EXECUTION ORDER

Boaz chose **Art & Lighting** first. Within that, cheapest-loudest first, and every item is
checked for "already built and switched off" before anything is written.

**Batch 1 — visible in one session, all `S`:**
A1 intro helicopter → top-down overview · A2 smoke off the camera · A3 mobile shadows ·
A4 body font · B1 motion blur (wire or delete) · C1 drift rollback · C3 track selection

**Batch 2:** A5 broken pipes · A8 road surface · B2 speed screen effects · C5 UI sizing ·
C9 mistake feedback · C11 sound-free play

**Batch 3:** C4/C12 HUD layout then UI system · C6 settings · C7 results · B4/B5/B6 boost &
drift loop · C2 boost swipe

**Batch 4 (the long ones):** A6 baked lighting · A7 car body · A9 architecture · A11 night ·
D-track opponents, progression and modes

---

## 8. CHANGELOG

- **2026-08-05** — Opened. Full player-experience depth audit with Boaz (3 topics, 24
  questions, multi-select). Verdict in §0: the game is held back by missing *feedback*, not
  by one broken system — and much of that feedback may already exist and be switched off,
  the pattern `ART_UPGRADE_PLAN.md` §0 has now documented five times. Catch-up boost flagged
  against the skill-first law with two compliant alternatives (§6.1).
