# RaceQuest — Game Design Document
**Status:** Vision / pre-production spec — captures decisions from a voice brainstorm (2026-07-09), not yet implemented in code.
**Scope note:** the current build (see `CLAUDE.md`) is **Phase 0: one car, one track**. Everything below describes the target multi-vehicle platform this project is working toward. Treat this as the destination, not today's state — cross-check against `docs/roadmap.md`'s phase gates before building any of it.

---

## 0. The core idea

Every vehicle gets **one primary goal that fits how it naturally moves**, plus a smaller competitive racing layer so there's always a head-to-head thrill:

| Vehicle | Primary goal | Why it fits |
|---|---|---|
| **Car** (RaceQuest) | Cross the finish line first | Speed + precision is the car's natural strength |
| **Helicopter** | Collect the most coins/items in a time limit | Hover + vertical access — reaching awkward spots is its strength |
| **Airplane** (WWI-style biplane, small, propeller, scarf-in-the-wind) | Hit the most checkpoints/rings in a time limit | Sweeping flight, can't stop-start, rewards smooth flowing lines |
| **Downhill sled/gyro** | Maximize distance/survival | Momentum and control without power |

**Every game mode still keeps a minor competitive-race layer** (e.g. the airplane can also race to be first through the final gate, for a smaller bonus) — the primary goal defines identity, the secondary layer keeps rivalry alive.

**Design pillar (locked, matches `docs/business-plan.md`):** skill-only, no pay-to-win. No stat upgrades from grinding — cars/vehicles differ in *feel* and *personality* (twitchy vs. planted, wild vs. forgiving), never in raw performance ceiling. Mastery of a vehicle's character is the progression, not gear.

---

## 1. Game Modes (detailed)

### Mode 1 — Racing (car, primary: finish first)
- **Primary:** 1st place = 100 pts, 2nd = 80, 3rd = 60
- **Secondary:** checkpoint hit = 10 pts each; coin = 5 pts each; flag capture = 25 pts each
- Race ends when the first player crosses the finish line, triggering a **12-second grace period** — everyone else keeps scoring during that window, then the race ends for all. This is the mechanic that keeps a trailing "collector" strategy alive against a pure racer.

### Mode 2 — Collector (helicopter, primary: most coins)
- **Primary:** 10 pts per coin (no hard cap — density and time limit balance it)
- **Secondary:** finish-line bonus = 50 pts (one-time, optional); checkpoint = 5 pts; flag capture = 25 pts
- Ends when the first player crosses the finish line OR after a fixed time limit, whichever comes first — same 12s grace period applies.

### Mode 3 — Capture the Flag (any vehicle, primary: most flag returns)
- **Primary:** 50 pts per successful carry-to-base
- **Secondary:** coin = 5 pts; checkpoint = 10 pts
- Flag carrier moves ~20% slower (balance penalty). Getting hit drops the flag; anyone can pick it up. Not team-based — individual competition. Ends at a time limit or a point threshold, with grace period.

### Mode 4 — Checkpoint Race (airplane, primary: fastest full sequence)
- **Primary:** time-based, scaled (e.g. 1st time = 200 pts, 2nd = 150, 3rd = 100)
- **Secondary:** coin = 5 pts each along the route
- Checkpoints must be hit **in order** — out-of-order hits don't count, must backtrack. This is the airplane's home mode.

---

## 2. Tournament structure

- **Group size:** 4 players (local multiplayer, friends)
- **Format:** 4 races, one per mode (Racing → Collector → Flag → Checkpoint), points **accumulate** across all four — no reset between races
- **Winner:** highest total after all 4 races. This deliberately means **the tournament winner doesn't have to win any single race** — consistent all-round performance beats one-trick dominance. (Verified on paper with test scenarios — see §5.)
- **Tie-breaking:** most individual race wins → fastest single racing lap → declared co-winners
- **Grace period (12s)** applies at the end of every race, not just Racing — it's the mechanic that keeps 2nd/3rd/4th place meaningfully competitive all the way to the end, which was an explicit design goal ("nobody should feel out of it").

---

## 3. Topography design rules

These are the **reusable, permanent rules** — not per-map content:

1. **Technical terrain beats pure speed.** Favor uphill/downhill, tight drift corners, narrow technical sections over long straights. A twisty technical section rewards the *better driver*, not just the faster car — this directly serves the skill-only pillar.
2. **Never place a scoring element on the optimal racing line.** Coins/checkpoints/flags must cost the player something (time, control, risk) to collect — otherwise there's no decision, just a solved line. Rule of thumb: reaching it should cost roughly half a second to a second, not zero and not five.
3. **Risk tiers.** Spread collectibles across three tiers so every skill level has an option:
   - *Safe* — near the line, small reward, near-zero cost
   - *Medium* — a real detour, moderate reward
   - *Hero* — far off-line, high reward, high risk — the play that wins or loses a race
   Tune the exact placement live via remote config after playtesting, not by guessing on paper.
4. **Vertical variety, one map serves every vehicle.** A landscape that thrills a car (ground-level flow) can bore a helicopter (needs height/canyons/towers to weave through) or an airplane (needs sky corridors with altitude variation). Design terrain in layers: base landscape → race paths → technical/vertical challenges, so all vehicles find something interesting in the same map.
5. **One signature challenge per map, not just different scenery.** Two helicopter maps shouldn't just look different — one should be about verticality (tall towers, climbing), another about precision (a narrow canyon), another about route-planning under time pressure (wide open, coins spread out). Different question of skill per map, same vehicle.

*(Detailed per-map interaction spec — exact plane size vs. ring size, pass-through vs. touch rules, simultaneous-collection rules, player-vs-player collision rules — is flagged as a separate, not-yet-written document. Do not assume answers to those questions; they need their own spec pass before implementation.)*

---

## 4. Bot AI difficulty tiers

| Tier | Behavior |
|---|---|
| **Bronze** | Drives straight to the primary objective, ignores secondary objectives, no strategy. Always placeable last — a safe first opponent. |
| **Silver** | Pursues the primary objective with reasonable routing, grabs secondary objectives opportunistically. Competitive but beatable. |
| **Gold** | Adapts strategy mid-race based on the standings (if leading, diversifies for points; if trailing, focuses the primary goal); reads/predicts opponent movement. Meant to be genuinely challenging. |

Solo-testing plan (do this before any multiplayer work): play each mode against increasing bot tiers (Bronze → Silver → Gold, then 4-player all-Gold tournament) and verify the balance holds — see test scenarios below.

---

## 5. Balance verification (worked examples)

These are the paper calculations used to sanity-check the scoring before writing any code — re-verify with real playtesting once built, these are not guarantees:

**Racing: pure racer vs. collector**
- Player A: 1st place (100) + 2 coins (10) = 110
- Player B: 3rd place (60) + 15 coins (75) = **135 — collector wins despite finishing 3rd.** This is intentional and is the core tension the design is built around.

**Full 4-race tournament** (worked example): a "specialist" who dominates one mode can lose the tournament to an "all-rounder" who's merely competitive in all four. Confirms the accumulation format rewards consistency over one-trick dominance, as intended.

**Balance checklist to verify once built:**
- [ ] In Racing, a pure collector beats a pure racer a meaningful fraction of the time (not never, not always)
- [ ] No single strategy dominates all four modes
- [ ] The grace period produces a come-from-behind win in a meaningful fraction of matches
- [ ] Bots of the same tier play *differently* depending on mode, not just a copy-pasted behavior

---

## 6. Known UX gaps to fix (flagged during playtesting)

- **Off-track recovery:** currently, if a player drives off the road there's no way back — this needs a rescue system (auto-reposition onto the track after ~2s off-road, facing the correct direction) plus a wrong-way indicator arrow. Called out as the single most impactful accessibility fix — testers were getting lost and losing interest specifically because of this.
- **Onboarding:** new players don't discover drifting/the core skill loop on their own — the fun is real but invisible to a first-time player. Needs a first-track experience that teaches the core mechanic through play (a followable line, an immediate positive payoff for the first correct drift), not text/tutorials.
- **Visual/tonal identity as an onboarding tool:** a charming, characterful, slightly retro "toy world" tone (the WWI biplane with the scarf, a chunky toy-like helicopter, a cheeky RC-car-styled racer) was proposed specifically because charm buys patience — players forgive a learning curve in a world that delights them first. This is provisional, not locked — flagged for the presentation/UI spec below.

---

## 7. Implementation order (once this moves from vision to build)

Build in this order, one small testable slice at a time — never combine slices, never skip ahead:

1. Single checkpoint trigger (awards points, logs to console)
2. Coin pickup (awards points, disappears)
3. Finish-line trigger + 12s grace period countdown
4. Score aggregation + display
5. Flag spawn/carry/drop/capture mechanic
6. Bronze bot (simplest: drive to objective, ignore everything else)
7. Silver bot
8. Gold bot
9. Mode switching (toggle which objectives are active — Racing/Collector/Flag/Checkpoint from one shared system)
10. Multi-player score tracking (2-4 simultaneous)
11. Tournament point accumulation across 4 races + final leaderboard

Each slice needs its own explicit "done" test before moving to the next — this ordering exists specifically to prevent architecture drift from vague, oversized handoffs.

---

## 8. Explicitly NOT covered here (still open)

- **Topography/interaction detail spec** — exact sizes, tolerances, and collision rules for rings/checkpoints per vehicle (§3 note above)
- **Car-feel / vehicle-personality spec** — how each vehicle's handling differs while staying performance-equal
- **Presentation & UI spec** — typography, color language beyond the black+red HUD already in code, audio direction, leaderboard/menu design, the "premium frame, joyful heart" tone question (sleek-minimal vs. loud-arcade — undecided, needs a direct answer)
- **Monetization: one-time purchase vs. cosmetic microtransactions** — undecided; leaning one-time-purchase for simplicity given solo-dev constraints, cosmetic economy deferred. See `docs/business-plan.md` for the existing cosmetic-monetization framework this would extend.
- **Marketing / audience-data agent** — an idea to build a social-media-monitoring agent to find and understand the target audience; not scoped at all yet.

These are real, acknowledged gaps — not accidentally dropped. Pick them up as separate spec documents when ready, following the same "small ordered slices, zero ambiguity" discipline used here.
