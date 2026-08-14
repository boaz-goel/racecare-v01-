# game-server

Unity Headless authoritative server (Fusion 2 host). Owns the truth for all race outcomes.

## Responsibilities
- Authoritative physics simulation (tick-based).
- Validate lap time, checkpoint order/progression, max speed, collisions.
- Anti-cheat: average speed / track progress / timing vs tick history.
- Report validated results to Nakama (leaderboards).

## Rules that apply here
- `netcode-fusion2`, `csharp-unity`

> MVP approach (`docs/research.md §2.2`): Unity Headless + Fusion 2.
> Deterministic Go physics in Nakama is a future optimization, not MVP.
