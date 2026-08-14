---
name: design-racing-track
description: Designs procedural racing tracks from a concept into a spline layout with difficulty-graded chunks and metadata. Use when creating or editing tracks, level layout, corners, elevation, shortcuts, or track difficulty for the racing game.
---

# Design Racing Track

Turn a track idea into a buildable spec aligned with `docs/research.md §4` and `track-pcg-dda` rule.

## Golden rule — lap loops must close cleanly

**Never** hand-place `Vector3[]` control points and feed them to Catmull-Rom for a **closed race loop**.
Catmull-Rom overshoots corners → self-intersection → broken mesh + invalid lap distance.

### Flat / test / drift tracks (required path)

1. Build with `PlanarTrackLoop.BuildRoundedStadium(...)` or `BuildDriftTestPreset()`.
2. Optional: `ApplySlalom(ref loop, startFrac, endFrac, amplitude, waves)` on **straights only**.
3. **Validate** with `PlanarTrackLoop.Validate(loop, roadHalfWidth)` — must pass before mesh build.
4. Sample with `FlatLoopTrackMesh.BuildPoints` + `ToSamples` (world-up, no Frenet flips).
5. Build with `MinimalLoopTrackBuilder` — **one mesh**, no rumble/barriers/trees until loop is proven.
6. Tune layout in **Tools → Racing Project → 05 · Track Planner Window**.

Legacy `ForestSkillCircuitBuilder.BuildCoreTrackGeometry` — only after flat loop drives well; it adds thousands of box segments that look broken when frames flip.

### 3D / adventure tracks (forest, elevation)

1. Sketch layout top-down first — ensure **no self-crossing** in XZ.
2. Use `SkillCircuitSpline.SmoothControlPoints` sparingly (≤3 passes).
3. Run `PlanarTrackLoop.Validate` on control polyline projected to XZ before `SkillCircuitSpline.Build`.
4. If validation fails → widen corners, remove switchbacks, or split into open segment.

## Section API (`PlanarTrackLoop`)

| Method | Use |
|--------|-----|
| `BuildRoundedStadium(halfW, halfL, cornerR, ...)` | Stadium oval — always simple loop |
| `ApplySlalom(ref loop, frac0, frac1, amp, waves)` | Chicane on a straight leg |
| `Validate(loop, roadHalfWidth)` | Closure gap + self-intersection + min clearance |
| `BuildDriftTestPreset()` | Default drift-test circuit |

## Workflow (metadata tracks)

1. Restate concept: biome, length, difficulty, archetype balance.
2. Choose loop type: **Planar stadium** vs **3D spline** (forest).
3. Break into chunks with metadata: cornering, speed, grip, elevation, exposure, archetype favor.
4. Place checkpoints on validated loop (fractions of lap distance).
5. State flow curve and DDA notes.

## Output template

```
Track: <name> — Biome: <...> — Length: <...> — Difficulty: <1-10>
Loop type: PlanarStadium | 3DSpline
Validation: OK (gap Xm, clearance Ym, crossings 0)
Archetype balance: <Speedster/Cornering/Hybrid>
Chunks:
  1. <type> | corner:<L/M/H> speed:<L/M/H> ...
Checkpoints: <lap fractions>
```

Keep asymmetric: no single archetype dominates the whole track.
