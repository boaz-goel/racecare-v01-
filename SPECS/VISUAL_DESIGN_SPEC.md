# RACEQUEST VISUAL DESIGN & BLENDER WORKFLOW SPEC

## Art Direction
Cute, fluffy arcade aesthetic. Bold, saturated complementary colors. Smooth, exaggerated
animations. Cars feel weightless yet punchy.
**Status: largely in place** — box-toy car with live coilovers, bobble driver, cloth flags,
minifig crowd, parallax forest with autumn tints, 270–300 km/h drama zone.

## Color Palette
Vibrant complementary pairs per track/biome:
- Track 1: orange + cyan
- Track 2: magenta + lime
- Track 3: purple + yellow
**Status:** current world is summer red/white/green/azure; biome palettes = the master plan's
theme-pack system (visual-only, never gameplay-affecting).

## Animation Principles
Exaggerated squash & stretch on landing, cars bounce on impact, drift shows tire deformation,
UI pops with anticipation.
**Status: partial** — soft-body suspension animation + inside-wheel lift + cargo/head physics
exist. Squash-stretch on landing + tire deformation: TODO.

## Blender Assets
Car body: low-poly, rounded, cute. Wheels: expressive, deform on impact. Track props:
colorful obstacles with personality. UI: flat design with subtle depth.
**Workflow proven:** parametric Python builds via Blender MCP → FBX → prefab-linked placement
kits (`TrackSceneryKit`, `TrackDressingKit`) → re-export updates every placed copy.

## Unity Integration
Import as FBX. Squash-stretch via the existing visual-physics components (no armatures yet).
Particles for drift smoke / dust / speed effects (done). Iterate on feel per build.
