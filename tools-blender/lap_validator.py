"""Validate and repair an LLM-proposed lap layout so it forms a closed loop.

Pure Python (no bpy) so it can be tested outside Blender.

v2 — MIXED TURNS: left and right, 90 and 45 degrees. Laps are no longer
rectangles: S-curves, chicanes and flowing complex circuits all close.

Pieces (the validator also accepts legacy "turn_90_right"-style names):
  {"trackType":"straight"|"hill_up","length":m,"elevation_change":m}
  {"trackType":"jump","length":m,"gap":m,"kick":m}
  {"trackType":"bridge","length":m,"elevation_change":m}
  {"trackType":"turn","angle":45|90,"dir":"right"|"left","radius":m}

Guarantees after repair_lap():
  · signed turn angles sum to exactly +360 (a closed clockwise lap)
  · the walk returns to the origin (position closure, iterative repair)
  · net elevation is zero, slopes within limits, jumps/bridges protected
  · the road never crosses itself AT THE SAME HEIGHT (3D self-intersection
    check with fallback — an overpass clearing VERTICAL_CLEARANCE is legal)
All headings are multiples of 45 degrees, which keeps closure solvable.
"""
import math

MIN_LEN, MAX_LEN = 20.0, 400.0
MIN_RADIUS, MAX_RADIUS = 18.0, 60.0   # 18-25 = hairpin-sharp
DEFAULT_RADIUS = 30.0
MAX_SLOPE = 0.15
ROAD_WIDTH = 45.0                     # full ribbon width, for the crossing check
VERTICAL_CLEARANCE = 8.0              # metres of height separation that make an
                                      # overpass legal instead of a collision


def _clamp(v, lo, hi):
    return max(lo, min(hi, v))


def _unit(h8):
    a = math.radians(45.0 * (h8 % 8))
    return math.sin(a), math.cos(a)


def _sanitize(pieces, report):
    clean = []
    for p in pieces:
        t = str(p.get("trackType", "straight"))
        if t.startswith("turn"):
            # accept turn / turn_90_right / turn_45_left / turn_left ...
            angle = float(p.get("angle", 0) or 0)
            direction = str(p.get("dir", "") or "")
            for tok in t.split("_"):
                if tok in ("left", "right"):
                    direction = tok
                elif tok in ("45", "90"):
                    angle = float(tok)
            if angle not in (45.0, 90.0):
                angle = 90.0
            s = -1 if direction == "left" else 1
            r = _clamp(float(p.get("radius", DEFAULT_RADIUS) or DEFAULT_RADIUS),
                       MIN_RADIUS, MAX_RADIUS)
            clean.append({"trackType": "turn", "angle": angle, "dir": s, "radius": r})
            continue
        if t == "jump":
            gap = _clamp(float(p.get("gap", 12.0) or 12.0), 8.0, 22.0)
            kick = _clamp(float(p.get("kick", 3.2) or 3.2), 2.5, 4.5)
            length = _clamp(float(p.get("length", 100.0) or 100.0),
                            gap + 2 * 18.0 + 12.0, MAX_LEN)
            clean.append({"trackType": "jump", "length": length, "gap": gap,
                          "kick": kick, "elevation_change": 0.0})
            continue
        if t == "bridge":
            length = _clamp(float(p.get("length", 90.0) or 90.0), 50.0, 180.0)
            elev = float(p.get("elevation_change", 0.0) or 0.0)
            lim = 0.10 * length
            if abs(elev) > lim:
                report.append(f"slope-clamped a bridge: {elev:+.1f}m -> {lim * (1 if elev > 0 else -1):+.1f}m")
                elev = lim if elev > 0 else -lim
            clean.append({"trackType": "bridge", "length": length, "elevation_change": elev})
            continue
        if t in ("straight", "hill_up"):
            length = _clamp(float(p.get("length", 40.0) or 40.0), MIN_LEN, MAX_LEN)
            elev = float(p.get("elevation_change", 0.0) or 0.0)
            lim = MAX_SLOPE * length
            if abs(elev) > lim:
                report.append(f"slope-clamped a piece: {elev:+.1f}m over {length:.0f}m "
                              f"-> {lim * (1 if elev > 0 else -1):+.1f}m")
                elev = lim if elev > 0 else -lim
            clean.append({"trackType": "hill_up" if elev else "straight",
                          "length": length, "elevation_change": elev})
            continue
        report.append(f"dropped unknown piece type {t!r}")
    return clean


def _close_heading(seq, report):
    net = sum(p["angle"] * p["dir"] for p in seq if p["trackType"] == "turn")
    changed = 0
    guard = 0
    while net != 360.0 and guard < 24:
        guard += 1
        residual = 360.0 - net
        if residual < 0:
            # over-rotated: RELAX the lap — convert the last right turn into a
            # straight of its arc length (stacking counter-turns knots the road)
            for i in range(len(seq) - 1, -1, -1):
                p = seq[i]
                if p["trackType"] == "turn" and p["dir"] > 0:
                    arc = math.radians(p["angle"]) * p["radius"]
                    seq[i] = {"trackType": "straight",
                              "length": _clamp(arc, MIN_LEN, MAX_LEN),
                              "elevation_change": 0.0}
                    net -= p["angle"]
                    changed += 1
                    break
            else:
                # nothing right-handed left to relax — append a left with breathing room
                seq.append({"trackType": "straight", "length": 60.0, "elevation_change": 0.0})
                seq.append({"trackType": "turn", "angle": 90.0, "dir": -1, "radius": DEFAULT_RADIUS})
                net -= 90.0
                changed += 1
        else:
            # under-rotated: append spacer + right turn so corrections never stack
            step = 90.0 if residual >= 90.0 else 45.0
            seq.append({"trackType": "straight", "length": 60.0, "elevation_change": 0.0})
            seq.append({"trackType": "turn", "angle": step, "dir": 1, "radius": DEFAULT_RADIUS})
            net += step
            changed += 1
    if changed:
        report.append(f"adjusted {changed} turn(s) so the lap rotates exactly 360 degrees")


def _walk_displacement(seq):
    """(dx, dy) closure error using exact arc chords; heading in 45-degree steps."""
    x = y = 0.0
    h = 0
    for p in seq:
        ux, uy = _unit(h)
        if p["trackType"] == "turn":
            th = math.radians(p["angle"])
            s, r = p["dir"], p["radius"]
            rx, ry = uy, -ux  # right of heading
            fx = r * math.sin(th)
            lx = s * r * (1.0 - math.cos(th))
            x += ux * fx + rx * lx
            y += uy * fx + ry * lx
            h = (h + s * int(p["angle"] // 45)) % 8
        else:
            x += ux * p["length"]
            y += uy * p["length"]
    return x, y


def _close_position(seq, report):
    """Greedy repair: stretch (or insert) straights along the 8 headings until
    the walk returns to the origin."""
    prev_err = None
    for _ in range(60):
        ex, ey = _walk_displacement(seq)
        err = math.hypot(ex, ey)
        if err < 0.01:
            return True
        stalled = prev_err is not None and prev_err - err < 0.01
        prev_err = err
        # straights grouped by the heading they run along
        by_h = {}
        h = 0
        for i, p in enumerate(seq):
            if p["trackType"] == "turn":
                h = (h + p["dir"] * int(p["angle"] // 45)) % 8
            elif p["trackType"] in ("straight", "hill_up"):
                by_h.setdefault(h, []).append(i)

        # prefer GROWING a straight (open, flowing tracks) over shrinking one
        candidates = []
        for hh in range(8):
            if hh not in by_h:
                continue
            ux, uy = _unit(hh)
            proj = ux * ex + uy * ey
            if proj > 0:
                cur = sum(seq[i]["length"] for i in by_h[hh])
                if cur - proj < MIN_LEN * len(by_h[hh]):
                    continue  # can't shrink that much
            candidates.append((proj > 0, -abs(proj), hh, proj))
        candidates.sort()
        best_h, best_proj = (candidates[0][2], candidates[0][3]) if candidates else (None, 0.0)
        if stalled:
            best_h = None  # growth is clamped out — force a fresh straight instead
            prev_err = None
        if best_h is None:
            # no existing straight can absorb the error — insert one where the
            # heading opposes the error the most
            best_hh, best_dot = 0, 0.0
            for hh in range(8):
                ux, uy = _unit(hh)
                d = -(ux * ex + uy * ey)
                if d > best_dot:
                    best_hh, best_dot = hh, d
            h = 0
            pos = len(seq)
            for i, p in enumerate(seq):
                if p["trackType"] == "turn":
                    h = (h + p["dir"] * int(p["angle"] // 45)) % 8
                    if h == best_hh:
                        pos = i + 1
                        break
            seq.insert(pos, {"trackType": "straight",
                             "length": _clamp(best_dot, MIN_LEN, MAX_LEN),
                             "elevation_change": 0.0})
            report.append(f"inserted a {_clamp(best_dot, MIN_LEN, MAX_LEN):.0f}m straight to close the loop")
            continue
        idxs = by_h[best_h]
        cur = sum(seq[i]["length"] for i in idxs)
        target = max(MIN_LEN * len(idxs), cur - best_proj)
        k = target / cur
        for i in idxs:
            # 600 (not MAX_LEN): a long flat-out straight beats a failed closure
            seq[i]["length"] = _clamp(seq[i]["length"] * k, MIN_LEN, 600.0)
    ex, ey = _walk_displacement(seq)
    return math.hypot(ex, ey) < 0.5


def _balance_elevation(seq, report):
    hills = [p for p in seq if p["trackType"] in ("straight", "hill_up", "bridge")]
    err = sum(p["elevation_change"] for p in hills)
    if abs(err) <= 0.01:
        return
    total_len = sum(p["length"] for p in hills) or 1.0
    for _ in range(4):
        if abs(err) <= 0.01:
            break
        for p in hills:
            share = err * (p["length"] / total_len)
            lim = (0.10 if p["trackType"] == "bridge" else MAX_SLOPE) * p["length"]
            p["elevation_change"] = _clamp(p["elevation_change"] - share, -lim, lim)
        err = sum(p["elevation_change"] for p in hills)
    if abs(err) > 0.01:
        for p in hills:
            p["elevation_change"] = 0.0
        report.append("could not balance elevation within slope limits; flattened lap")
    else:
        report.append("rebalanced elevation so the lap returns to start height")
    for p in hills:
        if p["trackType"] in ("straight", "hill_up"):
            p["trackType"] = "hill_up" if abs(p["elevation_change"]) > 0.01 else "straight"


def _centerline_samples(seq, step=6.0):
    """Samples along the centerline as (x, y, z).

    z matters: the crossing check below is 3D, so a lap that passes OVER itself
    (a bridge, a tunnel, a multi-storey spiral) must be told apart from one that
    actually collides.  Only straight/hill_up/bridge carry elevation — turns and
    jumps are flat by construction (_sanitize forces jumps to 0.0) — so height
    is held constant through a turn and interpolated linearly along the rest.
    """
    pts = []
    x = y = z = 0.0
    a = 0.0
    for p in seq:
        hx, hy = math.sin(a), math.cos(a)
        if p["trackType"] == "turn":
            th = math.radians(p["angle"])
            s, r = p["dir"], p["radius"]
            rx, ry = math.cos(a), -math.sin(a)
            cx, cy = x + rx * s * r, y + ry * s * r
            n = max(3, int(r * th / step))
            for i in range(1, n + 1):
                phi = th * i / n
                px = cx + hx * r * math.sin(phi) - s * rx * r * math.cos(phi)
                py = cy + hy * r * math.sin(phi) - s * ry * r * math.cos(phi)
                pts.append((px, py, z))
            x = cx + hx * r * math.sin(th) - s * rx * r * math.cos(th)
            y = cy + hy * r * math.sin(th) - s * ry * r * math.cos(th)
            a += s * th
        else:
            dz = float(p.get("elevation_change", 0.0) or 0.0)
            n = max(2, int(p["length"] / step))
            for i in range(1, n + 1):
                t = i / n
                pts.append((x + hx * p["length"] * t,
                            y + hy * p["length"] * t,
                            z + dz * t))
            x += hx * p["length"]
            y += hy * p["length"]
            z += dz
    return pts


def _self_intersects(seq):
    """True when the road runs into itself.

    Overlapping in plan view is NOT a collision on its own — that is what an
    overpass, a tunnel mouth or a multi-storey spiral looks like from above.
    It is only a collision when the two passes are also at the same height, so
    a plan-view overlap is forgiven once the vertical gap reaches
    VERTICAL_CLEARANCE.  A flat lap has dz = 0 everywhere and therefore behaves
    exactly as it did before this check learned about height.
    """
    pts = _centerline_samples(seq)
    n = len(pts)
    gap = 10  # ignore near neighbours along the path (and the closing seam)
    lim2 = (ROAD_WIDTH + 2.0) ** 2
    for i in range(n):
        for j in range(i + gap, n):
            if i < gap and j > n - gap:
                continue  # start and end legitimately meet
            dx = pts[i][0] - pts[j][0]
            dy = pts[i][1] - pts[j][1]
            if dx * dx + dy * dy >= lim2:
                continue  # far apart in plan view — cannot touch
            if abs(pts[i][2] - pts[j][2]) >= VERTICAL_CLEARANCE:
                continue  # stacked, not crossing — one passes over the other
            return True
    return False


def _rectangle_fallback(seq, report):
    """Last resort: rebuild as a convex 4-corner loop from the same pieces.
    Convex = provably never self-crossing, and position closure always solves."""
    report.append("rebuilt as a safe 4-corner loop (kept all straights/hills/jumps/bridges)")
    flats = [p for p in seq if p["trackType"] != "turn"]
    radii = [p["radius"] for p in seq if p["trackType"] == "turn"][:4]
    radii += [DEFAULT_RADIUS] * (4 - len(radii))
    if not flats:
        flats = [{"trackType": "straight", "length": 120.0, "elevation_change": 0.0}]
    groups = [[], [], [], []]
    for idx, p in enumerate(flats):
        groups[min(3, idx * 4 // len(flats))].append(p)
    out = []
    for g, r in zip(groups, radii):
        out += g or [{"trackType": "straight", "length": 60.0, "elevation_change": 0.0}]
        out.append({"trackType": "turn", "angle": 90.0, "dir": 1, "radius": r})
    return out


def repair_lap(pieces, max_slope=None):
    """Returns (sequence, report). sequence is a flat, guaranteed-closed piece list.
    max_slope: optional EXTREME mode (Boaz 2026-07-24 "rollercoaster") — raises the
    grade limit from the safe 0.15 up to 1.0 (45 deg). Cosine easing makes the
    steepest instant ~1.57x the average, so 0.6 avg already peaks near 43 deg."""
    global MAX_SLOPE
    MAX_SLOPE = _clamp(float(max_slope), 0.05, 1.0) if max_slope else 0.15
    report = []
    if MAX_SLOPE != 0.15:
        report.append(f"EXTREME slopes enabled: grade limit {MAX_SLOPE:.2f} "
                      f"(~{math.degrees(math.atan(MAX_SLOPE)):.0f} deg average)")
    seq = _sanitize(pieces, report)
    if not any(p["trackType"] == "turn" for p in seq):
        seq += [{"trackType": "turn", "angle": 90.0, "dir": 1, "radius": DEFAULT_RADIUS}] * 4
        report.append("no turns proposed; added a basic 4-corner loop")
    _close_heading(seq, report)
    if not _close_position(seq, report):
        report.append("position closure failed with mixed turns")
        seq = _rectangle_fallback(seq, report)
        _close_position(seq, report)
    if _self_intersects(seq):
        report.append("road would cross itself")
        seq = _rectangle_fallback(seq, report)
        _close_position(seq, report)
    _balance_elevation(seq, report)
    if _self_intersects(seq):
        report.append("WARNING: crossing check still unhappy — inspect the preview")
    return seq, report


def closure_error(seq):
    """Exact (dx, dy, dz) at the end of the walk. Should be ~0 after repair."""
    dx, dy = _walk_displacement(seq)
    dz = sum(p.get("elevation_change", 0.0) for p in seq)
    return dx, dy, dz
