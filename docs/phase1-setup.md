# Phase 1 — Setup & Scene Wiring

Goal: a playable single-player driving prototype to nail the feel. Scripts are written under
`Assets/_Project/Scripts/` (namespace `RacingProject`). Input uses the **Input System package**
(`com.unity.inputsystem`, the legacy Input Manager is deprecated); the rest is `UnityEngine` + IMGUI.

## Scripts already created
| Script | Role |
|---|---|
| `Utility/GameLogger.cs` | tagged logging |
| `Vehicle/VehicleArchetype.cs` | archetype enum (Speedster/Cornering/Hybrid) |
| `Vehicle/VehicleData.cs` | feel profile ScriptableObject (Driving Feel Designer data) |
| `Vehicle/VehicleController.cs` | arcade Rigidbody physics + drift + boost + telemetry |
| `Input/IVehicleInput.cs` + `PlayerVehicleInput.cs` | input abstraction + Input System impl (keyboard + gamepad + tilt) |
| `CameraRig/ChaseCamera.cs` | dynamic drone-chase camera (FOV/shake by speed) |
| `Track/Checkpoint.cs` + `LapTracker.cs` | ordered checkpoints + lap timing/validation |
| `UI/TelemetryOverlay.cs` | runtime telemetry (toggle F3) |

## Open the project
The repo root **is** the Unity project (URP, Unity 6000.3.3f1). `ProjectSettings/`, `Packages/`,
and the default URP `Assets/` were copied in.
1. Unity Hub → **Add → Add project from disk** → select `c:\Users\Boaz\cars project` → open it.
2. First import compiles all scripts and generates `.meta` files. (Active Input Handling is set
   to **Input System Package**; Unity may prompt to restart the editor the first time to apply
   the backend change.)

## Build the prototype scene (one click)
A scene assembler is included. In Unity:
**Tools → RacingProject → Build Prototype Scene.**
It creates the 3 archetype `VehicleData` presets (`Assets/_Project/Data/Vehicles/`), builds
`Assets/_Project/Scenes/Prototype.unity` (ground, car + physics, drone camera, 4-checkpoint
loop, lap tracker, telemetry) and wires every reference. Press **Play**.

> Manual alternative: create the scene by hand — Plane ground; a Cube car with `Rigidbody`
> + `VehicleController` + `PlayerVehicleInput` (drag input into `Input Source`); a
> `VehicleData` asset (Create → RacingProject → Vehicle Data); Main Camera + `ChaseCamera`
> (set `Target`); trigger `Checkpoint` gates + `LapTracker`; `TelemetryOverlay`.

## Controls (Phase 1)
Keyboard: WASD/Arrows = drive/steer · Space = drift · LeftShift = boost · F3 = telemetry.
Gamepad: triggers = drive · left stick = steer · South (A) = drift · right shoulder = boost.
Mobile: accelerometer tilt = steer (toggle on `PlayerVehicleInput`); on-screen touch is a later UI task.

## Next packages (after feel is good)
- `com.unity.inputsystem` — **installed (1.17.0) and in use**; `PlayerVehicleInput` covers keyboard + gamepad + tilt.
- `com.unity.cinemachine` — multi-angle + replay cameras.
- `com.unity.splines` — PCG track splines.
- Photon **Fusion 2** — import via Photon (needs an App ID); then multiplayer (Phase 2).

## Want it auto-built?
Start the MCP Unity server (Tools → MCP Unity → Server Window) and I can assemble the scene,
create prefabs, the `VehicleData` presets, and run tests via MCP (`unity-mcp-builder` skill).
