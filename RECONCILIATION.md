# RECONCILIATION.md — Doc Law vs. Current Game

The five design docs (ART_DIRECTION, GAME_DESIGN, CAR_DESIGN_PIPELINE, TEST_LAB,
MARKETING_OPS) were adopted on 2026-07-17. The game predates them. Each row below
is a real conflict — **Boaz decides per row: DOC WINS (we migrate the game) or
GAME WINS (we edit the doc).** Until decided, existing conventions stay valid for
existing content; docs govern new work.

Mark decisions by replacing ⬜ with ✅DOC or ✅GAME.

**2026-07-17 — BOAZ DECIDED: SUNSET CIRCUIT (rows 1+2+3 = ✅DOC).** The game's
visual identity migrates to the ART_DIRECTION palette. Checkpoint commit before
migration: `ceca253`. Migration phase 1 (assets + HUD core + default atmosphere)
executed the same day.

| # | Topic | The doc says | The game currently is | Cost if DOC wins | Decision |
|---|---|---|---|---|---|
| 1 | **World palette** | "Sunset Circuit": Asphalt Indigo `#46425A`, Dune Sand, Horizon Teal, Sunset Peach; accents Ignition Orange + Signal Cyan (60-30-10 rule) | RQ 12-color kit (racing red, gold, greens, lagoon teal…) across ~40 Blender assets + 6 atmosphere presets | Re-tint pass over the asset kit + atmospheres (1-2 sessions — the pipeline makes this cheap) | ⬜ |
| 2 | **HUD/UI style** | Skewed-8° parallelogram panels, 3 font sizes, cyan focus / orange CTA | Black-glass buttons + red accent underline (your locked black+red language, restyled 2 days ago at your request) | Full UI restyle; also contradicts your July-9 "black+red, mature" decision — pick ONE identity | ⬜ |
| 3 | **Meaning-hues rule** (orange=player/GO, cyan=interactive, red=danger, green=success — never on environment) | Strict | Not enforced (red kerbs everywhere, gold lamps, teal flags) | Environment recolor + discipline going forward. NOTE: red kerbs are industry-standard racing furniture — consider a doc exception | ⬜ |
| 4 | **Track width** | 12m | 28m (all tracks, physics tuned for it) | High — touches drivability everywhere. RECOMMEND: GAME wins, edit doc to 28m | ⬜ |
| 5 | **Naming convention** | `SM_`/`SK_`/`MAT_`/`TEX_`/`VFX_` prefixes | `RQ_*` for assets, no prefixes elsewhere | Rename pass (safe but wide); or doc adopts `RQ_` style | ⬜ |
| 6 | **Unity folders** | `Assets/_Game/{Art,VFX,UI,...}` | `Assets/_Project/{Art,Scripts,...}` | Move + meta churn, low value. RECOMMEND: GAME wins | ⬜ |
| 7 | **Car system** | Modular parts + sockets (`SKT_*`), shared UV, RGBA zone-mask skins, CarSkin ScriptableObjects, shader-based tinting | Kenney bodies + procedural wheels + material tints; NEON BEAST = first custom body (not modular) | The real migration (multi-session): new master car per §2, zone-mask shader, CarSkin assets. RECOMMEND: DOC wins but as a Phase, not a rewrite — next custom car built to spec | ⬜ |
| 8 | **Blender scale/orientation** | 1u=1m, −Z forward +Y up, car 4m, origins at logical pivots | RQ assets roughly metric but unaudited; car scale via BodyScale multipliers | Audit + re-export pass on the kit. RECOMMEND: DOC wins for all new exports immediately | ⬜ |
| 9 | **Camera/FOV** | Base FOV 60° → 78° at top speed, cam 1.4m→1.1m | Base ~58°, speed/burst FOV stack recently tuned DOWN at your request (turbo = same distance) | Doc's speed-stack conflicts with your "turbo keeps distance" order — doc needs your turbo exception written in | ⬜ |
| 10 | **Poly budgets** | Hero car ≤25k tris, props ≤2k | Everything far below budget (low-poly kit) | None — already compliant, keep as ceiling | ✅DOC |
| 11 | **Squash & stretch numbers** | Landing: Y 0.88 / XZ 1.06, recover 0.25s; roll 6-8°; brake dive 4° | ElasticBodyFx: landing Y up to 0.78, spring-based; overshoot feel | Retune constants to doc values (30 min). RECOMMEND: DOC wins | ⬜ |
| 12 | **Multiplayer direction** | GAME_DESIGN: async-first (ghost duels, time-trial ladders), Elo, live races "when infra allows" | LAN live races built + working; ghosts exist (GhostLapSystem) but no ladders/Elo | No conflict in spirit — LAN = the "live races" branch. Doc should note LAN as shipped infra | ✅GAME (doc note needed) |
| 13 | **World canon: one spec car vs multi-vehicle platform** | STORY_WORLD §1 (adopted 2026-07-19): Ignition Circuit festival, "everyone drives the same spec car — *Same car. Your nerve.*" | MASTER-GAME-DESIGN v1.0 (THE foundation doc): four vehicles (car/heli/plane/sled), "cars differ in character, not performance"; game ships 3 archetypes + garage car catalog + wheel variants | Genuine contradiction at the canon level. Options: (a) STORY_WORLD wins → archetypes become cosmetic-only and heli/plane/sled need a lore rewrite; (b) MASTER wins → soften the festival rule to "same spec per vehicle class"; (c) scope STORY_WORLD to the car module only. RECOMMEND: (b) — one-line edit to STORY_WORLD keeps both docs alive | ⬜ |
| 14 | **Top-of-pyramid doc** | New CLAUDE design block: precedence starts at `GAME_SPEC.md` ("selects the work") — a doc that does not exist yet (also missing: `LLM_3D_DIRECTOR.md`) | CLAUDE.md crowns `docs/MASTER-GAME-DESIGN.md` as THE foundation | Until GAME_SPEC.md is written, MASTER-GAME-DESIGN fills the top slot (noted in CLAUDE.md). When GAME_SPEC lands, define which of the two owns "what/now" | ⬜ |

## Already aligned (no decision needed)
- **GAME_DESIGN pillars** (skill-only, no P2W, cosmetic-only, instant restart) — matches the project's existing MASTER-GAME-DESIGN and locked rules.
- **TEST_LAB** — telemetry (RaceAnalytics), ghost recorder (GhostLapSystem), deterministic-ish bot drivers (SplineFollowBotDriver) already exist; formalizing the harness is additive work, no conflicts. ADOPTED as law immediately.
- **MARKETING_OPS** — nothing built yet that touches it; law from day one for future acquisition/monetization work.

## Recommended decision order
1. Rows **1+2+3 together** (they are one identity question: Sunset Circuit vs Black+Red — this defines the game's face)
2. Row **7** (car system — schedule as its own phase)
3. Rows **4, 5, 6, 8, 9, 11** (mechanical, follow whatever 1-3 decide)
