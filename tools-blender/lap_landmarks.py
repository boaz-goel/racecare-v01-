"""FRAME FURNITURE — the big-silhouette kit that makes a lap feel FAST and inhabited.

WHY THIS EXISTS (Boaz, 2026-08-09): "there's no atmosphere, and 300 km/h doesn't feel
fast". Both complaints have ONE cause. Sense of speed is not a function of speed — it is
a function of OPTICAL FLOW: how much of the frame sweeps past per second. Flow scales
with 1/distance, so an object 8 m from the camera reads roughly ten times faster than the
same object at 80 m. The old lap had nothing close and nothing tall: `lap_props` builds
boxes, poles, flags, billboards and kerbs — all small, all far. The car was genuinely
doing 300 km/h through an empty field, and the eye had nothing to measure it against.

So this kit is deliberately NOT "more props". Every piece here is either
  · TALL and NEAR   — a trunk/leg that crosses the frame vertically as you pass, or
  · OVERHEAD        — mass that sweeps over the roof (the strongest cue there is),
which is why the same assets fix atmosphere and speed at once.

SAFETY: like Props, these merge into one cosmetic mesh the Unity installer imports with
NO collider, so nothing here can ever touch the car. That is also why near-field placement
is safe: a trunk 6 m off the tarmac reads as danger and costs nothing.

ART LAW: silhouette first (LLM_3D_DIRECTOR), low segment counts, chamfered edges, and
every colour drawn from the world palette passed in — never a literal hex here.
"""
import math

import bpy
import bmesh
from mathutils import Matrix, Vector

from lap_theme import PALETTE, _mix, _material, chamfer

# ── clearances, in metres ──────────────────────────────────────────────────────────
OVERHEAD_MIN = 12.0    # nothing hangs lower than this over the racing line
NEAR_MIN = 4.0         # closest a trunk/leg base may sit outside the road edge
NEAR_MAX = 16.0        # beyond this the piece stops reading as near-field
GATE_PILLAR_CLEARANCE = 5.0   # gate legs stand this far OUTSIDE the road edge
FOOTPRINT = {          # worst-case ground radius per kind, for the road-corridor check
    "giant_tree": 10.0, "crane": 6.0, "foliage_cloud": 11.0, "arch_gate": 2.5, "water_tower": 6.0,
    "rock_spire": 7.0, "scaffold": 9.0, "light_pole": 1.2,
}


def _faces_since(bm, before):
    bm.faces.ensure_lookup_table()
    return [bm.faces[i] for i in range(before, len(bm.faces))]


def _cyl(bm, base, height, r_bot, r_top, mat, segments=6, tilt=None):
    """A tapered column. Tilt is an optional (axis, radians) applied about the base."""
    before = len(bm.faces)
    m = Matrix.Translation((base[0], base[1], base[2] + height / 2)) @ \
        Matrix.Diagonal((1, 1, height / 2, 1))
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segments,
                          radius1=r_bot, radius2=r_top, depth=2.0, matrix=m)
    faces = _faces_since(bm, before)
    for f in faces:
        f.material_index = mat
    if tilt is not None:
        axis, ang = tilt
        verts = {v for f in faces for v in f.verts}
        bmesh.ops.rotate(bm, verts=list(verts), cent=Vector(base),
                         matrix=Matrix.Rotation(ang, 3, axis))
    return before


def _box(bm, center, size, mat, rot_z=0.0):
    before = len(bm.faces)
    m = Matrix.Translation(center) @ Matrix.Rotation(rot_z, 4, "Z") @ \
        Matrix.Diagonal((size[0] / 2, size[1] / 2, size[2] / 2, 1.0))
    bmesh.ops.create_cube(bm, size=2.0, matrix=m)
    for f in _faces_since(bm, before):
        f.material_index = mat
    return before


def _blob(bm, center, radius, mat, squash=0.78, subd=1):
    """Faceted canopy/rock lump — an icosphere kept at low subdivision so it stays
    readable as a shape rather than dissolving into a ball."""
    before = len(bm.faces)
    m = Matrix.Translation(center) @ Matrix.Diagonal((radius, radius, radius * squash, 1.0))
    bmesh.ops.create_icosphere(bm, subdivisions=subd, radius=1.0, matrix=m)
    for f in _faces_since(bm, before):
        f.material_index = mat
    return before


# ── the kit ────────────────────────────────────────────────────────────────────────
# Each builder gets (bm, x, y, z, rng, M, s) where M is the material-index map and s a
# per-instance scale. They return nothing; they just add geometry.

def giant_tree(bm, x, y, z, rng, M, s=1.0):
    """A canopy tree big enough that the TRUNK crosses the frame as you pass and the
    canopy roofs the road. The trunk leans slightly so a row never looks stamped."""
    h = (26.0 + rng.random() * 16.0) * s
    lean = (rng.random() - 0.5) * 0.14
    axis = "X" if rng.random() < 0.5 else "Y"
    _cyl(bm, (x, y, z), h, 1.5 * s, 0.75 * s, M["bark"], segments=6, tilt=(axis, lean))
    # canopy: two or three overlapping lumps, never one sphere
    top = Vector((x + math.sin(lean) * h * 0.5, y, z + h))
    for i in range(2 + (1 if rng.random() < 0.6 else 0)):
        off = Vector(((rng.random() - 0.5) * 9 * s, (rng.random() - 0.5) * 9 * s,
                      (rng.random() - 0.35) * 5 * s))
        _blob(bm, top + off, (7.5 + rng.random() * 5.0) * s,
              M["leaf_hi"] if i == 0 else M["leaf_lo"])


def crane(bm, x, y, z, rng, M, s=1.0):
    """Construction crane: a lattice mast with a jib that reaches OUT over the road.
    The jib is the point — it sweeps across the sky as you pass under it."""
    h = (34.0 + rng.random() * 14.0) * s
    leg = 0.55 * s
    for dx, dy in ((-2.2, -2.2), (2.2, -2.2), (-2.2, 2.2), (2.2, 2.2)):
        _cyl(bm, (x + dx * s, y + dy * s, z), h, leg, leg, M["steel"], segments=4)
    # cross-bracing: a few horizontal collars, cheap but reads as lattice
    for k in range(3):
        cz = z + h * (0.3 + 0.22 * k)
        _box(bm, (x, y, cz), (5.0 * s, 5.0 * s, 0.5 * s), M["steel"])
    # jib, reaching toward the road (caller orients by passing a rotation in rng-free way)
    jib_len = (26.0 + rng.random() * 10.0) * s
    ang = rng.random() * math.tau
    jx, jy = math.cos(ang), math.sin(ang)
    _box(bm, (x + jx * jib_len * 0.5, y + jy * jib_len * 0.5, z + h + 1.5 * s),
         (jib_len, 1.6 * s, 1.6 * s), M["accent"], rot_z=ang)
    # counter-jib + cab
    _box(bm, (x - jx * 7 * s, y - jy * 7 * s, z + h + 1.5 * s),
         (13 * s, 1.4 * s, 1.4 * s), M["steel"], rot_z=ang)
    _box(bm, (x, y, z + h + 3.4 * s), (3.2 * s, 3.2 * s, 2.8 * s), M["accent"])
    # hook cable — a thin drop that catches the eye against the sky
    _cyl(bm, (x + jx * jib_len * 0.72, y + jy * jib_len * 0.72, z + h - 8 * s),
         9.5 * s, 0.12 * s, 0.12 * s, M["steel"], segments=4)


def arch_gate(bm, x, y, z, rng, M, s=1.0, heading=0.0, road_half=22.5):
    """A gate you drive THROUGH. Overhead mass at speed is the single strongest cue in
    the kit, and it doubles as track readability — a gate marks a sector boundary.

    SPAN IS DERIVED FROM THE ROAD, never a magic number (Boaz 2026-08-09: "gates positioned
    half inside the road"). It was 30-38 m against a 45 m road, so the pillars landed ON the
    tarmac -- a decorative mesh with no collider standing exactly where the car drives, which
    is worse than an obstacle because it looks like a mistake. Pillars now start a clear
    margin OUTSIDE the road edge and `s` may only widen the gate, never narrow it.
    """
    span = 2.0 * (road_half + GATE_PILLAR_CLEARANCE) * (1.0 + 0.10 * rng.random()) * max(1.0, s)
    hgt = OVERHEAD_MIN + (3.0 + rng.random() * 4.0) * s
    nx, ny = -math.sin(heading), math.cos(heading)     # across the road
    for sgn in (-1, 1):
        px, py = x + nx * span * 0.5 * sgn, y + ny * span * 0.5 * sgn
        _cyl(bm, (px, py, z), hgt, 1.5 * s, 1.1 * s, M["stone"], segments=6)
    _box(bm, (x, y, z + hgt + 1.2 * s), (span, 2.4 * s, 2.4 * s),
         M["accent"], rot_z=heading + math.pi / 2)


def water_tower(bm, x, y, z, rng, M, s=1.0):
    """Silhouette landmark: splayed legs under a fat drum. Reads from far away as a
    place-marker, and up close the legs strobe past."""
    h = (18.0 + rng.random() * 8.0) * s
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        bx, by = x + math.cos(a) * 4.5 * s, y + math.sin(a) * 4.5 * s
        _cyl(bm, (bx, by, z), h, 0.5 * s, 0.4 * s, M["steel"], segments=4,
             tilt=("X", 0.0))
    _cyl(bm, (x, y, z + h), 8.5 * s, 6.2 * s, 5.4 * s, M["accent"], segments=8)
    _cyl(bm, (x, y, z + h + 8.5 * s), 2.4 * s, 5.4 * s, 1.0 * s, M["steel"], segments=8)


def rock_spire(bm, x, y, z, rng, M, s=1.0):
    """A needle of rock. Cheapest tall silhouette there is, and it suits every world."""
    h = (22.0 + rng.random() * 20.0) * s
    lean = (rng.random() - 0.5) * 0.2
    _cyl(bm, (x, y, z - 2.0), h, (3.4 + rng.random() * 2.0) * s, 0.6 * s,
         M["stone"], segments=5, tilt=("Y", lean))
    if rng.random() < 0.5:      # a shoulder lump so it isn't a plain cone
        _blob(bm, (x + (rng.random() - .5) * 5 * s, y + (rng.random() - .5) * 5 * s,
                   z + h * 0.35), (3.5 + rng.random() * 2.5) * s, M["stone"], squash=0.6)


def foliage_cloud(bm, x, y, z, rng, M, s=1.0):
    """A soft green MASS, not a tree — Boaz's "green clouds in different shapes".

    WHY THIS SHAPE. Scattered individual plants read as clutter: a hundred separate
    silhouettes, none of them meaning anything, which is why the old flora looked ugly no
    matter what colour it was. Stylized art almost never draws foliage plant-by-plant. It
    draws ONE silhouette per clump and lets internal value changes suggest the leaves. So
    this builds a single cushion-shaped mass out of overlapping lumps, and the thing the eye
    reads is the outline of the whole, not the parts.

    Three rules do the work, and all three matter:
      · SIZE HIERARCHY — one dominant lump, a few mid, several small. Equal-sized lumps read
        as bubbles; a dominant mass with satellites reads as a bush.
      · DOMED PROFILE — lumps sit lower as they get further from the centre, so the top is a
        single continuous curve instead of a bumpy ridge.
      · TWO GREENS BY HEIGHT — the upper lumps take the lit green, the lower ones the deep
        one. That vertical value shift is what makes a flat mass look like it has volume,
        and it costs nothing.
    """
    n = 5 + int(rng.random() * 6)
    spread = (5.0 + rng.random() * 6.0) * s
    big = (4.0 + rng.random() * 2.6) * s          # the dominant lump

    # dominant lump slightly off-centre, sitting into the ground so it never looks placed on
    _blob(bm, (x, y, z + big * 0.52), big, M["leaf_hi"], squash=0.72, subd=2)

    for i in range(n):
        a = rng.random() * math.tau
        # bias toward the centre so the mass stays coherent instead of spraying outward
        r = spread * (rng.random() ** 0.65)
        lx, ly = x + math.cos(a) * r, y + math.sin(a) * r
        # size hierarchy AND domed profile: further out -> smaller and lower
        falloff = 1.0 - 0.55 * (r / max(spread, 0.01))
        rad = big * (0.34 + 0.44 * rng.random()) * falloff
        lz = z + rad * 0.55 * falloff
        # upper half of the mass catches the light, the skirt stays deep
        lit = (lz + rad) > (z + big * 0.85)
        _blob(bm, (lx, ly, lz), rad, M["leaf_hi"] if lit else M["leaf_lo"],
              squash=0.66 + rng.random() * 0.16, subd=1)


def light_pole(bm, x, y, z, rng, M, s=1.0, arm_dir=(1.0, 0.0)):
    """Roadside lighting column: slender mast, a arm that reaches out over the tarmac, and
    a bright lamp head on the end.

    REPLACES rock_spire ALONG THE ROAD (Boaz 2026-08-09: "turn the weird brown spikes into
    light poles -- right now it's just a body standing there, unidentifiable"). He is
    naming a real failure: a tapered brown cone beside a racetrack has no referent, so the
    eye files it as an artefact rather than as scenery. A lamp post is read instantly, and
    it does the near-field job BETTER than the spire did -- the mast is thinner (so it
    strobes rather than blocks), the arm passes overhead, and a row of them draws a
    perspective line straight to the vanishing point, which is itself a speed cue.
    """
    # BULKY AND CHUNKY (Boaz 2026-08-10: "the poles look bad — make bulky chunky ones on both
    # sides of the road"). The first pass was real-world proportioned: a 0.42 m mast at 15 m
    # tall is a matchstick from a chase camera, and one spindly object beside chunky rocks and
    # fat foliage reads as a mistake. This game's identity is Overcooked-bulky — every prop
    # oversized and thick-limbed — so the pole gets the same treatment: shorter, a mast you
    # could hug, a heavy base, a thick arm.
    h = (10.0 + rng.random() * 4.0) * s
    _cyl(bm, (x, y, z), h, 1.05 * s, 0.62 * s, M["chrome"], segments=6)
    _cyl(bm, (x, y, z), 1.6 * s, 1.7 * s, 1.25 * s, M["chrome"], segments=6)   # heavy base

    # THE ARM MUST REACH OVER THE ROAD. `arm_dir` is a unit vector the PLACER computes as
    # "from this pole toward the centreline" -- it is not derived from heading here, because
    # that is exactly what went wrong the first time: the arm was built along the left road
    # normal and the placer flipped the wrong side, so every pole reached outward into the
    # scenery. Handing the direction in explicitly makes the mistake impossible to repeat.
    reach = (7.0 + rng.random() * 3.0) * s      # long enough to genuinely overhang
    ax, ay = arm_dir
    arm_ang = math.atan2(ay, ax)
    _box(bm, (x + ax * reach * 0.5, y + ay * reach * 0.5, z + h - 0.45 * s),
         (reach, 0.75 * s, 0.75 * s), M["chrome"], rot_z=arm_ang)
    hx, hy = x + ax * reach, y + ay * reach
    # lamp head: a fat bright block -- oversized like everything else in this world, so it
    # reads as LIT from a moving car without costing a real light.
    _box(bm, (hx, hy, z + h - 1.1 * s), (3.2 * s, 1.7 * s, 0.9 * s),
         M["lamp"], rot_z=arm_ang)


def scaffold(bm, x, y, z, rng, M, s=1.0, heading=0.0):
    """A boxy multi-storey frame — the urban answer to the giant tree. Vertical members
    close to the road are what make a city corridor strobe."""
    w, d = (9.0 + rng.random() * 6.0) * s, (7.0 + rng.random() * 4.0) * s
    floors = 3 + int(rng.random() * 4)
    fh = 4.2 * s
    for sx in (-0.5, 0.5):
        for sy in (-0.5, 0.5):
            _cyl(bm, (x + sx * w, y + sy * d, z), floors * fh, 0.35 * s, 0.35 * s,
                 M["steel"], segments=4)
    for k in range(1, floors + 1):
        _box(bm, (x, y, z + k * fh), (w + 0.7 * s, d + 0.7 * s, 0.45 * s),
             M["accent" if k % 2 else "steel"], rot_z=heading)


KIT = {
    "giant_tree": giant_tree,
    "crane": crane,
    "arch_gate": arch_gate,
    "water_tower": water_tower,
    "rock_spire": rock_spire,
    "scaffold": scaffold,
    "light_pole": light_pole,
    "foliage_cloud": foliage_cloud,
}

# Which pieces belong to which world, and how often. Weights are relative.
# A world absent from here gets DEFAULT_MIX.
WORLD_MIX = {
    # NO giant_tree ON THE SHORES (Boaz 2026-08-09: "remove the trees, they don't look
    # good"). The canopy blobs read as brown-and-green lumps on a stick rather than as
    # trees, and at one piece per 29 m the repetition made that read worse, not better.
    # The kit builder is kept -- the asset needs redesigning, not deleting -- but it is out
    # of every mix until it earns its way back in. Shores lean on spires and gates instead,
    # which give the same vertical near-field flow without the silhouette problem.
    # LIGHT POLES CARRY THE BEAT NOW, spires only where they read as real landform (volcano,
    # dragon). A brown cone beside a racetrack has no referent; a lamp post is read instantly
    # and strobes better because the mast is thin.
    "pirate_shore":   {"foliage_cloud": 10, "light_pole": 6, "water_tower": 1,
                       "rock_spire": 1, "arch_gate": 1},
    "wild_shore":     {"foliage_cloud": 11, "light_pole": 4, "rock_spire": 2, "arch_gate": 1},
    "toon_isle":      {"foliage_cloud": 10, "light_pole": 5, "water_tower": 2, "arch_gate": 1},
    "amazon_forest":  {"foliage_cloud": 14, "light_pole": 3, "rock_spire": 1, "arch_gate": 1},
    "snow_mountain":  {"light_pole": 6, "rock_spire": 4, "arch_gate": 1},
    "volcano_lava":   {"rock_spire": 9, "light_pole": 3, "arch_gate": 1, "crane": 1},
    "highland_castle": {"light_pole": 5, "rock_spire": 4, "arch_gate": 2, "water_tower": 1},
    "dragon_nest":    {"rock_spire": 8, "arch_gate": 2},
    "neon_city":      {"light_pole": 8, "scaffold": 5, "crane": 3, "water_tower": 1,
                       "arch_gate": 1},
}
DEFAULT_MIX = {"light_pole": 6, "rock_spire": 2, "arch_gate": 1}


def _materials(obj, world):
    """Build the slot list from the world's OWN palette, falling back to the shared one.

    Two rules are load-bearing here:
      · Colour comes from WORLD[world] first (its keys differ per world: pirate_shore has
        canopy/foliage/driftwood/headland, others have their own), then from the shared
        8-colour PALETTE, then a neutral. Chains, not lookups, so a world missing a key
        degrades to a near neighbour instead of raising or going flat grey.
      · MEANING-HUE LAW (ART_DIRECTION §1.2): Signal Cyan and kerb red carry meaning --
        checkpoints and kerbs. A crane or a canopy must NEVER borrow them, or the player
        learns the wrong thing to look for. `accent` therefore draws from warm neutrals
        (peach/sand), never from the signal hues.
    """
    from lap_theme import WORLD
    wp = WORLD.get(world, {})

    def pick(world_keys, shared_keys, fallback=(0.5, 0.5, 0.5)):
        for k in world_keys:
            if k in wp:
                return wp[k]
        for k in shared_keys:
            if k in PALETTE:
                return PALETTE[k]
        return fallback

    cols = {
        "bark":    pick(("driftwood", "headland", "bark", "trunk"), ("dark",)),
        "leaf_hi": pick(("foliage", "canopy", "grass"), ("teal",)),
        "leaf_lo": pick(("canopy", "foliage", "grass_dark"), ("dark",)),
        "steel":   pick(("headland", "rock", "stone"), ("dark",)),
        "stone":   pick(("headland", "sand_wet", "rock", "cliff"), ("sand",)),
        # warm neutral only -- see the meaning-hue note above
        "accent":  pick(("haze", "sand_bright", "sand_wet"), ("peach", "sand")),
        # LAMP HEAD: the brightest thing in the kit, so it reads as "lit" without an actual
        # light. Warm off-white, and pointedly NOT Signal Cyan -- a glowing cyan object beside
        # the road would teach the player to look for a checkpoint that is not there.
        "lamp":    pick(("haze", "sand_bright"), ("snow", "peach"), (1.0, 0.95, 0.82)),
        # CHROME is a fixed near-white grey, deliberately NOT taken from the world palette.
        # Every other slot borrows the world's hues so nothing fights the terrain, but a
        # lighting column is manufactured metal -- it should look like the same product in
        # every world, and pulling it from the palette is what made the poles brown.
        "chrome":  (0.74, 0.76, 0.79),
    }
    idx = {}
    for i, (n, col) in enumerate(cols.items()):
        obj.data.materials.append(_material(f"MAT_LM_{n}", col))
        idx[n] = i
    return idx


def build_landmarks(centerline, road_half, world="pirate_shore", seed=7,
                    density=1.0, ground_z=None):
    """Place frame furniture along the lap.

    centerline : list of (x, y, z) road-centre samples, in order
    road_half  : half-width of the tarmac; offsets are measured from the EDGE
    ground_z   : optional fn(x, y) -> terrain height, so pieces sit on the land rather
                 than on the road plane. Without it everything uses the centreline z.

    THE PLACEMENT RULE, and why it is not "scatter randomly": flow is what we are buying,
    so spacing is a RHYTHM, not a density. Pieces go down at a roughly fixed interval
    with jitter, alternating sides, so the eye gets a steady left-right beat at speed --
    a metronome you can feel. Random scatter gives clumps and gaps, and gaps read as
    slow. Arch gates are the exception: they land ON the line, spaced far apart, as
    sector punctuation.
    """
    import random
    rng = random.Random(seed)

    n = len(centerline)
    if n < 8:
        print("[LANDMARK] centreline too short — skipped")
        return None

    mix = WORLD_MIX.get(world, DEFAULT_MIX)
    kinds = [k for k in mix for _ in range(mix[k]) if k in KIT]
    if not kinds:
        print(f"[LANDMARK] no kit entries for world '{world}' — skipped")
        return None

    mesh = bpy.data.meshes.new("Landmarks")
    obj = bpy.data.objects.new("Landmarks", mesh)
    bpy.context.collection.objects.link(obj)
    M = _materials(obj, world)

    bm = bmesh.new()

    # cumulative distance so spacing is in METRES, not in sample count (samples are not
    # evenly spaced -- spacing by index put six pieces in one hairpin and none on a mile
    # of straight).
    dist = [0.0]
    for i in range(1, n):
        a, b = centerline[i - 1], centerline[i]
        dist.append(dist[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    total = dist[-1]

    # SPACING IS SET BY THE BEAT WE WANT, NOT BY TASTE. Top speed is ~83 m/s (300 km/h),
    # and a cue rate below ~1/s reads as empty -- the first pass used 78 m spacing, which
    # is exactly one piece per second, and that is why the field still felt bare. Three
    # per second is the point where the roadside starts to strobe, so:
    #     83 m/s ÷ 3 per s ≈ 28 m
    # Pieces alternate sides, so each SIDE gets one every ~56 m: a beat, not a fence.
    step = max(16.0, 28.0 / max(0.25, density))     # metres between pieces
    gate_step = 620.0                               # metres between arch gates

    placed, gates, skipped_no_ground = 0, 0, 0
    footprints = []            # (x, y, radius) for the road-corridor audit below
    next_at, next_gate = step * 0.5, gate_step * 0.6
    side = 1

    for i in range(1, n):
        while next_at < dist[i]:
            a, b = centerline[i - 1], centerline[i]
            hx, hy = b[0] - a[0], b[1] - a[1]
            hlen = math.hypot(hx, hy) or 1.0
            heading = math.atan2(hy, hx)
            nx, ny = -hy / hlen, hx / hlen           # unit normal, left of travel

            # ── an arch gate straddles the road; everything else sits beside it ──
            if next_at >= next_gate:
                gz = ground_z(b[0], b[1]) if ground_z else b[2]
                base = b[2] if gz is None else min(gz, b[2])
                arch_gate(bm, b[0], b[1], base, rng, M,
                          s=1.0, heading=heading, road_half=road_half)
                next_gate += gate_step
                gates += 1
            else:
                kind = kinds[rng.randrange(len(kinds))]
                fn = KIT[kind]
                # OFFSET CLEARS THE PIECE'S OWN FOOTPRINT, not just the road edge. A spire
                # with a 7 m base placed 4 m off the edge puts 3 m of rock on the tarmac --
                # which is how "objects standing in the road" happened.
                foot = FOOTPRINT.get(kind, 6.0)
                off = road_half + foot + NEAR_MIN + rng.random() * (NEAR_MAX - NEAR_MIN)
                px, py = b[0] + nx * off * side, b[1] + ny * off * side
                pz = ground_z(px, py) if ground_z else b[2]
                if pz is None:
                    # NO GROUND UNDER IT -> DO NOT PLACE IT (Boaz: "objects floating in the
                    # air"). The height probe used to fall back to 0.0 on a missed ray, so
                    # every piece outside the terrain hung at sea level. Skipping is right:
                    # a missing landmark is invisible, a floating one is a bug on screen.
                    skipped_no_ground += 1
                    next_at += step * (0.75 + rng.random() * 0.5)
                    continue
                # scale hierarchy: mostly mid-size with a rare giant, so the skyline has
                # a hero instead of a uniform hedge (same bias curve as the tree pass).
                s = 0.7 + (1.9 - 0.7) * (rng.random() ** 2.1)
                if kind == "light_pole":
                    # Point the arm AT THE ROAD by construction: the pole sits at
                    # b + n*off*side, so the direction back to the centreline is -n*side.
                    # Computed here, not inferred from heading inside the builder -- the
                    # first version inferred it and got every pole on one side backwards.
                    fn(bm, px, py, pz, rng, M, s=s,
                       arm_dir=(-nx * side, -ny * side))
                    # PAIRED, BOTH SIDES (Boaz 2026-08-10). A lone pole is street furniture;
                    # a facing PAIR is a gateway, and a rhythm of gateways is what pulls the
                    # eye down the road. The twin mirrors across the centreline at the same
                    # station, arm reaching back toward the road.
                    tx, ty = b[0] - nx * off * side, b[1] - ny * off * side
                    tz = ground_z(tx, ty) if ground_z else b[2]
                    if tz is not None:
                        fn(bm, tx, ty, tz, rng, M, s=s,
                           arm_dir=(nx * side, ny * side))
                        footprints.append((tx, ty, foot))
                        placed += 1
                elif kind in ("arch_gate", "scaffold"):
                    fn(bm, px, py, pz, rng, M, s=s, heading=heading)
                else:
                    fn(bm, px, py, pz, rng, M, s=s)
                footprints.append((px, py, foot))
                placed += 1
                side = -side                       # the left-right beat

            next_at += step * (0.75 + rng.random() * 0.5)

    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

    tris = sum(len(p.vertices) - 2 for p in mesh.polygons)
    print(f"[LANDMARK] world '{world}': {placed} pieces + {gates} gates over "
          f"{total:,.0f} m (1 per {total/max(1,placed+gates):.0f} m) — {tris:,} tris"
          + (f", {skipped_no_ground} skipped (no ground)" if skipped_no_ground else ""))

    audit_road_clear(footprints, centerline, road_half)
    return obj


def audit_road_clear(footprints, centerline, road_half, label="LANDMARK"):
    """Assert that nothing was placed over the tarmac, and SAY SO on every build.

    THIS IS THE ANSWER TO "how do we stop finding these in screenshots" (Boaz 2026-08-09).
    Two placement bugs shipped today -- gates whose span was narrower than the road, and
    pieces whose own footprint overhung the edge -- and both were found by eye, hours later,
    in a screenshot. Neither was subtle; both were trivially checkable. A generator that can
    place an object can also measure where it landed, so the rule becomes an assertion that
    runs on every build instead of a thing someone has to notice.

    The check is deliberately conservative: distance from each piece's centre to the NEAREST
    centreline sample, minus its own footprint radius, must exceed the road half-width. It
    over-reports on hairpins (nearest-sample distance underestimates true corridor distance
    there) and that is the right direction to be wrong in.
    """
    worst, offenders = None, 0
    for (px, py, foot) in footprints:
        d = min(math.hypot(px - c[0], py - c[1]) for c in centerline)
        clear = d - foot - road_half
        if worst is None or clear < worst:
            worst = clear
        if clear < 0:
            offenders += 1
    if not footprints:
        return True
    if offenders:
        print(f"[{label}] *** ROAD NOT CLEAR: {offenders} piece(s) overhang the tarmac "
              f"(worst {worst:.1f} m INSIDE the edge). Fix placement — the road must be "
              f"completely free of scenery.")
        return False
    print(f"[{label}] road-clear audit PASS — closest piece is {worst:.1f} m "
          f"outside the {road_half:.1f} m road edge")
    return True
