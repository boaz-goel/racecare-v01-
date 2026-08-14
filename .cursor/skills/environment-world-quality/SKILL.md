---
name: environment-world-quality
description: Reviews and builds racing environments for grounded placement, symmetric track edges, clean asset layout, sky/atmosphere, and readable framing. Use when placing scenery, building tracks, fixing floating props, or polishing world immersion.
---

# Environment World Quality

Checklist for believable, clean racing worlds (`docs/design-feel.md` — wild visuals, grounded logic).

## Placement & gravity
- Every scenery prop (trees, signs, barriers) must sit on **track or terrain** via raycast snap at build time.
- Runtime: `SceneryGroundAnchor` on props catches drift after physics loads.
- No floating colliders on decor — visuals only unless gameplay needs collision.

## Track symmetry
- Left/right shoulders, rumble, kerb walls, and wooden fences use **identical offsets** from centerline.
- Fence/guardrail segments follow **per-sample Up + Right** (banking), one segment per spline step.
- Barrier physics mirrors L/R with same width and height.

## Asset cleanliness
- Prefer few material variants; consistent scale bands (trees 0.9–1.4×, not 0.2–3×).
- Cartoony bulk: round crowns, saturated greens, thick trunks — readable at chase-cam distance.
- Hide duplicate/legacy track roots when building a new circuit.

## Framing & atmosphere
- Sky gradient + directional light tuned for track center.
- Car occupies ~15–25% screen height at speed (see `SpeedFeel` / chase camera).
- Rain/wind particles are cosmetic unless grip is wired server-side later.

## Difficulty communication
- Section markers show **difficulty grade** (1–5) at zone entry.
- CEI brake hints on **both** sides before tight corners.
- Long straights tagged for speed; hairpins tagged for braking tests.

## Performance
- Spacing > density for trees on straights; cluster more in forest bends only.
- Unified track collision mesh — avoid hundreds of road box colliders.
- StripOverlap ≥ 1.05 on lateral physics strips to prevent gaps.

## Definition of done
Track rebuild shows symmetric fences, grounded trees, sky/atmosphere, difficulty signs, and no visible float gap between props and ground at 60 fps target.
