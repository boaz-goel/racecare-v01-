---
name: blender-mcp-optimizer
description: Cleans and optimizes 3D assets in Blender via MCP — polygon reduction, data-block renaming, and outlier analysis for mobile performance. Use when preparing car/track/environment assets, reducing poly count, or auditing .blend files before Unity import.
---

# Blender MCP Optimizer

Uses the Blender MCP server (blender.org Lab) per `mcp-usage` rule.

## Security first
The Blender MCP runs LLM-generated code **without guards**. Use an isolated environment/VM only;
never point it at sensitive data.

## Workflow
1. Analyze the scene for **outliers**: objects with high poly-count but small on-screen size.
2. Reduce polygons where it won't hurt visible quality (decimate, subsurf level, replace flat
   high-poly meshes with textures).
3. Fix **data-block names** (typos, inconsistent casing) using a clear convention
   (e.g. `GEO-`, `LGT-`, `CAM-`, `TEX-`, `MAT-`).
4. Check normals, non-uniform transforms, and missing materials.
5. Report what changed and the poly-count before/after; target the mobile frame-rate budget.

## Output
```
Asset: <file> | Target: <mobile 60/30fps>
Outliers: <object: polys -> reduced polys>
Renames: <old -> new>
Issues fixed: <normals/transforms/materials>
```
