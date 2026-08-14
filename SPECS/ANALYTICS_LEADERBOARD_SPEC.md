# RACEQUEST ANALYTICS & LEADERBOARD SPEC

## Local Leaderboard (MVP)
Tracks best times per track, per difficulty. Stores locally (PlayerPrefs/JSON). Top 5 fastest lap times.
**Status: TODO** — `LapTracker.BestLapTime` exists per session; persistence missing.

## Player Stats Tracked
Races completed, total distance, average lap time, best lap, playtime, win rate.

## In-Game Analytics
Each race logs: player name, vehicle, track, difficulty, time, best lap, crashes, drifts.

## Leaderboard Screen
Filter by track and difficulty. Shows rank, name, time, vehicle. Simple arcade style.

## MVP Build
Everything stores locally. Ready to push to a backend later (master plan: Nakama at G6)
for online leaderboards and multiplayer.
