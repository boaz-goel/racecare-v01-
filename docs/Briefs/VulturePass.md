# World Brief — VULTURE PASS

Status: **DRAFT — awaiting Boaz's approval.** Nothing is built until this is signed off.
Template: `WORLD_BRIEF.md` · Exit gate: `TRACK_QUALITY_BAR.md` · Canon: `STORY_WORLD §4`, registered as *Vulture Pass (canyon rally)* in the Ignition Cup four.

---

## 0. One sentence

A road cut through a narrowing red-rock canyon at last light, where the walls close
in until the only way through a corner is to commit to it.

---

## 0.5 Where on Earth

**Wadi Rum, southern Jordan.** Sandstone and granite fins rising off a red sand
floor, split by *siqs* — corridors narrow enough to touch both walls.

Chosen for three reasons, and none of them is exoticism:

1. **The geology already matches the brief.** §7 called for "a single tall fin of
   rock" as the landmark before the place was picked. Fins and siqs *are* Wadi Rum.
   The world and the location converged on the same shape.
2. **Nabataean rock-cut architecture is the cheapest spectacular landmark that
   exists.** A Petra-style facade is carved *into* the cliff — it is a **flat
   surface**. A monument for the price of a wall. Nothing else buys "wow" this cheaply.
3. **It is the Arabian world Boaz already wants** (techno with Arabic violin), so it
   is the same world rather than a seventh one.

Griffon vultures are native, so the canon name is literal rather than decorative.

**Identified in three seconds by:** the carved facade in a cliff face, black
goat-hair Bedouin tents, and camels standing in the middle distance.

**Living things:** griffon vultures (horizon, circling) · camels (midground, still or
slow) · date palms — **only** at the spring · desert scrub.

**Vernacular architecture:** black goat-hair tents, low and wide, guyed with rope ·
dry-stone animal pens · the carved rock facade. Nothing is tall, nothing is metal,
nothing is new.

**What would be WRONG here:** saguaro cactus (American), acacia savanna (East
African), pyramids or sphinxes (Egyptian), mud-brick kasbahs (Moroccan), oil derricks,
and anything industrial. The current build's warehouse, crane and control tower are
exactly this failure.

**The convergence that makes the lap work:** the chamber is where the light shaft
falls, and it is also where the spring and the palms are. It is the only place in the
lap with warm light on the ground, water, and green. Narrows are cold, dark and dead;
the chamber is one breath of life; then back into the dark. That is not decoration —
it is the drama of the lap, and it is why the palette moves.

## 1. Research — evidence, not adjectives

### 1a. What Vulture Pass actually is today (measured, 2026-08-11)

| Finding | Evidence |
|---|---|
| **Not one canyon prop exists** | The scenery vocabulary in `TrackCanyonRally.cs` is `ControlTower · Crane · Warehouse · MidBuilding · IndTruck · PaddockVan · PowerPole · PowerWire · Billboard · Parked · Tree · Bush · GrassTuft · FlowerPatch · Grass`. That is an industrial estate with a meadow in it. No cliff, no rock wall, no mesa, no bird. |
| **The palette bypasses the locked palette entirely** | 10 hardcoded `new Color(...)` literals, 0 references to `ART_DIRECTION §1.1`. Across all four hand-built tracks: **62 literals, 0 palette references.** The only file in the whole Editor folder that uses the locked palette is `GarageInteriorTheme.cs`, written today. |
| **Every track reaches for the same colours** | The literals here are `(0.90,0.70,0.50) (0.90,0.62,0.40) (0.80,0.55,0.34) (0.88,0.72,0.55) (0.76,0.50,0.30)` — five shades of sand. Each builder independently picked "desert-ish", which is why the tracks are indistinguishable. |
| **Copy-paste lineage** | Section markers `beachStart` / `beachEnd` exist in a canyon track. It was branched from the tropical builder. |
| **Theme = a tint pass** | `ApplyDesertTheme(root)` recolours a shared generic prop set. Theme changes the hue; it never changes what the world is made of. |
| Scale | 1,713 unique objects · 787 surfaces · 5.0 km lap · 1 lap in the Cup |

**The single sentence version:** the track is a generic prop library sprayed with a
tint, and the tint is the same family everywhere. That is the mechanical cause of
"no colour variety, the palette is ugly and the same" — not taste, not skill.

### 1b. What a canyon rally actually looks like

The proportions that matter, and that a naive version gets wrong:

- **Walls are close and tall.** The drama is the *ratio* of wall height to road width, not the size of the canyon. Road 26 m, walls 30–80 m: the wall must be taller than the road is wide, or it reads as an embankment.
- **The corridor breathes.** Real canyons alternate narrows and chambers. A constant-width trench is boring by the third corner. Plan: 2 narrows (walls within 40 m of the road) and 2 chambers (walls 150 m+ back) per lap.
- **Light arrives sideways, in slots.** In a deep canyon the sun does not light the floor — it lights the top third of one wall and the floor stays in cool shade. **This is the whole look**, and it is free: one low sun and correct wall geometry.
- **Rock is layered, not lumpy.** Sedimentary rock reads as horizontal bands of value. Bands are what make crude geometry read as rock; noise makes it read as clay.
- **The vulture is the name.** A named world needs the thing it is named after to appear. Slow circling silhouettes against the sky cost almost nothing and are the one image a player will describe to someone else.

---

## 2. Palette — one family, plus the locked accents

`ART_DIRECTION §1.3`: **cool world, hot accents — always that pairing.** A daylight
tan canyon breaks it, which is exactly what the track does today.

**The move: last light.** The canyon floor sits in cool plum shadow; the low sun
catches only the upper wall in amber. This satisfies the locked palette, gives the
world a hue family nothing else in the game has, and is the reason to build a canyon
at all.

| Role | Hex | Where it lives |
|---|---|---|
| Dominant 60 % | Plum Carbon `#14101F` → Panel Indigo `#231A38` | canyon floor, lower walls, everything in shade |
| Secondary 30 % | Slate Haze `#6E6288` | rock banding, dust, mid-wall value steps |
| Rim / hot accent | Afterburn Amber `#FF8A00` at low intensity | the top third of sunlit walls, and rim light on every ridge |
| Meaning accents 10 % | Magenta / Lime / Violet | ONLY on car, boost, gates, signage — never on rock |
| Fog / sky target | dusty warm `#D9A88C` | the lightest value in frame; the slot of sky above the canyon |

**Colour transition across the lap** — this is the section the current track has
nothing to say about, and the reason it reads flat:

1. **Start, open plateau** — widest, warmest, most sky. Highest value in the lap.
2. **Descent into the narrows** — value drops, saturation drops, walls take the frame.
3. **The chamber** — one shaft of amber light hits the floor. The only warm ground in the lap.
4. **Final narrows** — coldest and darkest, walls closest, headlights start to read.
5. **Exit onto the plateau** — sky returns all at once. This is the reward.

A player should be able to say which part of the lap a screenshot is from. Today they
cannot.

---

## 3. The four depth layers

`TERRAIN §3.1`. A layer with nothing in it is a hole the eye falls through.

| Layer | Range | What is there | Saturation |
|---|---|---|---|
| Road-side | 0–60 m | road, kerbs, rock walls, boulders at the verge, signs, marker posts, dust | full, darkest values, all contrast |
| Midground | 60–400 m | wall shoulders, talus slopes, the far side of chambers, power line crossing the gorge | −25 %, values 30 % toward fog |
| Horizon | 400–1200 m | mesa silhouettes stepping back in 3 value bands, circling vultures | −60 %, silhouette only |
| Sky | — | dusk gradient, the slot between walls | lightest value, fog target |

---

## 4. Cheap illusions — where the budget is actually spent

We are **draw-call and fill-rate bound, never triangle bound** (`TERRAIN §2`).

- **Rock banding is a shader, not geometry.** Horizontal value bands on world-space Y. One material, zero extra triangles, and it is what makes rock read as rock.
- **Horizon mesas are 3 flat silhouette planes**, one per value band, never modelled.
- **Vultures are billboards** — 4 tris each, a slow circling path, silhouette only.
- **The light shaft in the chamber is a single soft quad**, not a volumetric.
- **One merged mesh per prop category.** The reference is the RCC track pack, which ships an entire circuit as `oval_mod_lamps`, `oval_mod_walls`, `oval_mod_trees` — one mesh per category. Our 787 separate surfaces are the opposite of this and are the draw-call problem.
- **Dust is one particle system at the verge**, not per-object.
- **Wall variation is 4 rock modules mirrored and rescaled**, never 40 unique rocks.

---

## 5. Prop vocabulary — counted, layered, and each with a job

Everything below replaces the industrial set. **Delete: Warehouse, Crane, ControlTower, MidBuilding, IndTruck, PaddockVan, FlowerPatch, Grass, GrassTuft.** They belong to a city track and are the reason this world has no identity.

| Prop | Count | Layer | Merged | Its job |
|---|---|---|---|---|
| Rock wall module | 4 kinds, ~60 placements | road-side + mid | 1 mesh | the world; the corridor itself |
| Boulder | 3 kinds, ~40 | road-side | 1 mesh | marks corner entries — placed, never scattered |
| Talus slope | 2 kinds, ~20 | mid | 1 mesh | joins wall to floor so the wall does not look pasted on |
| Mesa / fin silhouette | 3 planes | horizon | 1 mesh | depth; the 3 value bands of §3 |
| **Nabataean facade** | 1 | mid | 1 mesh | THE landmark. Carved into the cliff, so it is a flat surface — a monument for the price of a wall |
| **Vulture** | 6 billboards | horizon | 1 mesh | the name. The image players repeat |
| **Camel** | 4 | mid | 1 mesh | says where you are in one silhouette. Still or very slow — never crossing the road |
| **Bedouin tent camp** | 1 camp, 3 tents | road-side | 1 mesh | black goat-hair, low and wide. The only human presence |
| **Date palm** | ~9 | road-side | 1 mesh | **only at the spring, in the chamber** — the single green in the lap |
| Dry-stone pen | 2 | road-side | 1 mesh | scale reference beside the camp |
| Desert scrub | 3 kinds, ~80 | road-side | 1 mesh | ground variation (BAR A11) |
| Marker post | ~50 | road-side | 1 mesh | reads the corner before you see it |
| Distance board | 9 | road-side | 1 mesh | braking reference — information, not decoration |
| Rally signage / banners | ~12 | road-side | 1 mesh | commercial signage per `GAME_DESIGN` |
| Wrecked car | 2 | road-side | 1 mesh | story; says others came through here |

**Ground treatments — three, distinguishable (BAR A11):** dark asphalt road · pale
gravel runoff at the verge · red-dust canyon floor beyond it. Today there is one.

---

## 6. The Vector Shape Tool layer

Additive glow needs a background darker than the glow. At last light in a canyon,
that is true everywhere — this world is the best case for the tool in the game.

| Element | Behaviour | Colour |
|---|---|---|
| Start lights | fixed F1 sequence | palette accents |
| Corner marker posts | fixed slow pulse — **learnable**, per `GAME_DESIGN` | Electric Violet `#8A5CFF` |
| Distance boards | steady, no animation | Xenon White |
| Rally floodlights | random flicker — background only | Xenon White |
| **Bedouin oil lanterns** | random slow flicker — background, and the only warm light at ground level | Afterburn Amber, low |
| **Facade edge line** | steady rim along the carved profile, so the monument reads in silhouette at dusk | Xenon White, low |
| Vulture eyes / rim | none — silhouette only | — |

Rule: random for background, **fixed and learnable for anything marking a decision.**

---

## 7. Reveal points

`TERRAIN §3.4` — the world is only seen at corner exits and crests.

| # | Lap position | Reveal |
|---|---|---|
| 1 | Start crest | the whole canyon below, mesas layered behind — the establishing shot |
| 2 | Descent exit | walls close overhead for the first time |
| 3 | Chamber entry | the light shaft, and the vultures circling in the sky slot |
| 4 | Final narrows exit | the plateau and the sky return at once |

**One landmark, seen three times.** A single tall fin of rock, visible from reveals 1,
3 and 4 at different distances and angles, gives the world a centre. Three separate
landmarks seen once each do not.

---

## 8. Budget allocation — spent on paper first

| Category | Draw calls | Notes |
|---|---|---|
| Road + kerbs + markings | 6 | |
| Terrain / canyon floor | 4 | |
| Rock walls + talus (merged) | 8 | one per category, per §4 |
| Props (merged by category) | 12 | 12 categories in §5, one call each |
| Horizon + sky | 5 | 3 silhouette planes |
| Vector glow | 6 | |
| Car + bots | 40 | 13-car grid |
| VFX / particles | 10 | |
| HUD | 15 | |
| **Total** | **106** | of ≤ 150 (`TEST_LAB §6`) — 44 in hand |

Today's 787 surfaces cannot fit this. **The merge pass is not an optimisation, it is
the thing that makes the world affordable.**

---

## 9. Sound

- **Engine:** unchanged (the 3-loop Maserati crossfade already validated).
- **Ambience:** wind through a gap, rising in the narrows and dropping in chambers. The corridor should be audible with your eyes shut.
- **Musical idea:** low desert drone with a single high sustained note, entering only in the chamber.
- **The one sound that is only here:** the vulture's call, twice a lap, always in a wide section — never during a corner.

---

## 10. What this world is NOT

- **Not a desert.** Open sand is the opposite of this brief. The subject is a *corridor*.
- **Not daylight.** Overhead noon light flattens everything to one value and is the single most common reason a stylized scene looks cheap (`TERRAIN §3.5`).
- **Not tan.** Five shades of sand is what it is today and is why it looks like every other track.
- **Not an industrial estate.** No warehouse, no crane, no control tower.
- **Not scattered.** Every boulder marks something. Scenery that does not mark a corner, sell speed, or say where you are is weight without work.
