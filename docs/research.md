# Comprehensive Architecture Guide: Next-Generation Racing Game Project

> **Source of Truth.** This document centralizes the technical research the project is built on.
> Every agent and every Rule/Skill derives from it. Do not contradict it without an explicit update here.
> The feel design appendix is in [`design-feel.md`](design-feel.md).

## 1. Introduction and technical vision

This guide defines the architectural standard for building a 2026-grade racing title. The vision requires synthesis
between real-time multiplayer infrastructure and an ecosystem of AI agents (Agentic Dev & Ops).
The goal: a game with minimal latency, resilient cloud infrastructure, and end-to-end automation
enabling immediate marketing and operational scale.

## 2. Network and multiplayer architecture

### 2.1 Networking: Photon Fusion 2
- Required: Fusion 2 as the State Sync foundation.
- Client-Side Prediction with automatic Rollback when deviating from server data.
- Tick-based simulation for high sync rate and accurate vehicle motion prediction under variable network conditions.

### 2.2 Meta-game: Nakama
Two approaches for physics/validation; the 2026 recommendation is a hybrid:
1. **Deterministic physics in Go** inside Nakama, with `Protobuf`/`FlatBuffers` to reduce payload.
2. **Unity Headless Server** runs full simulation; Nakama = proxy/gatekeeper for Matchmaking,
   and exclusively manages accounts, social graph, and Leaderboards.

> MVP decision (see roadmap): start with **Unity Headless + Fusion 2**, and keep deterministic Go
> as a future optimization.

### 2.3 Photon vs. Nakama
| Parameter | Photon Fusion 2 | Nakama |
|---|---|---|
| Role | Real-time Multiplayer (State Sync) | Meta-game, Social, Billing & Auth |
| Data | Tick-based Prediction & Rollback | Persistent Storage, Protobuf/FlatBuffers |
| Languages | C# (Unity) | Go, Lua, TypeScript |
| Integration | Deep SDK in Game Loop | Broad API for distributed services |

## 3. Cloud infrastructure and orchestration

### 3.1 Kubernetes + Agones
- Container orchestration for game servers via `Fleet` / `GameServer`.
- **Disruption Control:** `eviction.safe = "Always"` or `"Never"` in Fleet manifest, to protect
  active sessions from Pod Eviction during scale-down/node updates.
- `priorities` (Counters/Lists) for smart scale-down that keeps servers with players.

### 3.2 Cost-performance
- **AWS Graviton (arm64):** up to 40% cost-efficiency improvement vs x86.
- **Karpenter / Fleetautoscaler:** real-time scaling, preventing over-provisioning.

### 3.3 Security and global resilience
- **AWS Global Accelerator** as edge to reduce global latency.
- **AWS Shield** for DDoS protection (L3/L4); only legitimate traffic reaches private subnets.
- Optional: Open Match for large-scale matchmaking.

## 4. Core systems and procedural development

### 4.1 PCG + DDA
- **PCG Splines:** tracks from Cubic Bezier; 2D road profile extruded along spline;
  tangent vector ensures continuity. Segments (chunks) pre-generated and graded by difficulty.
- **DDA:** monitors performance (lap times, driving errors) and parametric real-time adjustment to maintain
  "flow state". Not rubber banding that punishes good players.
- CEI (Cornering Efficiency Index) metric used to tune track structure per vehicle.

### 4.2 Physics benchmark: Assetto Corsa EVO
> Note: this is a benchmark for **visual inspiration only** (see `design-feel.md`); the game itself is arcade.
- Tyre Model (friction + dynamic temp), FFB, PBR materials.
- Checklist: active dashboard, gear/wiper animations, dynamic turbo sound, tire squeal per surface.

## 5. AI agent-based development environment

### 5.1 Rules in Cursor
- Migration to `.cursor/rules/*.mdc`, split by domain (C#, Unity, Netcode, ...).
- Context Control: specific globs per rule to prevent agent context noise.

### 5.2 MCP (Model Context Protocol)
**MCP Unity** (`CoderGamester/mcp-unity`) — core tools:
- `batch_execute` (atomic + rollback), `recompile_scripts`, `run_tests`,
  `update_component`, `create_prefab`, `create_scene`, `create_material`.
- Resources: `unity://scenes-hierarchy`, `unity://gameobject/{id}`, `unity://logs`, `unity://tests/{mode}`.
- Connection: WebSocket on port 8090; Node.js 18+; Unity 6+.

**MCP Blender** (blender.org Lab / blender-mcp) — model cleanup, data-block renaming,
polygon reduction by frame-rate, outlier analysis (poly-count vs on-screen size).
> Security warning: Blender MCP server runs LLM code without guards — run in an isolated environment.

## 6. LiveOps, support, and revenue management (RevOps)

### 6.1 RevOps
- **Celigo:** CRM/ERP/billing orchestration, real-time Upsell detection.

### 6.2 Technical support (see `tooling-vendors.md` for full comparison)
- **Fini:** reasoning-first, 98% accuracy, zero-hallucination, PCI-DSS L1, 48h deploy.
- **Helpshift:** in-game SDK for Unity (automatic player metadata), MAU pricing.
- **Pluno:** complex technical tickets, learns from past tickets, Jira/Slack integration.

### 6.3 AI Agent Guardrails Framework (required for every autonomous agent)
- **Use Case** — clear scope boundaries.
- **Systems Touched** — which systems are accessible.
- **Fields Allowed to Write** — hard limit on writable fields.
- **Confidence Threshold** — confidence bar (e.g. 90%) for autonomous action.
- **Rollback Method** — restore prior state on error.

## 7. Video marketing and creative automation

### 7.1 Video engines (decision matrix)
| Tool | Type | Unique capability |
|---|---|---|
| Google Veo 3 | Generative API | cinematic video with built-in sound (audio native) |
| Runway | Generative API | artistic control, motion graphics, camera control |
| fal.ai | Inference Platform | 600+ models on one endpoint, custom CUDA kernels |
| Creatify | Workflow API | URL-to-Video, batch, TikTok/YouTube formats |

### 7.2 Campaign automation
Batch Mode to create hundreds of ad variants; autonomous localization (language/avatars) per network.

## 8. Appendix: links and resources
- Photon Fusion 2 — Networking & Prediction: https://doc.photonengine.com/fusion/current
- Agones (Fleet/GameServer): https://agones.dev/site/docs/
- AWS — Game servers on K8s (Agones + Open Match, Graviton, Global Accelerator/Shield):
  https://aws.amazon.com/blogs/gametech/developers-guide-to-operate-game-servers-on-kubernetes-part-2/
- Nakama: https://heroiclabs.com/docs/nakama/
- MCP Unity: https://github.com/CoderGamester/mcp-unity
- Blender MCP: https://www.blender.org/lab/mcp-server/
- awesome-cursorrules: https://github.com/PatrickJS/awesome-cursorrules
- Fini (gaming support): https://www.usefini.com/guides/best-ai-customer-support-platforms-gaming-companies
- Pluno (Zendesk agents): https://pluno.ai/blog/best-ai-agents-for-zendesk-2026
- AI video platforms: https://monday.com/blog/ai-agents/ai-for-video-creation/
- Video generation APIs: https://creatify.ai/blog/most-powerful-ai-video-generation-apis
