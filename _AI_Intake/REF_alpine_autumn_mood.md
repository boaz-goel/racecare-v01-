# Intake reference — "Alpine Autumn" mood (external video still)

**Source:** frame from a Silver Coast music video (YouTube still, supplied by
Boaz 2026-07-26 as a look reference only — NOT an asset; nothing is imported
from it, so no license entry needed beyond this note).

**Target:** Tropicana Downhill (Race_TropicanaDownhill — the Ignition Cup
mountain finale). Candidate for a future standalone alpine venue if it works.

## The look, decomposed (for SceneMoodKit / SceneMoodProfile blending)

| Element | Reference reads as | Approx sampled hue |
|---|---|---|
| Rock faces / distance | Cold desaturated teal, misty falloff | #4A7E85 → #2E5B63 |
| Water (lake) | Deep teal-ink, near-black in shadow | #1E3F46 |
| Trees (accent) | Burnt-orange larches scattered through dark pine | #C96A2B / #E08A3C |
| Dark pines | Green-black, low saturation | #17251F |
| Sky / light | Pale cream haze at peaks, soft top light | #E9DFC8 |

**Grade character:** teal-and-orange complementary, crushed shadows but never
pure black (ART_DIRECTION §1.1), haze layers for depth, warm accents used
SPARSELY (10-20% of foliage, not a full-orange forest).

## Application rules (ART_DIRECTION law)

- Blend toward the LOCKED palette — map teal to the doc's cool neutrals and
  the larch orange toward Ignition Orange's warm family; do not introduce
  off-palette hues on meaning objects (orange stays environmental here, so
  keep it clearly duller than boost/CTA orange).
- Apply via SceneMoodProfile/SceneMoodKit values (fog color, ambient, sun
  tint, foliage tint variance) on Tropicana; NOT per-material hand edits.
- Verify with ART_DIRECTION §8 screenshot check (editor + phone) before save.
- If Boaz drops the actual PNG, put it in `_AI_Intake/images/` next to this
  note so the mood work has the pixel reference.
