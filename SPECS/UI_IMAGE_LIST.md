# RACEQUEST UI IMAGE KIT — 15 designs, one visual language
Generate with Gemini / any image AI. Drop finished PNGs into
`Assets/_Project/Resources/UI/` with the EXACT filename (lowercase).

## 🎨 THE STYLE BLOCK — paste this at the START of every prompt
> Cute arcade racing game UI asset, sunset palette: warm gold #FFC752 and hot
> coral #FF5242 accents on deep dusk-plum #1A0F24, chunky rounded cartoon
> shapes, thick dark outlines, subtle glossy top highlight, flat cel shading,
> clean vector look, no photorealism, no gradients banding, transparent
> background, no text unless specified.

Consistency rules: same outline thickness in every image; light always from
top-left; corners always rounded; one accent color per element (gold = normal,
coral = action/danger).

## AUTO-WIRED TODAY (the game detects these 3 instantly)
| # | Filename | Size | Prompt (after the style block) |
|---|----------|------|-------------------------------|
| 1 | `rq_logo.png` | 1024×256 | "RACEQUEST" logo wordmark, bold chunky italic letters leaning forward with speed, gold fill with coral outline and plum drop shadow |
| 2 | `rq_button.png` | 512×192 | blank rounded-rectangle button, gold face, darker bottom edge for 3D pressed depth, glossy top highlight, no text |
| 3 | `rq_panel.png` | 512×512 | blank rounded-rectangle panel, dusk-plum glassy face, warm gold rim light on the top edge, no text |

## READY FOR WIRING (make them — I wire each as it lands)
| # | Filename | Size | Prompt (after the style block) |
|---|----------|------|-------------------------------|
| 4 | `rq_button_danger.png` | 512×192 | blank rounded-rectangle button, hot coral face, darker bottom edge, glossy top highlight, no text |
| 5 | `rq_icon_settings.png` | 256×256 | single chunky gear icon, gold with dark outline |
| 6 | `rq_icon_garage.png` | 256×256 | single wrench crossed over a tiny cartoon car silhouette icon, gold with dark outline |
| 7 | `rq_icon_trophy.png` | 256×256 | single chunky winner trophy cup icon, gold with coral ribbon, dark outline |
| 8 | `rq_icon_camera.png` | 256×256 | single chunky video-camera icon, gold with dark outline |
| 9 | `rq_icon_tilt.png` | 256×256 | smartphone tilted 30 degrees with two curved motion arrows, gold with dark outline |
| 10 | `rq_badge_p1.png` | 512×512 | circular badge, "P1" in huge chunky numerals, gold laurel wreath around it, coral ribbon at the bottom, plum center |
| 11 | `rq_flag_finish.png` | 512×512 | waving checkered flag emblem on a short pole, cartoon wave motion, black-and-cream checkers with gold pole, dark outline |
| 12 | `rq_gauge_face.png` | 512×512 | circular speedometer dial face: plum disc, gold tick marks around the rim from lower-left sweeping to lower-right, small coral zone at the end, empty center, no needle, no numbers |
| 13 | `rq_frame_card.png` | 768×512 | ornate rounded card frame for a vehicle spec sheet, plum face with gold corner accents and a header strip, empty inside |
| 14 | `rq_bg_menu.png` | 1920×1080 (opaque) | wide illustration: cartoon race track curving through GIANT trees at golden-hour sunset, tiny red race car with dust trail, big sky with warm clouds, composition keeps the CENTER third calm for menu buttons |
| 15 | `rq_loading.png` | 1920×1080 (opaque) | minimal loading screen: dark plum background, bottom-right cartoon race car silhouette in gold with coral speed lines, lots of empty space |

## STORE PACK (upload to Google Play directly, not into Unity)
| Filename | Size | Prompt |
|---|---|---|
| `store_icon.png` | 512×512 | app icon: cartoon race car front 3/4 view with huge wheels and white ball driver head, sunset gold sky, thick outlines, fills the frame, no text |
| `store_feature.png` | 1024×500 | banner: cartoon race cars drifting between giant trees at sunset, speed lines and dust, left third calm for logo overlay |

## Tips for one-shot consistency
- Generate #1-#3 first, then ATTACH one of them as a reference image when
  generating the rest ("match this exact style") — Gemini/DALL-E keep the
  language much better with a visual anchor.
- If a result comes out glossy/3D-realistic, add: "flat 2D game asset, sticker style".
- Icons (#5-#9): generate all five in ONE prompt as a sheet if the tool
  supports it ("five icons in a row: gear, wrench+car, trophy, camera, tilted
  phone"), then crop — guarantees identical style.

---

## GODS EDITION — Olympus Season icon set (added 2026-07-06)

Vector reference designs live in the product wrap (v3, section 01). Generate PNGs
with the standard style block (gold #FFC752 / coral #FF5242 / plum #1A0F24) and
drop into `Assets/_Project/Resources/UI/`. Round medallions, gold dashed laurel
ring border on all four.

16. **icon_god_hades.png** (512×512, transparent) — dark plum medallion, orange
    flame center with gold inner tongue, black obsidian spikes at the base,
    tiny cyan soul-wisp dots. Mood: menacing but cute.
17. **icon_god_aphrodite.png** (512×512, transparent) — soft pink medallion,
    coral heart floating over three white cloud puffs, rose-petal dots. Mood:
    dreamy, warm.
18. **icon_god_zeus.png** (512×512, transparent) — storm-blue medallion, bold
    gold lightning bolt over grey crags, thin rain strokes. Mood: epic, electric.
19. **icon_flow_laurel.png** (256×256, transparent) — gold laurel ring, open at
    the top (the FLOW meter icon: the ring "closes" as flow builds). Two leaf
    sprigs, clean silhouette.

Wire-on-arrival: track-select cards (43/44/45), loading screens, league badges,
and the FLOW meter on the dashboard.
