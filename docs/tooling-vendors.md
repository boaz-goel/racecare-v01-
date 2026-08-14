# Tooling & Vendors — Vendor Selection

> Condensed comparison for phase-based selection. Source: uploaded research documents (June 2026).

## Customer support (AI Support)
| Vendor | Main strength | Pricing | When to choose |
|---|---|---|---|
| **Fini** | reasoning-first, 98% accuracy, zero-hallucination, PCI-DSS L1, 48h deploy | $0.69/resolution ($1,799/mo min) | Critical accuracy: refunds, bans, account recovery |
| **Helpshift** | in-game SDK for Unity/Unreal, automatic player metadata | per-MAU (~$0.01-0.05) | Built-in support for mobile games |
| **Pluno** | complex technical tickets, learning from past tickets, Jira/Slack | usage-based annual | engineering escalation, troubleshooting |
| Zendesk AI | broad omnichannel ecosystem | $115/agent + ~$1-1.5/AR | studio with existing support infrastructure |
| Intercom Fin | Custom Answers, messenger | $0.99/resolution + seats | web/app-based stacks |
| Ada | action-based (refunds/account) | custom | backend action automation |

**MVP recommendation:** Fini for accuracy + Helpshift for in-game SDK. Pluno when engineering ticket volume grows.

## Marketing video (Generative/Workflow)
| Vendor | Category | When to choose |
|---|---|---|
| **Google Veo 3** | Generative | cinematic high-fidelity + built-in sound |
| **Runway** | Generative | artistic control, camera/motion control |
| **fal.ai** | Inference (600+ models) | model flexibility, swap without re-integration, fast CUDA |
| **Creatify** | Workflow | URL-to-Video, batch, TikTok/YouTube formats, Games use-case |
| Synthesia / HeyGen | Avatar | localization, presenter, dubbing |

**Pipeline recommendation:** fal.ai as unified inference layer → Creatify for campaign automation →
Veo/Runway for cinematic hero content.

## RevOps
- **Celigo** — CRM/ERP/billing orchestration, real-time Upsell.

## MCP (Dev Pipeline)
| Tool | Use |
|---|---|
| **MCP Unity** (`CoderGamester/mcp-unity`) | Editor automation: prefabs, scenes, components, materials, run_tests, batch_execute |
| **MCP Blender** (blender.org Lab) | model cleanup, polygon reduction, data-block renaming, outlier analysis |

> Security: MCP Blender runs LLM code without guards — isolated environment only.
> Every autonomous agent is subject to the Guardrails Framework (`research.md §6.3`).
