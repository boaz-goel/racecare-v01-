# tools-blender

Asset optimization and Blender MCP automation for cars, tracks, and environments.

## Use cases
- Polygon reduction to hit mobile frame-rate budget.
- Data-block renaming (convention: `GEO-`, `LGT-`, `CAM-`, `TEX-`, `MAT-`).
- Outlier analysis (high poly-count vs small on-screen size).
- Normals / non-uniform transforms / missing materials checks.

## Security
The Blender MCP server runs LLM-generated code **without guards**. Run in an isolated
environment / VM only. Never point it at sensitive data.

## Skill
- `blender-mcp-optimizer`
