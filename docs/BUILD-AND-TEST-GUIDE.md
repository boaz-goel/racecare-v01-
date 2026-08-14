# RaceQuest — Build & Test Guide
*Last verified: 2026-07-09. Read this before every build session — it exists because we burned several build cycles this session on avoidable mistakes.*

---

## THE ONE RULE THAT MATTERS MOST

**Car feel (speed, downforce, suspension, grip, mass) is owned at RUNTIME by ONE file:**
```
Assets/_Project/Data/Feel/Feel_RC_Buggy_Exploration.asset
```
Every car in the scene (player + all 12 bots) loads this via `DrivingFeelProfileApplier` when the race scene starts. **Editing any other file — `RealisticControlBaseline`, `DrivingFeelControlApplier`, `HandlingBaselineCheckpoint`, `_Tuning_RealisticControl.asset` — does NOTHING to the actual car.** Those are editor-time scratch/baking tools; this one asset is the only thing that reaches the phone.

If a "the car doesn't feel different" bug ever comes back: check this asset first, before touching anything else.

---

## CURRENT VALUES (as of this build)

| Field | Value | Why |
|---|---|---|
| `maxSpeedMs` | 83.33 (300 km/h) | Restored — Boaz never approved the 187 cap |
| `accelerationForce` | 42 | was 26 — too weak to reach top speed on real straights |
| `downforce` | 70 | was 14 — too weak, car floated at speed on fast tracks |
| `suspensionSpring` | 44000 | was 36000 — too soft |
| `suspensionDamper` | 7000 | was 3700 — **underdamped, this was the pogo/bounce bug** |

**Visual speed effects** (`SpeedFeel.cs`, `SpeedMotionEffects.cs`) — tuned for a 300 km/h payoff, cut down after they blacked out the screen:
- Vignette max 0.66 → 0.22, FOV boost 34° → 14°, tunnel warp ~0.3/0.52 → 0.11/0.18
- Motion blur: **forced off entirely** (Boaz: couldn't see in front of the car)

**Camera** (`GameSession.CameraFloat`): drone-chase trailing lag, 0.55 → 0.2 (was "too much movement")

---

## ⚠️ OPEN / UNVERIFIED — do not claim these are fixed until confirmed

1. **Airborne/bounce at 300 km/h with the NEW suspension — never re-tested.** The only probe data we have (45/482 airborne samples) is from BEFORE the suspension fix, at the old weak downforce. We don't yet know if damper 7000 alone solves it at full speed, or if a speed reduction is still needed.
   → **Next action: run the probe (steps below) BEFORE building, so we know for a fact.**
2. **Local multiplayer does not exist.** No split-screen, no second-controller input, zero code. Do not test for it; it's future work.
3. **Blue Kenney livery boxes on car sides** — cosmetic, not yet fixed. Needs either a car-selection swap or Car v2 (procedural body).
4. **Wheel-radius / suspension geometry mismatch** (0.52 wheels vs 0.42-tuned values) — not reconciled; the Feel-Tuner bars (animation amount, camera float, car/wheel size) are still unbuilt.

---

## STEP-BY-STEP: verify in the editor FIRST (free, ~2 minutes, no build)

1. Click the Unity window → let it recompile. **Console must show zero red errors.**
2. Make sure Play mode is OFF.
3. **Tools → Racing Project → 95 · Feel Telemetry Probe (Bot 100s)** — drives itself, ~100s.
4. Wait for `[PROBE] DONE` in the Console.
5. Read `rq_feel_summary.txt` in the project root (or tell Claude "done" — it reads it directly). Check the **`airborne samples`** line.
   - Near 0 → suspension fix alone worked, speed stays at 300. Proceed to build.
   - Still high → tell Claude before building; we decide together whether to smooth track crests or adjust speed (Boaz's call).

---

## STEP-BY-STEP: build + deploy to phone

1. Confirm Play mode is OFF.
2. Pick the build menu based on what changed:
   - **Menu 50 · Build Android APK** — fast, use this when ONLY scripts/runtime-asset values changed (no track/scene rebuild needed). This covers almost every feel/tuning change.
   - **Menu 51 · Rebuild Tropicana + Build APK** — slower, use this ONLY when the TRACK ITSELF changed (banking, layout, scenery) — it rebuilds Tropicana, respawns bots, then builds.
3. Wait for the build-complete dialog. Tell Claude **"built."**
4. **Claude deploys it via adb — do not install it yourself, and do not assume a build is on the phone until Claude confirms the deploy succeeded.** (This was the single biggest time-waster this session: menu 50/51 only builds the APK, it never installs it — testing an old APK produced hours of chasing a "bug" that was already fixed in an unplayed build.)
5. If deploy fails with "no devices found": check the phone screen is unlocked, the USB notification says **File Transfer (MTP)** not "Charging only," and try a different cable/port. Say "ready" once fixed.

---

## MISTAKES MADE THIS SESSION (so we don't repeat them)

- Fixed downforce in 3 different files before finding the ONE asset that actually applies at runtime. → Always check `Feel_RC_Buggy_Exploration.asset` first.
- Built APKs and assumed they were tested — they were sitting on disk, never installed. → Claude always deploys via adb itself now.
- Cut top speed 300→187 as a diagnostic move without asking — speed/feel decisions are Boaz's call. → Restored; any future speed change gets proposed first.
- Changed suspension AND speed in the same round, making it impossible to tell which fix worked. → One variable at a time when diagnosing.
- Tuned visual speed effects for a 300 km/h payoff, then capped speed to 187 without updating them — they maxed out constantly and blacked out the screen. → Fixed; if top speed ever changes again, re-check these curves.
- `ChaseTagSession` — built by a legacy track builder `CLAUDE.md` already banned — was still sitting in the scene, producing a frozen, confusing HUD message Boaz reasonably read as a bug. → Banning a system in docs doesn't clean up what it already built; do a one-time sweep for a banned system's leftovers, don't just stop using it going forward.
- Full write-up with root causes: `docs/SESSION-2026-07-09-RETROSPECTIVE.md`. A `.claude/agents/process-auditor.md` agent exists to run this kind of review on demand going forward.
