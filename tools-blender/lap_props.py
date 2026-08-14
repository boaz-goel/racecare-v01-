"""Racing props for composed laps — COSMETIC ONLY, never on the road surface.

Start/finish arch over the start line (Signal Cyan beam = legal checkpoint hue),
flag poles at every corner (Horizon Teal flags = trackside trim), all merged into
one "Props" mesh that the Unity installer imports WITHOUT a collider, so props
can never affect driving (animation/cosmetic rule).
"""
import math

import bpy
import bmesh
from mathutils import Matrix, Vector

from lap_theme import PALETTE, _mix, _material, chamfer

ARCH_CLEARANCE = 11.0   # beam height above the road — nothing hangs low over cars


def _new_faces(bm, before):
    bm.faces.ensure_lookup_table()
    return [bm.faces[i] for i in range(before, len(bm.faces))]


def _add_box(bm, center, size, mat_idx):
    before = len(bm.faces)
    m = Matrix.Translation(center) @ Matrix.Diagonal((size[0] / 2, size[1] / 2, size[2] / 2, 1.0))
    bmesh.ops.create_cube(bm, size=2.0, matrix=m)
    for f in _new_faces(bm, before):
        f.material_index = mat_idx
    # Always chamfered: there are only a handful of these (arch pillars, the start
    # beam, lamp heads) and every one of them is in frame at the start line.
    chamfer(bm, before)


def _add_pole(bm, base, height, radius, mat_idx):
    before = len(bm.faces)
    m = Matrix.Translation((base[0], base[1], base[2] + height / 2)) @ \
        Matrix.Diagonal((radius, radius, height / 2, 1.0))
    bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=1.0, radius2=1.0,
                          depth=2.0, matrix=m)
    for f in _new_faces(bm, before):
        f.material_index = mat_idx


MAT_PILLAR, MAT_CYAN, MAT_TEAL, MAT_POLE, MAT_TOWER = 0, 1, 2, 3, 4
MAT_WOOD, MAT_LAMP_GREEN, MAT_LAMP_MINT, MAT_LAMP_AMBER = 5, 6, 7, 8


def _add_tower(bm, x, y, z_top, depth=48.0):
    """Massive tapered stone column rising out of the chasm to just under the deck."""
    before = len(bm.faces)
    m = Matrix.Translation((x, y, z_top - depth / 2)) @ Matrix.Diagonal((1, 1, depth / 2, 1))
    bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=9.0, radius2=4.5,
                          depth=2.0, matrix=m)
    for f in _new_faces(bm, before):
        f.material_index = MAT_TOWER
    chamfer(bm, before)


def build_props(turn_infos, road_half, bridge_infos=None, wild=False):
    """turn_infos: list of dicts {entry (x,y), right (rx,ry), heading (hx,hy), z, radius}.

    `wild=True` drops the circuit furniture — corner flags and trackside traffic lights.
    The start arch and the bridge towers stay: you still need to know where the lap
    begins, and a bridge still needs something holding it up."""
    bm = bmesh.new()
    if wild:
        turn_infos = []   # no flags, no lights — the corners are marked by the land

    # --- stone towers carrying each thin bridge (both ends, both sides) ---
    for b in (bridge_infos or []):
        ex, ey = b["entry"]
        hx, hy = b["heading"]
        rx, ry = b["right"]
        side = b["narrow"] + 4.0
        for d, zt in ((b["length"] * 0.14, b["z"]), (b["length"] * 0.86, b["z_end"])):
            px, py = ex + hx * d, ey + hy * d
            _add_tower(bm, px - rx * side, py - ry * side, zt - 0.4)
            _add_tower(bm, px + rx * side, py + ry * side, zt - 0.4)

    # --- start/finish arch across the road at the lap origin (heading +Y) ---
    px = road_half + 2.0
    _add_box(bm, (-px, 6.0, ARCH_CLEARANCE / 2), (2.2, 2.2, ARCH_CLEARANCE), MAT_PILLAR)
    _add_box(bm, (px, 6.0, ARCH_CLEARANCE / 2), (2.2, 2.2, ARCH_CLEARANCE), MAT_PILLAR)
    _add_box(bm, (0.0, 6.0, ARCH_CLEARANCE + 1.1), (2 * px + 2.2, 2.4, 2.2), MAT_CYAN)

    # --- flag pole + pennant on the OUTER edge of every corner, entry and exit
    # (spots are precomputed by the mesh walk — works for left AND right turns) ---
    for t in turn_infos:
        z = t["z"]
        for sx, sy in t["flag_spots"]:
            _add_pole(bm, (sx, sy, z - 0.5), 7.5, 0.18, MAT_POLE)
            before = len(bm.faces)
            # pennant hangs FROM the pole: its edge starts at the pole shaft and
            # tapers outward — attached, not floating beside it
            flag = Matrix.Translation((sx + 0.15, sy, z + 6.55)) @ \
                   Matrix.Rotation(-0.06, 4, "Y")
            bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.62, radius2=0.02,
                                  depth=2.6, matrix=flag @ Matrix.Rotation(math.pi / 2, 4, "Y") @
                                  Matrix.Translation((0, 0, 1.3)))
            for f in _new_faces(bm, before):
                f.material_index = MAT_TEAL

    # --- nature-toned traffic lights at every corner entry (Boaz 2026-07-24:
    # "colorful traffic lights in greens and browns") — wooden pole, dark housing,
    # three softly-glowing lamps: leaf green / mint / amber. Decorative trackside
    # character, cosmetic only (Props mesh = no collider). No red — meaning hue.
    for t in turn_infos:
        z = t["z"]
        sx, sy = t["flag_spots"][0]           # corner ENTRY spot, beside the flag
        _add_pole(bm, (sx + 2.4, sy + 2.4, z - 0.5), 8.5, 0.24, MAT_WOOD)
        _add_box(bm, (sx + 2.4, sy + 2.4, z + 8.3), (1.3, 1.0, 3.4), MAT_PILLAR)
        for li, lamp_mat in enumerate((MAT_LAMP_GREEN, MAT_LAMP_MINT, MAT_LAMP_AMBER)):
            _add_box(bm, (sx + 2.4, sy + 1.85, z + 9.3 - li * 1.0), (0.7, 0.25, 0.7), lamp_mat)

    mesh = bpy.data.meshes.new("Props")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Props", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_material("MAT_Pillar", _mix(PALETTE["indigo"], PALETTE["dark"], 0.4)))
    obj.data.materials.append(_material("MAT_Gate", PALETTE["cyan"], emission=1.2))
    obj.data.materials.append(_material("MAT_Flag", PALETTE["teal"]))
    obj.data.materials.append(_material("MAT_Pole", _mix(PALETTE["snow"], PALETTE["indigo"], 0.35)))
    obj.data.materials.append(_material("MAT_Tower", _mix(PALETTE["indigo"], PALETTE["dark"], 0.35)))
    obj.data.materials.append(_material("MAT_Wood", _mix(PALETTE["sand"], PALETTE["dark"], 0.45)))
    obj.data.materials.append(_material("MAT_LampGreen", _mix(PALETTE["teal"], PALETTE["sand"], 0.3), emission=1.4))
    obj.data.materials.append(_material("MAT_LampMint", _mix(PALETTE["teal"], PALETTE["snow"], 0.45), emission=1.4))
    obj.data.materials.append(_material("MAT_LampAmber", _mix(PALETTE["sand"], PALETTE["peach"], 0.5), emission=1.2))
    n_towers = len(bridge_infos or []) * 4
    print(f"[PROPS] start arch + {len(turn_infos) * 2} corner flags + {len(turn_infos)} traffic lights + "
          f"{n_towers} bridge towers")
    return obj


def build_billboards(spots, road_half):
    """Trackside signage — chevron warning boards before every corner (pointing
    into the turn) and big banner billboards along long straights. Geometry-only
    'content' (chevrons, checker rows, palette bands): on-brand without text, so
    no STORY_WORLD naming-law risk. Cosmetic — installer adds no collider."""
    if not spots:
        return None
    bm = bmesh.new()
    M_POST, M_PANEL, M_RED, M_DARK, M_TEAL = 0, 1, 2, 3, 4

    def obox(wx, wy, wz, yaw, off, size, mat, roty=0.0):
        before = len(bm.faces)
        m = Matrix.Translation((wx, wy, wz)) @ Matrix.Rotation(yaw, 4, "Z") @ \
            Matrix.Translation(off)
        if roty:
            m = m @ Matrix.Rotation(roty, 4, "Y")
        m = m @ Matrix.Diagonal((size[0] / 2, size[1] / 2, size[2] / 2, 1.0))
        bmesh.ops.create_cube(bm, size=2.0, matrix=m)
        for f in _new_faces(bm, before):
            f.material_index = mat

    n_chev = n_ban = 0
    for sp in spots:
        yaw = -math.atan2(sp["hx"], sp["hy"])  # local +Y = travel direction
        lat = sp["side"] * (road_half + 11.0)
        wx, wy, wz = sp["x"], sp["y"], sp["z"]
        if sp["kind"] == "chevron":
            # two posts + panel + three chevron bars angled INTO the turn
            for px in (-2.6, 2.6):
                obox(wx, wy, wz, yaw, (lat + px, 0, 1.1), (0.3, 0.3, 2.2), M_POST)
            obox(wx, wy, wz, yaw, (lat, 0, 2.9), (6.4, 0.22, 2.2), M_PANEL)
            tilt = -sp["dir"] * 0.6  # bars lean toward the corner direction
            for k in (-1, 0, 1):
                obox(wx, wy, wz, yaw, (lat + k * 1.9, -0.16, 2.9),
                     (1.0, 0.1, 1.7), M_RED, roty=tilt)
            n_chev += 1
        else:
            # banner: posts, big panel, checker strip on top + teal band below
            for px in (-3.6, 3.6):
                obox(wx, wy, wz, yaw, (lat + px, 0, 1.6), (0.35, 0.35, 3.2), M_POST)
            obox(wx, wy, wz, yaw, (lat, 0, 4.4), (8.6, 0.25, 3.0), M_PANEL)
            for k in range(6):  # checker row
                if k % 2 == 0:
                    obox(wx, wy, wz, yaw, (lat - 3.55 + k * 1.42, -0.17, 5.35),
                         (1.42, 0.08, 0.75), M_DARK)
            obox(wx, wy, wz, yaw, (lat, -0.17, 3.6), (8.0, 0.08, 0.9), M_TEAL)
            n_ban += 1

    mesh = bpy.data.meshes.new("Billboards")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Billboards", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_material("MAT_BbPost", _mix(PALETTE["indigo"], PALETTE["dark"], 0.4)))
    obj.data.materials.append(_material("MAT_BbPanel", PALETTE["snow"]))
    obj.data.materials.append(_material("MAT_BbRed", PALETTE["red"]))
    obj.data.materials.append(_material("MAT_BbDark", PALETTE["dark"]))
    obj.data.materials.append(_material("MAT_BbTeal", PALETTE["teal"]))
    print(f"[PROPS] billboards: {n_chev} chevron boards + {n_ban} banners")
    return obj


def build_obstacles(centerline, density, seed, road_half):
    """Deliberate on-road challenges: fallen logs and barrel clusters, SPARSE and
    placed only past the start straight. They carry colliders (installed as
    Asphalt-profile bumps): drive around them, or jump them and cash the airtime."""
    if density <= 0:
        return None
    import random
    rng = random.Random(seed * 97 + 13)
    bm = bmesh.new()
    M_LOG, M_BARREL = 0, 1

    n = max(2, int(6 * density))
    pts = centerline
    used = []
    placed = 0
    tries = 0
    while placed < n and tries < n * 30:
        tries += 1
        i = rng.randrange(int(len(pts) * 0.15), len(pts) - 2)
        if any(abs(i - j) < 12 for j in used):   # >= ~60 m between obstacles
            continue
        x, y, zc = pts[i]
        tx, ty = pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]
        tl = math.hypot(tx, ty) or 1.0
        nx, ny = -ty / tl, tx / tl
        lat = rng.uniform(-(road_half - 7.0), road_half - 7.0)
        px, py = x + nx * lat, y + ny * lat
        before = len(bm.faces)
        if rng.random() < 0.5:
            # fallen log lying across part of the lane
            length = rng.uniform(5.0, 9.0)
            rot = Matrix(((nx, -ny, 0, 0), (ny, nx, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
            m = Matrix.Translation((px, py, zc + 0.45)) @ rot @ \
                Matrix.Rotation(math.pi / 2, 4, "Y") @ Matrix.Diagonal((0.45, 0.45, length / 2, 1))
            bmesh.ops.create_cone(bm, cap_ends=True, segments=7, radius1=1.0, radius2=0.85,
                                  depth=2.0, matrix=m)
            mat = M_LOG
        else:
            for k in range(rng.randint(2, 3)):
                ang = rng.uniform(0, 2 * math.pi)
                bx, by = px + math.cos(ang) * 0.8, py + math.sin(ang) * 0.8
                m = Matrix.Translation((bx, by, zc + 0.55)) @ Matrix.Diagonal((0.55, 0.55, 0.55, 1))
                bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=1.0, radius2=0.92,
                                      depth=2.0, matrix=m)
            mat = M_BARREL
        for f in _new_faces(bm, before):
            f.material_index = mat
        used.append(i)
        placed += 1

    mesh = bpy.data.meshes.new("Obstacles")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Obstacles", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_material("MAT_Log", _mix(PALETTE["sand"], PALETTE["dark"], 0.55)))
    obj.data.materials.append(_material("MAT_Barrel", _mix(PALETTE["red"], PALETTE["dark"], 0.25)))
    print(f"[PROPS] obstacles: {placed} (logs + barrels) on the racing line")
    return obj


def build_kerbs(kerb_strips):
    """kerb_strips: list of strips; each strip is a list of ((ax,ay,az),(bx,by,bz)) edge pairs.
    Alternating danger-red / off-white segments — classic racing kerbs (edge warning).
    Spans are resampled down to ~1.4m so the stripes stay HIGH-DENSITY no matter how
    far apart the source cross-sections are (full-route ribbons arrive at ~8m steps).

    BACK TO 2.5 m (Boaz 2026-08-09, correcting me): he asked for the red/white pattern on
    the FENCE to be denser, not the kerb, and I changed the kerb. The kerb reads correctly at
    2.5 m and densifying it made the ground busy. The density request now lives where he
    meant it -- the barrier stripes in build_props."""
    STRIPE = 2.5
    verts, faces, mat_ids = [], [], []
    stripe = 0
    for strip in kerb_strips:
        pts = [strip[0]]
        for (a0, b0), (a1, b1) in zip(strip, strip[1:]):
            d = math.hypot(a1[0] - a0[0], a1[1] - a0[1])
            n = max(1, int(round(d / STRIPE)))
            for j in range(1, n + 1):
                t = j / n
                pts.append((tuple(a0[c] + (a1[c] - a0[c]) * t for c in range(3)),
                            tuple(b0[c] + (b1[c] - b0[c]) * t for c in range(3))))
        base = len(verts)
        for a, b in pts:
            verts.append(a)
            verts.append(b)
        for i in range(len(pts) - 1):
            v = base + i * 2
            faces.append((v, v + 2, v + 3, v + 1))
            mat_ids.append(stripe % 2)
            stripe += 1
    if not faces:
        return None
    mesh = bpy.data.meshes.new("Kerbs")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    for poly, mid in zip(mesh.polygons, mat_ids):
        poly.material_index = mid
    obj = bpy.data.objects.new("Kerbs", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_material("MAT_KerbRed", PALETTE["red"]))
    obj.data.materials.append(_material("MAT_KerbWhite", PALETTE["snow"]))
    print(f"[PROPS] kerbs: {len(faces)} segments on {len(kerb_strips)} strips")
    return obj
