# TEST_LAB.md — Racing Optimization Test Harness

**Companion to the four law docs. This file is law for how the game is MEASURED:
telemetry, automated test laps, the tuning loop, and performance testing.**
Principle: **measure, don't guess.** No physics, handling, track, or performance
change ships on feel alone — data narrows the options, then human feel picks the
winner. This harness is also how Claude Code verifies its own work with numbers.

> **For Claude Code:** Any change to car physics, handling parameters, track
> layout, or anything performance-relevant MUST run the relevant workflow in §7
> and report the before/after numbers. "It seems better" is not a result.

---

## 1. THE LAB IN ONE PICTURE

```
Player or Bot drives → TelemetryRecorder (20Hz samples) → lap file (JSON)
                                                             ↓
                    ┌─────────── ANALYSIS ───────────────────┴──────────┐
                    │ Speed trace · Delta-time vs reference · Line map  │
                    │ Input trace · Consistency stats · Perf capture    │
                    └───────────────────┬───────────────────────────────┘
                                        ↓
              Tuning verdict: keep / revert / iterate  (data first, feel final)
```
The telemetry format doubles as the **ghost format** — one recorder feeds the test
lab, ghost racing (GAME_DESIGN §3), server-side anti-cheat validation, AND ghost
cards. Build it once, use it four times.

---

## 2. TELEMETRY RECORDER

`TelemetryRecorder` samples at **20Hz** (50ms), fixed-timestep aligned:

```csharp
struct TelemetrySample {
    float t;            // seconds since lap start
    float dist;         // meters along track spline (the master X-axis)
    Vector3 pos;        // world position
    float speed;        // m/s
    float steer;        // input -1..1
    float throttle;     // 0..1
    float brake;        // 0..1
    bool  drifting;
    float latG;         // lateral acceleration
    float driftAngle;   // deg, 0 if not drifting
    int   surface;      // track / curb / offroad
}
// LapFile: samples[] + header { track, car, skinIrrelevant, params hash,
//   lapTime, sectorTimes[3], date, driver: "human" | "bot:<profile>" }
```

Rules: distance-along-spline (not time) is the master axis for all comparisons —
that's how real telemetry tools align laps ([sim telemetry basics](https://mysimrig.nl/en/blog/simracing/sim-racing-telemetry-for-beginners/)).
Every track gets 3 sectors + a distance-parameterized center spline. Recorder runs
always (ring buffer, last 5 laps) with zero-allocation sampling; full dumps only in
Test Lab mode or on ghost save. The `params hash` (hash of all car physics values)
makes every lap traceable to the exact tune that drove it.

### 2.1 LIVE DEBUG OVERLAY (the cheap half, and the half that exists)

**Honest state:** the recorder above is the target, not the present. What actually
runs today is `FeelTelemetryProbe` (`Tools ▸ Racing Project ▸ 95 · Feel Telemetry
Probe`) — a bot-driven window that dumps `rq_feel_telemetry.csv` + a summary. It
answers "what did the lap do", offline, in aggregate.

It cannot answer "what is each **wheel** doing, right now, on this bump" — and that
is the question every suspension, grip and surface tune actually asks. Hence the
overlay, which is an afternoon of work and pays for itself in the first tuning session:

**Numeric panel (per wheel, live):** ground contact yes/no · suspension compression
0–1 · slip ratio (longitudinal) · slip angle (lateral) · surface kind under the wheel
· drive torque · brake torque. **Chassis row:** speed km/h · lateral G · drift angle ·
downforce · centre-of-mass height.

**Visual debug (gizmos, editor + on-device toggle):** suspension raycasts drawn at
their real length · force arrows at each contact point · wheel colour-coded by slip
(green grip → orange sliding, ART_DIRECTION palette) · contact points · a centre-of-mass
marker. A wheel silently losing contact over a crest is invisible in a CSV and obvious
in one frame of gizmos.

Rules: overlay is **off by default and allocation-free when off** (§6 zero-alloc law
applies — a debug view that costs frames corrupts the perf lap it sits next to), and
it reads the same values the physics uses, never a parallel copy.

---

## 3. ANALYSIS VIEWS (the four that matter)

Generated as an HTML report (charts follow ART_DIRECTION palette) per session:

1. **Speed trace** — speed vs distance, two laps overlaid. The single most useful
   racing chart: shows braking points, apex speeds, exit acceleration
   ([how to read it](https://www.tracktitan.io/post/how-to-analyse-telemetry-for-sim-racing)).
2. **Delta-time** — cumulative time gained/lost vs a reference lap, per meter.
   Instantly answers *where* a lap wins or loses (the MoTeC-style delta
   [analysis](https://coachdaveacademy.com/tutorials/how-to-use-motec-data-in-iracing/)).
3. **Line map** — top-down track with the driven line, colored by speed
   (slow=Asphalt Indigo → fast=Ignition Orange). Two laps = two lines overlaid.
4. **Input trace** — steer/throttle/brake vs distance. Shows *why* the speed trace
   looks how it looks (late braking, throttle stabs, steering corrections).

Plus a **consistency panel**: lap-time distribution over N laps (mean, σ, best),
sector deltas, off-track count, drift time %. σ matters as much as the best lap —
a fun car is a *consistent* car.

---

## 4. THE BOT DRIVER (repeatable laps on demand)

A deterministic script-driven driver — not ML — that follows the track spline with
tunable profiles ([virtual players concept](https://unity.com/blog/games/automate-your-playtesting-create-virtual-players-for-game-simulation)):

- **Profiles:** `bot:clean` (center-line, 85% limits — the regression baseline),
  `bot:fast` (racing line, late braking, drifts corners — the benchmark),
  `bot:sloppy` (adds steering noise ±10%, early/late inputs — the average-player
  proxy for difficulty checks).
- **Determinism requirements (hard):** all physics in FixedUpdate at locked
  timestep (0.02s); bot reads state and writes inputs only on fixed ticks; no
  Time.deltaTime in physics; seeded noise for `sloppy`. Same build + same profile
  + same tune = same lap, bit-for-bit. If determinism breaks, the lab is blind —
  fix that first.
- **Runner:** headless/editor batch mode: `RunLaps(track, car, profile, n)` →
  n lap files + summary JSON. 10 laps is the standard sample.

---

## 5. THE TUNING LOOP (handling optimization)

All car physics values live in one `CarTune` ScriptableObject (grip, drift
friction, steering response curve, accel curve, boost force, downforce, mass...).
Never tune magic numbers scattered in code.

**Sweep harness:** `Sweep(param, min, max, steps)` → for each value: bot:fast ×10
laps + bot:sloppy ×10 laps → table:

| param value | best lap | mean | σ | off-tracks | drift % | time to 100 |
|---|---|---|---|---|---|---|

**Reading the table (the arcade-feel targets):**
- `bot:fast` lap time = skill ceiling health — faster with clean inputs is good.
- `bot:sloppy` off-tracks = frustration proxy — if sloppy can't stay on, casuals can't either (GAME_DESIGN §2 flow).
- The sweet spot: fast-vs-sloppy lap gap of **8–12%** — big enough that skill wins
  (GAME_DESIGN §1), small enough that beginners aren't humiliated.
- σ > 1.5% of lap time for `bot:clean` = the car is twitchy/unpredictable → grip or
  steering response problem.

**Then feel check (data never fully replaces hands):** human drives the top 2–3
candidate tunes blind (no labels), picks by feel, one more sweep around the winner.
Every adopted tune gets its sweep table committed next to the `CarTune` asset.

---

## 6. PERFORMANCE LAB

Budgets (mid-range Android phone, the honest target — not your dev machine):
- **60 fps sustained** = 16.6ms frame: ~8ms render / ~4ms scripts / ~2ms physics / 2.6ms headroom
- Draw calls ≤ 150 in race · tris on screen ≤ 300k · particles ≤ 500 (ART_DIRECTION §4)
- Memory ≤ 1GB · battery: ≤ 20% drain per 30 min racing · thermal: no throttle in 15 min

**Automated perf lap:** bot:fast drives 3 laps with profiler capture → report:
avg/1% low fps, frame-time spikes >33ms (with track position — spikes at the same
`dist` every lap = something on that section is broken), draw calls, GC allocs per
frame (target: **zero** during racing — pool everything). Run on every track after
any art/VFX/track change; compare vs. committed baseline; >5% regression = fix
before merge ([Unity Test Framework](https://unity.com/how-to/automated-tests-unity-test-framework)
runs these as play-mode tests in CI/batch mode).

---

## 7. WORKFLOWS (run these, report numbers)

**A. Physics/handling change:** record baseline (bot:fast + bot:sloppy ×10 on 2
tracks) → apply change → rerun → compare tables + speed traces → keep only if it
moves toward §5 targets → human feel check → commit tune + tables.

**B. New/edited track:** bot:clean must complete 10/10 laps (drivability) →
bot:fast establishes reference lap + sectors → check fast-vs-sloppy gap in 8–12%
band → line map review: does the fast line use the risk/reward routes as designed
(GAME_DESIGN §1)? → perf lap vs budgets → commit reference lap as the track's
baseline ghost.

**C. Perf-relevant change (art, VFX, post, UI):** perf lap before/after on the
heaviest track → §6 budgets hold? → if a spike appears, bisect by toggling the
change → report deltas.

**D. Difficulty/AI ghost calibration:** run all bot profiles → their lap times
seed the ghost-difficulty ladder for new-player protection (GAME_DESIGN §3) →
verify target ~50% win rate vs. bot:sloppy times for placement races.

---

## 7.5 THE BLIND TEST (does the car actually feel like what it claims to be?)

Every number in this document measures whether the car does what we told it to.
None of them measures whether a **player can tell**. That gap is where a physics
change can pass every sweep and still change nothing anybody notices.

**The test.** Hand the phone to someone who has not seen the settings. They drive
one car, unlabelled. Within **10 seconds** they must be able to say which
category it is — the heavy technical one, the top-speed one, the balanced one —
from the feel alone. No HUD, no name, no engine note as a hint.

**Pass:** ≥4 of 5 testers name it correctly, first guess.
**Fail:** the categories are numbers on paper, not experiences. Widen the DNA
that separates them (suspension travel, grip curve shape, torque delivery) rather
than the top-speed figure — speed is the one thing every category has.

**Why it earns a place here:** it is cheap, it is unarguable, and it fails loudly.
A sweep table can tell you a change landed; only a stranger can tell you it
matters. Adopted 2026-08-13 from an external pipeline document Boaz brought in —
most of that document was written for desktop hardware and did not survive
contact with our budgets, but this one criterion was better than anything we had.

---

## 8. THE FINAL CHECK

1. **Determinism** — same tune + profile + track = identical lap file hash?
2. **Coverage** — does every physics/track/perf change in this session have before/after numbers?
3. **Alignment** — all comparisons on distance-axis, sectors consistent?
4. **Gap band** — fast-vs-sloppy lap gap still 8–12% after the change?
5. **Zero-alloc** — no GC allocations during a race lap?
6. **Budgets** — §6 numbers green on the heaviest track?
7. **Feel signoff** — did a human drive the winning tune before commit?
7b. **Blind test** — §7.5, if this change touched what separates one car category
   from another. A category nobody can name by feel is not a category.
8. **Traceability** — lap files carry the correct `params hash`; sweep tables committed?

**CLAUDE.md row to add:**
`| TEST_LAB.md | How the game is MEASURED: telemetry format, bot driver, tuning sweeps, perf budgets, verification workflows | any physics/handling/track change, VFX or art perf impact, ghost/difficulty calibration |`

---

*Sources & further reading: [Sim racing telemetry for beginners (MySimRig)](https://mysimrig.nl/en/blog/simracing/sim-racing-telemetry-for-beginners/) ·
[How to analyse telemetry (Track Titan)](https://www.tracktitan.io/post/how-to-analyse-telemetry-for-sim-racing) ·
[MoTeC delta analysis (Coach Dave Academy)](https://coachdaveacademy.com/tutorials/how-to-use-motec-data-in-iracing/) ·
[Virtual players for automated playtesting (Unity)](https://unity.com/blog/games/automate-your-playtesting-create-virtual-players-for-game-simulation) ·
[Automated tests with Unity Test Framework (Unity)](https://unity.com/how-to/automated-tests-unity-test-framework)*
