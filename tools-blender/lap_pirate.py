"""lap_pirate.py — the Caribbean flagship world.

Boaz's brief (2026-08-05), mapped onto the family/variant/role engine in
lap_scatter.py:

    white sand, virgin beaches, deep turquoise water   -> theme colours + shore_tilt
    coconut palms at VARYING HEIGHTS, thick greenery   -> `palm` x6, `thicket` x5
    wooden bridges, twisting climbs and drops          -> track pieces (validator)
    colourful parrots                                  -> `parrot` accent x4
    a WRECKED SHIP that became part of the track       -> `wreck_gate`  role: gate
    a mountain whose cave mouth is a giant SKULL       -> `skull_cave`  role: landmark
    fire                                               -> `brazier` accent x3
    a huge VOLCANO in the background, erupting         -> `volcano`    role: horizon
    "consideration of the far background"              -> horizon role + §3.1 layering

The point of the exercise: NINE families, 5-6 silhouettes each, placed by rule —
not hundreds of unique props. Density is texture; the three big pieces (gate,
landmark, horizon) are the story, and each is placed so the player cannot miss it.

Geometry is silhouette-first (LLM_3D_DIRECTOR §2): bold shapes, no surface detail.
At 44 m/s nothing under half a metre resolves anyway (§3.2).
"""

import math
import random

import bmesh
from mathutils import Vector

from lap_theme import PALETTE, WORLD, _ball, _material, _mix

W = WORLD["pirate_shore"]

# ---------------------------------------------------------------- materials
# One shared list for every pirate mesh so the sinks batch. Index = M_* below.
M_TRUNK, M_FROND, M_LEAF, M_SAND, M_WOOD, M_WOODL = 0, 1, 2, 3, 4, 5
M_BONE, M_FIRE, M_ROCK, M_LAVA, M_SAIL, M_BIRD = 6, 7, 8, 9, 10, 11


def pirate_materials():
    """Hybrid palette rule (2026-08-05): tropical hue family, APEX values —
    high contrast, cool shadows, and NO meaning-hue on scenery."""
    return [
        # THE WORLD'S OWN PALETTE (2026-08-06). These twelve materials are what the
        # player actually looks at — 686 placements, 325 of them palms — and every one
        # of them used to be a `_mix()` of the seven shared crayons. Since that set has
        # no green in it, the fronds came out TURQUOISE and the island read as "beige
        # and cyan" no matter what the terrain underneath was painted. Fixing
        # lap_theme's palette alone left this untouched and the render proved it.
        ("MAT_PalmTrunk", W["driftwood"], 0.0),
        ("MAT_Frond", W["foliage"], 0.0),
        ("MAT_Leaf", W["canopy"], 0.0),
        ("MAT_Sand", W["sand_bright"], 0.0),
        ("MAT_Wood", _mix(W["driftwood"], PALETTE["dark"], 0.35), 0.0),
        ("MAT_WoodLight", W["driftwood"], 0.0),
        ("MAT_Bone", _mix(PALETTE["snow"], W["sand_bright"], 0.25), 0.0),
        ("MAT_Fire", _mix(PALETTE["peach"], PALETTE["red"], 0.30), 3.0),
        ("MAT_ShoreRock", W["headland"], 0.0),
        ("MAT_Lava", _mix(PALETTE["red"], PALETTE["peach"], 0.25), 2.2),
        ("MAT_Sail", _mix(PALETTE["snow"], W["sand_bright"], 0.35), 0.0),
        ("MAT_Bird", _mix(PALETTE["peach"], PALETTE["snow"], 0.20), 0.0),
    ]


# ---------------------------------------------------------------- primitives

def _limb(bm, p0, p1, w0, w1, mat, sides=4):
    """A tapered prism from p0 to p1 — the workhorse of this whole module.

    Trunks, fronds, ship ribs, masts, teeth and lava streaks are all one of these.
    Angular by construction (4 sides), which is what ART_DIRECTION §1 asks for:
    chamfers and facets, never soft blobs.
    """
    a, b = Vector(p0), Vector(p1)
    d = b - a
    if d.length < 1e-5:
        return
    d.normalize()
    up = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    u = d.cross(up).normalized()
    v = d.cross(u).normalized()
    ring0, ring1 = [], []
    for i in range(sides):
        t = 2 * math.pi * i / sides + math.pi / sides
        c, s = math.cos(t), math.sin(t)
        ring0.append(bm.verts.new(a + (u * c + v * s) * w0))
        ring1.append(bm.verts.new(b + (u * c + v * s) * w1))
    for i in range(sides):
        j = (i + 1) % sides
        f = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
        f.material_index = mat
    for ring in (ring0, ring1[::-1]):
        try:
            bm.faces.new(ring).material_index = mat
        except ValueError:
            pass


def _rot(x, y, yaw):
    c, s = math.cos(yaw), math.sin(yaw)
    return x * c - y * s, x * s + y * c


def _at(o, yaw, lx, ly, lz):
    """Local (forward, left, up) -> world. Local +X is the object's FRONT."""
    rx, ry = _rot(lx, ly, yaw)
    return (o[0] + rx, o[1] + ry, o[2] + lz)


# ---------------------------------------------------------------- families

# (height multiplier, lean degrees, frond count, frond droop)
PALM_V = [(0.62, 6, 7, 0.55), (1.00, 13, 8, 0.62), (1.48, 9, 8, 0.70),
          (1.66, 31, 7, 0.78), (1.14, 45, 9, 0.60), (0.38, 15, 5, 0.42)]


def build_palm(bm, v, o, s, yaw, rng):
    """Coconut palm — the brief asks explicitly for VARYING HEIGHTS, so height and
    lean are the two axes the six variants move along. A grove of identical palms
    is the single fastest way to make a world look procedural."""
    hmul, lean, fronds, droop = PALM_V[v % len(PALM_V)]
    H = 9.5 * hmul * s
    lr = math.radians(lean)
    segs = 5
    r0 = 0.40 * s * (0.7 + 0.3 * hmul)
    prev = o
    for i in range(segs):
        t1 = (i + 1) / segs
        off = math.sin(lr) * H * (t1 ** 1.6)
        nxt = _at(o, yaw, off, 0.0, H * t1)
        _limb(bm, prev, nxt, r0 * (1 - 0.5 * (i / segs)), r0 * (1 - 0.5 * t1), M_TRUNK)
        prev = nxt
    crown = prev
    # a canopy core so the crown reads as MASS, not as a spider — thin radiating
    # sticks disappeared at distance in the first flagship render (2026-08-05)
    _ball(bm, (crown[0], crown[1], crown[2] + 0.35 * s), 1.15 * s * (0.7 + 0.3 * hmul),
          M_LEAF, squash=0.55)
    for k in range(fronds):
        a = 2 * math.pi * k / fronds + rng.uniform(-0.25, 0.25)
        L = 4.4 * s * (0.75 + 0.45 * hmul)
        mid = (crown[0] + math.cos(a) * L * 0.55,
               crown[1] + math.sin(a) * L * 0.55,
               crown[2] + L * 0.26)
        tip = (crown[0] + math.cos(a) * L,
               crown[1] + math.sin(a) * L,
               crown[2] - L * droop * 0.75)
        _limb(bm, crown, mid, 0.55 * s, 0.95 * s, M_FROND, sides=3)
        _limb(bm, mid, tip, 0.95 * s, 0.08 * s, M_FROND, sides=3)
    if hmul > 0.5:                      # coconuts, only on grown palms
        for k in range(rng.randint(2, 4)):
            a = rng.uniform(0, 6.28)
            _ball(bm, (crown[0] + math.cos(a) * 0.5 * s,
                       crown[1] + math.sin(a) * 0.5 * s,
                       crown[2] - 0.45 * s), 0.30 * s, M_LEAF, squash=0.95)


THICKET_V = [(4, 1.0), (6, 1.35), (3, 0.72), (7, 1.6), (5, 0.9)]


def build_thicket(bm, v, o, s, yaw, rng):
    """Thick tropical undergrowth — clustered squashed blobs at mixed scale."""
    count, scale = THICKET_V[v % len(THICKET_V)]
    for i in range(count):
        a = rng.uniform(0, 6.28)
        d = rng.uniform(0, 2.6) * s * scale
        r = rng.uniform(1.7, 3.6) * s * scale     # "thick vegetation" means MASS
        _ball(bm, (o[0] + math.cos(a) * d, o[1] + math.sin(a) * d,
                   o[2] + r * 0.45), r, M_LEAF if i % 3 else M_FROND,
              squash=rng.uniform(0.5, 0.78))


ROCK_V = [(1, 1.0, 0.55), (2, 0.8, 0.45), (3, 0.65, 0.62), (1, 1.5, 0.38), (2, 1.15, 0.7)]


def build_shore_rock(bm, v, o, s, yaw, rng):
    count, scale, squash = ROCK_V[v % len(ROCK_V)]
    for i in range(count):
        a = rng.uniform(0, 6.28)
        d = rng.uniform(0, 1.6) * s * scale
        r = rng.uniform(1.6, 3.4) * s * scale
        _ball(bm, (o[0] + math.cos(a) * d, o[1] + math.sin(a) * d, o[2] + r * 0.2),
              r, M_ROCK, squash=squash)


WRECK_V = [(11.0, 14, True), (8.0, -22, False), (14.0, 8, True), (9.5, 31, False)]


def build_small_wreck(bm, v, o, s, yaw, rng):
    """A beached longboat — hull ribs half-buried in sand. Accent, not the hero."""
    L, tilt, mast = WRECK_V[v % len(WRECK_V)]
    L *= s
    tr = math.radians(tilt)
    keel0 = _at(o, yaw, -L * 0.5, 0, 0.3 * s)
    keel1 = _at(o, yaw, L * 0.5, 0, 0.3 * s + math.sin(tr) * L * 0.4)
    _limb(bm, keel0, keel1, 0.5 * s, 0.35 * s, M_WOOD)
    ribs = 6
    for i in range(ribs):
        t = (i + 0.5) / ribs
        w = math.sin(math.pi * t) * 2.6 * s
        hgt = math.sin(math.pi * t) * 2.2 * s
        cx = -L * 0.5 + L * t
        cz = 0.3 * s + math.sin(tr) * L * 0.4 * t
        for side in (-1, 1):
            _limb(bm, _at(o, yaw, cx, 0, cz),
                  _at(o, yaw, cx, side * w, cz + hgt), 0.22 * s, 0.13 * s, M_WOOD, 3)
    if mast:
        base = _at(o, yaw, -L * 0.1, 0, 0.3 * s)
        top = _at(o, yaw, -L * 0.1 + math.sin(tr) * 5 * s, 0, 0.3 * s + 7.0 * s)
        _limb(bm, base, top, 0.32 * s, 0.16 * s, M_WOOD)


BRAZIER_V = [(2.6, 1.0), (3.6, 1.25), (1.9, 0.8)]


def build_brazier(bm, v, o, s, yaw, rng):
    """Fire (brief item 13). The only emissive at ground level, so it reads as the
    warm point in a cool frame — ART_DIRECTION §1.3, emissives do the warming."""
    H, w = BRAZIER_V[v % len(BRAZIER_V)]
    H *= s
    _limb(bm, o, (o[0], o[1], o[2] + H), 0.30 * s * w, 0.42 * s * w, M_WOOD)
    bowl = (o[0], o[1], o[2] + H)
    _ball(bm, (bowl[0], bowl[1], bowl[2] + 0.2 * s), 0.75 * s * w, M_WOOD, squash=0.5)
    for k in range(3):
        a = rng.uniform(0, 6.28)
        lean = 0.35 * s
        _limb(bm, (bowl[0], bowl[1], bowl[2] + 0.3 * s),
              (bowl[0] + math.cos(a) * lean, bowl[1] + math.sin(a) * lean,
               bowl[2] + (1.8 + 0.7 * k) * s * w), 0.55 * s * w, 0.04 * s, M_FIRE, 3)


PARROT_V = [(1.0, 0), (0.85, 1), (1.15, 2), (0.95, 3)]


def build_parrot(bm, v, o, s, yaw, rng):
    """Colourful parrots — perched, tiny, high in the frame. Cosmetic only.
    Motion belongs to Unity's AmbientWildlife, not to baked geometry."""
    sc, tone = PARROT_V[v % len(PARROT_V)]
    s = s * sc * 0.55
    perch = (o[0], o[1], o[2])
    _ball(bm, perch, 0.55 * s, M_BIRD, squash=0.75)
    _ball(bm, (perch[0], perch[1], perch[2] + 0.55 * s), 0.34 * s, M_BIRD, squash=0.9)
    tail = _at(perch, yaw, -1.5 * s, 0, -0.1 * s)
    _limb(bm, perch, tail, 0.22 * s, 0.05 * s, M_FIRE if tone % 2 else M_FROND, 3)
    beak = _at(perch, yaw, 0.55 * s, 0, 0.55 * s)
    _limb(bm, (perch[0], perch[1], perch[2] + 0.55 * s), beak, 0.14 * s, 0.02 * s, M_FIRE, 3)


def build_skull_cave(bm, v, o, s, yaw, rng):
    """THE LANDMARK: a headland whose cave mouth is a giant skull.

    Built facing local +X, and lap_scatter turns it toward the road (face_viewer),
    because a skull pointing away from the track is worth exactly nothing.

    Silhouette rule (§3.2): the read must survive at 400 m. So the features are
    enormous and few — brow, two black sockets, a nasal void, and a mouth you can
    actually drive into. No surface detail anywhere.
    """
    R = 34.0 * s
    _ball(bm, (o[0], o[1], o[2] + R * 0.52), R, M_ROCK, squash=0.92)
    _ball(bm, _at(o, yaw, R * 0.18, 0, R * 0.30), R * 0.80, M_BONE, squash=0.86)
    # brow ridge
    _limb(bm, _at(o, yaw, R * 0.62, -R * 0.62, R * 0.62),
          _at(o, yaw, R * 0.62, R * 0.62, R * 0.62), R * 0.17, R * 0.17, M_BONE, 4)
    # eye sockets — pure void, the strongest shape in the whole silhouette
    for side in (-1, 1):
        _limb(bm, _at(o, yaw, R * 0.86, side * R * 0.30, R * 0.44),
              _at(o, yaw, R * 0.30, side * R * 0.30, R * 0.44),
              R * 0.20, R * 0.26, M_WOOD, 5)
    # nasal void
    _limb(bm, _at(o, yaw, R * 0.86, 0, R * 0.20),
          _at(o, yaw, R * 0.45, 0, R * 0.20), R * 0.055, R * 0.13, M_WOOD, 3)
    # the mouth IS the cave entrance
    mw, mh, md = R * 0.46, R * 0.30, R * 1.25
    _limb(bm, _at(o, yaw, R * 0.92, 0, mh * 0.75),
          _at(o, yaw, R * 0.92 - md, 0, mh * 0.75), mw, mw * 0.72, M_WOOD, 6)
    for i in range(7):                      # teeth
        ty = -mw * 0.72 + (i / 6.0) * mw * 1.44
        for up, zbase, hgt in ((1, mh * 1.30, -mh * 0.34), (-1, mh * 0.20, mh * 0.30)):
            _limb(bm, _at(o, yaw, R * 0.93, ty, zbase),
                  _at(o, yaw, R * 0.93, ty, zbase + hgt),
                  mw * 0.115, mw * 0.02, M_BONE, 3)


VOLCANO_V = [(1.0, 0.30), (0.82, 0.36), (1.18, 0.26)]


def build_volcano(bm, v, o, s, yaw, rng):
    """The horizon piece: the thing you never reach.

    Enormous, on the skyline, tilted crater facing the lap so the glow is visible.
    Unity owns the eruption particles — baking a plume into geometry would look
    dead and cost a fortune. This provides the mountain and the hot crater lip;
    VFX does the rest.
    """
    hmul, crater = VOLCANO_V[v % len(VOLCANO_V)]
    H = 520.0 * s * hmul
    Rb = H * 0.95
    Rt = Rb * crater
    _limb(bm, (o[0], o[1], o[2] - H * 0.06), (o[0], o[1], o[2] + H), Rb, Rt, M_ROCK, 9)
    # crater lip, slightly hotter than the cone
    _limb(bm, (o[0], o[1], o[2] + H * 0.985), (o[0], o[1], o[2] + H * 1.06),
          Rt * 1.06, Rt * 0.88, M_LAVA, 9)
    # lava streaks down the flank — vertical lines are what give a cone scale
    for k in range(5):
        a = yaw + rng.uniform(-1.1, 1.1)
        top = (o[0] + math.cos(a) * Rt * 0.9, o[1] + math.sin(a) * Rt * 0.9, o[2] + H * 0.96)
        bot = (o[0] + math.cos(a) * Rb * 0.86, o[1] + math.sin(a) * Rb * 0.86, o[2] + H * 0.10)
        _limb(bm, top, bot, H * 0.012, H * 0.026, M_LAVA, 3)
    # foothill mass so it does not look like a cone dropped on a plain
    _ball(bm, (o[0], o[1], o[2]), Rb * 1.15, M_ROCK, squash=0.20)


def build_wreck_gate(bm, v, o, s, yaw, rng):
    """THE GATE: a galleon wrecked ACROSS the track — the player drives through it.

    lap_scatter sets yaw to the road heading, so local +X runs along the direction
    of travel and the opening lines up with it. Everything stays above
    ARCH_CLEARANCE (11 m, lap_props) so nothing can be hit, and it carries NO
    collider — the hull halves sit outside the road edge, the deck spans over.
    """
    HALF = 23.0                             # road half-width + shoulder
    CLEAR = 12.5                            # keep the deck above the cars
    L = 46.0 * s
    for side in (-1, 1):
        base = _at(o, yaw, 0, side * (HALF + 5.0), -1.0)
        # hull: a long tapered prism lying along the road, canted outward
        bow = _at(o, yaw, L * 0.5, side * (HALF + 9.0), 5.0 * s)
        stern = _at(o, yaw, -L * 0.5, side * (HALF + 11.0), 2.0 * s)
        _limb(bm, stern, bow, 6.0 * s, 4.0 * s, M_WOOD, 5)
        for i in range(7):                  # ribs clawing at the sky
            t = i / 6.0
            p = (stern[0] + (bow[0] - stern[0]) * t,
                 stern[1] + (bow[1] - stern[1]) * t,
                 stern[2] + (bow[2] - stern[2]) * t)
            hgt = math.sin(math.pi * t) * 9.0 * s + 2.0
            _limb(bm, p, (p[0], p[1] + side * 2.0, p[2] + hgt),
                  0.7 * s, 0.35 * s, M_WOODL, 3)
        _limb(bm, base, (base[0], base[1], base[2] + CLEAR + 3.0), 1.5 * s, 1.1 * s, M_WOOD)
    # the deck spanning the road — this is the bit you drive under
    left = _at(o, yaw, 0, -(HALF + 5.0), CLEAR + 3.0)
    right = _at(o, yaw, 0, (HALF + 5.0), CLEAR + 3.0)
    _limb(bm, left, right, 2.6 * s, 2.6 * s, M_WOOD, 4)
    _limb(bm, _at(o, yaw, -7.0 * s, -(HALF + 5.0), CLEAR + 1.0),
          _at(o, yaw, -7.0 * s, (HALF + 5.0), CLEAR + 1.0), 1.4 * s, 1.4 * s, M_WOODL, 4)
    # broken mast leaning over the road + a torn sail
    mb = _at(o, yaw, 6.0 * s, -(HALF + 5.0), CLEAR + 3.0)
    mt = _at(o, yaw, -4.0 * s, -(HALF * 0.2), CLEAR + 26.0 * s)
    _limb(bm, mb, mt, 2.0 * s, 0.9 * s, M_WOOD, 5)
    _limb(bm, _at(o, yaw, 2.0 * s, -(HALF + 2.0), CLEAR + 12.0 * s),
          _at(o, yaw, -1.0 * s, -(HALF * 0.5), CLEAR + 21.0 * s), 5.5 * s, 2.5 * s, M_SAIL, 3)


# ---------------------------------------------------------------- the world

FACTORIES = {
    "palm": (build_palm, "Flora"),
    "thicket": (build_thicket, "Flora"),
    "shore_rock": (build_shore_rock, "Rocks"),
    "small_wreck": (build_small_wreck, "Flora"),
    "brazier": (build_brazier, "Flora"),
    "parrot": (build_parrot, "Flora"),
    "skull_cave": (build_skull_cave, "Rocks"),
    "volcano": (build_volcano, "Flora"),      # cosmetic: never collide the skyline
    "wreck_gate": (build_wreck_gate, "Flora"),
}

# The rule sets. This dict IS the world design — read it as a level-design doc.
FAMILIES = {
    # --- texture: density, never deliberate ----------------------------------
    "palm": {
        "role": "texture", "count": 190, "road_dist": (30.0, 380.0),
        "slope": (0.0, 0.30), "elev": (-1.0, 60.0),   # beaches and low ground
        "spacing": 11.0, "cluster": (1, 4), "cluster_r": 14.0,
        "scale": (0.85, 1.5), "sink": "Flora",
    },
    "thicket": {
        "role": "texture", "count": 150, "road_dist": (26.0, 300.0),
        "slope": (0.0, 0.42), "elev": (0.5, 95.0),
        "spacing": 9.0, "cluster": (1, 3), "cluster_r": 9.0, "scale": (0.8, 1.6),
    },
    "shore_rock": {
        "role": "texture", "count": 70, "road_dist": (34.0, 420.0),
        "slope": (0.0, 0.5), "elev": (-3.5, 8.0),     # the tide line only
        "spacing": 16.0, "cluster": (1, 3), "cluster_r": 11.0, "scale": (0.7, 1.7),
        "sink": "Rocks",
    },
    # --- accent: few, at reveal points (§3.4) --------------------------------
    "small_wreck": {
        "role": "accent", "count": 7, "per_reveal": 1, "road_dist": (46.0, 190.0),
        "slope": (0.0, 0.16), "elev": (-2.5, 5.0),    # beached, at the water line
        "spacing": 70.0, "scale": (0.9, 1.5), "cone": (30.0, 130.0, 420.0),
    },
    "brazier": {
        "role": "accent", "count": 10, "per_reveal": 2, "road_dist": (30.0, 62.0),
        "slope": (0.0, 0.22), "spacing": 40.0, "scale": (0.9, 1.4),
        "cone": (22.0, 90.0, 300.0),
    },
    "parrot": {
        "role": "accent", "count": 12, "per_reveal": 2, "road_dist": (30.0, 90.0),
        "slope": (0.0, 0.5), "spacing": 30.0, "scale": (0.9, 1.3),
        "cone": (28.0, 60.0, 200.0),
    },
    # --- the three that carry the story --------------------------------------
    "skull_cave": {
        "role": "landmark", "count": 1, "road_dist": (110.0, 620.0),
        "slope": (0.0, 0.55), "elev": (4.0, 130.0), "exposure": (2.0, 400.0),
        "spacing": 300.0, "scale": (1.5, 1.5), "yaw": False, "face_viewer": True,
        "cone": (34.0, 180.0, 700.0), "sink": "Rocks",
    },
    "volcano": {
        "role": "horizon", "count": 1, "ring": (1000.0, 1650.0),
        "scale": (1.0, 1.0), "yaw": False, "cone": (40.0, 900.0, 1900.0),
    },
    "wreck_gate": {
        "role": "gate", "count": 1, "at_frac": [0.37], "scale": (1.0, 1.0),
        "yaw": False,
    },
}


def build_pirate_world(ctx, centerline, height_fn, seed, density=1.0):
    """Place every family, build its geometry, return {sink_name: object}."""
    import bpy
    import lap_scatter as SC

    cx, cy = ctx["cx"], ctx["cy"]
    placements, reveals = SC.place(FAMILIES, height_fn, centerline, seed,
                                   extent=1150.0, center=(cx, cy), density=density)

    meshes = {}
    for p in placements:
        fn, sink = FACTORIES[p["family"]]
        bm = meshes.get(sink)
        if bm is None:
            bm = meshes[sink] = bmesh.new()
        rng = random.Random((p["variant"] ^ seed) & 0x7FFFFFFF)
        try:
            fn(bm, p["variant"], (p["x"], p["y"], p["z"]), p["scale"], p["yaw"], rng)
        except Exception as e:              # one bad prop must not lose the world
            print(f"[PIRATE] WARNING: {p['family']} v{p['variant'] % 6} failed: {e}")

    mats = pirate_materials()
    merged = {}
    for sink, bm in meshes.items():
        merged[sink] = _merge_into(sink, bm, mats)
    return merged, reveals


def _merge_into(target_name, bm, mats):
    """Fold the new geometry into an EXISTING child mesh, offsetting materials.

    GeneratedTrackInstaller matches children by exact name (`go.name == "Flora"`,
    `case "Rocks":`), so a new object called PirateFlora would miss every collider
    rule — cosmetic meshes would get colliders and drivable ones would not. Merging
    keeps the installer untouched, which is the documented contract.
    """
    import bpy

    obj = bpy.data.objects.get(target_name)
    if obj is None or obj.type != "MESH":
        print(f"[PIRATE] WARNING: no '{target_name}' to merge into; skipped")
        bm.free()
        return None

    base = len(obj.data.materials)
    for mn, col, em in mats:
        obj.data.materials.append(_material(mn, col, em))
    for f in bm.faces:
        f.material_index += base
    added = len(bm.faces)
    bm.from_mesh(obj.data)                  # existing faces keep indices 0..base-1
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    print(f"[PIRATE] {target_name}: +{added} faces "
          f"({len(obj.data.polygons)} total, {base}->{len(obj.data.materials)} materials)")
    return obj
