# unity-client

> **Note:** The actual Unity 6 project lives at the **repo root** (`Assets/` at root, namespace
> `RacingProject`), matching pre-existing code. This folder is kept as a doc anchor only.
> Client scripts are under `Assets/_Project/Scripts/`.

Unity 6 client (C#) + Photon Fusion 2. Cross-platform: PC (gamepad) + high-end mobile (tilt/touch).

## Modules (planned)
`Gameplay` · `VehiclePhysics` (+ Driving Feel Designer) · `Camera` (drone-chase + replay) ·
`Track` (PCG splines, chunks) · `Net` (Fusion 2) · `Economy` (vanity) · `UI` · `Telemetry`

## Rules that apply here
- `csharp-unity` (globs `unity-client/**/*.cs`)
- `game-feel`, `vehicle-archetypes`, `track-pcg-dda`, `netcode-fusion2`, `economy-vanity`

## Phase 1 target
Single car, single spline track, input (gamepad + tilt), drone camera, manual drift, boost,
checkpoint/lap, Driving Feel Designer v0 (live sliders + telemetry overlay).

> Create the Unity project here (Unity 6, URP). Then install MCP Unity (see root README).
