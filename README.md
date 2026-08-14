# Cars Project — Next-Gen Online Racing

Competitive, cross-platform (PC + high-end mobile) online racing where **skill alone wins**.
Arcade presentation, skill-demanding driving, cosmetic-only monetization.

## Start here (source of truth)
- **[`docs/START-HERE-he.md`](docs/START-HERE-he.md)** — **מדריך התחלה מפורש** (פתיחת פרויקט → בניית מסלול → Play → APK)
- **[`docs/PLAYBOOK-FINAL-PRODUCT-he.md`](docs/PLAYBOOK-FINAL-PRODUCT-he.md)** — **מדריך איגוד מוצר**: כל הבקשות מהשיחה + פקודות חוזרות + ZIP + צ'קליסט
- [`docs/research.md`](docs/research.md) — technical architecture (source of truth)
- [`docs/design-feel.md`](docs/design-feel.md) — game feel & design decisions
- [`docs/architecture.md`](docs/architecture.md) — system layers & responsibilities
- [`docs/roadmap.md`](docs/roadmap.md) — phased development plan
- [`docs/business-plan.md`](docs/business-plan.md) — monetization, marketing, LiveOps
- [`docs/tooling-vendors.md`](docs/tooling-vendors.md) — vendor choices (support, video, MCP)

## Tech stack
- **Client:** Unity 6 (C#) + Photon Fusion 2 (prediction/rollback)
- **Meta-game:** Nakama (auth, social, leaderboards, shop)
- **Server:** Unity Headless (authoritative simulation)
- **Infra:** Kubernetes + Agones on AWS Graviton; Global Accelerator + Shield
- **Dev pipeline:** Cursor Rules/Skills + MCP (Unity, Blender)
- **Ops:** Celigo (RevOps), Fini/Helpshift/Pluno (support), Veo/Runway/fal.ai/Creatify (video)

## Repo layout
| Path | Purpose |
|---|---|
| `Assets/_Project/` | Unity 6 client + Fusion 2 (project at repo root, ns `RacingProject`) |
| `game-server/` | Unity Headless authoritative server |
| `backend-nakama/` | Nakama modules, schema, RPCs |
| `infra/` | K8s + Agones manifests, autoscaling |
| `tools-blender/` | asset optimization + MCP automation |
| `liveops/` | events, marketing, support flows |
| `docs/` | source-of-truth documentation |
| `.cursor/` | rules, skills, mcp.json |

## Working with agents
Hierarchy: **Planner → Workers (parallel) → Reviewer**. Each worker gets minimal context
(one task + relevant rule/skill). Autonomous agents must follow the Guardrails Framework
(`docs/research.md §6.3`). See `.cursor/rules/agent-workflow.mdc`.

## MCP setup (quick)
1. Install MCP Unity in Unity via Package Manager git URL: `https://github.com/CoderGamester/mcp-unity.git`
2. In Unity: **Tools > MCP Unity > Server Window > Start Server** (port 8090).
3. Update the package-cache hash in [`.cursor/mcp.json`](.cursor/mcp.json) (replace `REPLACE_WITH_HASH`),
   or use the Editor's "Configure Cursor (Project)" button.
4. Blender MCP: run in an **isolated environment only** (it executes LLM code without guards).

## Current status
Phase 0 (Foundation) complete: docs, rules, skills, MCP config, repo scaffold.
Next: Phase 1 — Driving Prototype (single car, single spline track, Driving Feel Designer v0).
