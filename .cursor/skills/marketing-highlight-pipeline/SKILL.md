---
name: marketing-highlight-pipeline
description: Turns captured in-game highlight moments into marketing videos and batch ad variants across networks using AI video APIs. Use when planning marketing clips, highlight reels, ad campaigns, or social video automation for the game.
---

# Marketing Highlight Pipeline

Aligns with `liveops-events` rule and `docs/tooling-vendors.md`. If autonomous, apply the
Guardrails Framework (`docs/research.md §6.3`).

## Pipeline
1. **Capture:** server records "highlight moments" (overtakes, cliff-edge saves, photo finishes).
2. **Select engine by need:**
   - `fal.ai` — single inference layer, 600+ models, swap without re-integration.
   - `Veo 3` — cinematic hero content with native audio.
   - `Runway` — fine motion/camera control.
   - `Creatify` — URL-to-Video + **batch** ad variants for TikTok/YouTube (Games use-case).
3. **Generate:** cinematic hero cut + batch short-form variants.
4. **Localize:** batch per network (language/format/aspect ratio).
5. **Handle async:** webhooks/polling, asset storage + CDN, version tracking.

## Output template
```
Moment: <type> | Goal: <awareness/UA/retention>
Hero cut: <engine> (audio?) — <duration>
Batch variants: <count> via Creatify — networks: TikTok/YT/Reels — locales: <list>
Async: <webhook/polling> | Storage: <where>
```
