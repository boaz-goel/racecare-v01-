# RACEQUEST SOUND DESIGN SPEC

Core Vibe: Energetic arcade racing with exaggerated, punchy F1-style engine sounds. Casual, fun, playful.

## 1. Engine Sounds
- Interior: deep, aggressive roar that scales with RPM. Exaggerated turbo whistles on acceleration.
- Exterior: slightly muted version, same character.
- **Status: partially done** — procedural V8 loop with throttle-driven revs (`EngineLoopAudio`). Turbo whistle layer: TODO.

## 2. Background Music
- One looping track per biome. Upbeat, driving rhythm. Arcade energy.
- **Status: TODO** — needs sourced tracks (see sources below).

## 3. Collision & Impact
- Hard crash: deep, satisfying thud. Light bumps: quick beep or pop. Wall scrapes: grinding metallic sound.
- **Status: TODO** — hook into `BarrierGlide` (wall contact) and `VehicleContactResolver` (car contact).

## 4. Drift Squeal
- Tire screech louder as slip angle increases. Exaggerated and fun.
- **Status: TODO** — drive from `VehicleController.SlipAmount` / `IsDrifting`.

## 5. UI Sounds
- Button click: sharp arcade beep. Menu open: whoosh. Lap complete: victory chime. Race start: countdown beeps.
- **Status: partially done** — `MenuUiAudio` has click/open. Lap chime + countdown beeps: TODO (hook `RaceCountdownHud` lights + `LapTracker.CompleteLap`).

## 6. Sound Sources
- Free: Pixabay, Uppbeat, Freesound, itch.io. Paid: GameDev Market racecar packs.

Implementation: AudioSource components, AudioMixer for volume groups, layer engine pitch with RPM values.
