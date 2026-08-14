# RaceQuest — Model Catalog & Sound Package Requirements
**Date:** 2026-07-24 · **Owner:** Boaz · **Status:** living document (update in the same session that adds a model or sound — CLAUDE.md standing rule 6)

This is the working index of every model in the game and the full requirements
list for the sound package. It links into the project's own encyclopedia — the
eleven governing docs in the repo root. (Note: linked here to OUR docs; there is
no external RaceQuest wiki yet — if you want a public Gamepedia/wiki page set up,
that's a separate task, say so.)

**Governing law for everything below:**
- Looks, naming, export, budgets → [ART_DIRECTION.md](../ART_DIRECTION.md) (§6 naming/export, §7 screenshots check)
- How models are BUILT (pivots, splitting, animation-ready) → [LLM_3D_DIRECTOR.md](../LLM_3D_DIRECTOR.md)
- Car/skin/theme construction → [CAR_DESIGN_PIPELINE.md](../CAR_DESIGN_PIPELINE.md)
- Everything HEARD → [AUDIO_DIRECTION.md](../AUDIO_DIRECTION.md)
- Words/names/announcer voice → [STORY_WORLD.md](../STORY_WORLD.md)
- Perf budgets and measurement → [TEST_LAB.md](../TEST_LAB.md)

---

## 1. MODEL CATALOG (`Assets/_Project/Art/Models/`)

All house models carry the `RQ_` prefix (naming law, ART_DIRECTION §6), use
shared `MAT_` palette placeholder materials, and were built via the Blender
pipeline under LLM_3D_DIRECTOR rules (origin-at-joint pivots, animation-ready
splits, applied transforms). External assets are restyled + license-logged
(`KenneyCarKit-LICENSE.txt` sits next to the Kenney folder; log new intake in
CREDITS.md).

### 1.1 Cars & driver
| Model | Role / notes |
|---|---|
| `RQ_CarBody`, `RQ_CarBody_Miata`, `RQ_CarBody_Silvia`, `RQ_CarBody_Turbo` | JDM-caricature bodies (locked design direction). Bodies pivot at GROUND — the garage/preview and skin applier seat by rendered bounds, never by pivot |
| `Kenney/*.fbx` (sedan, suv, taxi, van, truck, police, ambulance, delivery, hatchback-sports) | Kenney base fleet + `colormap.png` atlas. CC0, license file in folder. Restyled via glossy material pass |
| `RQ_Wheel`, `RQ_Wheel_Deep`, `Kenney/wheel-*` | **RETIRED for gameplay** — the one true wheel is now PROCEDURAL (`PlayerSkinApplier.GetProceduralWheel` + `WheelTextures.cs`: 48-seg mesh, gold 7-spoke rim, tread grooves, RACEQUEST sidewall lettering). FBX wheels remain only as props/reference. Physics pair 0.52/1.733 is FROZEN |
| `RQ_StrutShaft`, `RQ_SpringRing` | Suspension visuals — self-installed at runtime from Resources (black-flaps fix, HANDOFF-2026-07-16 bug #3) |
| `RQ_Arms`, `RQ_Legs`, `RQ_Helmet`, `RQ_SteeringWheel`, `RQ_WaveArm`, `RQ_LeanArm` | Driver gesture parts — split + pivoted per LLM_3D_DIRECTOR §4 so DriverGestures can animate them (cosmetic only, never affects driving) |

### 1.2 Trackside & world
| Group | Models |
|---|---|
| Vegetation | `RQ_Tree`, `RQ_TreeRound/Tall/Wide/Tropical`, `RQ_Bush`, `RQ_BushBig`, `RQ_GrassTuft`, `RQ_FlowerPatch`, `RQ_Garden`, `RQ_CactusA/B` |
| Rocks & terrain | `RQ_RockSmall/Mid/Big/A/B`, `RQ_Hill_A/B`, `RQ_MountainA/B`, `RQ_Mountain_A/B/C` (horizon ring) |
| Race dressing | `RQ_StartArch`, `RQ_Grandstand`, `RQ_Barrier`, `RQ_Cone`, `RQ_TireStack`, `RQ_FlagFrames`, `RQ_Billboard`, `RQ_TrafficLight`, `RQ_Lamp`, `RQ_ControlTower` |
| Crowd | `RQ_Fan_Cheer/Clap/Photo/Wave` — every fan has a secondary animation (animation rule: nothing static) |
| Buildings & city | `RQ_House`, `RQ_Shop`, `RQ_BuildingA/B`, `RQ_Tower_A/B/C`, `RQ_PowerPole`, `RQ_TrashBin`, `RQ_Crate`, `RQ_Toolbox`, `RQ_Bridge`, `RQ_ViaductSpan` |
| Machines & life | `RQ_Crane`, `RQ_MixerTruck`, `RQ_Train`, `RQ_Plane`, `RQ_Boat_A/B`, `RQ_Camel`, `RQ_Vulture`, `RQ_CloudA/B`, `RQ_SkullHalf` |

### 1.3 Generated track meshes (`Art/TrackPieces/`)
`GEO_Track_Custom_Lap.fbx` is rebuilt by the AI pipeline
(`tools-blender/generate_lap.ps1`) — child-name contract consumed by the
installer (menu 90): `Road / Terrain / Rocks / Water / Props / Kerbs /
EdgeLines / Walls / Runoff / Obstacles / Flora / Billboards` + the
`*_waypoints.txt` centreline sidecar (drives checkpoints, reset rescue, bots,
minimap). Full pipeline manual: `.claude/skills/track-world-generator/SKILL.md`.
Legacy single pieces (`GEO_Track_Custom_Straight/Turn90R/Hill`) are superseded
by the lap composer.

### 1.4 Requirements for any NEW model (the checklist)
1. Name `RQ_<Thing>` — naming/export conventions per ART_DIRECTION §6.
2. Colors ONLY from the locked palette; meaning-hues only on meaning objects.
3. Built animation-ready: split at joints, origin = pivot, rotation zero,
   scale one, hierarchy mirrors mechanics (LLM_3D_DIRECTOR §4).
4. Every element gets a secondary animation (cosmetic-only rule).
5. Tri budget per class + shared `MAT_` materials (ART_DIRECTION §6).
6. External/AI assets: restyle + license log in CREDITS.md — no exceptions.
7. Verify per LLM_3D_DIRECTOR §9 final check (silhouette, motion sanity,
   in-engine screenshot, perf lap green per TEST_LAB §6).
8. Record the recipe/failure modes in LLM_3D_DIRECTOR §5/§8 same session.

---

## 2. SOUND PACKAGE — FULL REQUIREMENTS

Everything below is the shopping/production list distilled from
[AUDIO_DIRECTION.md](../AUDIO_DIRECTION.md) — read it before implementing; its
§5 mix numbers are hard limits.

### 2.1 What exists today (do not double-build)
| Piece | Where | Status |
|---|---|---|
| **Engine v2** — 3 crossfaded loops (idle/growl/scream), §3 pitch map 0.9→1.6 with 60% cam-step + click, wind ∝ speed², overrun crackle | `EngineLoopAudio.cs` | in-game 2026-07-24, fully procedural, seam-free loops |
| **Race SFX family** — drift chirp/scrub/release, boost-tier arps, boost thump+whoosh, comedy crash (crunch+boing), near-miss whoosh+crowd "oooh", checkpoint chime, finish fanfare; shared softclip character, ±5% pitch random, pooled sources | `RaceSfxController.cs` (player only, added by PlayerSkinApplier) | in-game 2026-07-24, fully procedural |
| Turbo/boost whistle | `TurboWhistleAudio.cs` | in-game |
| Race music (synth) | `RaceMusicSynth.cs` | in-game, procedural — placeholder for the layered system |
| Menu music (synth) | `MenuMusicSynth.cs` | in-game |
| UI tap/confirm/select | `MenuUiAudio.cs` + `Resources/Audio/UI/ui_click/confirm/select.ogg` | in-game, only real audio FILES in the project |

### 2.2 Music package (AUDIO_DIRECTION §2)
- Style: funky-electronic hybrid 120–140 BPM, one instrumental family across
  themes; orchestral-hybrid swell reserved for finals (pillar 3).
- **Deliverables per world theme:** menu groove · race track split into STEMS
  for the 4 vertical layers (L0 drums+bass / L1 drive / L2 push / L3 hype) ·
  results sting · garage groove.
- **One-off cinematics:** Sunday-final intro fanfare · 8s podium triumph ·
  20s season-champion theme.
- Technical: loop cleanly ON BAR boundaries; final-lap version key-stepped up;
  transitions ≤2s; AI-generated drafts allowed but license-checked + logged in
  CREDITS.md, edited to loop + split to stems.

### 2.3 Engine package (§3 — the most important sound in the game)
- 3 crossfaded loops: idle rumble / mid growl / high scream — stylized cartoon
  engine, musical, never droning.
- Pitch map 0.9×→1.6× across speed with the 60% "cam step" bump + tiny click.
- Boost whine (rising synth+turbo), throttle-off overrun crackle.
- Wind layer: filtered noise, volume+brightness ∝ speed² (audio half of the
  speed stack).
- Doppler one-shot whooshes at trackside markers.

### 2.4 SFX list (§4 — one sound per juice event, house recipes)
Drift chirp/scrub-loop/release · boost-tier 3-note arp (per tier) · boost-fire
thump+whoosh · crash crunch + comedy tail (funny, never gory) · near-miss
whip-whoosh + crowd "oooh" · checkpoint two-note chime · best-sector ping ·
finish fanfare / warm "so close" · UI tick/pop/swish (~40ms).
Rules: one shared "family" (same reverb/brightness), ±5% pitch randomization on
repeats, pooled AudioSources with ZERO mid-race allocation, ≤12 concurrent
voices, priority engine > player > world > UI. Procedural C# synthesis is
welcome when it fits the family.

### 2.5 Announcer (§4 + STORY_WORLD §3)
In-race calls ≤6 words, ≥8s cooldown, music ducked −4dB while speaking. All
lines written in STORY_WORLD voice (read-aloud check before shipping).

### 2.6 Mix & delivery targets (§5 — hard limits)
- Buses: Music / Engine+Wind / SFX / Announcer / UI (defaults 70/80/85/80/60%).
- Sidechains: throttle ducks music −2dB; announcer −4dB; crash = 0.3s audio
  hit-stop.
- Loudness −16 LUFS integrated, peaks ≤−1dBFS; must read on a MONO phone
  speaker (octave-double bass where needed); complete-feeling with music off;
  fully playable muted.
- Format: OGG in `Resources/Audio/<Bus>/`, audio CPU <2ms, verified per
  AUDIO_DIRECTION §6 final check + TEST_LAB §6.

### 2.7 Gap list (what the package still needs, in priority order)
1. ~~Engine 3-loop set + crackle~~ — DONE 2026-07-24 (procedural, EngineLoopAudio v2).
2. ~~SFX family pass over §4 events~~ — DONE 2026-07-24 (RaceSfxController), except
   best-sector ping (no sector timing exists yet) and lose-tone (fanfare plays for
   any finish — needs position check).
3. Race music stems for the 4-layer system per theme (RaceMusicSynth stays the
   placeholder; AudioCraft still NOT installed per LOCAL_AI_STACK).
4. Mix buses + sidechains per §5 (volumes are hand-set constants today).
5. Cinematic one-offs (final fanfare, podium, season theme).
6. Announcer VO (after STORY_WORLD line-writing session).

---
*Update this file in the same session that adds/retires a model or ships a
sound. Cross-links: pipeline manual `.claude/skills/track-world-generator/SKILL.md`,
current sprint state `docs/HANDOFF-2026-07-16.md`.*
