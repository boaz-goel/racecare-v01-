---
name: unity-mcp-builder
description: Drives the Unity Editor through MCP Unity to build scenes, prefabs, components, and materials, and to run tests safely. Use when automating Unity Editor tasks, creating prefabs/scenes, wiring components, or running Unity tests via MCP.
---

# Unity MCP Builder

Uses `CoderGamester/mcp-unity` per the `mcp-usage` rule. Requires Unity 6+, Node 18+, MCP server
running (default port 8090).

## Workflow
1. Inspect first: `unity://scenes-hierarchy`, `unity://gameobject/{id}` before editing.
2. For multi-step edits use **`batch_execute`** (atomic + rollback on failure).
3. Common ops: `create_scene`, `create_prefab`, `update_component`, `add_asset_to_scene`,
   `create_material` / `modify_material`, `set_transform`.
4. After changes: `recompile_scripts`, then `run_tests`; read `unity://logs` for errors and fix.
5. Keep edits scoped; respect Guardrails (write-field allowlist, rollback path).

## Example prompts
- "In a single batch, create 3 vehicle prefabs from `VehicleController` with archetype presets."
- "Create scene `Track_Desert_01`, add the track spline prefab, run EditMode tests."

## Safety
Never leave the scene in a dirty/broken state; if `run_tests` fails, roll back the batch and report.
