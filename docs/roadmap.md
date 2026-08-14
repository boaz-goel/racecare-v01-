# Roadmap — Development Phases

> Derived from [`research.md`](research.md) and [`design-feel.md`](design-feel.md).
> Each phase: clear goal → deliverables → Definition of Done.

## Guiding principle
Start lean. The "driving feel" must be fun before expanding to shop/events/large backend.
Each phase builds on the previous; no skipping.

## Phase 0 — Foundation (current infrastructure)
- **Goal:** Planned foundation: docs, rules, skills, mcp, repo structure.
- **Deliverables:** `docs/*`, `.cursor/rules/*`, `.cursor/skills/*`, `.cursor/mcp.json`, `README.md`.
- **DoD:** Every agent can read one source of truth and work according to Rules.

## Phase 1 — Driving Prototype (Single-player)
- **Goal:** One car, one track (spline), initial driving feel.
- **Deliverables:** input (gamepad + tilt), drone-chase camera, manual drift, boost,
  checkpoint/lap, Driving Feel Designer v0 (sliders + telemetry overlay).
- **DoD:** Driving is fun and controllable; feel can be tuned at runtime.

## Phase 2 — Fusion 2 Multiplayer
- **Goal:** 2 players, authoritative server.
- **Deliverables:** Fusion 2 prediction/reconciliation, Unity Headless server,
  lap-time validation, basic anti-cheat.
- **DoD:** Stable 2-player race; results verified on server; tolerable latency.

## Phase 3 — Vehicles + PCG + DDA
- **Goal:** three archetypes + procedural tracks + dynamic difficulty.
- **Deliverables:** presets for 3 cars, graded chunks (elevation/slope/exposure),
  DDA by CEI, dynamic weather affecting grip.
- **DoD:** Asymmetric balance is felt; varied tracks; difficulty adapts to flow.

## Phase 4 — Meta-game (Nakama)
- **Goal:** accounts, leaderboards, cosmetic shop.
- **Deliverables:** auth, social graph, seasonal leaderboards, vanity/customization
  (skins/decals/graffiti/garage), soft+premium currency.
- **DoD:** Player registers, competes, climbs leaderboard, buys cosmetics.

## Phase 5 — Infra (Agones/K8s)
- **Goal:** run at scale.
- **Deliverables:** Fleet + autoscaler, matchmaking, Graviton, Global Accelerator/Shield,
  `eviction.safe` for active sessions.
- **DoD:** automatic scale; no player disconnects during scale-down; DDoS protection.

## Phase 6 — LiveOps + Ops
- **Goal:** live operation and self-maintenance.
- **Deliverables:** automated events/tournaments, support bot (Fini/Pluno),
  marketing video pipeline (Veo/Runway/fal.ai/Creatify), analytics, monitoring,
  RevOps (Celigo). Every agent subject to Guardrails Framework.
- **DoD:** events publish automatically; autonomous support with clean escalation; batch campaigns.

## Parallel agent model (cross-phase)
- **Planner** — reads docs+rules, breaks into small task backlog.
- **Workers** (parallel, minimal context): Unity client · Nakama · Infra · Blender assets · LiveOps.
- **Reviewer** — checks against Rules before merge.
