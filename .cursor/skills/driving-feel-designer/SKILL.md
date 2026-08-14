---
name: driving-feel-designer
description: Builds and tunes the in-editor/in-play Driving Feel Designer tool with live sliders, per-archetype presets, and a telemetry overlay. Use when implementing or adjusting vehicle feel tuning, handling parameters, or the telemetry/debug overlay.
---

# Driving Feel Designer

Core R&D tool (not optional). Lets the team start from a realistic baseline and edit intentionally
to discover a unique feel. See `docs/design-feel.md` and `game-feel` rule.

## Requirements
- **Live sliders:** topSpeed, acceleration, grip, driftStrength, weightTransfer, bodyRoll, boost,
  per-surface grip.
- **Presets:** save / load / compare per archetype (Speedster / Cornering / Hybrid).
- **Telemetry overlay (runtime):** speed, slip, weight transfer, current surface, drift state.
- **Camera/screen ratio control:** car relatively small on screen; validate behavior at high speed.

## Workflow
1. Define a `VehicleFeelProfile` ScriptableObject (all tunable fields).
2. Bind sliders to the active profile; apply changes live in `FixedUpdate`.
3. Implement preset save/load (JSON/ScriptableObject) + A/B compare.
4. Add telemetry overlay (toggleable) reading live physics state.
5. Keep physics in `FixedUpdate`, no per-frame allocations (`csharp-unity` rule).

## Definition of done
A designer can change feel at runtime, compare presets, and read telemetry to "feel it in numbers".
