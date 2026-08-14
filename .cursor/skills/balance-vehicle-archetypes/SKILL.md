---
name: balance-vehicle-archetypes
description: Proposes and reviews balanced stats/presets for the three vehicle archetypes (Apex Speedster, Cornering Specialist, GT Hybrid). Use when tuning vehicle handling, speed, grip, drift, boost, or balancing cars against track types.
---

# Balance Vehicle Archetypes

Aligns with `vehicle-archetypes` and `game-feel` rules. Balance via physical ability, never pay-to-win.

## Workflow
1. Identify the three presets and their intended role (straights / corners / versatile).
2. Propose values for: `topSpeed`, `acceleration`, `grip`, `driftStrength`, `weightTransfer`,
   `bodyRoll`, `boost`, `surfaceGripModifiers`.
3. For **every** value, give a one-line **balance rationale** (scenario it helps/hurts).
4. Check rock-paper-scissors across track types from `track-pcg-dda` (straights/twisty/mixed).
5. Flag any archetype that is strictly better; fix the asymmetry.

## Output template
```
Archetype: <name> (role)
  topSpeed: <v>   // rationale
  grip: <v>       // rationale
  driftStrength: <v> // rationale
  ...
Matchup check: Speedster vs Cornering vs Hybrid on [straight|twisty|mixed]: <who wins, why>
```

Each archetype is a preset in the Driving Feel Designer; keep values editable there.
