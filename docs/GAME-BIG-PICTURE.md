# The Big Picture — Multiverse Skill-Racing Platform

**What this is:** the readable, everything-in-one-place plan of the game: the vision, the four vehicles and how each one moves, the collectibles and checkpoints, the scoring, and the full tournament plan.
**Status:** derived narrative companion to **MASTER-GAME-DESIGN.md (v1.0)** and **MULTIPLAYER-EDGE-CASES.md** — those documents are the law; if anything here disagrees, they win.
**Owner:** Boaz · 2026-07

---

## 1. The Vision in One Breath

A charming, skill-focused racing platform where friends compete locally and worldwide across multiple vehicles and game modes — all sharing one economy, one tournament system, and one living toy-box world. Mastery wins. Money never does.

Five pillars hold everything up: skill only (no pay-to-win, no upgrade grind); mastery over accumulation; always tight, never a blowout; a charming, characterful identity; and one coherent world where every vehicle and map feels like family.

## 2. The Foundational Idea: Vehicle × Mode

The single most important architectural decision. **Vehicles** and **game modes** are two independent layers:

- A **vehicle** defines *how you move*.
- A **mode** defines *what you're trying to do*.

A game is the intersection of one vehicle and one mode. Build four vehicles once, build four modes once — and every combination is a different game. The unifying rule that makes this scale: every mode is fundamentally "reach points on a map in a certain way." Race = reach the finish. Checkpoint = reach gates in order. Flag = reach the flag, then your base. Collect = reach scattered pickups. The mode never needs to know how the vehicle moves.

## 3. The Four Vehicles (and How Each One Operates)

No vehicle is faster or "better" — same top performance, different personality. The skill is mastering your machine's character. The shared fantasy: a high-end electric RC racer — super fast, super stable, wildly accelerative, drift-capable, yet controllable in a technique-heavy way.

**🏎 Car — speed, drift, precision.** The ground game. Throttle is an analog pedal you feather through corners; acceleration is explosive off the line and progressively harder to earn near the top (the acceleration diagram). Drifting is a deliberate commitment — grip breaks loose, the line widens, and clean or sliding driving charges the **Energy battery**: a full battery, triggered, gives a few seconds of outrageous speed above the normal cap. Spend-or-save Energy is the car's mind game. Natural home: the racing line, banked bowls, drift corners. *Primary goal: cross the finish line first.*

**🚁 Helicopter — hover, vertical access, precision.** The only vehicle that can stop. Collective for altitude, cyclic for movement; momentum is gentle but drift-y, and holding a steady hover in a tight space is the skill test. It reaches the awkward heights nothing else can — rooftops, ledges, coin clusters stacked in the air. *Primary goal: collect the most items in a time limit.*

**✈️ Light Plane (WWI-biplane character) — flowing movement.** Propeller, wings, personality. It cannot stop and cannot hover — its entire skill language is committing to smooth lines: bank, sweep, thread the ring, set up the next one before you've left this one. Altitude is energy; diving buys speed, climbing spends it. *Primary goal: cross the most checkpoint rings in a time limit.*

**🛷 Downhill / Gravity vehicle — momentum without power.** No engine at all. Gravity is the motor and the brake is your enemy: every scrub of speed is a decision you pay for uphill of the next crest. Ice runs fast and slippery, grass slow and grippy; the craft is reading slope and carrying momentum through turns that want to bleed it. *Primary goal: travel furthest / survive longest.*

**The competitive layer on top of every game:** even in a collection or checkpoint game, being first to a location earns a small bonus. There is always a head-to-head thrill; the primary goal just defines the game's identity.

## 4. The Scoring Toolbox: Coins, Checkpoints, Flag, Finish

Four scoring elements appear across all modes — only their weights change.

**Coins** — scattered pickups, each worth a small fixed amount. Grabbed on contact, disappear when claimed (first-to-server wins a simultaneous grab). **Checkpoints** — gates/rings that must be hit *in exact order*; out-of-order passes don't count (anti-skip, enforced the same way the current LapTracker does it). **The Flag** — one per race. Grab it, carry it (≈20% slower — a real tradeoff), bank it at your base for a big score; getting hit drops it where you stand, and anyone can pick it up. **The Finish Line** — the race-ender and grace-period trigger.

**The placement law (never broken):** no scoring element ever sits on the optimal racing line. Every coin, ring, and flag lives where grabbing it costs time or control — the outside of a fast corner, the deep slow line, behind an obstacle. This destroys the "one perfect line" and creates a genuine decision every few seconds. Elements are spread across three risk tiers: low-risk/low-reward near the fast line, medium a bit off it, and high-risk/high-reward hero plays; reaching a reward should cost roughly half a second to a second. All values live in remote config and get tuned live.

## 5. The Four Game Modes

*(Point values are starting values, tuned live — the balance intent is what's sacred.)*

**Mode 1 — Racing** *(primary: finish first)*. 1st = 100, 2nd = 80, 3rd = 60, 4th = 40; plus checkpoints (10 each, max 5), coins (5 each, max 20), flag capture (25). First crossing triggers the grace period; everyone else keeps scoring until it ends. Highest **total** wins — a clever collector who finished 3rd can out-score the trophy-chaser.

**Mode 2 — Collector** *(primary: most coins)*. Coins jump to 10 and are densely placed; the finish is optional (a one-time 50 bonus that must never beat pure collection skill). Ends at first finish-cross or time limit, then grace.

**Mode 3 — Capture the Flag** *(primary: most captures)*. Each spawn-to-base carry = 50; the flag respawns somewhere new each time. Coins are the genuine catch-up mechanic. A flag still in hand when time ends does not count — bank it or lose it.

**Mode 4 — Checkpoint Race** *(primary: fastest in-order completion)*. Pure execution against the clock, first-gate to last-gate; collection swings only the close matches.

## 6. The Tension Engine: Grace Period + Anti-Blowout Scoring

Two rules make every race tight to the last second.

**The 12-second grace period (locked, all modes).** The moment the first player achieves the primary objective, a 12-second countdown starts — and *everyone keeps playing and scoring*. The leader crossing the line is not the end; it's the final question: *"do I grab two more coins, or play it safe?"* A trailing player winning in those 12 seconds should be a regular, meaningful event.

**The anti-blowout principle.** Rewards are tightly spaced, never top-heavy. If 1st = 100 and 2nd = 95, everyone fights to the end; if 2nd = 40, the loser gives up. Secondary objectives are always worth enough that a non-winner can claw back the gap.

## 7. The Tournament Plan

The tournament is the heart of the product — built for a couch of up to **4 players** (local multiplayer first), with solo-vs-bots and worldwide-leaderboard play on the same skeleton.

**Format:** 4 races, one per mode — Racing, Collector, Flag, Checkpoint — points accumulate across all four with no reset. Play modes: single race, full tournament, or a random tournament that auto-picks modes. Because each mode favors a different vehicle-skill, the tournament crowns the most *complete* player, not the fastest one.

**A worked tournament** (from the master doc): Player A the all-rounder scores 110 / 350 / 100 / 150 = 710. Player B, a Collector specialist, scores 100 / 400 / 75 / 200 = **775 and takes the title** — without winning every race. Gold Bot trails at 605. Consistency and specialty both pay off; domination of one race pays least of all.

**Tie-breakers, in order:** most individual race wins → fastest single racing lap → declared co-champions.

**Leaderboard:** every player per race, running totals mid-tournament, and final standings — the between-races screen is where the trash talk lives.

**Balance is verified, not assumed** — the standing checklist: a pure collector beats a pure racer a meaningful share of Racing games; coins always out-value racing in Collector; captures feel valuable but coins genuinely catch up in Flag; the grace period regularly flips outcomes; and no single strategy dominates all four modes.

## 8. The World the Games Live In

One toy-box world, many mini-maps, each built by five locked rules: **technical terrain over pure speed** (on a straight the fastest car wins; on a twisty descent the best driver wins — build for the second); **vertical variety is mandatory** (ground, mid-level, and altitude interest so car, heli, and plane all have work on the same terrain); **one signature challenge per map** (a tower-climb, a canyon, a route-planning sprint — one dominant idea each); **multiple paths** (a main line, two collector routes, one expert-technical route); and layered construction (landscape → race paths → technical challenges → scoring placement — never one giant generation step). The detailed questionnaire driving the next lock-down lives in `SPECS/TERRAIN_MAP_DESIGN_SPEC.md`.

## 9. How It Gets Built (and What Already Exists)

**Build discipline:** nothing is coded until specified with zero ambiguity; work lands in small ordered slices, each with a "done" test. Layer order: analytics + remote config foundation → objective/scoring/grace/tournament mechanics → vehicles and maps on top. The first build target is one complete mini-map running the full core loop, in ten slices: checkpoint trigger → coin pickup → finish + grace → score display → flag loop → bronze bot → multi-player scoring → silver bot → gold bot → mode switching.

**Already alive in the RaceQuest prototype (the car module):** the Energy battery skill economy (clean driving + drift charge it; a full battery buys a few seconds of monstrous speed), analog throttle, the progressive acceleration diagram, drift with lift-to-drift touch control, in-order checkpoint lap tracking, banked-corner track building, ghost replay ("chase your coach"), race-position tracking with bots, LAN multiplayer scaffolding, and the broadcast-helicopter presentation layer. Every one of these maps directly onto the platform above — the car was never the whole game, it was the first vehicle.

---

*Companion documents: MASTER-GAME-DESIGN.md (canonical), MULTIPLAYER-EDGE-CASES.md (locked interaction decisions + tests), SPECS/TERRAIN_MAP_DESIGN_SPEC.md (terrain questionnaire, awaiting answers), and the forthcoming Vehicle Feel and Presentation/UI specs.*
