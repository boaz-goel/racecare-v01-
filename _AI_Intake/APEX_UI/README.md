# APEX UI — canonical reference kit

Reference material for the **APEX** art direction (see `ART_DIRECTION.md`, established
2026-07-30). This folder is intake/reference — it lives OUTSIDE `Assets/` on purpose so
Unity doesn't try to import the raw `.svg`/`.html`. Trace/rebuild these into real
`UI_` sprites (§5, §6) before they go in-game; nothing ships raw (§7).

## Files

- `racing_ui_kit_apex.svg` — the canonical UI sprite sheet: buttons, telemetry stat bars,
  speedometer, DRS/boost meter, currency, icons, victory plate. All colors come from the
  APEX palette in `ART_DIRECTION.md §1.1`.
- `apex_ui_motion.html` — interactive motion prototype. Open in a browser to feel the
  exact timings that §5 now codifies: hover fill snap ≤160ms, click lime-wipe, and the
  200ms / 40ms-stagger menu snap between screens.

## Palette (APEX)

| Name | Hex | Meaning |
|---|---|---|
| Plum Carbon | `#14101F` | background / night |
| Panel Indigo | `#231A38` | panels / surfaces |
| Electric Violet | `#8A5CFF` | interactive / focus |
| Xenon White | `#F5F0FF` | text / highlight |
| Ignition Magenta | `#FF1F6B` | speed / GO (burn) |
| Afterburn Amber | `#FF8A00` | speed / boost (burn) |
| Redline Lime | `#C6FF3D` | live / positive / finish |

The Magenta→Amber "speed burn" gradient is the brand. Reskin any sprite by remapping to
these hexes; keep the accent budget ≤10% of frame (§1.1).
