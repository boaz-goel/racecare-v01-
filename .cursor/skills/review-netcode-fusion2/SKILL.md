---
name: review-netcode-fusion2
description: Reviews multiplayer racing code for server authority, prediction/reconciliation, and anti-cheat using Photon Fusion 2. Use when writing or reviewing networking, race results, lap validation, or anti-cheat logic.
---

# Review Netcode (Fusion 2)

Enforces `netcode-fusion2` rule. Server-authoritative racing only.

## Checklist
- [ ] Server (Unity Headless host) owns truth; client only predicts.
- [ ] Tick-based simulation; physics driven by network input on fixed ticks.
- [ ] Client-side prediction **and** reconciliation (rollback) present.
- [ ] Remote players smoothed via prediction-error correction (no snapping).
- [ ] Lap time, checkpoint order, max speed, collisions **validated server-side**.
- [ ] Impossible values rejected; no client-reported results trusted.
- [ ] Payloads minimal (state, not redundant data).
- [ ] Anti-cheat: average speed / track progress / timing vs tick history.

## Output
List findings as: 🔴 Critical (must fix) / 🟡 Suggestion / 🟢 Nice-to-have, with file:line and fix.
Reject any path where the client awards wins, lap times, or leaderboard entries.
