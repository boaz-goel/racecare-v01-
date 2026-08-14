# backend-nakama

Nakama meta-game backend. Owns auth, social graph, leaderboards, shop, inventory, matchmaking.

## Principles
- **No direct DB access from the game** — everything via Nakama.
- Payloads use `Protobuf`/`FlatBuffers`.
- Leaderboard writes are server-validated (from authoritative game server only).
- Cosmetic-only shop/inventory; ownership enforced server-side.

## Layout (planned)
- `modules/` — Go (hot paths) / TypeScript RPCs
- `schema/` — storage collections, leaderboard configs
- `match/` — matchmaking logic (optionally Open Match)

## Rules that apply here
- `backend-nakama`, `economy-vanity`
