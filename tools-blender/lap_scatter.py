"""lap_scatter.py — the family / variant / smart-placement engine.

THE PRINCIPLE (TERRAIN_AND_TRACK_GENERATION.md §3-§4):
a world is not built from many unique assets. It is built from a FEW FAMILIES,
each with 5-6 VARIANTS, placed by RULES instead of by random sprinkle.

    family   a semantic class of object          "boulder", "dead_pine", "pylon"
    variant  one of 5-6 silhouettes inside it    chosen deterministically per instance
    rule     where members of the family belong  slope, elevation, road distance,
                                                 exposure, spacing, clustering
    role     what the family is FOR              texture / accent / landmark

ROLES ARE THE STORYTELLING LAYER — they decide *where*, not just *how many*:

    texture    many, small, background      evenly stratified over the allowed area
    accent     few, medium, deliberate      placed at REVEAL POINTS (§3.4) — corner
                                            exits and crests, the only places new
                                            scenery enters the frame at 160 km/h
    landmark   one or two, huge, the centre placed where the MOST reveal points can
                                            see it, so one object anchors the world
    horizon    exactly one, enormous, far   on the skyline outside the play area —
                                            the thing you never reach (a volcano)
    gate       on the centreline itself     the track runs THROUGH it — a wrecked
                                            ship straddling the road. The strongest
                                            storytelling device we have, because the
                                            player cannot look away from it.

Landmarks, horizons and gates are all TURNED TO FACE the viewer — a skull-shaped
cave mouth pointing away from the road is worth nothing.

This module owns PLACEMENT ONLY. Geometry comes from factory callables the caller
supplies, so lap_theme keeps ownership of what a world's objects look like.

Everything here is deterministic: same centreline + same seed = same world, so the
four look-shots (lap_camera.py) are an honest A/B across changes.

Pure Python — no bpy — so the placement logic is testable outside Blender.
"""

import math
import random

# ---------------------------------------------------------------- tuning

SLOPE_EPS = 6.0        # m, finite-difference step for the slope query
EXPOSURE_R = 70.0      # m, ring radius for the ridge/hollow test
EXPOSURE_N = 6         # samples on that ring
CURV_HI = 1.0 / 90.0   # 1/m — above this we are "in a corner"
CURV_LO = 1.0 / 220.0  # 1/m — below this the corner has ended
CREST_MIN_DROP = 1.2   # m of grade sign-change to count as a crest
REVEAL_MIN_GAP = 150.0 # m between accepted reveal points

# A family rule set. Every family overrides only what it cares about.
RULE_DEFAULTS = {
    "role": "texture",         # texture | accent | landmark
    "count": 40,               # target members (before budget clamp)
    "road_dist": (32.0, 400.0),  # m from the centreline — min keeps the road clear
    "slope": (0.0, 0.60),      # rise/run band the family tolerates
    "elev": None,              # (min_z, max_z) or None for "anywhere"
    "exposure": None,          # (min, max) metres above the local 70 m ring:
                               #   > +4 = ridge/outcrop, < -4 = hollow/valley floor
    "spacing": 18.0,           # m, minimum distance between members (blue noise)
    "cluster": (1, 1),         # members spawned per accepted seed point
    "cluster_r": 12.0,         # m, radius of a cluster
    "scale": (1.0, 1.0),       # uniform scale range
    "scale_falloff": 0.75,     # cluster siblings are this fraction of the seed's scale
    "yaw": True,               # random yaw
    "tilt": 0.0,               # 0 = stand up straight, 1 = lie along the surface normal
    "sink": "Flora",           # which existing child mesh it merges into (collider rule!)
    "cone": (25.0, 120.0, 520.0),  # accent/landmark view cone: half-angle, near, far
    "per_reveal": 2,           # accent: members per reveal point
    "face_viewer": False,      # landmark/horizon: yaw so its front points at the road
    "at_frac": None,           # gate: arc-length fractions of the lap, e.g. [0.38]
    "ring": (900.0, 1700.0),   # horizon: distance band from the lap centre
}


# ---------------------------------------------------------------- terrain queries

class Terrain:
    """Slope / exposure / height queries on top of lap_theme.height_at.

    `height_fn(x, y)` must return `(z, d_road)` — exactly lap_theme's signature,
    so the scatter engine and the terrain mesh can never disagree about the ground.
    """

    def __init__(self, height_fn):
        self._h = height_fn
        self._cache = {}

    def probe(self, x, y):
        key = (round(x, 1), round(y, 1))
        hit = self._cache.get(key)
        if hit is None:
            hit = self._h(x, y)
            self._cache[key] = hit
        return hit

    def z(self, x, y):
        return self.probe(x, y)[0]

    def road_dist(self, x, y):
        return self.probe(x, y)[1]

    def slope(self, x, y):
        """Rise/run magnitude — a central difference over SLOPE_EPS."""
        e = SLOPE_EPS
        zx = self.z(x + e, y) - self.z(x - e, y)
        zy = self.z(x, y + e) - self.z(x, y - e)
        return math.hypot(zx, zy) / (2.0 * e)

    def normal(self, x, y):
        e = SLOPE_EPS
        zx = (self.z(x + e, y) - self.z(x - e, y)) / (2.0 * e)
        zy = (self.z(x, y + e) - self.z(x, y - e)) / (2.0 * e)
        n = (-zx, -zy, 1.0)
        m = math.sqrt(n[0] ** 2 + n[1] ** 2 + 1.0)
        return (n[0] / m, n[1] / m, n[2] / m)

    def exposure(self, x, y):
        """Height above the average of a ring around the point.

        Positive = a ridge, outcrop or shoulder (things that read as silhouette
        against the sky). Negative = a hollow or valley floor (things that read as
        depth). This is the single most useful placement signal after slope: it is
        what separates "boulder perched on a ridge line" from "boulder in a ditch".
        """
        z0 = self.z(x, y)
        acc = 0.0
        for i in range(EXPOSURE_N):
            a = 2.0 * math.pi * i / EXPOSURE_N
            acc += self.z(x + EXPOSURE_R * math.cos(a), y + EXPOSURE_R * math.sin(a))
        return z0 - acc / EXPOSURE_N


# ---------------------------------------------------------------- blue noise

class _Spacing:
    """Spatial hash for the minimum-distance test — even spread, never a grid."""

    def __init__(self, cell):
        self.cell = max(1.0, cell)
        self.buckets = {}

    def _key(self, x, y):
        return (int(x // self.cell), int(y // self.cell))

    def ok(self, x, y, r):
        cx, cy = self._key(x, y)
        span = int(r // self.cell) + 1
        r2 = r * r
        for gx in range(cx - span, cx + span + 1):
            for gy in range(cy - span, cy + span + 1):
                for (px, py) in self.buckets.get((gx, gy), ()):
                    if (px - x) ** 2 + (py - y) ** 2 < r2:
                        return False
        return True

    def add(self, x, y):
        self.buckets.setdefault(self._key(x, y), []).append((x, y))


# ---------------------------------------------------------------- reveal points

def reveal_points(centerline, min_gap=REVEAL_MIN_GAP):
    """Corner exits and crests — the only moments new scenery enters the frame.

    On a straight the view barely changes. Content is revealed when the camera
    sweeps out of a corner, or when the ground drops away at a crest and the
    horizon arrives all at once (TERRAIN_AND_TRACK_GENERATION.md §3.4).

    Returns [{x, y, z, fx, fy, s, kind}] where (fx, fy) is the unit forward
    heading at that point and `s` is distance along the lap.
    """
    n = len(centerline)
    if n < 8:
        return []

    # arc length + heading per sample
    s, head = [0.0], []
    for i in range(n):
        j = (i + 1) % n
        dx = centerline[j][0] - centerline[i][0]
        dy = centerline[j][1] - centerline[i][1]
        d = math.hypot(dx, dy) or 1e-6
        head.append(math.atan2(dy, dx))
        if i < n - 1:
            s.append(s[-1] + d)

    def curv(i):
        a, b = head[i % n], head[(i + 2) % n]
        d = (b - a + math.pi) % (2 * math.pi) - math.pi
        seg = max(1e-6, s[min(i + 2, n - 1)] - s[min(i, n - 1)])
        return abs(d) / seg

    found = []
    in_corner = False
    for i in range(n):
        k = curv(i)
        if not in_corner and k > CURV_HI:
            in_corner = True
        elif in_corner and k < CURV_LO:
            in_corner = False
            found.append((i, "corner_exit"))

    # crests: grade flips from climbing to falling
    for i in range(2, n - 2):
        up = centerline[i][2] - centerline[i - 2][2]
        dn = centerline[i + 2][2] - centerline[i][2]
        if up > CREST_MIN_DROP and dn < -CREST_MIN_DROP * 0.5:
            found.append((i, "crest"))

    found.sort()
    out, last_s = [], -1e9
    for i, kind in found:
        si = s[min(i, len(s) - 1)]
        if si - last_s < min_gap:
            continue
        last_s = si
        # forward heading averaged a little ahead — where the camera will be looking
        j = min(i + 3, n - 1)
        fx, fy = math.cos(head[j]), math.sin(head[j])
        out.append({"x": centerline[i][0], "y": centerline[i][1], "z": centerline[i][2],
                    "fx": fx, "fy": fy, "s": si, "kind": kind})
    return out


def _in_cone(reveal, x, y, half_deg, near, far):
    dx, dy = x - reveal["x"], y - reveal["y"]
    d = math.hypot(dx, dy)
    if d < near or d > far:
        return False
    dot = (dx * reveal["fx"] + dy * reveal["fy"]) / (d or 1e-6)
    return dot >= math.cos(math.radians(half_deg))


# ---------------------------------------------------------------- rules

def _passes(rule, terrain, x, y):
    z, d_road = terrain.probe(x, y)
    lo, hi = rule["road_dist"]
    if not (lo <= d_road <= hi):
        return None
    lo, hi = rule["slope"]
    if not (lo <= terrain.slope(x, y) <= hi):
        return None
    if rule["elev"] is not None:
        lo, hi = rule["elev"]
        if not (lo <= z <= hi):
            return None
    if rule["exposure"] is not None:
        lo, hi = rule["exposure"]
        if not (lo <= terrain.exposure(x, y) <= hi):
            return None
    return z


def _emit(rule, rng, terrain, x, y, z, spacing, out, seed, family_name, yaw_to=None):
    """Place one seed plus its cluster siblings.

    `yaw_to` is a world point the object should FACE (its local +Y axis aims at it),
    used by landmarks, horizons and gates.
    """
    lo, hi = rule["cluster"]
    members = rng.randint(lo, hi)
    base_scale = rng.uniform(*rule["scale"])
    placed = 0
    for m in range(members):
        if m == 0:
            px, py, pz, sc = x, y, z, base_scale
        else:
            a = rng.uniform(0, 2 * math.pi)
            r = rule["cluster_r"] * math.sqrt(rng.random())
            px, py = x + r * math.cos(a), y + r * math.sin(a)
            hit = _passes(rule, terrain, px, py)
            if hit is None:
                continue
            pz = hit
            sc = base_scale * rule["scale_falloff"] * rng.uniform(0.75, 1.05)
        if not spacing.ok(px, py, rule["spacing"] * (0.45 if m else 1.0)):
            continue
        spacing.add(px, py)
        tilt = rule["tilt"]
        nx, ny, _ = terrain.normal(px, py) if tilt > 0.0 else (0.0, 0.0, 1.0)
        if yaw_to is not None:
            yaw = math.atan2(yaw_to[1] - py, yaw_to[0] - px)
        elif rule["yaw"]:
            yaw = rng.uniform(0, 2 * math.pi)
        else:
            yaw = 0.0
        out.append({
            "family": family_name,
            "x": px, "y": py, "z": pz,
            "scale": sc,
            "yaw": yaw,
            "tilt_x": ny * tilt, "tilt_y": -nx * tilt,
            "variant": _variant(seed, family_name, px, py),
        })
        placed += 1
    return placed


def _variant(seed, family_name, x, y):
    """Deterministic, locally varied. Neighbours differ; re-runs do not."""
    h = (hash((family_name, int(x * 0.37), int(y * 0.41), seed)) & 0x7FFFFFFF)
    return h


# ---------------------------------------------------------------- the three roles

def _scatter_texture(rule, terrain, bounds, rng, spacing, out, seed, name):
    """Stratified jittered sampling — even coverage without a visible grid."""
    x0, y0, x1, y1 = bounds
    target = rule["count"]
    cells = max(4, int(math.sqrt(target * 4)))
    cw, ch = (x1 - x0) / cells, (y1 - y0) / cells
    order = [(i, j) for i in range(cells) for j in range(cells)]
    rng.shuffle(order)
    placed = 0
    for i, j in order:
        if placed >= target:
            break
        x = x0 + (i + rng.random()) * cw
        y = y0 + (j + rng.random()) * ch
        z = _passes(rule, terrain, x, y)
        if z is None:
            continue
        placed += _emit(rule, rng, terrain, x, y, z, spacing, out, seed, name)
    return placed


def _scatter_accent(rule, terrain, reveals, rng, spacing, out, seed, name):
    """Deliberate placement inside the view cone of each reveal point (§3.4)."""
    half, near, far = rule["cone"]
    placed = 0
    for rv in reveals:
        want = rule["per_reveal"]
        got, tries = 0, 0
        while got < want and tries < want * 40:
            tries += 1
            a = math.radians(rng.uniform(-half, half))
            d = rng.uniform(near, far)
            ca, sa = math.cos(a), math.sin(a)
            fx = rv["fx"] * ca - rv["fy"] * sa
            fy = rv["fx"] * sa + rv["fy"] * ca
            x, y = rv["x"] + fx * d, rv["y"] + fy * d
            z = _passes(rule, terrain, x, y)
            if z is None:
                continue
            n = _emit(rule, rng, terrain, x, y, z, spacing, out, seed, name)
            got += n
            placed += n
        if placed >= rule["count"]:
            break
    return placed


def _scatter_landmark(rule, terrain, reveals, cx, cy, rng, spacing, out, seed, name):
    """The centre of the world: the spot the most reveal points can see.

    One landmark seen from three reveals beats three landmarks seen once each —
    it is what gives a world a centre instead of a checklist.
    """
    half, near, far = rule["cone"]
    cands = []
    for _ in range(900):
        a = rng.uniform(0, 2 * math.pi)
        d = rng.uniform(near, far)
        x, y = cx + d * math.cos(a), cy + d * math.sin(a)
        z = _passes(rule, terrain, x, y)
        if z is None:
            continue
        seen = sum(1 for rv in reveals if _in_cone(rv, x, y, half, near, far))
        if seen == 0:
            continue
        # prefer visible-from-many, and prefer high ground so it reads against sky
        cands.append((seen * 10.0 + terrain.exposure(x, y), x, y, z))
    if not cands:
        return 0
    cands.sort(reverse=True)
    placed = 0
    for score, x, y, z in cands:
        if placed >= rule["count"]:
            break
        if not spacing.ok(x, y, rule["spacing"]):
            continue
        yaw_to = None
        if rule["face_viewer"]:
            seers = [rv for rv in reveals if _in_cone(rv, x, y, half, near, far)]
            pool = seers or reveals
            if pool:
                yaw_to = (sum(r["x"] for r in pool) / len(pool),
                          sum(r["y"] for r in pool) / len(pool))
        placed += _emit(rule, rng, terrain, x, y, z, spacing, out, seed, name, yaw_to)
    return placed


def _scatter_horizon(rule, terrain, reveals, cx, cy, rng, out, seed, name):
    """The thing on the skyline you never reach — a volcano behind the islands.

    Placed far outside the play area, on the ring the most reveal points face, and
    turned toward the lap. Its whole job is to be a silhouette against the sky at
    every distance, so it ignores slope and road-distance rules entirely.
    """
    near, far = rule["ring"]
    half = rule["cone"][0]
    best = None
    for _ in range(600):
        a = rng.uniform(0, 2 * math.pi)
        d = rng.uniform(near, far)
        x, y = cx + d * math.cos(a), cy + d * math.sin(a)
        seen = sum(1 for rv in reveals
                   if _in_cone(rv, x, y, half * 1.6, near * 0.5, far * 1.5))
        if best is None or seen > best[0]:
            best = (seen, x, y)
    if best is None:
        return 0
    _, x, y = best
    z = terrain.z(x, y)
    placed = 0
    for i in range(max(1, rule["count"])):
        ox, oy = (0.0, 0.0) if i == 0 else (rng.uniform(-260, 260), rng.uniform(-260, 260))
        out.append({
            "family": name, "x": x + ox, "y": y + oy, "z": terrain.z(x + ox, y + oy),
            "scale": rng.uniform(*rule["scale"]) * (1.0 if i == 0 else 0.6),
            "yaw": math.atan2(cy - (y + oy), cx - (x + ox)),
            "tilt_x": 0.0, "tilt_y": 0.0,
            "variant": _variant(seed, name, x + ox, y + oy),
        })
        placed += 1
    return placed


def _scatter_gate(rule, terrain, centerline, rng, out, seed, name):
    """ON the centreline — the track runs through it.

    Oriented along the road so the opening lines up with the direction of travel.
    A gate that is 10 degrees off reads as a wall the player is about to hit.
    """
    n = len(centerline)
    fracs = rule["at_frac"] or [0.5]
    placed = 0
    for fr in fracs:
        i = max(1, min(n - 2, int(fr * n)))
        x, y, z = centerline[i]
        j = min(i + 2, n - 1)
        k = max(i - 2, 0)
        heading = math.atan2(centerline[j][1] - centerline[k][1],
                             centerline[j][0] - centerline[k][0])
        out.append({
            "family": name, "x": x, "y": y, "z": z,
            "scale": rng.uniform(*rule["scale"]),
            "yaw": heading,                      # local +X runs along the road
            "tilt_x": 0.0, "tilt_y": 0.0,
            "variant": _variant(seed, name, x, y),
        })
        placed += 1
    return placed


# ---------------------------------------------------------------- public API

def place(families, height_fn, centerline, seed, extent, center,
          density=1.0, verbose=True):
    """Run every family's rule set and return the full placement list.

    families  {name: rule-dict}   — only the keys that differ from RULE_DEFAULTS
    height_fn (x, y) -> (z, d_road)  — lap_theme.height_at bound to a ctx
    returns   [{family, x, y, z, scale, yaw, tilt_x, tilt_y, variant}, ...]

    The caller turns each placement into geometry via its own factories, so this
    module never needs to know what a "boulder" looks like.
    """
    terrain = Terrain(height_fn)
    reveals = reveal_points(centerline)
    cx, cy = center
    bounds = (cx - extent, cy - extent, cx + extent, cy + extent)
    out, report = [], []

    # The big, deliberate things claim their spot FIRST; texture fills in around
    # them. Reverse this and a palm tree can push the skull cave off its ridge.
    prio = {"gate": 0, "horizon": 1, "landmark": 2, "accent": 3, "texture": 4}
    order = sorted(families.items(),
                   key=lambda kv: prio[kv[1].get("role", RULE_DEFAULTS["role"])])

    spacing = _Spacing(cell=24.0)
    for name, override in order:
        rule = dict(RULE_DEFAULTS)
        rule.update(override)
        role = rule["role"]
        if role in ("texture", "accent"):
            rule["count"] = max(0, int(round(rule["count"] * density)))
        if rule["count"] == 0:
            continue
        rng = random.Random(hash((name, seed)) & 0x7FFFFFFF)
        if role == "gate":
            n = _scatter_gate(rule, terrain, centerline, rng, out, seed, name)
        elif role == "horizon":
            n = _scatter_horizon(rule, terrain, reveals, cx, cy, rng, out, seed, name)
        elif role == "landmark":
            n = _scatter_landmark(rule, terrain, reveals, cx, cy, rng, spacing, out, seed, name)
        elif role == "accent":
            n = _scatter_accent(rule, terrain, reveals, rng, spacing, out, seed, name)
        else:
            n = _scatter_texture(rule, terrain, bounds, rng, spacing, out, seed, name)
        report.append(f"{name}:{n}")

    if verbose:
        print(f"[SCATTER] {len(reveals)} reveal points "
              f"({sum(1 for r in reveals if r['kind'] == 'crest')} crests, "
              f"{sum(1 for r in reveals if r['kind'] == 'corner_exit')} corner exits)")
        print(f"[SCATTER] placed {len(out)} across {len(report)} families: "
              + ", ".join(report))
    return out, reveals
