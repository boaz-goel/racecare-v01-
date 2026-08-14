# infra

Kubernetes + Agones game-server orchestration on AWS.

## Key decisions (`docs/research.md §3`)
- Agones `Fleet` / `GameServer`; `eviction.safe: "Always"` to protect live sessions.
- AWS Graviton (arm64) for ~40% price-performance.
- Karpenter / Fleetautoscaler for real-time scaling.
- AWS Global Accelerator (edge) + AWS Shield (DDoS); servers in private subnets.
- IaC via Terraform/Helm.

## Layout (planned)
- `agones/` — Fleet, GameServer, Fleetautoscaler manifests
- `terraform/` — EKS clusters (multi-region), node groups (arm64)
- `helm/` — Agones + (optional) Open Match values

## Rules that apply here
- `infra-agones`
