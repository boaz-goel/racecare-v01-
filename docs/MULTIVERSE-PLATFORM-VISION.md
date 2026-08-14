# RaceQuest — Multiverse Platform Vision
**Status:** Long-term strategic vision, captured from a voice brainstorm (2026-07-09). Not a build plan — see `docs/GAME-DESIGN-DOCUMENT.md` for the concrete spec of the first multi-vehicle build, and `docs/roadmap.md` for the actual phase gates governing what gets built when.

---

## 1. The one-sentence pitch

Ship RaceQuest (the racing car game) to a shippable state first. Then treat it as a **platform, not a finished product** — spin off vehicle variants (helicopter, airplane, downhill sled...) that share one economy, one tournament system, and one living map, instead of building four separate games from scratch.

## 2. Why this is safe to plan now without slowing RaceQuest down

**Explicit decision (locked):** don't refactor the codebase into a platform abstraction now. Build RaceQuest normally. But make a small number of deliberate choices *now* — while thinking about them is easy — so that adding a second vehicle later takes weeks, not months:

- Keep player progression, leaderboard, and cosmetic systems **game-agnostic** from day one (not racing-specific)
- Parameterize vehicle physics via config rather than hardcoding (already partially true — see `Feel_RC_Buggy_Exploration.asset` pattern)
- Don't build the platform abstraction layer itself until RaceQuest has shipped and taught you where the real abstraction points are — you're guessing now, you'll know after real players.

**Sequencing rule:** ship RaceQuest Phase 0/1 first. The platform vision is a lens for a handful of "don't paint yourself into a corner" decisions, not a parallel workstream.

---

## 3. The vehicle × mechanic grid

The reusable idea: **separate the vehicle from the game mode.** Any vehicle can, in principle, play any mode — a mode is just a rule about "reach points on a map in a certain way" (reach the finish / reach checkpoints in order / reach the flag then reach base / reach scattered pickups). Detailed mode specs live in `docs/GAME-DESIGN-DOCUMENT.md §1`; the summary:

| Vehicle | Home mode | Secondary/competitive layer |
|---|---|---|
| Car | Racing (finish first) | Checkpoints, coins, flag — all worth less than winning |
| Helicopter | Collector (most coins in time limit) | Finish bonus, checkpoints, flag |
| Airplane | Checkpoint race (fastest full sequence) | Coins en route, minor race-to-gate bonus |
| Downhill sled/gyro | Distance/survival | (not yet detailed) |

## 4. Shared platform systems

- **One player profile** — XP, skill tier, cosmetics, currency — shared across every vehicle/mode, not per-game silos
- **One currency ("Credits")** — earned in any mode, spent on cosmetics anywhere. See `docs/business-plan.md` for the existing cosmetic-monetization model this extends.
- **One leaderboard/replay backend** — metric-agnostic (time, score, distance, count) so different modes can be ranked fairly
- **Tournament meta-progression** — 4-player groups accumulate points across modes toward **earned-only** cosmetic rewards (team colors, particle/smoke effects) and small, explicitly-cosmetic-or-minor mechanical boosts (~5% class effects). **Hard rule: boosts are earned through play, never purchased** — this is the skill-only pillar applied to the tournament layer specifically, and it must not be violated by a future monetization decision.
- **Remote config** — physics, difficulty, and economy values as data, not hardcoded, so tuning doesn't require a rebuild (this is the same principle already proven in this project by the `Feel_RC_Buggy_Exploration.asset` runtime-config pattern — see `docs/BUILD-AND-TEST-GUIDE.md`)

## 5. Environment reuse strategy

One base elevation mesh/topology, reinterpreted per vehicle rather than rebuilt per game:
- Racing: drives the roads
- Aerial: flies the sky corridor above the same terrain
- Helicopter: hovers/explores near ground-level structures on the same terrain
- Downhill: slides the mountain slopes on the same terrain

Weather (snow, rain, wind) as a reusable overlay system on top of the base terrain, not per-map custom work. See `docs/GAME-DESIGN-DOCUMENT.md §3` for the concrete topography design rules (technical-over-speed, off-line collectibles, risk tiers) that apply regardless of which vehicle is using the terrain.

## 6. Visual/tonal identity (proposed, not locked)

A charming, characterful, slightly-retro "toy world" tone was proposed as the thread tying every vehicle together — a cheeky RC-car-styled racer, a chunky toy-like helicopter, a small WWI-style biplane with a scarf trailing in the wind. Rationale: charm is a genuine onboarding tool (see the off-track-recovery / lost-new-player problem in `docs/GAME-DESIGN-DOCUMENT.md §6`) — a delightful world buys patience for a real learning curve. **This is a proposal, not a decision** — needs to go through the presentation/UI spec (still unwritten) before it's locked, including the open sleek-minimal vs. loud-arcade tone question.

## 7. Phased rollout (conceptual, not scheduled)

1. **RaceQuest ships** — current work, governed by `docs/roadmap.md`'s actual phase gates, not this document
2. **First variant** (likely the airplane or helicopter) — reuses the majority of the backend; proves the platform abstraction actually works with real code, not just a plan
3. **Full vehicle roster + tournament meta-progression** live
4. **Rapid mini-game templating** — only after 1-3 are proven; this is explicitly the "don't build this until you've shipped and learned" tier

## 8. Explicitly open / unscoped

- **Monetization model** — one-time purchase vs. ongoing cosmetic sales; leaning one-time-purchase given solo-dev bandwidth, not decided
- **Marketing / audience research** — the idea of an agent that monitors social media to find and characterize the target audience; a raw idea, zero scoping done
- **Exact number and identity of mini-games beyond the four vehicles above** — deliberately left open; the platform's value is that this list can grow later without a rewrite, not that it needs to be enumerated now

---

*This document is a lens for a few "don't box yourself in" decisions while building RaceQuest — it is not a commitment to build any of this on any particular timeline. When in doubt, `docs/roadmap.md` and the current Phase 0 scope in `CLAUDE.md` are the source of truth for what to actually build next.*
