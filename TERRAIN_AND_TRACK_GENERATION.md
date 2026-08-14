# TERRAIN_AND_TRACK_GENERATION.md — The World Engine

**Not a bible — a living worklist + reference, in the same class as
`ART_UPGRADE_PLAN.md`.** It documents the terrain/track generation pipeline as it
*actually exists today*, states the look theory that governs it, and specifies the
work in the order that makes the world beautiful first and complex second.

Subordinate to every bible. Where it touches look, `ART_DIRECTION.md` wins. Where it
touches measurement, `TEST_LAB.md` wins. Where it touches Blender craft,
`LLM_3D_DIRECTOR.md` wins. Nothing here introduces a new palette, a new budget, or a
new naming convention.

> **The goal, in Boaz's words (2026-08-05):** build the environment *correctly and
> simply*, so it works as one coherent whole and is *interesting* — and only then add
> complex content: structures, bridges, statues, characters.
>
> **That order is the doc's spine.** §3 and §4 (the look) come before §6–§9 (the
> content). Adding statues to an environment that has no depth structure makes it
> busy, not beautiful.

> **For Claude Code:** read this together with the `track-world-generator` skill. The
> skill tells you how to *run* the pipeline; this doc tells you what the pipeline
> *is*, what is real vs. aspirational, and what we build next. Status markers
> (`SHIPPED` / `PARTIAL` / `PLANNED`) are load-bearing — never describe a `PLANNED`
> item as if it works.

---

## 1. WHAT EXISTS TODAY (verified against source, 2026-08-05)

Pipeline: **local LLM → `lap_validator.py` → `compose_track_lap.py` →
`lap_theme.py` / `lap_props.py` → FBX → `GeneratedTrackInstaller` (Unity menu 90).**

### 1.1 The road

`lap_validator.py` repairs whatever the LLM emitted into a legal loop. Hard law,
never bypassed:

| Constant / rule | Value | Where |
|---|---|---|
| `MAX_SLOPE` | `0.15` (bridges `0.10`) | `lap_validator.py:26` |
| `ROAD_WIDTH` (crossing check) | `45.0 m` | `lap_validator.py:27` |
| `DEFAULT_RADIUS` | `30.0 m` | `lap_validator.py:25` |
| Heading closure | signed turn angles sum to **+360°** | `_close_heading` |
| Position closure | error → `0` (greedy stretch, 8 headings, clamp 600 m) | `_close_position` |
| Net elevation | sums to zero | `_balance_elevation` |
| Self-intersection | centerline pair check vs. 45 m width; fallback = convex 4-corner loop | `_self_intersects` |
| Sampling | `_centerline_samples(seq, step=6.0)` | the master sampler — reuse it |

`compose_track_lap.py` walks the repaired sequence into mesh: `TURN_SECTIONS=12` per
90°, `STRAIGHT_STEP=5.0 m`, `HALF = ROAD_HALF (20) + SHOULDER (2.5) = 22.5 m`
half-width. Then road paint, kerb ribbons, previews, and the **NORMALS GUARD**
(`ensure_upfacing`) — which exists because inverted road triangles once made the car
fall through the world (`LLM_3D_DIRECTOR.md §8`).

### 1.2 The terrain

One mesh, not a Unity Terrain. Built by `lap_theme.build_terrain`:

| Constant | Value | Meaning |
|---|---|---|
| `TERRAIN_EXTENT` | `1200.0 m` | half-extent from lap centre |
| `TERRAIN_RES` | `110` | grid verts/side → **~21.8 m cells**, 23,762 tris, 1 draw call |
| `CORRIDOR_FLAT` | `40.0 m` | fully flattened this close to the centreline |
| `CORRIDOR_BLEND` | `110.0 m` | noise fades back in out to here |

`height_at(x, y, ctx)` is **the one source of truth** — terrain grid, rocks and flora
all seat on it:

```
h = fbm-noise × amp(rim ramp + peak_amp)      # base landscape, ridged for mountain themes
  + center_peak · gaussian(d_center)          # THE MOUNTAIN, road wraps its flank
  − shore_tilt · max(0, x − cx)               # one side slides under the sea
then, near the road:
  target = road_z − (45.0 if mode == "chasm" else 1.2)
  d < CORRIDOR_FLAT  → h = target             # hard flatten
  d < CORRIDOR_BLEND → smoothstep blend
```

Face materials are assigned by a hard height threshold: `MAT_Ground`, `MAT_High`
above `snowline`, `MAT_Low` below `water_level` / `lava_level` (emissive for lava).

### 1.3 Three observations that explain how it currently looks

**(a) Terrain follows the road; the road never follows the terrain.** Every metre of
every lap is an *embankment* — ground bulldozed flat to `road_z − 1.2` for 40 m
either side. The one exception, `mode == "chasm"`, is triggered by the LLM declaring
a `bridge` piece, not by the terrain. This is why worlds read as *a ribbon laid on
scenery* rather than *a road cut through a place*.

**(b) The ground you actually see is the coarsest thing in frame.** At 21.8 m cells,
the 0–150 m band either side of the road — the only terrain a driver ever looks at —
is described by roughly seven vertices. Everything beyond it is fine, because
distance hides it.

**(c) There is no depth separation.** Near ground, mid ground and horizon ridges all
use the same materials at the same saturation, and no fog couples them to distance.
That is the single biggest thing standing between the current output and a beautiful
frame — see §3.1.

### 1.4 What does NOT exist

No fog/sun derived from theme · no tunnels, cuts, or at-grade sections · no
difficulty rating from geometry · no lap-time estimate before Unity · no sector
classification · no data handed to Unity beyond the FBX itself · no repeatable
look-comparison renders.

### 1.5 The crossing check was flat, and it silently destroyed stacked layouts (FIXED 2026-08-10)

`lap_validator._self_intersects` compared only `dx`/`dy`. Height was never even
sampled — `_centerline_samples` returned 2-tuples. Any lap that passed over
itself therefore read as a collision, and `_rectangle_fallback` **replaced the
whole design with a convex 4-corner loop**. The failure was quiet: you asked for
an overpass and got a rectangle, with only a line in the repair report.

This is why §1.4 lists "no tunnels, cuts, or at-grade sections" — the ambition in
§7 was blocked at the validator, not at the mesh code.

Now: `_centerline_samples` carries `z` (turns hold height, straight/hill/bridge
interpolate it — jumps are forced flat by `_sanitize`), and a plan-view overlap
only counts as a collision when the vertical gap is under `VERTICAL_CLEARANCE`
(8 m). A flat lap has `dz = 0` everywhere and behaves exactly as before.

Verified at the boundary: 7.9 m separation is rejected, 8.1 m is allowed, and a
30 m overpass survives `repair_lap` without the rectangle fallback firing.

**This unblocks §7's terrain-led construction** (bridge/tunnel/cut) and any
multi-storey layout, including interior spirals like a car-park circuit.

---

## 2. BUDGETS — THE MOBILE NUMBERS THAT GOVERN EVERYTHING

From `TEST_LAB.md §6`. **These, not PC numbers, are the constraint.**

| Resource | Budget |
|---|---|
| Frame | 16.6 ms (60 fps) — ~8 ms render / ~4 ms scripts / ~2 ms physics |
| Draw calls in race | ≤ **150** |
| Triangles on screen | ≤ **300 k** |
| Particles | ≤ 500 |
| Memory | ≤ 1 GB |

Terrain today: **23.7 k tris, 1 draw call** — ~8 % of the tri budget for the whole
ground plane. That is cheap, and it means §4's resolution increase is affordable:
`TERRAIN_RES` 110 → 160 costs 23.7 k → 50.5 k tris, still one draw call, still 17 %
of budget. **We are not tri-bound. We are draw-call bound and fill-rate bound** —
which is why the look work below buys shape and light, never more unique materials.

---

## 3. THE LOOK METHOD — how a stylized racer becomes beautiful

Theory first, because this is where the result is decided. Seven principles, ordered
by how much they move the image.

### 3.1 Depth is built from value and saturation, not from distance

The strongest lever in any outdoor scene is **aerial perspective**: things far away
lose saturation and contrast and drift toward the sky/fog colour. Human depth
perception reads that before it reads size or parallax. A scene without it looks
flat and toy-like no matter how good the assets are; a scene with it looks
photographic even with crude geometry.

Author the world as **four explicit layers**, each with its own value band:

| Layer | Range | Treatment |
|---|---|---|
| Road-side | 0–60 m | full saturation, darkest values, all contrast |
| Midground | 60–400 m | −25 % saturation, values pulled 30 % toward fog |
| Horizon ridges | 400–1200 m | −60 % saturation, values pulled 70 % toward fog, silhouette only |
| Sky | — | the lightest value in frame, and the fog target colour |

Working rule: **every doubling of distance costs ~15 % saturation** and moves value
toward the fog colour. In our pipeline this is one Unity fog setting plus a fog
colour that matches the sky — it costs nothing and changes everything.

`ART_DIRECTION.md §2.4` already specifies the tint: toward Plum Carbon `#14101F`
with a faint violet lift, with neon trackside punching through.

### 3.2 At 160 km/h, only silhouette and edge survive

The car covers 44 m/s. Any given object is on screen for 1–2 seconds and is
approached head-on, so it grows from a distant shape into a passing blur. Surface
detail below roughly 0.5 m is never resolved. Two consequences:

- **Spend on shape, never on surface.** A big simple statue reads; a detailed one
  reads as the same blob and costs ten times more. This is exactly
  `LLM_3D_DIRECTOR.md §2` — silhouette before detail — applied to the environment.
- **Edges are where the eye lands.** Ridge lines, roof lines, the top edge of a
  canyon wall, the rim of a tunnel portal. Light those edges (rim light, value
  contrast against sky) and the frame reads instantly.

### 3.3 The environment is a timeline, not a space

The player never sees the world as a map. They experience it as a **one-dimensional
sequence** along the spline. So author it like a timeline, with rhythm:

> **The 10-second rule.** Every ~8–12 seconds of driving (~350–530 m at pace) there
> should be exactly one **event** — a landmark reveal, a tunnel mouth, a valley
> opening up, a biome change, a structure crossing overhead. Between events, calm.

Uniform noise across the whole lap has no rhythm, and no amount of asset quality
fixes that — it is why a technically good procedural world can still feel boring.
Density everywhere is the same as density nowhere. **Contrast creates interest;
constancy destroys it.**

A 2100 m lap at ~58 s therefore wants **5–6 events**, not thirty.

### 3.4 Corners and crests are the only places scenery enters the frame

On a straight, the view barely changes. New content is revealed at exactly two kinds
of moment: **the exit of a corner** (the camera sweeps and a new vista arrives) and
**the crest of a climb** (the ground drops away and the horizon appears at once).

Therefore landmarks are not placed by distance from the road — they are placed **in
the view cone of a reveal point**. Practically: from the sampled centreline, find
crest points and corner exits, project a forward cone (±25°, 150–600 m), and place
the hero asset inside it. The same landmark seen from three different reveals across
one lap is worth more than three separate landmarks seen once each — it gives the
world a *center*, which is what makes a place feel like a place.

### 3.5 Commit to one light direction, and keep it low

One sun per world, elevation **25–35°**. Low light gives long shadows across the
terrain, separates ridges from one another, and produces rim light on every edge —
the effect in §3.2. Overhead noon light flattens everything into the same value and
is the most common reason a stylized scene looks cheap.

`ART_DIRECTION.md §1.3` already fixes this: cool crisp directional key (~6500 K,
faint violet tint), ~35° elevation, deep cool ambient, emissives do the warming.
**Cool world, hot accents — always that pairing.**

### 3.6 Fewer hues, more values

A world should read as **one dominant hue family plus the palette accents**. The
temptation with a theme system is to give every theme its own colour set; the result
is an asset dump. Restraint is what makes it look authored.

Two tests, both from `ART_DIRECTION.md §8`, run on every beauty render:
- **Squint test** — does the frame decompose to roughly 60 % dominant carbon/indigo,
  30 % violet/white structure, 10 % accent burn+lime?
- **Grayscale test** — with colour removed, is the road still obviously the road?
  `§2.2` requires ≥ 40 % luminance separation between the drivable surface and its
  surroundings. Our asphalt is near-black `#211E2B`, so the *surroundings* must carry
  the lighter value, and the kerbs must stay bright. **A dark road on dark ground is
  the failure mode to watch for.**

And the law that overrides taste: meaning-hues (`§1.2`) never appear on scenery. A
magenta rock is a bug, because players drive at magenta.

### 3.7 Motion at the roadside is what sells speed

`ART_DIRECTION.md §3.4` item 6: objects whipping past the camera *are* the speed
sensation, and an empty roadside kills it. Posts, flags, fences and neon markers
every 10–20 m. This is a look requirement, not a decoration — it belongs to the
environment pass, not the props pass.

### 3.8 The instrument: a repeatable beauty render (`PLANNED`, do this first)

**You cannot do look development without a stable comparison.** `render_beauty` in
`compose_track_lap.py:483` already renders one drive-height view. Extend it to
**four fixed cameras at 25 / 50 / 75 / 100 % of lap distance**, always at the same
arc-length fractions, always at driver eye height, always the same FOV (60° per
`ART_DIRECTION.md §1.3`).

Written to `Temp\look_00.png … look_03.png`. Then every change to terrain, fog,
materials or scatter is an honest A/B — put the before and after side by side and
judge. Without this, look work is guessing, and guessing costs credits.

This is the same discipline as `LLM_3D_DIRECTOR.md §1` ("never build blind"), applied
to worlds instead of assets.

---

## 4. THE LOOK PASS — ordered worklist (do this before any new content)

Ordered by impact ÷ cost. Each item is small; together they are the difference.

| # | Item | Status | Change | Why it matters |
|---|---|---|---|---|
| **L0** | **Deterministic look sheet + value analysis** | `SHIPPED` 2026-08-05 | `lap_camera.py`, wired into `compose_track_lap.main` | The instrument. 9 frames per generation at reveal points, plus `analyze_frame` scoring every frame BLACK/FLAT/NO SKY/MURKY/OK. |
| **L1a** | **Gradient sky + committed low sun** | `SHIPPED` 2026-08-05 | `lap_camera.setup_world` / `setup_sun`, `atmos` block on `volcano_lava` | §3.1 + §3.5. Took the lava world from a flat dark-red wall to readable ridge silhouettes against a hot horizon. |
| **L1b** | **Fog → Unity** | `PLANNED` | `atmos.fog_density` + `horizon` via manifest → installer | Blender-side fog is a dead end (see below); Unity is where fog actually ships. |
| **L2** | **Near-corridor terrain resolution** | `PLANNED` | `TERRAIN_RES` 110 → 160, measure | §1.3(b). The ground you actually see stops being seven-vertices coarse. +27 k tris, still 1 draw call. |
| **L3** | **Kill the dead-flat shoulder** | `PLANNED` | `height_at`: micro-noise ±0.4 m inside `CORRIDOR_FLAT` but outside `HALF`; pull `CORRIDOR_FLAT` 40 → ~28 m | The 17.5 m of perfectly flat nothing either side of the road is the most artificial thing in frame. |
| **L4** | **Dithered material boundaries** | `PLANNED` | `build_terrain`: offset the `snowline` / `water_level` test by fbm noise per face | Hard `zc > snowline` draws a contour line around every mountain. Noise-breaking the boundary removes the strongest "procedural" tell. |
| **L5** | **Horizon ridge silhouette** | `PARTIAL` | verify `peak_amp · rim^1.35` yields a readable skyline; add a dedicated far ridge ring if not | §3.1 layer 3. Ridges must read as *shape against sky*, nothing more. |
| **L6** | **Roadside rhythm** | `PARTIAL` | `lap_props`: posts/markers at 10–20 m spacing along the full route | §3.7. Kerbs already run the full route; markers do not. |
| **L7** | **One hero landmark, placed by view cone** | `PLANNED` | new placement rule in `lap_theme` using crest/corner-exit detection | §3.4. Gives the world a centre. One landmark seen three times beats three seen once. |
| **L8** | **Event rhythm audit** | `PLANNED` | report events/lap in the generator log against the 10-second rule | §3.3. Makes "is it interesting?" a number you can read before opening Unity. |
| **L9** | **Chamfer the props** | `SHIPPED` 2026-08-06 | `lap_theme.chamfer`, called from `_box` / `_cone` / `lap_props._add_box` / `_add_tower` | Nothing in the pipeline had a single bevel — `grep -i bevel tools-blender/*.py` returned empty. Every prop was a raw primitive with perfect 90° edges, and a perfect edge catches no light. Gated by size (`CHAMFER_MIN_BOX` 2.0 m / `CHAMFER_MIN_CONE` 1.5 m): measured cost is ×4.33 faces on a cube, so only shapes big enough for the highlight to read get one. |
| **L10** | **Per-world palettes** | `SHIPPED` 2026-08-06 | `lap_theme.WORLD`, ART_DIRECTION §1.1 amended | Every theme was a `_mix()` of the same seven colours — which contained no green at all, so a tropical island could only ever be "beige and cyan". This is the mechanical reason worlds read as siblings rather than places. Meaning hues stay reserved; APEX *value* discipline still applies. |

| **L11** | **Water in depth bands** | `SHIPPED` 2026-08-06 | `build_water`: 64×64 plane, material by terrain depth under each cell | Water was ONE quad hardcoded to `PALETTE["teal"]` — the theme's own water colour was read by nothing, so every sea in every world was identical. Now four bands (foam / shallow / mid / deep) from the sea floor beneath. Free: no shader, no texture, ~4 k flat faces. |
| **L12** | **Wild road (no circuit furniture)** | `SHIPPED` 2026-08-06 | `wild: True` on a theme → `build_lap_mesh(wild=)` + `build_props(wild=)` | Boaz: "road with no fences or shoulders, no flags, just road and nature." Strips GP walls, kerbs, runoff aprons, flag poles and trackside lights; keeps the start arch and bridge towers. Geometry is still computed and simply not linked, so the wild and circuit paths stay provably identical up to the edge. |
| **L13** | **Triplanar mapping on terrain and rock** | `PLANNED` | terrain + mesa materials | A UV-mapped texture stretches into smears on any steep face, and this pipeline is *made* of steep faces — mesa walls, cut banks, the climb from y=40 to y=100. Triplanar projects from three world axes and blends by normal, so a cliff and a plateau get the same texel density with no unwrapping at all. It is the single fix for "why do the rocks look smeared", and it costs three texture samples instead of one on the surfaces that need it. |
| **L14** | **Theme mechanics, not theme paint** | `PLANNED` | per-theme hooks in the installer | A theme currently changes colours and props. It should change what the ROAD DOES. Two worked examples, adopted 2026-08-13 from an external doc: lightning that strikes marked points and leaves a temporary boost pad, so the storm is something you drive *for*; and a lava tide that rises and falls **on the music's beat**, covering and revealing an alternate line, so the soundtrack becomes a track feature rather than an accompaniment. Subject to STORY_WORLD: the mechanic is adoptable, the Greek-mythology dressing it arrived in is not — this project has its own canon. |

**L9 and L10 were not on this list until 2026-08-06.** The list covered terrain, light and
placement, and assumed the props themselves were fine. They were not — and no amount of
L1–L8 would have fixed a raw-primitive prop in a seven-colour world. Worth remembering the
next time a look problem seems to have no matching worklist row.

**Only after L0–L8 read well in the four beauty renders** do we start §6–§9: tunnels,
spans, statues, characters. That sequencing is the whole point of this document.

### 4.1 Verified findings from the first look pass (2026-08-05, Blender 5.1)

Recorded so nobody re-derives them. All four cost real time to find.

1. **Blender-side fog is not available.** World Volume Scatter renders the frame
   pure black at every density tried (0.0018 → 0.0004), with and without
   `use_volume_custom_range` + `volumetric_start/end/samples`. And the classic
   "mist pass → mix node" recipe is gone: the 5.x compositor rewrite removed
   `scene.node_tree` **and** the `CompositorNodeMixRGB` / `CompositorNodeMix` /
   `CompositorNodeComposite` node types. Fog therefore lives in Unity only;
   `lap_camera._setup_fog` keeps a `preview_fog` flag to re-test on a later Blender.
2. **Never ray-cast the scene to find the ground.** `build_clouds` puts real
   geometry at 150–250 m, so a scene-level downward ray hits a *cloud* — every
   camera got "lifted clear of the ground" to cloud altitude and rendered black
   (mean luminance 0.0003). `lap_camera.ground_z` casts against the `Terrain`
   object only.
3. **A raised camera aimed at the road tips the sky out of frame.** The first hero
   renders were a wall of brown with no lightest value anywhere. Hero shots aim
   *level* (`SHOTS["hero"]["level"] = True`) and let the road enter from below as
   a leading line.
4. **Judging renders by eye is not reliable — measure them.** A fully black look
   sheet passed visual inspection twice because the PNGs were ~500 KB and looked
   plausible in a thumbnail. `analyze_frame` now scores every frame on mean, value
   range (p90−p10), sky-band vs ground-band brightness, and bright fraction. It
   catches BLACK / FLAT / NO SKY / MURKY in one log line.

5. **The sky gradient never worked — the Z sign was backwards** (found 2026-08-06). The
   ramp in `lap_camera.setup_world` is driven by the view vector's Z with the comment
   "Z runs -1 (straight down) .. +1 (zenith)". It is the other way round: looking UP
   yields NEGATIVE Z, so the ramp clamped at position 0 and **every world, since L1a
   "shipped", rendered a flat single-colour wall above the skyline** — the largest area
   in most frames carrying no information at all. A measured A/B (`TexCoord>Normal` vs
   `Geometry>Incoming`, each with and without negation, rendered and sampled) settled it:
   the two source nodes agree with each other, the sign was the whole bug. Fixed with a
   `MULTIPLY -1` before the ramp.

   Two lessons worth more than the fix. **(a)** `analyze_frame` scored those flat skies
   `OK` for months, because a bright flat sky satisfies "top of frame is the lightest
   band" perfectly — the metric was answering a different question than the one we cared
   about. **(b)** The atmosphere numbers were tuned *against* the bug: `exposure -0.35`
   existed to fight the overexposure the flat wall caused, so fixing the sky instantly
   under-lit the whole island and both had to move together. Anything calibrated against
   a broken system inherits the breakage.

**Also observed, feeding L2–L4 and §3.6:** the lava world's ground albedo is ~1 %
(`hex_to_linear("211E2B")` ≈ 0.011 linear), so nothing lit reads at all and the
frame's entire structure comes from the emissive fissures and the sky. And a
`peak_amp` of 420 m means the hero camera is frequently occluded by a foreground
mountain — camera placement needs the same view-cone test as landmark placement
(§3.4), not just a ground clamp.

---

## 4.2 THE FAMILY ENGINE + CARIBBEAN FLAGSHIP (`SHIPPED` 2026-08-05)

`lap_scatter.py` — placement by rule, not by sprinkle. A world is a few FAMILIES,
each with 5–6 VARIANTS, each with a ROLE that decides *where* it goes:

| Role | Placement | Count |
|---|---|---|
| `texture` | stratified blue-noise over the allowed annulus, with clustering | hundreds |
| `accent` | inside the view cone of a REVEAL POINT (§3.4) | 5–20 |
| `landmark` | the spot the MOST reveal points can see; turned to face them | 1–2 |
| `horizon` | on the skyline ring outside the play area — the thing you never reach | 1 |
| `gate` | ON the centreline, aligned to road heading — you drive through it | 1 |

Rules filter candidates on slope, elevation band, distance from road, and
**exposure** (height above the local 70 m ring — the signal that separates "boulder
on a ridge line" from "boulder in a ditch"). Big roles claim their spot first so a
palm tree can never push the landmark off its ridge.

`lap_pirate.py` — Boaz's flagship brief as a worked example. Nine families:
`palm` ×6 (height and lean are the two variant axes — the brief asks for varying
heights), `thicket` ×5, `shore_rock` ×5, `small_wreck` ×4, `brazier` ×3,
`parrot` ×4, plus the three story pieces: **`wreck_gate`** (a galleon wrecked
across the track, deck spanning above `ARCH_CLEARANCE`), **`skull_cave`**
(landmark, `face_viewer`), **`volcano`** (horizon; Unity owns the eruption VFX —
baked plume geometry would look dead).

Run it: `generate_lap.ps1 -SpecFile tools-blender\spec_caribbean_flagship.json`.
First build: 678 placements, all three story pieces landed, +84 k faces into Flora.

**Integration rule learned:** `GeneratedTrackInstaller` matches children by EXACT
name (`go.name == "Flora"`, `case "Rocks":`). New objects called `PirateFlora`
would miss every collider rule, so families declare a `sink` and
`lap_pirate._merge_into` folds geometry into the existing `Flora`/`Rocks` mesh,
offsetting material indices. The installer stays untouched.

**Open, measured:** Flora is now ~92 k faces (≈184 k tris) from one child — over
half the 300 k budget of §2 before the car and VFX. Needs LODs or a lower texture
count before this ships; `analyze_frame`'s `bright` threshold (0.15) is also
mis-calibrated for a bright tropical world and reads 1.000 on every frame, so
trust `range` and `sky`/`ground` there instead.

---

## 5. MODULE C — THE MANIFEST (`PLANNED`, small, unblocks everything)

Today the generator hands Unity an FBX and nothing else; every number computed in
Python is printed to a log and thrown away. `compose_track_lap.main()` writes
**`lap_manifest.json`** beside the FBX:

```json
{
  "schema": 1,
  "theme": "volcano_lava",
  "surface": "asphalt",
  "seed": 33,
  "lap_length_m": 2140.5,
  "estimated_lap_s": 58.4,
  "atmos": { "fog_hex": "#14101F", "fog_density": 0.012,
             "sun_elev_deg": 32, "sun_azimuth_deg": 215, "sun_hex": "#F5F0FF",
             "ambient_hex": "#231A38" },
  "events": [ { "at_m": 340, "kind": "LANDMARK_REVEAL" },
              { "at_m": 905, "kind": "TUNNEL" } ],
  "difficulty": { "D": 63.2, "band": "PRO", "calibrated": false },
  "sectors": [ { "start_m": 0, "end_m": 640, "kind": "SPEED" } ],
  "constructions": [ { "start_m": 820, "end_m": 905, "kind": "TUNNEL", "depth_m": 14.2 } ]
}
```

`GeneratedTrackInstaller.Install()` reads it and applies fog / sun / sector data.
Schema is versioned; a **missing manifest must fall back to today's behaviour** so
existing FBX files keep installing.

---

## 6. MODULE D — ATMOSPHERE PRESETS (`PARTIAL` — half already exists)

`THEMES` in `lap_theme.py` already carries the geographic identity of a world —
`base_amp`, `peak_amp`, `ridged`, `snowline`, `water_level` / `lava_level`, ground /
high / low colours, rock and flora counts. **That is the climate preset system.** It
simply stops at the Blender boundary.

The gap is §3.1 and §3.5: Unity-side atmosphere is not derived from the theme. Add an
`atmos` block per theme, carried by the manifest:

| Field | Drives |
|---|---|
| `fog_hex`, `fog_density` | Unity fog — the depth stack of §3.1 |
| `sun_elev_deg`, `sun_azimuth_deg`, `sun_hex` | the committed low key light of §3.5 |
| `ambient_hex` | deep cool fill, Plum Carbon / Electric Violet tinted |

**Hard constraints:** every colour from the locked APEX palette
(`ART_DIRECTION.md §1.1`); no meaning-hue on scenery (`§1.2`); **no volumetrics, no
HDRP, no screen-space reflections** — mid-range Android. Fog range doubles as the
draw-distance control, so it is a performance tool as much as a look tool.

---

## 7. MODULE A — TERRAIN-LED CONSTRUCTION (`PLANNED`) — the content phase

This is where "structures, bridges, tunnels" arrive, and it comes *after* §4.

### 7.1 The idea

Compute the terrain height the road *would* sit on without corridor flattening,
compare to the road's planned height, and let the difference choose the
construction. One subtraction produces spans, tunnels, cuts, embankments and
at-grade road — human engineering inside wild nature — with no manual placement.

```
h_g = natural terrain height at the centreline   (height_at with corridor disabled)
h_t = planned road height                        (validator's elevation profile)
Δ   = h_t − h_g
```

### 7.2 The decision table

| Δ (m) | Construction | Built | Terrain |
|---|---|---|---|
| `Δ > +6` | **SPAN** (bridge/viaduct) | deck + piers to `h_g` (reuse `lap_props._add_tower`) | untouched — the valley stays a valley |
| `+6 ≥ Δ > +1.5` | **EMBANKMENT** | fill skirt + retaining wall at the toe | today's `CORRIDOR_FLAT` behaviour |
| `+1.5 ≥ Δ ≥ −1.5` | **AT GRADE** | *nothing* | untouched |
| `−1.5 > Δ ≥ −8` | **CUT** | rock walls both sides, height `|Δ|` | notch carved, natural above it |
| `Δ < −8` | **TUNNEL** | portal each end, cosmetic bore | untouched — the mountain stays whole |

**AT GRADE is the prize:** free, the most natural-looking result, and currently
impossible because everything is flattened.

### 7.3 Stability rules (without these it produces confetti)

1. **Minimum run length** — TUNNEL ≥ 60 m, SPAN ≥ 40 m, CUT ≥ 30 m, EMBANKMENT ≥ 20 m; shorter runs demote to the milder neighbour.
2. **Hysteresis** — entering a class needs the full threshold; leaving needs Δ to cross back by 1.5 m.
3. **Transition ramps** — 20 m of blended corridor at every class boundary.
4. **Jumps stay flat** — excluded from classification, forced to EMBANKMENT (they are already excluded from elevation redistribution).
5. **Start/finish is always EMBANKMENT** — arch, grid and gate rig assume flat ground.
6. **Rhythm cap (§3.3)** — constructions are *events*. Cap at one per ~350 m; excess demotes by smallest |Δ| first, logged.
7. **Budget cap (§2)** — ≤ 3 tunnels, ≤ 3 spans, ≤ 6 cuts per lap; ≤ 4 k tris each; ≤ 40 k tris and ≤ 8 draw calls total.

### 7.4 The collider question — decide before writing mesh code

Installer rules (from the skill): `Road`/`Terrain` = `TrackSurface` layer +
`MeshCollider` + `TrackSurfaceProfile`; `Rocks` = collider, **no** profile;
`Props`/`Kerbs`/`Flora`/`Water` = no collider. `BarrierGlide.ClosestPoint` cannot
handle huge non-convex meshes — hence the rock rule.

A tunnel bore is a huge non-convex mesh. A `MeshCollider` invites exactly the failure
the rock rule exists to avoid; no collider lets the car drive out through the
mountain.

**Recommendation:** tunnel and cut walls ship as **cosmetic (no collider)**, plus a
new `Barriers` child holding a chain of **convex `BoxCollider`s** along the road edge
through the section (one per ~10 m, no `TrackSurfaceProfile`). Cheap, convex,
`BarrierGlide`-safe, and it adds exactly one new name to the installer recipe.

### 7.5 Implementation notes

- `lap_theme.py`: split `height_at` into `height_natural(x, y, ctx)` (everything
  through `center_peak` / `shore_tilt`) and `height_at(...)` (natural + corridor).
  Existing callers keep working unchanged.
- New `lap_construction.py`: `classify(centerline, ctx)` → runs of
  `{start_s, end_s, kind, depth}`, applying §7.3. **Pure Python, no `bpy`** —
  testable without Blender.
- `height_at` gains a construction lookup: `SPAN`/`TUNNEL`/`AT_GRADE` skip flattening
  entirely; `CUT` flattens only within `ROAD_HALF + 4 m`; `EMBANKMENT` unchanged.
- Portals, bore rings, retaining walls and cut faces are **factories** in the
  `LLM_3D_DIRECTOR.md §3.2` sense — parametric functions, not modelled assets.
- **Verify, don't assume:** view `Temp\lap_preview.png`, `lap_preview_beauty.png` and
  the four §3.8 look renders before declaring success, and confirm the NORMALS GUARD
  logged zero flips on the new geometry.

---

## 8. MODULE B — LAP-TIME ESTIMATE & DIFFICULTY RATING (`PLANNED`)

Difficulty comes from **time**, computed in Python at generation time — before
Blender, before Unity.

### 8.1 Point-mass lap simulator

Over the 6 m samples from `_centerline_samples`:

```
1. curvature      κ_i = Δθ_i / Δs
2. grade          θ_i = asin(Δz_i / Δs)
3. corner limit   v_lim_i = min(V_MAX, sqrt(A_LAT / |κ_i|))
4. forward pass   v_i = min(v_lim_i, sqrt(v_{i-1}² + 2·a_acc(θ)·Δs))
5. backward pass  v_i = min(v_i,     sqrt(v_{i+1}² + 2·a_dec(θ)·Δs))
6. lap time       t = Σ 2Δs / (v_i + v_{i+1})

a_acc(θ) = A_ACC − g·sin θ        a_dec(θ) = A_DEC + g·sin θ
```

| Symbol | Seed value | Source |
|---|---|---|
| `V_MAX` | `44.4 m/s` (≈160 km/h) | `GAME_SPEC.md §2` feel targets |
| `A_ACC` | `12.6 m/s²` | from 0→100 km/h in 2.2 s |
| `A_DEC` | `≈14 m/s²` | **guess.** No brake in v1 — this is *drift scrub*, not braking. Must be measured. |
| `A_LAT` | unknown | **must be measured.** Arcade grip, not physical μ. |

**IMPLEMENTED + CALIBRATED (2026-08-08).** The sim lives at `tools-blender/corner_sim.py`
(pure Python, reads a `_waypoints.txt` sidecar). It was calibrated against
`FeelTelemetryProbe` (rq_feel_summary.txt), and the measured numbers overturned both the
seed values AND the design hypothesis:

| Symbol | Seed | **Measured** | Note |
|---|---|---|---|
| `V_MAX` | 44.4 m/s | **83.9** (302 km/h) | the car is 2x the spec's feel target |
| `A_ACC` | 12.6 | **30.9** | 0→100 in 0.9 s, not 2.2 s |
| `A_LAT` | (guessed 0.42 g) | **1.13 g** | `ArcadeHandlingTuning.MaxLateralG = 0.42` is a *reported-value cap*, NOT the WheelCollider grip. Real cornering grip is 2.7× higher. |

**The verdict — why the driving feels flat, measured not guessed:**
- The **steering limiter is not the constraint**: 0 of 37 corners on Pirate Island are
  capped by it. My working theory (the yaw cap neutralises corners) was wrong.
- **Grip is so high (1.13 g) that the optimal line never leaves grip.** Even the tightest
  35 m corner permits 71 km/h on grip alone. The FeelTelemetryProbe bot proves it:
  **0.0 s of drift across a full 60 s lap.** The fast line is the grip line.
- Therefore drift is never *needed*, so boost never charges from cornering, so there is
  no skill gap — exactly the "doesn't feel like it needs brake or drift" report.

**The lever is GRIP, not top speed and not the limiter.** Lowering `A_LAT` makes corner
entry exceed grip → the car slides → the player catches it with drift → boost charges.
Top speed stays 300. HOW FAR to lower it is a `TuningLoopSweep` decision (TEST_LAB §5):
sweep grip, pick the value that maximises the fast-vs-sloppy bot gap. Not yet done.

Also flagged: the sim's centreline lap (76 s) runs ~27% slower than the bot's racing-line
lap (60 s) because the sim drives the centreline, not the apex line. Directionally correct,
conservative in absolute time — fine for relative corner comparison, not for a lap-time
spec.

**Calibration anchor:** the `FeelTelemetryProbe` baseline lap (≈60.15 s, recorded
2026-07-31). Fit `A_LAT` and `A_DEC` to reproduce it within ±5 %, then hold fixed.
Re-verify that figure first — it predates several handling changes.

> **Flag for `GAME_SPEC.md`:** the spec targets a 60–120 s *race* over 3 laps
> (≈20–40 s/lap), but the measured baseline lap is ~60 s. Either the race length or
> the track length is wrong. Resolving it changes what "a good lap" means for every
> track this engine produces.

### 8.2 Difficulty index — a predictor, not truth

| Symbol | Metric | Normalisation |
|---|---|---|
| `CD` | corners/km (corner = run with radius < 120 m) | 0 → 10 |
| `B` | mean corner tightness `1/R` | 1/120 → 1/25 |
| `G` | mean absolute grade | 0 % → 10 % |
| `CV` | curvature variation `σ(κ)/mean|κ|` — rhythm irregularity | 0 → 1.5 |
| `T` | constructions/km (from §7) | 0 → 4 |

```
D = 100 × ( 0.30·n(CD) + 0.20·n(B) + 0.20·n(G) + 0.15·n(CV) + 0.15·n(T) )
```

Road width is deliberately absent — `HALF` is a constant 22.5 m, so a narrowness
term would be inert. Its weight is reserved for when variable width ships.

| Band | D |
|---|---|
| ROOKIE | 0–25 |
| AMATEUR | 25–45 |
| PRO | 45–70 |
| LEGEND | 70–100 |

**Calibration (the part that makes it honest):** ground truth is **mean pace** =
`lap_length / bot:fast lap time`, measured by `TEST_LAB.md §7 workflow B`. When ≥ 8
tracks have both a predicted `D` and a measured pace, fit the weights and commit the
fit. Until then `D` ships as an *advisory* generator-log label and **never** as a
player-facing difficulty rating. If three tracks disagree by more than one band,
stop and re-fit.

### 8.3 Sector classification

Contiguous runs ≥ 120 m sharing a dominant character: `SPEED` (`CD < 2/km`),
`TECHNICAL` (`CD > 6/km`), `CLIMB` / `DESCENT` (mean grade `> +4 %` / `< −4 %`),
`STRUCTURE` (overlaps a §7 SPAN or TUNNEL). Also feeds the 3-sector split
`TEST_LAB.md §2` requires of every track.

Candidate Unity consumers: `Assets/_Project/Scripts/Track/SkillSectionZone.cs` and
`SkillCircuitSpline.cs` already model per-section behaviour — **read them before
wiring; do not assume their shape.**

---

## 9. LATER — statues, characters, hero assets

Deliberately last. These are `LLM_3D_DIRECTOR.md` territory and follow its Creed:
reference card → silhouette spec → blockout → render check → detail → articulate →
export. Two rules specific to worlds:

- **Placement is composition (§3.4), not scatter.** Hero assets go in reveal view
  cones. Everything else is density, and density belongs to `build_flora`.
- **Silhouette budget (§3.2).** A trackside hero is seen for ~1.5 s at 44 m/s. Big
  simple shape, strong edge, palette materials. `ART_DIRECTION.md §6`: props ≤ 2 k
  tris, far trackside ≤ 500.

Existing WIP: `Blender/hero_pirate_ship.blend` (blockout stage). Anything animated
follows the `SPIN_`/`SWING_`/`SLIDE_` naming contract so `AutoMotion` wires it with
zero manual work (`LLM_3D_DIRECTOR.md §4.2`).

---

## 10. REJECTED, AND WHY (so this is not re-litigated)

From an external "OCTANE BIBLE" proposal. Recording the reasons means the next
session does not spend credits rediscovering them.

| Rejected | Why |
|---|---|
| **Real DEM import** (Copernicus/SRTM → GDAL → RAW) | Real topography is not built for racing rhythm (§3.3), and drags in GDAL + GeoTIFF + OSM for a result `height_at` already gives procedurally. Keep real DEM as *visual reference* only. |
| **GPU hydraulic erosion** (Mei et al. 2007) | Beautiful at walking pace, invisible at 160 km/h through fog (§3.2). Revisit only if a photo mode ships. |
| **HDRP + volumetrics + SSR + baked GI** | Mobile target. §2 is the budget. |
| **PC performance budgets** (3–5 M tris, 8 GB VRAM, 4 k draw calls) | Off by ~30× from the real device. |
| **New climate palettes** ("terra rossa", "granite grey") | Conflicts with the locked APEX palette. `ART_DIRECTION.md §1.1` wins; themes express identity through *value and form*, not new hues (§3.6). |
| **A "TrackSmith" rewrite from scratch** | `lap_validator` + `compose_track_lap` already do this, with hard-won guarantees (winding, closure, self-intersection) a rewrite would relearn expensively. |
| **AI-generated 3D geometry** | Kept as a *rule*, not rejected: AI produces 2-D tileable content only; geometry stays parametric so LODs and budgets stay controllable. |

**Kept:** the Δ-driven construction decision (§7), the point-mass lap simulator and
difficulty index (§8), the single-manifest data contract (§5), and the
climate→atmosphere coupling (§6).

---

## 11. ORDER OF WORK

| # | Item | Why this order |
|---|---|---|
| 1 | **L0** — four-camera beauty render | The instrument. Look work without A/B comparison is guessing. |
| 2 | **Module C** — manifest (§5), emitting today's data | Smallest change; unblocks L1 and everything after. |
| 3 | **L1** — fog + sun from theme (§6) | Biggest visual gain per line of code in the whole document. |
| 4 | **L2–L4** — terrain resolution, shoulder noise, dithered material boundaries | The three "why does it look procedural" tells, removed. |
| 5 | **L5–L8** — horizon ridges, roadside rhythm, hero landmark, event audit | Composition and rhythm — where *interesting* comes from. |
| 6 | **Module A** (§7) — classifier as pure Python first, then geometry: cuts & at-grade → spans → tunnels | Cheapest/biggest-gain geometry first; tunnels carry the collider question (§7.4). |
| 7 | **Module B** (§8) — lap sim, then `D` | Needs the manifest; calibrates against the feel-probe baseline. |
| 8 | **§9** — statues, characters, hero assets | Last, on a world that already reads well. |
| 9 | **Calibration pass** | 8 tracks through `TEST_LAB.md §7 B`; fit `D` weights; commit the table. |

Every step ends with the governing final checklists: `ART_DIRECTION.md §8` for
anything visual, `TEST_LAB.md §8` for anything measured, `LLM_3D_DIRECTOR.md §9` for
anything modelled.

---

## 12. FINAL CHECK (per generated world)

1. Four beauty renders (§3.8) captured and compared against the previous version?
2. **Depth** — do near / mid / horizon read as three distinct value bands (§3.1)?
3. **Rhythm** — 5–6 events per lap, not thirty and not zero (§3.3)?
4. **Composition** — is the hero landmark visible from at least three reveal points (§3.4)?
5. **Grayscale test** — road still obviously the road, ≥ 40 % luminance separation (§3.6)?
6. **Squint test** — 60/30/10, dark carbon with a thin band of burn+lime?
7. **Meaning test** — no meaning-hue anywhere on scenery?
8. Validator guarantees intact — closure, slope, no self-intersection, normals up?
9. Collider recipe honoured — nothing cosmetic got a `MeshCollider`, nothing drivable lost its `TrackSurfaceProfile`?
10. Perf lap green against §2 on the heaviest generated world?
11. Anything learned recorded — recipe to `LLM_3D_DIRECTOR.md §5`, failure mode to `§8`, status marker updated here?

**CLAUDE.md row:**
`| TERRAIN_AND_TRACK_GENERATION.md | The world engine: real state of the track/terrain pipeline, the look method (depth, rhythm, composition, light), the look-pass worklist, terrain-led construction (bridge/tunnel/cut), lap-time & difficulty rating, generator→Unity manifest. **Not a bible — a living worklist.** | any track generation, terrain, world-building, or "make it look better" work |`

---

*Written 2026-08-05. Status markers are law: `SHIPPED` = verified in the running
game, `PARTIAL` = half the path exists, `PLANNED` = does not work yet. Update the
marker in the same session that changes the reality.*
