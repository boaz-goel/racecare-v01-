# Ignition — Project Constitution

## The Eleven Docs — read before any work

This project is governed by eleven documents in the project root. They are law,
not suggestions. GAME_SPEC.md selects WHAT to work on; the bibles govern HOW.
Before starting, read the relevant doc(s); after finishing, run their final
checklists.

| Doc | Governs | Read it before... |
|---|---|---|
| `GAME_SPEC.md` | WHAT we are building and in what order: game definition, driving model, modes, content plan, current phase + acceptance criteria, non-goals | every session — read this first; it selects the work |
| `GAME_DESIGN.md` | WHY features exist: skill-first philosophy (no pay-to-win, no RNG in outcomes), mobile psychology, Elo rating & matchmaking, leagues, tournaments, commercial signage, smart collectibles | any gameplay system, progression, economy, multiplayer, monetization, or UI-flow work |
| `ART_DIRECTION.md` | How everything LOOKS: palette (hex codes), color meanings, lighting, animation values, game feel, sense-of-speed stack, VFX grammar, UI/HUD, export conventions, external/AI art intake & style blending | any Blender or Unity visual work, shaders, materials, VFX, UI, camera, animation, AI-generated or library assets |
| `AUDIO_DIRECTION.md` | Everything HEARD: adaptive music layers, engine sound, SFX recipes, announcer delivery, mix limits | any audio system, sound asset, music integration, or juice event implementation |
| `STORY_WORLD.md` | Every WORD and NAME: world canon, voice, rival cast, announcer, naming law, season arcs, canon ledger | any player-facing text, naming, notifications, store copy, live-ops content |
| `CAR_DESIGN_PIPELINE.md` | HOW cars, skins, themes are built: modular structure & sockets, shared UV layout, RGBA zone-mask skins, CarSkin assets, theme kits, workflow recipes | modeling or importing any car, creating skins/liveries, building or modifying themes |
| `LLM_3D_DIRECTOR.md` | HOW the LLM builds 3D: silhouette method, bpy patterns, animation-ready splitting & pivots, machine recipes, export/wire-up | any Blender MCP modeling session, animated props/machines, asset export or import automation |
| `TEST_LAB.md` | How the game is MEASURED: telemetry format, bot driver, tuning sweeps, perf budgets, verification workflows | any physics/handling/track change, VFX or art perf impact, ghost/difficulty calibration |
| `MARKETING_OPS.md` | How the game GROWS and EARNS: positioning, ASO, viral loops, retention gates, ad placements, pricing, live-ops calendar | store assets, analytics events, ad/purchase features, share/invite features, push notifications |
| `SHIP_CHECKLIST.md` | How builds REACH PLAYERS: playtest protocol, QA gate, device matrix, privacy/ads compliance, release ritual | any external build, store submission, ad/analytics SDK work, release or hotfix |
| `LOCAL_AI_STACK.md` | Local AI machines & connectivity: ComfyUI/AudioCraft/Ollama endpoints, bridge scripts, intake flow, licensing rules | generating any AI image/audio/text asset, or wiring new local AI tools |
| `ART_UPGRADE_PLAN.md` | The visual backlog: audited baseline of every art system, ranked upgrade items with status, screen-transition spec. **Not a bible — a living worklist.** | any "make it look better" work; log every visual idea here or it will be lost |
| `TERRAIN_AND_TRACK_GENERATION.md` | The world engine: real state of the track/terrain pipeline, the look method (depth, rhythm, composition, light), the look-pass worklist, terrain-led construction (bridge/tunnel/cut), lap-time & difficulty rating, generator→Unity manifest. **Not a bible — a living worklist.** | any track generation, terrain, world-building, or environment "make it look better" work |

### Standing rules (every session)

1. **Precedence when docs conflict:** GAME_SPEC (what, now) → GAME_DESIGN
   (fairness & why) → ART_DIRECTION / AUDIO_DIRECTION / STORY_WORLD (experience)
   → CAR_DESIGN / LLM_3D_DIRECTOR (build recipes) → TEST_LAB (measurement) →
   MARKETING_OPS → SHIP_CHECKLIST → LOCAL_AI_STACK. Higher wins; flag the
   conflict so the docs get fixed. Growth or monetization ideas NEVER override
   fairness rules.
2. **If a request conflicts with the docs,** say so and propose a compliant
   alternative before implementing. Never silently violate them.
3. **Verify, don't assume:** after work, run the governing final checklist(s) —
   screenshots for visual work (ART_DIRECTION §8), numbers for physics/perf
   (TEST_LAB), read-aloud voice check for text (STORY_WORLD §7). State what passed.
4. **Blender MCP sessions:** save the .blend before any code execution; small
   verified steps (blockout → confirm → detail); follow LLM_3D_DIRECTOR's Creed.
5. **Hard lines, never crossed:** no pay-to-win · no RNG affecting race outcomes
   · no forced ads, dark patterns, or fake urgency · Earned-tier collectibles
   never purchasable · meaning-hues only on meaning objects · all colors from
   the locked palette · naming/export conventions from ART_DIRECTION §6 ·
   external/AI assets always restyled + license-logged (CREDITS.md) · all
   player-facing text in STORY_WORLD voice.
6. **The docs are living:** new mechanics, recipes, names, or failure modes get
   recorded in their doc (LLM_3D_DIRECTOR §8, STORY_WORLD §6, SHIP_CHECKLIST §4
   retro, GAME_SPEC "next up") in the same session that creates them.
