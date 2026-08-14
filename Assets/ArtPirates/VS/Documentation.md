# Vector Shape Tool - Documentation

**Version 1.2**
**Unity 2020.3 or later (tested on Unity 6)**
**Author: Dudy**

---

## Table of Contents

1. [Introduction](#1-introduction)
2. [Installation](#2-installation)
3. [Quick Start Guide](#3-quick-start-guide)
4. [The Vector Shape Component](#4-the-vector-shape-component)
5. [Output Modes](#5-output-modes)
6. [Line Output In Depth](#6-line-output-in-depth)
7. [Paths & Navigation Lines](#7-paths--navigation-lines)
8. [Particle Emission](#8-particle-emission)
9. [SVG Import & Layered Shapes](#9-svg-import--layered-shapes)
10. [UI Output (Graphic & Raw Image)](#10-ui-output-graphic--raw-image)
11. [Scene View Editing](#11-scene-view-editing)
12. [Shape Presets & Reset](#12-shape-presets--reset)
13. [Animation](#13-animation)
14. [Timeline Integration](#14-timeline-integration)
15. [SpriteShape Integration](#15-spriteshape-integration)
16. [API Reference](#16-api-reference)
17. [Troubleshooting](#17-troubleshooting)
18. [Support](#18-support)

---

## 1. Introduction

Vector Shape Tool lets you create, edit, and animate vector shapes with bezier curves directly inside the Unity Editor. It provides a single unified component -- **Vector Shape** -- that drives many different output modes, from 3D mesh rendering to UI graphics, particle systems, physics colliders, neon lines, navigation paths, and imported SVG art.

### Key Features

- **One component, many outputs** -- Switch between Renderer, Sprite Renderer, UI Graphic, Raw Image, Line, Particle, Collider, Edge Collider, and Sprite Mask with a single dropdown.
- **Neon line styling** -- 3D tube meshes, a self-contained additive/alpha glow shader (no post-processing required), floor light-spill, real point lights, dashes, and waves.
- **Navigation paths** -- One-click "Configure As Path" turns a shape into a dashed, glowing, ground-conforming route with waypoint markers, or a ballistic trajectory arc.
- **Particle emission** -- Bake any shape into a Particle System; share one system across several shapes and each emits its full amount, balanced equally.
- **SVG import** -- Load an `.svg` straight into a shape; multi-element files become layered shapes, each sub-path an independently styled layer.
- **Scene view editing** -- Click to select points, drag to move them, scale/rotate the whole shape with a bounding box, and adjust bezier tangents visually.
- **Animation & Timeline** -- Keyframe individual points and tangents, or blend between shape clips on a dedicated Timeline track.
- **Production ready** -- Reusable buffers, version-guarded updates, and proper resource cleanup.

---

## 2. Installation

### From the Unity Asset Store

1. Open Unity.
2. Go to **Window > Asset Store** or **Window > My Assets**.
3. Search for **Vector Shape Tool**.
4. Click **Import** and follow the prompts.

### From Disk (Local Package)

1. Open Unity.
2. Go to **Window > Package Manager**.
3. Click the **+** button in the top left.
4. Select **Add package from disk...**.
5. Navigate to the folder containing `package.json` and select it.
6. The package will be imported into your project.

---

## 3. Quick Start Guide

### Step 1: Add the Component

1. Select any GameObject in the Hierarchy (or create a new one).
2. In the Inspector, click **Add Component**.
3. Search for **Vector Shape** (under **Dudy > Vector Shape**).

### Step 2: Choose an Output Type

In the Vector Shape component, use the **Output Type** dropdown to select how the shape will be used:

- **Renderer** -- For 3D/2D world-space rendering.
- **Line** -- Glowing outline / neon tube / navigation path.
- **Graphic** / **Raw Image** -- For UI Canvas elements.
- **Particle** -- Emit particles from the shape.
- See [Section 5](#5-output-modes) for all output modes.

### Step 3: Create a Shape

1. Click the **Create New Shape Asset** button in the Inspector.
2. Choose a save location and filename.
3. A default rectangle shape is created and assigned.

### Step 4: Edit the Shape

1. Click the **Edit Shape** button in the Inspector.
2. The scene view shows editable point handles plus a bounding box.
3. Click and drag points to reshape; drag the tangent handles to create curves.
4. Drag the blue bounding-box handles to scale, or hover an inside corner to rotate the whole shape.
5. Use the **Shape Presets** buttons (Rectangle, Circle, Star, etc.) to switch shapes.
6. Click **Stop Editing Shape** when finished.

---

## 4. The Vector Shape Component

The **Vector Shape** component (`VectorShapeHub`) is the main entry point. It manages everything through these settings:

### Shape

An asset reference to a **VectorShape** ScriptableObject. This stores the shape's point data (positions, tangents, point modes). Multiple GameObjects can share the same shape asset.

### Output Type

A dropdown that determines how the shape is rendered or used. Changing it automatically adds/removes the required Unity components (MeshFilter, LineRenderer, RawImage, PolygonCollider2D, etc.). Only one output type is active at a time, and the tool preserves a user-customised size across compatible mode switches.

### Animatable

A toggle that adds the **VectorShapeAnimatable** helper component. Enable this when you plan to animate individual shape points using Unity's Animation window. When enabled, each point's position and tangents become keyframeable float properties.

---

## 5. Output Modes

| Mode | Unity Components | Use Case |
|------|------------------|----------|
| **Renderer** | MeshFilter + MeshRenderer | World-space rendering with custom materials. |
| **Sprite Renderer** | Mesh-based, 2D sorting | 2D rendering with sorting layers. |
| **Graphic (UI)** | MaskableGraphic + CanvasRenderer | UI mesh on a Canvas; drop-in for Image. See [Section 10](#10-ui-output-graphic--raw-image). |
| **Raw Image (UI)** | RawImage + CanvasRenderer | Shape rasterised to a texture on a Canvas. See [Section 10](#10-ui-output-graphic--raw-image). |
| **Line** | LineRenderer (+ MeshRenderer for 3D tube) | Outline / neon tube / dashed line / navigation path. See [Section 6](#6-line-output-in-depth). |
| **Particle** | ParticleSystem | Emit particles from the shape mesh. See [Section 8](#8-particle-emission). |
| **Collider** | PolygonCollider2D | 2D physics collision using the filled outline. |
| **Edge Collider** | EdgeCollider2D | Edge-based 2D physics collision. |
| **Sprite Mask** | SpriteMask | Mask other SpriteRenderers with the shape. |
| **SpriteShape** | SpriteShapeRenderer | (Optional) Unity 2D SpriteShape integration. See [Section 15](#15-spriteshape-integration). |

> The Collider / Edge Collider paths update automatically when the shape changes. Renderer/Sprite/Mask modes assign the generated mesh or sprite to the relevant Unity component for you.

---

## 6. Line Output In Depth

The **Line** output renders a shape's evaluated polyline (the outline, not a filled shape) and is the richest mode. It can be a flat billboard ribbon, a real 3D tube, a neon glow, a dashed pattern, a wave, a navigation path, and/or a particle emitter — these features stack.

### 6.1 Color / Gradient

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Use Gradient** | `useGradient` | off | Toggle between a solid colour and a full gradient. |
| **Color** | `color` | white | Solid colour (shown when Use Gradient is off). Drives both the line and the glow hue. |
| **Gradient** | `colorGradient` | none | A Unity Gradient applied along the full line length (shown when Use Gradient is on). |
| **Loop Gradient** | `gradientLoop` | off | Forces the gradient end to match the start so a closed shape blends with no seam. |

Colour changes apply **live** — including to a 3D tube and to baked particles — without toggling anything.

### 6.2 Line Width & Shape

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Line Width** | `lineWidth` | `0.01` | Ribbon width in world units. When **3D Tube** is on, this is the tube **diameter** (radius = width × 0.5). |
| **Face Camera** | `faceCamera` | on | *(Shown only when 3D Tube is off.)* On = the ribbon billboards to the camera so its width is always visible. Off = it lies flat in the object's local plane (a ground-decal ribbon that vanishes when viewed perfectly edge-on). |

### 6.3 3D Tube

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **3D Tube** | `tube3D` | off | Sweeps the path into a real tube **mesh** (on a MeshRenderer) with true thickness, visible from every angle — it never goes edge-on and disappears. |
| **Sides** | `tubeSides` | `8` (range 3–24) | *(Shown only when 3D Tube is on.)* Cross-section resolution of the tube. |

The 3D tube renders through the **Glow material**, so glow is always active for a tube (see below).

### 6.4 Glow

A self-contained neon shader (`Dudy/VectorGlow`) — no bloom, HDR camera, or post-processing required. Glow hue always comes from the **Color/Gradient**; intensity only controls how hot it burns.

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Enable Glow** | `glowEnabled` | off | Master toggle. When **3D Tube** is on, this row shows a disabled, checked **"Enable Glow (on for Tube)"** — the tube always glows. |
| **Blend Mode** | `glowBlend` | Additive | **Additive** (`One,One`) = neon accumulation, best on dark scenes. **AlphaBlended** (`One,OneMinusSrcAlpha`) = behaves on bright backgrounds. |
| **Intensity** | `glowIntensity` | `2.5` | Brightness multiplier; values > 1 burn toward white. |
| **Edge Softness** | `glowFalloff` | `2.0` | Halo edge softness exponent; higher = tighter core. |
| **White-Hot Core** | `glowCoreBoost` | `0.5` (range 0–1) | Amount of white-hot centre. `0` = pure colour (used by SVG imports so they show their solid colour). |

In tube mode the glow uses a fresnel profile floored so the camera-facing surface stays bright from any angle (no dark seam). Glow combines with **Dashed Line** to make a glowing dashed line.

### 6.5 Ground Glow (Floor Light Spill)

Casts the line colour onto the floor as a soft wash. Only available when glow is active, and **not** while Trajectory Arc is on.

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Floor Light Spill** | `groundGlowEnabled` | off | Master toggle for the floor wash (a decal on a dedicated child object). |
| **Inherit Color** | `groundGlowInheritColor` | on | Inherit the line colour; turn off to set an explicit **Color** (`groundGlowColor`, default red). |
| **Intensity** | `groundGlowIntensity` | `2.0` | Brightness of the floor wash. |

The remaining controls depend on the shape: **closed** shapes show *Inner/Outer Reach* and *Inner/Outer Softness + Inner Fill* (a radial disc); **open** paths show *Path Width / Edge Softness / Core Fill* (a glow strip).

### 6.6 Cast Light

The unlit glow cannot illuminate nearby geometry — enable **Cast Light** to place real-time point lights along the shape so the colour actually lights the scene. Only available when glow is active. Use sparingly on mobile.

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Cast Light** | `castLight` | off | Drives real-time Point Light(s) tinted by the glow colour. |
| **Lights** | `castLightCount` | `4` (range 1–16) | Number of point lights placed evenly along the shape. |
| **Intensity (× Glow)** | `castLightIntensity` | `0.1` | Multiplier on Glow Intensity (the light follows the glow brightness). |
| **Range (0 = auto)** | `castLightRange` | `0` | Point-light range; `0` = auto (ring radius × 2). |
| **Height** | `castLightHeight` | `0.5` | World-up offset of the lights above the shape plane. |

### 6.7 Dash

Enable **Dashed Line** to render the outline as a repeating dash–gap pattern. **Dash Length** and **Gap Length** are *ratio weights* (their sum is one cycle), not world units; **Density** sets how many cycles span the whole shape.

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Dashed Line** | `dashEnabled` | off | Enables dashed rendering. |
| **Dash Length** | `dashLength` | `0.65` | Dash portion of the cycle (ratio weight). Visible fraction = `dashLength / (dashLength + dashGap)`. |
| **Gap Length** | `dashGap` | `0.58` | Gap portion of the cycle (ratio weight). |
| **Density** | `dashDensity` | `12` (range 0.01–256) | Number of dash cycles along the whole shape. The upper bound caps particle-bake segment count. |
| **Soft Cap** | `dashSoftCap` | `0` (range 0–0.5) | Dash end roundness: `0` = hard ends, `0.5` = fully rounded capsules. |
| **Dash Flow** | `dashScrollSpeed` | `0` | Scrolls the dash pattern along the line over time (sign sets direction; `0` = static). |

Dash, Density, Length, Gap, Width and the wave values are all keyframeable — see [Section 13](#13-animation).

### 6.8 Wave

Applies a transverse sine/Perlin displacement to the line. (Mutually exclusive with Conform To Ground.)

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Enable Wave** | `noiseEnabled` | off | Activates wave displacement. Only does work when Amplitude > 0. |
| **Amplitude (A)** | `noiseAmplitude` | `0.05` | Peak displacement in world units. |
| **Wavelength (λ)** | `noiseWavelength` | `0.25` | Crest-to-crest distance as a fraction of total path length. `0.25` = 4 cycles. |
| **Wave Speed (v)** | `noiseWaveSpeed` | `0` | Propagation speed in path-fraction/second (`0` = static; animates automatically when set). |
| **Phase (φ)** | `noisePhase` | `0` | Phase offset in radians (best for keyframing). |
| **Randomness** | `noiseRandom` | `0` (range 0–1) | Blend from pure sine (`0`) to Perlin noise (`1`). |
| **Axes (X / Y / Z)** | `noiseAxisX/Y/Z` | off | Direction overrides. When none are ticked, displacement is perpendicular to the path. |

### 6.9 Bake Mesh For Particles

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Bake Mesh For Particles** | `bakeMeshForParticles` | off | Bakes this line into a CPU-readable mesh and auto-feeds it to a Particle System. |
| **Particle System** | (`svgParticleSystem` on the hub) | none | The target Particle System this shape emits into. |

See [Section 8](#8-particle-emission) for the full workflow, combine-across-shapes, and per-component balancing.

---

## 7. Paths & Navigation Lines

A Line shape can become a navigation route that hugs terrain, shows waypoint markers, or flies a ballistic arc.

> The Path foldout is disabled for imported-SVG shapes (they are treated as static art, not routes).

### 7.1 Configure As Path

The **Configure As Path** button is a one-click setup. It opens the shape, turns on a tuned dashed glow, enables ground conform and markers, and unlocks the gated path controls. Specifically it sets: open shape, `tube3D` off, **Dashed Line** on (`dashLength 0.65`, `dashGap 0.58`, `dashDensity 12`, static), **Glow** on (`glowIntensity 4`), **Conform To Ground** on, **Show Markers** on, and marks the shape as "path-configured".

> It does **not** assign a Conform Target — conforming won't drape until you set one (see below).

**Trajectory Arc** and **Show Markers** are **disabled until Configure As Path is pressed** (they unlock the same frame).

### 7.2 Conform To Ground

Drapes the line, its edit handles, and its markers onto a collider surface.

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Conform To Ground** | `lineConform` | off | Master toggle for draping. |
| **Conform Target** | `lineConformTarget` | none | **Required.** The transform whose child colliders the line drapes onto (TerrainCollider, MeshCollider, etc.). |
| **Surface Lift** | `lineConformLift` | `0.02` | Lift above the surface (effective lift is never below a `0.05` floor, so the line never z-fights the ground). |
| **Ray Up** | `lineConformRayUp` | `5` | The drape raycast starts this far above each point. |
| **Ray Down** | `lineConformRayDown` | `50` | How far down the raycast reaches. |

> **Conform does nothing until a Conform Target is assigned** — with no target, points stay flat (no warning, graceful fallback). There is no "any collider on a layer" fallback. The line re-drapes live whenever this object or the target moves.

### 7.3 Markers

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Show Markers** | `markersEnabled` | off | Rings at every waypoint + endpoint dots (disabled until Configure As Path). |
| **Inherit Color** | `markersInherit` | on | Markers take the line colour; turn off to set **Marker Color** (`markersColor`). |
| **Marker Size** | `markersSize` | `0.12` | World radius of waypoint rings (endpoint dots are 45% of this). |
| **Marker Lift** | `markersLift` | `0` | Lift above the line (`0` = markers sit on the line). |
| **Endpoint Dots** | `markersEndpointDots` | on | Filled dot at the start and end of an open path. |

Markers are rotated into the shape's plane; when conforming, each marker orients to the surface normal and clears the rim.

### 7.4 Trajectory Arc

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Trajectory Arc** | `pathTrajectory` | off | Replaces the waypoint path with a ballistic lob arc through the air (drape skipped; disabled until Configure As Path). |
| **Target** | `trajectoryTarget` | none | World landing point; if null, uses **Target Offset**. |
| **Target Offset (local)** | `trajectoryTargetLocal` | `(4, 0, 0)` | Fallback landing target in local space (shown when Target is null). |
| **Arc Height** | `trajectoryArcHeight` | `2` | Peak height above the start→landing chord. |
| **Resolution** | `trajectoryResolution` | `48` (range 8–160) | Samples along the arc. |
| **Land On Ground** | `trajectoryGroundLand` | on | Raycasts down to land the arc on the surface and drops a landing ring. |

Runtime API (`SetPath`, `SetPathLocal`, `SetTrajectoryTarget`, `TrajectoryLandingPoint`) lets you feed live waypoints such as a NavMeshPath's corners.

---

## 8. Particle Emission

Tick **Bake Mesh For Particles** on a Line shape to drive a Unity Particle System from the shape. Every rebuild bakes the line into a CPU-readable mesh — a real-width flat ribbon when 3D Tube is off, or the swept tube mesh when it is on — and wires it into the Particle System's **Shape** module for you (Shape Type = Mesh, mesh slot generated at runtime). Particles inherit the shape's colour.

### Setup

1. On a **Line**-output Vector Shape, check **Bake Mesh For Particles**.
2. Drag your **Particle System** into the slot that appears (or put one on the same GameObject).
3. Leave the Particle System's own **Shape ▸ Mesh** empty — it is filled in for you (the mesh is generated at runtime, so it can't be dragged the other way).
4. Set the Particle System's **Shape ▸ Type** to **Vertex** or **Edge**.

### Combine Across Shapes

Assign the **same** Particle System to several **different** Vector Shape components and it emits from **all of them combined** — each from its own world position. The tool unions every active shape targeting that system into one mesh, baked into the system's local space.

### Per-Component Emission Balancing

A single Particle System distributes one shared budget across the combined mesh by geometry. Without help, a big or dense shape would hog the budget. The tool prevents that:

- **Each different component emits its full configured amount.** The system's emission rate and bursts are multiplied by the number of contributing components (×N).
- **The budget splits equally across components.** Each component's emission weight is equalised — dense components are subsampled down, sparse ones duplicated up — measured under the system's Shape Type (Vertex = vertex count, Edge = edge length, Triangle = area). The combined mesh is kept within a vertex budget, so even an extreme size disparity balances cleanly.
- **Multiple shapes/layers from the *same* component share that component's budget** (the ×N factor counts components, not layers), preserving their natural relative split.

If an extreme size/density disparity hits a safety limit, a single console warning is logged **once** (not every frame) suggesting you lower the densest shape's Resolution.

> Emission scaling is applied in memory only — an editor save-guard restores your base emission values before any scene/prefab save and re-applies the scale afterward, so the asset on disk always holds your unscaled rate.

---

## 9. SVG Import & Layered Shapes

A Vector Shape can import an `.svg` file directly into itself, via the **Load From File (SVG)** inspector section.

- **Import SVG…** opens a file picker for `.svg` files. **Reload** re-runs the last import from the remembered source (works even if the file moved).
- **Single source element** → the geometry loads straight into this component's own shape (the component keeps its output type; a compound single-path with several sub-paths is rendered as a Line).
- **Multiple source elements** → the component becomes a **Layered Shape** ("host mode"): its own output is suppressed and each element becomes its own hidden child **layer**, with full independent features — its own **colour, glow, dash, and 3D tube** — all edited from this one inspector.

In host mode the inspector shows a **Layers** list: each row has a visibility toggle, a colour swatch, an editable name, reorder ▲/▼ (later layers sort on top), and delete ✕, plus **Clear All**. Selecting a layer embeds its full Vector Shape inspector inline so you can style it with every normal feature.

**Imported SVGs default to 3D Tube on** and show their **solid colour** (the white-hot glow core is set to 0). Per-layer colours come from the SVG and update **live** — the layer swatch and the embedded inspector both apply immediately.

**Reset Shape & Transform** fully clears the SVG (single-layer or multi-layer host) and returns the component to a plain default rectangle. Resetting any individual layer redirects to its host, clearing the whole imported SVG.

---

## 10. UI Output (Graphic & Raw Image)

Both UI modes require the GameObject to be under a **Canvas**. If it isn't, the inspector shows a warning and a **"Wrap in a New Canvas"** button that creates a Screen-Space Canvas (and an EventSystem if missing) and reparents the object.

### Graphic

`VectorShapeGraphic` is a `MaskableGraphic` — the shape is triangulated (ear-clip) and drawn as a live **mesh** on the CanvasRenderer, scaled to fill the RectTransform with UVs mapped over the rect. It supports UI masking, raycasting, and layout. Inspector exposes **Color**, **Raycast Target**, and **Maskable**. Needs at least 3 points to draw.

### Raw Image

`VectorShapeRawImage` rasterises the shape into a **Texture2D** inside the RectTransform rect (the rect is used as a fixed viewport, so the shape's *position* within the rect is preserved, not renormalised).

| Setting | Serialized | Default | Description |
|---------|-----------|---------|-------------|
| **Texture Resolution** | `textureResolution` | `256` (range 32–1024) | Pixel resolution of the rasterised texture. |
| **Shape Color** | `shapeColor` | white | Fill colour used when rasterising. |

In the editor, the Raw Image rebuild is throttled (~30 fps during a drag with a settle pass) because texture generation is expensive.

### Auto-Managed RectTransform

For both UI modes the RectTransform **Width / Height / Anchors** are managed automatically and shown **locked** (greyed-out) in a custom RectTransform inspector — edit the shape in **Edit Shape** mode instead. Pos / Pivot / Rotation / Scale stay editable.

The rect **auto-fits** the shape's bounds and tracks **smoothly while you edit**: during a drag the Raw Image rect grows *and* shrinks to the shape's pivot-aware enclosing size (never clipping, never recentering points mid-drag); on release it does a tight, recentred settle. Graphic fits on drag-end and uses a size-only fit during Animation Mode so animated keys aren't disturbed.

---

## 11. Scene View Editing

Click **Edit Shape** in the Inspector to enter editing mode. The scene view displays interactive handles for all shape points plus a bounding box for whole-shape transforms.

### Point Controls

| Action | Input |
|--------|-------|
| Select a point | Click on a point handle |
| Multi-select points | Ctrl/Cmd + Click |
| Box select | Alt + Drag |
| Move a point | Drag the position handle |
| Adjust curve tangent | Drag the tangent handle of the selected point |
| Add a point | Hover a segment edge and click the (+) handle |
| Remove a point | Right-click a point, or press Delete/Backspace |

### Whole-Shape Bounding Box

The bounding box has **8 scale handles** (corners = both axes, edges = one axis, Shift = uniform), a **centre-cross move** handle, and a **rotate ring** (hover just inside a corner; Shift snaps to 15°). Hold Alt/Option to scale from the centre. A click on a point or tangent that overlaps a corner selects the point/tangent rather than scaling.

### Point Modes

- **Corner** -- In and out tangents are independent. Sharp corners.
- **Smooth** -- Tangents aligned (opposite directions), independent lengths.
- **Symmetric** -- Tangents aligned and equal length.

### Grid Snapping

Enable **Grid Snapping** in the Inspector to snap point positions to a grid; adjust **Snap Size** for spacing.

### Outline Color

An editor-only colour for the bezier handles and curve overlay in the Scene view (not serialized on the shape).

---

## 12. Shape Presets & Reset

The Inspector provides preset buttons to quickly set the shape to common forms.

| Preset | Description |
|--------|-------------|
| **Rectangle** | 4-point rectangle with sharp corners |
| **Circle** | 4-point circle approximated with bezier curves |
| **Rounded Rect** | 8-point rectangle with rounded bezier corners |
| **Triangle** | 3-point equilateral triangle |
| **Pentagon** | 5-point regular polygon |
| **Hexagon** | 6-point regular polygon |
| **Star** | 10-point star with alternating inner/outer radii |

Presets scale to the appropriate size for the mode (100×100 for UI modes, 1×1 for world-space modes).

### Reset Shape & Transform

The red **Reset Shape & Transform** button fully re-initialises the component to look like a freshly-added Vector Shape:

- clears any imported SVG / layers, and forgets the SVG source;
- reverts **all** output appearance — glow, dash, path, markers, conform, 3D tube, cast light, ground glow, wave, bake-for-particles — back to defaults;
- colour back to **white**;
- shape back to a **closed rectangle**;
- transform (or RectTransform) back to **identity**.

The whole reset is a single undo step. (Resetting a non-hub Line/Renderer used directly performs a simpler transform + rectangle reset only.)

---

## 13. Animation

### Setup

1. Select the GameObject with the Vector Shape component.
2. Enable the **Animatable** toggle in the Inspector.
3. Open the **Animation** window (Window > Animation > Animation).

### Keyframing Points

With the Animation window in record mode, click **Edit Shape**, then move a point or tangent — keyframes are created automatically. Each point exposes:

- `Point_X_PosX` / `Point_X_PosY` -- Point position
- `Point_X_InTangentX` / `Point_X_InTangentY` -- Incoming bezier tangent
- `Point_X_OutTangentX` / `Point_X_OutTangentY` -- Outgoing bezier tangent

### Shape Morphing

To morph between two shapes: enable **Animatable**, keyframe all points with one preset at frame 0, then a different preset at a later frame. The preset system pads shapes to the same point count for smooth interpolation.

### Animating Line Properties

When the output is **Line**, these are directly keyframeable (no Animatable toggle needed):

| Property | Animation path |
|----------|----------------|
| Dash Length | `VectorShapeLine.dashLength` |
| Gap Length | `VectorShapeLine.dashGap` |
| Density | `VectorShapeLine.dashDensity` |
| Soft Cap | `VectorShapeLine.dashSoftCap` |
| Line Width | `VectorShapeLine.lineWidth` |

#### Wave Properties

> **Important:** The **Enable Wave** checkbox must be **on** for wave animation to show. Keyframe `noiseEnabled = true` (or leave it on) before animating the rest.

| Property | Animation path | Effect |
|----------|----------------|--------|
| Enable Wave | `noiseEnabled` | Master on/off switch |
| Amplitude (A) | `noiseAmplitude` | Animate from 0 to fade the wave in/out |
| Wavelength (λ) | `noiseWavelength` | Wave density over time |
| Wave Speed (v) | `noiseWaveSpeed` | Auto-animates phase; 0 = static |
| Phase (φ) | `noisePhase` | Directly drives wave position (best for keyframing) |
| Randomness | `noiseRandom` | Blend from sine (0) to Perlin (1) |

**Typical wave workflows:**

- **Fade in/out** — Keyframe `noiseAmplitude` from `0` → value → `0`.
- **Wave travels** — Set `noiseWaveSpeed` non-zero; it auto-animates via `Update()` with no keyframes.
- **Manual phase** — Set `noiseWaveSpeed = 0` and keyframe `noisePhase`.
- **Frequency sweep** — Keyframe `noiseWavelength` from large to small.

To add manually: **Add Property** → expand **Vector Shape Line (Script)** → click **+** next to a property.

---

## 14. Timeline Integration

1. Open the **Timeline** window (Window > Sequencing > Timeline).
2. Click **+** (Add Track) and select **Vector Shape Track**.
3. Assign the GameObject with the Vector Shape component as the track binding.
4. Right-click the track → **Add Clip**, assign a **VectorShape** asset per clip.
5. Shapes blend smoothly during clip transitions.

---

## 15. SpriteShape Integration

To use Vector Shape Tool with Unity's SpriteShape system:

1. Install the **2D SpriteShape** package (`com.unity.2d.spriteshape`) from Package Manager.
2. Go to **Edit > Project Settings > Player**.
3. Under **Scripting Define Symbols**, add `VECTOR_TOOL_SPRITESHAPE`.
4. Click **Apply**. The SpriteShape output mode becomes available.

---

## 16. API Reference

### VectorShape (ScriptableObject)

The data container for shape points.

| Property / Method | Description |
|-------------------|-------------|
| `Points` | List of ShapePoint structs |
| `IsClosed` | Whether the shape is a closed polygon |
| `CurveResolution` | Bezier subdivision quality (2–100) |
| `PointCount` | Number of points |
| `GetPoint/SetPoint/AddPoint/InsertPoint/RemovePoint` | Point access & editing (min 2 points) |
| `SetPoints / SetClosed / SetResolution` | Bulk setters |
| `NotifyChanged()` / `OnShapeChanged` / `Version` | Change notification & version counter |

### ShapePoint (Struct)

| Field | Type | Description |
|-------|------|-------------|
| `position` | Vector2 | Position of the point |
| `inTangent` / `outTangent` | Vector2 | Bezier tangents (local offsets) |
| `mode` | PointMode | Corner, Smooth, or Symmetric |

### VectorShapeHub (MonoBehaviour)

The main component users interact with.

| Member | Description |
|--------|-------------|
| `Shape` / `OutputMode` / `Animatable` | Core settings (get/set) |
| `ActiveOutput` / `AnimatableComponent` | Current output / animatable component (read-only) |
| `SyncComponents()` / `SyncShapeToActive()` / `RebuildActive()` | Force sync / push shape / rebuild |
| `SvgParticleSystem` | The Particle System this hub + layers feed (set re-bakes emission) |
| `RebuildSvgParticles()` | Re-combine all contributors, balance, and wire the PS |
| `LoadSvg / LoadSvgFile / ReloadSvg` | Import an SVG (text, file, or remembered source) |
| `ClearSvgLayers()` / `RemoveSvgLayer / MoveSvgLayer / SetSvgLayerVisible` | Layered-shape management |
| `IsSvgHost / SvgLayers / SvgImported / CanReloadSvg` | Layered-shape state |
| `EditorRestoreEmissionBeforeSave()` / `EditorReapplyEmissionAfterSave()` | Emission save-guard (editor) |

### VectorShapeLine (key members)

| Member | Description |
|--------|-------------|
| `Color / UseGradient / ColorGradient / GradientLoop` | Colour (live apply) |
| `LineWidth / Tube3D / TubeSides / FaceCamera` | Geometry & alignment |
| `GlowEnabled / GlowBlendMode / GlowIntensity / GlowFalloff / GlowCoreBoost` | Glow |
| `GroundGlow* / CastLight*` | Floor spill & real lights |
| `DashEnabled / DashLength / DashGap / DashDensity / DashSoftCap / DashScrollSpeed` | Dash |
| `Noise* (Enabled/Amplitude/Wavelength/WaveSpeed/Phase/Random/Axis)` | Wave |
| `BakeMeshForParticles / ParticleMesh` | Particle baking |
| `LineConform / LineConformTarget / TryConformPoint / InvalidateConformCache` | Ground conform |
| `ConfigureAsPath() / PathConfigured / MarkersEnabled / PathTrajectory` | Path setup |
| `SetPath / SetPathLocal / ClearPath / SetTrajectoryTarget / TrajectoryLandingPoint` | Runtime paths |
| `RenderedPolylineLocal` | Final rendered polyline (local space) |

### VectorShapeRawImage / VectorShapeGraphic

| Member | Description |
|--------|-------------|
| `VectorShapeRawImage.TextureResolution` | int, clamps 32–1024, rebuilds (default 256) |
| `VectorShapeRawImage.ShapeColor` | Color, rebuilds (default white) |
| `VectorShapeGraphic.Shape` / `BoundsOffset` | Shape ref / centring offset (animation mode) |

### ShapePresets (Static Class)

`CreateRectangle(w,h)`, `CreateCircle(radius)`, `CreateRoundedRectangle(w,h,r)`, `CreatePolygon(sides,radius)`, `CreateStar(points,outer,inner)`.

---

## 17. Troubleshooting

### Shape appears very small

Click a shape preset, or **Reset Shape & Transform**, to restore a sensible default size.

### Particles aren't equal across shapes / a console warning appears

When several different shapes share one Particle System, each emits its full amount and the budget is balanced equally. If an **extreme** size/density disparity is involved, a one-time warning notes the balance is approximate — lower the densest shape's **Resolution** (or its size disparity) to make it exact. Also remember to set the Particle System's **Shape ▸ Type** to **Vertex** or **Edge** and leave its **Shape ▸ Mesh** empty.

### Particles are white instead of the shape colour

Make sure **Bake Mesh For Particles** is on; colour now bakes into the particle mesh and updates live. (Colour also drives the line/tube/glow hue directly.)

### Conform To Ground does nothing

It only drapes once a **Conform Target** is assigned. Set the target transform whose collider the line should follow.

### Graphic / Raw Image output on Canvas shows the wrong size

The GameObject must be under a **Canvas** — use **Wrap in a New Canvas** if prompted. Width/Height/Anchors are auto-managed; edit the shape in **Edit Shape** mode rather than the RectTransform fields.

### JobTempAlloc warnings in the Editor

These (`Internal: JobTempAlloc has allocations...`) are a known Unity Editor warning that appears when a Particle System is active. They don't affect runtime performance and don't appear in builds.

---

## 18. Support

For questions, bug reports, or feature requests, please contact us through the Unity Asset Store page or leave a review.

Thank you for using Vector Shape Tool!
