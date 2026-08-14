# RaceQuest — Terrain & Map Design Spec (Skeleton / Questionnaire)

**Status:** 🟡 SKELETON — awaiting Boaz's answers per section, then lock.
**Source:** Boaz + Claude brainstorm session, 2026-07-10 (game definition / איפיון process).
**Scope:** Multi-vehicle direction (Car / Helicopter / Airplane / Downhill Sled) with
coins, flag, checkpoints, and the locked 12-second grace period. This is a FUTURE-phase
definition document — it does not change Phase 0 code. When sections are answered and
locked, it unlocks the Car Feel Spec, Presentation & UI Spec, and Bot AI Spec (see §8).

**How to use:** answer the questions inline, mark each section
`Wrong / Missing / Unclear / Ready to detail`, then we drill into the ready ones.

---

## 1. Design Principles (Apply to Every Map)

**Questions to Answer:**

* What makes terrain "technical"? (narrow paths, precision angles, high-speed corners, momentum traps?)
* How far OFF the racing line do scoring elements sit? (5 meters? 10? Variable by mode?)
* What happens when terrain conflicts with vehicle physics? (plane wing too wide for checkpoint ring?)
* Rescue rule: How long before off-road auto-return? (2 seconds? Configurable?)
* Collision model: Do coins disappear when claimed, or float for grabs during grace period?

**Success Criteria:**

* A player can complete the track in any vehicle without breaking physics
* Scoring elements create meaningful tension (not impossible to grab, but costs something)
* Terrain reads intuitively: car sees road, heli sees clearance, plane sees altitude, sled sees slope

## 2. Vehicle-Specific Terrain Needs

### 2.1 Car

**Key Properties:**

* Road width (minimum for safe driving? maximum for drifting?)
* Banking angles (how tight before car flips?)
* Climb angles (steepest hill car can handle?)
* Drifting zones (where does drifting reward? where does it punish?)
* Surface types (grip zones vs. drift zones?)

**Questions:**

* Can car go off-road temporarily to grab a coin? (Yes, with auto-return)
* What slope triggers the sled alternate path?
* How does car interact with plane's checkpoint rings? (Can it drive through them?)

> Engineering note (current Phase 0 anchors, for when this locks): road width 18 m
> (`StadiumTrackDimensions.RoadWidth`), banked sections up to 45° ship in the GP
> circuit (§7 of COSMETICS doc), max tested grade ~8%, surfaces already carry
> per-kind physics response (`TrackSurfaceProfile`: Asphalt/Runoff/Rumble/Barrier).

### 2.2 Helicopter

**Key Properties:**

* Hover zones (buildings, clearings, platform clusters?)
* Altitude ceiling (max flight height?)
* Wind resistance (does it push the heli off-course?)
* Coin cluster density (how many coins near buildings vs. open air?)
* Building placement (creates natural coins-vs-race-line tension?)

**Questions:**

* Can heli grab coins while moving, or only while hovering?
* Does heli size matter? (Can it squeeze through tight spaces?)
* What happens if heli clips a building? (Damage? Slow? Nothing?)

### 2.3 Airplane

**Key Properties:**

* Checkpoint ring diameter (vs. plane wingspan — can it fit through?)
* Checkpoint height placement (low altitude vs. high altitude rings?)
* Sweep trajectory (natural flight path through rings?)
* Speed constraints (too fast = physics breaks?)
* Coin placement relative to checkpoints (is collecting coins on the way to checkpoints, or detour?)

**Questions:**

* Can plane fly below/above a checkpoint, or must it pass through center?
* What happens if plane misses a checkpoint? (Grace period? Restart? Track it anyway?)
* Can plane grab coins while flying checkpoint-to-checkpoint?

### 2.4 Downhill Sled

**Key Properties:**

* Slope angles (minimum to slide, maximum before out of control?)
* Terrain texture (ice = fast + slippery; grass = slow + grip?)
* Turn radius (how tight can sled turn?)
* Momentum zones (where does building speed matter?)
* Braking surfaces (how to slow down without leaving the mountain?)

**Questions:**

* Does sled have a "furthest distance" measurement point? (End of map? Crossing finish line?)
* Can sled jump between slopes, or must it slide continuously?
* How does sled interact with car's road? (Does it run parallel, or share space?)

## 3. Interaction & Collision Rules

**Coin Grabbing:**

* Two players hit same coin simultaneously — who gets it?
  * Option A: First to frame wins (frame-perfect)
  * Option B: Both get points (shared economy)
  * Option C: Coin splits (each gets 2.5 instead of 5)
* Can coin be grabbed mid-air (plane grabbing while flying through)?
* Can coin be grabbed during grace period?

**Flag Mechanics:**

* When flag is grabbed, what's the visual/audio feedback?
* Can flag be grabbed by multiple players? (Contested, or first wins?)
* Does flag slow the carrier? (Strategic tradeoff?)
* What triggers "flag captured"? (Touching base, or holding for X seconds?)
* Can flag be stolen mid-carry?

**Checkpoint Mechanics:**

* Order matters (must hit 1→2→3, or can skip?)
* Timing window (hit checkpoint at any speed, or must be in range?)
* Grace period behavior (do late arrivals still count checkpoints during grace period?)
* Ring size vs. vehicle size (can all vehicles fit? or does size matter?)

> Engineering note: Phase 0 already enforces in-order gates (`LapTracker` anti-skip);
> whatever is decided here should extend that model, not fork it.

**Finish Line:**

* First to cross triggers 12-second grace period (**locked rule, no variation**)
* During grace period, can players still grab coins/flag?
* Does crossing finish line count as a checkpoint?

## 4. Skill Expression Framework

**Technical Terrain Definition:** What separates Bronze from Silver from Gold players?

* Bronze terrain: Clear path, wide margins, forgiving
* Silver terrain: Tighter path, requires precision drifting, one-mistake margin
* Gold terrain: Narrow paths, momentum required, high-speed corner chains, momentum traps

**Skill Zones (Examples — Boaz's call):**

* Drift corner (test car handling)
* Narrow mountain pass (test sled control)
* Checkpoint gauntlet (test plane accuracy)
* Building maze (test heli hovering)

**Questions:**

* How does difficulty scale between maps? (Different zones, or same zone played differently?)
* Can a casual player win by smart collection? (Yes — that's the tension)
* At what skill level does technical terrain become necessary to win?

## 5. Scoring Element Placement Strategy

**Design Rule Reminder:** Scoring elements placed OFF the racing line. Grabbing them costs time or control.

**Coin Placement:**

* How far off-line before coin becomes "ignore-able"? (5m? 10m? Vehicle-dependent?)
* Cluster patterns:
  * Dense cluster near building (heli magnet, but risky for car)
  * Scattered along alternate path (small detour, big payoff)
  * One coin per turn (minor temptation)
* Variable by vehicle (more coins in heli zones, fewer in tight car areas?)

**Flag Placement:**

* Central location? (Neutral zone, fights over it)
* Off to one side? (Advantage to collectors)
* Multiple flags? (No — one per race, one per base)

**Checkpoint Placement:**

* Sequential path that matches plane's natural sweep
* Do checkpoints also sit OFF the car's racing line? (Forces car to choose: race or checkpoint)
* Altitude variation (low rings = car can see them, high rings = only plane can reach easily?)

**Grace Period Implications:**

* Can scoring elements be grabbed during grace period, or are they "spent"?
* Does one player's finish-line cross "lock" the map, or does it stay active?

## 6. Test Scenarios (Proof It Works)

| # | Scenario | Setup | Pass criterion |
|---|---|---|---|
| 1 | Pure Speed Racer | Ignores ALL coins/flags/checkpoints, drives optimal line, finishes first | Wins or places top-2 consistently |
| 2 | Smart Collector | Skips finish-line race, farms coins/checkpoints, finishes 3rd-4th | Wins tournament if others ignore collection |
| 3 | Flag Gambit | Sacrifices points for the flag, holds till last seconds, bases it | Can swing tournament outcome despite lower race score |
| 4 | Vehicle-Specific Wins | Heli wins via coins; plane wins via checkpoint-heavy map | No vehicle dominates all maps |
| 5 | Technical Terrain Separator | Gold map: casual finishes 4th, skilled finishes 1st | Clear skill progression |
| 6 | Onboarding (Gentle First Track) | New player learns drifting naturally, off-road rescue kicks in, completes | Charm + clarity + forgiving mechanics — no quit |

## 7. Terrain Structure & Layout (BLANK — Boaz's input required)

**Questions You Must Answer:**

* What's the map's central feature? (Mountain? City? Island?)
* How many "zones"? (Car zone, heli zone, plane zone, sled zone, or mixed?)
* How do vehicles transition between zones?
* Bottlenecks (where vehicles interact) vs. parallel paths?
* Total map size estimate? (Giant world = how big?)

## 8. Dependencies & Chain to Next Specs

**This Spec Unlocks:**

* **Car Feel Spec:** Once terrain is locked, we know the turn radius, slope angles, and drifting zones the car must handle
* **Presentation & UI Spec:** Once we know coin placement and scoring visibility, we can design the leaderboard and HUD
* **Bot AI Spec:** Once interaction rules are locked, we know what bots can/can't do

**Blocked Until:** Terrain structure (section 7) is defined.

## 9. Gotchas & Coupling Risks

**Watch For:**

* **Silent dependencies:** If you change checkpoint ring size, plane wing size must still fit. Track this.
* **Speed reference coupling:** If you change terrain grade, does it affect the car's speed tuning? (Burned here before — see RQ-REVIEW-2026-07-08 §2.1, four competing top-speed truths.)
* **Vehicle overlap:** If car can grab coins in heli zones, does that break balance?
* **Grace period breakage:** If you add scoring during grace period, does that change tournament math?

---

## Summary: What This Spec Delivers

✓ Four vehicles read one terrain mesh correctly
✓ Scoring elements create meaningful tension
✓ Skill expression framework (casual to pro)
✓ Test scenarios prove it works
✓ Playbook for future maps (same rules, different theme)

**Next Move (Boaz):** mark each section **Wrong / Missing / Unclear / Ready to detail**, then we fill gaps and lock it down.
