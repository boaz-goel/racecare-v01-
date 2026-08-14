RaceQuest — ASSET DROP FOLDER
=============================

Drop generated 2D assets HERE. I (Claude) pick them up, import, palette-check,
and move each to its final path, then wire it into the game.

RULES (from SPECS/ASSET_PRODUCTION_CHECKLIST.md):
  • PNG-32 (RGBA), sRGB, transparent background
  • EXACT filename from the checklist "file" column (lowercase-kebab)
  • Author at the listed canvas size (or 2x bigger — never smaller/upscaled)
  • One asset per file; multi-state assets use the __state suffix
    e.g. btn_toggle__idle.png / btn_toggle__active.png

You never set import settings — just drop the PNGs. Tell me the batch is in
and I'll wire it and tick it off in the checklist.
