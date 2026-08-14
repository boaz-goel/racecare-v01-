# Ignition Cup — Scenario Guide

**The local 4-round championship over the bot grid.** This is the
"local tournaments" scenario from RACEQUEST_NETWORKING_SPEC Layer 1, running
today on Layer 3 (offline bots), with points math that ports unchanged to the
V2 online cup. It doubles as TEST_LAB §7D tooling: the X-10 autopilot can race
the whole championship hands-free and every round writes telemetry.

> **Phase note (GAME_SPEC §5):** tournaments proper are V2. The Ignition Cup is
> built as an offline exhibition + test-lab harness, which is V0-legitimate:
> it exercises the core loop across four venues and produces the calibration
> data workflow D asks for. No backend, no accounts, no monetization.

---

## 1. The calendar — four rounds, four locations

| Round | Track (player-facing) | Location flavor | Scene | Built by |
|---|---|---|---|---|
| 1 | **Static Alley** | City circuit — the walls have opinions | `Race_StaticAlley` | `TrackCityCircuit` |
| 2 | **Vulture Pass** | Canyon rally — high desert, no mercy | `Race_VulturePass` | `TrackCanyonRally` |
| 3 | **Driftwood Bay** | Tropical sprint — paradise at 300 | `Race_DriftwoodBay` | `TrackTropicalSprint` |
| 4 | **Tropicana Downhill** | The mountain finale — all downhill from here | `Race_TropicanaDownhill` | `TropicanaDownhillBuilder` |

Every round: 3 laps, standing start, 13 cars (you + 12 rivals), F1 grid with
the player on pole. Positions lock the moment the player crosses the line.

**Single-scene fallback:** if a round's scene isn't in the build,
`TournamentSeries.CurrentRoundScene()` falls back to the default race scene —
a 4-heat cup at one venue. The APK works either way; bake the scenes to get
the full tour (menu 36, below).

## 2. The cast (STORY_WORLD §3 — beating a character beats a number)

Grid slot = skill tier (BotGridBuilder bakes fastest-first):

| Slot | Rival | Tier | Result-screen line |
|---|---|---|---|
| Bot_0 | **X-10** | Ace (perfect line, 330 km/h) | "Telemetry says you hesitated at turn 4." |
| Bot_1 | **Dana "Apex" Ruiz** | Ace | "Clean race. Try braking later at 3." |
| Bot_2 | **"Granny" Okafor** | Ace | "In my day the cliff section was uphill." |
| Bot_3 | **T-BONE** | Midfield | "RECALCULATING. YOU WERE FASTER. IMPOSSIBLE." |
| Bot_4 | **Bo Willems** | Midfield | "I regret nothing. Rematch?" |
| Bot_5 | **Juno Vale** | Midfield | "Still warming up." |
| Bot_6 | **Rex Marlow** | Midfield | "Doors were closed. All of them." |
| Bot_7 | **Sable Cruz** | Chaser | "Daylight slows me down." |
| Bot_8 | **Petra Stahl** | Chaser | "The model predicted P7. Insulting." |
| Bot_9 | **Twitch Ramos** | Chaser | "Those corners came out of nowhere." |
| Bot_10 | **Milo Beck** | Backmarker | "Personal best. Again." |
| Bot_11 | **Lap-One Lonnie** | Backmarker | "Wait till lap one ends." |

**X-10** is the headline rival: the test-lab prototype bot. The same profile
drives the player car when the autopilot is on (races are then labeled
"YOU (X-10 PILOT)" — honest, never on your own leaderboard as you).

## 3. Points (transparent, no RNG — GAME_DESIGN hard lines)

F1 scale, top 10 score: **25 · 18 · 15 · 12 · 10 · 8 · 6 · 4 · 2 · 1.**
Finishing order is the only input. Ties in the championship break by earlier
better finish. The standings table shows ROUND and TOTAL columns after every
race; the math is visible, always.

## 4. How to run it

### On the phone (player path)
1. Main menu → **IGNITION CUP** (starts round 1, or resumes: the button reads
   "CUP — ROUND N/4" when a championship is mid-flight — state survives app
   restarts).
2. Race. Standings table appears at the finish: POS · RACER · ROUND · TOTAL.
3. **NEXT: <track>** → next round. **PIT OUT** → menu (cup persists).
4. After round 4: **CROWN THE CHAMPION** → winning cutscene (rising orbit,
   fireworks, gold title card — tap to skip) → final classification →
   **BACK TO THE PADDOCK**.

### Hands-free (X-10 drives — soak test / calibration / demo)
- **Editor:** `Tools/Racing Project/70 Diagnostics/57 · Run Ignition Cup
  (X-10 Autopilot)` — arms autopilot + a fresh cup, opens round 1, enters
  Play. The standings screen auto-advances every round; stop Play after the
  champion table. `58 · Reset Ignition Cup State` clears everything.
- **Phone:** Settings → **X-10 AUTOPILOT: ON**, then IGNITION CUP. The phone
  races itself; standings auto-advance.

### LAN scenario (RACEQUEST_NETWORKING_SPEC Layer 1)
`LanRaceSession` deactivates every bot except drivers on "PlayerCar" — so a
phone with X-10 AUTOPILOT ON that joins/hosts a **LAN RACE** is a bot
competitor in the lobby. Scenario: two phones on one Wi-Fi, one human + one
X-10 phone, head-to-head. (Networked cup standings are V2 — today the cup
itself is per-device.) `70 Diagnostics/55 · LAN Self-Test` remains the
loopback harness for the network stack itself.

### Editor menus added by this feature
| Menu | What it does |
|---|---|
| `10 Tracks/36 · Bake Ignition Cup Scenes (4)` | Rebuilds each cup track, respawns the grid, saves `Race_*.unity` copies, registers them in Build Settings, leaves the ship scene on Tropicana + grid |
| `70 Diagnostics/57 · Run Ignition Cup (X-10 Autopilot)` | Full hands-free championship in Play mode |
| `70 Diagnostics/58 · Reset Ignition Cup State` | Clears cup save + autopilot toggle |

## 5. Data collected every round (TEST_LAB: measure, don't guess)

`rq_tournament_report.csv` — appended per round, one row per racer:

```
cup_round,track,scene,position,racer,is_player,points,
player_best_lap_s,player_race_time_s,player_lap_times_s,date
```

- **Device:** `Application.persistentDataPath/rq_tournament_report.csv`
  (pull via `adb`; `driver.ps1 telemetry` tails the live [TRACK]/[CUP] logs).
- **Editor:** mirrored to the project root next to `rq_feel_telemetry.csv`.

Player lap times are pipe-separated in `player_lap_times_s` so consistency
(σ) per round is computable without extra tooling. Cross-reference the feel
probe (menu 95) for 5 Hz driving-dynamics traces on the same tune.

## 6. Files (all in `Assets/_Project/Scripts/`)

| File | Role |
|---|---|
| `GameFlow/TournamentSeries.cs` | Championship state machine: rounds, F1 points, persistence (`rq_cup_state`), standings |
| `GameFlow/TournamentRoster.cs` | The cast — 12 rivals mapped to grid tiers |
| `GameFlow/TournamentDirector.cs` | Race-scene orchestrator: tags cast, watches finish, records results |
| `GameFlow/TournamentTelemetry.cs` | Per-round CSV writer |
| `Vehicle/RacerIdentity.cs` | Name tag component (standings read rivals, not "RACER 7") |
| `Vehicle/XTenAutopilot.cs` | Installs the ace bot profile on the player car |
| `UI/TournamentStandingsScreen.cs` | Points table + round flow + champion handoff |
| `CameraRig/TournamentVictoryCinematic.cs` | The winning cutscene |
| `Editor/TournamentSceneBaker.cs` | Menu 36 |
| `Editor/TournamentAutoRun.cs` | Menus 57/58 |

Existing systems it rides on (unchanged behavior outside cup rounds):
`SplineFollowBotDriver`/`BotPathFollowCore` (driving), `BotGridBuilder`
(grid), `LapTracker`/`Checkpoint` (laps), `RacePositionTracker` (order),
`RaceAnalytics` (per-track leaderboard), `RaceResultsScreen` (non-cup
results), `LanRaceSession` (LAN).
