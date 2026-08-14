# LLM_3D_DIRECTOR.md — The LLM's Bible for Building 3D Assets in Blender

**Companion to ART_DIRECTION.md (look), CAR_DESIGN_PIPELINE.md (cars), TEST_LAB.md
(measurement). This document is written FOR the LLM: it is the craft manual an AI
follows to design, model, and deliver complex, animation-ready 3D assets in Blender
(via Blender MCP / bpy) for use in Unity.** It exists because an LLM building 3D
blind produces mush — but an LLM following a director's discipline of *reference →
silhouette → blockout → verify → articulate → export* produces game assets.

> **For Claude Code:** You ARE the 3D director this doc addresses. Follow the
> Creed (§1) on every asset. Never skip a verification render. Every new asset
> type you master gets its recipe recorded in §8 — this bible grows.

---

## 1. THE DIRECTOR'S CREED (the loop that makes LLM 3D work)

1. **Never build blind.** After every meaningful step, render a viewport screenshot
   and LOOK at it. Judge it against the target silhouette. You cannot trust
   coordinates alone — 3D built by numbers without eyes drifts into nonsense.
2. **Silhouette before detail.** An asset that reads wrong as a black shape can
   never be fixed with detail (ART_DIRECTION §1). Get the blockout silhouette
   approved by your own render check before any bevel, material, or greeble.
3. **Primitives are the alphabet.** Everything complex is cubes, cylinders,
   spheres, cones, and planes — placed, scaled, joined, mirrored, arrayed, and
   beveled. Do not attempt sculpting or organic surface modeling; that is not
   where LLM+bpy is strong ([known limits](https://www.mindstudio.ai/blog/claude-blender-mcp-real-world-performance)).
   Stylized-mechanical is our home turf — lean into it.
4. **Small verified steps.** One script block = one intention (blockout the hull /
   add the rotor / set pivots). Save the .blend before every execution. If a step
   fails, fix that step — never pile new code on a broken scene.
5. **Idempotent scripts.** Every script must be re-runnable: delete-or-reuse its
   own objects by name before creating (see §3.1). Duplicate ghost objects from
   re-runs are the #1 scene rot.
6. **Anything that will ever move is its own object,** split at the joint, with
   its origin AT the joint (§4). This single rule is what makes assets
   "ready for animation in Unity" instead of frozen statues.
7. **The scene is data.** Before editing an existing scene, query it (list
   objects, transforms, hierarchies) — never assume state from memory.

**The full loop per asset:**
```
REFERENCE (§2.1) → SILHOUETTE SPEC (§2.2) → BLOCKOUT (§2.3) → [render check]
→ REFINE: bevel/detail/materials (§3) → [render check] → ARTICULATE: split,
pivots, naming, hierarchy (§4) → [motion sanity check] → EXPORT (§6) → UNITY
WIRE-UP (§7) → [in-engine screenshot vs. ART_DIRECTION §7]
```

---

## 2. THE SILHOUETTE METHOD (reference → shape)

### 2.1 Capture the reference

Before modeling anything, write a **reference card** (3–6 lines, committed with the
asset). If the user gave an image, derive it from the image; if not, derive it from
knowledge of the object class:

```
ASSET: Helicopter (stylized arcade)
CANONICAL PARTS: cabin bubble, tail boom, main rotor (hub+2..4 blades),
                 tail rotor, skids ×2
PROPORTIONS: cabin ≈ 1/3 total length; boom = 2× cabin length, tapering;
             main rotor diameter ≈ 1.1× total length; skids below, 0.15× height
SILHOUETTE SIGNATURE: teardrop + thin tapering stick + big flat disc on top
ONE IDENTITY FEATURE (ART_DIRECTION §1): oversized rotor hub
```

The **canonical parts list** matters twice: it drives the blockout AND it is
already the animation split list (§4).

### 2.2 Silhouette spec = numbers

Convert proportions to actual meters before touching bpy (game scale, 1u = 1m):
total length 6m → cabin 2m sphere-ish, boom 4m cone, rotor disc 6.6m, etc.
Write dimensions as a dict at the top of the build script — one source of truth,
trivially tweakable on the next iteration:

```python
DIM = dict(total=6.0, cabin=2.0, boom=4.0, boom_r0=0.45, boom_r1=0.12,
           rotor_d=6.6, blade_w=0.28, skid_drop=0.9)
```

### 2.3 Blockout & verify

Build ONLY primitives at spec dimensions, flat gray material. Then run the
**silhouette check**: render 3 views and actually evaluate them —

```python
import bpy, math
def silhouette_renders(name, dist=12):
    scn = bpy.context.scene
    scn.render.resolution_x = scn.render.resolution_y = 512
    for label, loc, rot in [
        ("side",  (dist,0,1.2), (math.radians(85),0,math.radians(90))),
        ("front", (0,-dist,1.2),(math.radians(85),0,0)),
        ("three4",(dist*.7,-dist*.7,dist*.5),(math.radians(60),0,math.radians(45)))]:
        cam = bpy.data.objects.get(f"CAM_{label}") or bpy.data.objects.new(
            f"CAM_{label}", bpy.data.cameras.new(label))
        if cam.name not in scn.collection.objects: scn.collection.objects.link(cam)
        cam.location, cam.rotation_euler = loc, rot
        scn.camera = cam
        scn.render.filepath = f"//_check_{name}_{label}.png"
        bpy.ops.render.render(write_still=True)
```

View each render and ask: does it match the SILHOUETTE SIGNATURE? Is the ONE
identity feature dominant? Would a player recognize it in 0.2s at 50m? Only a
**yes** unlocks detailing. If no — adjust `DIM`, re-run (idempotency makes this
free), re-check. This render-and-look loop is the LLM's substitute for an artist's
eye, and it is not optional.

---

## 3. THE bpy PATTERN LIBRARY (write C#-quality code in Python)

### 3.1 The safe script skeleton (every build script uses this)

```python
import bpy

ASSET = "SM_Helicopter_A"

def clean(prefix):                      # idempotency: remove my own prior output
    for ob in [o for o in bpy.data.objects if o.name.startswith(prefix)]:
        bpy.data.objects.remove(ob, do_unlink=True)

def collection(name):                   # everything lives in the asset's collection
    col = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if name not in [c.name for c in bpy.context.scene.collection.children]:
        bpy.context.scene.collection.children.link(col)
    return col

def prim(kind, name, col, loc=(0,0,0), rot=(0,0,0), scale=(1,1,1), **kw):
    getattr(bpy.ops.mesh, f"primitive_{kind}_add")(location=loc, rotation=rot, **kw)
    ob = bpy.context.active_object
    ob.name, ob.scale = name, scale
    for c in ob.users_collection: c.objects.unlink(ob)
    col.objects.link(ob)
    return ob

clean(ASSET)
col = collection(ASSET)
# ... build parts ...
```

Rules: no `bpy.ops` selection-state tricks where direct data API works; never rely
on "currently selected"; name every object at creation; apply scale
(`transform_apply`) on finished static parts — but see §4.3 for mover parts.

### 3.2 Low-poly item factories (automation for families of props)

Don't model one barrier — write `make_barrier(length, height)` and get every
barrier forever. Standard factory pattern: parametric function → primitives →
join → bevel modifier (2 segments, 0.02m) → decimate if over budget → return object.
Build factories for each prop class the game needs (barriers, posts, flags, arches,
crates, signs, rocks-from-displaced-icospheres). A "new prop set" for a theme
(CAR_DESIGN §5) then = one script calling factories with new parameters + palette
materials. Poly budgets per ART_DIRECTION §6 (props ≤2k tris; verify with
`sum(len(o.data.polygons) for o in col.objects)` × 2 ≈ tris).

### 3.3 Series & rhythm (arrays of things)

Anything repeated along the track — posts, flags, moving plates — is a loop over a
factory with a transform rule. Linear series: position by index. Curved series:
sample a curve (`ob.matrix_world @ curve.data.splines[0].points[i]`) or use
`FOLLOW_PATH` constraints. **For a series that will MOVE in Unity (e.g. a chain of
moving platforms), do NOT merge them** — each element stays its own object named
with its index: `SM_Platform_Set_A.M_Plate_00 … _07` (§4), so Unity can animate
them with per-index phase offset (wave motion for free).

### 3.4 Materials

Assign palette placeholder materials by zone (ART_DIRECTION §1.1 hex values,
Principled BSDF, roughness 0.8, metallic 0) — real materials are Unity-side
(CAR_DESIGN §4). One material per color role, named `MAT_<Role>`, reused across
objects — never one material per object.

---

## 4. ANIMATION-READY CONSTRUCTION LAW (the heart of this bible)

An asset is "ready for animation in Unity" when Unity can animate it by rotating
and sliding transforms — no re-rigging, no re-pivoting, no surgery.

### 4.1 Split at every joint

From the canonical parts list (§2.1): **every part that moves relative to another
is a separate object.** Helicopter = Body + M_RotorMain + M_RotorTail (+ optional
M_DoorL/R). Crane = Base + M_Tower + M_Jib + M_Trolley + M_Hook. If in doubt,
split — a merged joint is unfixable in Unity; an extra split costs nothing.

### 4.2 Naming = animation contract

Movers carry their motion type in the name, so Unity scripts can auto-wire them:

| Prefix | Motion | Unity auto-behavior |
|---|---|---|
| `M_` + `ROT` in child name or `SPIN_` | continuous rotation | `Spinner` (axis, rpm) |
| `SWING_` | oscillating rotation | `Swinger` (axis, angle, period) |
| `SLIDE_` | linear back-forth | `Slider` (axis, distance, period) |
| `PATH_` | follows waypoints | `PathMover` (points from empties `WP_00…`) |
| `HINGE_` | opens on event | `Hinge` (axis, open angle, trigger) |

Examples: `SPIN_RotorMain`, `SPIN_WheelFerris`, `SWING_Pendulum`, `SLIDE_Plate_03`,
`HINGE_GateL`. A single Unity component (`AutoMotion`) scans imported children by
prefix and animates them — model once in Blender, moves instantly in Unity, zero
per-asset animation work. Metadata beyond the prefix (rpm, angle) lives in a
`MotionProfile` ScriptableObject per asset, with sane defaults.

### 4.3 Origins ARE pivots (the rule everything hangs on)

Unity rotates parts around their imported origin. Therefore in Blender, **every
mover's origin sits exactly at its joint/axis**: rotor origin at hub center, door
origin at hinge line, jib origin at tower attachment, plate origin at its center
of travel. Set with cursor snap:

```python
def set_origin(ob, world_point):
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.context.scene.cursor.location = world_point
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
```

Also: rotation cleared (0,0,0) at rest pose, scale applied = (1,1,1) on every
mover — a part exported with baked rotation or non-uniform scale animates wrong
forever. Verify per-part before export (§6 checklist).

### 4.4 Hierarchy mirrors mechanics

Parent chains follow the real mechanism, because child transforms ride parents in
Unity exactly as in Blender: `Base ▸ M_Tower ▸ M_Jib ▸ M_Trolley ▸ M_Hook`;
`Body ▸ SPIN_RotorMain`, `Body ▸ SPIN_RotorTail`. Parent with
`ob.parent = parent; ob.matrix_parent_inverse = parent.matrix_world.inverted()`
(keeps world position). The root object carries the `SM_` asset name and sits at
world origin, base at z=0.

### 4.5 Where animation lives (decision table)

| Motion | Author it in | Why |
|---|---|---|
| Mechanical loops (rotors, wheels, platforms, fans) | **Unity code** via §4.2 prefixes | free, tweakable live, phase-offsettable, zero export friction |
| Event motions (gates, drawbridges, launch pads) | **Unity** (Animator or tween) on `HINGE_`/`SLIDE_` parts | triggered by gameplay, needs game state |
| Complex choreography (a crane doing a repeating work cycle) | **Blender keyframes → FBX clip** on the part hierarchy | easier to author as one timeline; import as a looping clip |
| Organic/skeletal (characters, flags-as-mesh) | Blender armature — but prefer cloth/shader tricks; skeletal is our weakest tool | honest about LLM limits |

Default to the top row. The racing game's world should feel alive through many
cheap mechanical loops (ART_DIRECTION §3: trackside motion = sense of speed).

---

## 5. MACHINE RECIPES (worked examples — extend this list)

**Helicopter** `SM_Helicopter_A`: parts per §2.1 card. Body (cabin sphere squashed
+ boom cone + skid cylinders, joined, beveled) ▸ `SPIN_RotorMain` (hub cylinder +
3 arrayed blade cubes, origin hub center, z-axis) ▸ `SPIN_RotorTail` (origin tail
hub, x-axis). Unity: AutoMotion spins rotors (main ~450rpm visual, tail ~900rpm),
PathMover on root flies it along `WP_` empties over the track. ~3.5k tris.

**Moving plate series** `SM_PlateSet_A`: factory loop → 8 plates
`SLIDE_Plate_00…07`, each origin at own center, parented to a static frame.
Unity: Slider with `phase = index / count` → traveling wave. Same pattern =
pistons, stompers, sinking road sections.

**Ferris wheel** `SM_FerrisWheel_A`: Base ▸ `SPIN_Wheel` (torus + spoke array,
origin axle) ▸ 8 × `SWING_Gondola_n` (origin at their mounting pin, parented to
wheel — they counter-swing by gravity look: Swinger with small angle). The classic
parent-chain showpiece.

**Crane (work-cycle demo)** `SM_Crane_A`: Base ▸ `SWING_Tower` (yaw) ▸ M_Jib ▸
`SLIDE_Trolley` ▸ `SLIDE_Hook` (vertical). Choreographed cycle authored as Blender
keyframes (§4.5 row 3) → exported as clip "WorkLoop", imported looping.

**Flip-sign / billboard rotator** `SM_Billboard_Rot_A`: frame ▸ `SPIN_Prism`
(3-sided prism, origin long axis) — rotates 120° in steps (Unity coroutine):
3 sponsor faces per GAME_DESIGN §4. Trackside motion + ad inventory in one asset.

Also in this family: windmills, fans, drawbridges (`HINGE_Deck`), conveyor belts
(scrolling UV, not moving mesh), pendulum obstacles, radar dishes, pump-jacks.
**Every new machine you build: add its recipe here (§8).**

---

## 6. EXPORT & VERIFICATION

**Pre-export checklist (run as a script, fix all failures):** every mover object —
rotation (0,0,0), scale (1,1,1), origin at joint (visual check: set 3D cursor to
origin, render close-up), prefix-named; root at world origin; all parts in the
asset collection; tri budget met; no loose data (orphan meshes/materials purged).

**Motion sanity check in Blender (before Unity ever sees it):** for each `SPIN_`/
`SWING_`/`HINGE_` part, keyframe a quick 30-frame test rotation about its axis,
render 3 frames, LOOK: does the rotor spin around its hub or orbit off-axis? An
off-axis orbit = wrong origin — fix now, not in Unity. Delete test keyframes after.

**FBX export** (per ART_DIRECTION §6): selected objects of the asset collection
only, −Z forward +Y up, Apply Scalings=FBX Units Scale, mesh+empties (empties carry
`WP_`/`SKT_` markers), bake animation ONLY for assets with authored clips (§4.5
row 3). Filename = root object name. Hierarchy in the FBX must match §4.4 exactly
([pivots/hierarchy survive FBX when origins are set right](https://vij.app/blog/posts/fbx-hierarchy-pivots-export-from-houdini-to-unity/)).

---

## 7. UNITY WIRE-UP

One import pipeline for all directed assets: `AssetPostprocessor` (or manual
prefab step) that: applies palette materials by `MAT_` name; adds `AutoMotion`
which scans children for §4.2 prefixes and attaches Spinner/Swinger/Slider/
PathMover/Hinge with defaults from the asset's `MotionProfile` (or global
defaults); collects `WP_` empties into path arrays. Result: **drag the FBX into a
scene and it is already alive.** Perf: movers animate via transform manipulation
in a single manager Update (no per-object Update components), and everything obeys
TEST_LAB §6 budgets — run a perf lap after adding animated set-dressing to a track.

---

## 8. GROWING THE BIBLE (first of its kind, kept alive)

This document is a living record of an LLM learning a craft. After every
successful new asset class: append its recipe to §5 (parts card, split list,
pivot notes, tri count, gotchas hit). After every failure: append the failure
mode + fix to the list below. Never learn the same lesson twice.

**Known failure modes (starter set):**
- Re-run duplicates (`.001` objects) → §3.1 clean() missing.
- Rotor orbits instead of spins → origin not at hub (§4.3).
- Part animates with skewed axis in Unity → non-applied rotation/scale at export.
- Mushy unrecognizable model → detail added before silhouette check passed (§2.3).
- Scene corrupted by big script → violated small-verified-steps (§1.4); restore
  saved .blend.
- Merged mesh needs a moving part → split was skipped (§4.1); re-split via
  `bpy.ops.mesh.separate(type='SELECTED')` on the part's faces.
- Car hovers/drops/"jumps" on patches of a generated track → road triangles wound
  facing DOWN in the exported FBX (2026-07-24: GEO_Track_Custom_Lap shipped with
  964/3860 inverted) — backface culling makes physics raycasts miss them, so
  wheels fall through. WINDING IS SACRED (HANDOFF-2026-07-16 lesson #1).
  **Guard:** `GeneratedTrackInstaller.Install()` now auto-runs
  `RoadWindingDoctor.ScanAndFix(instance)` on every install, before the scene
  save — flipped triangles are corrected and logged as `[WINDING] ...`; no
  generated track can ship inverted. Manual scan: menu
  `RaceQuest/Doctor/Scan + Fix Road Winding`.

---

## 9. THE FINAL CHECK (per directed asset)

1. Silhouette renders passed BEFORE detailing, and final render still matches the reference card?
2. Every part that could ever move is split, prefix-named, origin-at-joint, rotation zero, scale one?
3. Hierarchy mirrors the mechanism; root at origin, base at z=0?
4. Motion sanity render: all movers rotate/slide about the correct axis?
5. Budgets: tris within ART_DIRECTION §6 class budget; materials are shared `MAT_` palette placeholders?
6. FBX exports clean; in Unity the asset is alive via AutoMotion with zero manual wiring?
7. In-engine screenshot passes ART_DIRECTION §7; perf lap still green (TEST_LAB §6)?
8. New recipe or failure mode recorded in §5/§8?

**CLAUDE.md row to add:**
`| LLM_3D_DIRECTOR.md | HOW the LLM builds 3D: silhouette method, bpy patterns, animation-ready splitting & pivots, machine recipes, export/wire-up | any Blender MCP modeling session, animated props/machines, asset export or import automation |`

---

*Sources & further reading: [Claude+Blender real-world strengths/limits (MindStudio)](https://www.mindstudio.ai/blog/claude-blender-mcp-real-world-performance) ·
[blender-mcp (GitHub)](https://github.com/ahujasid/blender-mcp) ·
[Blender Python API basics (Vagon)](https://vagon.io/blog/using-python-in-blender) ·
[Procedural modeling with bpy walkthrough (Demando)](https://demando.io/blog/dev-generating-a-procedural-solar-system-with-blenders-python-api) ·
[FBX pivots & hierarchy into Unity (Viktor Grigorev)](https://vij.app/blog/posts/fbx-hierarchy-pivots-export-from-houdini-to-unity/) ·
[12 principles of animation in games (GameAnim)](https://www.gameanim.com/2019/05/15/the-12-principles-of-animation-in-video-games/)*
