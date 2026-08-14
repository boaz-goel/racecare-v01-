# RaceQuest — 2D Asset Production Checklist
**The generate → drop → implement contract.** You generate each asset to the exact spec below; drop the folder; I import, palette-check, and wire it into the named place in code. Companion to `SPECS/VISUAL_ASSET_MANIFEST.json` (same palette; this file is the human-followable, prioritized version).

> **PALETTE UPDATE (2026-07-09):** the UI/HUD chrome moved to a mature **black + red** language (`RacingHudTheme.cs`) — near-black panels, two reds (structural + action), off-white text. Per-track world palettes (Aphrodite pink, Tropicana turquoise, etc.) are unaffected. If you're generating P0/P1 UI assets below, use black+red, not the old gold/coral/plum table.
>
> **FONT NEEDED:** the only font asset in the project (`rq_font.ttf`, Titan One — bubbly/rounded) reads too playful for the new mature language; it's currently disabled (falls back to system default). **Please generate/source ONE bold, condensed, mature display font** (think: a real racing HUD — sharp, geometric, no rounded bubble letterforms) and drop it as `Assets/_Project/Resources/UI/rq_font_v2.ttf` — I'll wire it back in immediately.

---

## 0 · HANDOFF PROTOCOL (read once)

**Drop folder:** put every generated file in `Assets/_Project/Art/Incoming/`.
I move each to its final path, set import settings, and wire it. You never touch import settings.

**File rules — non-negotiable so slicing is deterministic:**
- **Format:** PNG-32 (RGBA), **sRGB**, **transparent background** (no baked-in panel unless the spec says "opaque").
- **Exact filename** from the "file" column — lowercase-kebab, no spaces, no version suffixes.
- **Author at the listed canvas size.** Never upscale. If unsure, author **bigger** (2× the listed size) — I downscale cleanly, I can't invent detail.
- **Trim to the canvas** — the art fills the stated box; padding only where the spec gives a "safe margin."
- **One asset per file.** Icon sets = one file each, not a sheet (unless "sheet" is stated).
- **9-slice frames:** keep corners inside the corner-radius; leave the middle 40% flat so it stretches. I'll mark the slice borders on import.

**States:** when a spec lists states (idle / active / full), deliver them as **separate files** with the `__state` suffix, e.g. `btn_toggle__idle.png`, `btn_toggle__active.png`.

**Palette lock (master):**
| name | hex | use |
|---|---|---|
| trophy_gold | `#FFC752` | hero accent, energy/nitro, rewards |
| kerb_coral | `#FF5242` | primary action, danger, brake, speed class |
| lagoon_teal | `#22B8C8` | info, grip class, water, cool accent |
| beach_sand | `#F2E3C2` | light text on dark, sand |
| midnight_plum | `#1A0F24` | panel ground / darkest shadow |
| plum_panel | `#241430` | raised panel face |
| plum_line | `#3A2450` | borders / dividers |
| slate_blue | `#3A4A66` | neutral / secondary buttons |
| ink | `#0D0714` | rims, true-black stand-in |
| good_green | `#3FB966` | throttle / go / confirm |

**Style:** flat with one soft inner shadow + a 2–3px darker outline (toon), chunky rounded corners, no gradients steeper than 2 stops, no photographic texture. Everything reads at thumb size on a phone.

---

## BATCH P0 — The Remote + core HUD  *(make these first — highest impact, most visible)*
These replace the plain white rectangles the HUD draws today (`MobileTouchDriveHud.cs`). Final path: `Assets/_Project/Resources/UI/` (so I can load them at runtime).

| # | file | asset | canvas px | 9-slice | colors | notes / where it goes |
|---|---|---|---|---|---|---|
| P0-1 | `remote_track.png` | The Remote bar frame (empty track) | 240 × 820 | yes (ends) | plum_panel face, plum_line rim, ink outline | the vertical channel the thumb slides in; hollow center so fills show through |
| P0-2 | `remote_fill_throttle.png` | Throttle fill (upward glow) | 210 × 360 | yes (vert) | good_green → bright green top | drawn from the middle line UP; I tile/stretch it |
| P0-3 | `remote_fill_brake.png` | Brake fill (downward glow) | 210 × 360 | yes (vert) | kerb_coral, hotter at bottom | drawn from middle line DOWN |
| P0-4 | `remote_midline.png` | The solid middle "coast" line | 240 × 24 | no | beach_sand bar, ink edge | the neutral anchor line across the bar |
| P0-5 | `remote_nitro_ready.png` | Nitro cap — ARMED | 240 × 130 | no | trophy_gold, white-hot core, radial glow | top zone when battery full; should look "pushable" |
| P0-6 | `remote_nitro_locked.png` | Nitro cap — LOCKED | 240 × 130 | no | slate_blue desaturated, 40% opacity | greyed/unreachable when not full |
| P0-7 | `remote_thumb.png` | Thumb knob | 150 × 150 | no | beach_sand, ink rim, soft drop shadow | the grabber that follows the thumb |
| P0-8 | `steer_wheel.png` | Steering wheel (WHEEL mode) | 520 × 520 | no | ink rim, slate spokes, coral top-marker | rotates with input; top marker must read rotation |
| P0-9 | `steer_zone.png` | Steer/drift zone frame (BAR mode) | 760 × 520 | yes | plum_panel, plum_line, gold lift-line | left-thumb pad; faint center notch |
| P0-10 | `btn_toggle__idle.png` | Toggle button (AUTO/CAM/STEER/CTRL) idle | 300 × 150 | yes | slate_blue face, plum_line rim | the top-right control column |
| P0-11 | `btn_toggle__active.png` | Toggle button active | 300 × 150 | yes | lagoon_teal face, white rim | lit state of the same button |
| P0-12 | `icon_energy.png` | Energy/battery bolt icon | 160 × 160 | no | trophy_gold bolt, ink outline | sits on nitro cap + energy readouts |
| P0-13 | `icon_reverse.png` | Reverse "R" glyph | 120 × 120 | no | beach_sand on transparent | shown at Remote bottom |

---

## BATCH P1 — HUD readouts + menu chrome  *(second)*
Final path: `Assets/_Project/Resources/UI/`.

| # | file | asset | canvas px | 9-slice | colors | notes |
|---|---|---|---|---|---|---|
| P1-1 | `badge_speed.png` | Speed readout frame | 420 × 200 | yes | plum_panel, gold rim | holds the big km/h number |
| P1-2 | `badge_lap.png` | Lap counter frame | 360 × 160 | yes | plum_panel, teal rim | "LAP 2/3" |
| P1-3 | `badge_position.png` | Race position pill | 200 × 200 | no | gold (P1) variant + slate variant | "P1"… deliver `__gold` and `__slate` |
| P1-4 | `minimap_ring.png` | Minimap frame ring | 420 × 420 | no | plum_panel bg, plum_line ring | track outline drawn inside by code |
| P1-5 | `minimap_dot_player.png` | Player dot | 48 × 48 | no | trophy_gold | — |
| P1-6 | `minimap_dot_bot.png` | Bot dot | 48 × 48 | no | slate_blue | — |
| P1-7 | `btn_primary__idle.png` | RACE! / primary button | 560 × 200 | yes | kerb_coral, white text-safe area | main menu + garage |
| P1-8 | `btn_primary__press.png` | pressed state | 560 × 200 | yes | darker coral, inset | — |
| P1-9 | `btn_mode_freeride.png` | Mode toggle — FREE RIDE | 480 × 170 | yes | good_green | garage mode switch |
| P1-10 | `btn_mode_racebots.png` | Mode toggle — RACE BOTS | 480 × 170 | yes | trophy_gold on plum | garage mode switch |
| P1-11 | `arrow_carselect.png` | Garage car-select arrow | 140 × 200 | no | beach_sand, ink rim | deliver one; I mirror for the other side |
| P1-12 | `panel_generic.png` | Generic rounded panel | 600 × 400 | yes | plum_panel, plum_line | results screen, dialogs |

---

## BATCH P2 — World signage, car decals, VFX  *(third)*

**World signage** — final path `Assets/_Project/Art/Textures/Signage/`:
| # | file | asset | canvas px | colors | notes |
|---|---|---|---|---|---|
| P2-1 | `sponsor_board_a.png` | Trackside sponsor board (gods brand) | 1024 × 512 | gold/plum/teal | 3–4 variants `_a.._d`; opaque OK |
| P2-2 | `brake_board_3.png` | Braking board "3" | 512 × 512 | kerb_coral, white stripes | also `_2`, `_1` |
| P2-3 | `flag_checker.png` | Checkered flag panel | 512 × 512 | ink/beach_sand | tiles; used on gantry |

**Car decals** (transparent, sit on the body) — final path `Assets/_Project/Art/Textures/Decals/`:
| # | file | asset | canvas px | colors | notes |
|---|---|---|---|---|---|
| P2-4 | `decal_number_roundel.png` | Race number roundel | 512 × 512 | beach_sand disc, ink number | I recolor per car |
| P2-5 | `decal_stripe_side.png` | Side stripe / livery | 1024 × 256 | per world palette | mirrors L/R |
| P2-6 | `light_head.png` / `light_tail.png` | Head/tail light glow | 256 × 256 | sand / coral | additive glow sprites |

**VFX sprites** (additive) — final path `Assets/_Project/Resources/VFX/`:
| # | file | asset | canvas px | colors | notes |
|---|---|---|---|---|---|
| P2-7 | `vfx_smoke_puff.png` | Drift smoke puff | 256 × 256 | soft white→transparent | small — smoke is feedback, never blocks view (§6) |
| P2-8 | `vfx_spark.png` | Kerb/contact spark | 128 × 128 | gold→white | — |
| P2-9 | `vfx_nitro_flame.png` | Nitro exhaust flame | 256 × 384 | teal→gold→white | plays during energy burst |
| P2-10 | `vfx_speedline.png` | Screen-edge speed line | 512 × 64 | white, feathered ends | 270–300 km/h speed feel (§3) |

---

## Suggested generation order
1. **P0-1 → P0-7** (the Remote) — this is the hero control and the ugliest placeholder right now.
2. **P0-8 → P0-13** (steer + toggles + icons).
3. **P1** (readouts + menu).
4. **P2** (world + decals + VFX).

Drop what you finish in `Assets/_Project/Art/Incoming/` whenever a batch is ready — I'll wire each batch as it lands and check every color against the lock table before it goes in. When a file's implemented I'll tick it here.
