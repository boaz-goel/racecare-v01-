# Architecture — System Structure

> Derived from [`research.md`](research.md). Describes layers, responsibility boundaries, and data flow.

## Top-level layers
```
┌─────────────────────────────────────────────────────────────┐
│ Client (Unity 6, C#)                                         │
│  Gameplay · Vehicle Physics · Camera · VFX · UI · Input      │
│  Fusion 2 (prediction/rollback) · Nakama client SDK          │
└───────────────┬─────────────────────────────┬───────────────┘
                │ realtime (Fusion 2)          │ meta (Nakama API)
┌───────────────▼──────────────┐  ┌────────────▼───────────────┐
│ Game Server (Unity Headless) │  │ Nakama (Meta-game)          │
│  Authoritative simulation    │  │  Auth · Social · Leaderboard│
│  Lap/checkpoint validation   │  │  Shop · Inventory · Match    │
│  Anti-cheat checks           │  │  Protobuf/FlatBuffers        │
└───────────────┬──────────────┘  └────────────┬───────────────┘
                │                                │
┌───────────────▼────────────────────────────────▼─────────────┐
│ Infra: Kubernetes + Agones (Fleet) · Graviton/arm64           │
│  Karpenter · Global Accelerator · Shield (DDoS)               │
└──────────────────────────────────────────────────────────────┘
                │
┌───────────────▼──────────────────────────────────────────────┐
│ LiveOps & Ops: events · RevOps (Celigo) · Support (Fini/Pluno)│
│  Marketing video (Veo/Runway/fal.ai/Creatify) · Analytics      │
└──────────────────────────────────────────────────────────────┘
```

## Responsibility boundaries (hard rules)
1. **Race results are server-authoritative only.** Client never decides lap time, checkpoint, speed, collision.
2. **All DB access goes through Nakama.** No direct game-to-DB connection.
3. **Cosmetic economy only.** No selling competitive advantage.
4. **Every autonomous agent is subject to the Guardrails Framework** (see `research.md §6.3`).

## Client modules (Unity)
- `Gameplay` — race loop, lap/checkpoint, state.
- `VehiclePhysics` — archetypes, weight transfer, drift, surface grip, Driving Feel Designer.
- `Camera` — Cinemachine, drone-chase, replay/highlight.
- `Track` — PCG splines, chunks (elevation/slope/exposure), weather.
- `Net` — Fusion 2 integration, prediction/reconciliation.
- `Economy` — vanity/customization, shop client, inventory.
- `UI` — HUD, menus, garage.
- `Telemetry` — overlay + analytics hooks.

## Repo folders (Monorepo)
| Folder | Contents |
|---|---|
| `Assets/_Project/` | Unity 6 project + Fusion 2 (repo root, namespace `RacingProject`) |
| `game-server/` | Unity Headless server build/config |
| `backend-nakama/` | modules (Go/TS), schema, RPCs |
| `infra/` | K8s + Agones manifests, Fleet, autoscaling |
| `tools-blender/` | scripts + MCP automation for assets |
| `liveops/` | events, marketing, support flows |
| `docs/` | source of truth (this doc + research/design/roadmap/business) |
| `.cursor/` | rules + skills + mcp.json |
