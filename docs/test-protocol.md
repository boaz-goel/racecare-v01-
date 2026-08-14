# Test Protocol — Handling Tuning

> Working appendix to [`design-feel.md`](design-feel.md). Goal: a stable, comparable baseline for handling tuning
> across phases. Every handling change is tested against the same scenarios and the same baseline.
> Design pillar: **wild arcade presentation, skill-demanding driving** (`research.md` + `design-feel.md`).

## Driving Model (WheelCollider — June 2026)

Phase 1 prototype runs on **Unity WheelCollider** (not custom raycast):

| Component | Role |
|---|---|
| `VehicleController` | Engine, brakes, steering, tire friction (`_frontGrip`, `_rearGrip`, `SurfaceGripScale`) |
| `VehicleWheelColliderSetup` | 4× WheelCollider + meshes under `WheelVisuals/` |
| `VehicleSuspensionVisual` | `GetWorldPose()` for wheels, struts, visual lean on `Body` only |
| `BoxCollider` (trigger) | Body envelope — does **not** touch the road (wheels only) |
| `Rigidbody` | `FreezeRotationX \| FreezeRotationZ` — yaw only, no rollover |

**Unambiguous tuning path:** `Tools → RacingProject → Repair Drive Setup`  
or: `Driving Feel Tuner → Apply Realistic Baseline`

**Do not use in Phase 1:** legacy sliders on `VehicleSuspensionVisual` (Movement Freedom, Wheel-to-Body Coupling), or Wild/Burnout/Savanna presets — they require `Repair Drive Setup` afterward.

Effective grip = `VehicleController` (not `VehicleData.gripAmount` — legacy field).

## Locked Baseline — Realistic Control (Phase 1)

Asset: `_Tuning_RealisticControl.asset` · constants: `RealisticControlBaseline.cs`

| Param | Value |
|---|---|
| maxSpeed (m/s) | 46 (~166 km/h) |
| accelerationForce | 20 |
| brakeForce | 42 |
| turnSpeed (deg/s) | 76 |
| highSpeedSteerReduction | 0.58 |
| driftGripMultiplier | 0.36 |
| _frontGrip × SurfaceGripScale | 1.65 × 1.46 |
| _rearGrip × SurfaceGripScale | 1.55 × 1.46 |
| _steerResponse | 4.5 |
| _steerAssist | 0.78 |
| _mass | 2150 |
| WheelCollider radius / suspension | 0.42 / 0.36 |

Telemetry shows **Tuning: RealisticControl** (not archetype enum).

The three archetypes (`GTHybrid`, `ApexSpeedster`, `CorneringSpecialist`) remain for future baseline assets — **not** the active preset in the current prototype.

## Baseline archetypes (future)

`GTHybrid` / `ApexSpeedster` / `CorneringSpecialist` assets — for comparison in a later phase, not the active preset now.

## Test scene
- **Tuning track (recommended):** `Tools/RacingProject/Build Forest Skill Circuit` (or `Build Handling Test Track` — same track)
  — forest circuit ~1km, climbs/descents, CEI corners, dirt shoulders + rumble, log fence.
  Spec: `docs/tracks/forest-skill-circuit.md`
  Straights + gentle corners + slalom + hairpin. Shoulders slow on contact without flipping.
- **Oval track (elevation):** `Tools/RacingProject/Build Test Oval Track` — oval with banking.
- Camera: calm drone-chase (`Tools/RacingProject/Camera/Calm Shake`).
- Suspension and wheels: `Tools/RacingProject/Repair Drive Setup` (or Attach Wheels — same thing).

## Three fixed test scenarios
Every tuning pass runs all three with **Realistic Control** on the forest track.

1. **Straight-line (accel/brake)** — full throttle on a straight, measure time to 90% maxSpeed,
   then emergency brake. Checks: acceleration feel, braking stability, body pitch.
2. **Sustained corner** — enter the oval edge at medium-high speed.
   Checks: grip, body roll, loss of grip/spin, rollover risk, visual readability.
3. **Quick chicane (rapid direction changes)** — continuous left-right-left.
   Checks: steering responsiveness, weight transfer side to side, stability (rollover risk).

## What to record each pass
- **Pass/Fail** per scenario + short qualitative note (1 line).
- What changed from baseline (which parameters moved and by how much).
- Decision: keep as new baseline / roll back.

## Handling Presets — legacy (not Phase 1)

The following presets **override** Realistic Control. After use: `Repair Drive Setup`.

- `Handling Preset/Stable (Yatziv)` · `Wild (Pra'i)` · `Burnout Arcade` · `Savanna Jeep`
- **Phase 1 only:** `Handling Preset/Realistic Control (Baseline)` or `Repair Drive Setup`

## Lock
Change **one parameter group at a time** (e.g. grip/turn only). If a scenario fails — revert
that group to baseline before continuing. Do not mix handling changes with camera/suspension changes.
