---
name: generate-liveops-event
description: Generates LiveOps events and tournaments with themes, cosmetic rewards, shop bundles, missions, and leaderboard rules. Use when planning events, seasonal content, tournaments, promos, or engagement campaigns for the racing game.
---

# Generate LiveOps Event

Aligns with `liveops-events` rule and `docs/business-plan.md`. Rewards are **cosmetic only**.
If run by an autonomous agent, apply the Guardrails Framework (`docs/research.md §6.3`).

## Workflow
1. Trigger/context: calendar slot, engagement dip, season, or partnership.
2. Define theme (biome/holiday/nation/brand) and duration.
3. Define mechanics: race format, qualifying, leaderboard rules, anti-cheat notes.
4. Define **cosmetic rewards** by tier + shop bundle (skins/decals/graffiti/trails).
5. Define missions/challenges and progression.
6. Define marketing hook + which video pipeline (Veo/Runway/fal.ai/Creatify).

## Output template
```
Event: <name> | Theme: <...> | Duration: <...>
Format: <race/leaderboard rules>
Rewards (cosmetic): T1 <...> / T2 <...> / T3 <...>
Shop bundle: <items + framing> (no power)
Missions: <list>
Marketing: <hook> via <video engine> (batch per network)
```
