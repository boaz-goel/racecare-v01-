# Track: Forest Skill Circuit — Biome: Old Forest Road

> Spec per `design-racing-track` skill · aligned with `research.md` §4.1 (PCG splines, CEI)
> and `design-feel.md` (skill-first arcade, drift/boost mastery, minimal assist).

**Length:** ~1.05 km lap · **Difficulty:** 6/10 · **Theme:** worn asphalt through pine forest

**Archetype balance:**
- **GT Hybrid** — reference car (`_Tuning_RealisticControl`, maxSpeed ~46 m/s)
- **Apex Speedster** — rewards Boost Straight + Crest Descent; punishes Hairpin if overspeed
- **Cornering Specialist** — rewards Forest Esses + Chicane; neutral on long sweepers

## Vehicle CEI inputs (locked baseline)

| Param | Value | Notes |
|---|---|---|
| maxSpeed | 46 m/s (~166 km/h) | hard cap for CEI |
| Lateral grip budget | ~0.92 g planted | from gripAmount 26 + tire coeffs |
| Max steer | 25° | shapes hairpin entry speed |
| Boost | skill-gated via drift charge | long straight after hairpin |

**CEI rule used in builder:** `v_max = sqrt(a_lat × R)` where `a_lat = 9.81 × 0.92`.

## Chunks (ordered)

| # | Name | corner | speed | grip | elev | exposure | favors |
|---|---|---|---|---|---|---|---|
| 1 | Start Straight | L | H | asphalt | flat | L | all — launch / warm-up |
| 2 | Climb S | M | M | asphalt | +14m | M | Cornering — weight transfer |
| 3 | Forest Esses | H | L-M | asphalt | + | M | Cornering — linked turns |
| 4 | Crest Descent | M | H | asphalt | -12m | H | Speedster — commit or lift |
| 5 | Ridge Sweeper | M | H | asphalt | - | M | Speedster / GT — long arc R~95m |
| 6 | Brake Hairpin | H | L | asphalt | - | L | all — brake discipline |
| 7 | Boost Straight | L | H | asphalt | slight - | L | Speedster — drift→boost |
| 8 | Chicane Gate | H | M | asphalt | - | M | Cornering — rhythm |
| 9 | Home Kink | M | M | asphalt | flat | L | GT — exit to finish |

## Checkpoints

4 gates evenly spaced (~25% lap each) for lap timing and future DDA (`research.md` §4.1).

## Flow / encouragement hooks (future UI)

Section markers double as copy hooks for incremental encouragement:
- `CLIMB — stay planted`
- `CREST — lift or commit`
- `BRAKE NOW` (hairpin)
- `BOOST WINDOW` (straight)
- `CHICANE — rhythm`

## Encouragement & boost windows (Phase 8–9)

- `SkillSectionZone` triggers at each skill chunk → `DriveEncouragementHud` banner (Hebrew).
- Green strip = boost window (76–86% lap); orange = drift hints (Esses, Chicane).
- Boost zone adapts copy to `BoostCharge` (drift to charge, SHIFT to fire).

Rebuild track after code changes: `Tools → RacingProject → Build Forest Skill Circuit`.
