# RETROSPECTIVE — what this project keeps getting wrong, and why

**Written 2026-08-06**, from one long session's evidence. Not opinion — every claim below
names the bug that proves it.

---

## 1. THE ONE PATTERN

`ART_UPGRADE_PLAN.md` §0 already named it before this session started: **things get built,
then silently disabled, and nobody notices.** It listed four cases. This session found six
more, so the tally is now **ten**:

| # | What was built | What actually happened | How it hid |
|---|---|---|---|
| 1 | `rq_font.ttf` | Unity default Arial | loader commented out |
| 2 | 125 generated textures | nothing referenced them | no consumer |
| 3 | 30 audio files inc. announcer VO | code-synthesised tones | `??` fallback, wrong folder |
| 4 | Intro cinematic | never played | `Awake()` called `Finish()` |
| 5 | **Driving itself** | car ignored all input at 60fps | start gate waited on a preview card that never existed |
| 6 | `TrackV2Setup.cs` | Unity discarded the file | `.meta` GUID hand-typed, not hex — and it hid a script that does not compile |
| 7 | `additive` blending on VFX | no-op | property set on a shader that has no such property |
| 8 | Bloom on elemental VFX | never triggered | colours LDR-clamped below the bloom threshold |
| 9 | Cloud drift | **corrupted all 7 scenes** | world-space rotation of non-uniform scale compounded to 3.6e17 |
| 10 | Road under water | a whole sector undrivable | no rule said water must clear the road |

Ten instances is not bad luck. It is a **property of how the project is built.**

---

## 2. THE FOUR ROOT CAUSES

### 2.1 Fallbacks are silent, so failure looks like success

Every subsystem degrades gracefully: a missing texture becomes a procedural blob, a
missing component is skipped, a missing asset falls back to a synthesised one. The game
therefore **always runs**, and a broken feature is indistinguishable from a working one.

Graceful degradation is correct for shipped software and actively harmful during
development. It converts loud failures into invisible ones.

**Fix:** the rule `ART_UPGRADE_PLAN` already proposes — *a fallback must be loud*. Warn on
every substitution in development builds, and fail the build when an expected asset is
missing. Items 1, 2, 3 and 7 would all have surfaced on day one.

### 2.2 Changes were verified; outcomes were not

This is the big one, and it is mine as much as the project's.

- I clamped the smoke and reported it fixed. I had clamped **one of six** particle systems.
- I wired the ComfyUI sprites and said they were "the first real consumer of that art". They
  looked worse than the placeholder; I had not rendered them.
- I added wheel-track wear and marked A8 done. It was **invisible** — the albedo change was
  crushed on a near-black road. Rendering it caught that; nothing else would have.
- V0's acceptance criteria in `GAME_SPEC.md` are ticked ✅ — including "core loop runs
  on-device" — while the car could not be driven at all.

**The habit that fixes it:** never report done without an artifact showing the *outcome* —
a render, a measured number, a log line with a value in it. `InstallHeadless` printing
`drivableRoots=1 playerCar=(2000,2,1990)` is the model. "PASS" is not.

### 2.3 Invariants enforced by convention instead of by code

"One scene, one topology" was enforced by matching root names against a hand-maintained
list. Baked scenes did not follow the convention, so two tracks stacked in one volume and
the game became unplayable. A guarantee that depends on somebody remembering a naming
rule is not a guarantee.

It now checks for a drivable-surface component instead — *what a thing is*, not what it is
called. Same class of fix as the water rule: the pipeline now measures the road's lowest
point rather than trusting a per-theme number.

### 2.4 Shared mutable slots cause action at a distance

Every generated world exported to **one** filename, `GEO_Track_Custom_Lap.fbx`. Generating
the pirate island therefore destroyed the lava world — and because scenes reference the FBX
by GUID, the lava *scene* silently started rendering pirate geometry. Nothing was
overwritten in that scene; its contents changed underneath it.

The same shape appears in `PlayerPrefs` (`rq_track` survived every rebuild and defeated
three attempts to change the track).

---

## 3. THE STRATEGIC MISTAKE

The project has remarkable breadth: 7 scenes, a 4-round cup, Firebase backend with Elo and
anti-cheat, an elemental VFX system, an AI world generator, 10 liveries, adaptive audio.

**And until this session the car could not be driven.**

`GAME_SPEC.md` defines V0 as a vertical slice that "must feel like the finished game in
miniature", with breadth deferred. That instruction was right and was not followed — V0's
criteria were marked complete while the thing they describe was broken, because nothing
verified them.

**The lesson is not "build less".** It is that **breadth built on an unverified core
multiplies the cost of every later fix**: today's single input bug had to be found through
seven scenes, two track pipelines, a backend and a VFX stack.

---

## 4. WHAT I WOULD BUILD NEXT — in priority order

1. **A scene smoke test** (~100 lines, reuses `RoadShotTool`). For every scene, headlessly:
   render one frame and check mean luminance is in a sane band (catches the white screen);
   raycast down from the start line and assert it hits a drivable surface (catches the
   drowned road and the car-in-void); assert no renderer bounds exceed a sane size (this is
   literally Unity's own `Invalid worldAABB` warning, which was on screen for hours while I
   ignored it). Run it after every generate/install.
2. **Loud fallbacks** (§2.1). Cheapest large win; the rule is already written and unenforced.
3. **Postcondition asserts in every generator.** `InstallHeadless` already does this. Extend
   the pattern: water below road, one drivable topology, car on a surface, waypoints inside
   the road's bounds.
4. **Kill the remaining shared slots.** Per-track FBX names landed today; `PlayerPrefs` keys
   still collide across worktrees (already a known trap in project memory).
5. **Measure performance on device.** Nothing added this session — layered VFX, ~5900
   emissive fissures, soft shadows, 682 scattered props — has been profiled, and the project
   has a 29-FPS-on-device history. `TEST_LAB.md` describes a harness that is largely
   aspirational. This is the biggest unquantified risk in the project right now.

---

## 5. WHAT IS GENUINELY GOOD, AND WORTH KEEPING

- **The eleven-doc constitution.** Rare, and it works: it caught the lava/boost palette
  conflict before it shipped, and it is why decisions like the catch-up-boost rejection are
  written down instead of re-litigated.
- **Procedural-everything.** Reproducible, diffable, no binary asset soup. Regenerating the
  pirate island after the water fix was one command.
- **The headless pipeline.** Blender → FBX → Unity install → APK → device, all scriptable.
  That is why a day like today could contain a dozen full rebuilds.
- **`ART_UPGRADE_PLAN` §0 itself.** The project diagnosed its own core failure mode before I
  arrived. What was missing was never the diagnosis — it was *enforcement*.

---

## 6. THE ONE-LINE VERSION

> This project's problem has never been ideas, effort, or even architecture.
> It is that **nothing checks the result**, so broken and working look identical —
> and a codebase that always degrades gracefully will hide its own failures indefinitely.
