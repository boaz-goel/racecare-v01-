# RaceQuest Networking Specification

> **STATUS: DESIGN SPEC — NOT YET IMPLEMENTED.**
> Photon Fusion 2 and Nakama are **not installed** in this project yet. Today the game
> ships Layer 3 only (offline bots — `SplineFollowBotDriver`). This document is the
> target architecture for multiplayer v1 (task #18). Sections marked ✅ exist today;
> everything else is to-build.

## Overview

RaceQuest multiplayer architecture supports three connectivity layers: **Local (LAN)**,
**Online (Photon Fusion 2)**, and **Bot-driven offline play** ✅. The backend uses
**Nakama** for persistent data, leaderboards, and matchmaking.

---

## Layer 1: Local Multiplayer (LAN) — Photon Fusion 2, Peer-to-Peer

* All players connect via local WiFi; no server required
* State authority: shared across all peers
* Latency: under 50ms on LAN
* Perfect for: same-room play with friends, local tournaments

### Implementation

* `NetworkRunner` spawns on scene load
* Players join via session code or auto-discovery
* Vehicle input synced via `NetworkInputData` struct
* Vehicle position, rotation, and wheel state replicated via NetworkProperties
* Lap completion and collision events broadcast via RPC

```
NetworkInputData
  - steering: float
  - throttle: float
  - brake: float
  - handbrake: bool

VehicleNetworkBehaviour (NetworkBehaviour)
  - [Networked] public NetworkBool isLocalPlayer { get; set; }
  - [Networked] public float3 networkPosition { get; set; }
  - [Networked] public float3 networkRotation { get; set; }
  - OnInput() : handle local input
  - FixedUpdateNetwork() : apply networked state
```

---

## Layer 2: Online Multiplayer — Fusion 2 Dedicated Server + Nakama

* Players connect to a headless Unity server instance on a VPS (Railway)
* Server has full state authority; clients send input only
* Server broadcasts vehicle state at 20 Hz (50ms); clients interpolate
* Latency: 100–200ms depending on geography

### Nakama Integration

* User authentication and account management
* Persistent leaderboards and race-result storage
* Matchmaking queue management
* Real-time notifications

```
NakamaBackend
  - Initialize session on app start
  - Store player ID and session token
  - Sync race results post-match
  - Fetch leaderboard every 30 seconds
  - Listen for leaderboard update notifications

RaceResult (Nakama StorageObject)
  - playerID: string
  - trackName: string
  - lapTime: float
  - timestamp: long
  - difficulty: int
  - vehicleType: string
```

Example race result POST:

```json
{
  "playerID": "player123",
  "trackName": "Tropicana_Downhill",
  "lapTime": 118.43,
  "difficulty": 2,
  "vehicleType": "race-future",
  "timestamp": 1720300800
}
```

### Data Persistence (Nakama collections)

* `users` — player profiles, cosmetics, preferences
* `race_results` — lap times, track, difficulty, timestamp
* `leaderboards` — ranked times per track per difficulty
* `friends` — social graph for invites

---

## Layer 3: Bot Layer (Offline) ✅ EXISTS TODAY

Implemented as `SplineFollowBotDriver` + `BotGridBuilder` (menu 34):

* Bots follow `TrackPathWaypoints` with per-tier speed targets (238–326 km/h)
* Top-3 bots run a perfect-line mode (apex bias, corner 0.92, lookahead 42)
* Off-road recovery (re-entry at 85 km/h when >11.5m off line)
* Steering wander fades out above 240 km/h for realism
* No networking required — track testing, learning, offline play

---

## Race Modes

| Mode | Players | Networking | Leaderboard | Status |
|------|---------|-----------|-------------|--------|
| 1 · Practice | 1 + bots | none | no | ✅ exists (current game) |
| 2 · Time Attack | solo (or 1v1) | Nakama only (async) | global, per track+difficulty | to build |
| 3 · Head-to-Head | 2–4, LAN | Fusion 2 P2P | local only | to build |
| 4 · Online Ranked | 2–8 | Fusion 2 server + Nakama | global ranked (ELO optional) | to build |

## Networking Flow

### Match startup
1. Player selects mode and track
2. Online: query Nakama for matches → matchmaking queue; Local: create Fusion session → session code → invite friends
3. Nakama broadcasts match start; Fusion server initializes race state

### During race
1. Each client sends input to server every frame
2. Server applies input, runs authoritative physics
3. Server broadcasts vehicle state at 20 Hz; clients interpolate
4. Lap completion detected server-side, broadcast to all clients
5. Real-time leaderboard updates via Nakama notifications

### Match end
1. Server collects final lap times → writes results to Nakama storage
2. Global leaderboard updated; all players notified of final rankings
3. Cosmetic rewards awarded (cosmetics only — no pay-to-win, ever)

## Notification System (via Nakama)

* "Player beat your time" → alert the previous holder (the crew-league hook)
* New leaderboard rank achieved → banner notification
* Friend entered a match → invite to spectate
* Matchmaking found a game → join button

```
NotificationManager
  - Subscribe to Nakama real-time notifications
  - OnLeaderboardUpdate() : check if player affected
  - OnMatchComplete() : display results screen
  - Queue notifications for UI popup
```

## Security & Cheat Prevention

* Server-authoritative physics; client predicts locally for responsiveness only
* Server rejects impossible inputs (speed > max, instant direction changes, teleports)
* Suspicious patterns flagged (instant lap times) → lap replay stored for review
* Rate limiting on Nakama API calls; TLS to Nakama; session tokens expire after 1 hour

## Deployment

* Fusion 2 server: headless Unity build on Railway VPS
* Nakama server: Docker container on the same VPS (bundled PostgreSQL)
* CDN: Addressables for asset delivery (later)

## Implementation Order (next steps)

1. Import Fusion 2 SDK, configure AppId
2. `VehicleNetworkBehaviour` state sync on top of existing `VehicleController`
3. Nakama running locally (Docker) for development
4. Leaderboard UI pulling live Nakama data (reuse crew-league design from the product wrap)
5. LAN Head-to-Head (Mode 3) first — it needs no backend
6. Matchmaking + dedicated server (Mode 4) last

## Deployment Checklist

- [ ] Photon Fusion 2 installed and configured
- [ ] Nakama server running on Railway VPS
- [ ] Nakama database seeded with empty leaderboards
- [ ] NetworkRunner prefab set up for Fusion 2 mode detection
- [ ] VehicleNetworkBehaviour replicated to all vehicles
- [ ] NakamaBackend singleton initialized on app start
- [ ] Leaderboard UI wired to live Nakama data
- [ ] Notification system tested on all notification types
- [ ] Time Attack tested (local and online)
- [ ] Head-to-Head tested on LAN
- [ ] Build tested on Android phone
