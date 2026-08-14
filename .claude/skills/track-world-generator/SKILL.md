---
name: track-world-generator
description: Generate, repair, theme and install complete racing worlds for RaceQuest — the AI track pipeline (local LLM → Blender headless → Unity one-click). Use when asked to create/modify tracks, worlds, themes, scenery, obstacles, jumps, bridges, or to debug why a generated track looks wrong in Unity.
---

# Track & World Generator — the topological tool

One pipeline builds EVERYTHING the player drives: layout → validation/repair →
themed world → props → FBX → one-click Unity install. Zero manual Blender work.

## The one-line usage

```powershell
& "C:\Users\Boaz\cars project\tools-blender\generate_lap.ps1" -Prompt "extreme jungle race with jumps"
```
Then in Unity: `Tools → Racing Project → 90 · Install Generated Lap` → Play.
Boaz's no-terminal path: Unity menu `91` (one prompt) or `92` (interview wizard) — both auto-install.

## Architecture (all in tools-blender\)

| File | Role |
|---|---|
| `generate_lap.ps1` | Entry. `-Prompt` (LLM designs) / `-LapJson '<json>'` / `-SpecFile <path>` / `-Theme -Surface -Seed` |
| `lap_validator.py` | Pure python. Repairs ANY layout into a closed, non-crossing loop (see Guarantees) |
| `compose_track_lap.py` | Blender bridge. Mesh walk, PRO ROAD PAINT (white edge lines pulled inward = wide shoulders, 2 dashed dividers = 3 lanes, offsets scale with local width so paint converges on narrow bridges), full-route kerb ribbons, previews, NORMALS GUARD, export |
| `lap_theme.py` | Worlds: terrain amphitheater, rocks, flora (trees/bushes/grass/statues/waterfalls/castles), water, sky, cloud deck + sun ("Clouds" child — cosmetic, in the installer's no-collider list). Themes incl. `highland_castle` (2026-07-24: rolling hills, mixed green+fire-peach oaks via flora `canopy2`/`canopy2_frac`, river, castles, standing stones; aliases castle/scotland/highland/medieval) |
| `lap_props.py` | Start arch, corner flags, kerbs (red/white stripes resampled to ~2.5m — high density, full route both edges, break at jump gaps), bridge towers, on-road obstacles (logs/barrels) |
| `road_surfaces.json` | Road look DB: asphalt/cement/stone/sand/snow (cosmetic only — grip never changes). Asphalt = near-black `#211E2B` (Boaz 2026-07-24 "asphalt black" — palette near-black, never pure #000) and is now EVERY theme's default; other surfaces only on explicit request |
| `create_track_pieces.py` | Legacy single pieces + shared helpers (clear_scene, export_fbx, ROAD_HALF=20+2.5) |

Unity side (Assets/_Project/Scripts/Editor/): `GeneratedTrackInstaller.cs` (menus 89/90),
`GeneratedTrackWindow.cs` (91), `GeneratedSceneWizard.cs` (92 interview).
LLM service: FastAPI `LocalModel\service.py` on :8000 (Ollama qwen2.5-coder:7b). Blender 5.1 headless.

## Spec format (what the LLM emits / what -LapJson takes)

```json
{"theme":"snow_mountain|pirate_shore|dragon_nest|amazon_forest|highland_castle",
 "surface":"asphalt|cement|stone|sand|snow", "seed":33,
 "rock_density":0.3-2.2, "peak_scale":0.5-1.5, "flora_density":0-2.5,
 "obstacles":0-1.5,
 "max_slope":0.15-1.0 (EXTREME mode — overrides the 15% grade guarantee, 0.6≈43° peaks with cosine easing),
 "center_peak":0-280 (huge mountain inside the loop; road corridor carves a shelf around its flank),
 "pieces":[
  {"trackType":"straight","length":20-400,"elevation_change":0},
  {"trackType":"hill_up","length":..,"elevation_change":"±≤15% of length"},
  {"trackType":"turn","angle":45|90,"dir":"right|left","radius":18-60},
  {"trackType":"jump","length":70-180,"gap":8-22,"kick":2.5-4.5},
  {"trackType":"bridge","length":50-180,"elevation_change":"±≤10%"}]}
```

## Guarantees the validator enforces (never bypass)

1. Signed turn angles sum to +360 (relaxes extra rights into straights; appends spacer+turn, never stacks counter-turns)
2. Position closure to 0 (greedy stretch over 8 headings, growth-preferred, stall→insert straight, clamp 600m)
3. Net elevation zero, slopes ≤15% (bridges ≤10%), jumps stay flat
4. No self-intersection **at the same height** (centerline pair check vs 45m road width, then a height test) — falls back to convex 4-corner loop keeping all pieces. Overlapping in plan view is only a collision when the two passes are within `VERTICAL_CLEARANCE` (8m) of each other, so bridges, tunnels and multi-storey spirals are legal. The check was 2D until 2026-08-10 and rejected every stacked layout
5. NORMALS GUARD (compose): every surface's faces point UP or get auto-flipped. Blender renders double-sided and HIDES inverted meshes; Unity culls them — never trust a Blender render for face orientation

## Unity install invariants

- ONE SCENE, ONE TOPOLOGY: Install() auto-sweeps every old track root (OldTopologyPrefixes list) — the player can never spawn on another track after menu 90
- Collider recipe by child name: Road/Terrain=TrackSurface layer + MeshCollider + TrackSurfaceProfile (Asphalt/Runoff); Obstacles=Asphalt bumps; Rocks=collider, NO profile (BarrierGlide's ClosestPoint can't handle huge non-convex meshes); Props/Kerbs/EdgeLines/Flora/Water=NO collider (cosmetic rule)
- Car only drives surfaces carrying TrackSurfaceProfile (VehicleController.TryRaycastGround)
- Installer adds JumpFlowReward (clean air landings charge the EnergyBattery — skill economy) and AmbientWildlife (birds, cosmetic)

## Known traps

- Unity MCP bridge only processes requests while the Unity WINDOW HAS FOCUS (commands queue+timeout otherwise; never force-focus via Win32 — Boaz rejected that). Prefer editor menu items / scripts over MCP calls
- PS 5.1 `Get-Content` without `-Encoding UTF8` mojibakes UTF-8 (± became Â±); bridge self-heals near-JSON (strips non-ASCII, fences, trailing commas) and aliases unknown themes (medieval→dragon_nest etc.)
- With compile errors pending, menu items run the OLD assembly — a PASS log may be stale. Fix reds first
- `00 · Auto Setup When Opening Prototype` skips when a generated lap exists (guard in PlayableBootstrap) — do not remove that guard
- Wheel visuals: mesh axle = thinnest bounds dimension; VehicleSuspensionVisual.WheelMeshOffset handles cylinder/RQ_/Kenney conventions

## Extension recipes

- **New theme**: add entry to THEMES in lap_theme.py (colors from ART_DIRECTION locked palette ONLY — meaning-hues never on scenery), add theme_defaults in road_surfaces.json, mention it in both LLM prompts (generate_lap.ps1 + GeneratedSceneWizard.cs), add alias words in compose_track_lap.py
- **New piece type**: sanitize+guarantees in lap_validator.py, mesh branch in compose build_lap_mesh walk, teach both LLM prompts, keep jumps/bridges out of elevation redistribution if flat-critical
- **New prop**: build in lap_props.py into an existing no-collider mesh (Props) or a new named child + explicit installer rule
- **Hero assets** (pirate ship, dragon statue): LIVE Blender MCP session (mcp__Blender__*), save .blend first, blockout→confirm→detail, export FBX to Art/TrackPieces, place via theme hook. WIP: Blender/hero_pirate_ship.blend (blockout stage)
- After any generation, ALWAYS view `Temp\lap_preview.png` (top-down: closure/crossing/clean road) and `Temp\lap_preview_beauty.png` (drive-height look) before telling Boaz it's ready

## Working with Boaz

English replies always. He pays per credit: verify every request delivered or explicitly declined with an alternative. His flow must stay: pick a menu button → PASS in console → Play. Anything requiring him to remember a second step is a bug.
