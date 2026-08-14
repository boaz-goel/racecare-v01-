---
name: track-generation
description: Hard rules and distilled logic for generating clean, connected, drivable racing track loops (stadium or modular) on the first attempt. Use before any track build or edit.
---

# Track Generation Rules (First-Try Success)

Goal: Produce one clean, continuous, drivable closed loop surface the car can drive on without holes, overlaps, or floating pieces. No "shattered" meshes.

## Core Mental Model (the ribbon)

- A track is a **closed ribbon** in the XZ plane (flat or with gentle Y).
- We have a centerline polyline that is **guaranteed closed and simple** (no self-cross).
- We sample it to oriented points: each `Point { Center, Tangent, Right, Distance }`.
- From the same Point ring we extrude:
  - Road (centered on the line, width = RoadWidth)
  - Grass runoff (adjacent on both sides, exactly touching the road edge)
  - Optional thin kerb + fences outside the grass
- Everything shares the **same Point[] ring**. Left/right offsets are pure lateral using `pt.Right`.

This is why one continuous Point[] + `closed=true` produces one manifold mesh.

## The Only Reliable Source for a Closed Loop

Use **only**:

```csharp
Vector3[] poly = PlanarTrackLoop.BuildRoundedStadium(halfW, halfL, cornerR, ptsPerCorner, ptsPerStraight, baseY: 0f);
// or BuildDriftTestPreset()
```

**Never**:
- Hand-craft Vector3[] for a closed loop.
- Feed raw control points to Catmull-Rom / SkillCircuitSpline for a closed lap (overshoot → crossing → broken mesh).
- Mix old ForestSkillCircuitBuilder segmented boxes for the main driving surface.

## The Point Ring Contract (critical)

After:

```csharp
Point[] points = FlatLoopTrackMesh.BuildPoints(poly, subdivisionsPerEdge);
points = FlatLoopTrackMesh.DeduplicateClosedPoints(points);
Vector3 worldOffset = FlatLoopTrackMesh.RecenterPoints(ref points);
```

Invariants you must maintain:
- `points.Length >= 8`
- No duplicate last point (the ring is implicit via %n)
- `points[i].Right` is roughly consistent (small flips are corrected inside BuildPoints)
- When you pass to mesh builders: `closed = true`
- The GameObject root must be placed at `root.transform.position = worldOffset`
- All later samples / checkpoints / spawns must be `localPoint + worldOffset`

## Mesh Building Rules (how things actually connect)

Use these two methods with the full ring:

- `FlatLoopTrackMesh.BuildRoadMesh(points, RoadWidth, lift, closed: true)` → one GameObject "Road" with one Mesh + one MeshCollider.
- `FlatLoopTrackMesh.BuildSideStripMesh(points, inner, outer, side, lift, closed: true)` for left (-1) and right (+1).

For grass, build left + right then `FlatLoopTrackMesh.CombineMeshes(left, right)` into **one** "Grass" GameObject.

**Golden surface rule**:
- Single Road mesh (one MeshFilter + one MeshCollider on the same GO).
- Single Grass mesh (or two clean side meshes that share the exact edge with road).
- Road outer edge X = Grass inner edge X (no gap, no overlap in the driving plane).

**Do NOT** for the drivable surface:
- Create dozens of "Seg_i" children for the road or main grass.
- Use per-edge tiny strips for Road or Grass.
- Stack multiple ribbons at the same Y with different lifts (Z-fight + visual soup).

Kerb (red/white), fences, lights, trees can be segmented or discrete — they are decoration, not the driving surface.

## Build Order & Hygiene (first-try recipe)

1. `TrackSceneCleanup.PurgeAllTrackContent()` (and also kill any "Ground" planes you don't want).
2. Build the polyline (PlanarTrackLoop).
3. Build + dedup + recenter the Point ring.
4. Create ONE root: `new GameObject("Track_DriftTest")`; `root.transform.position = worldOffset;`
5. Call a single kit that does:
   - BuildRoad (continuous)
   - BuildGrass (continuous, adjacent)
   - Optional: BuildCenterLine (thin continuous)
   - Optional light decoration only after the above two are perfect.
6. Build ground plane **below** the lowest Y of the track.
7. Build checkpoints and start banner using the **world** samples.
8. Place the player car with raycast or exact lateral 0 on the first sample.
9. Run a geometry validator on the built meshes vs the centerline (bounds contain, or simple distance to edge).
10. Only if validator says PASS → save scene.

## Parameters that usually work on first try (flat test stadium)

- RoadWidth = 40 m (half 20 m)
- Grass 12–16 m wide on each side
- For a ~1.5–2 km lap: halfWidth ~120–160 m, halfLength ~180–220 m, cornerRadius ~45–60 m
- pointsPerCorner: 16–24
- pointsPerStraight: 24–40
- subdivisionsPerEdge in BuildPoints: 4–8 (higher = smoother ribbon, more verts)
- All lifts small and positive: Road 0.10–0.15, Grass ~0.10, never negative or large deltas.

## Common Failure Modes (and why the image looked shattered)

- Old "Road", "Grass_Left", "Kerb_*", "Fence_*" objects left in scene → visual layers on top of each other.
- Building kerb as many tiny Seg_i GameObjects → looks like broken glass.
- Passing `closed=false` to a full ring, or `closed=true` to a list that still has a duplicate last point → degenerate triangles at closure.
- Right vector flips not handled → ribbon twists and produces arrow/fin shapes.
- Different recentering for points vs samples vs car spawn → everything appears disconnected.
- Using the old LoopTrackDressingBuilder (which has both modular and legacy paths) in parallel with CleanStadiumTrackKit.
- Adding slalom/hills before the flat base ribbon is proven drivable.

## Minimal "I just want it to work" call (use this when you need a guaranteed clean result)

```csharp
// 1. Purge
TrackSceneCleanup.PurgeAllTrackContent();

// 2. Geometry
var poly = PlanarTrackLoop.BuildRoundedStadium(140f, 200f, 55f, 22, 36, 0f);
var pts = FlatLoopTrackMesh.DeduplicateClosedPoints(FlatLoopTrackMesh.BuildPoints(poly, 6));
var offset = FlatLoopTrackMesh.RecenterPoints(ref pts);

// 3. Root
var root = new GameObject("Track_DriftTest");
root.transform.position = offset;

// 4. One clean ribbon pair (road + grass)
CleanStadiumTrackKit.BuildRoadAndGrassOnly(root.transform, pts, closed: true);  // prefer a dedicated simple path

// 5. Minimal supporting
BuildGroundBelow(root, pts);
BuildSimpleCheckpoints(root, pts, offset);

// 6. Validate + spawn
if (!TrackDrivabilityValidator.ValidateMeshContainsCenterline(root, pts, offset)) { /* abort */ }
PlaceCarOnFirstPoint(...);
```

## Rules for any new track code you write

- If it creates more than one "Road" or "Grass" mesh for the main surface → wrong.
- If the main driving surface is made of > 4 GameObjects total → over-fragmented.
- If you modify the Point ring after recenter without updating the root position → wrong.
- Always run a post-build containment check (center points must be inside the road mesh bounds or within epsilon of the surface).
- Prefer deleting and recreating the whole Track_* root over trying to patch.

## When you are allowed to add complexity

Only **after** you have a screenshot + log saying:
"[TRACK] Built '...' — PASS — asphalt 100+/100+, grass X hits, car drives 4/4 wheels, no resets."

Then you may add (one at a time):
- Red/white kerb as a thin continuous strip (not per-segment children for the visual).
- Guardrails as spaced posts + long rails.
- Elevation (hills) on a copy of the polyline, re-validated.
- Slalom on straights only, re-validated.
- Trees/lights with spacing.

## One-sentence summary to remember

"Same Point ring → consistent Right → one Road mesh + one Grass mesh, root at the offset, full purge, closed=true with %n wrap, validate before save."

Follow this and you will get a clean loop on the first build.

## HARD RULE — face orientation (Boaz, 2026-07-19)
Never ship a track mesh with downward-facing triangles. Blender renders double-sided and will hide the mistake; Unity backface-culls and the road becomes invisible in game. Every builder must verify near-horizontal faces point UP before export. The AI lap pipeline enforces this automatically (compose_track_lap.ensure_upfacing — 'NORMALS GUARD' in the build log); any new builder must add the same check.

