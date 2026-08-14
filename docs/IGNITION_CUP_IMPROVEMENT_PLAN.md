# Ignition Cup — Improvement Plan

**What a full bot-driven championship taught us about the game.** Built from the
first end-to-end Ignition Cup runs (X-10 autopilot, 13-car grid, 4 venues,
headless batch Unity, 2026-07-26). Everything here is measured, not guessed
(TEST_LAB law): six runs, one 5-hour soak, per-round CSV telemetry, and the
forensic log lines quoted below.

> Companion docs: `IGNITION_CUP_SCENARIO_GUIDE.md` (how to run the cup) ·
> TEST_LAB.md (measurement law) · GAME_SPEC.md §5 (phase gates).

---

## 1. What the tournament measured

| Run | Outcome | The lesson it produced |
|---|---|---|
| 1–3 | Race never finished — cars beached on grass at ~5–25 km/h | Baked grid sat **1.7 km off the track**: a stray `GEO_Track_Custom_Lap` waypoints object survived scene baking, so the grid was placed against the wrong spline (§2-F1). Marshal rescue system born here (§2-F3) |
| 4 | X-10 rescued onto the real line, raced P1 at 190–226 km/h, but laps never registered | X-10 was lapping the *stray* track — its path, the rescue line, and the checkpoints belonged to three different topologies (§2-F1) |
| 5 | **Round 1 completed and recorded** (table below), then round 2 ran a **5-hour "lap 1"** at full race pace | Checkpoint gates too small for the ace line: laps registered only every 2–3 circuits on Static Alley and **never** on Vulture Pass (§2-F2) |
| 6 | Rerun with widened gates — final data | Gate fix validation + the championship standings (§4) |

### Round 1, Static Alley (run 5) — the first recorded cup race

| Pos | Racer | Points | Notes |
|---|---|---|---|
| P1 | YOU (X-10 PILOT) | 25 | best lap 150.48s · race 887.5s · laps 292.1 / 150.5 / 444.9 |
| P2 | Bo Willems | 18 | midfield tier — start chaos shuffled the field |
| P3 | Sable Cruz | 15 | chaser tier overperforming |
| P4 | T-BONE | 12 | |
| P5 | "Granny" Okafor | 10 | ace tier, caught in traffic |
| P6 | X-10 (rival) | 8 | ace tier, caught in traffic |
| P7 | Rex Marlow | 6 | |
| P8 | Dana "Apex" Ruiz | 4 | ace tier, buried — see F4 |
| P9 | Juno Vale | 2 | |
| P10 | Petra Stahl | 1 | |
| P11–13 | Twitch Ramos · Milo Beck · Lap-One Lonnie | 0 | backmarkers where expected |

**Read of the table:** the winner's lap spread (292 → 150 → 445s vs a ~75s clean
circuit) is not driving variance — it is gate-registration variance (F2). And
the ace-tier bots finishing P5/P6/P8 behind two midfielders is turn-1 pileup
survivorship, not pace (F4). Both are now fixes, not mysteries.

---

## 2. Findings → actions (priority order)

### F1 — One scene, one topology must be ENFORCED, not assumed  · **fixed this session**
A stray track (generated-FBX lap) survived in the ship scene; every consumer
that calls `FindFirstObjectByType<TrackPathWaypoints>()` (grid builder, bot
paths, rescue, ranking) silently bound to an arbitrary one of two splines. Cost:
three dead runs and a 40-minute diagnosis.
- ✅ `TournamentSceneBaker` now destroys every `TrackPathWaypoints` root except
  the freshly built one before spawning the grid.
- ▢ **Next:** move that purge into `BotGridBuilder.Spawn()` itself + add a
  play-mode assert (`FindObjectsByType<TrackPathWaypoints>().Length == 1`) so
  ANY future scene work fails loudly instead of racing on the wrong spline.

### F2 — Checkpoint gates must cover the real driving envelope · **fixed this session**
Gates were road+2m wide, 4m tall, 3m deep. The perfect-line bot cuts up to
~11m inside the centerline and crests lift the car; result: laps registered
every 2–3 circuits (Static Alley) or never (Vulture Pass — one 18,000-second
"lap"). Human players drifting wide would hit the same wall of silence.
- ✅ Gates now road+26m wide, 14m tall, 8m deep (invisible triggers — free).
- ▢ **Next:** TEST_LAB workflow B gains a step: *bot:fast must register 10/10
  laps* — not just complete the circuit — before a track counts as done.
  Registration is part of drivability.

### F3 — Races need a marshal · **built this session**
A beached car (upright, one wheel airborne, full throttle) triggers neither the
flip nor the fall auto-rescue, and a turn-1 pileup can beach half the grid with
no recovery path — a permanent deadlock in bot races and a rage-quit in human
ones. `TournamentDirector.MarshalScan` now rescues ANY car with <60m net
movement in 12s (18 km/h average — no legitimate racing moment is slower)
via the standard nearest-waypoint rescue. Player only under autopilot; humans
keep R.
- ▢ **Next:** promote the marshal out of the cup into every race mode (it
  lives in `TournamentDirector` today), and log rescue counts per round as a
  track-quality metric — a track that needs many rescues has a layout problem.

### F4 — Standing starts produce pileups that erase the skill ladder
13 cars, two-wide, 7m rows, into a walled city funnel: the ace tier finished
P5/P6/P8 — grid position and collision luck beat tier pace. GAME_DESIGN's law
is "only skill wins"; today's turn 1 is a lottery.
- ▢ Widen row spacing (7m → 12m) + single-file top 6 on tight tracks.
- ▢ Ghost-through-collisions for the first 3 seconds after green (arcade-
  standard, invisible, kills the lottery without touching handling).
- ▢ Measure: rerun the cup after each change; the cup standings should
  converge toward tier order (ace > midfield > chaser > backmarker) with
  the player's skill as the only wildcard.

### F5 — Lap-time telemetry needs a per-car recorder to grade BOTS
The cup CSV records the player's laps only (LapTracker is player-gated); bot
rows carry position and points but no times, so tier calibration (TEST_LAB §7D)
still can't verify "fast-vs-sloppy gap 8–12%".
- ▢ Give every car a lightweight lap clock keyed on the (now reliable) finish
  gate; append per-bot best laps to the round CSV. Then the difficulty ladder
  can be tuned from a single cup run.

### F6 — The editor is not an automation surface; batch mode is · **process, adopted**
The live editor froze hard for 40+ minutes (suspect: the Ignition AI panel's
blocking LLM call), swallowed keystrokes into a floating panel, and stalls its
update loop when unfocused (bridge requests "expire in queue"). Every reliable
result this session came from `-batchmode -executeMethod` with `-logFile` +
log-tail monitoring. Recorded in project memory; the run-racequest skill should
gain a `batch <Class.Method>` command so this is one line next time.

### F7 — Scene-load turnaround dominates cup wall-clock
A 4-round headless cup spends minutes in scene loads/domain init between
rounds. Fine for soak tests; for CI-grade regression (10 laps × 4 tracks per
TEST_LAB) budget ~45–60 min per full pass, or run tracks in parallel worktrees.

---

## 3. Player-experience improvements shipped with the cup

- **Championship standings table** (POS · RACER · ROUND · TOTAL) after every
  round, player row highlighted, transparent F1 points — GAME_DESIGN §"trust
  test" satisfied: the math is visible.
- **Winning cutscene**: rising fireworks orbit + gold title card + final
  classification ("Four tracks. One name on the cup.") — tap to skip, camera
  always restored.
- **Named rivals everywhere** (`RacerIdentity`): standings read "Bo Willems",
  never "RACER 7"; the round winner speaks their persona line on the results
  table.
- **Cup resume**: quit mid-championship, the menu button reads
  "CUP — ROUND N/4" and picks up where you left off.
- **X-10 autopilot** (settings toggle): the game can demo itself, soak-test a
  build overnight, or hold a LAN seat hands-free.

## 4. Final championship data — run 6 (wide gates, 2026-07-26 07:09–07:27)

**Champion: YOU (X-10 PILOT) — 86 points.** Full four-round cup, every lap
registered first pass, zero marshal deadlocks. Raw rows in
`rq_tournament_report.csv`.

### Final classification

| Pos | Racer | R1 Static Alley | R2 Vulture Pass | R3 Driftwood Bay | R4 Tropicana | **Total** |
|---|---|---|---|---|---|---|
| 1 | **YOU (X-10 PILOT)** | 25 (P1) | 25 (P1) | 18 (P2) | 18 (P2) | **86** |
| 2 | X-10 | 12 | 15 | 25 (P1) | 15 | **67** |
| 3 | Dana "Apex" Ruiz | 15 | 18 | 15 | 12 | **60** |
| 4 | "Granny" Okafor | 18 | 12 | 2 | 25 (P1) | **57** |
| 5 | Bo Willems | 8 | 10 | 12 | 10 | **40** |
| 6 | T-BONE | 10 | 8 | 6 | 6 | **30** |
| 7 | Rex Marlow | 6 | 4 | 10 | 8 | **28** |
| 8 | Sable Cruz | 4 | 6 | 8 | 4 | **22** |
| 9 | Juno Vale | 2 | 2 | 4 | 2 | **10** |
| 10 | Petra Stahl | 1 | 1 | 1 | 1 | **4** |
| 11–13 | Twitch Ramos · Milo Beck · Lap-One Lonnie | 0 | 0 | 0 | 0 | **0** |

The table reads exactly as the tier design intends: aces P1–P4, midfield
P5–P8, chasers P9–P10, backmarkers last — with two genuine narrative beats
(rival X-10 stealing Driftwood Bay; Granny Okafor winning the mountain finale,
true to her "terrifying final lap" persona). Compare run 5's chaos table (§1):
the start-order lottery is measurably reduced, though F4 remains open.

### Pilot lap metrics per venue (TEST_LAB consistency panel)

| Venue | Best lap | Laps | Mean | σ | σ % | Race time |
|---|---|---|---|---|---|---|
| Static Alley | 72.14s | 72.14 / 73.09 / 73.10 | 72.78s | 0.45s | 0.62% | 218.4s |
| Vulture Pass | 87.62s | 87.62 / 88.03 / 88.22 | 87.96s | 0.25s | 0.29% | 263.9s |
| Driftwood Bay | 77.97s | 77.97 / 78.48 / 78.40 | 78.28s | 0.23s | 0.29% | 234.9s |
| Tropicana Downhill | 102.98s | 102.98 / 103.55 / 103.42 | 103.32s | 0.24s | 0.23% | 310.0s |

- Every venue's σ is far under the 1.5% "twitchy car" threshold (TEST_LAB §5)
  — the tune is stable and the bot deterministic enough for regression use.
- **F8 (new): lap-length targets.** GAME_SPEC §4 wants 45–75s laps for top
  bots. Static Alley (72s) fits; Driftwood (78s) grazes; Vulture Pass (88s)
  and Tropicana (103s) are over target — candidates for shortcuts/route
  trims, or accept longer laps and cut the finale to 2 laps to keep full-race
  time near the 60–120s×3 envelope.
- These four reference laps are now the tracks' baseline ghosts-in-waiting
  (workflow B): commit this table with the tune hash when the CarTune
  stabilizes.

## 5. How to use this plan

Work the ▢ boxes top-down (F1/F2 hardening → F4 start-chaos → F5 bot lap
clocks). After each change, **rerun the cup via
`Tools/Racing Project/70 Diagnostics/57 · Run Ignition Cup (X-10 Autopilot)`**
and diff the new CSV against this document's tables — the cup is now the
project's end-to-end regression harness: it exercises menu→race→result→next
across four tracks, the full bot field, points, persistence, and the cutscene
in one unattended pass.
