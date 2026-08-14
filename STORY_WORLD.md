# STORY_WORLD.md — Storytelling & Voice Bible

**This file is law for every word, name, character, and narrative beat in the
game and around it — UI copy, track names, rival identities, announcer lines,
notifications, store text, season arcs. One world, one voice, total control.**

> **For Claude Code:** Read before writing ANY player-facing text or naming ANY
> content. Never invent names or copy ad-hoc — derive them from this doc, and
> record new canon in §6 so it stays consistent forever.

---

## 1. THE WORLD

**Canon (light-touch, never blocks gameplay):** the game takes place on the
**Ignition Circuit** ⚙ — a traveling race festival that sets up impossible tracks
in beautiful places (a desert at sunset, a neon city at night, a glacier pass).
Everyone drives the same spec car because that's the festival's one sacred rule:
**"Same car. Your nerve."** The world is sunny, confident, slightly absurd —
helicopters film everything, blimps drift overhead, an over-caffeinated announcer
calls every near-miss like it's the moon landing.

Lore rules: no tragic backstories, no war, no villains — the only antagonist is
the clock and the driver ahead of you. Lore lives in flavor text, track intros,
and collectible descriptions (1–2 sentences max). Nothing narrative is ever
required reading; the story is seasoning, not the meal.

---

## 2. TONE OF VOICE (every string obeys this)

**Voice = a witty race engineer who believes in you.** Confident, warm, playful,
fast. Never sarcastic at the player's expense; always in on the joke together.

- Short sentences. Verbs first. "Beat that lap." not "You can try to beat your lap!"
- Funny through specificity and understatement, not jokes-per-line: crash message
  "That barrier had a family." · retry button "One more. Obviously."
- Losses reframed as proximity (GAME_DESIGN §2): "0.3s. That's one clean corner."
- Praise is earned and precise: "Perfect drift, sector 2." — never generic "Great job!"
- Numbers over adjectives: "Top 8% this week" beats "Amazing performance!"
- Forbidden: exclamation spam, "Oops!", corporate speak, FOMO pressure ("Last
  chance!!"), any text that blames the player.

---

## 3. THE CAST (ghosts are characters — this is the trick)

Bot ghosts and rival slots get names and micro-personalities, turning matchmaking
into storytelling. Each rival = name + one-line persona + a signature driving
quirk (implemented as a bot profile variation, TEST_LAB §4) + 2–3 result-screen
lines. Starter cast ⚙:

| Rival | Persona | Quirk | Sample line |
|---|---|---|---|
| **Dana "Apex" Ruiz** | precise, unbothered | perfect lines, never drifts long | "Clean race. Try braking later at 3." |
| **Bo Willems** | chaotic optimist | overdrifts everything, fast or crashed | "I regret nothing. Rematch?" |
| **"Granny" Okafor** | retired legend, deadpan | slow start, terrifying final lap | "In my day the cliff section was uphill." |
| **T-BONE** | a racing AI that insists it's a car | inhumanly consistent mid-pace | "RECALCULATING. YOU WERE FASTER. IMPOSSIBLE." |

New players meet the cast in FTUE placement races (GAME_SPEC V1) — beating a
character feels better than beating "Ghost_1284". Real-player ghosts keep real
names; the cast fills gaps and anchors difficulty tiers.

**The announcer** ⚙: one voice, big feelings, short calls (≤6 words in-race:
"Ultra boost — GONE!", "Photo finish!"). Full sentences only pre/post race.
Funny by enthusiasm, not mockery. All announcer lines live in one table (§6).

---

## 4. NAMING LAW

- **Tracks:** place + drama: *Sunset Loop, Vulture Pass, Last Lighthouse, Static
  Alley* (Neon), *Widowmaker Glacier*. Never generic ("Track 3", "Desert 2").
- **Cars (bodies):** confident single words: *Comet, Brick, Mantis, Duchess* ⚙.
- **Skins:** deed-flavored for Earned tier ("Sector Ghost", "Sunday's Child"),
  playful for shop tier ("Tangerine Scream", "Midnight Snack").
- **Seasons:** "Season N: <arc name>" (§5). Tournaments: "<League> Cup" + sponsor
  name when sold (GAME_DESIGN §4).
- Names must survive the squint test of language: short, sayable, no lore homework.

---

## 5. SEASONAL ARCS (live-ops = episodes)

Each 8–12-week season is a mini-story told through content, not cutscenes ⚙:
a theme, a returning cast member with new lines, a season-long rumor in flavor
text, and a finale event that pays it off (e.g., Season 2 "The Comeback": Granny
Okafor announces one last championship; her ghost times get harder each week;
the season finale is beating her legend lap; the earned collectible is her livery,
deed-stamped). The live-ops calendar (MARKETING_OPS §5) carries the beats — every
push notification and Discord post is written in-voice, in-arc.

---

## 6. THE CANON LEDGER (append-only)

All established names, characters, lines, and facts get recorded here as they
ship: cast lines table · track name registry · skin name registry · announcer
line bank · season arc summaries. Claude Code: before naming anything, check the
ledger; after shipping anything named, append it. Contradiction with the ledger
is a bug.

*(Ledger starts empty — first entries come from GAME_SPEC V0's track and car.)*

---

## 7. FINAL CHECK (any player-facing text or name)

1. In voice (§2)? Read it aloud as the witty race engineer — does it fit?
2. Blame-free, pressure-free, exclamation-sane?
3. Names follow §4 law and don't collide with the ledger?
4. Rival/announcer lines match their §3 persona?
5. Localization-ready: no idioms that only work in English where avoidable?
6. Appended to the ledger?

**CLAUDE.md row:**
`| STORY_WORLD.md | Every word and name: world canon, voice, rival cast, announcer, naming law, season arcs, canon ledger | any player-facing text, naming, notifications, store copy, live-ops content |`

**2026-07-26 — Ignition Cup (offline 4-round championship, docs/IGNITION_CUP_SCENARIO_GUIDE.md):**
- **Tournament:** "Ignition Cup" (§4 naming: "<League> Cup"; league-less exhibition form for V0).
- **Track names (registry):** *Static Alley* (city circuit), *Vulture Pass* (canyon rally), *Driftwood Bay* (tropical sprint), *Tropicana Downhill* (mountain finale — pre-existing name, now canon).
- **New cast (join the §3 four; slot = grid tier):** **X-10** — the test-lab prototype bot, ace tier; line: "Telemetry says you hesitated at turn 4." · **Juno Vale** — cool-headed rookie ("Still warming up.") · **Rex Marlow** — old-school bruiser ("Doors were closed. All of them.") · **Sable Cruz** — night-shift street racer ("Daylight slows me down.") · **Petra Stahl** — races her own math ("The model predicted P7. Insulting.") · **Twitch Ramos** — brakes too early ("Those corners came out of nowhere.") · **Milo Beck** — weekend warrior ("Personal best. Again.") · **Lap-One Lonnie** — legendary slow starter ("Wait till lap one ends.").
- **Champion line (victory cutscene):** "Four tracks. One name on the cup."
- **Autopilot label:** races driven by the lab bot show as "YOU (X-10 PILOT)" — never plain "YOU".