# SKILL: Theme Worlds — themed tracks, asset banks & picturesque villages

The charter for RaceQuest's Theme Engine: given a THEME, produce a complete, cute,
coherent world — palette, sky, materials, props, villages, obstacles, particles —
on verified track geometry. First series shipped: GREEK MYTHOLOGY (menus 43-45).
Next candidates: 12 MONTHS (one track per month), WEATHER (storm/snow/heatwave/fog).

## The contract (what "done" means per theme)

Every theme MUST deliver all 10 items. Nothing ships half-themed:

1. **Palette** — road, kerb pair, wall, ground, grass. Derived from 2-3 anchor colors.
2. **Sky** — `CartoonSkyEnvironment.SetPalette(...)`: tint, horizon, atmosphere, 3 ambients.
   (Palette lives ON the component, so Play-mode restarts keep it.)
3. **Fog** — color matched to the sky horizon; distance sets the mood
   (Hades 60-900 = claustrophobic; open worlds 300-2600).
4. **Sun** — color, intensity, angle. This is 50% of the mood for free.
5. **Horizon** — two mountain rings (near saturated / far hazier), themed silhouettes
   via `MountainMesh(seed, r, h, shape)`: 0=dome, 1=peak, 2=twin.
6. **Prop field** — `ScatterField(...)`: ~90-110 themed props with ≥55m track clearance,
   ground-snapped, NEVER floating (skip when no raycast hit).
7. **Villages** — 3 picturesque hamlets (5-8 houses: cube + MountainMesh(shape 1) roof +
   one warm unlit window), theme wall palette, at lap fracs ~0.14/0.46/0.82, alternating sides.
8. **Obstacles** — 6 "pinch gates" at ±8m lateral: themed pillars with Barrier-profile
   colliders. Center 16m stays clear (bots unaffected); the wide line threads the needle.
9. **Ambient FX** — `ThemeAmbientFx`: Embers / Petals / Lightning (or extend the enum).
   Particles = Sprites/Default + vertex color, ALWAYS (survives APK stripping).
10. **Elevation identity** — each theme gets its own profile on the marker system
    (Hades = descend into the pit; Zeus = climb to the summit; Aphrodite = sky-waves).

## Hard rules (learned the expensive way)

- **Layout geometry is sacred.** New layouts must pass the offline simulator first
  (scratch script pattern: turtle → closure smear → min-separation check).
  Thresholds: closure error < 5% of lap, min self-separation > 60m (>110m if a
  runoff bulge rides that section). Until a new layout is verified, reuse the
  proven skeleton with K-scale + mirror — identical guarantees, different feel.
- **Barrier profile on every obstacle** (`TrackSurfaceProfile.SurfaceKind.Barrier`):
  handling ignores it (no speed-cap theft, no ground-normal pollution) and
  SnapToGround refuses to perch cars on it.
- **No synth audio, ever.** Sound = Resources slots + graceful silence.
- **Recolor by renderer NAME** (`Stripes_Red`, `Stripes_White`, `Rail_`, `Fence_Wall`,
  `Road`, `DriftGround`, `Grass`) — and always skip names containing `Ad`
  (sponsor boards keep brand colors).
- **Every scatter respects clearance from the racing line** and ground-snaps.
- Reuse `AsphaltGrunge.png` for worn roads; skip grunge for dreamy themes.

## Style capture recipe (Boaz: "copy the design parameters of a cool style")

To clone a look from a reference image: extract (a) 3 anchor colors → derive the
10-color palette, (b) silhouette language (round vs spiky → MountainMesh shape mix
and prop shapes), (c) material feel (smoothness: dreamy 0.3-0.4, dusty 0.05-0.15),
(d) air (fog distance + particle type). Fill the ThemeSpec, run the contract.

## Shipped themes (reference implementations in MythTrackBuilders.cs)

| Theme | Layout | Elevation | Signature |
|---|---|---|---|
| HADES 43 | K=1.0 mirrored | dive to -23m pit | obsidian spires, lava pools, ghost village, ember-souls |
| APHRODITE 44 | K=1.15 | flat 30m + sine waves | floating clouds, marble columns, heart gates, rose petals |
| ZEUS 45 | K=1.25 mirrored | climb to 165m, 13% dive home | GIANT boulders, temples, storm light, sky bolts |

## Backlog ideas (pre-approved directions)

- 12 MONTHS: Jan=snow+lights, Mar=bloom, Jul=beach carnival (Tropicana IS July),
  Oct=pumpkin dusk, Dec=candy winter night…
- WEATHER: each track one condition — grip/visibility as the challenge knob.
- Per-theme obstacle POWERS (moving obstacles, wind zones) — needs a runtime
  mover script with Barrier profile; keep bots' center lane clear.
