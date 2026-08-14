# RaceQuest — VISUAL ASSET REQUEST (send to your image generator)

**How to use:** paste the STYLE BLOCK + one item's PROMPT into your generation
tool. Save with the EXACT filename, drop into the DROP PATH. Items marked
⚡AUTO-WIRE light up in the game the moment the file exists; 🔧 items I wire
within one session of arrival. Generate in any order — priority is A → D.

## GLOBAL STYLE BLOCK (prepend to every prompt)

> Cute toy-like mobile racing game style. Bold rounded shapes, thick clean
> silhouettes, glossy plastic finish, strong single light source. Palette:
> trophy gold #FFC752, kerb coral #FF5242, midnight plum #1A0F24, lagoon teal
> #22B8C8, beach sand #F2E3C2. No photorealism, no thin details, no text
> unless the item says so. PNG, transparent background unless the item says
> otherwise.

---

## PHASE A — UI & identity (biggest visible win)

| # | File | Size | Prompt (after style block) | Drop path | Wire |
|---|------|------|---------------------------|-----------|------|
| A1 | `icon_god_hades.png` | 512² | Round medallion coin, dark plum face, bold orange flame with gold inner tongue, small black obsidian spikes at base, 2 tiny cyan wisp dots, gold dashed laurel ring border. Menacing but cute. | Resources/UI | 🔧 track select + loading |
| A2 | `icon_god_aphrodite.png` | 512² | Round medallion, soft pink face, coral heart floating over three white cloud puffs, tiny petal dots, gold dashed laurel ring border. Dreamy, warm. | Resources/UI | 🔧 |
| A3 | `icon_god_zeus.png` | 512² | Round medallion, storm-blue face, bold gold lightning bolt over grey mountain crags, thin rain strokes, gold dashed laurel ring border. Epic, electric. | Resources/UI | 🔧 |
| A4 | `icon_flow_laurel.png` | 256² | Gold laurel wreath ring, OPEN at the top (incomplete circle), two leafy sprigs, clean thick silhouette. This is a meter icon — must read at 40px. | Resources/UI | 🔧 dashboard FLOW meter |
| A5 | `ui_panel_9slice.png` | 256², corners 64px | Rounded rectangle panel, deep plum #241430 face with 2px warm gold top edge highlight, soft inner shadow. Must be 9-slice safe: uniform edges, empty center. | Resources/UI | 🔧 replaces all HUD boxes |
| A6 | `ui_btn_primary.png` | 512×160 | Chunky rounded button, coral #FF5242 face, darker coral bottom bevel (pressed look ready), subtle top gloss. No text. | Resources/UI | 🔧 RACE / confirm buttons |
| A7 | `ui_btn_secondary.png` | 512×160 | Same shape as A6 but slate-blue #3A4A66 face. No text. | Resources/UI | 🔧 BACK / neutral buttons |
| A8 | `trophy_gold.png` `trophy_silver.png` `trophy_bronze.png` | 512² ×3 | Cute chunky racing trophy cup, big handles, star emblem, toy-glossy. One per metal. | Resources/UI | 🔧 results screen P1-P3 |
| A9 | `icon_tropicana.png` | 512² | Round medallion: tiny winding road descending from a green mountain to turquoise sea, one palm, gold dashed ring border. Postcard-cute. | Resources/UI | 🔧 track select |

## PHASE B — key art (menus, loading, store)

| # | File | Size | Prompt | Drop path | Wire |
|---|------|------|--------|-----------|------|
| B1 | `keyart_menu.png` | 1920×1080 | Hero shot: cute glossy race car (rounded hatchback, gold wheels) drifting on a mountain road at sunset, palms, sea below, big clouds. Composition leaves the LEFT third calm for menu buttons. | Resources/UI | 🔧 main-menu background |
| B2 | `loading_tropicana.png` | 1920×1080 | Wide painterly view: winding grey road from rainforest summit through drift bay to white-sand beach, stilt huts, turquoise sea, carnival flags. | Resources/UI | 🔧 loading screen |
| B3 | `loading_hades.png` | 1920×1080 | The underworld circuit: near-black basalt road descending into a glowing pit, lava rivers, giant black palms in a molten cracked lake, floating embers, dark purple sky. | Resources/UI | 🔧 |
| B4 | `loading_aphrodite.png` | 1920×1080 | Road floating on pink clouds, rolling sky-waves, marble columns, heart-topped gates, rose petals in the air, soft dawn light. | Resources/UI | 🔧 |
| B5 | `loading_zeus.png` | 1920×1080 | Road climbing Olympus between GIANT boulders and marble temples, storm sky, one huge lightning bolt, lava eruption glowing on the horizon. | Resources/UI | 🔧 |
| B6 | `app_icon_512.png` | 512², NO transparency | The wrap's icon design, final render: coral car front bursting from a gold sun on plum, red-white kerb strip at the bottom. Follow the wrap (v3 §02) exactly. | store asset folder | manual (Play listing) |
| B7 | `feature_graphic.png` | 1024×500, NO transparency | Follow wrap §05 feature mock: RACEQUEST gold wordmark left, car on sweeping road, mountains + sun right. TEXT ALLOWED: "RACEQUEST". | store asset folder | manual |

## PHASE C — world textures (tileable, they replace procedural ones)

All: 1024², SEAMLESS TILE, no transparency, subtle contrast (they multiply under colors).

| # | File | Prompt | Wire |
|---|------|--------|------|
| C1 | `tex_asphalt_worn.png` | Seamless worn asphalt from above: fine grain, faint cracks, oil stains, tire polish lanes. Grey-neutral, low contrast. | 🔧 replaces AsphaltGrunge |
| C2 | `tex_sand_soft.png` | Seamless wind-rippled beach sand from above, gentle dune ripples, warm neutral. | 🔧 Tropicana ground |
| C3 | `tex_lava_crust.png` | Seamless cooled lava crust: black plates with THIN glowing orange cracks between them. | 🔧 Hades lake/rivers |
| C4 | `tex_marble.png` | Seamless white marble, soft grey veins, low contrast. | 🔧 Zeus temples/walls |
| C5 | `tex_cloud_puff.png` | Seamless cotton-cloud surface, soft pink-white lumps. | 🔧 Aphrodite ground |
| C6-11 | `ad_lagoon.png` `ad_solcola.png` `ad_banana.png` `ad_kerbking.png` `ad_volt.png` `ad_league.png` | 512×192 each, sponsor boards WITH TEXT: "LAGOON TYRES" (teal/white tire ring), "SOL COLA" (gold/coral wave), "BANANA GARAGE" (green/yellow crescent), "KERB KING" (red/white checker), "VOLT" (plum/gold bolt), "RQ LEAGUE" (white/coral slash). Bold arcade lettering, thick border. | 🔧 replaces icon-only wall ads |

## PHASE D — VFX sprites & extras (later polish)

| # | File | Size | Prompt | Wire |
|---|------|------|--------|------|
| D1 | `fx_petal.png` | 128² | Single rose petal, soft coral-pink, slight curl, transparent. | 🔧 Aphrodite rain |
| D2 | `fx_ember.png` | 128² | Tiny glowing ember spark, orange core white-hot center, transparent. | 🔧 Hades/Zeus motes |
| D3 | `fx_rainstreak.png` | 64×256 | Thin vertical rain streak, blue-white, fades at both ends. | 🔧 Zeus storm |
| D4 | `fx_bolt.png` | 256×1024 | Stylized jagged lightning bolt, white core gold rim, transparent. | 🔧 Zeus sky bolts |
| D5 | `fx_confetti_sheet.png` | 512² (4×4 grid) | 16 confetti pieces, palette colors, flat shapes. | 🔧 finish celebration |
| D6 | `driver_face_sheet.png` | 1024² (3×3) | 9 cute round helmet-and-goggles driver portraits, varied colors/expressions, one per car personality. | 🔧 leaderboard avatars |

**Rule of thumb for everything:** if it looks like a toy you'd want to bite, it's right.
