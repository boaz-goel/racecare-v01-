# ART_DIRECTION.md — Look & Feel Bible

**This file is law.** Every asset, scene, material, animation, particle effect, UI element,
and camera behavior created or modified in this project MUST comply with this document.
When in doubt, re-read the relevant section before generating anything. When a request
conflicts with this document, flag the conflict and propose a compliant alternative.

> **For Claude Code:** Reference this file from CLAUDE.md. Before any visual work
> (Blender MCP, Unity MCP, shaders, UI, VFX), check the relevant section. After the
> work, verify against it: palette hex codes, timing values, naming conventions.

> **CHANGELOG — 2026-07-30 · "APEX" pivot.** The project's art direction changed from
> the warm *Sunset Circuit* look to the dark, electric **APEX** identity below. All art
> created before this date (the sunny indigo/sand/teal/peach assets) is now **legacy** and
> must be migrated to the APEX palette on its next touch. Do not create new assets in the
> old palette. Where a legacy asset still ships in the old colors, treat it as a known
> debt, not a reference. Git history preserves the prior bible if a rollback is needed.

---

## 1. STYLE LOCK

**Style:** Dark electric arcade — precision-engineered. Think F1 broadcast telemetry
fused with a premium arcade racer: surgical thin lines, measured data, deep night carbon
surfaces, and vibrant livery-burn accents that feel like speed made visible. Bold and
confident, never busy. Clean like a cockpit HUD, loud like an arcade.

**Mood words:** FAST · PRECISE · ELECTRIC · PREMIUM · RELENTLESS

**Hard rules:**
- Geometry leans forward. Shapes are angular — chamfers, parallelograms, chevrons — and
  everything reads like it is already accelerating. No soft rounded blobs.
- Silhouette first: every object must be identifiable as a bright shape on deep carbon.
- No photo textures. Deep flat surfaces, thin precise lines, subtle carbon-grid masks only.
- Saturation runs high, but ONLY on the accent burn and ONLY inside the palette below.
  The world is dark and restrained so the accents scream.
- Exaggeration over realism, always: if a real car leans 2°, ours leans 6°.
- Numbers are monospace and telemetry-styled. Data looks measured, not decorative.

### 1.1 The Palette — "APEX" (60-30-10)

| Role | % | Name | Hex | Usage |
|---|---|---|---|---|
| Dominant | 60% | Plum Carbon | `#14101F` | Backgrounds, night surfaces, deepest structures |
| Dominant | (60) | Panel Indigo | `#231A38` | Panels, mid surfaces, HUD frames, track body |
| Secondary | 30% | Electric Violet | `#8A5CFF` | Structure lines, rims, UI focus & interactive elements |
| Secondary | (30) | Xenon White | `#F5F0FF` | Text, brightest highlight — never pure #FFF |
| Accent | 10% | Ignition Magenta | `#FF1F6B` | Player car, boost, CTA — one half of the speed burn |
| Accent | (10) | Afterburn Amber | `#FF8A00` | Speed effects, boost core — other half of the burn |
| Accent | (10) | Redline Lime | `#C6FF3D` | LIVE / positive data / finish / boost-ready — means GO |

Supporting neutrals: near-black `#0B0812` (deepest void, outline shadow — never pure #000),
Slate Haze `#6E6288` (labels, disabled states, non-interactive text).

**The speed burn** is the Magenta→Amber gradient (`#FF1F6B`→`#FF8A00`). It is the brand.
Use it as a horizontal gradient on the hero action and on speed itself.

**The accent budget is sacred.** The burn + lime together may never exceed ~10% of any
frame. If a screenshot looks "busy," the accent budget was blown. The carbon dark is what
makes the neon read — protect the dark.

**Worlds get their own hues (Boaz, 2026-08-06).** APEX governs the car, the UI, the HUD
and every meaning object. It does NOT govern a world's environment palette: each world
declares its own hue set — tropical, volcanic, glacial — in `tools-blender/lap_theme.py`
(`WORLD`). This was already true in practice and undeclared, which is worse than either
answer: the generator ran seven private colours and every theme was a `_mix()` of the
same seven, so no world had an identity and the docs said nothing about it.

What stays locked, in every world, without exception:

1. **The meaning hues are reserved** (§1.2): `#FF1F6B` `#FF8A00` `#C6FF3D` `#8A5CFF`
   `#35E0FF`. A world painted in boost-amber makes the boost unreadable against its own
   background — the player loses the read that matters most in exchange for scenery.
   This is the §3.1 lava decision in ART_UPGRADE_PLAN, settled as the general rule.
2. **APEX VALUE discipline still applies**: protect the dark, keep a real value range,
   and never let sky and ground land on the same brightness — a pale sky over pale sand
   erases the horizon (TERRAIN_AND_TRACK_GENERATION §3.1).
3. **One world, one hue family.** A world gets 5–6 hues, not a rainbow. Identity comes
   from *which* narrow family, not from how many colours are in it (§3.6).

### 1.2 Hue = Meaning (never violate)

| Color | Means | Examples |
|---|---|---|
| Speed Burn (Magenta→Amber) | Speed / player / GO | Player livery, boost flames, confirm/CTA button, speed value |
| Electric Violet `#8A5CFF` | Interactive / focus | Selected menu item, checkpoint gates, pickups, panel structure |
| Redline Lime `#C6FF3D` | Live / positive / success | Fastest lap, boost-ready, positive delta, race complete, finish |
| Red `#FF3B3B` | Danger / damage / wrong-way | Hazards, damage flash, error states |
| Everything else | Environment, non-interactive | Must NOT use the hues above |

Lime reads as *go fast* — reserve it for live/positive telemetry, never as decoration.
If a rock glows magenta, a player will drive at it. Environment art stays out of the
meaning hues.

### 1.3 Lighting & Camera Language

- Key light: cool, crisp directional (Kelvin ~6500, faint violet tint), ~35° elevation —
  the "stadium at night" key. Hero rim light on the player car uses the speed burn.
- Ambient/fill: deep and cool, tinted Plum Carbon / Electric Violet. Emissives do the
  warming, not the sun. Cool world / hot accents — always this pairing.
- Shadows: deep, colored `#1F1830`, never pure black.
- Post: bloom tuned so ONLY neon emissives bloom (threshold high); gentle vignette (0.3),
  saturation +10, optional faint carbon-grid/scanline vibe on UI only, NO film grain,
  NO chromatic aberration at rest (speed-only, see §3.4).
- Gameplay camera: low and wide. Height ~1.4m above track, base FOV 60°.

### 1.4 NO HARD THRESHOLDS ON FACETED GEOMETRY — the no-squares law

**Boaz, 2026-08-09, as a standing rule: "from now on we NEVER leave those squares, no
matter what — by default whatever Unity builds gets the colour and the shading smeared."**

Every "it still looks square" report in this project traced to one shape of mistake: a
**hard per-face decision applied to geometry made of discrete faces.** It appeared four
separate times, in four separate systems, each looking like its own bug:

| Where | The threshold | What it looked like |
|---|---|---|
| Terrain waterline | `height < water_level` | stepped shoreline |
| Terrain hillside | `height > snowline` | zigzag between sand and green |
| Rock caps | `normal.z > 0.55` | green camouflage patches on boulders |
| Terrain lighting | flat shading (per-face normals) | every 11 m quad a visible facet |

A face gets exactly one material, so a boundary can only follow triangle edges. **More
resolution never fixes this — it only makes smaller squares.** The defect is the binary
decision, not the polygon count.

**THE LAW, three parts:**

1. **Never branch to a colour on a hard threshold.** Band it: mix N intermediate materials
   across the transition, with the band width close to the geometry's own noise amplitude
   so neighbouring faces land in different bands and the edge reads as a dither.
2. **Ground is smooth-shaded, objects stay faceted.** Averaged normals on terrain, flat
   normals on rocks/props/landmarks. The contrast is the low-poly identity; smoothing
   everything turns the world to putty.
3. **The installer enforces the outcome, not the intention.** `GeneratedTrackInstaller`
   relaxes the per-face colour mosaic into a smooth vertex-colour field on *every*
   generated mesh, by default, whether or not the generator remembered. Conventions get
   forgotten by the next new mesh; a default does not.

**The one exemption: hard edges that carry INFORMATION.** Road markings, kerb stripes and
edge lines stay crisp. A blurred lane marking is worse than a faceted hill, and the kerb
stripe rate is a deliberate speed cue (§3.4).

---

## 2. COLOR & READABILITY RULES

1. **60-30-10 per frame, not per project.** Any screenshot should decompose to roughly
   60% dominant carbon/indigo, 30% violet/white structure, 10% accent burn+lime.
   Verify by squinting at a screenshot.
2. **Value beats hue.** Gameplay-critical elements must survive a grayscale test:
   player car and track edges need ≥40% luminance difference from their background. On a
   dark world this usually means bright rims and edge-light, not fill color.
3. **Track readability:** racing line surface is the lightest value on the ground plane;
   track edges marked with high-contrast curbing (Xenon White / Electric Violet stripes,
   with the speed burn on the start/finish).
4. **Distance fog** tints toward Plum Carbon `#14101F` with a faint violet lift, giving
   depth without murk. Neon trackside elements punch through the fog.
5. **Materials:** one master toon/ramp shader for the world. Parameters, not new shaders.
   Emissive channels drive all neon. Metallic only on car bodies and trim; roughness high
   everywhere else.
6. Any new asset gets colors ONLY from §1.1. If a color feels missing, propose adding
   it to this file first — don't freelance.

---

## 3. ANIMATION & GAME FEEL

### 3.1 The 12 Principles, as rules for this game

- **Squash & stretch:** Car suspension squashes on landing: scale Y 0.88, X/Z 1.06,
  recover in 0.25s. Jump takeoff stretches Y 1.05 for 0.1s.
- **Anticipation vs responsiveness:** Player input responds within 1–2 frames, ALWAYS.
  Anticipation goes on the *reaction*, not the input (car reacts instantly; the body
  roll and weight shift follow). NPC/AI actions telegraph 0.3–0.5s ahead.
- **Follow-through & overlap:** Nothing stops dead. Antennas, spoilers, suspension,
  camera — all settle after the chassis with 0.2–0.4s of damped overshoot.
- **Slow in / slow out:** No linear easing anywhere, ever. Default ease: cubic
  in-out. UI: ease-out on entry, ease-in on exit.
- **Arcs:** Camera moves and drift trails follow curves, never straight lerps.
- **Secondary action:** Idle car: subtle exhaust shimmer + 1% body bob at ~1.2Hz.
- **Timing = weight:** The car is light and eager: fast attack (0.1s), playful settle
  (0.3s, one overshoot). Heavy objects (barriers, gates) move slow: 0.6s+, no bounce.
- **Exaggeration:** Body roll in corners: 6–8° (real cars: ~2°). Acceleration squat:
  pitch back 3°. Braking dive: pitch forward 4°.

### 3.2 The Juice Checklist (every player action gets ≥3)

Feedback layers, cheapest first: color flash → scale pop → particles → sound →
camera response → time response. Standard recipes:

| Event | Response |
|---|---|
| Boost start | FOV +15° over 0.3s, magenta→amber speed lines, controller rumble, exhaust flare |
| Collision (hard) | Hit-stop 0.06s, camera shake (see below), spark burst, damage decal |
| Checkpoint | Gate flashes Electric Violet, chime, HUD timer pulses scale 1.15→1.0 in 0.2s |
| Landing a jump | Suspension squash (§3.1), dust ring burst, thump |
| Overtake | Brief wind whoosh + rival engine doppler |
| Race finish | Slow-mo 0.5× for 1.2s, confetti in burn + lime, UI slams in |

**Camera shake:** trauma-based. Collision adds trauma 0.4 (hard) / 0.2 (scrape);
shake amplitude = trauma², max 0.3° rotational, decay 1.5/s. Never positional-only
shake; rotational reads better and doesn't clip geometry.

### 3.3 Standard timing values

- UI transitions: 150–250ms. Never longer than 300ms. Snappy > smooth.
- Hit-stop: 40–80ms depending on impact severity.
- Button/hover feedback: <100ms — the fill sweep snaps in ≤160ms (see §5).
- Nothing in gameplay animates slower than 0.6s except cinematics and race-end.

### 3.4 Sense of Speed (racing-specific — this is the identity of the game)

Stack ALL of these, scaled by velocity (v/vMax = t):
1. **FOV:** 60° base → 78° at top speed; add +15° momentarily on boost. Ease, don't snap.
2. **Camera:** drops from 1.4m to 1.1m height and pulls 0.3m closer as t→1.
3. **Speed shake:** micro rotational shake, amplitude 0.05° × t², frequency ~25Hz.
4. **Motion blur:** radial/peripheral only — center of screen stays sharp. Strength 0→0.6 × t.
5. **Speed lines:** anamorphic streak particles at screen edges, speed-burn magenta→amber
   at 20% opacity, only above t = 0.7.
6. **Trackside density:** place posts/flags/fences/neon markers every 10–20m — objects
   whipping past the camera ARE the speed sensation. An empty roadside kills speed feel.
7. **Chromatic aberration:** 0 at rest → subtle (0.3) only during boost.
8. **Audio:** engine pitch + wind noise scale with t (reinforces all of the above).

---

## 4. VFX ELEMENT GRAMMAR

All effects: particles + flipbook/procedural textures + the master shaders. Timing
rule for everything: **fast attack, slow dissipate.** Effects are born in ~10–20% of
their lifetime and spend the rest dying gracefully. Soft-additive for energy (fire,
boost, sparks); alpha-blended for matter (dust, smoke). Every emitter pooled; never
instantiate at runtime.

| Element | Shape & Motion | Color ramp (birth→death) | Timing / Budget |
|---|---|---|---|
| **Fire / boost** | Rises + flickers; teardrop core, ragged edge; upward curl noise | `#F5F0FF` → `#FF8A00` → `#FF1F6B` → `#14101F` smoke | Life 0.4–0.8s · 30–60 particles · additive |
| **Dust** | Billows out low + hangs; soft round sprites, slow rotation | `#3A2E52` at 40% → 0% alpha (cool night dust) | Life 1.5–3s · 20–40 · alpha blend. Constant small emit from wheels; burst 40 on landing |
| **Wind** | Invisible — shown ONLY by what it moves: flags, banners, dust wisps, streak ribbons | Streaks: `#F5F0FF` at 15% alpha | Ribbon streaks 0.3s life; ambient sway on all foliage/flags at 0.5Hz, +gusts |
| **Energy / boost-ready** | Sharp, crackling; spawns fast then holds; shards + glow | `#C6FF3D` → `#8A5CFF`, high fresnel | Form in 0.15s, hold, fade 1s · 15–25 shards |
| **Smoke (tire)** | Puffy spheres shrinking as they rise-drift | `#F5F0FF` 30% → 0% (bright smoke, not gray) | Life 0.8–1.5s · emit on drift only |
| **Sparks** | Straight bright streaks with gravity + bounce | `#F5F0FF` → `#FF8A00` | Life 0.3–0.6s · burst 15–30 · additive, stretched billboard |

- Elemental effects use the SAME palette as everything else — that's what makes the
  game look coherent. No stock-asset rainbow explosions.
- Particle budget per frame on screen: ≤ 500 total. Prefer fewer, bigger, better-shaped
  particles over many small ones.
- Every effect readable in 1 frame: strong silhouette at birth.

---

## 5. UI / HUD RULES

**Hierarchy (glance order):** 1. Speed  2. Position/lap  3. Timer  4. Everything else.
Speed is the biggest element, bottom-right, near where the eye already lives.
If it can be diegetic or world-anchored (wrong-way arrows on the track, position
above rival cars), prefer that over screen-space HUD.

- **Type:** one geometric sans for labels/titles; a **monospace** face for all numbers
  (telemetry feel), italicized for speed values only. Exactly 3 sizes: 48pt (speed),
  24pt (position/lap/timer), 16pt (labels). Never more.
- **Colors:** text `#F5F0FF` on translucent `#211E2B`/`#1F1830` (≈90% opacity) panels.
  Focus/selection = Electric Violet. Confirm/CTA & speed = the Magenta→Amber burn.
  Live/positive = Redline Lime. Same meanings as in-world (§1.2).
- **Shape language:** panels and buttons are parallelograms skewed 8° forward (speed!),
  corners chamfered/rounded ≤4px, with a thin leading-edge accent tick. Every UI element
  shares this skew. Data bars are **segmented** (telemetry ticks), not smooth fills.
- **Motion:** menus slide + ease-out in 200ms, staggered 40ms per item, from the
  direction of travel — they *snap*, they don't fade. Primary buttons carry a fill that
  sits at scaleX(0) and snaps to full on hover in ≤160ms; on click a lime wipe rips
  across before the transition fires. HUD elements pulse (scale 1.15→1.0, 200ms) when
  their value changes meaningfully. Nothing blinks continuously.
- **Safe margins:** HUD stays 4% inside screen edges. Center 60% of screen is
  sacred during gameplay — nothing persistent lives there.
- Every screen must pass: "readable at 2m distance in 1 second."

> Reference kit: `_AI_Intake/APEX_UI/` holds the canonical APEX UI sprite sheet and the
> interactive motion prototype that defines the exact fill/menu timings above.

---

## 6. BLENDER ↔ UNITY PIPELINE CONVENTIONS

**Scale & orientation:** 1 unit = 1 meter in both apps. Blender export: FBX with
−Z forward, +Y up, Apply Scalings = FBX Units Scale, apply all transforms before
export (Ctrl+A → All Transforms). Car length reference: 4m. Track width: 12m.

**Naming (everywhere — Blender objects, files, Unity assets):**
`SM_` static mesh · `SK_` skinned · `MAT_` material · `TEX_` texture · `VFX_`
particle prefab · `UI_` sprites · `ANIM_` clips. PascalCase after prefix:
`SM_TrackBarrier_A`. Variants get `_A/_B/_C`.

**Mesh rules:** modeled to real-world meters; origin at logical pivot (cars: center
bottom; props: base); triangulated on export; hard edges beveled (2–3 segments);
custom normals cleared unless intentional. Poly budgets: hero car ≤ 25k tris,
props ≤ 2k, trackside far objects ≤ 500.

**PIVOTS ARE LOAD-BEARING, not a tidiness rule.** The purchased mesa pack ships
its rocks with the body offset from the origin — 25 to 73 m at the scales we use
them. Every placement rule in `MesaScatter` assumed a centred pivot, so rocks
landed up to 70 m from where the code put them and sat on the racing line through
four separate "fixes" that each changed the wrong thing (2026-08-11). Any imported
asset gets its pivot checked, or its placement is a guess.

**LOD — REQUIRED on anything that appears more than a handful of times.**
We currently have **no `LODGroup` anywhere in the project**, which is a real gap:
a mesa is ~2k tris and there are 60 of them, all drawn at full detail whether they
fill the screen or are a smudge on the horizon. Policy, sized for a phone rather
than for a desktop:

| Distance | Detail |
|---|---|
| 0–30 m | LOD0, full mesh |
| 30–90 m | LOD1, ~50% tris |
| 90 m+ | LOD2, ~20% tris, shadows off |

Do NOT copy desktop LOD advice into this table. An external pipeline doc proposed
LOD0 to 20 m and impostors past 100 m against a 3M-triangle frame budget; ours is
**300k**, so our distances are longer and our LOD1 must be much cheaper. Same
technique, different arithmetic.

**Materials:** textures power-of-two, ≤ 1024² for props, 2048² for hero car.
Blender materials are placeholders only — real materials are Unity-side using the
master toon shader with emissive neon channels. Bake nothing in Blender except AO if needed.

**Folders (Unity):** `Assets/_Project/Art/{Models,Materials,Textures},VFX,UI,Audio,Scenes,Scripts`.
Blender sources live in `/Blender` OUTSIDE Assets; only exported FBX goes in.

**Workflow:** Blender MCP for blockout + props + track pieces (save before every
code-execution run). Poly Haven/Sketchfab imports must be re-materialed to the
palette before use. Unity MCP for scene assembly, lighting, VFX, UI, scripts.
After any visual change: screenshot → compare against §1 → fix before moving on.

---

## 7. EXTERNAL ART INTAKE — AI IMAGE MODELS, LIBRARIES & VFX SOURCES

Outside art is welcome as RAW MATERIAL, never as finished product. Everything
that enters the project passes through the style lock. **The law: nothing ships
raw — every import gets restyled until a player couldn't tell it wasn't born here.**

### 7.1 AI image generation (concept, texture & 2D pipeline)

Use image models for: concept/reference sheets (feeding LLM_3D_DIRECTOR §2
reference cards), livery textures & decals (onto the shared UV layout,
CAR_DESIGN §3), UI icons & badges, billboard/sponsor art, skybox gradients,
loading-screen art, and store/marketing frames (MARKETING_OPS §2.2).

**The style-lock prompt block (prepend to EVERY generation):**
```
dark electric arcade racing game art, angular chunky shapes, clean silhouettes,
deep carbon surfaces with vibrant neon accents, thin telemetry linework, no
photorealism, no noise detail. Palette ONLY:
#14101F #231A38 #8A5CFF #F5F0FF #FF1F6B #FF8A00 #C6FF3D #0B0812.
Cool key light, hot neon emissives. Mood: FAST PRECISE ELECTRIC PREMIUM RELENTLESS.
```
Rules: generate 4+ candidates, pick by squint test · img2img / control-guided
generation from our own blockout renders or UV templates beats text-only (keeps
shapes ours) · seed/reference-image reuse for series consistency · generated
textures get posterized/cleaned to flat-color style, palette-snapped (nearest-hex
remap), and resized to power-of-two before import · AI concept art NEVER goes in the
game untraced — it guides geometry and hand-finished textures. Log model + license
per kept asset in CREDITS.md.

**Generation hygiene — four ways a good-looking generation becomes a broken asset.**
Each one fails *quietly*: the texture imports, the material builds, and the mistake
gets misdiagnosed downstream as a shader or lighting bug.

- **Never use a generated image directly as a normal map.** Diffusion models produce
  normal-map *colours*, not surface *vectors* — the lighting comes out wrong in a way
  that looks like a broken shader. Generate a height/greyscale pass and convert it
  (Blender, or `trimap_gen.py` — LOCAL_AI_STACK §2).
- **Base colour must be lighting-free.** A generation carrying its own highlights and
  shadows gets lit a second time by our key light, and the result never sits in the
  palette. De-light before import, or regenerate flatter — the second is cheaper.
- **Verify tiling before import, not after.** Anything that repeats (road, terrain,
  pattern sheet) gets a 3×3 preview first. A seam discovered in Unity costs a material
  rebuild; discovered in the staging folder it costs one more generation.
- **Generations land in a staging folder, never straight into `Assets/`.** Only the
  chosen, restyled, palette-snapped file crosses in. The art library is already carrying
  generated-but-unwired weight (ART_UPGRADE_PLAN §2.1) — every raw import deepens it.

### 7.2 Asset libraries (models, props, audio)

Approved intake: Poly Haven, Sketchfab (license-checked per item), Kenney,
itch.io packs, Unity Asset Store. Intake pipeline (mandatory, from CAR_DESIGN
§6): tri-budget check → retopo/decimate if over → re-material to master shaders
and palette → bevel/soften pass if too sharp → rename to our conventions (§6)
→ CREDITS.md entry (source, license, changes). An imported asset that still
looks imported is a §8 checklist failure.

### 7.3 VFX sources (explosions, smoke, fire — blended to style)

Flipbook/simulation sources: Unity's free VFX image sequences, EmberGen
(real-time fire/explosion sims → flipbooks; free VDB packs), cgheven fire
flipbooks, Kenney/itch particle packs.

**The blend law — how realistic VFX becomes OUR VFX:**
1. **Gradient-map recolor:** flipbook luminance remapped through the element's
   §4 color ramp (fire → `#F5F0FF→#FF8A00→#FF1F6B→#14101F`). This one step does
   80% of the style transfer.
2. **Posterize** to 4–6 bands (kills photoreal smoothness, matches flat-color world).
3. **Alpha-erode** for chunkier, more graphic edges (ragged, not wispy).
4. Play at §4 timing (fast attack, slow dissipate) and budget — a beautiful
   flipbook at the wrong timing is still wrong.
5. Silhouette check at 1 frame — readable instantly, like everything else here.

Explosions (crashes, finales) join §4's table: shape = flash sphere + chunky
debris arcs + slow smoke bloom; ramp = white→amber→magenta→carbon smoke; life
0.1s flash / 0.6s debris / 2s smoke; ≤80 particles; announcer-worthy, gore-free.

---

## 8. THE FINAL CHECK (run before calling anything "done")

1. Squint test — does the frame read as 60/30/10, dark carbon with a thin band of burn+lime?
2. Grayscale test — is the player car / track / hazard hierarchy still obvious?
3. Silhouette test — is every new asset identifiable by outline alone?
4. Juice count — does every player action trigger ≥3 feedback layers?
5. Speed test — at top speed, do FOV/shake/blur/lines all engage together?
6. Meaning test — is any meaning-hue (§1.2) used on a non-meaning object?
7. Naming/scale test — do new assets follow §6 exactly?
8. Intake test — external/AI assets fully restyled (palette-snapped, posterized,
   re-materialed), license logged in CREDITS.md, and indistinguishable from
   born-here art?
9. Legacy test — is this asset still in the old Sunset Circuit palette? If so, it is
   debt: migrate it to APEX before shipping the screen it appears in.

---

*APEX identity established 2026-07-30. Prior "Sunset Circuit" direction retained in git
history. Motion and shape rules (§5) are unchanged from the forward-skew / snappy-menu
spec — only palette, mood, and lighting shifted to the dark electric direction.*
