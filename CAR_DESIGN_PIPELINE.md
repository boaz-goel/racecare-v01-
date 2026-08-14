# CAR_DESIGN_PIPELINE.md — Cars, Skins & Themes

**Companion to ART_DIRECTION.md (look) and GAME_DESIGN.md (rules). This file is law
for how cars, skins/liveries, and world themes are built.** The goal: design a car
ONCE, then produce unlimited skins and theme variants as cheap texture/parameter
swaps — never by remodeling.

> **For Claude Code:** Use this as the recipe book for every Blender MCP car/theme
> session and the Unity-side skin system. Follow the workflows in §6 step by step.
> Skins must never alter gameplay (GAME_DESIGN §1 — cosmetic only, always).

---

## 1. THE SYSTEM IN ONE PICTURE

```
ONE car model (Blender)          MANY skins (textures/params)      MANY themes (params)
┌────────────────────┐           ┌──────────────────────┐          ┌─────────────────┐
│ SM_Car_<Name>      │           │ Zone mask (RGBA)     │          │ Palette remap   │
│  modular parts     │  + UV  →  │ Livery texture       │   +      │ Skybox + fog    │
│  fixed sockets     │           │ 3 tint colors        │          │ Prop/track kit  │
│  one UV layout     │           │ = a "Skin" asset     │          │ = a "Theme" set │
└────────────────────┘           └──────────────────────┘          └─────────────────┘
```
A **skin** is data, not a model. A **theme** is data, not a scene. Model and scene
are built once; creativity happens in the data layer — which is exactly where
smart collectibles live (GAME_DESIGN §5).

---

## 2. CAR DESIGN IN BLENDER (via Blender MCP)

**Arcade proportions (start every car from these, then push character):**
- Length 4.0m, width ~2.0m (wider than real = planted, toy-like confidence)
- Wheels oversized: diameter 0.75–0.85m (~110–120% of realistic), pushed to the
  corners — minimal overhangs
- Cabin small relative to body (~40% of length), body chunky and low
- Exaggerate ONE identity feature per car: a huge spoiler, a massive hood scoop,
  a long nose — one, not three. Silhouette test (ART_DIRECTION §1) decides.

**Modular structure — separate objects, exact names, shared sockets:**
```
SM_Car_<Name>
├── Body        (origin: center bottom, the only skinnable mesh)
├── Wheel_FL / Wheel_FR / Wheel_RL / Wheel_RR   (origin: hub center)
├── Spoiler     (optional, socket: SKT_Rear)
└── Accessory   (optional, socket: SKT_Hood or SKT_Roof)
```
Empties as sockets: `SKT_Rear` (tail center), `SKT_Hood`, `SKT_Roof`, plus
`SKT_Exhaust_L/R` (VFX mount), `SKT_Trail` (rear bumper center, drift-trail mount).
Same socket names on every car → spoilers/accessories/VFX interchangeable across
the whole garage.

**Mesh rules (extends ART_DIRECTION §6):** Body ≤ 15k tris, each wheel ≤ 1.5k,
spoiler/accessory ≤ 1k. Bevel every visible edge (2 segments, ~2cm). No interior,
no engine detail — windows are opaque dark glass (`#211E2B` with fresnel). Shade
smooth with hard edges only at panel lines.

**Wheels are shared assets:** model 3–4 wheel styles total (`SM_Wheel_Sport_A` …)
reused across all cars. Cars differ by body; wheels are a cosmetic slot.

---

## 3. UV & LIVERY MASK SYSTEM (the part that makes skins free)

**One UV convention for every car body** — consistent layout means one livery
design language works garage-wide:
- Single UV map, single 2048² texture space (ART_DIRECTION §6)
- Layout zones: top half = hood/roof/trunk (the "hero" livery real estate — most
  visible from the chase camera), bottom-left = sides/doors, bottom-right = bumpers,
  spoiler & details. Texel density uniform ±10%; no overlapping islands on the body.
- Mirror left/right UVs EXCEPT a non-mirrored strip on doors + hood reserved for
  race numbers and sponsor decals (GAME_DESIGN §4) — mirrored numbers look wrong.

**The RGBA zone mask** (`TEX_Car<Name>_ZoneMask`, one per car, authored in Blender
texture paint or generated procedurally). Each channel is a grayscale mask that maps
a tint color at runtime ([channel-mask recoloring](https://www.cyanilux.com/tutorials/color-swap/)):

| Channel | Zone | Default tint (ART_DIRECTION §1.1) |
|---|---|---|
| R | Primary body | Ignition Orange `#FF5E3A` (player) — any palette color for AI cars |
| G | Secondary panels (hood stripe, sills, roof) | Off-white `#FFF6E9` |
| B | Accent trim (splitter, spoiler edge, mirrors) | Signal Cyan `#35E0FF` — *player accent only if it never conflicts with §1.2 meanings on track* |
| A | Grunge/detail overlay (subtle panel shading) | neutral, 10–15% strength max |

**The livery texture** (`TEX_Livery_<SkinName>`, 2048², shared layout): an RGBA
overlay composited above the tinted zones — stripes, flames, sponsor decals, race
numbers. Alpha = where livery covers paint. Because every car shares the UV
convention, one livery texture fits every car "well enough," and per-car tweaks are
optional polish.

**So a skin = 3 colors + 1 livery texture + 1 wheel style + 1 trail color.** Zero
new geometry, ~1 texture of memory ([why mask-tinting beats texture variants](https://www.cyanilux.com/tutorials/color-swap/)).

---

## 4. UNITY SIDE — THE SKIN SYSTEM

**Shader:** one `Shader_CarBody` (Shader Graph, toon-ramp base per ART_DIRECTION §2):
`_ZoneMask`, `_Livery`, `_ColorPrimary`, `_ColorSecondary`, `_ColorAccent`,
`_GrungeStrength`, `_Metallic` (body only), fresnel rim in Sunset Peach. Tint =
Σ(channel × color), livery alpha-composited on top.

**Skin as data:**
```csharp
[CreateAssetMenu] public class CarSkin : ScriptableObject {
    public Color primary, secondary, accent;
    public Texture2D livery;          // may be null = clean paint
    public WheelStyle wheels;         // shared wheel prefab reference
    public Color trailColor;          // drift/boost trail (VFX grammar, ART_DIRECTION §4)
    public SkinTier tier;             // Purchasable | Earned | Championship (GAME_DESIGN §5)
    public string earnedBy;           // deed text for smart collectibles ("Podium, S3 Sunday Cup")
}
```
`CarSkinApplier` sets MaterialPropertyBlock values + swaps wheel prefabs at
sockets — no material instantiation, no per-skin materials, works in garage
preview and race identically.

**Smart-collectible hooks (GAME_DESIGN §5):** `Earned`/`Championship` tier skins
render their `earnedBy` deed on the livery's decal strip (auto-generated decal:
lap time, season, cup name). Win-count liveries bind a dynamic decal texture
updated from player stats.

**AI/opponent cars:** pull tints from the environment-safe palette only — never
Ignition Orange primary (that's the player's read, §1.2) and never meaning-hue
accents. Ghost cars: same skin as their owner, rendered 40% transparent, Signal
Cyan fresnel.

---

## 5. THEME KITS (world skins)

A theme re-dresses the SAME track geometry. Theme = data:
```
Theme_<Name>: palette remap (the four env colors) · skybox gradient (2 colors)
· sun angle/tint · fog color+density · prop set swap · billboard art set (§4 GAME_DESIGN)
· ambient VFX (dust motes / snow / embers)
```
**Immutable across ALL themes:** the four meaning hues (ART_DIRECTION §1.2), HUD
colors, player-car read, track-edge contrast rule (§2.3). A theme may repaint the
world; it may never repaint the *language*.

Launch set (each stays 60-30-10, warm-key/cool-shadow may invert at night):

| Theme | Dominant | Secondary | Sky | Ambient VFX |
|---|---|---|---|---|
| **Sunset Circuit** (default) | `#46425A` / `#D9B380` | `#2EC4B6` / `#FFB86B` | peach→teal | dust motes |
| **Neon Night** | `#211E2B` / `#2B2F4A` | `#B84DFF` / `#2EC4B6` | indigo→black, neon strips | rain sparkle |
| **Glacier Run** | `#DCE9F2` / `#7FA8C9` | `#35E0FF`* / `#FFF6E9` | pale cyan→white | snow drift |

*Glacier uses cyan ambiently, so there Signal Cyan meaning-objects get a pulsing
outline to stay unambiguous — flag this in any Glacier work.

New themes: propose the 4-color remap against the checklist in §7 BEFORE building.
Themes are also tournament inventory: a sponsor can present a themed cup
("Neon Night Finals") — theme + billboards + a matching earned livery as the prize.

---

## 6. WORKFLOW RECIPES (follow step-by-step)

**A. New car (Blender MCP):** save file → blockout from §2 proportions (cube-based,
named parts, sockets) → silhouette check (viewport cam at gameplay angle, flat
dark shading — identifiable? If not, push the ONE identity feature) → bevel + smooth
→ UV per §3 convention → paint zone mask → export FBX per ART_DIRECTION §6 →
Unity: apply `Shader_CarBody`, create default `CarSkin`, garage-preview screenshot
→ verify vs. ART_DIRECTION §7.

**B. New skin (no Blender needed):** create `CarSkin` asset → pick 3 tints
(palette-compliant; player skins may use Ignition Orange primary, AI may not) →
livery texture optional (author in Blender texture paint on the shared UV template
`TEX_LiveryTemplate.blend`, or composite procedurally) → set tier + `earnedBy` if
Earned → garage screenshot → squint + grayscale test.

**C. New theme:** duplicate nearest Theme asset → remap 4 env colors + sky + fog →
swap prop set + billboard art → verify meaning hues untouched → race-cam screenshot
at speed → run ART_DIRECTION §7 full check.

### 6.1 EXPORT / IMPORT CHECKLIST (Blender → Unity)

Recipe A says "export FBX per ART_DIRECTION §6". These are the failure modes that
make that step silently wrong — the car arrives, looks *almost* right, and costs an
hour to diagnose. Run the list; it is faster than the diagnosis.

**Before export (Blender):**
- [ ] Unit scale 1.0, metric, scene scale 1 — Unity unit = 1 metre
- [ ] **All transforms applied** (`Ctrl+A` → All Transforms) — an unapplied rotation
      becomes a rotated child object in Unity and the wheels spin on the wrong axis
- [ ] **No negative scale anywhere** — mirrored parts export with inverted normals
- [ ] Wheel pivots **at the wheel centre**, body pivot at the intended rotation point
- [ ] All `SKT_*` socket empties present, named, and positioned (§2)
- [ ] Material slots named — unnamed slots import as `No Name`/`lambert1` and cannot
      be re-bound by script
- [ ] Nothing exported that is not the car: no cameras, lights, reference planes,
      leftover blockout cubes
- [ ] Axis convention: `-Z Forward`, `Y Up`, Apply Unit, Apply Modifiers

**After import (Unity):**
- [ ] Scale correct against a known reference (the car is 4.2–5.0 m long, not 0.042)
- [ ] Normal maps marked **Texture Type: Normal Map**; albedo **sRGB on**; mask/data
      maps **sRGB off** — a mask read as sRGB is a wrong-looking material, not a
      wrong-looking texture, so it gets misdiagnosed as a shader bug
- [ ] Green channel: if lighting looks inverted on the body, flip the normal's G
      channel (Blender bakes OpenGL, Unity wants DirectX-style on some paths)
- [ ] Wheels spin the right way, steering turns the right way
- [ ] Body ≤15k tris, wheels ≤1.5k each, one material on the body (§7 budget)
- [ ] Sockets survived the import and are still where the VFX expects them

**Session rules (every Blender MCP run):** save before arbitrary code execution;
work in small verified steps (blockout → confirm → detail); screenshot after each
stage and compare against this doc; Poly Haven/Sketchfab imports must be retopo'd
or budget-checked AND re-materialed to palette before entering the garage.

---

## 7. THE FINAL CHECK (cars, skins, themes)

1. Silhouette — is the car identifiable by outline alone, and is its ONE identity feature obvious?
2. Budget — body ≤15k tris, textures ≤2048², one material on the body?
3. Sockets — all `SKT_*` empties present and positioned? Wheels from the shared set?
4. UV — shared layout respected, decal strip non-mirrored, texel density uniform?
5. Skin purity — does the skin change ANY gameplay value? (Must be no.)
6. Meaning hues — player read, hazards, and interactives still unambiguous in every theme?
7. Deed visible — Earned/Championship skins showing their `earnedBy` decal?
8. Screenshot test — garage view AND race view at speed both pass ART_DIRECTION §7?

---

*Sources & further reading: [Channel-mask color swap shader (Cyanilux)](https://www.cyanilux.com/tutorials/color-swap/) ·
[Car modeling for games: topology & workflow (Sunstrike)](https://sunstrikestudios.com/en/blog/car_modeling_for_games/) ·
[Low-poly vehicle texturing walkthrough (ContinueBreak)](https://continuebreak.com/articles/texturing-low-poly-vehicle-model-ue4-part-3/) ·
[Low-poly car modeling tutorial (BlenderNation)](https://www.blendernation.com/2024/06/14/full-tutorial-3d-modeling-a-low-poly-car-in-blender/) ·
[Vehicle livery workflow discussion (Unity forums)](https://discussions.unity.com/t/vehicle-colours-liveries-workflow/876732) ·
[LiveryHelper Blender add-on](https://extensions.blender.org/add-ons/livery-helper/)*
