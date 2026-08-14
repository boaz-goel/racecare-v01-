# MARKETING_OPS.md — User Acquisition & Monetization Plan

**Companion to GAME_DESIGN.md (rules), ART_DIRECTION.md (look), CAR_DESIGN_PIPELINE.md
(content factory). This file is law for how the game finds players and makes money.**
Monetization here NEVER overrides GAME_DESIGN §1: no pay-to-win, no forced ads,
skill is sovereign. Marketing sells the truth: *the fairest racer on your phone.*

> **For Claude Code:** Read this before building store assets, analytics events,
> ad placements, pricing, share features, or live-ops content. Every feature that
> touches acquisition or revenue must map to a line in this doc.

---

## 1. POSITIONING & NORTH STAR

**One-line pitch:** *"90 seconds. Same car as everyone. Only skill wins."*

**Positioning:** the anti-pay-to-win racer. Most mobile racers sell upgrades; we
sell nothing that wins races. This is rare, and it IS the marketing message —
fairness is our moat, and the dev story ("I built this myself with AI tools") is
the content engine.

**Audience (in priority order):**
1. **Lapsed arcade racers** (25–40): grew up on kart/arcade racers, quit mobile
   racing because of pay-to-win. Message: "the racer that respects you."
2. **Competitive mobile players** (16–30): leaderboard chasers from .io/skill
   games. Message: "prove it — beat my ghost."
3. **Racing-content viewers**: watch speedrun/racing content on TikTok/YouTube.
   Message: near-miss clips, mastery clips.

**North-star metric:** weekly qualified racers (players who set ≥1 tournament
qualifier time that week). It compounds: it measures fun, retention, and the
tournament economy all at once.

---

## 2. THE USER EQUATION (acquisition plan)

The whole business reduces to one inequality — every decision feeds a variable:

```
LTV  >  CPI × 3        (revenue per player must be ≥3× cost to acquire them)
LTV  =  ARPDAU × avg. lifetime days      ← raised by GAME_DESIGN (retention)
CPI  ↓  as organic share ↑               ← raised by this doc (content + ASO + virality)
```

Racing-genre 2026 reality: CPI ≈ **$3.50 iOS / $2.50 Android** ([2026 CPI benchmarks](https://gamegrowthadvisor.com/blog/2026-03-17-user-acquisition-cpi-benchmarks-2026/)).
Solo/indie rule: **organic first, paid only after the retention gates in §3 pass** —
paid UA on a leaky product burns money ("a $6 CPI with $18 LTV beats a $1.50 CPI
with $2 LTV every time" — same source).

### 2.1 Phase 0 — Pre-launch (now → soft launch)

- **Build in public.** 2–3 posts/week of dev content: Blender MCP timelapses,
  before/after juice clips, "AI built this track" videos. Platforms: TikTok +
  YouTube Shorts + X. The near-miss and sense-of-speed footage (ART_DIRECTION §3.4)
  is inherently clippable — every devlog ends with 5s of raw gameplay at speed.
- **Community home:** Discord from day one — playtest keys, track-of-the-week
  votes, ghost-time bragging channel. Target: 500 members before soft launch.
- **Waitlist page:** one screen, the pitch line, gameplay loop video, email +
  platform capture. Store pre-registration when store pages are live.

### 2.2 ASO (the free CPI reducer)

- **Title:** name + hook keyword ("<Name>: Skill Racing").
- **Keywords:** skill racing, fair racing, no pay to win, time trial, ghost racing,
  arcade racer, multiplayer racing, tournament.
- **Screenshots** (palette-perfect, ART_DIRECTION §1): 1) race at full speed with
  FOV/speed-lines active, 2) "SAME CAR. ONLY SKILL." vs-screen, 3) league
  leaderboard, 4) garage with earned skins + deed decals, 5) Sunday final under
  sponsor arch. First screenshot autoplays as video where supported: 15s of the
  core loop.
- **Icon:** player car front-on, Ignition Orange on Asphalt Indigo, no text.
- A/B test icon + first screenshot monthly; ASO is a loop, not a task.

### 2.3 Built-in virality (product features that lower CPI — build these)

- **Ghost-card sharing** (GAME_DESIGN §5): every result screen has "Challenge a
  friend" → deep link that installs/opens straight into racing your ghost. This is
  THE growth loop: a challenge is a better ad than an ad.
- **Auto-replay clips:** one-tap export of last 10s (crash, overtake, finish) with
  game logo watermark — vertical format, ready for TikTok/Shorts/WhatsApp.
- **Rival invites:** "Your league needs one more racer" invite with a named rival slot.
- Target: ≥25% of new installs from invites/shares by month 3.

### 2.4 Paid UA (only after §3 gates pass)

Start $500–1k/month test budgets. Channel mix per benchmarks: ~50% Meta (stable),
~25% Google UAC (intent), ~25% TikTok (cheap reach, native content style — reuse
the organic clips as ads verbatim). Creative = real gameplay only; fake-gameplay
ads poison retention and violate the respect pillar. Kill any channel with
LTV:CPI < 3 after a 2-week cohort read.

---

## 3. METRICS, TARGETS & GATES

Benchmarks: average mobile D1 25–30%, good 35–40%; D7 good 18–22%; D30 good 8–10%
([retention benchmarks](https://appagent.com/blog/mobile-game-retention-benchmarks/)).
Our gates (competitive-arcade targets):

| Gate | Metric | Minimum to proceed | Green |
|---|---|---|---|
| G1: Fun | D1 retention | 30% | 40% |
| G2: Habit | D7 retention | 15% | 20% |
| G3: Hooked | D30 retention | 6% | 10% |
| G4: Loop | Avg races/DAU | 4 | 7 |
| G5: Social | % DAU racing a real ghost | 30% | 50% |
| G6: Economy | ARPDAU | $0.03 | $0.08 |
| G7: Growth | Organic install share | 40% | 60% |

**Soft launch:** one small English-speaking market (e.g. Canada/Nordics or
Philippines for cheap volume), 4–6 weeks, iterate until G1–G4 pass → then global
launch + paid UA. **Analytics events to instrument from day one:** install source,
FTUE completion, first race, races/session, session length, qualifier set, ghost
challenge sent/accepted, ad watched (placement), purchase (item, tier), D1/D7/D30
cohort flags.

---

## 4. MONETIZATION PLAN

Four streams, ordered by expected share. All obey GAME_DESIGN §4: cosmetic-only,
opt-in ads, nothing competitive for sale.

**1. Rewarded video (~40–50% of revenue early).** Placements (all opt-in, never
in-race): double post-race cosmetic-currency payout · +1 daily-challenge attempt ·
unlock a top player's ghost replay to study · 2× season-pass point boost for next
3 races. Cap: 5 rewarded views/player/day (protects experience AND eCPM).
Expected: at 1–2 views/DAU and typical rewarded eCPMs (~$10–25 US), this is the
early ARPDAU workhorse ([rewarded ads guide](https://adreact.com/blog/rewarded-video-ads-mobile-game-monetization/)).

**2. Season pass (~25–35%).** $4.99 / 8–10-week season. Free track + paid track of
cosmetic rewards (liveries, trails, horns, garage props — Purchasable tier only,
never Earned-tier lookalikes). Points from racing, never purchasable directly —
the pass rewards playing, so it feeds retention instead of cannibalizing it.

**3. Direct cosmetics (~15–25%).** Price ladder: $0.99 trail/horn · $1.99 livery ·
$2.99 wheel set · $4.99 premium car body (identical stats — CAR_DESIGN §5 skin
purity check). Rotating featured shelf (weekly, matches theme/tournament) — rotation
is urgency enough; no countdown-timer pressure tactics beyond the true rotation.

**4. Tournament sponsorship (long-term upside).** The commercial-signage inventory
from GAME_DESIGN §4: named cups, trackside billboards, sponsor liveries. Needs an
audience first — package and pitch after DAU is meaningful (10k+). Until then, use
the slots for cross-promo of our own content (Discord, new themes) so the surfaces
are proven and screenshot-able for the eventual pitch deck.

**Formula to steer by:** `Revenue = DAU × ARPDAU`, where
`ARPDAU ≈ (ad views/DAU × eCPM/1000) + (payer% × avg purchase / 30)`. Early
realistic path: 5k DAU × $0.05 = $250/day. Levers in order of power: retention
(GAME_DESIGN), then organic share (§2.3), then ARPDAU (this section) — never
squeeze ARPDAU at the cost of the first two.

**Hard guardrails (repeat of law):** nothing sold affects outcomes · no loot
boxes/gacha · no forced interstitials · Earned-tier collectibles never purchasable
· prices honest, no fake discounts.

---

## 5. LIVE-OPS CALENDAR (marketing IS the tournament cadence)

The weekly tournament (GAME_DESIGN §4) is also the content calendar — every beat
below is a push notification (opt-in), a Discord post, and a social clip:

- **Monday:** qualifier opens on featured track → "New week, new track" clip
- **Wednesday:** mid-week standings → "bubble watch" (who's on the cutoff line)
- **Saturday:** qualification locks → badge award posts
- **Sunday:** finals → winner ghost-cards shared, podium clip, next week teased
- **Per season (8–12 wks):** new theme (CAR_DESIGN §5) + season pass + champion
  crowning = the big marketing beat, timed with store-feature pitches.

Push notification rules: max 3/week, all tied to the player's OWN status ("You're
0.2s off the cutoff") — never generic "come back!" nags (GAME_DESIGN respect pillar).

---

## 6. THE FINAL CHECK (before shipping anything marketing/monetization)

1. **Truth test** — does every ad/store asset show real gameplay and honest claims?
2. **Fairness test** — can this feature let money touch a race outcome? (Must be no.)
3. **Respect test** — opt-in? capped? no dark patterns, fake timers, or nag pushes?
4. **Equation test** — which variable does this move (LTV, CPI, organic share)? If none, why build it?
5. **Instrument test** — are the §3 events wired so we can measure the effect?
6. **Coherence test** — store assets and in-game offers obey ART_DIRECTION; offers obey GAME_DESIGN.
7. **Gate test** — are we spending on paid UA before G1–G4 pass? (Must be no.)

---

*Sources & further reading: [2026 mobile game CPI benchmarks (Game Growth Advisor)](https://gamegrowthadvisor.com/blog/2026-03-17-user-acquisition-cpi-benchmarks-2026/) ·
[Mobile game retention benchmarks (AppAgent)](https://appagent.com/blog/mobile-game-retention-benchmarks/) ·
[User acquisition guide 2026 (MegaDigital)](https://megadigital.ai/en/blog/mobile-game-user-acquisition/) ·
[UA trends & stats 2026 (GameBiz Consulting)](https://www.gamebizconsulting.com/blog/mobile-game-user-acquisition-stats-trends-2026) ·
[UA playbook (Upptic)](https://upptic.com/mobile-game-user-acquisition-growth-guide/) ·
[Rewarded video ads guide (AdReact)](https://adreact.com/blog/rewarded-video-ads-mobile-game-monetization/) ·
[Monetization models 2026 (StudioKrew)](https://studiokrew.com/blog/mobile-game-monetization-models-2026/) ·
[Psychology of retention (Udonis)](https://www.blog.udonis.co/mobile-marketing/mobile-games/psychology-behind-user-retention)*
