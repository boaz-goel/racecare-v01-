# WORLD_BRIEF.md — nothing gets built before it is written down

## The gap this closes

`TRACK_QUALITY_BAR.md` is the **exit** gate: a track is not done until it passes.
This is the **entry** gate: a track is not started until its brief is approved.

Between them, the pipeline currently has nothing. `generate_lap.ps1 -Prompt "..."`
goes straight from a sentence to a layout JSON to geometry — so the first time anyone
sees what was decided, it is already built, and the only feedback available is
"that's not it". Every expensive failure in this project has that shape.

Boaz, 2026-08-11: *"I have a perfect description of the look in my head and we have
never even come close."* That description is the most valuable asset in the project
and it has never once been written down. This file is where it goes.

## The three stages, and the gate

```
  1. RESEARCH  →  2. BRIEF  →  [ APPROVAL ]  →  3. BUILD
                                    ↑
                     nothing is modelled left of this line
```

**1. RESEARCH.** Real references before invention. Real dimensions, real colour
relationships, real proportions of whatever the world claims to be. Output is
evidence — numbers and images — not adjectives.

**2. BRIEF.** The template below, filled in. Written prose plus numbers. No geometry.

**3. APPROVAL.** Boaz reads it and says yes, or corrects it. **A brief takes five
minutes to reject and a day to discover after it is built.** That ratio is the entire
argument for this file.

**4. BUILD.** Only now. And the brief is the thing the result is judged against —
not taste, not memory.

---

## The template

Copy this per world into `Docs/Briefs/<WorldName>.md`.

### 0. One sentence

What is this place? If it needs two sentences it is not one place yet.

### 0.5 Where on Earth — the anchor everything else hangs from

**Added 2026-08-11 after Boaz caught it missing on the first brief.** Name a real
place. Not a biome, not a mood — a place you could point at on a map.

Without it, "red-rock canyon" could be Utah, Wadi Rum, the Dades Gorge or Namibia,
and each of those produces a completely different set of props, buildings, plants and
animals. Every list further down this template is downstream of this one line, so an
unanswered §0.5 means the rest is guesswork wearing a table.

- **The place**, named.
- **How a player identifies it in three seconds** — the one silhouette, plant or
  building that says where they are without a caption.
- **The living things** that belong there, and nowhere else in the game.
- **The vernacular architecture** — what people there actually build, out of what.
- **What would be WRONG here** — the neighbouring biome's props that must not leak in.

### 1. Research — evidence, not adjectives

- Real-world references, with what was actually measured from them
- The proportions that matter (widths, heights, spacings)
- What the reference does that a naive version would get wrong

### 2. Palette — one family, plus the locked accents

`TERRAIN §3.6`: one dominant hue family per world plus the palette accents, and it
must differ from every other shipped world (`BAR A6`).

| Role | Hex | Where it lives |
|---|---|---|
| Dominant (60 %) | | ground, structures, the mass of the frame |
| Secondary (30 %) | | structure lines, edges |
| Accent (10 %) | | from the locked meaning hues — and ONLY on meaning objects |
| Fog / sky target | | the lightest value in frame |

**Colour transitions** — say explicitly how the dominant shifts across a lap. A world
with one flat colour reads as a texture; a world that moves from cool shade to warm
open ground reads as a journey.

### 3. The four depth layers

`TERRAIN §3.1`. Name what occupies each band. A layer with nothing in it is a hole
the eye falls through.

| Layer | Range | What is there | Saturation |
|---|---|---|---|
| Road-side | 0–60 m | | full |
| Midground | 60–400 m | | −25 % |
| Horizon | 400–1200 m | | −60 %, silhouette only |
| Sky | — | | fog target |

### 4. Cheap illusions — the budget is spent here or wasted here

We are **draw-call and fill-rate bound, never triangle bound** (`TERRAIN §2`). For
each effect, say how it is faked:

- What is a billboard rather than geometry
- What is silhouette-only because it is past 400 m
- What is one merged mesh per category rather than N objects
  *(the RCC track pack ships its entire circuit as `oval_mod_lamps`, `oval_mod_walls`
  … — one mesh per category. That is the reference for this line.)*
- What is a shader rather than a light
- What is repeated with variation rather than authored once each

### 5. Prop vocabulary — the named list

The world is made of specific things or it is made of nothing. List them, with a
count and a layer for each:

`fences · buildings · vehicles · parked planes · ships · boats · helicopters · birds ·
trees · plants · road signs · barriers · kerbs · lamps · signage`

For each: how many, which depth layer, merged or separate, and **what it does for the
player** — scenery that does not mark a corner, sell speed, or say where you are is
weight without work.

### 6. The Vector Shape Tool layer

Glow is authored here, not in geometry. Its additive shader needs a background
darker than the glow, so say where that is true in this world.

- Traffic lights / start lights — behaviour and colour
- Helicopter and aircraft lights
- Street lamps
- Anything that must read at 160 km/h

Rule from `GAME_DESIGN`: random is allowed for background, **fixed and learnable for
anything that marks a decision**.

### 7. Reveal points

`TERRAIN §3.4`: the world is only seen at corner exits and crests. List the reveals in
lap order and what each shows. **One landmark seen from three reveals beats three
landmarks seen once** — it gives the world a centre.

### 8. Budget allocation

Draw calls are the scarce resource. Spend them on paper first.

| Category | Draw calls | Notes |
|---|---|---|
| Road + kerbs | | |
| Terrain | | |
| Props (merged) | | |
| Vector glow | | |
| Car + bots + VFX | | |
| **Total** | **≤ 150** | `TEST_LAB §6` |

### 9. Sound

One line per: engine, ambience, the musical idea, and the one sound that belongs to
this world and no other. `AUDIO_DIRECTION` owns the rest.

### 10. What this world is NOT

The most useful section. Name the obvious version we are refusing, so nobody
accidentally builds it.

---

## What approval means

Approved means: **if the built result matches this brief, it is accepted.** That is
the contract in both directions — it binds the builder to the brief, and it binds the
approver to what they approved. If the brief was right and the build matches it and
the result is still wrong, then the *brief template* is missing a section, and this
file gets the fix.
