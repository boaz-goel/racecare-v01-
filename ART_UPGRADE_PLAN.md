# ART_UPGRADE_PLAN.md — From Prototype-Grade to Shippable

**Status:** living backlog · opened 2026-08-03 · owner: Boaz
**Governed by:** `ART_DIRECTION.md` (how it must look) · `CAR_DESIGN_PIPELINE.md` (cars/skins)
· `LLM_3D_DIRECTOR.md` (Blender) · `LOCAL_AI_STACK.md` (generation) · `TEST_LAB.md` (perf cost)

---

## 0. HOW THIS DOCUMENT WORKS

This file exists to answer one question: *"how do I make sure all these ideas actually
get into the game?"*

The failure mode is not lack of ideas — it is ideas living in chat. This project has
already paid that price: **a full AI-generated texture library is sitting on disk right
now, unreferenced by a single line of code** — 7 pattern sheets, the entire NeonMetropolis
barrier/billboard/decal set, and 9 player cards. All generated, none wired in.

So the rule is:

> **An idea is not real until it is a row in a table in this file, with a status.**
> Chat is where ideas are found. This file is where they are kept.

Statuses: `TODO` · `DOING` · `DONE` · `DROPPED (reason)`
Every item names the doc that governs *how* it must be done, so no item is ever
implemented on taste alone.

### The systemic cause: silent fallbacks

The same failure has now been confirmed in **four** independent systems:

| System | Real thing exists | What actually ran | Why nobody noticed |
|---|---|---|---|
| Font | `rq_font.ttf` | Unity default Arial | loader commented out, `RacingHudTheme.cs:126` |
| Textures | patterns, barriers, billboards, decals, player cards | nothing | generated, never referenced |
| Audio | 30 wavs incl. **announcer VO**; recorded engine loops | code-synthesized tones; engine `enabled=false` | `??` fallback + wrong folder + wrong names |
| **Intro cinematic** | full aerial-flyover + 3 camera cuts, baked into every scene | nothing | `Awake()` called `Finish()` → destroyed itself before it ran; `Active` never set true |
| **Driving itself** (2026-08-04) | full race flow | car ignored all input, 60fps, no error | `RaceCountdownHud` waited on `TrackPreviewCard.WaitingForStart`, a static defaulting to **true**. The card self-creates on `sceneLoaded`, which never fires for the scene you press Play in — so pressing Play directly in a race scene waited forever for a START tap on a card that did not exist, and `RaceStartGate` stayed locked |

Four one-liners, four finished features silenced. The lesson for reviews: when something
"isn't there," check whether it was *built and then disabled* before assuming it was never
built. Grep for `enabled = false`, `return;` at the top of `Update`, commented-out loads,
and `Destroy` in `Awake`.

Every one degrades *gracefully*, so the game keeps running and the gap never surfaces.
See [`docs/AUDIO_INVENTORY_2026-08-03.md`](docs/AUDIO_INVENTORY_2026-08-03.md) §3 for the
proposed rule: **a fallback must be loud** — warn on substitution, and fail the build when
an expected asset is missing.

---

## 1. THE HONEST BASELINE (2026-08-03 audit)

What the game is actually made of today:

| System | Reality |
|---|---|
| Player car | A `PrimitiveType.Cube` scaled (2,1,4), decorated with more cubes. Real meshes are opt-in editor skins. |
| Car meshes | Kenney CC0 library assets, shared with thousands of games, on one flat 512² colour ramp. No PBR maps. |
| Road | Procedural ribbon mesh. No lane markings, no kerbs, no shoulders. One tiled grunge texture on Tropicana only. |
| Buildings, grandstands, ad boards, helicopter, power lines | Scaled cubes. |
| Palm trees | Cylinder + 3 spheres. Sea = a flat blue `Plane`. |
| Lighting | 1 directional light. 1 shadow cascade, 50 m distance, 1024 map, **soft shadows off on mobile**. No baked GI, no probes, no AO. |
| Post-processing | Assembled in code at runtime. **No bloom and no SSAO renderer feature is enabled** — the "neon" theme has nothing to bloom into. |
| UI | ~95 % procedural IMGUI. Zero UI image assets exist. |
| **Font** | **Unity's default Arial.** The one real font (Titan One) was switched off and never replaced. |
| Scenes | `Race_TropicanaDownhill.unity` = 38 MB, 8 617 GameObjects, **1 737 embedded materials**. |

Nothing here is a disaster on its own. Together they read as "prototype," and the
cheapest items on that list are also the loudest.

---

## 2. RANKED BACKLOG

Ranked by **perceived-quality gain ÷ effort**. Do them in this order unless a build
depends otherwise.

### TIER A — loud, cheap, low-risk (do first)

| # | Item | Why it matters | Governed by | Status |
|---|---|---|---|---|
| A1 | **Type: role split, half done.** `RacingHudTheme` now has `DisplayFont` (Titan One — speed, lap chip, FINAL LAP, countdown, FINISHED!, big times) and `UiFont` (still neutral). Titan One was rejected wholesale as "too playful", which silenced *all* type; it is correct for headline numbers and wrong for body copy, so it is now used only where it is correct. **Remaining: source a bold/condensed body face and point `UiFont` at it — one line, no other file changes.** | Default Arial everywhere was the loudest "unfinished" signal in the game. | ART_DIRECTION §5 | **DOING** |
| A2 | **Bloom is on.** Added to the runtime volume in `SpeedMotionEffects.EnsureVolumeAndMotionBlur` — threshold 1.1 (only HDR-bright pixels), intensity 0.9, high-quality filtering off on mobile. **SSAO deliberately NOT enabled** — see note below. | Ten emissive liveries, the nitro glow and the whole neon palette previously had nothing to glow into. | ART_DIRECTION §2 · TEST_LAB §6 | **DONE (bloom)** |
| A3 | **Wire the art we already own.** Barrier textures, billboards, `decal_racing_line`, `decal_arrow`, the 7 pattern sheets, the 9 player cards — all generated, all unreferenced. **First slice done 2026-08-04** (elemental VFX now draws `trail_fire` / `trail_plasma` / `boost_blue`) — and it corrected this row's premise, see §2.1. | ~~Zero generation cost. The assets exist; only the integration is missing.~~ Integration is necessary but NOT sufficient — some assets are the wrong *kind* for their consumer. | LOCAL_AI_STACK §intake | DOING |
| A4 | **Road surface pass** — centre line, edge lines, kerbs at corners, shoulder tint. Extend `FlatLoopTrackMesh.cs` UVs (already `distance × 0.04`) with a proper tiling road material. | The road is the surface the player stares at for the entire race, and it is currently untextured grey. | ART_DIRECTION §2 | TODO |
| A5 | **Fix the broken pipes.** `Assets/_Project/Materials/Tracks/*.mat` are on Built-in RP Standard (render magenta under URP); one script still uses `Particles/Standard Unlit`; `spark_04`/`star_07` exist twice at 256 and 512 in two `Resources/FX` roots. | These are bugs wearing an art costume. | — | TODO |

> **Why SSAO was held back (2026-08-03).** It is on the list and it would help — but the
> game is currently measuring `avgFPS 52–57` with `worstFrame 306 ms` in-editor and was
> reported at ~29 FPS on device. SSAO is a full-screen depth-normal pass; adding it to a
> build that is already missing its frame budget buys a prettier stutter. **Do the
> performance work first (see the 44 MB GC finding), then enable SSAO and measure.**
> Bloom went in because its cost is a fraction of SSAO's and it is what the palette was
> designed around.

### 2.1 A3 CORRECTION — "unwired" was the wrong diagnosis (2026-08-04)

A3 assumed the only thing standing between the generated library and the game was a
missing `Resources.Load` line. Wiring five sprites into the elemental VFX system proved
that assumption **wrong**, and the correction is worth more than the sprites were:

> **The generated library is made of whole-effect illustrations. Most of the systems that
> would consume it need tileable or atomic art.** `trail_fire.png` is one entire flame.
> `trail_plasma.png` is one entire lightning bolt. A particle system emitting 55 puffs a
> second needs a small soft radial blob it can stack — feed it a whole flame and you get
> 55 tiny flames per second, which reads as confetti.

Three distinct failure modes found in five assets — none of which a wiring pass would fix:

| Asset | Wired result | Verdict |
|---|---|---|
| `trail_fire`, `trail_plasma` | confetti of tiny flames | ✅ **kept** — right art, wrong *usage*. Fixed by few + large + velocity-stretched. |
| `boost_blue` | blue shards, never droplets | ❌ **dropped** — a jet-flame silhouette. No size or density makes that shape read as water. |
| `trail_smoke` | Earth and Wind rendered **invisible** | ❌ **dropped** — a single faint wisp; disappears against a dark track. |
| `trail_sparkle` | — (rejected on sight) | ❌ **dropped** — it is **gold**. Nature must be Redline Lime. Palette law beats asset reuse. |

**Score: 5 assets tried, 2 usable.** That ratio is the actual finding. If it holds across the
library, ~60% of the 125 staged images are `DROPPED`, not `TODO` — and the honest version of
A3 is much smaller than it looks, with the remainder needing regeneration against a stated
consumer rather than wiring.

**Revised rule for the rest of A3:** before wiring a batch, check the asset against its
consumer's *shape* requirement (tileable? atomic? alpha-cut? palette-legal?). Budget
integration as design work, not plumbing. Expect a real fraction of the 125 staged images
to be `DROPPED` rather than wired — and record each one, because "we generated it" is not
the same as "we can use it."

Second-order note: this also means §4's rule ("nothing new is generated until the previous
set is wired or dropped") needs a companion — **generation prompts must state the consumer**
(*"a single soft radial particle, centred, alpha to zero at the edge"*), or the next batch
repeats the mismatch.

### TIER B — the real quality jump

| # | Item | Why it matters | Governed by | Status |
|---|---|---|---|---|
| B1 | **Lighting rig per track**: bake GI for static scenery, add light probes for the cars, one reflection probe per track. Raise mobile shadows (cascades/soft). | Currently *nothing* is baked despite `m_EnableBakedLightmaps: 1` — there is no `LightingData.asset` anywhere. Car paint reads matte because there is nothing to reflect. This is the difference between "lit" and "shaded." | ART_DIRECTION §2 · TEST_LAB §6 | TODO |
| B2 | **Replace the cube architecture.** Grandstands, buildings, ad gantries, power poles → real low-poly meshes via the Blender pipeline. Many `RQ_*.fbx` props already exist; the cubes are in the *builder scripts*, not the prop library. | Cubes at the trackside are what the peripheral vision reads at speed. | LLM_3D_DIRECTOR · ART_DIRECTION §6 | TODO |
| B3 | **A real player car body.** Retire the decorated-cube; make the Blender-authored body the default, with the shared UV layout the `AnimatedSkin` shader and the 10 liveries already assume. | The liveries are built for a UV layout the Kenney meshes do not have — the skin system is currently half-connected to its own art. | CAR_DESIGN_PIPELINE §2–3 | TODO |
| B4 | **PBR pass**: metallic/smoothness/AO for car bodies and road. Currently zero PBR maps exist project-wide. | Needed before B1's reflections have anything to act on. Pair with B1. | CAR_DESIGN_PIPELINE §3 | TODO |
| B5 | **Livery resolution + the two blank emission maps.** Liveries are 512² on a close chase camera; `carbon_emission.png` and `hexgrid_emission.png` are ~0 KB, so those two skins have no glow at all. | Two of the ten skins are silently broken. | CAR_DESIGN_PIPELINE §4 | TODO |

### TIER C — atmosphere & polish

| # | Item | Why it matters | Governed by | Status |
|---|---|---|---|---|
| C1 | **Screen-transition VFX** — see §3 below. | Requested 2026-08-03. Transitions are where a game feels authored rather than assembled. | ART_DIRECTION §3 | TODO |
| C2 | **HUD layout system + visual pass.** `HudLayout.cs` written 2026-08-03, not yet wired. Then panel/frame art on top. | 17 HUD scripts each invent their own screen positions today. Layout first, art second — art cannot rescue a bad layout. | ART_DIRECTION §5 | DOING |
| C3 | **Material library + batching.** 1 737 embedded materials in one scene means zero batching and no way to restyle a track globally. | Both a perf item and an art-direction item: you cannot art-direct what you cannot edit in one place. | TEST_LAB §6 | TODO |
| C4 | **Time-of-day / night track**, headlights, emissive street lighting. | The theme is literally called Neon Metropolis and the game has no night. | ART_DIRECTION §2 | TODO |
| C5 | **LODs + impostors** for scenery. None exist. | Buys back the frame budget that B1/B2 spend. | TEST_LAB §6 | TODO |
| C6 | **Surface feedback — the missing three quarters of the surface system.** `TrackSurfaceProfile.cs` already knows 4 kinds (Asphalt/Runoff/Rumble/Barrier) and already returns grip, speed penalty, `SuspensionSoftness` and a PhysicsMaterial. What it does NOT return: a **particle burst**, a **rolling audio loop**, and a **skidmark material** per kind. Add those three fields and have the wheel-contact code read them — same component, same 4 kinds, no new surface types needed. | The car already *handles* differently on runoff and rumble, and the player cannot see or hear it. This is the cheapest game-feel win left: the physics work is done, only the feedback is missing. Pairs with A4 (road surface pass) and I2. | ART_DIRECTION §4 · AUDIO_DIRECTION | TODO |

---

## 3. SCREEN TRANSITIONS (requested 2026-08-03)

**The ask:** transitions between screens with real presence — "electricity, 3D, something
that adds to the atmosphere."

**Where they go:** every scene change already funnels through `LoadingScreenController`
(`LoadingScreenController.NextScene = …` then load the `Loading` scene). That is the
single choke point, so a transition system installs in one place and covers every
screen change in the game: menu → garage → race → results.

**Proposed system — `ScreenTransition`:**

- A persistent overlay (`DontDestroyOnLoad`) that plays OUT before the load and IN after,
  so the transition covers the load instead of the load interrupting the transition.
- Effects are data, not code: each is a named recipe, so new ones are added without
  touching the flow. Starting set:
  - **ARC** — an electric arc tears across the screen, the two halves separate along the
    tear. Palette-locked to Electric Violet `#8A5CFF` core with Xenon White hot centre.
  - **REDLINE WIPE** — the Magenta→Amber speed burn sweeps across, motion-blurred.
  - **GRID FOLD** — the APEX telemetry grid collapses to a line and reopens.
- For genuine 3D depth (the ask), the arc is a **mesh** — a generated lightning ribbon on
  a camera-facing quad chain with real perspective — not a flat sprite wipe.

**Rules it must respect:** ART_DIRECTION §3.3 — *UI transitions 150–250 ms, never longer
than 300 ms.* A transition that outstays that budget stops being juice and becomes a wait.
The load itself may take longer; the *visual* must land inside the budget and then hold.

---

## 3.1 LAVA WORLD — the palette conflict to settle first (2026-08-04)

The lava world (§6 I8) runs straight into **CLAUDE.md rule 5: meaning-hues only on meaning
objects**. Lava's natural colours *are* Afterburn Amber and Ignition Magenta — which this
game already spends on **boost and speed**. A world lit in boost-amber makes the boost VFX
invisible against its own background: the player loses the read that matters most while
driving, in exchange for scenery.

Two ways out, and this is Boaz's call:

| Option | What it means | Cost |
|---|---|---|
| **A — contrast discipline** *(recommended)* | Terrain is near-black basalt (`#211E2B` family, already the default asphalt). Amber appears ONLY in thin fissures, eruptions and the `Lava` element. Boost stays the brightest amber on screen. | Needs restraint in the theme generator; no doc change. |
| B — grant lava its own hue | Add a lava hue to ART_DIRECTION §1.1 and formally exempt it. | Amends the palette law. Every future "can I use amber for X" gets easier to say yes to, which is how locked palettes stop being locked. |

A also happens to be the better-looking option: molten rock reads as *hot* because it is
bright against dark, not because there is a lot of it. A world that is uniformly orange
reads as flat.

## 4. WHAT AI GENERATION CAN AND CANNOT DO HERE

From `LOCAL_AI_STACK.md`, the local stack (ComfyUI + ZImage, `game_art_gen.py`,
`pattern_gen.py`, `trimap_gen.py`) can produce: liveries, patterns, billboards, decals,
skyboxes, FX sprites, UI panel art, card backgrounds. It already has — see A3.

It **cannot** produce: 3D meshes, UV layouts, lightmaps, LODs, or layout. Those are
Blender (`LLM_3D_DIRECTOR.md`) and Unity work.

The trap this project already fell into once: generation is fast and integration is slow,
so the disk fills with art that never ships. **A3 exists to pay off that debt before any
new generation run.** Rule going forward: nothing new is generated until the previously
generated set is either wired in or explicitly `DROPPED` in this file.

---

## 5. SUGGESTED ORDER

1. **A1 + A2 together** — font and bloom/SSAO. One short session, and the game looks
   meaningfully different immediately. Do these before anything else so every screenshot
   from then on is judged against a fairer baseline.
2. **A5**, then **A3** — fix what is broken, then ship what is already paid for.
3. **A4** — the road.
4. **C2** — finish the HUD layout system, then its visual pass.
5. **B1 + B4** — lighting and PBR together; neither pays off alone.
6. **B2, B3** — the modelling work, the longest lead time.
7. **C1** — transitions, once there is a look worth transitioning between.

---

## 6. IDEA BANK — captured from the Qwen session (2026-08-03)

Boaz explored these in a parallel Qwen chat. Captured here so they don't die in chat
(the whole point of this file). Not yet scheduled — raw ideas, ranked when picked up.

| # | Idea | Home doc | Notes |
|---|---|---|---|
| I1 | **Elemental VFX system** — Fire · Electricity · Water · Earth · Wind · Nature, each with its own colour + particle *behaviour* (gravity, turbulence, lifetime), modular so new elements are added to a list. | this file → C1-adjacent | **DONE 2026-08-04.** Built procedural (enum + config + code presets, no prefabs/SOs) and hooked to `ElementalTrail` on the car. Adding an element = one enum value + one preset. Two real bugs fixed on the way: `additive` was a no-op (`_BlendMode` set on `Sprites/Default`, which has no such property — so fire never glowed), and colours were LDR-clamped so bloom had nothing to bite. Now uses URP Particles/Unlit with explicit src/dst blend + an HDR `glow` multiplier on `startColor`. Demo clip per element: `Tools ▸ Racing Project ▸ VFX ▸ Record Elemental Previews`, or headless via `ElementalPreviewRecorder.RecordAll`. **Not yet verified on-device.** |
| I2 | **Terrain shader-swap system** — dirt / rock / grass / snow surfaces, modular list you can extend. | ART_DIRECTION §2 | Qwen's shaders are generic; must be re-authored to the locked APEX palette before use. Pairs with A4 (road) and B-tier lighting. |
| I3 | **Player-built garage** — the player builds and upgrades their own garage in-game. | GAME_DESIGN | A progression/mechanic idea, not just art. Must respect the no-pay-to-win law (cosmetic/skill only). Flag to GAME_SPEC before building. |
| I4 | **One-flow asset pipeline** — prompt → ComfyUI → reference → Blender (split into animatable parts) → Unity with a simple rig, as a single documented flow. | LLM_3D_DIRECTOR | Partially exists; Boaz wants it as one end-to-end recipe. |
| I5 | **Photoshop in the pipeline** — edit/export images, photo albums, as an asset-prep step or Unity tool. | LOCAL_AI_STACK | Lowest priority; only if the ComfyUI→edit loop needs a manual touch-up stage. |
| I6 | **Make the whole pipeline a Unity editor tool** — run generation/import from inside Unity. | LLM_3D_DIRECTOR | Natural end-state once the flows (I4) are stable. |
| I8 | **Lava world — volcano track with explosive eruptions** (requested 2026-08-04). Uses `center_peak` (≤280) to put a volcano inside the loop with the road carved around its flank, `max_slope` EXTREME for violent basalt terrain, and the `Lava` element for eruptions, fissure vents and roadside bursts. New theme `volcano_lava` in `lap_theme.py` per the skill's extension recipe. | track-world-generator · ART_DIRECTION §1.1 | **Lava ELEMENT done 2026-08-04** (ejecta on ballistic arcs, blast, ash plume, shockwave, afterglow pool). World theme TODO. **Open decision → see §3.1: lava's natural colours are the boost/speed meaning-hues.** |
| I9 | **Surface feedback (particles + audio loop + skidmark material per surface kind)** — harvested from the 2026-08-06 Qwen export, see §6.1. | this file → **promoted to C6** | The export's `SurfaceProfile` ScriptableObject is over-built for us (8 surface types, mud/snow/ice we do not have). The *idea* — that a surface returns visual and audio feedback, not just friction — is the keeper. Implement on the existing `TrackSurfaceProfile`, do not add a parallel asset type. |
| I10 | **Car categories with distinct handling** (off-road crawler / circuit speeder / hybrid rally / drift street) — the centrepiece of the 2026-08-06 export. | GAME_SPEC → **blocked, do not build as specified** | Directly contradicts the one-liner (*"Same car as everyone. Only skill wins."*) and the NON-GOALS (`no car performance upgrades`, `no realistic sim physics`). The only compliant shapes: (a) V4+ car classes with **identical performance per mode**, differing in silhouette/VFX/sound only; (b) non-competitive practice modes. Anything else breaks the fairness law — flag to GAME_SPEC before a single line is written. |
| I7 | **Dreamlike sky ambience** — a giant whale and floating jellyfish drifting high in the sky, and other surreal ambient objects. Pairs with the synthwave/electric-dream audio direction Boaz chose 2026-08-03. | ART_DIRECTION §2 (skybox/ambience) | Fits the existing `SkyDragon`/`VultureCircler`/`SkyPlaneFlyer` ambient-prop pattern — same approach, new creatures. Low gameplay risk, high atmosphere. |

**On "would 3.8 MAX write a better plan?"** — honest answer recorded for Boaz: model tier
matters less than project fit. A stronger model still writes a plan blind to how THIS
project is built (procedural, no prefabs, locked palette). The value is in adapting to
the actual codebase, not in the raw plan.

### 6.1 SECOND QWEN EXPORT AUDITED & REJECTED AS A DOC (2026-08-06)

A 40k-char "production bible" (qwen3.8-max, `chat-export-1785963743468.json`) was
reviewed for adoption. **Verdict: harvest three items, do not adopt the document.**
Recorded here so nobody imports it again in six months.

Why it was rejected as a twelfth governing doc:

1. **Its premise is our non-goal.** It is built around vehicle categories with
   different performance (gear ratios, differentials, ABS/TC, damage models). See I10.
2. **Its budgets are PC budgets, off by an order of magnitude.** Hero car 80k–150k tris
   (ours: body ≤15k), textures 4096² (ours: 2048² shared), draw calls 1 500–2 500
   (ours: ≤150, TEST_LAB §6), plus HDRP and `Fixed Timestep 0.005` suggestions.
3. **It never mentions touch input** — its whole input chapter is gamepad/keyboard.
   That is the entire control scheme of this game.
4. **~70% is a weaker restatement of docs we already have** (folder structure, naming,
   PBR, LOD, Blender→Unity export, ComfyUI prompts, roadmap). A twelfth doc that
   disagrees with the eleven is a precedence hazard, not an asset.

What was harvested: **C6** (surface feedback), **TEST_LAB §2.1** (per-wheel debug
overlay), **CAR_DESIGN_PIPELINE §6.1** (export/import checklist), and — added on the
re-audit below — **ART_DIRECTION §7.1** (generation hygiene). Everything else
discarded. The generic-model lesson from the 2026-08-03 session held exactly: a bigger
model writes a better *generic* plan, and generic is precisely what fails here.

**Re-audited 2026-08-06 (same day).** The same conversation was exported a second time
as `chat-export-1786039825738.json` and submitted again — different filename, identical
content (40 822 chars, qwen3.8-max, same 31 sections). The verdict above was re-derived
independently and held. **If a third export appears, it is this document: do not
re-audit it.** Identify it by the opening heading `# תנ״ך הפקה / מסמך אפיון מקיף` and the
closing five-option menu ("GDD מלא / מפרט C# / טבלאות איזון / Workflow / פרומפטים").

The re-audit did find one item the first pass missed, now harvested to **ART_DIRECTION
§7.1**: four ComfyUI *generation-hygiene* rules (never use a generated image as a normal
map · base colour must be lighting-free · verify tiling before import · staging folder,
never straight into `Assets/`). §7.1 governed style, palette and licensing but never the
technical failure modes of a generation, and each of those four fails silently — which
is exactly the §0 "silent fallback" class this file exists to hunt.

---

## 6.2 THE LOOK BRIEF — Boaz's answers, 2026-08-07

Twelve questions, asked because a whole session went into guessing what "not good" meant.
This is the brief; work is ordered against it, not against intuition.

**Direction**
1. Biggest problem: **coarse geometry** (not colour, not emptiness, not sky)
2. Contrast: **too flat — needs more**
3. Saturation: **more — candy**
4. Target reference: **the diorama**, not the tropical painting

**Geometry**
5. What reads as coarse: **all four** — shoreline steps, terrain facets, rocks/trees, hard colour joins
6. **Smooth ground, faceted objects.** Terrain flows; rocks, hills and trees keep clean hard facets
7. Content: **same amount, clustered.** Not more objects — better placement
8. Light: **a different time of day per world**

**Order of work (his ranking)**
9. **Shoreline first**, then the rest
10. The **car itself needs work** too — model, proportions, wheels, suspension
11. **Speed feel is too weak** — blur, FOV, speed lines
12. The **HUD needs a redesign** — reads as placeholder

### The ceiling this brief runs into, found the same day

Item 9 cannot be solved the way it was being attempted. **Per-face material assignment can
never produce a smooth boundary** — it is quantised to triangle edges by definition. Two
attempts proved it: ±7 m of height jitter gave giant rectangular blocks (worst on the flat
beach, where 7 m of height is hundreds of metres of ground), and ±14 m of horizontal wander
replaced them with a sawtooth. Different, not better.

**The fix for 9 and 6 is the same one: VERTEX COLOURS.** Colour on a vertex interpolates
across the whole triangle, so the transition becomes continuous instead of stepped. It also
collapses the terrain from four materials to one — one draw call. `StylizedSurface.shader`
already has the vertex-colour path written; nothing is wired to it yet. That wiring is the
next real piece of work, and it is a session, not a patch.

- **2026-08-06 (look pass on the pirate island)** — Boaz: "the new track looks very
  simple, no theme, no style." Four causes found, three of them not on any worklist:
  (1) **no bevel existed anywhere in the pipeline** — `grep -i bevel tools-blender/*.py`
  was empty, every prop was a raw primitive with 90° edges (→ TERRAIN L9);
  (2) **every theme was a `_mix()` of the same seven colours**, a set containing no
  green, so a tropical island could only ever be beige-and-cyan (→ TERRAIN L10,
  ART_DIRECTION §1.1 amended to grant per-world hues, meaning hues still reserved);
  (3) `lap_pirate.py` carried its **own** twelve-material palette that the theme fix did
  not touch — 686 placements including 325 palms, which is most of what is actually on
  screen; (4) **the sky gradient's Z sign was inverted**, so every world since L1a
  rendered a flat colour wall above the skyline (TERRAIN §4.1 finding 5). Verified by
  render: 9/9 look frames `OK`, value `range` 0.44 → 0.565, `bright` off its pinned
  1.000. Still open and visible in the renders: no fog (L1b), so far and near hills carry
  the same saturation; and the sand reads cooler than intended through AgX.

- **2026-08-06 (later)** — Same export re-submitted under a new filename and re-audited
  (§6.1). Verdict unchanged; a fourth item harvested to **ART_DIRECTION §7.1**
  (ComfyUI generation hygiene — normal maps, de-lit base colour, tiling, staging folder).
  §6.1 now carries a fingerprint so a third export is recognised instead of re-audited.

- **2026-08-06** — Second Qwen export audited (§6.1): rejected as a doc, three items
  harvested. New **C6** (surface feedback — the existing `TrackSurfaceProfile` already
  does the physics half, the VFX/audio half was never built), new idea-bank rows I9/I10.
  I10 is recorded as *blocked* rather than dropped, because the fairness law is the
  reason and that reason should be visible next to the idea.

- **2026-08-04** — Elemental VFX system finished (§6 I1 → DONE), with a headless preview
  recorder that renders a deterministic demo clip per element. Wiring its sprites produced
  the **A3 correction in §2.1**: "generated but unwired" understated the problem — a real
  fraction of the library is the wrong *kind* of asset for its consumer, so integration is
  design work, not plumbing. A2 amended: bloom was on, but nothing in the elemental path
  could reach its threshold until the HDR/blend bugs above were fixed.

- **2026-08-03** — Opened. Full visual audit performed; baseline in §1, backlog in §2.
  Screen-transition request in §3. Audio-reset pattern (silent fallbacks) folded into §0.
  Idea bank §6 captured from the parallel Qwen session — elemental VFX (fire proof next),
  terrain shaders, player garage, one-flow pipeline, Photoshop step, Unity tool.


## 7. THE DEPTH-STACK RESEARCH (2026-08-10) — six-agent deep research, ranked plan

Boaz's directive: "push the look as far as it can go within cost; research racing visuals,
backdrop-imagery depth methods, games on the same tech." Six research agents (shipped
stylized racers · backdrop depth · textureless surfaces · mobile GPU budgets · composition
& value structure · water/sky/VFX) + a synthesis pass. ~40 techniques deduplicated to 11
clusters, ranked by impact-per-cost under the style law (no textures, no UVs, vertex colour
+ shader math only).

STATUS AT WRITE TIME — already SHIPPED from this list (same day, verified on device):
  · #1 distance fog (single-stop version: theme sidecar -> RenderSettings, horizon colour)
  · #2 horizon silhouette rings (2 layers, 55%/80% sky tint, in the generator)
  · #3 macro value noise in the vertex-colour bake (2 octaves, value-only)
  · far clip 1000 -> 4500 (was slicing the backdrop and the terrain's own corners)
Still open from #1: the 3-stop gradient upgrade (per-vertex, in the shader) + height term.

# RaceQuest Visual Richness — Ranked Implementation Plan
*Synthesis of 6 research tracks. All items conform to the style law: vertex colour + shader math + low-poly meshes, no textures/UVs. Budget context: ~30k tri headroom, ~150 draw calls, tile-based mobile GPU (bandwidth is the scarce resource, ALU is cheap).*

---

## 1. Deduplication map

The six researchers converged hard. 40+ raw techniques collapse into **11 distinct work items**:

| Cluster | Merged from | Researchers proposing it |
|---|---|---|
| A. Multi-stop gradient distance fog | Firewatch/art-of-rally fog gradient, depth-ramp fog, analytic fog + far-plane pull, distance-banded value layering, Sable per-biome fog | 5 of 6 (the single most-agreed item) |
| B. Horizon silhouette rings | painted backdrop ring, concentric ridge rings, yaw-panorama band, camera-anchored root, opaque horizon cards, illustrated horizon | 5 of 6 |
| C. Procedural gradient sky + HDR sun | Firewatch 4-term sky shader, Kelvin van Hoorn 3-gradient skybox, Homeworld vertex-colour dome, sky-dome variants | 3 of 6 |
| D. Terrain colour-field bake | height×slope two-axis ramps, fBM macro-variation, low-frequency hue drift, Townscaper "bake a scalar field" doctrine | 4 of 6 |
| E. Lonely Mountains stack | per-instance colour jitter, vertex AO / Dirty Vertex Colors bake, smooth↔flat normal blending | 3 of 6 (identical citations) |
| F. Hue-shifted shading | TF2 warm/cool shading, hue-shift-not-darken doctrine, cavity-as-cool-shift | 2 of 6 |
| G. Water stack | baked shore-distance gradient, Wind Waker foam (white + dark offset), compound-sine swell, opaque fresnel-to-sky, sea-to-sky horizon convergence | 4 of 6 |
| H. Palette system + lints | NMS rule-constrained palettes, per-theme postcard palettes, colour scripting per race arc, Alto colour-scheme lerp, INSIDE value compression, Absolute Drift saturation hierarchy | 5 of 6 |
| I. Composition rules in the generator | BotW triangle rule, composition/luminance lint, camera hints in manifest, spatial contrast metrics, silhouette audit | 3 of 6 |
| J. Speed-feel package | roadside repetition rhythm, road colour banding, FOV kick, speed-line vignette | 2 of 6 |
| K. Mobile guardrails | IGN dither, MSAA 4x, avoid depth/opaque texture, bloom warning, pass audit, no clip()/large alpha coverage | 2 of 6 |

Clouds, vegetation clustering, wind sway, and light shafts are real but rank below the top 10 (noted at the end).

---

## 2–3. Ranked top 10 (impact-per-cost)

### #1 — Multi-stop gradient distance fog (Cluster A)
**Build — Unity shader side:** extend the custom URP vertex-colour shader: after lighting, lerp final colour through 3 palette stops (near = untouched, mid = a designed haze hue that is NOT lighter-terrain, far = *exactly* the sky-horizon colour), driven by view distance computed **per-vertex** (terrain is dense enough; costs ~6–10 vertex ALU, no extra pass — explicitly not a post effect, which would cost a full-screen round-trip). Add a height term so valleys haze earlier than peaks. First verify the custom shader didn't strip URP fog varyings.
**Build — Blender side:** the 3 stops become theme-kit parameters in `lap_theme.py` so every world defines its own atmosphere.
**Visual effect:** the same hillside reads as 3 different colours at 3 distances — micro-variation for free across every big flat mass; and because far fog == sky colour, the terrain edge becomes invisible *by construction*. Attacks both stated pains at once.
**Cost:** 0 tris, 0 draw calls, ~10 ALU, ~4–8 h incl. per-theme tuning.
**Style-law risk:** low — stops must be picked from the locked palette; the mid-stop hue is the only judgment call.

### #2 — Horizon silhouette rings + backdrop root (Cluster B)
**Build — Blender side:** generator stage emitting 2–3 concentric ridge/island silhouette rings beyond the playable bowl (~300–800 tris each), vertex colour **pre-lerped toward the sky-horizon colour** (ring A ≈ 50%, B ≈ 80%, C ≈ 92%) so aerial perspective is baked and they run on the existing unlit path. Theme landmarks (volcano, fort, galleon) embedded in the outer ring, unevenly spaced so cornering visibly sweeps the world — and no 360° segment left empty. Generator rule: every track-spline sightline must intersect ≥2 rings with non-parallel silhouettes.
**Build — Unity side:** a ~20-line LateUpdate script parenting rings + sky to camera XZ (outer ring 1.0, inner ring 0.9–0.95 follow factor for differential parallax). **No camera stacking.**
**Visual effect:** the world stops ending at the terrain edge; a 200 m ring reads as mountains 20 km away; corners gain a horizon sweep that sells speed.
**Cost:** ~1–3k tris, 2–3 draw calls, near-zero fill (opaque, early-Z), ~1–2 days.
**Style-law risk:** none — it's the existing vertex-colour grammar pointed outward. Grayscale-check the rings in the Blender viewport before export (Horizon Chase method): if bands don't separate in value, fix values, not hues.

### #3 — Terrain colour-field bake: height×slope ramps + fBM macro variation (Cluster D)
**Build — Blender side (all bake-time, zero runtime):** in the existing vertex-colour bake: (a) colour from two ramps — normalized altitude and slope (`1 - normal.z`) — blended by a height-dependent curve so slope colour (rock) wins only at mid elevations; (b) multiply by 2–3 octaves of low-frequency noise (base wavelength ~15–40 m, detail ~4–8 m, clamped above 2× vertex spacing), amplitude ±5–8% value plus a few degrees hue drift (warm-green→cool-green). Keep it "barely perceptible but cumulative."
**Visual effect:** this is *the* direct cure for "big smooth single-colour masses look flat/cheap" — biome logic (rock where steep, sand where low) plus organic drift across 200 m masses.
**Cost:** 0 tris, 0 draw calls, 0 ms, ~0.5–1 day.
**Style-law risk:** medium-low — noise drifts colours off exact palette entries. Constrain drift to value + small hue rotation around palette anchors; add a bake-time check that samples stay within tolerance of the locked gamut.

### #4 — Hue-shifted shading: never darken with grey (Cluster F)
**Build — Unity shader side, three edits:** (1) cavity/AO term: instead of `albedo * (1-k)`, lerp toward a *cooled, slightly more saturated* variant of the colour; (2) warm main light + cool ambient/SH so the Lambert term does the hue work for free; (3) optional TF2 terminator-band saturation bump (smoothstep on NdotL around 0). Re-tune the existing split-toning to shadows-cool/highlights-warm as the screen-space complement, subtler per-material.
**Visual effect:** flat-colour surfaces go from "unlit clay" to "painted" — a two-colour mass reads as four or five. Compounds with every other item (fog stops, terrain bake, AO all get richer for free).
**Cost:** ~0 extra ALU (re-parameterises existing multiplies), ~0.5–1 day of palette-pair authoring.
**Style-law risk:** low if cool variants are pre-computed per palette entry and stored as part of the locked palette.

### #5 — Lonely Mountains stack: instance jitter + vertex AO + normal blending (Cluster E)
**Build — Blender side:** (a) per-prop-instance colour jitter (±4–7% value, ±5° hue, hashed from object origin) **baked into vertex colour** — do NOT use MaterialPropertyBlocks, which would break SRP batching and the draw-call budget; (b) `bpy.ops.paint.vertex_color_dirt` + hemispheric AO baked into vertex alpha for rocks, cliffs, props, barriers — including edge *lightening* (+~6% warm) for worn-edge pop; (c) mix auto-smooth and faceted normals ~30–70% on organic masses, pure flat on hard-surface props.
**Build — Unity side:** shader consumes the AO channel as the cavity input, applied as the cool hue-shift from #4.
**Visual effect:** no two rocks match; props ground themselves; facets soften without going blobby. The documented "detailed low-poly" recipe, fully textureless.
**Cost:** 0 tris, 0 draw calls, 0 runtime, ~1 day across all three.
**Style-law risk:** low; jitter bounds keep colours inside the palette neighbourhood.

### #6 — Water stack: baked shore-distance + foam + swell + fresnel (Cluster G)
**Build — Blender side:** raycast/BVH per water vertex → normalized shore distance in R (and true depth if wanted in G); densify tessellation within ~15 m of shore; extra edge loops toward the horizon lerping water colour to the sky-horizon colour with a ~10% brighter meet-line at the outermost loop.
**Build — Unity shader side (opaque queue, never transparent):** 3–4 quantized depth bands via smoothstep on R; foam = `smoothstep(0.8, 0.9, cos((R*k − t*speed)*TAU))` faded past R≈0.3, drawn twice — white at g, dark water-shadow at g+0.03 (Wind Waker's thick-foam trick); 4-sine compound swell on vertex Y (~0.1–0.3 m — flat-shaded facet normals animate for free, giving glints); fresnel `pow(1−NdotV, k)` lerping deep colour → sky colour. **No camera depth texture, ever.**
**Visual effect:** flat colour bands become animated, banded, foam-edged water that converges into the sky — the current water is the weakest system and this replaces all of it.
**Cost:** +5–15k tris (shore tessellation), 1–2 draw calls, ~15 ALU vertex + ~20 fragment on water pixels, ~1–2 days.
**Style-law risk:** none; quantized bands actually reinforce the flat-shaded read.

### #7 — IGN dither + banding hygiene (Cluster K, prerequisite for #1/#3/sky)
**Build — Unity shader side:** Jimenez Interleaved Gradient Noise (1 dot + 2 frac = ~3 ALU) added at 1/255 to final colour in terrain/sky/fog paths; A/B a 2–4/255 "grain" variant on terrain for a subtle surface tooth. Use IGN or sine-free Hoskins hashes for *any* per-pixel randomness — the classic `frac(sin(...))` hash breaks under Mali/Adreno half-precision, and Shader Graph noise nodes cost more than they look.
**Visual effect:** invisible — until you ship smooth gradients on an 8-bit OLED without it and everything bands. Every gradient item above depends on this.
**Cost:** ~3 ALU, 1–2 h.
**Style-law risk:** none.

### #8 — Procedural gradient sky with HDR sun disc (Cluster C)
**Build — Unity shader side:** one skybox shader, pure math: sun-zenith gradient + horizon-haze band (`pow(1−viewZenithDot, 4)`) + sun-view warm bloom (`pow(sunViewDot, 4)`) + sun disc via `step()`, disc colour pushed to ~2× HDR white so the existing bloom (threshold 1.15) halos it for free. The 6-ish colours come from the theme kit; the shader's horizon colour is the **single source of truth** that fog stop #3 (item 1) and ring tints (item 2) sample from.
**Visual effect:** the sky gains a light source with direction and atmospheric horizon glow — and it's the keystone that makes fog + rings converge seamlessly.
**Cost:** ~25 ALU on sky pixels only (mostly occluded in a chase cam), 1 draw call, ~3–5 h.
**Style-law risk:** none. (The Homeworld vertex-colour dome and the img2sky AI-intake baker are good *later* upgrades on top of this shader for hero skies.)

### #9 — Speed-feel package: FOV kick + roadside rhythm + road banding (Cluster J)
**Build — Unity side:** `fov = lerp(base, base+12, speedFactor)` smoothed, +8° spring on boost attack (~0.15 s in, ~0.5 s decay); optional 1–2 px shake above 85% top speed.
**Build — Blender side:** micro-props at **fixed** intervals (every ~8 m on corner outsides — the regularity IS the technique, not random scatter); alternate road/shoulder vertex colour every N metres between two near-identical values (±3%) for OutRun-style motion banding.
**Visual effect:** same physical speed reads dramatically faster; procedural tracks gain designed cadence. Highest juice-per-hour in the whole list.
**Cost:** ~0 (FOV is one float; banding is a bake; <5k tris of rhythm props), ~0.5 day. Defer the speed-line vignette ring mesh — it's good but it's alpha overdraw; ship FOV first and measure.
**Style-law risk:** none.

### #10 — Palette system: role-structured theme kits + bake-time lints (Cluster H)
**Build — pipeline side:** formalise each theme as roles, not swatches: {ground-shadow, ground, ground-lit, accent, water, sky-low, sky-high} + sun dir/temp + fog stops + signature props. Enforce **outcomes** on baked vertex colours (matching the project's existing no-squares philosophy): 60-30-10 area budget, accent 120–180° from dominant, environment values compressed to ~25–65 L* with road/markers/collectibles the only things outside it ("meaning-VALUES only on meaning objects" — the natural extension of the existing meaning-hues law). Then colour-script the race arc: warmest, most saturated sub-ramp allowed in exactly one sector; final-lap Volume lerp (+5–8 saturation, warmer highlights).
**Visual effect:** procedural worlds read art-directed instead of assembled; screenshots become distinguishable per world (also marketing).
**Cost:** 0 runtime, ~1–2 days (refactor + lint), then ~0.5 day per theme.
**Style-law risk:** none — this *strengthens* the law and makes it machine-checkable.

---

## 4. Build these 3 FIRST

**#1 Gradient fog → #2 Horizon rings → #3 Terrain colour bake** (in that order, as one campaign).

Why these three:
- **They attack all three stated pains directly** — flat single-colour masses (#1, #3), no horizon layers (#2), flat water bands get partially fixed by #2's sea-to-sky skirt as a preview of #6.
- **They form one coherent system with a single shared parameter** — the sky-horizon colour. Fog's far stop, the rings' bake tint, and (later) the sky shader all converge on it, so building them together avoids re-tuning each twice. Building them separately is how you get a fog colour that fights the backdrop.
- **Cost is nearly nothing**: combined ~3k tris, 2–3 draw calls, ~10 ALU, and 3–4 dev-days — against "transformative" ratings from 5 of 6 researchers each. Nothing else in the list approaches that ratio.
- Sneak item #7 (IGN dither, 2 hours) into the same shader change — the fog and terrain gradients will band without it.

Acceptance test (per existing screenshot-check habit): screenshot at track start — the terrain silhouette must meet the sky with **no hard edge anywhere**, and a grayscale conversion must show ≥3 separated value bands between road and sky.

---

## 5. Contradictions with current practice

1. **Bloom (threshold 1.15) is the most expensive thing in the post stack, and it's the only reason the HDR target exists.** ARM measured bloom as the worst mobile post effect (~3 ms on their content); it forces full-screen blur-pyramid round-trips and doubles tile-store bandwidth via HDR. Action: on-device A/B bloom on/off; if >1 ms, replace with generator-emitted additive glow cards + drop HDR — a scene-wide bandwidth refund. At minimum confirm High Quality Filtering is off. (Note the tension: items #6/#8 currently exploit bloom for sun/sparkle halos — decide bloom's fate *before* building those dependencies.)
2. **The global +25 saturation crank contradicts the contrast-hierarchy doctrine** (Absolute Drift, INSIDE): richness is *relative* saturation, and boosting everything equally flattens the very meaning-hue pop the hard lines protect. Better: pull environment saturation down 15–20 points in the theme kits and let gameplay objects keep full chroma — same perceived vibrancy, more readability at speed.
3. **Cavity darkening as grey-multiply is the "unlit clay" tell** (TF2/painting doctrine). Current shader darkens; it should cool-shift and slightly saturate (item #4). Zero-cost fix to an existing feature.
4. **Purely smooth-shaded terrain may be over-smooth.** Lonely Mountains blends smooth↔flat normals per asset; pure smooth reads blobby on organic masses. Worth an A/B on rocks/dunes (keep terrain itself smooth per the style law).
5. **The code-built post Volume forces an intermediate texture every frame** — this is the real cost of the post stack, not the grading math. Set Volume Update Mode to "Via Scripting" (it's static), verify MSAA resolves on-tile in Render Graph Viewer, set Store Actions to Discard/Auto, and evaluate Unity 6.3's On-Tile Post-Processing path (the current tonemap/saturation/split-tone/vignette set is exactly on-tile-eligible; bloom is the one member that isn't).
6. **Standing avoid-list to institutionalise in TEST_LAB** (not currently written down anywhere): never enable Depth Texture / Opaque Texture; no clip()/discard; no large-coverage alpha (a transparent lake plane ≈ shading the frame twice); target exactly 2 full-screen passes (opaque+sky, post uber); pass-count audit in Frame Debugger after any render change. Several researched "standard" recipes (depth-fade shorelines, SSAO, post-process fog, speed-line blits) are off the table in their textbook form — every one has a re-expressed version above.
7. **Validation, not contradiction:** the no-texture/vertex-colour law isn't a constraint being worked around — on tile-based mobile GPUs it is the *preferred* direction (ARM/Qualcomm guidance: spend ALU, never bandwidth). Horizon Chase shipped this exact pipeline at 60 fps on 2015 phones; Townscaper proves the "bake every scalar field into vertices" doctrine scales to a whole shipped art style. The pipeline's bones are right; the richness was always going to come from *what* gets baked into the vertices, which is what this plan adds.

---

*Deferred but recorded (log in ART_UPGRADE_PLAN per standing rule 6): opaque low-poly horizon clouds (1.5–3k tris), vegetation clustering in palette-adjacent hues (~20–30k tris — the whole headroom, so it competes with water tessellation), Crysis-style vertex wind sway, additive light-shaft cones, BotW landmark triangle rule + composition lint (high value but 2–3 days of harness work — build after the look stack lands), cosine-palette ramps, img2sky AI sky intake.*
