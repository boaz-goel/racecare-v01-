# RACEQUEST MENU & UI STRUCTURE SPEC

## Main Menu
Options: Play, Settings, Credits, Exit.
**Status: partial** — QUICK RACE / GARAGE / TILT / QUIT exist (chunky touch theme). Settings screen + Credits: TODO.

## Play Screen
Single Player or Local Multiplayer (2–4 players).
**Status:** Single player flow exists. Local multiplayer (split screen): FUTURE (post-APK-001).

## Single Player Flow
Vehicle Select → Track Select → Difficulty Slider → Race Start.
**Status:** Garage (vehicle select) exists; Track Select + Difficulty Slider in-menu: TODO
(difficulty currently via editor menus 30/31/32).

## Vehicle Select
Show all unlocked cars with stats: speed, grip, handling. Player taps to pick.
**Status:** GarageCarSelector exists; stat bars: TODO. Skins ready: box-toy, kart, Turbo.

## Track Select
Show all biomes and tracks. Display preview, difficulty rating, lap count.
**Status: TODO** — currently one GP circuit + stadium presets.

## Difficulty Slider
Easy, Normal, Hard. Affects AI speed, track hazards, physics grip.
**Status: TODO** — bot tiers exist (`BotGridBuilder`); expose as a player-facing setting.

## In-Race UI
Lap counter, position, timer, speedometer. Clean, arcade style.
**Status: DONE** — RaceTimerHud, RacePositionsHud (P-badge + standings table), TrackMinimapHud, speed badge.

## Race End Screen
Results: position, time, best lap. Restart, menu, next race.
**Status: TODO** — LapTracker.RaceFinished + Celebrate gesture exist; results panel missing.

## Settings
Volume sliders, graphics quality, controls layout.
**Status: TODO** (tilt + auto-gas toggles exist).

## Local Multiplayer Specifics
Split screen rendering. Each player sees their own UI corner. **FUTURE.**
