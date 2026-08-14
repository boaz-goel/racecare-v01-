# Handling Baseline Checkpoint

**Label:** `checkpoint-2026-06-forest-150`

Good return point if driving or track experiments regress. Not final shipping tuning.

## What is frozen

- Forest Skill Circuit with symmetric brown shoulder + red/white rumble both sides
- RC buggy handling: speed-tapered steer, traction budget, bank alignment
- ~150 km/h top speed, camera distance ~3.5/10

## Restore checkpoint values

Unity menu: **Tools → Racing Project → Restore Handling Checkpoint**

Then **Repair Drive Setup** if the track visuals need refreshing.

## Current experiment branch (after checkpoint)

- Max speed target **220 km/h** with progressive speed build (`SpeedBuildFactor`)
- Speed-linked camera: tunnel drop/close + drone lag/shake (`SpeedFeel`)

Code: `HandlingBaselineCheckpoint.cs`, `SpeedFeel.cs`, `VehicleController.SpeedBuildFactor`
