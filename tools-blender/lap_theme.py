"""Themed landscape generation around a composed lap.

Runs inside Blender. Deterministic given (theme, seed) — the local LLM only
picks the theme name and knobs; all geometry math lives here.

Colors come from ART_DIRECTION.md's locked palette (hex -> linear RGB):
  Asphalt Indigo #46425A  roads / dark structures
  Dune Sand      #D9B380  terrain / light structures
  Horizon Teal   #2EC4B6  water / trackside trim
  Sunset Peach   #FFB86B  warm highlights
  off-white      #FFF6E9  snow / brightest highlight (never pure white)
  near-black     #211E2B  outlines / deepest shadow (never pure black)
  Red            #E63946  danger — lava / ember accents only (hazard hue)
  Signal Cyan    #35E0FF  checkpoint gates ONLY (meaning hue)
"""
import math
import random

import bpy
import bmesh
from mathutils import noise, Vector, Matrix


def hex_to_linear(h):
    h = h.lstrip("#")
    return tuple((int(h[i:i + 2], 16) / 255.0) ** 2.2 for i in (0, 2, 4))


PALETTE = {
    "indigo": hex_to_linear("46425A"),
    "sand": hex_to_linear("D9B380"),
    "teal": hex_to_linear("2EC4B6"),
    "peach": hex_to_linear("FFB86B"),
    "snow": hex_to_linear("FFF6E9"),
    "dark": hex_to_linear("211E2B"),
    "red": hex_to_linear("E63946"),
    "cyan": hex_to_linear("35E0FF"),  # Signal Cyan — checkpoint gates ONLY (meaning hue)
}

# ── PER-WORLD PALETTES (Boaz's call, 2026-08-06) ──────────────────────────────────
# Every theme above this line was built from `_mix()` of the same seven crayons, which
# is the mechanical reason no world had its own identity — they were siblings, not
# places. ART_DIRECTION §1.1 now grants each world its own hue set; what stays locked
# and RESERVED is the meaning hues (ART_DIRECTION §1.2), because a world painted in
# boost-amber makes the boost itself unreadable:
#
#     #FF1F6B magenta · #FF8A00 amber · #C6FF3D lime · #8A5CFF violet · #35E0FF cyan
#
# APEX VALUE discipline still applies to every world: protect the dark, keep a real
# value range, never let sky and ground land on the same brightness (§3.1).
WORLD = {
    "pirate_shore": {
        # The shared palette contains no green at all — `teal` is a blue-green, which
        # is why a tropical island read as "beige and cyan" instead of an island.
        "sand_bright": hex_to_linear("EFE0BC"),   # dry beach above the tide line
        "sand_wet":    hex_to_linear("C2A67C"),   # darker band where the sea reaches
        "shallow":     hex_to_linear("4FE3D0"),   # turquoise over pale sand
        "deep":        hex_to_linear("116E7E"),   # the drop-off — the dark that anchors it
        "canopy":      hex_to_linear("1E5B3C"),   # deep jungle green
        "foliage":     hex_to_linear("2F8A52"),   # lit mid-green, the layer that reads
        "headland":    hex_to_linear("4A3F45"),   # warm volcanic stone, not neutral grey
        "driftwood":   hex_to_linear("6B4A32"),   # wrecks, palms, jetty timber
        "haze":        hex_to_linear("FFC89A"),   # horizon warmth (desaturated — not amber)
        "zenith":      hex_to_linear("1B5E7A"),   # deep sky, the top of the value range
    },
    # ── FROM BOAZ'S REFERENCE PAINTING (2026-08-06) ───────────────────────────────
    # Read off the reference by eye, then grouped the way the painting groups: FIVE hue
    # families and nothing else — deep blue, turquoise, gold, green, near-black navy.
    # Every other colour in that image is a VALUE of one of these five, which is exactly
    # why it reads as complete without carrying any detail in the sky or the water.
    "wild_shore": {
        # the dark frame — the single most important colour in the reference. It is what
        # makes everything else look bright, and our worlds have never had one.
        "frame_dark":  hex_to_linear("14202E"),
        "rock_dark":   hex_to_linear("2C3040"),

        # water, shallow -> deep. The shallow band is the most saturated note in the
        # picture AND the smallest — that ratio is the point, not the hue.
        "foam":        hex_to_linear("BFEDE4"),
        "shallow":     hex_to_linear("5FD8CE"),
        "mid_sea":     hex_to_linear("2196B4"),
        "deep_sea":    hex_to_linear("14618F"),

        # the only warm hue in a cold picture, and it covers ~15% of frame
        "sand":        hex_to_linear("E8B860"),
        "sand_pale":   hex_to_linear("F2D699"),

        "canopy":      hex_to_linear("2B4A32"),   # the dense mass
        "foliage":     hex_to_linear("6E8C46"),   # sunlit fronds on top of it
        "trunk":       hex_to_linear("5A4436"),

        "haze":        hex_to_linear("CFEAF2"),   # pale horizon — the mountains dissolve
        "zenith":      hex_to_linear("1E7BC8"),   # saturated blue closing the top
        "cloud":       hex_to_linear("F2FAFD"),
    },
    # ── FROM BOAZ'S DIORAMA REFERENCE (2026-08-06, the second one) ────────────────
    # A completely different target from the painting above, and a much CHEAPER one:
    # flat saturated colour, no texture, no fine detail, strong value separation. The
    # whole look is carried by four decisions — candy saturation, a lime-green flat top,
    # terracotta on everything steep, and a hard white foam ring where land meets sea.
    #
    # The terracotta/lime split is not a height band. It is SLOPE — flat is grass, steep
    # is exposed cliff — which is exactly the rule Boaz picked for the ground mosaic, so
    # this reference and that decision are the same mechanism seen twice.
    "toon_isle": {
        "sea_shallow": hex_to_linear("35C8DC"),
        "sea_mid":     hex_to_linear("17A6C9"),
        "sea_deep":    hex_to_linear("0E7FA8"),
        "foam":        hex_to_linear("EAF9FD"),

        "grass":       hex_to_linear("8FD32E"),   # acid lime, the signature colour
        "grass_deep":  hex_to_linear("63A81F"),   # shaded slopes of the same green
        "cliff":       hex_to_linear("C97A45"),   # terracotta — every steep face
        "cliff_deep":  hex_to_linear("9E5A32"),

        "stone":       hex_to_linear("B4AAA2"),   # pale grey-tan mountain rock
        "snow":        hex_to_linear("FBFDFF"),
        "pebble":      hex_to_linear("E8E4DC"),

        "tree_dark":   hex_to_linear("2E7D46"),   # simple cone pines, two greens only
        "tree_lit":    hex_to_linear("49A85C"),
        "trunk":       hex_to_linear("6B4630"),

        "haze":        hex_to_linear("8FE0EE"),   # the sky is the sea's colour, lighter
        "zenith":      hex_to_linear("0EA5D8"),
    },
}

W_ = WORLD["wild_shore"]   # shorthand used by the theme below
T_ = WORLD["toon_isle"]


def _mix(a, b, t):
    return tuple(a[i] * (1 - t) + b[i] * t for i in range(3))


def chamfer(bm, before, percent=5.0, segments=1):
    """Break the edges of every face created since `before`.

    A CHAMFER, not a rounding. ART_DIRECTION §1 asks for angular shapes built from
    "chamfers, parallelograms, chevrons" and forbids "soft rounded blobs" — so this
    catches a highlight along each edge and leaves the silhouette hard.

    WHY IT EXISTS (Boaz 2026-08-06, "everything looks very simple"): before this,
    `grep -i bevel tools-blender/*.py` returned nothing at all. Every prop in every
    world was a raw `create_cube` / `create_cone` with perfect 90° edges, and a
    perfect edge catches no light — which is what makes a generated prop read as a
    placeholder regardless of the colour painted on it. This was not on the §4 look
    pass (L0–L8), which covers terrain and light but never the props themselves.

    COST: a 1-segment chamfer turns a 6-face cube into 26. Callers gate it on size so
    the hundreds of small scattered items stay cheap — TERRAIN §2 budgets, and Flora
    is already at ~92 k faces (§4.2).
    """
    bm.faces.ensure_lookup_table()
    edges = {e for i in range(before, len(bm.faces)) for e in bm.faces[i].edges}
    if not edges:
        return
    bmesh.ops.bevel(bm, geom=list(edges), offset=percent, offset_type="PERCENT",
                    segments=segments, profile=0.5, affect="EDGES", clamp_overlap=True)


THEMES = {
    "snow_mountain": {
        "ground": _mix(PALETTE["indigo"], PALETTE["snow"], 0.5),  # cold pale grey
        "high": PALETTE["snow"],
        "low": None,
        "rock": _mix(PALETTE["indigo"], PALETTE["dark"], 0.5),
        "rock_cap": PALETTE["snow"],
        "peak_amp": 450.0,
        "base_amp": 10.0,
        "bias": 0.36,
        "ridged": False,
        "snowline": 14.0,
        "water_level": None,
        "rock_count": 46,
        "rock_size": (18.0, 75.0),
        "rock_stretch": 1.0,
        "sky": _mix(PALETTE["snow"], PALETTE["teal"], 0.55),
        "flora": {
            "tree_kind": "pine", "trees": 90,
            "trunk": _mix(PALETTE["dark"], PALETTE["sand"], 0.3),
            "canopy": _mix(PALETTE["teal"], PALETTE["dark"], 0.55),
            "bushes": 40, "bush": _mix(PALETTE["teal"], PALETTE["snow"], 0.45),
            "grass": 0, "grass_col": None,
            "statues": 7, "statue_kind": "monolith",
            "statue": _mix(PALETTE["indigo"], PALETTE["snow"], 0.6),
            "statue_accent": None,
        },
    },
    "pirate_shore": {
        # HYBRID PALETTE (Boaz 2026-08-05): tropical hues, APEX values. The first
        # flagship render was one pale beige at bright=1.000 with no dark anywhere —
        # "protect the dark" (ART_DIRECTION §1.1) applies to worlds too, and a sky
        # the same value as the sand erases the horizon (§3.1).
        #
        # The trick that buys the whole brief for free: `snowline` is just a height
        # threshold for the `high` material, so dropping it to 11 m and painting
        # `high` deep jungle green gives WHITE SAND AT THE SHORE and THICK GREEN
        # INLAND from the existing machinery — no new code.
        "ground": WORLD["pirate_shore"]["sand_bright"],          # dry beach sand
        "shore_tilt": 0.055,   # east side slides under the sea — shoreline driving
        "high": WORLD["pirate_shore"]["canopy"],                 # deep jungle green
        "low": WORLD["pirate_shore"]["deep"],                    # the drop-off
        "shore_from": WORLD["pirate_shore"]["shallow"],          # shoreline grades from the
                                                                 # turquoise, never the deep
        "rock": WORLD["pirate_shore"]["headland"],               # warm volcanic stone
        "rock_cap": WORLD["pirate_shore"]["foliage"],            # green crowns the headlands
        "peak_amp": 120.0,
        "base_amp": 14.0,
        "bias": 0.28,
        "ridged": False,
        "snowline": 11.0,      # above the beach line = jungle, not snow
        "water_level": -3.0,
        "rock_count": 38,
        "rock_size": (12.0, 55.0),
        "rock_stretch": 1.15,
        "sky": WORLD["pirate_shore"]["haze"],
        # ATMOSPHERE — hybrid palette rule (Boaz 2026-08-05): tropical hue family,
        # APEX values. Bright hazy horizon so the far islands and the volcano read
        # as silhouette (§3.1), deepening to a saturated tropical zenith. Low warm
        # key at 26 deg for long shadows down the beaches (§3.5).
        "atmos": {
            # The zenith has to go DEEP or there is no gradient and no horizon —
            # a pale sky over pale sand is the washed-out failure (2026-08-05).
            "zenith": WORLD["pirate_shore"]["zenith"],
            "horizon": WORLD["pirate_shore"]["haze"],
            "fog_density": 0.0011,     # Unity-side; ~900m visibility
            "sun_elev_deg": 26.0,
            "sun_azim_deg": 148.0,
            # 4.2 blew every surface past 0.15 luminance (bright=1.000 on all nine
            # frames) — an overexposed frame has no dark left to protect, so the
            # value structure the palette work buys is thrown away at the last step.
            # REBALANCED 2026-08-06, after the sky-gradient sign fix (lap_camera).
            # These two numbers were tuned against a sky that was a flat bright wall in
            # every direction — `exposure -0.35` existed to fight the overexposure that
            # wall caused (bright=1.000 on all nine frames). With a real gradient the sky
            # contributes far less fill, so the same numbers left the whole island
            # under-lit and the sand reading cool grey instead of warm. Any future change
            # to the sky must re-check these; they are downstream of it.
            "sun_energy": 3.2,
            "sun_color": (1.0, 0.96, 0.88),
            "exposure": 0.25,
        },
        "flora": {
            "tree_kind": "palm", "trees": 70,
            "trunk": WORLD["pirate_shore"]["driftwood"],
            "canopy": WORLD["pirate_shore"]["foliage"],
            "bushes": 60, "bush": WORLD["pirate_shore"]["canopy"],
            "grass": 120, "grass_col": _mix(WORLD["pirate_shore"]["foliage"],
                                            WORLD["pirate_shore"]["sand_wet"], 0.45),
            "statues": 8, "statue_kind": "moai",
            "statue": WORLD["pirate_shore"]["headland"],
            "statue_accent": None,
        },
    },
    "amazon_forest": {
        "ground": _mix(PALETTE["teal"], PALETTE["sand"], 0.45),   # lush jungle floor
        "high": _mix(PALETTE["teal"], PALETTE["snow"], 0.4),      # misty ridge tops
        "low": _mix(PALETTE["teal"], PALETTE["dark"], 0.45),      # deep river water
        "rock": _mix(PALETTE["sand"], PALETTE["dark"], 0.5),
        "rock_cap": _mix(PALETTE["teal"], PALETTE["sand"], 0.3),  # moss-topped rocks
        "peak_amp": 520.0,                 # huge far mountains behind the jungle
        "base_amp": 16.0,
        "bias": 0.34,
        "ridged": False,
        "snowline": 120.0,
        "water_level": -2.0,
        "rock_count": 30,
        "rock_size": (20.0, 90.0),
        "rock_stretch": 1.1,
        "sky": _mix(PALETTE["teal"], PALETTE["snow"], 0.6),       # humid haze
        "flora": {
            "tree_kind": "jungle", "trees": 240,                  # DENSE woods
            "trunk": _mix(PALETTE["sand"], PALETTE["dark"], 0.5),
            "canopy": _mix(PALETTE["teal"], PALETTE["dark"], 0.25),
            "bushes": 130, "bush": _mix(PALETTE["teal"], PALETTE["sand"], 0.3),
            "grass": 200, "grass_col": _mix(PALETTE["teal"], PALETTE["sand"], 0.5),
            "statues": 6, "statue_kind": "moai",                  # lost-jungle idols
            "statue": _mix(PALETTE["sand"], PALETTE["dark"], 0.55),
            "statue_accent": None,
            "waterfalls": 4,
        },
    },
    "highland_castle": {
        # Scottish highlands (Boaz 2026-07-24): rolling green hills, mixed green +
        # autumn-fire forest (fire = Sunset Peach — red stays a meaning hue), a
        # river with stone bridges, standing stones, castles, brooding cloud deck
        # with a warm sun punching through.
        "ground": _mix(PALETTE["teal"], PALETTE["sand"], 0.5),
        "high": _mix(PALETTE["teal"], PALETTE["sand"], 0.32),    # GREEN mountains (Boaz)
        "low": _mix(PALETTE["teal"], PALETTE["dark"], 0.5),      # deep loch water
        "rock": _mix(PALETTE["indigo"], PALETTE["snow"], 0.35),  # grey highland stone
        "rock_cap": _mix(PALETTE["teal"], PALETTE["sand"], 0.3), # mossy caps
        "peak_amp": 300.0,        # rolling highlands, not alps (raised: low bias eats height)
        "base_amp": 32.0,         # deeper rolling dips = BIG lakes fill them
        "bias": 0.12,             # LOW bias — terrain actually dips below the waterline
                                  # (bias 0.3 held every dip above water: measured 0% wet)
        "ridged": False,
        "snowline": 400.0,        # no snow
        "water_level": -1.2,      # raised loch — big lakes across the valley
        "nessie": True,           # the monster swims one of them
        "rock_count": 30,
        "rock_size": (12.0, 55.0),
        "rock_stretch": 1.0,
        "sky": _mix(PALETTE["indigo"], PALETTE["snow"], 0.55),   # brooding grey
        "clouds": {"count": 22, "height": (130.0, 200.0)},  # big white foam sky
        "flora": {
            "tree_kind": "oak", "trees": 170,
            "trunk": _mix(PALETTE["sand"], PALETTE["dark"], 0.5),
            "canopy": _mix(PALETTE["teal"], PALETTE["dark"], 0.3),  # deep green
            "canopy2": PALETTE["peach"],                            # the fire trees
            "canopy2_frac": 0.35,
            "bushes": 90, "bush": _mix(PALETTE["teal"], PALETTE["sand"], 0.35),
            "grass": 180, "grass_col": _mix(PALETTE["teal"], PALETTE["sand"], 0.5),
            "statues": 7, "statue_kind": "monolith",                # standing stones
            "statue": _mix(PALETTE["indigo"], PALETTE["snow"], 0.4),
            "statue_accent": None,
            "castles": 2,
            "waterfalls": 2,
            "flowers": 170,
            "mushrooms": 60,
        },
    },
    "dragon_nest": {
        "ground": _mix(PALETTE["dark"], PALETTE["indigo"], 0.5),
        "high": _mix(PALETTE["indigo"], PALETTE["peach"], 0.3),
        "low": PALETTE["red"],
        "rock": PALETTE["dark"],
        "rock_cap": None,
        "peak_amp": 300.0,
        "base_amp": 18.0,
        "bias": 0.28,
        "ridged": True,
        "snowline": 130.0,
        "water_level": None,
        "lava_level": -14.0,
        "rock_count": 52,
        "rock_size": (15.0, 65.0),
        "rock_stretch": 2.2,
        "sky": _mix(PALETTE["peach"], PALETTE["red"], 0.35),
        "flora": {
            "tree_kind": "dead", "trees": 55,
            "trunk": PALETTE["dark"],
            "canopy": _mix(PALETTE["dark"], PALETTE["indigo"], 0.4),
            "bushes": 35, "bush": _mix(PALETTE["dark"], PALETTE["red"], 0.25),
            "grass": 0, "grass_col": None,
            "statues": 9, "statue_kind": "obelisk",
            "statue": PALETTE["dark"],
            "statue_accent": PALETTE["red"],   # ember tip (danger hue = hazard accent)
        },
    },
    "volcano_lava": {
        # Boaz 2026-08-04: "red skies, black basalt mountains, glowing orange lava
        # cracks, glowing particles flying in the background."
        #
        # The whole look is built on CONTRAST, not saturation. Molten rock reads as
        # hot because it is bright against near-black — a uniformly orange world
        # reads as flat, and would also drown the boost VFX, which owns the warm
        # hues in the HUD palette. So: basalt everywhere, fire only in the cracks.
        # Red here is the sanctioned hazard/lava hue (see module docstring).
        # Near-black with only a whisper of warmth. Mixing towards indigo read as
        # MAUVE under the red key light — basalt has to stay black or the fissures
        # have nothing to be bright against.
        "ground": _mix(PALETTE["dark"], PALETTE["red"], 0.06),     # cooled basalt plain
        "high": PALETTE["dark"],                                   # BLACK peaks (Boaz)
        "low": PALETTE["red"],                                     # molten pools
        "rock": PALETTE["dark"],                                   # obsidian
        "rock_cap": None,                                          # no cap: keep them black
        "peak_amp": 420.0,
        "base_amp": 26.0,
        "bias": 0.30,
        "ridged": True,          # sharp volcanic ridgelines, not rolling hills
        "snowline": 55.0,        # above this the peaks go pure black
        "water_level": None,
        "lava_level": -11.0,     # drives the emissive MAT_Low (build_terrain)
        "lava_emission": 1.5,    # 2.5 blew the pools out to flat pale pink
        "rock_count": 62,
        "rock_size": (14.0, 72.0),
        "rock_stretch": 2.4,     # jagged shards
        "sky": _mix(PALETTE["red"], PALETTE["dark"], 0.28),        # deep red ash sky
        # ATMOSPHERE (TERRAIN_AND_TRACK_GENERATION.md §3.1): the sky has to be the
        # LIGHTEST value in frame or the world reads as a cave — the 2026-08-05
        # baseline render was one flat dark red because sky and basalt shared a
        # value. Hot ash glow at the horizon, near-black at the zenith, and fog in
        # the SAME horizon colour so distant peaks dissolve into it instead of
        # sitting on top of it. That shared colour IS the depth.
        "atmos": {
            "zenith": _mix(PALETTE["dark"], PALETTE["red"], 0.10),
            "horizon": _mix(PALETTE["red"], PALETTE["peach"], 0.35),
            "fog_density": 0.0018,
            "sun_elev_deg": 24.0,      # LOW — long shadows across the basalt
            "sun_azim_deg": 122.0,     # agrees with the sun ball build_clouds places
            "sun_energy": 3.0,
            "sun_color": (0.95, 0.96, 1.0),   # cool key against the hot sky (§3.5)
        },
        "clouds": {"count": 26, "height": (150.0, 250.0)},
        "cloud_col": _mix(PALETTE["dark"], PALETTE["red"], 0.22),  # dark ash, lit from below
        "fissures": {
            "count": 40,         # crack networks scattered over the plain
            "steps": 30,         # segments per crack — how far each one snakes
            "width": 3.8,        # outer glow width in metres
            "branch": 0.34,      # chance a segment spawns a fork
        },
        "flora": {
            "tree_kind": "dead", "trees": 40,     # charred trunks, sparse
            "trunk": PALETTE["dark"],
            "canopy": _mix(PALETTE["dark"], PALETTE["indigo"], 0.3),
            # bushes stay at 0, but the colour must not be None: build_flora builds
            # MAT_Bush unconditionally and _material cannot unpack None.
            "bushes": 0, "bush": _mix(PALETTE["dark"], PALETTE["red"], 0.2),
            "grass": 0, "grass_col": None,
            "statues": 11, "statue_kind": "obelisk",
            "statue": PALETTE["dark"],
            "statue_accent": PALETTE["red"],      # basalt monoliths with glowing tips
        },
    },
    "wild_shore": {
        # BUILT FROM BOAZ'S REFERENCE PAINTING (2026-08-06). Every number here is an
        # attempt to copy a DECISION the painting makes, not its colours:
        #
        #  · water is four depth bands, and the bright shallow is small  -> water_bands
        #  · three huge clouds, not twenty small ones                    -> clouds.count 4
        #  · trees clustered into one mass, the other side empty         -> flora clustered
        #  · sand is ~15% of frame and the only warm hue                 -> narrow beach
        #  · a near-black frame is what makes everything else look bright-> frame_dark rock
        #  · five hue families, everything else is value
        #
        # WALLS ARE BACK (Boaz's ruling, 2026-08-07). He asked for "road with no fences
        # or shoulders" when this theme was built, and then decided the opposite as a
        # GAME-WIDE law after playtesting: track edges are IMPASSABLE, a slick wall you
        # glide along rather than stop against.
        #
        # The later call wins because it is a rule about the GAME, not about one world.
        # It also fixes a real hole: GAME_SPEC §2 gives the player no brake — drift is the
        # only speed control — so a wall is the only thing that can stop a mistake from
        # ending the race, and every track needs the same one.
        #
        # `wild: True` remains implemented and is the right setting for a non-competitive
        # free-drive mode. It is simply not what a race track gets.
        "wild": False,
        "ground": W_["sand"],
        "shore_tilt": 0.05,
        "high": W_["canopy"],
        "low": W_["mid_sea"],
        "rock": W_["rock_dark"],
        "rock_cap": W_["foliage"],
        "peak_amp": 165.0,        # real headlands behind the beach, like the reference
        "base_amp": 11.0,
        "bias": 0.30,
        "ridged": False,
        # THE BEACH IS A BAND, NOT A FLOOR. `snowline` is the height above which `high`
        # (green) replaces `ground` (sand). At 9.0 m absolute, most of the map sat BELOW
        # it and the whole island rendered as desert — sand at ~50% of frame, where the
        # reference gives it ~15% as a narrow warm curve. Pulling the line down to just
        # above the waterline is what turns a desert back into a beach.
        "snowline": -2.0,
        "water_level": -3.0,
        "water_bands": [W_["foam"], W_["shallow"], W_["mid_sea"], W_["deep_sea"]],
        "water_band_depths": (1.2, 5.0, 16.0),
        # THE DARK FRAME (the reference's single most important decision, §see analysis):
        # a near-black mass in the near field is what makes everything behind it read as
        # bright. Our worlds have never had one. More rocks, bigger, in the darkest hue
        # in the palette — they are the frame, not decoration.
        "rock_count": 64,
        "rock_size": (14.0, 62.0),
        "rock_stretch": 1.3,
        "sky": W_["haze"],
        "atmos": {
            "zenith": W_["zenith"],
            "horizon": W_["haze"],
            "fog_density": 0.0016,   # Unity-side; the reference dissolves its far peaks
            "sun_elev_deg": 34.0,
            "sun_azim_deg": 140.0,
            "sun_energy": 3.4,
            "sun_color": (1.0, 0.98, 0.93),
            "exposure": 0.25,
        },
        # FOUR clouds. The reference has about three, each enormous and low-contrast,
        # and that is why its sky reads as depth rather than as clutter.
        "clouds": {"count": 4, "height": (180.0, 300.0)},
        "cloud_col": W_["cloud"],
        "flora": {
            "tree_kind": "palm", "trees": 90,
            "trunk": W_["trunk"],
            "canopy": W_["foliage"],
            "bushes": 90, "bush": W_["canopy"],
            "grass": 60, "grass_col": _mix(W_["foliage"], W_["sand"], 0.4),
            "statues": 0, "statue_kind": "monolith",
            "statue": W_["rock_dark"],
            "statue_accent": None,
        },
    },
    "toon_isle": {
        # BOAZ'S DIORAMA REFERENCE (2026-08-06). Four decisions carry the whole look:
        #  1. candy saturation, flat colour, zero texture
        #  2. lime-green flat ground, terracotta on everything steep  -> `cliff` + slope
        #  3. the road is the HERO — red/white kerbs the full lap, high contrast.
        #     NOTE this reverses the `wild: True` brief from earlier the same day; the
        #     reference is unambiguous and Boaz confirmed the reference wins.
        #  4. pale faceted mountains with snow caps, sitting far back as a backdrop
        "ground": T_["grass"],
        "high": T_["stone"],           # the pale mountain rock up top
        "low": T_["sea_mid"],
        "cliff": T_["cliff"],          # NEW: slope-driven, see build_terrain
        "cliff_angle_deg": 34.0,       # the reference's cliffs are near-vertical walls
        "rock": T_["stone"],
        "rock_cap": T_["snow"],        # white caps, straight off the reference
        "peak_amp": 300.0,             # real mountains at the far end
        "base_amp": 7.0,               # but a CALM, almost flat green plateau to drive on
        "bias": 0.24,
        "ridged": True,                # sharp faceted cones, not rolling hills
        "snowline": 120.0,
        "water_level": -4.0,
        "water_bands": [T_["foam"], T_["sea_shallow"], T_["sea_mid"], T_["sea_deep"]],
        "water_band_depths": (1.0, 4.0, 12.0),
        "rock_count": 26,
        "rock_size": (6.0, 26.0),      # small pale pebbles on the grass, as in the ref
        "rock_stretch": 0.85,
        "sky": T_["haze"],
        "atmos": {
            "zenith": T_["zenith"],
            "horizon": T_["haze"],
            "fog_density": 0.0009,
            "sun_elev_deg": 52.0,      # HIGH, near-toy lighting — the reference has
            "sun_azim_deg": 135.0,     # almost no long shadows and no drama
            "sun_energy": 3.6,
            "sun_color": (1.0, 0.99, 0.96),
            "exposure": 0.35,
        },
        # four huge calm masses, no sun disc — the reference's sky is clean and empty
        # scale 3.2 at 300 m put a 200 m-radius cloud INSIDE the camera frustum — the pale
        # wash across the road in the 2026-08-06 render was a cloud drawn in front of the
        # car, and the "shattered glass" at the top of frame was its facets seen close up.
        # Big clouds have to move UP as they grow or they stop being sky.
        "clouds": {"count": 5, "height": (520.0, 700.0),
                   "scale": 1.9, "tower_bias": 0.55, "sun": False},
        "cloud_col": T_["foam"],
        "flora": {
            # simple cone pines, two greens, clustered — nothing else
            "tree_kind": "pine", "trees": 120,
            "trunk": T_["trunk"],
            "canopy": T_["tree_dark"],
            "canopy2": T_["tree_lit"],
            "canopy2_frac": 0.4,
            "bushes": 40, "bush": T_["tree_lit"],
            "grass": 0, "grass_col": None,
            "statues": 0, "statue_kind": "monolith",
            "statue": T_["stone"],
            "statue_accent": None,
        },
    },
}

TERRAIN_EXTENT = 1200.0    # metres from lap centre to terrain edge
# ── L2: TERRAIN RESOLUTION ────────────────────────────────────────────────────────
# 110 gave 22.0 m cells over a 2 400 m square, so the 0–150 m band either side of the
# road — the only ground a driver ever actually looks at — was described by about seven
# vertices. That coarseness IS the blockiness (Boaz 2026-08-06).
#
# Raising it was affordable and nobody had checked: the `[BUDGET]` census added the same
# day showed the whole world at 87 k tris, of which terrain was 23.7 k — 29% of the
# 300 k on-screen budget with ~200 k spare. 110 -> 220 quadruples terrain to ~95 k tris
# and halves the cell to 11.0 m, still ONE draw call, and §2's real constraint is draw
# calls and fill rate, not triangles.
TERRAIN_RES = 220          # grid vertices per side -> 11.0 m cells
CORRIDOR_FLAT = 28.0       # fully flattened this close to the centreline (was 40)
ROAD_KEEP_FLAT = 11.0      # dead flat out to here; micro-relief ramps in beyond it
SHOULDER_RELIEF_M = 0.45   # amplitude of that relief — felt as texture, never as a bump
CORRIDOR_BLEND = 110.0     # noise fades back in out to this distance
ROCK_KEEPOUT = 95.0        # rock CENTRES never closer than this + radius margin
ROCK_MAX_PEAK_FRACTION = 0.40   # no boulders above 40% of peak height — see build_rocks
# Fissures may come much closer than rocks: they are flat ground decals with no
# collider, so they only need to clear the drivable surface + runoff, not the
# whole scenery keep-out. At CORRIDOR_BLEND (110m) they were never seen from the car.
FISSURE_KEEPOUT = 62.0


def _fbm(v, octaves=4, gain=0.5, lac=2.0):
    s, amp, freq = 0.0, 1.0, 1.0
    for _ in range(octaves):
        s += amp * noise.noise(v * freq)
        amp *= gain
        freq *= lac
    return s * 0.6  # roughly [-1, 1]


def _smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def _material(name, color, emission=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.9
        if emission > 0:
            bsdf.inputs["Emission Color"].default_value = (*color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission
    return mat


def make_ctx(centerline, theme, seed, peak_scale=1.0, modes=None):
    """Everything the height/scatter functions need, computed once."""
    t = THEMES[theme]
    samples = [(c[0], c[1], c[2], modes[i] if modes else "road")
               for i, c in enumerate(centerline)]
    return {
        "t": t,
        "cx": sum(p[0] for p in centerline) / len(centerline),
        "cy": sum(p[1] for p in centerline) / len(centerline),
        "coarse": samples[::3],
        # Lowest point of the drivable surface. build_water clamps below this so the sea
        # can never submerge the road (Boaz 2026-08-06: "there is a whole section you
        # cannot drive because the track is under the water").
        "road_min_z": min(c[2] for c in centerline),
        "off": Vector((seed * 17.3, seed * 11.7, 5.5)),
        "peak_amp": t["peak_amp"] * peak_scale,
        "seed": seed,
    }


def _nearest_center(pt2d, samples):
    best_d2, best_z, best_mode = 1e18, 0.0, "road"
    for sx, sy, sz, mode in samples:
        d2 = (pt2d[0] - sx) ** 2 + (pt2d[1] - sy) ** 2
        if d2 < best_d2:
            best_d2, best_z, best_mode = d2, sz, mode
    return math.sqrt(best_d2), best_z, best_mode


def height_at(x, y, ctx):
    """Terrain height at (x, y) including the flattened road corridor — the ONE
    source of truth used by the terrain grid, rocks, and flora so everything
    seats on the actual ground. Under "chasm" sections (thin bridges) the ground
    plunges instead of flattening — the bridge really spans a drop."""
    t = ctx["t"]
    d_center = math.hypot(x - ctx["cx"], y - ctx["cy"])
    rim = _smoothstep(d_center / TERRAIN_EXTENT)
    amp = t["base_amp"] + ctx["peak_amp"] * rim ** 1.35
    raw = _fbm((Vector((x, y, 0)) + ctx["off"]) * 0.0016)
    if t["ridged"]:
        h = amp * ((1.0 - abs(raw)) ** 1.6 - 0.55)
    else:
        h = amp * (raw * 0.5 + t.get("bias", 0.28))
    if t.get("shore_tilt"):
        # one side of the world slides under the sea — shoreline driving
        h -= max(0.0, x - ctx["cx"]) * t["shore_tilt"]
    cp = ctx.get("center_peak", 0.0)
    if cp > 0.0:
        # THE MOUNTAIN (Boaz: "huge mountain, wrap the track around it"): one
        # giant gaussian peak filling the inside of the loop. The road corridor
        # below carves its shelf into the flank — a natural mountainside road.
        lr = ctx.get("loop_r", 200.0)
        h += cp * math.exp(-(d_center / (lr * 0.55)) ** 2)
    d_road, road_z, mode = _nearest_center((x, y), ctx["coarse"])
    target = road_z - (45.0 if mode == "chasm" else 1.2)
    if d_road < CORRIDOR_FLAT:
        # ── L3: THE DEAD-FLAT SHOULDER ────────────────────────────────────────────
        # Everything within CORRIDOR_FLAT used to be `h = target` exactly — a perfectly
        # level apron either side of the tarmac for the whole lap. Perfectly level
        # ground does not exist outdoors, and at this width it is the most artificial
        # thing in any frame: it reads as a table with scenery standing on it.
        #
        # So: stay dead flat under the road itself (the car must never feel this), then
        # ramp micro-relief in from the tarmac edge out to CORRIDOR_FLAT. Costs nothing —
        # it is the same vertex, moved.
        if mode != "chasm" and d_road > ROAD_KEEP_FLAT:
            k = (d_road - ROAD_KEEP_FLAT) / max(1e-3, CORRIDOR_FLAT - ROAD_KEEP_FLAT)
            micro = _fbm((Vector((x, y, 0)) + ctx["off"]) * 0.045)
            h = target + micro * SHOULDER_RELIEF_M * _smoothstep(k)
        else:
            h = target
    elif d_road < CORRIDOR_BLEND:
        k = _smoothstep((d_road - CORRIDOR_FLAT) / (CORRIDOR_BLEND - CORRIDOR_FLAT))
        h = target * (1 - k) + h * k
        h = min(h, road_z - 0.6 + k * 400.0)
    return h, d_road


def _bake_terrain_vertex_colors(mesh, verts, n, ctx, t):
    """Paint the ground mosaic into VERTEX COLOURS instead of per-face materials.

    THE REASON PER-FACE COULD NEVER WORK (settled 2026-08-07 after two failed attempts).
    A material index belongs to a whole polygon, so a material boundary is quantised to
    triangle edges by definition — it can only ever be a staircase. Noise does not fix
    that, it only changes the shape of the staircase: ±7 m of height jitter gave giant
    rectangular blocks, worst on the flat beach where 7 m of height is hundreds of metres
    of ground, and ±14 m of horizontal wander traded them for a sawtooth.

    A vertex colour is INTERPOLATED across every triangle by the GPU. The sand does not
    stop at an edge, it fades into the green over the width of a cell. That is the whole
    fix, and it is the same one Boaz asked for from the other direction when he chose
    "smooth ground, faceted objects" in the look survey.

    Free bonus: the terrain no longer needs four materials to show four surfaces, so it
    can collapse to ONE — one draw call, against a 150 budget (TEST_LAB §6).

    Unity side: Assets/_Project/Art/Shaders/StylizedSurface.shader, _VERTEXCOLOR_ON.
    Until the installer assigns that shader the colours ride along unused and harmless —
    the per-face materials below still draw the terrain exactly as before.
    """
    low_level = t.get("lava_level", t.get("water_level"))
    snow = t.get("snowline")
    c_ground = t["ground"]
    c_high = t.get("high") or c_ground
    c_low = t.get("low") or c_ground
    c_cliff = t.get("cliff") or c_ground
    cliff_cos = math.cos(math.radians(t.get("cliff_angle_deg", 38.0)))

    # Blend WIDTH in metres. This is the knob the whole look hangs on: 0 reproduces the
    # old hard edge exactly, and too much turns the island into a gradient with no
    # shoreline. One cell-ish reads as a real tide line.
    BLEND_M = 9.0
    noff = ctx["off"] + Vector((131.0, 57.0, 11.0))

    col_layer = mesh.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="POINT")

    for idx, (vx, vy, vz) in enumerate(verts):
        # wander the sample so the blend band itself is not a clean contour line
        ox = _fbm((Vector((vx, vy, 0)) + noff) * 0.010) * 10.0
        oy = _fbm((Vector((vy, vx, 37.0)) + noff) * 0.010) * 10.0
        z = vz + (_fbm((Vector((vx + ox, vy + oy, 5.0))) * 0.02) * 1.5)

        c = c_ground
        if low_level is not None and t.get("low"):
            w = _smoothstep(min(1.0, max(0.0, (low_level - z) / BLEND_M + 0.5)))
            c = _mix(c, c_low, w)
        if snow is not None and t.get("high"):
            w = _smoothstep(min(1.0, max(0.0, (z - snow) / BLEND_M + 0.5)))
            c = _mix(c, c_high, w)

        # slope from the local gradient — steep ground shows the rock under the soil
        if t.get("cliff"):
            e = 4.0
            hx, _ = height_at(vx + e, vy, ctx)
            hy, _ = height_at(vx, vy + e, ctx)
            nz = 1.0 / math.sqrt(((hx - vz) / e) ** 2 + ((hy - vz) / e) ** 2 + 1.0)
            w = _smoothstep(min(1.0, max(0.0, (cliff_cos - nz) / 0.18)))
            c = _mix(c, c_cliff, w)

        col_layer.data[idx].color = (c[0], c[1], c[2], 1.0)

    # MARK IT AS THE ACTIVE RENDER COLOUR (2026-08-08). This is the link that was silently
    # dropping the whole feature: the FBX exporter only writes the mesh's ACTIVE render
    # colour attribute, and .new() creates the layer without making it active. So the FBX
    # carried some OTHER mesh's colours (the 2 LayerElementColor blocks) and the terrain's
    # "Col" was skipped -- Unity imported 0 vertex colours and the smooth ground never ran.
    try:
        mesh.color_attributes.active_color = col_layer
        mesh.color_attributes.render_color_index = \
            list(mesh.color_attributes).index(col_layer)
    except Exception as e:      # API drift guard — never block a build over this
        print(f"[THEME] WARN could not mark active colour: {e}")

    print(f"[THEME] vertex colours baked on {len(verts):,} terrain vertices "
          f"(blend {BLEND_M:.0f} m), active render colour = '{col_layer.name}'")


def build_terrain(ctx, theme):
    t = ctx["t"]
    n = TERRAIN_RES
    step = 2 * TERRAIN_EXTENT / (n - 1)
    verts = []
    for j in range(n):
        for i in range(n):
            x = ctx["cx"] - TERRAIN_EXTENT + i * step
            y = ctx["cy"] - TERRAIN_EXTENT + j * step
            h, _ = height_at(x, y, ctx)
            verts.append((x, y, h))

    faces = []
    for j in range(n - 1):
        for i in range(n - 1):
            a = j * n + i
            faces.append((a, a + 1, a + n + 1, a + n))

    mesh = bpy.data.meshes.new("Terrain")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("Terrain", mesh)
    bpy.context.collection.objects.link(obj)

    _bake_terrain_vertex_colors(mesh, verts, n, ctx, t)

    mats = [_material("MAT_Ground", t["ground"])]
    high_idx = low_idx = 0
    if t["high"]:
        mats.append(_material("MAT_High", t["high"]))
        high_idx = len(mats) - 1
    if t.get("low"):
        emission = t.get("lava_emission", 2.5) if t.get("lava_level") is not None else 0.0
        mats.append(_material("MAT_Low", t["low"], emission))
        low_idx = len(mats) - 1
    for m in mats:
        obj.data.materials.append(m)

    # ── L4: BREAK THE MATERIAL BOUNDARY WITH NOISE ────────────────────────────────
    # `zc > snowline` is a straight horizontal cut through the terrain, so the sand/green
    # boundary came out as a CONTOUR LINE that follows the grid — a polygon staircase
    # ringing every hill. It is the strongest "this was generated" tell in the frame and
    # the one Boaz named first ("the blockiness, crudely made, drags everything down").
    #
    # The fix costs nothing: offset each face's test height by fbm noise sampled at the
    # face centre. The boundary then wanders across cells instead of tracing them, and
    # the staircase disappears without a single extra triangle. Amplitude is in METRES of
    # apparent height, so it scales with how steep the ground is — flat ground gets a
    # wide, soft interlock, cliffs stay crisp.
    # WANDER THE SAMPLE POINT, NOT THE THRESHOLD (fixed 2026-08-07).
    #
    # The first version offset the height TEST by ±7 m of noise. On a steep slope that
    # moves the boundary a metre or two. On a nearly-flat beach — a 1% grade — seven
    # metres of height is SEVEN HUNDRED metres of horizontal travel, and since the test
    # runs per face the result is the giant rectangular blocks along the shoreline that
    # Boaz kept reporting. The noise was worst exactly where the ground was flattest,
    # which is why it looked like the fix had never been applied at all.
    #
    # Offsetting the sample POSITION instead makes the wander a fixed number of metres on
    # the ground, whatever the slope: the boundary meanders by BOUNDARY_WANDER_M and no
    # more, on a beach and on a cliff alike.
    BOUNDARY_WANDER_M = 14.0
    BOUNDARY_NOISE_SCALE = 0.010

    # ── THE GROUND MOSAIC — BY SLOPE, NOT ONLY BY HEIGHT (2026-08-06) ─────────────
    # Boaz's call, and his second reference proves the same rule from the other side:
    # in that image the flat tops are lime grass and EVERY steep face is terracotta
    # cliff. That is not a height band — a height band cannot tell a plateau from the
    # wall holding it up. It is slope.
    #
    # Physically it is just the angle of repose: past roughly 38° soil does not stay,
    # so what you see is the rock underneath. This one rule is why generated terrain
    # suddenly reads as eroded instead of painted, and it costs one dot product.
    cliff_idx = 0
    if t.get("cliff"):
        mats.append(_material("MAT_Cliff", t["cliff"]))
        cliff_idx = len(mats) - 1
        obj.data.materials.append(mats[-1])
    cliff_cos = math.cos(math.radians(t.get("cliff_angle_deg", 38.0)))

    low_level = t.get("lava_level", t.get("water_level"))

    # ── SHORELINE GRADIENT: the fix for the staircase (Boaz 2026-08-09, his #1 complaint) ──
    # The low/ground boundary was BINARY: below the water level you got the sea tone, above
    # it the sand tone, with nothing in between. On a near-flat beach that boundary is a
    # contour line of a noisy height field, drawn at 11 m cell resolution -- and a contour
    # line with no intermediate values can only ever come out as a staircase. More terrain
    # resolution does not fix it; it just makes smaller stairs (and 400 res would blow the
    # tri budget three times over).
    #
    # What removes the staircase is INTERMEDIATE VALUES. Six bands mixed between the sea and
    # sand tones, spread over a few vertical metres, turn one big hard step into a run of
    # tiny ones -- and because the band width is close to the terrain's own noise amplitude,
    # neighbouring cells land in different bands and the transition reads as a dither rather
    # than as rings. The in-Unity colour relax pass then softens what is left.
    SHORE_BANDS = 6
    SHORE_BAND_M = 3.5          # vertical metres over which sea tone blends into ground
    shore_idx = []
    if low_level is not None and t.get("low") is not None:
        # BLEND FROM THE SHALLOWS, NOT THE DEEP (Boaz 2026-08-10: "weird colour next to the
        # water"). The band mixed t["low"] -- the DEEP drop-off tone, a dark saturated teal --
        # straight into beach sand, and dark-teal x sand midpoints are exactly the muddy
        # grey-greens he photographed: a colour that exists nowhere in the world's palette.
        # A real shoreline grades from the SHALLOW water hue (bright turquoise) into wet sand.
        # Themes may name a "shore_from" colour; without one, fall back to the old behaviour.
        shore_src = t.get("shore_from", t["low"])
        for k in range(SHORE_BANDS):
            f = (k + 1) / (SHORE_BANDS + 1)         # 0 = sea tone, 1 = ground tone
            mats.append(_material(f"MAT_Shore{k}", _mix(shore_src, t["ground"], f)))
            obj.data.materials.append(mats[-1])
            shore_idx.append(len(mats) - 1)

    # THE SAME TREATMENT ON THE GROUND -> HIGH EDGE. First pass only softened the waterline
    # and the render barely changed, because on this world the staircase Boaz was pointing at
    # is the OTHER binary threshold: sand meeting the green hillside at `zc > snowline`. Two
    # hard thresholds, and I softened the one that was not in frame. Every binary height
    # boundary produces the same contour-line staircase, so every one of them needs bands.
    # This edge is on sloped ground, so the band spans more vertical metres than the beach.
    HIGH_BANDS = 6
    HIGH_BAND_M = 9.0
    high_band_idx = []
    if t.get("high") is not None and t.get("snowline") is not None:
        for k in range(HIGH_BANDS):
            f = (k + 1) / (HIGH_BANDS + 1)          # 0 = ground tone, 1 = high tone
            mats.append(_material(f"MAT_HighBlend{k}", _mix(t["ground"], t["high"], f)))
            obj.data.materials.append(mats[-1])
            high_band_idx.append(len(mats) - 1)

    noff = ctx["off"] + Vector((131.0, 57.0, 11.0))
    for poly in mesh.polygons:
        cx_ = sum(verts[vi][0] for vi in poly.vertices) / len(poly.vertices)
        cy_ = sum(verts[vi][1] for vi in poly.vertices) / len(poly.vertices)
        # two decorrelated noise fields drive an (x, y) offset, so the point we ask about
        # is up to BOUNDARY_WANDER_M away on the ground from the face we are painting
        ox = _fbm((Vector((cx_, cy_, 0)) + noff) * BOUNDARY_NOISE_SCALE) * BOUNDARY_WANDER_M
        oy = _fbm((Vector((cy_, cx_, 37.0)) + noff) * BOUNDARY_NOISE_SCALE) * BOUNDARY_WANDER_M
        zc, _ = height_at(cx_ + ox, cy_ + oy, ctx)

        if t.get("low") is not None and low_level is not None and zc < low_level:
            poly.material_index = low_idx
        elif shore_idx and low_level is not None and zc < low_level + SHORE_BAND_M:
            # inside the blend band: pick the step this face's height falls in
            k = int((zc - low_level) / SHORE_BAND_M * SHORE_BANDS)
            poly.material_index = shore_idx[max(0, min(SHORE_BANDS - 1, k))]
        elif cliff_idx and abs(poly.normal.z) < cliff_cos:
            poly.material_index = cliff_idx          # too steep to hold soil
        elif t["high"] and zc > t["snowline"]:
            poly.material_index = high_idx
        elif high_band_idx and t.get("snowline") is not None and \
                zc > t["snowline"] - HIGH_BAND_M:
            k = int((zc - (t["snowline"] - HIGH_BAND_M)) / HIGH_BAND_M * HIGH_BANDS)
            poly.material_index = high_band_idx[max(0, min(HIGH_BANDS - 1, k))]
    if cliff_idx:
        n_cliff = sum(1 for p in mesh.polygons if p.material_index == cliff_idx)
        print(f"[THEME] ground mosaic: {n_cliff:,} cliff faces "
              f"({100 * n_cliff / len(mesh.polygons):.0f}% steeper than "
              f"{t.get('cliff_angle_deg', 38.0):.0f}deg)")

    # SMOOTH SHADING ON THE GROUND ONLY (Boaz 2026-08-09: "still square areas where the
    # angle changes"). That complaint is NOT the colour mosaic -- it is flat shading. Every
    # terrain face carried its own normal, so lighting stepped from face to face and each
    # 11 m quad read as a facet, brightest where it happened to face the sun. Smoothing
    # averages the normals at shared vertices, so the light sweeps continuously across the
    # hills. Geometry and colour are untouched; only the lighting changes.
    #
    # This is exactly the split he asked for in the look questionnaire -- SMOOTH GROUND,
    # FACETED OBJECTS -- so it is applied here and nowhere else: rocks, flora, props and
    # landmarks stay flat-shaded, which is what keeps the low-poly identity.
    for poly in mesh.polygons:
        poly.use_smooth = True
    print(f"[THEME] terrain: smooth shading on {len(mesh.polygons):,} faces "
          f"(objects stay faceted)")
    return obj


def build_rocks(ctx, theme, rock_density=1.0):
    t = ctx["t"]
    rock_count = max(4, int(t["rock_count"] * rock_density))
    rng = random.Random(ctx["seed"] * 31 + 7)

    bm = bmesh.new()
    placed = 0
    attempts = 0
    rock_spans = []          # (face_start, face_end, ground_z, radius) per rock
    while placed < rock_count and attempts < rock_count * 20:
        attempts += 1
        x = ctx["cx"] + rng.uniform(-TERRAIN_EXTENT * 0.92, TERRAIN_EXTENT * 0.92)
        y = ctx["cy"] + rng.uniform(-TERRAIN_EXTENT * 0.92, TERRAIN_EXTENT * 0.92)
        r = rng.uniform(*t["rock_size"])
        ground, d_road = height_at(x, y, ctx)
        # keep-out includes the rock's own radius plus noise bulge — the road
        # must stay completely clean
        if d_road < ROCK_KEEPOUT + r * 1.35:
            continue
        # NO ROCKS ON THE SUMMITS (Boaz 2026-08-09: "those rocks on top of the mountain are
        # really ugly, remove them"). Scatter was uniform over the whole extent, so boulders
        # landed on peaks — where they read as warts stuck on a silhouette instead of as
        # landforms. Real boulders collect low: on shores, in valleys, at the foot of slopes.
        # Gate on absolute height as a fraction of the theme's own peak amplitude so the rule
        # scales with each world instead of needing a per-theme constant.
        if ground > t.get("peak_amp", 300.0) * ROCK_MAX_PEAK_FRACTION:
            continue
        m = Matrix.Translation((x, y, ground + r * 0.15)) @ Matrix.Diagonal(
            (r, r, r * t["rock_stretch"], 1.0))
        # subdiv 3, not 2 (2026-08-06). At subdivision 2 a rock is 80 faces, and once the
        # terrain stopped being the blockiest thing in frame the rocks took over the job:
        # 60 m boulders reading as faceted balls. 320 faces each and a stronger, more
        # anisotropic displacement turns them into headlands. The whole rock field costs
        # ~20 k tris — the `[BUDGET]` census says there is room for six of those.
        face0 = len(bm.faces)
        res = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0, matrix=m)
        off = Vector((ctx["seed"] * 5.1, ctx["seed"] * 3.3, 9.2))
        for v in res["verts"]:
            # two octaves at different scales: the coarse one carves the overall mass,
            # the fine one breaks the silhouette so it stops reading as a sphere
            coarse = _fbm((v.co + off) * (0.03 if r > 35 else 0.06))
            fine = _fbm((v.co + off) * 0.17) * 0.45
            d = coarse + fine
            v.co += (v.co - Vector((x, y, ground))).normalized() * d * r * 0.42
        rock_spans.append((face0, len(bm.faces), ground, r))
        placed += 1
    print(f"[THEME] placed {placed} rocks ({attempts} attempts)")

    mesh = bpy.data.meshes.new("Rocks")
    bm.normal_update()

    # CAP AS A GRADIENT, NEVER AS A THRESHOLD (Boaz 2026-08-09: "these polygons have to go").
    # This was `if f.normal.z > 0.55: material_index = 1` -- a binary test on a displaced
    # icosphere, where neighbouring facets sit on opposite sides of the line. The result is
    # camouflage: green and rock patches interleaved with no relation to the rock's form.
    # It is the same defect as the terrain staircase, one object smaller: a hard threshold
    # across faceted geometry can only ever produce noise.
    #
    # Banding the cap over a range of face normals turns it into a top-down fade, which
    # reads as moss settling on the upward faces -- what it was always meant to be.
    # BAND BY HEIGHT ON THE ROCK, NOT BY FACE NORMAL. Banding only helps when the quantity
    # being banded varies SMOOTHLY across the surface. normal.z does not: on a displaced
    # icosphere it swings wildly between adjacent facets, so banding it just trades big
    # camouflage patches for fine speckle -- still noise, only smaller. Height above the
    # rock's own base does vary smoothly, so bands form coherent rings and the cap reads as
    # moss settling on the crown, which is what it was always meant to be.
    CAP_BANDS = 5
    CAP_START = 0.45          # fraction of rock height where the moss begins
    if t["rock_cap"] and rock_spans:
        bm.faces.ensure_lookup_table()
        for (f0, f1, ground, r) in rock_spans:
            top = r * 1.35                                # displaced rocks overshoot radius
            for i in range(f0, min(f1, len(bm.faces))):
                face = bm.faces[i]
                if face.normal.z <= 0.05:
                    continue                              # undersides stay bare rock
                rel = (face.calc_center_median().z - ground) / max(top, 0.01)
                if rel <= CAP_START:
                    continue
                k = int((rel - CAP_START) / (1.0 - CAP_START) * CAP_BANDS)
                face.material_index = 1 + max(0, min(CAP_BANDS - 1, k))

    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Rocks", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_material("MAT_Rock", t["rock"]))
    if t["rock_cap"]:
        for k in range(CAP_BANDS):
            f = (k + 1) / CAP_BANDS                       # 1.0 = full cap colour at the top
            obj.data.materials.append(
                _material(f"MAT_RockCap{k}", _mix(t["rock"], t["rock_cap"], f)))
    return obj


# ---------------- flora: trees, bushes, grass, statues ----------------

M_TRUNK, M_CANOPY, M_BUSH, M_GRASS, M_STATUE, M_ACCENT = range(6)


def _faces_since(bm, count):
    bm.faces.ensure_lookup_table()
    return [bm.faces[i] for i in range(count, len(bm.faces))]


# Chamfer gates. Measured cost (Blender 5.1): cube ×4.33 faces, 6-cone ×4.75.
# Flora is already ~92 k faces (TERRAIN §4.2), so only shapes big enough for the
# edge highlight to actually read get one — a chamfer on a 0.35 m twig is invisible
# and costs the same multiplier as one on a 9 m keep wall.
CHAMFER_MIN_BOX = 2.0    # metres, largest dimension
CHAMFER_MIN_CONE = 1.5   # metres, base radius


def _cone(bm, base, r1, r2, h, mat, segments=7):
    before = len(bm.faces)
    m = Matrix.Translation((base[0], base[1], base[2] + h / 2)) @ Matrix.Diagonal((1, 1, h / 2, 1))
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segments,
                          radius1=r1, radius2=r2, depth=2.0, matrix=m)
    for f in _faces_since(bm, before):
        f.material_index = mat
    if max(r1, r2) >= CHAMFER_MIN_CONE:
        chamfer(bm, before)


def _box(bm, center, size, mat, tilt=0.0):
    before = len(bm.faces)
    m = Matrix.Translation(center)
    if tilt:
        m = m @ Matrix.Rotation(tilt, 4, "Y")
    m = m @ Matrix.Diagonal((size[0] / 2, size[1] / 2, size[2] / 2, 1.0))
    bmesh.ops.create_cube(bm, size=2.0, matrix=m)
    for f in _faces_since(bm, before):
        f.material_index = mat
    if max(size) >= CHAMFER_MIN_BOX:
        chamfer(bm, before)


def _ball(bm, center, r, mat, squash=0.7):
    before = len(bm.faces)
    m = Matrix.Translation(center) @ Matrix.Diagonal((r, r, r * squash, 1.0))
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0, matrix=m)
    for f in _faces_since(bm, before):
        f.material_index = mat


def _tree(bm, kind, x, y, z, s, rng, canopy_mat=M_CANOPY):
    if kind == "pine":
        _cone(bm, (x, y, z), 0.35 * s, 0.35 * s, 2.2 * s, M_TRUNK, 6)
        _cone(bm, (x, y, z + 1.8 * s), 2.6 * s, 0.0, 4.2 * s, canopy_mat)
        _cone(bm, (x, y, z + 4.4 * s), 1.9 * s, 0.0, 3.2 * s, canopy_mat)
    elif kind == "oak":      # broad highland oak — short trunk, big round crown
        _cone(bm, (x, y, z), 0.5 * s, 0.35 * s, 3.0 * s, M_TRUNK, 6)
        _ball(bm, (x, y, z + 3.6 * s), 2.9 * s, canopy_mat, squash=0.8)
        _ball(bm, (x + 1.3 * s, y + 0.8 * s, z + 2.9 * s), 1.8 * s, canopy_mat, squash=0.85)
        _ball(bm, (x - 1.2 * s, y - 0.9 * s, z + 3.1 * s), 1.7 * s, canopy_mat, squash=0.85)
    elif kind == "palm":
        tilt = rng.uniform(-0.22, 0.22)
        _cone(bm, (x, y, z), 0.32 * s, 0.22 * s, 6.0 * s, M_TRUNK, 6)
        top = (x + math.sin(tilt) * 3 * s, y, z + 5.8 * s)
        for k in range(5):
            ang = k * (2 * math.pi / 5) + rng.uniform(-0.3, 0.3)
            fx, fy = math.cos(ang), math.sin(ang)
            _box(bm, (top[0] + fx * 1.6 * s, top[1] + fy * 1.6 * s, top[2]),
                 (3.2 * s * abs(fx) + 0.5, 3.2 * s * abs(fy) + 0.5, 0.18 * s), canopy_mat)
    elif kind == "jungle":   # tall emergent tree with a lush stacked canopy
        _cone(bm, (x, y, z), 0.5 * s, 0.3 * s, 8.5 * s, M_TRUNK, 6)
        _ball(bm, (x, y, z + 8.5 * s), 3.4 * s, canopy_mat, squash=0.55)
        _ball(bm, (x + 1.6 * s, y + 0.9 * s, z + 7.3 * s), 2.2 * s, canopy_mat, squash=0.6)
        _ball(bm, (x - 1.4 * s, y - 1.0 * s, z + 7.6 * s), 2.0 * s, canopy_mat, squash=0.6)
    else:  # dead — bare jagged spikes
        _cone(bm, (x, y, z), 0.4 * s, 0.05 * s, 6.5 * s, M_TRUNK, 5)
        for k in range(3):
            ang = rng.uniform(0, 2 * math.pi)
            bx, by = x + math.cos(ang) * 0.9 * s, y + math.sin(ang) * 0.9 * s
            _cone(bm, (bx, by, z + rng.uniform(1.5, 3.5) * s), 0.18 * s, 0.0, 2.6 * s, canopy_mat)


M_FALL, M_FOAM, M_CANOPY2, M_CASTLE, M_CASTLE_DARK, M_FLOWER = 6, 7, 8, 9, 10, 11


def _castle(bm, x, y, z, s, rng):
    """Old GREY highland castle (Boaz 2026-07-24: "grey, more details — windows,
    doors, stones"): square keep with battlement teeth, four round corner towers
    with dark cone roofs and arrow slits, curtain walls with crenellations and
    protruding stone blocks, keep windows, an arched timber gate, a banner."""
    t = 7.0 * s
    # four round corner towers: shaft, dark roof, two arrow-slit windows each
    for cx_, cy_ in ((-t, -t), (t, -t), (-t, t), (t, t)):
        _cone(bm, (x + cx_, y + cy_, z), 2.3 * s, 2.0 * s, 13.0 * s, M_CASTLE, 8)
        _cone(bm, (x + cx_, y + cy_, z + 13.0 * s), 2.7 * s, 0.2 * s, 3.4 * s, M_CASTLE_DARK, 8)
        for h in (6.0, 9.5):
            _box(bm, (x + cx_, y + cy_ - 2.15 * s, z + h * s), (0.5 * s, 0.35 * s, 1.3 * s), M_CASTLE_DARK)
    # curtain walls between the towers
    _box(bm, (x, y - t, z + 4.5 * s), (2 * t, 1.6 * s, 9.0 * s), M_CASTLE)
    _box(bm, (x, y + t, z + 4.5 * s), (2 * t, 1.6 * s, 9.0 * s), M_CASTLE)
    _box(bm, (x - t, y, z + 4.5 * s), (1.6 * s, 2 * t, 9.0 * s), M_CASTLE)
    _box(bm, (x + t, y, z + 4.5 * s), (1.6 * s, 2 * t, 9.0 * s), M_CASTLE)
    # crenellation teeth marching along every wall top
    for i in range(-2, 3):
        step = i * 2.3 * s
        _box(bm, (x + step, y - t, z + 9.6 * s), (1.0 * s, 1.7 * s, 1.2 * s), M_CASTLE)
        _box(bm, (x + step, y + t, z + 9.6 * s), (1.0 * s, 1.7 * s, 1.2 * s), M_CASTLE)
        _box(bm, (x - t, y + step, z + 9.6 * s), (1.7 * s, 1.0 * s, 1.2 * s), M_CASTLE)
        _box(bm, (x + t, y + step, z + 9.6 * s), (1.7 * s, 1.0 * s, 1.2 * s), M_CASTLE)
    # protruding stone blocks scattered on the walls — hand-laid masonry read
    for _k in range(14):
        side = rng.choice(("n", "s", "e", "w"))
        along = rng.uniform(-t * 0.85, t * 0.85)
        hgt = z + rng.uniform(1.5, 8.0) * s
        sz = (rng.uniform(0.5, 1.1) * s, 0.35 * s, rng.uniform(0.4, 0.8) * s)
        if side == "s":
            _box(bm, (x + along, y - t - 0.85 * s, hgt), sz, M_CASTLE_DARK)
        elif side == "n":
            _box(bm, (x + along, y + t + 0.85 * s, hgt), sz, M_CASTLE_DARK)
        elif side == "w":
            _box(bm, (x - t - 0.85 * s, y + along, hgt), (0.35 * s, sz[0], sz[2]), M_CASTLE_DARK)
        else:
            _box(bm, (x + t + 0.85 * s, y + along, hgt), (0.35 * s, sz[0], sz[2]), M_CASTLE_DARK)
    # the keep, its battlement cap and teeth
    _box(bm, (x, y, z + 6.5 * s), (8.0 * s, 8.0 * s, 13.0 * s), M_CASTLE)
    _box(bm, (x, y, z + 13.6 * s), (9.0 * s, 9.0 * s, 1.4 * s), M_CASTLE)
    for i in range(-2, 3):
        _box(bm, (x + i * 1.9 * s, y - 4.2 * s, z + 14.9 * s), (0.9 * s, 0.8 * s, 1.1 * s), M_CASTLE)
        _box(bm, (x + i * 1.9 * s, y + 4.2 * s, z + 14.9 * s), (0.9 * s, 0.8 * s, 1.1 * s), M_CASTLE)
    # keep WINDOWS: two rows of three dark inset windows on front and back faces
    for wy_, row_z in ((-4.15, 8.6), (-4.15, 11.2), (4.15, 8.6), (4.15, 11.2)):
        for wx_ in (-2.2, 0.0, 2.2):
            _box(bm, (x + wx_ * s, y + wy_ * s, z + row_z * s), (1.0 * s, 0.35 * s, 1.5 * s), M_CASTLE_DARK)
    # the GATE: arched timber door in a dark stone frame, front wall
    _box(bm, (x, y - t - 0.1 * s, z + 3.1 * s), (4.4 * s, 2.0 * s, 6.2 * s), M_CASTLE_DARK)  # frame
    _box(bm, (x, y - t - 0.35 * s, z + 2.75 * s), (3.2 * s, 2.0 * s, 5.5 * s), M_TRUNK)      # door
    _box(bm, (x, y - t - 0.35 * s, z + 5.9 * s), (2.2 * s, 2.0 * s, 1.1 * s), M_TRUNK)       # arch top
    _cone(bm, (x, y, z + 14.2 * s), 0.12 * s, 0.06 * s, 4.0 * s, M_TRUNK, 5)  # flag pole
    _box(bm, (x + 0.9 * s, y, z + 17.4 * s), (1.8 * s, 0.1 * s, 1.0 * s), M_FOAM)  # banner


def _waterfall(bm, x, y, z, s, rng):
    """Cliff slab with a bright falling ribbon and a foam pool — pure landmark drama."""
    _box(bm, (x, y, z + 8.0 * s), (9.0 * s, 2.6 * s, 16.0 * s), M_STATUE,
         tilt=rng.uniform(-0.05, 0.05))
    _box(bm, (x, y + 1.55 * s, z + 8.2 * s), (3.2 * s, 0.4 * s, 15.5 * s), M_FALL)
    _ball(bm, (x, y + 2.4 * s, z + 0.7 * s), 1.9 * s, M_FOAM, squash=0.45)
    _ball(bm, (x, y + 3.6 * s, z + 0.2 * s), 3.2 * s, M_FALL, squash=0.15)


def _statue(bm, kind, x, y, z, s, rng):
    if kind == "monolith":       # tilted ice slab
        _box(bm, (x, y, z + 4.5 * s), (2.2 * s, 1.1 * s, 9.0 * s), M_STATUE,
             tilt=rng.uniform(-0.12, 0.12))
    elif kind == "moai":         # blocky head on a torso, watching the racers
        _box(bm, (x, y, z + 2.2 * s), (3.0 * s, 2.2 * s, 4.4 * s), M_STATUE)
        _box(bm, (x, y, z + 6.2 * s), (2.2 * s, 2.0 * s, 3.6 * s), M_STATUE)
        _box(bm, (x, y + 1.1 * s, z + 5.8 * s), (1.5 * s, 0.6 * s, 1.0 * s), M_STATUE)  # nose
    else:                        # obelisk with an ember tip
        _cone(bm, (x, y, z), 1.6 * s, 0.7 * s, 8.0 * s, M_STATUE, 4)
        _cone(bm, (x, y, z + 8.0 * s), 0.7 * s, 0.0, 1.8 * s, M_ACCENT, 4)


def build_flora(ctx, theme, flora_density=1.0):
    t = ctx["t"]
    f = t["flora"]
    rng = random.Random(ctx["seed"] * 53 + 11)
    bm = bmesh.new()

    def try_place(x, y, band, fn):
        z, d_road = height_at(x, y, ctx)
        if not (band[0] <= d_road <= band[1]):
            return False
        if t.get("water_level") is not None and z < t["water_level"] + 0.5:
            return False
        fn(x, y, z - 0.2)
        return True

    def scatter_global(count, band, fn):
        placed, tries = 0, 0
        while placed < count and tries < count * 15:
            tries += 1
            x = ctx["cx"] + rng.uniform(-TERRAIN_EXTENT * 0.85, TERRAIN_EXTENT * 0.85)
            y = ctx["cy"] + rng.uniform(-TERRAIN_EXTENT * 0.85, TERRAIN_EXTENT * 0.85)
            placed += try_place(x, y, band, fn)
        return placed

    def scatter_roadside(count, band, fn):
        """Walk out sideways from random points ON the road — guarantees the
        narrow near-road bands actually fill up."""
        pts = ctx["coarse"]
        placed, tries = 0, 0
        while placed < count and tries < count * 15:
            tries += 1
            i = rng.randrange(1, len(pts) - 1)
            tx, ty = pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]
            tl = math.hypot(tx, ty) or 1.0
            nx, ny = -ty / tl, tx / tl
            side = rng.choice((-1.0, 1.0))
            d = rng.uniform(*band)
            placed += try_place(pts[i][0] + nx * side * d, pts[i][1] + ny * side * d, band, fn)
        return placed

    ts = f.get("tree_scale", 1.5)  # BIGGER default — dreamy oversized world

    def pick_canopy():
        # mixed forest: a fraction of trees turn "fire" (canopy2) — highland autumn
        return M_CANOPY2 if rng.random() < f.get("canopy2_frac", 0.0) else M_CANOPY

    # SIZE HIERARCHY, not a uniform spread (2026-08-06). `rng.uniform(0.8, 1.7)` gives a
    # crowd of near-identical medium trees — which is exactly what "everything the same
    # size" looks like, and why our woods read as a texture rather than as a place. Both
    # of Boaz's references make the same decision: a FEW hero trees breaking the skyline,
    # many small ones filling under them. That is a power law, so square the roll.
    def hier(lo, hi, bias=2.2):
        return (lo + (hi - lo) * (rng.random() ** bias)) * ts

    n_near = scatter_roadside(int(f["trees"] * 0.45 * flora_density), (30.0, 110.0),
                              lambda x, y, z: _tree(bm, f["tree_kind"], x, y, z,
                                                    hier(0.7, 2.6), rng, pick_canopy()))
    n_far = scatter_global(int(f["trees"] * 0.55 * flora_density), (55.0, 460.0),
                           lambda x, y, z: _tree(bm, f["tree_kind"], x, y, z,
                                                 hier(0.8, 3.4), rng, pick_canopy()))
    n_trees = n_near + n_far
    n_bush = scatter_roadside(int(f["bushes"] * flora_density), (28.0, 90.0),
                              lambda x, y, z: _ball(bm, (x, y, z + 0.5), rng.uniform(1.0, 2.4), M_BUSH))
    n_grass = scatter_roadside(int(f["grass"] * flora_density), (26.0, 60.0),
                               lambda x, y, z: _cone(bm, (x, y, z), rng.uniform(0.4, 0.7), 0.0,
                                                     rng.uniform(0.9, 1.6), M_GRASS, 5))
    n_statues = scatter_roadside(max(2, int(f["statues"] * flora_density)), (34.0, 60.0),
                                 lambda x, y, z: _statue(bm, f["statue_kind"], x, y, z,
                                                         rng.uniform(1.1, 1.9), rng))
    n_falls = scatter_roadside(int(f.get("waterfalls", 0) * max(0.5, flora_density)), (65.0, 170.0),
                               lambda x, y, z: _waterfall(bm, x, y, z, rng.uniform(1.0, 1.7), rng))
    n_castles = scatter_roadside(int(f.get("castles", 0)), (110.0, 260.0),
                                 lambda x, y, z: _castle(bm, x, y, z, rng.uniform(1.5, 2.1), rng))

    # cute meadow details: flower dots + little mushrooms in the near-road band
    def _flower(x, y, z):
        s = rng.uniform(0.5, 0.9)
        _cone(bm, (x, y, z), 0.06 * s, 0.04 * s, 0.9 * s, M_GRASS, 5)
        _ball(bm, (x, y, z + 0.95 * s), 0.22 * s, M_FLOWER, squash=0.8)

    def _mushroom(x, y, z):
        s = rng.uniform(0.6, 1.2)
        _cone(bm, (x, y, z), 0.22 * s, 0.16 * s, 0.7 * s, M_FOAM, 6)
        _ball(bm, (x, y, z + 0.72 * s), 0.5 * s, M_FLOWER, squash=0.55)

    n_flowers = scatter_roadside(int(f.get("flowers", 0) * flora_density), (24.0, 60.0),
                                 lambda x, y, z: _flower(x, y, z))
    n_shrooms = scatter_roadside(int(f.get("mushrooms", 0) * flora_density), (26.0, 80.0),
                                 lambda x, y, z: _mushroom(x, y, z))

    mesh = bpy.data.meshes.new("Flora")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Flora", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_material("MAT_Trunk", f["trunk"]))
    obj.data.materials.append(_material("MAT_Canopy", f["canopy"]))
    obj.data.materials.append(_material("MAT_Bush", f["bush"]))
    obj.data.materials.append(_material("MAT_Grass", f["grass_col"] or f["bush"]))
    obj.data.materials.append(_material("MAT_Statue", f["statue"]))
    obj.data.materials.append(_material("MAT_StatueAccent", f["statue_accent"] or f["statue"],
                                        emission=2.0 if f["statue_accent"] else 0.0))
    obj.data.materials.append(_material("MAT_Fall", _mix(PALETTE["teal"], PALETTE["snow"], 0.35), emission=0.6))
    obj.data.materials.append(_material("MAT_Foam", PALETTE["snow"]))
    obj.data.materials.append(_material("MAT_Canopy2", f.get("canopy2") or f["canopy"]))
    # castle stone: COOL slate greys (indigo-shadow family). Mixing the warm
    # off-white in rendered the walls cream/tan (Boaz: "castle needs to be grey")
    # — greys must lean cool, never warm.
    obj.data.materials.append(_material("MAT_CastleStone", (0.30, 0.30, 0.335)))
    obj.data.materials.append(_material("MAT_CastleDark", (0.115, 0.115, 0.135)))
    obj.data.materials.append(_material("MAT_Flower", _mix(PALETTE["peach"], PALETTE["snow"], 0.25)))
    print(f"[THEME] flora: {n_trees} trees, {n_bush} bushes, {n_grass} grass, "
          f"{n_statues} statues, {n_falls} waterfalls, {n_castles} castles, "
          f"{n_flowers} flowers, {n_shrooms} mushrooms")
    return obj


def build_lava_fissures(ctx, theme):
    """Glowing cracks in the basalt — the signature of the lava world.

    Each fissure is a random walk across the terrain whose heading is nudged by fbm,
    so it snakes like a real cooling fracture instead of wandering aimlessly. Every
    segment lays TWO ribbons: a wide dim red one and a narrow white-hot core. That
    pairing is what reads as "glowing crack" — a single flat orange strip reads as
    paint, because real emission has a hot centre and a falloff.

    Cracks sit slightly proud of the terrain so they never z-fight, and are kept out
    of the road corridor: they are scenery, and the car must never appear to drive
    through molten rock it cannot actually interact with.

    Cosmetic only — the installer gives "Fissures" no collider.
    """
    t = ctx["t"]
    cfg = t.get("fissures")
    if not cfg:
        return None

    rng = random.Random(ctx["seed"] * 91 + 17)
    bm = bmesh.new()

    # Two material slots: 0 = outer glow, 1 = hot core.
    outer_faces, core_faces = [], []

    def strip(x0, y0, x1, y1, half, store):
        dx, dy = x1 - x0, y1 - y0
        seg = math.hypot(dx, dy)
        if seg < 0.01:
            return
        nx, ny = -dy / seg * half, dx / seg * half
        pts = []
        for (px, py) in ((x0 + nx, y0 + ny), (x0 - nx, y0 - ny),
                         (x1 - nx, y1 - ny), (x1 + nx, y1 + ny)):
            pz, _ = height_at(px, py, ctx)
            pts.append(bm.verts.new((px, py, pz + 0.35)))
        try:
            store.append(bm.faces.new(pts))
        except ValueError:
            pass          # duplicate face where two cracks overlap — harmless

    made = 0
    for _ in range(cfg["count"] * 6):
        if made >= cfg["count"]:
            break
        x = ctx["cx"] + rng.uniform(-TERRAIN_EXTENT * 0.8, TERRAIN_EXTENT * 0.8)
        y = ctx["cy"] + rng.uniform(-TERRAIN_EXTENT * 0.8, TERRAIN_EXTENT * 0.8)
        z, d_road = height_at(x, y, ctx)
        if d_road < FISSURE_KEEPOUT or z > t["snowline"] * 0.7:
            continue      # not on the road, not up the black peaks
        made += 1

        # walk this crack, plus any forks it spawns
        walks = [(x, y, rng.uniform(0, math.tau), cfg["steps"], cfg["width"])]
        while walks:
            wx, wy, head, steps, width = walks.pop()
            for s in range(steps):
                head += _fbm(Vector((wx * 0.004, wy * 0.004, 0.0)), octaves=2) * 0.9
                step_len = rng.uniform(7.0, 14.0)
                nx2, ny2 = wx + math.cos(head) * step_len, wy + math.sin(head) * step_len

                _, d2 = height_at(nx2, ny2, ctx)
                if d2 < FISSURE_KEEPOUT:
                    break

                # cracks taper towards their ends, like real fractures
                taper = 1.0 - (s / max(1, steps)) * 0.65
                half = width * 0.5 * taper
                strip(wx, wy, nx2, ny2, half, outer_faces)
                strip(wx, wy, nx2, ny2, half * 0.34, core_faces)

                if len(walks) < 3 and rng.random() < cfg["branch"]:
                    walks.append((nx2, ny2, head + rng.choice((-1, 1)) * rng.uniform(0.6, 1.2),
                                  max(4, steps // 3), width * 0.6))
                wx, wy = nx2, ny2

    if not outer_faces and not core_faces:
        bm.free()
        print("[THEME] fissures: no valid ground found — skipped")
        return None

    for f in core_faces:
        f.material_index = 1

    mesh = bpy.data.meshes.new("Fissures")
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj = bpy.data.objects.new("Fissures", mesh)
    bpy.context.collection.objects.link(obj)

    # Outer is red at moderate emission; the core is pushed towards peach and much
    # brighter, so bloom picks out the centreline of every crack.
    obj.data.materials.append(_material("MAT_Fissure", PALETTE["red"], emission=3.0))
    obj.data.materials.append(
        _material("MAT_FissureCore", _mix(PALETTE["red"], PALETTE["peach"], 0.65), emission=9.0))

    print(f"[THEME] fissures: {made} crack networks, {len(outer_faces)} segments")
    return obj


def build_water(ctx, theme):
    t = ctx["t"]
    if t["water_level"] is None:
        return None

    # THE RULE: water never floods the racing surface. A theme's water_level is an artistic
    # preference; the road's lowest point is a hard constraint. pirate_shore asks for -3.0,
    # but this lap dips below that and the sea swallowed a whole sector — undrivable, and
    # invisible from any top-down preview.
    # 2.5 m, not 1.5 (2026-08-08, Boaz: "the road goes under the water"). The lowest
    # centreline sample is the top of the road, but the slab has thickness, the outer
    # edge banks lower than the centre, and the tide band sits right at `level` — so a
    # 1.5 m margin let the sea LAP the tarmac at the lowest sector even though it never
    # technically flooded the centreline. 2.5 m puts clear air under the whole road.
    WATER_CLEARANCE = 2.5
    level = t["water_level"]
    road_min = ctx.get("road_min_z")
    if road_min is not None and level > road_min - WATER_CLEARANCE:
        level = road_min - WATER_CLEARANCE
        print(f"[THEME] water: lowered {t['water_level']:.1f} -> {level:.1f} "
              f"to clear the road (lowest tarmac {road_min:.1f})")

    # ── DEPTH BANDS, not one flat colour (2026-08-06, from Boaz's reference painting) ──
    # This used to be a single quad painted `PALETTE["teal"]` — hardcoded, so the theme's
    # own water colour was never read by anything and every sea in every world was the
    # same shared teal.
    #
    # The reference makes a different decision, and it is the strongest one in the image:
    # water is FOUR bands — pale foam at the wave line, a bright saturated shallow, a mid
    # teal, then deep blue. The shallow band is the most saturated note in the whole
    # painting, and it is small. That is what makes the sea read as a place with a floor
    # instead of a coloured plane.
    #
    # Cheap by construction: a flat grid, one object, four materials, coloured by the
    # TERRAIN DEPTH under each cell. No new geometry in the world, no shader, no texture —
    # the illusion comes from value grouping, which is the whole "rich but cheap" trade.
    bands = t.get("water_bands") or [PALETTE["teal"]] * 4
    depths = t.get("water_band_depths", (1.5, 6.0, 18.0))

    e = TERRAIN_EXTENT
    cx, cy = ctx["cx"], ctx["cy"]
    # 160, not 64 (2026-08-07). At 64 the cell is 2400/64 = 37.5 m, and since the mesh is
    # culled to submerged cells that cell size became a VISIBLE, axis-aligned staircase
    # along the entire shoreline — the "still square" Boaz reported. 160 puts the cell at
    # 15 m, and the margin below hides what is left under the beach.
    RES = 160
    step = (2 * e) / RES

    verts, faces, mats, depths_seen = [], [], [], []
    for j in range(RES + 1):
        for i in range(RES + 1):
            verts.append((cx - e + i * step, cy - e + j * step, level))
    # ONLY WHERE THERE IS ACTUALLY SEA (2026-08-06). This started as a full square plane
    # on the theory that terrain hides the land part anyway. It does not always: the plane
    # is 2 400 m wide at a fixed height, so from an elevated camera it sweeps across the
    # frame and washes everything in front of it — that was the cyan haze over the road in
    # the hero renders, while the low drive camera looked perfectly fine. A plane that
    # only exists over water cannot do that, and it drops ~4 k dead faces.
    # 6 m of overlap, not 0.5 (2026-08-07). The cull has to end UNDER THE BEACH, not at the
    # waterline. Cutting exactly at the waterline put the stepped edge in the one place
    # nothing covers it; letting the plane run 6 m up the shore tucks every step beneath
    # sand the player never sees through. Cheap: a few hundred hidden quads.
    LAND_MARGIN = 6.0
    for j in range(RES):
        for i in range(RES):
            gx = cx - e + (i + 0.5) * step
            gy = cy - e + (j + 0.5) * step
            ground, _ = height_at(gx, gy, ctx)
            d = level - ground
            if d < -LAND_MARGIN:
                continue                      # dry land — no sea here
            a = j * (RES + 1) + i
            faces.append((a, a + 1, a + RES + 2, a + RES + 1))
            depths_seen.append(d)
            mats.append(0 if d < depths[0] else 1 if d < depths[1] else 2 if d < depths[2] else 3)

    mesh = bpy.data.meshes.new("Water")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    for poly, mi in zip(mesh.polygons, mats):
        poly.material_index = mi

    obj = bpy.data.objects.new("Water", mesh)
    bpy.context.collection.objects.link(obj)
    for idx, col in enumerate(bands[:4]):
        m = _material(f"MAT_Water{idx}", col)
        # The shallows are the glassiest — that is where the light comes back at you.
        m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = \
            0.08 + idx * 0.06
        obj.data.materials.append(m)
    # Report only SUBMERGED cells — cells over land are hidden by terrain, and counting
    # them made the first run look like a 4046-cell foam sea when the real water was 50.
    wet = [c for c, d in zip(mats, depths_seen) if d > 0.0]
    counts = [wet.count(k) for k in range(4)]
    print(f"[THEME] water: {RES}x{RES} plane, {len(wet)} submerged cells, "
          f"per band {counts}")
    return obj


def build_nessie(ctx, theme):
    """The Loch Ness monster — three humps, a rising neck and a friendly head,
    half-submerged in the biggest reachable loch. Mesh verts are LOCAL and the
    object carries the location, so Unity's NessieSwim can rotate it around its
    own pivot (the installer adds the swim — cosmetic only, no collider).
    Model faces Blender -Y, which converts to Unity +Z = LookRotation forward."""
    t = ctx["t"]
    if not t.get("nessie"):
        return None
    rng = random.Random(ctx["seed"] * 37 + 5)
    wl = t["water_level"]
    spot = None
    for _ in range(400):
        x = ctx["cx"] + rng.uniform(-TERRAIN_EXTENT * 0.55, TERRAIN_EXTENT * 0.55)
        y = ctx["cy"] + rng.uniform(-TERRAIN_EXTENT * 0.55, TERRAIN_EXTENT * 0.55)
        z, d_road = height_at(x, y, ctx)
        if z < wl - 2.5 and 70.0 <= d_road <= 420.0:
            spot = (x, y)
            break
    if spot is None:
        print("[THEME] nessie: no deep loch found — skipped")
        return None

    bm = bmesh.new()
    M_BODY, M_EYE = 0, 1
    s = 2.2  # she's a landmark, not a duck
    # three humps arcing behind (toward +Y = her back)
    _ball(bm, (0, 4.5 * s, 0.4 * s), 2.6 * s, M_BODY, squash=0.75)
    _ball(bm, (0, 9.0 * s, 0.2 * s), 2.1 * s, M_BODY, squash=0.7)
    _ball(bm, (0, 12.6 * s, 0.0), 1.6 * s, M_BODY, squash=0.65)
    # neck rising ahead of the humps, leaning forward (-Y), then the head
    _cone(bm, (0, 0.0, -0.5 * s), 1.5 * s, 0.7 * s, 7.5 * s, M_BODY, 8)
    _ball(bm, (0, -1.6 * s, 7.6 * s), 1.35 * s, M_BODY, squash=0.8)
    _box(bm, (0, -2.9 * s, 7.5 * s), (1.4 * s, 1.6 * s, 1.1 * s), M_BODY)  # snout
    for ex in (-0.55, 0.55):  # friendly eyes
        _box(bm, (ex * s, -2.3 * s, 8.1 * s), (0.35 * s, 0.3 * s, 0.35 * s), M_EYE)

    mesh = bpy.data.meshes.new("Nessie")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Nessie", mesh)
    obj.location = (spot[0], spot[1], wl - 0.6)  # humps half under the surface
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_material("MAT_Nessie", _mix(PALETTE["teal"], PALETTE["dark"], 0.55)))
    obj.data.materials.append(_material("MAT_NessieEye", PALETTE["snow"]))
    print(f"[THEME] nessie swimming at ({spot[0]:.0f}, {spot[1]:.0f})")
    return obj


def build_clouds(ctx, theme):
    """FOAM SKY (Boaz 2026-07-24: "more complex, diverse sizes and shapes, big
    white like foam"): three cloud species — thin wisps, mid puffs, and huge
    towering cumulus — each an elongated cauliflower clump of balls. Upward
    faces are bright foam-white, undersides shaded, plus a warm sun ball.
    GEOMETRY so it exports to Unity. Cosmetic: never give 'Clouds' a collider."""
    t = ctx["t"]
    spec = t.get("clouds")
    if not spec:
        return None
    rng = random.Random(ctx["seed"] * 91 + 7)
    bm = bmesh.new()
    M_CLOUD, M_SHADE, M_SUN = 0, 1, 2
    counts = {"wisp": 0, "puff": 0, "tower": 0}
    for _ in range(spec.get("count", 18)):
        cx = ctx["cx"] + rng.uniform(-750.0, 750.0)
        cy = ctx["cy"] + rng.uniform(-750.0, 750.0)
        cz = rng.uniform(*spec.get("height", (130.0, 190.0)))
        # FEWER AND BIGGER (2026-08-06). The species mix was written for ~22 clouds; at a
        # count of 6 the same 30/42/28 roll yields mostly WISPS, which at 750 m out read
        # as grey chips rather than sky. `scale` lets a theme buy the reference's sky —
        # three or four enormous, calm, low-contrast masses — and `tower_bias` stops the
        # dice from spending a small budget on the smallest species.
        scale = spec.get("scale", 1.0)
        bias = spec.get("tower_bias", 0.0)
        roll = rng.random() * (1.0 - bias) + bias
        if roll < 0.3:      # wisp — small, flat, stretched thin
            base, balls, vspread, squash = rng.uniform(8.0, 16.0), rng.randint(2, 3), 2.0, (0.28, 0.42)
            counts["wisp"] += 1
        elif roll < 0.72:   # puff — the everyday cloud
            base, balls, vspread, squash = rng.uniform(18.0, 34.0), rng.randint(4, 7), 7.0, (0.45, 0.6)
            counts["puff"] += 1
        else:               # tower — BIG foam cumulus piling upward
            base, balls, vspread, squash = rng.uniform(40.0, 68.0), rng.randint(9, 14), 0.0, (0.55, 0.8)
            vspread = base * 0.55
            counts["tower"] += 1
        base *= scale
        vspread *= scale
        stretch = rng.uniform(1.0, 2.2)
        ax = rng.uniform(0.0, math.pi)
        dx, dy = math.cos(ax), math.sin(ax)
        for k in range(balls):
            along = rng.uniform(-base, base) * stretch
            side = rng.uniform(-base * 0.5, base * 0.5)
            lift = vspread * (k / max(1, balls - 1)) * rng.uniform(0.4, 1.0)
            # clumps taper toward the ends — cauliflower, not sausage
            r = rng.uniform(base * 0.35, base * 0.75) * (1.0 - 0.35 * abs(along) / (base * stretch + 1.0))
            _ball(bm, (cx + dx * along - dy * side, cy + dy * along + dx * side, cz + lift),
                  max(3.0, r), M_CLOUD, squash=rng.uniform(*squash))
    # the sun, low to the south — in Unity menu 65's bloom turns it into beams
    # THE SUN BALL IS A 20-FACE ICOSPHERE, i.e. a visible HEXAGON in the sky, and at
    # this size it is the single least "well made" object in any frame (Boaz 2026-08-06:
    # "uniformity of language ... everything in place, well made"). Nothing else in the
    # scene carries facets that large relative to its screen size, so it breaks the one
    # rule that makes a stylized frame read as finished. Themes that want a clean sky —
    # like the diorama reference, which has no sun disc at all — switch it off.
    if spec.get("sun", True):
        _ball(bm, (ctx["cx"] + 320.0, ctx["cy"] - 520.0, 220.0), 34.0, M_SUN, squash=1.0)

    # foam shading: sun-facing tops bright white, undersides softly shaded
    bm.normal_update()
    for f in bm.faces:
        if f.material_index == M_CLOUD and f.normal.z < -0.12:
            f.material_index = M_SHADE

    mesh = bpy.data.meshes.new("Clouds")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Clouds", mesh)
    bpy.context.collection.objects.link(obj)

    # CLOUDS NEVER CAST SHADOWS (2026-08-06) — this is THE "cyan road" bug.
    #
    # Clouds are real geometry, so they cast real shadows. Scaling them up for the diorama
    # look (×1.9, lifted to 520–700 m) put a 250 m-wide cloud over the start of the lap, and
    # the tarmac under it received no sun at all — only ambient, which on this world is a
    # saturated cyan sky dome. Hence a flat cyan wash across the road that moved with the
    # camera position, not with any material.
    #
    # It cost five wrong hypotheses (water plane, inverted normals, z-fighting, buried
    # camera, and a shadow test that was itself broken — it disabled `use_shadow` inside
    # setup_world, and setup_sun creates the sun AFTERWARDS, so the real sun always kept
    # its shadows). What finally settled it was a ray cast from the lit surface toward the
    # sun, which named the blocker outright: `Clouds`.
    #
    # A hard cloud shadow across the racing line is also just bad for the game — it darkens
    # the one surface the player reads at speed. Sky decoration does not get to light the
    # track. Unity's installer must keep this off too (ShadowCastingMode.Off on Clouds).
    obj.visible_shadow = False
    # soft self-glow: foam-WHITE against the brooding sky (grey lighting alone
    # rendered them dull concrete — verified in clouds_preview.png).
    # `cloud_col` overrides it for themes whose sky is not blue-grey: white foam
    # under a red ash sky reads as a weather system in the wrong world.
    cloud_col = ctx["t"].get("cloud_col") or PALETTE["snow"]
    obj.data.materials.append(_material("MAT_Cloud", cloud_col, emission=1.2))
    obj.data.materials.append(_material(
        "MAT_CloudShade", spec.get("color") or _mix(cloud_col, PALETTE["indigo"], 0.4)))
    obj.data.materials.append(_material("MAT_Sun", PALETTE["peach"], emission=4.0))
    print(f"[THEME] clouds: {counts['tower']} towers, {counts['puff']} puffs, "
          f"{counts['wisp']} wisps + sun")
    return obj


def build_horizon_ring(ctx, theme):
    """Two rings of jagged ridge silhouettes BEYOND the terrain edge, tinted toward the
    sky's horizon colour — aerial perspective built as geometry.

    WHY (Boaz 2026-08-10, the research directive: "methods that plant imagery in the
    background to create depth and believability"). Our world ends at TERRAIN_EXTENT and
    the sky begins: from a low camera the ground plane meets the sky in a hard line, which
    is exactly what makes a scene read as a diorama on a table. Every landscape game fakes
    the next hundred kilometres with layered backdrop silhouettes — the N64/PS1 racers did
    it with painted cylinders, stylized games do it with fog-tinted ridge cards. The rule
    that sells it is the TINT PROGRESSION: each layer sits closer to the horizon colour
    than the one before, so the eye reads atmosphere thickness, i.e. distance.

    Costs ~500 tris and 2 materials for the whole illusion. The ridges are lit geometry,
    but their albedo is pre-mixed toward the horizon colour so they cannot come out darker
    than the haze in front of them.

    shadow rule: visible_shadow = False — the cloud-shadow bug taught us that any big
    high mesh WILL find a way to shade the road.
    """
    t = ctx["t"]
    atmos = t.get("atmos") or {}
    horizon = atmos.get("horizon", t.get("sky", (0.7, 0.6, 0.55)))
    if isinstance(horizon, str):
        horizon = hex_to_linear(horizon)
    # the ridge's own base colour: the theme's distant-mass hue if it has one
    body = t.get("high") or t.get("rock") or t.get("ground") or (0.3, 0.3, 0.3)

    rng = random.Random(ctx["seed"] * 17 + 3)
    mesh = bpy.data.meshes.new("Horizon")
    obj = bpy.data.objects.new("Horizon", mesh)
    bpy.context.collection.objects.link(obj)
    obj.visible_shadow = False

    verts, faces, mats = [], [], []

    def ring(radius, n_pts, h_lo, h_hi, mat_idx, phase):
        base_i = len(verts)
        # 2-3 broad massifs + fbm detail, so the skyline has structure rather than teeth
        p1, p2 = rng.random() * math.tau, rng.random() * math.tau
        for i in range(n_pts):
            a = i / n_pts * math.tau
            broad = 0.5 + 0.28 * math.sin(a * 2 + p1) + 0.22 * math.sin(a * 3 + p2)
            detail = _fbm(Vector((math.cos(a) * 6.0 + phase, math.sin(a) * 6.0, 0.0)))
            h = h_lo + (h_hi - h_lo) * max(0.12, broad + detail * 0.35)
            x = ctx["cx"] + math.cos(a) * radius
            y = ctx["cy"] + math.sin(a) * radius
            verts.append((x, y, -25.0))
            verts.append((x, y, h))
        for i in range(n_pts):
            j = (i + 1) % n_pts
            a0, a1 = base_i + i * 2, base_i + j * 2
            faces.append((a0, a1, a1 + 1, a0 + 1))   # inward-facing wall
            mats.append(mat_idx)

    # near ring: darker, more of the theme's own hue; far ring: taller and nearly sky.
    # Heights raised 2026-08-10: from a 1.6 m drive camera the playfield's own hills
    # occluded most of the original ridgeline — the backdrop has to PEEK OVER the world
    # it stands behind, or it may as well not exist.
    ring(TERRAIN_EXTENT * 1.28, 150, 150.0, 430.0, 0, 0.0)
    ring(TERRAIN_EXTENT * 1.62, 110, 280.0, 680.0, 1, 40.0)

    mesh.from_pydata(verts, [], faces)
    mesh.update()
    for poly, mi in zip(mesh.polygons, mats):
        poly.material_index = mi
        poly.use_smooth = True     # a silhouette layer must not facet — it fakes air
    obj.data.materials.append(_material("MAT_HorizonNear", _mix(body, horizon, 0.55)))
    obj.data.materials.append(_material("MAT_HorizonFar", _mix(body, horizon, 0.80)))
    print(f"[THEME] horizon ring: 2 layers, {len(faces)} quads, tinted "
          f"55%/80% toward the horizon colour")
    return obj


def build_environment(centerline, theme, seed=7, rock_density=1.0, peak_scale=1.0,
                      flora_density=1.0, modes=None, center_peak=0.0):
    if theme not in THEMES:
        raise ValueError(f"Unknown theme {theme!r} (have: {', '.join(THEMES)})")
    print(f"[THEME] building '{theme}' (seed {seed}, rocks x{rock_density}, "
          f"peaks x{peak_scale}, flora x{flora_density}, center peak {center_peak:.0f}m)")
    ctx = make_ctx(centerline, theme, seed, peak_scale, modes)
    ctx["center_peak"] = center_peak
    # loop radius — sets how wide the central mountain spreads
    pts = ctx["coarse"]
    ctx["loop_r"] = max(80.0, sum(math.hypot(p[0] - ctx["cx"], p[1] - ctx["cy"])
                                  for p in pts) / max(1, len(pts)))
    build_terrain(ctx, theme)
    build_rocks(ctx, theme, rock_density)
    build_flora(ctx, theme, flora_density)
    # The Caribbean flagship: 9 families x 5-6 variants, placed by rule rather than
    # sprinkled (TERRAIN_AND_TRACK_GENERATION.md §3.4). Merges into Flora/Rocks so
    # the installer's collider recipe is untouched. Must run AFTER build_flora and
    # build_rocks — it merges into the meshes they create.
    if theme == "pirate_shore":
        try:
            from lap_pirate import build_pirate_world
            build_pirate_world(ctx, centerline, lambda x, y: height_at(x, y, ctx),
                               seed, density=flora_density)
        except Exception:
            import traceback
            print("[PIRATE] ERROR: flagship world build failed:")
            traceback.print_exc()
    build_water(ctx, theme)
    build_lava_fissures(ctx, theme)
    build_clouds(ctx, theme)
    build_nessie(ctx, theme)
    build_horizon_ring(ctx, theme)
    world = bpy.context.scene.world or bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (*THEMES[theme]["sky"], 1.0)
        bg.inputs[1].default_value = 1.0
    return theme
