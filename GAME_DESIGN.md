# GAME_DESIGN.md — Design Philosophy & Competition Bible

**Companion to ART_DIRECTION.md. This file is law for all gameplay, progression,
multiplayer, tournament, and monetization decisions.** When a feature idea conflicts
with this document, flag the conflict and propose a compliant alternative.

> **For Claude Code:** Read this before designing or implementing any game system,
> economy, UI flow, matchmaking logic, or reward. After implementing, verify against
> §7. ART_DIRECTION.md governs how things look; this file governs why they exist.

---

## 1. DESIGN PHILOSOPHY — "Only the Best Win"

**The promise:** This is a pure skill game. Every player has identical possibilities.
The only variable between first and last place is ability. We never break this promise.

**Pillars (every feature must serve at least one):**
1. **SKILL IS SOVEREIGN** — outcomes are determined by player input, never by
   purchases, luck, or stat differences. Same car performance for everyone in
   competitive modes.
2. **ONE MORE RUN** — sessions are short (60–120s races), restarts are instant
   (<1.5s from crash to restart), and the game always shows you exactly how close
   you were. Frustration comes from yourself, never from the game.
3. **VISIBLE MASTERY** — skill must be *seeable*: better lines, later braking,
   cleaner drifts. A spectator should be able to tell a good player from a great one
   in ten seconds.
4. **RESPECT THE PLAYER** — no dark patterns, no energy timers, no forced ads,
   no pay-to-win. Ever. Retention comes from the game being worth returning to.

**Skill vs. luck:** zero randomness in race outcomes — no rubber-banding, no random
item drops affecting results, no RNG physics ([balancing luck and skill](https://game-wisdom.com/general/balancing-luck-skill-modern-game-design)).
Variety comes from track rotation and conditions announced in advance (equal for all).

**Easy to learn, hard to master:** one-thumb capable controls; the skill ceiling
lives in racing craft — braking points, drift timing, boost management, line choice.
Depth from physics mastery, not input complexity. Track design includes risk/reward
routes: the fast line is always the dangerous line.

---

## 2. PSYCHOLOGY OF THE MOBILE PLAYER

Mobile reality: ~6% of players remain after 30 days; small retention gains compound
massively ([Udonis](https://www.blog.udonis.co/mobile-marketing/mobile-games/psychology-behind-user-retention)). Design for it honestly:

- **Session shape:** a full satisfying loop (menu → race → result → reward) in
  under 3 minutes. Time-to-first-race on app open: <10 seconds. No unskippable
  anything.
- **Flow:** difficulty must track skill. Matchmaking and ghost opponents stay within
  beatable-but-challenging range (target: player wins ~40–60% of close contests).
  Boredom and anxiety both kill retention.
- **Loss aversion, used honestly:** never take things away (no decaying ranks below
  a floor, no lost streaks punishing absence). Frame near-misses as progress:
  "0.3s from your best" beats "You lost."
- **The hook loop (trigger → action → variable reward → investment):** our version
  is ethical — the variable reward is *your own lap time and rank movement*, which is
  naturally variable because it's skill. Cosmetic drops are earned, never purchased RNG.
- **Streaks & habits:** daily challenge (one featured track, one attempt bonus) —
  missing a day pauses the streak, never resets it.
- **Social comparison is the engine:** every result screen shows friend/rival deltas.
  The core emotion we sell: "I can beat that guy." Leaderboards are bracketed
  (see §3) so comparison is always against reachable peers, not the world #1.
- **FOMO guardrail:** limited-time events are fine; limited-time *power* is not.
  Anything gameplay-relevant stays available forever.

---

## 3. GAME THEORY OF FAIR COMPETITION

**Rating system:** Elo-family per-player skill rating ([overview](https://en.wikipedia.org/wiki/Elo_rating_system));
for multi-player races use an Elo-MMR style generalization built for many-competitor
events ([Elo-MMR paper](https://cs.stanford.edu/people/paulliu/files/www-2021-elor.pdf)).
Practical defaults: start 1200, K=40 for first 20 races (fast placement), K=16 after.
Rating changes shown transparently after every race — players must trust the math.

**Asynchronous-first multiplayer (the mobile-smart choice):** real-time racing on
mobile fights latency and liveness; ghost racing doesn't ([Racing Ghost](https://tvtropes.org/pmwiki/pmwiki.php/Main/RacingGhost)).
Core modes:
- **Ghost duels:** race the recorded ghost of a similarly-rated real player. Feels
  live, works offline, zero latency injustice.
- **Time-trial ladders:** one track, one week, best time counts. Attempts unlimited —
  grinding attempts is practicing, which is skill, which is fine.
- **Live races** (when infra allows): 4–8 players, rating-banded lobbies (±150 Elo).

**Leaderboard design:** never show a new player rank #4,832,190. Bracket into
leagues of ~50 players at similar rating (Bronze→Silver→Gold→Champion). Weekly
promotion/demotion of top/bottom ~20%. Global boards exist but are opt-in prestige;
the *league* board is the daily emotional home.

**Protecting the ecosystem (game theory in practice):**
- Smurf resistance: fast K-factor placement + device/account heuristics.
- Anti-cheat is existential for a skill game: server-side ghost validation
  (physics-check submitted runs), replay inspection for top-100 times, shadow
  invalidation of impossible laps.
- New player protection: first 10 races are vs. ghosts selected to produce ~50%
  win rate. Nobody's first session should be a stomping.

---

## 4. TOURNAMENTS & THE COMMERCIAL LAYER

**Tournament structure (weekly cadence, seasonal arc):**
1. **Open qualifier** (Mon–Fri): time trial on the featured track. Free entry, unlimited attempts.
2. **Cutoff** (Sat): top N per league advance. Everyone who qualifies gets a collectible badge (§5).
3. **Finals** (Sun): bracketed ghost-duels or live races within rating bands.
4. **Season** (8–12 weeks): tournament points accumulate → season champion per league.

Every league has its own tournament. A Bronze player competes for the Bronze cup —
everyone has a real shot at *their* podium, while "only the best win" stays true
at every level.

**The commercial signage model (ads in the world, not in the face):** racing is the
one genre where advertising is *native* — real motorsport is covered in sponsor
logos. Monetize tournament visibility, not gameplay:
- **Trackside billboards & start/finish arches:** sellable ad inventory during
  tournaments ("The Sunday Final, presented by X"). Rendered in-world, palette-
  compliant (ART_DIRECTION §1 — sponsor assets get recolored/framed to fit).
- **Sponsor liveries:** optional sponsor decal slots on cars for tournament
  participants — opt-in, cosmetic, maybe rewarded (wear the sponsor, earn bonus
  season points or soft currency).
- **Named cups:** season trophies and collectible badges can carry sponsor names —
  that makes the *ad itself a collectible* (§5).

**Rewarded video (the only interruptive format allowed):** always opt-in, always
outside the race ([rewarded ads guide](https://adreact.com/blog/rewarded-video-ads-mobile-game-monetization/)).
Allowed placements: double the post-race cosmetic-currency payout; extra daily-
challenge attempt; unlock a bonus ghost to study (a top player's replay).
**Never:** ads for retries, ads mid-session, ads for anything that affects
competitive outcomes, forced interstitials.

**Everything else for sale is cosmetic** (liveries, trails, horns, victory
animations) — direct purchase or season pass, no loot boxes, no gacha
([no-pay-to-win monetization](https://studiokrew.com/blog/mobile-game-monetization-models-2026/)).

---

## 5. SMART COLLECTIBLES

Collectibles are **proof of skill, not products.** Their value comes from what they
say about the player. Rules:

- **Earned > bought.** The rarest items cannot be purchased at any price: podium
  liveries, sub-X-second badges, season-champion trails. Purchasable cosmetics are
  a separate, visibly different tier.
- **Smart = they carry data.** Collectibles are alive: a livery that displays your
  win count, a trail whose color deepens with your rating tier, a garage trophy
  engraved with the actual lap time and date it was earned. They update as you improve.
- **Ghost cards:** collect your own best runs as shareable items — a replay, the
  track, the time, your car's look, frozen as a card. Trade/share with friends;
  beating a friend's ghost card upgrades yours. This is the "smart collectible for
  multiplayer": the collectible *is* a challenge.
- **Tournament badges:** every qualification, podium, and cup is a permanent,
  dated, non-repeatable item (sponsor-named when applicable, §4). Season 3's cup
  can never be earned again — that's what makes it worth showing.
- **Display surfaces:** garage/profile visible to opponents in every lobby and on
  every result screen. Collectibles that no one sees are worthless — comparison is
  the engine (§2).
- **No RNG rarity.** Rarity = difficulty of the deed, not drop-table odds.

---

## 6. RETENTION LOOP (the whole system in one paragraph)

Open app → daily challenge trigger → 90-second race → result shows near-miss delta
vs. rival ghost ("0.4s behind Dana") → one more run → beat it → rating ticks up,
league board moves, maybe a smart collectible updates → tomorrow the qualifier
opens on a new track → Sunday you race your league final under the sponsor arch →
your cup sits in your garage where next week's opponents will see it. Every loop is
skill in, status out. Nothing in the loop can be bought.

---

## 7. THE FINAL CHECK (run before calling any feature "done")

1. **Fairness test** — can money change a competitive outcome anywhere? If yes, redesign.
2. **Skill test** — does RNG influence any race result? If yes, remove it.
3. **Session test** — full loop (open → race → reward) under 3 minutes? Restart under 1.5s?
4. **Respect test** — any forced ad, energy gate, punishment for absence, or dark pattern? Kill it.
5. **Comparison test** — does the feature show the player someone reachable to beat?
6. **Collectible test** — is every rare item traceable to a deed, with the deed visible on it?
7. **Trust test** — is the rating/tournament math shown transparently to the player?
8. **Coherence test** — does everything on screen still obey ART_DIRECTION.md?

---

*Sources & further reading: [Balancing luck and skill (Game Wisdom)](https://game-wisdom.com/general/balancing-luck-skill-modern-game-design) ·
[Game balance guide (GameDesignSkills)](https://gamedesignskills.com/game-design/game-balance/) ·
[Psychology of mobile retention (Udonis)](https://www.blog.udonis.co/mobile-marketing/mobile-games/psychology-behind-user-retention) ·
[Elo rating system (Wikipedia)](https://en.wikipedia.org/wiki/Elo_rating_system) ·
[Elo-MMR for multiplayer competitions (Stanford)](https://cs.stanford.edu/people/paulliu/files/www-2021-elor.pdf) ·
[Skill ratings & matchmaking intro](https://www.endlesslycurious.net/posts/2019/skill-rating-and-matchmaking-in-competitive-games/) ·
[Ghost racing pattern (TV Tropes)](https://tvtropes.org/pmwiki/pmwiki.php/Main/RacingGhost) ·
[Rewarded video ads guide (AdReact)](https://adreact.com/blog/rewarded-video-ads-mobile-game-monetization/) ·
[Mobile monetization models 2026 (StudioKrew)](https://studiokrew.com/blog/mobile-game-monetization-models-2026/)*
