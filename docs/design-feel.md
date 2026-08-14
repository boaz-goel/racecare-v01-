# Design Feel — Game Feel

> Design appendix to [`research.md`](research.md). Defines the experience: look, camera, physics, controls.
> Design pillar: **wild arcade presentation, skill-demanding driving.**
> Source: feel questionnaire completed by the owner (June 2026).

## Design Pillar
The look is wild and showy (cinematic drone-like camera, dust and aggressive effects),
but driving is grounded and demanding: full manual drift, minimal assist. Fun to watch — but winning takes skill.
This supports the core vision: **skill alone wins.**

## Approved decisions (from questionnaire)
| Area | Decision |
|---|---|
| Direction | 80% arcade, 20% physical believability |
| Realism benchmark | Assetto Corsa EVO = visual inspiration only |
| "Wildness" | Fast aggressive but grounded driving, no loops/gimmicks |
| Cameras | 4+ including top-down and special cameras |
| Drone feel | Very dynamic, cinematic camera, almost free-flying drone |
| Weight model | weight transfer + body roll, slightly exaggerated for visual readability |
| Drift | Full manual, skill-based |
| Phone controls | tilt/gyro + touch steering (default tilt+assist) |
| Assist | Minimal — skill is the differentiator |
| Tuning tool | live sliders + presets per archetype + telemetry overlay |
| Biomes at launch | 2 (lean, fast launch) |
| Weather | Strong gameplay impact (grip) + skill dimension |
| Weather timing | Dynamic, changes during the race from the start |
| Effects | Aggressive on drift/boost + moderate speed effects + haptics |
| Performance | Mobile 60fps high-end / 30fps mid-tier; high PC |

## Three guiding insights (from open answers)

### 1. "Driving Feel Designer" tool = core component
Not an add-on, but the R&D tool where feel is discovered. Requirements:
- Realistic baseline as starting point, editable with intent.
- Live sliders: max speed, acceleration, grip, drift strength, weight transfer, body roll, boost,
  grip per surface.
- Save/compare/load `presets` per archetype.
- Runtime telemetry overlay: speed, slip, weight transfer.
- Tune camera/car ratio (car relatively small on screen) and test behavior at high speeds.

### 2. Vertical skill dimension (Verticality)
Beyond laps: elevation changes, climbs, and corners on cliff edges. Therefore every PCG chunk needs metadata for:
`elevation`, `slope`, `exposure` (proximity to drop-off/risk). Connects to the cinematic drone camera.

### 3. Vanity/Customization = central system
Heart of cosmetic monetization: skins, decals, fancy designs, colorful urban graffiti, per-player choice.
See `vanity-customization` in roadmap and economy rules.

## Three Archetypes (feel)
| Archetype | Strength | Weakness | Audience |
|---|---|---|---|
| Apex Speedster | High speed/acceleration | Low grip, demands skill | Advanced players, straights |
| Cornering Specialist | Excellent grip and turning | Lower top speed | Winding tracks |
| GT Hybrid | Balanced, burst acceleration | No extreme advantage | Quick direction changes |

Each archetype = `preset` in Driving Feel Designer.

## Burnout Arcade — design ideas (saved for later phase, June 2026)

Questionnaire feedback: blend **Burnout** (spectacular crashes, takedown scoring) + extreme arcade, **playful** car.
- Body: **overshoot** animation on the chassis (implemented as visual layer on Body).
- Wheels: larger rear wheels, **thin** tires (cart style) — implemented in prototype.
- Engine: 2200cc, animal scream (heavy sport bike) — **audio in later phase**.
- Future aesthetic: indie look, open roof, 1960s driver (round seat, glasses) — **not in prototype**.
- Future gameplay: crash/takedown scoring (Burnout-style) — **not in prototype**.

Active handling preset: `_Tuning_BurnoutArcade.asset` · menu: `Tools → RacingProject → Handling Preset → Burnout Arcade (Survey)`.
