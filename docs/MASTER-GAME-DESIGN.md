# Master Game Design Document — Multiverse Skill-Racing Platform (v1.0)

> **Canonical source:** the matching PDF next to this file (exported 2026-07-10 from
> Boaz's game-definition session). This markdown is a faithful text extraction for
> in-repo reading by agents and humans; if they ever disagree, the PDF wins.



Project: Multiverse Skill-Racing Platform (working title)
Status: Foundation Document — v1.0
Purpose: The single source of truth for the entire project.
Everything is built from this document forward. Racing is one
piece of a larger, deliberately-designed whole — not the
foundation itself.
Owner: Boaz

## How To Use This Document

This is the first document of a fresh, clean architecture. It is
deliberately not built on the existing RaceQuest prototype.
Instead, the existing racing work becomes one module inside
this larger design.

Build discipline (non-negotiable):

 1. Nothing gets coded until it is specified here with zero
    ambiguity.

 2. Work is handed to Claude Code in small, ordered, testable
    slices — never whole systems at once.

 3. Each slice has a clear "done" test. If it passes, it's right. If it
    drifts, you've lost minutes, not the architecture.

 4. This document lives in the project repo. Claude Code
    reads it from disk. You never paste it again.
Companion documents (to be built later, same discipline):

    Topography & Interaction Spec

    Vehicle Feel Spec

    Presentation / UI / Audio Spec

    Business, Marketing & Monetization Plan

## PART 1 — CORE VISION

One-Sentence Pitch

A charming, skill-focused racing platform where friends
compete locally and worldwide across multiple vehicles and
game modes, all sharing one economy, one tournament
system, and one living world — where mastery, not money,
wins.

The Foundational Idea: Separate Vehicle From Game
Mode

The single most important architectural decision. Vehicles
and game modes are two independent layers. Any vehicle can,
in principle, play any mode.

    Vehicles define how you move: car (speed + drift),
    helicopter (hover + precision), light plane (flowing flight),
    downhill/gravity vehicle (momentum, no engine).

    Game modes define what you're trying to do: reach the
    finish, collect coins, hit checkpoints, capture the flag,
    chase.

A game is the intersection of one vehicle and one mode. Build
vehicles once, build modes once, get every combination.
The Unifying Rule of Modes

Every mode is fundamentally "reach points on a map in a
certain way":

   Race = reach the finish.

   Checkpoint = reach gates in order.

   Flag = reach the flag, then reach your base.

   Collect = reach scattered pickups.

The mode doesn't need to know how the vehicle moves —
that's the abstraction that makes the whole platform scale.

Guiding Pillars

 1. Skill only — never pay-to-win. No upgrades, no grinding
   better parts. You win because you're better.

 2. Mastery over accumulation. Depth comes from learning,
   not unlocking.

 3. Always tight, never a blowout. Scoring keeps 2nd, 3rd, 4th
   in contention to the final second.

 4. Charming, characterful identity. A toy-box world (see Part
   8) that welcomes newcomers and makes people smile.

 5. One coherent world. All vehicles and maps feel like one
   family, not four bolted-together games.

## PART 2 — VEHICLE / MODE MATRIX

Each vehicle has a primary goal that plays to its natural
strength (worth the most points), plus secondary objectives
always available (worth less). This keeps every game
competitive while giving each its own identity.
                Natural         Primary Goal         Why It
  Vehicle
```text
                Strength        (most points)        Fits

```
                                                     Fast,
```text
                Speed, drift,   Cross the finish     grippy,
```
  Car
```text
                precision       line first           technical
```
                                                     cornering

                                                     Can reach
                Hover,
```text
                                Collect the most     awkward
```
                vertical
```text
  Helicopter                    items in a time      heights
```
                access,
```text
                                limit                others
```
                precision
                                                     can't

                                                     Can't stop
  Light
                                                     or hover
```text
  Plane         Flowing         Cross the most
```
                                                     —
```text
  (WWI          movement,       checkpoints/rings
```
                                                     rewards
```text
  biplane       distance        in a time limit
```
                                                     smooth
  style)
                                                     lines

```text
                Momentum,                            Pure
```
  Downhill /
```text
                control         Travel furthest /    control
```
  Gravity
```text
                without         survive longest      challenge,
```
  vehicle
```text
                power                                no engine

```
Competitive layer on every game: even in a collection or
checkpoint game, being first to a location earns a smaller
bonus. There is always a head-to-head thrill; the primary goal
just defines the game's identity.

## PART 3 — GAME MODES (DETAILED)
  Point values below are starting values to be tuned live via
  remote config. They are examples of the intended balance,
  not sacred numbers.

Mode 1 — Racing (Primary: Finish First)

   Primary: 1st = 100, 2nd = 80, 3rd = 60, 4th = 40

   Secondary (always available): checkpoint hit = 10 (5 max),
   coin = 5 (20 max), flag capture = 25

   Flow: drive road to finish → first crossing triggers 12-
   second grace period → others keep collecting → race
   ends → tally.

   Winning: highest total points after grace period (a clever
   collector who came 3rd can still out-score the winner).

Mode 2 — Collector (Primary: Most Coins)

   Primary: coin = 10 each (dense placement)

   Secondary: finish cross = 50 (one-time bonus, not
   required), checkpoint = 5, flag = 25

   Flow: no mandatory finish; ends when first player crosses
   finish OR after time limit → 12-second grace → tally.

   Winning: most points; finish bonus shouldn't be big
   enough to override pure collection skill.

Mode 3 — Capture the Flag (Primary: Most Captures)

   Primary: carry flag from spawn to your base = 50 each;
   flag respawns at new random spot.

   Secondary: coin = 5, checkpoint = 10, finish cross = 30
   bonus

   Rules: flag carrier moves ~20% slower (balance). Getting
   hit drops the flag; anyone can grab it. Ends at time limit or
   a capture/points threshold → 12-second grace.

   Winning: most captures; ties broken by total points. A flag
   held when the game ends does not count.

Mode 4 — Checkpoint Race (Primary: Fastest In-Order
Completion)

   Primary: time-based (fastest = top points, scaled down the
   field).

   Secondary: coin = 5, flag = 25

   Rules: checkpoints must be hit in exact order; out-of-order
   doesn't count. Timer runs first-to-last checkpoint. Ends
   when first finishes → 12-second grace.

   Winning: fastest weighted heaviest; collection can swing
   close matches.

## PART 4 — SCORING PHILOSOPHY & Balance

The Anti-Blowout Principle

Rewards must be tightly spaced, not top-heavy. If 1st = 100
and 2nd = 95, everyone fights to the last second. If 1st = 100
and 2nd = 40, the loser gives up. Secondary objectives must
be worth enough that a non-winner can claw back the gap.

The Grace Period (applies to all modes)

When the first player achieves the primary objective, a 12-
second countdown begins. Everyone else keeps playing and
scoring. This is the core tension engine: "the leader just
crossed — do I grab two more coins and risk it, or play safe?"

Worked Example — Full 4-Race Tournament

```text
                   R1          R2            R3       R4
  Player                                                            Total
                   Racing      Collector     Flag     Checkpoint

```
  A (all-
```text
                   110         350           100      150           710
```
  rounder)

```text
  B                                                                 775
                   100         400           75       200
  (specialist)                                                      ✓

  Bot Gold         80          300           75       150           605

  Bot Silver       85          250           50       100           485

```
Player B wins the tournament without winning every single race
— consistency and specialty both pay off.

Balance Verification Checklist

      [ ] In Racing, a pure collector beats a pure racer a
      meaningful share of the time.

      [ ] In Collector, coins always out-value racing.

      [ ] In Flag, captures feel valuable but coins are a genuine
      catch-up mechanic.

      [ ] Grace period lets a trailing player win in the final 12
      seconds a meaningful share of the time.

      [ ] No single strategy dominates all four modes.

## PART 5 — TOURNAMENT STRUCTURE

    Group size: up to 4 players (local multiplayer is the heart
    of the game).

    Format: 4 races, one per mode; points accumulate with no
    reset.

    Modes of play: single race, full tournament, or a random
    tournament that auto-selects modes.

    Also supported: solo vs. bots (adventure/practice),
    worldwide multiplayer with leaderboards.

    Tie-breakers: (1) most individual races won → (2) fastest
    single racing lap → (3) declared co-champions.

    Leaderboard: shows all players per race, running totals,
    final standings.

## PART 6 — LEVEL DESIGN RULES (Topography — Summary)

   Full detail lives in the forthcoming Topography &
   Interaction Spec. These are the locked design rules.

Rule 1 — Technical terrain over pure speed

Roads should reward technique, not just throttle: uphill,
downhill, tight drift corners. On a straight the fastest car wins;
on a twisty descent the best driver wins. That's the goal.

Rule 2 — Never place a scoring element on the
optimal racing line
Every coin, checkpoint, or flag should sit where grabbing it
costs time or control — on the outside of a fast corner, deep in
the slow line, behind an obstacle. This destroys the "one
perfect line" and creates a real decision every time.

Rule 3 — Risk tiers

Spread scoring elements across three tiers so every skill level
finds its level:

    Low risk / low reward — near the fast line, the safe grab.

    Medium — a bit off-line, costs some position.

    High risk / high reward — a dangerous line, the hero play.
    Reaching a reward should cost roughly half a second to a
    second — enough to feel the trade. Tuned live via remote
    config.

Rule 4 — Vertical variety is mandatory

Every map needs interest at ground level, mid-level, and
altitude, so cars, helicopters, and planes each have something
to do on the same base terrain.

Rule 5 — One signature challenge per map

Each mini-map is defined by a single dominant idea (a tower-
climb, a tight canyon, a wide route-planning sprint). Same
vehicle, different map = a different question asked of the
player's skill.

Rule 6 — Multiple paths

One main racing line, at least two alternate routes for
explorers/collectors, one technical route for experts.
Layered build approach

Build in layers, each a small ordered job: (1) base landscape →
(2) race paths on top → (3) technical challenges → (4)
scoring-element placement. Never one giant terrain generation
step.

## PART 7 — VEHICLE FEEL (SUMMARY)

   Full detail lives in the forthcoming Vehicle Feel Spec. Core
   principles below.

No upgrades — cars differ in character, not
performance

Do not make vehicles faster/slower or gate them behind
grinding. Same top performance; different personality:

    One is twitchy and wild — rewards a brave hand.

    One is planted and smooth — forgiving, technical.
    Neither is "better." The skill is mastering your chosen
    vehicle's character. Different vehicles suit different tracks
    and drivers.

Target feel

A high-end electric RC race-car fantasy: super fast, super
stable, can drift, can turn at high speed, wildly accelerative —
but also controllable in a low-tension, technique-heavy way.

The Energy / Boost tool (skill-expression mechanic)

A managed energy or boost resource. Spending it well through
narrow sections or overtakes gives an edge; wasting it costs
you. Turns every race into a when to spend vs. save mind
game. Pure skill expression, no purchase involved.

Light Plane reference

Small, light, characterful — evoking a WWI biplane: propeller,
wings, two wheels, cartoonish look, a scarf trailing in the wind.
Defines the charming tone (see Part 8).

## PART 8 — VISUAL & EXPERIENCE Identity (Summary)

   Full detail lives in the forthcoming Presentation / UI / Audio
   Spec. Anchors below.

Art direction

Simple, low-poly, high-performance geometry — but composed
like an artist. Beauty comes from smart decisions: colour
theory, composition, camera, light, atmosphere — not polygon
count. Dynamic sunlight, cheap depth-of-field for scale,
realistic naturalistic palettes per biome.

Identity thread — charming retro toy-world

The WWI-biplane charm becomes the unifying tone across
every vehicle and map: a cheeky RC car, a chunky toy
helicopter, the scarf-in-the-wind biplane — all one toy-box
family. Charm is also an onboarding tool — a delightful world
buys patience with the learning curve.

The "F1 luxury" question (to resolve in the
Presentation doc)
Decide the presentation register: sleek/minimal/premium vs.
loud/high-energy arcade. Likely a blend — a premium,
luxurious F1 skeleton with warm, loud, joyful celebration
moments. Premium frame, joyful heart. This one choice drives
typography, UI, and audio.

Presentation scope to spec later

Onboarding, UI/UX, leaderboard design, typography,
language/tone of voice, music, engine/UI sound design, button
feedback, cinematic vehicle intro (all vehicles arrive with
smoke and drama).

## PART 9 — UX & ONBOARDING (CRITICAL — Known Problem)

Observed problem: the game is fun for the expert (Boaz) but
new/non-target players get lost — they don't understand
steering, don't grasp the value of drift, and quit fast.

Root cause: an onboarding gap, not a gameplay flaw. Teach
through play, not text.

Required solutions (spec in Presentation doc):

 1. Teach-through-play first track — a gentle course that
    rewards drifting naturally.

 2. Visible racing line — a glowing guide players can follow.

 3. Instant payoff feedback — a boost/effect when a drift is
    done right, so the fun is undeniable in the first 30 seconds.

 4. Rescue system (must-have bug fix): if a player leaves the
    track, smoothly re-place them on it after ~2 seconds,
    facing the correct way.

 5. Wrong-way indicator — a clear arrow when facing the
    wrong direction.

Accessibility target: clear enough for kids and adults; nothing
unclear; welcoming to non-gamers.

## PART 10 — BOT AI (FOR SOLO TESTING Before Multiplayer)

Three tiers, and each tier must play differently per mode (not
just faster/slower).

    Bronze (easy, ~70%): heads to primary objective
    inefficiently; ignores secondary objectives; expected to
    finish last.

    Silver (medium, ~90%): pursues primary strategically;
    grabs secondary objectives opportunistically; reasonable
    routing; competitive but beatable.

    Gold (hard, ~110%): adapts mid-race to the competition; if
    leading, diversifies points; if trailing, focuses primary;
    predicts opponents; challenging but beatable by a skilled
    human.

Bots let you test the whole game and validate scoring balance
solo before touching multiplayer code.

## PART 11 — KEY INTERACTION QUESTIONS To Resolve
These must be answered with zero ambiguity in the
Topography & Interaction Spec. Listed here so they're never
forgotten:

   Ring/checkpoint collision: must you pass fully through the
   ring, or is a touch enough?

   Plane size relative to the ring — how forgiving is the
   target?

   Hover sensitivity for the helicopter — how twitchy?

   Two players hit the same coin/ring simultaneously → who
   gets it? (Proposed: first by server timestamp; no split.)

   Two players collide with each other → what happens?

   Player holding the flag when time expires → no points
   (flag must be banked).

   Player leaves track → rescue system re-places them (see
   Part 9).

   Checkpoint hit out of order → doesn't count; must hit in
   sequence.

   Tournament tie → tie-breaker chain (see Part 5).

## PART 12 — MONETIZATION (Direction, Not Yet Locked)

   Full detail lives in the forthcoming Business &
   Monetization Plan.

   Leaning: one-time purchase now (simpler to ship), with
   free updates as new vehicles/modes arrive.

   Later (more complex, deferred): cosmetic-only in-game
   purchases (skins, trails, colours) — never mechanical
   advantage. Preserves the skill-only pillar.

   Open question: exact price point; free-to-play vs. paid-
   upfront; cosmetic cadence.

## PART 13 — BUSINESS, MARKETING & DATA (To Plan)

   Full detail lives in the forthcoming Business & Marketing
   Plan. Captured intentions:

   Build in-game engagement and retention loops.

   Plan a social-media agent that explores/identifies the
   target audience and collects data — spec'd with the same
   rigour as the gameplay.

   Define who the actual audience is (current playtesters
   were not the target audience — hence the lost-player
   problem).

   Marketing plan for reach, engagement, and community.

## PART 14 — DEVELOPMENT ROADMAP (Sliced)

Layer order — lock each before starting the next:

 1. Foundation: analytics schema + remote config (the tuning
   engine everything plugs into).

 2. Game mechanics: objective system → scoring → grace
   period → tournament logic.
 3. Vehicles & environment: apply the mechanics to different
      vehicle shapes and maps.

First build target: one complete mini-map with the full
core loop

Build the first playable, testable slice sequence:

```text
  Slice     What                     "Done" Test

```
            One checkpoint
                                     Drive through → score
```text
  1         trigger (+points on
```
                                     increases, logged
            pass)

```text
            Coin pickup (+points,    Drive over → score up,
```
  2
```text
            disappears)              coin gone

            Finish line → 12s        First crossing starts timer;
```
  3
```text
            grace period             others still score

            Score aggregation +      Final score matches
```
  4
```text
            display                  manual calc

            Flag: spawn → grab       Bank flag → +points,
```
  5
```text
            → carry → bank           respawns

```
                                     Bot finishes without
```text
  6         Bronze bot (racing)
```
                                     crashing; you beat it easily

```text
            Multi-player score       Scores tracked separately,
```
  7
```text
            tracking (2–4)           ranked correctly

  8         Silver bot               Competitive race

  9         Gold bot                 Challenging race
```
  Slice   What                       "Done" Test

                                     Each mode
          Mode switching
```text
  10                                 enables/disables correct
```
          (toggles objectives)
                                     objectives

          Tournament
                                     Totals add correctly; final
```text
  11      accumulation (4
```
                                     ranking correct
          races)

```text
          Rescue system +            Leave track → re-placed
```
  12
```text
          wrong-way indicator        correctly facing forward

```
Each slice is handed to Claude Code alone, in order. Never
combine slices. Never skip ahead.

## PART 15 — SUCCESS CRITERIA (The Game Is "Ready" When…)

   [ ] One full mini-map plays end-to-end with all core
   objectives.

   [ ] All target game modes are playable and their scoring
   matches this document.

   [ ] Grace period reliably creates last-second drama.

   [ ] Bots play differently by tier and by mode.

   [ ] A player can win as a pure racer, a pure collector, or a
   balanced player.

   [ ] Tournament scoring is cumulative and every mode
   matters.

   [ ] New players understand steering and drift within the
   first 30 seconds (onboarding works).
      [ ] Rescue system prevents the "stuck off-road" quit.

      [ ] Runs at 60 FPS on the target machine.

      [ ] Zero ambiguity remains — this document (plus its
      companions) is the single source of truth.

## Appendix — Document Stack & Workflow

Document build order (each at the desk, each in slices):

```text
 1.   ✅   This master document — the 100% foundation.

 2.   ⬜   Topography & Interaction Spec.

 3.   ⬜   Vehicle Feel Spec.

 4.   ⬜   Presentation / UI / Audio Spec.

 5.   ⬜   Business, Marketing & Monetization Plan.

```
Standing workflow agreement:

      We brainstorm freely (often by voice).

      At the end of each brainstorm, Claude offers to produce
      the thin version — a clean, distilled document with only
      decisions and specs, no chatter.

      You save it as a .md file in the project repo.

      Claude Code reads it from disk — you never paste a giant
      transcript again.

      Keep several focused files rather than one giant one;
      Claude Code reads only the relevant file per task.

End of Master Game Design Document v1.0

