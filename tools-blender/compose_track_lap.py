"""Blender --background bridge: build a full closed lap from an LLM-designed layout.

Usage:
  blender --background --python compose_track_lap.py -- --params_file "...\\lap_params.json" [--preview "...\\lap_preview.png"]

v2: flat piece sequences with MIXED turns (left/right, 45/90) from lap_validator,
plus the NORMALS GUARD — every drivable/visible ribbon is verified to face UP
before export (Blender renders double-sided and once hid a fully inverted road
from us; Unity backface-culls and showed nothing. Never again — the check runs
on every build).
"""
import sys
import os
import re
import json
import math
import traceback

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Vector  # noqa: E402
from create_track_pieces import (  # noqa: E402
    clear_scene, create_empty, export_fbx, make_material, ROAD_HALF, SHOULDER,
    EXPORT_DIR,
)
from lap_validator import repair_lap, closure_error  # noqa: E402

HALF = ROAD_HALF + SHOULDER
TURN_SECTIONS = 12          # cross-sections per 90 degrees of turn
STRAIGHT_STEP = 5.0         # metres between cross-sections on straights/hills


def get_arg(flag):
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    if flag in argv:
        i = argv.index(flag)
        if i + 1 < len(argv):
            return argv[i + 1]
    return None


def ensure_upfacing(name):
    """THE RULE (Boaz, 2026-07-19): no track surface ever ships facing down.

    PER FACE, not per mesh (fixed 2026-08-06). The original took a majority vote over the
    whole object and flipped everything — which is right for a mesh that is uniformly
    inside-out and WRONG for one that is partly inside-out, where it simply swaps which
    half is broken and then prints PASS.

    That is exactly what was happening. Measured on the toon_isle build:

        Kerbs      1,532 up / 1,418 down   <- a FLAT ribbon, 48% inside-out
        EdgeLines  1,437 up /   718 down   <- 33% inside-out, and "auto-flipped" every run

    A downward face receives no sun at all, only ambient — and ambient here is a saturated
    cyan sky dome. So half the kerbs and half the centre lines rendered as flat dark cyan,
    which is the "cyan road" Boaz reported. It survived turning shadows off, because there
    was never a shadow to remove.

    Flat ribbons must be 100% up. Solid slabs legitimately have an underside, so they keep
    the old whole-mesh vote — `flat=True` is what says "this one is a ribbon".
    """
    obj = bpy.data.objects.get(name)
    if obj is None or obj.type != "MESH":
        return True
    mesh = obj.data
    up = sum(1 for p in mesh.polygons if p.normal.z > 0.05)
    down = sum(1 for p in mesh.polygons if p.normal.z < -0.05)
    if down > up:
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        print(f"[LAP] NORMALS GUARD: '{name}' was facing DOWN — auto-flipped")
        return False
    return True


def ensure_ribbon_upfacing(name):
    """Flip the individual faces of a FLAT ribbon that point downward. See ensure_upfacing."""
    obj = bpy.data.objects.get(name)
    if obj is None or obj.type != "MESH":
        return 0
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.normal_update()
    bad = [f for f in bm.faces if f.normal.z < -0.05]
    if bad:
        bmesh.ops.reverse_faces(bm, faces=bad)
        bm.to_mesh(mesh)
        mesh.update()
    bm.free()
    if bad:
        print(f"[LAP] NORMALS GUARD: '{name}' had {len(bad)} inside-out faces — flipped per face")
    return len(bad)


def build_lap_mesh(sequence, surface=None, wild=False):
    """`wild=True` (Boaz 2026-08-06: "road with no fences or shoulders, no flags, just
    road and nature") strips every piece of circuit furniture — GP walls, kerbs, runoff
    aprons, flag poles — and leaves tarmac meeting terrain directly. The geometry is
    still computed and simply not linked: cheaper to read than re-indenting four long
    blocks, and it keeps the wild and circuit paths provably identical up to the edge."""
    """Walk the flat piece sequence emitting cross-sections; returns
    (road_obj, centerline, section_modes, turn_infos, kerb_strips, bridge_infos)."""
    verts, faces = [], []
    turn_infos, kerb_strips, bridge_infos = [], [], []
    billboard_spots = []
    section_modes = []
    section_speed = []  # 0..1 per section: how FAST cars arrive here (drives runoff width)
    skip_faces = set()
    want_kerbs = (not wild) and (surface is None or surface.get("kerbs", True))
    x = y = z = 0.0
    a = 0.0  # heading, 0 = +Y
    banner_side = 1

    def emit(px, py, pz, rx, ry, half=HALF, mode="road", speed=0.5):
        verts.append((px - rx * half, py - ry * half, pz))
        verts.append((px + rx * half, py + ry * half, pz))
        section_modes.append(mode)
        section_speed.append(speed)

    def sm(t):
        return t * t * (3 - 2 * t)

    emit(0.0, 0.0, 0.0, math.cos(a), -math.sin(a))

    for p in sequence:
        hx, hy = math.sin(a), math.cos(a)
        rx, ry = math.cos(a), -math.sin(a)
        kind = p["trackType"]

        if kind == "turn":
            th = math.radians(p["angle"])
            s, r = p["dir"], p["radius"]
            cx, cy = x + rx * s * r, y + ry * s * r
            n = max(4, int(round(TURN_SECTIONS * p["angle"] / 90.0)))
            # chevron warning board ~55m before the corner, on the OUTER side
            billboard_spots.append({
                "x": x - hx * 55.0, "y": y - hy * 55.0, "z": z,
                "hx": hx, "hy": hy, "kind": "chevron", "dir": s,
                "side": -s,  # outer side of the coming turn
            })
            turn_speed = 0.15 + (r / 60.0) * 0.45  # tight = slow, sweeper = quicker
            # flag spots: outer edge at entry and exit
            exit_x = cx + hx * r * math.sin(th) - s * rx * r * math.cos(th)
            exit_y = cy + hy * r * math.sin(th) - s * ry * r * math.cos(th)
            orx = rx * math.cos(th) - s * hx * math.sin(th)
            ory = ry * math.cos(th) - s * hy * math.sin(th)
            turn_infos.append({
                "z": z, "radius": r,
                "flag_spots": [
                    (x - s * rx * (HALF + 8.0), y - s * ry * (HALF + 8.0)),
                    (exit_x - s * orx * (HALF + 8.0), exit_y - s * ory * (HALF + 8.0)),
                ],
            })
            # (kerbs are no longer collected per-turn — the FULL-ROUTE kerb pass
            # below rides both road edges for the whole lap, Boaz 2026-07-24)
            for i in range(1, n + 1):
                phi = th * i / n
                px = cx + hx * r * math.sin(phi) - s * rx * r * math.cos(phi)
                py = cy + hy * r * math.sin(phi) - s * ry * r * math.cos(phi)
                nrx = rx * math.cos(phi) - s * hx * math.sin(phi)
                nry = ry * math.cos(phi) - s * hy * math.sin(phi)
                emit(px, py, z, nrx, nry, speed=turn_speed)
            x, y = exit_x, exit_y
            a += s * th
            continue

        length = p["length"]
        if kind == "jump":
            gap, kick = p["gap"], p["kick"]
            ramp, land = 18.0, 18.0
            flat = max(3.0, (length - gap - ramp - land) / 2)

            def at(d, h):
                emit(x + hx * d, y + hy * d, z + h, rx, ry, speed=1.0)

            at(flat * 0.5, 0.0)
            at(flat, 0.0)
            for i in range(1, 5):
                t = i / 4
                at(flat + ramp * t, kick * t ** 1.6)
            skip_faces.add(len(verts) // 2 - 1)
            for i in range(0, 5):
                t = i / 4
                at(flat + ramp + gap + land * t, kick * 0.45 * (1 - t) ** 1.4)
            at(length, 0.0)
            x += hx * length
            y += hy * length
            continue

        if kind == "bridge":
            elev = p["elevation_change"]
            narrow = 8.0
            n = max(6, int(round(length / 5.0)))
            z0 = z
            for i in range(1, n + 1):
                t = i / n
                ease = (1.0 - math.cos(math.pi * t)) / 2.0
                if t < 0.15:
                    w = HALF + (narrow - HALF) * sm(t / 0.15)
                elif t > 0.85:
                    w = narrow + (HALF - narrow) * sm((t - 0.85) / 0.15)
                else:
                    w = narrow
                mode = "chasm" if 0.12 <= t <= 0.88 else "road"
                emit(x + hx * length * t, y + hy * length * t, z0 + elev * ease,
                     rx, ry, w, mode, speed=0.55)
            bridge_infos.append({"entry": (x, y), "heading": (hx, hy),
                                 "right": (rx, ry), "z": z0, "z_end": z0 + elev,
                                 "length": length, "narrow": narrow})
            x += hx * length
            y += hy * length
            z = z0 + elev
            continue

        # straight / hill
        elev = p["elevation_change"]
        n = max(2, int(round(length / STRAIGHT_STEP)))
        z0 = z
        if length >= 140.0:
            banner_side = -banner_side  # alternate sides along the lap
            billboard_spots.append({
                "x": x + hx * length * 0.5, "y": y + hy * length * 0.5,
                "z": z0 + elev * 0.5, "hx": hx, "hy": hy,
                "kind": "banner", "dir": 1, "side": banner_side,
            })
        for i in range(1, n + 1):
            t = i / n
            ease = (1.0 - math.cos(math.pi * t)) / 2.0
            emit(x + hx * length * t, y + hy * length * t, z0 + elev * ease, rx, ry,
                 speed=max(0.25, min(1.0, (length * t) / 150.0)))
        x += hx * length
        y += hy * length
        z = z0 + elev

    # if the final cross-section coincides with the first, drop it — the weld
    # faces below close the seam without degenerate zero-area triangles
    if len(verts) >= 4:
        fx = (verts[-2][0] + verts[-1][0]) / 2 - (verts[0][0] + verts[1][0]) / 2
        fy = (verts[-2][1] + verts[-1][1]) / 2 - (verts[0][1] + verts[1][1]) / 2
        if math.hypot(fx, fy) < 0.1:
            verts = verts[:-2]
            section_modes = section_modes[:-1]
            section_speed = section_speed[:-1]

    n_sections = len(verts) // 2

    # --- SOLID SLAB, not a one-sided ribbon: top + underside + side walls +
    # end caps at jump gaps. A one-sided road disappears whenever the camera is
    # below it (falls, bridges over chasms) and the car reads as "hovering on
    # nothing" — Boaz's hover was a parked car on an invisible-from-below deck.
    DECK = 0.8
    NB = n_sections * 2  # bottom ring vertex offset
    for i in range(n_sections):
        L, R = verts[i * 2], verts[i * 2 + 1]
        verts.append((L[0], L[1], L[2] - DECK))
        verts.append((R[0], R[1], R[2] - DECK))

    pairs = [(s, s + 1) for s in range(n_sections - 1) if s not in skip_faces]
    pairs.append((n_sections - 1, 0))  # closing weld
    for a, b in pairs:
        tL, tR = a * 2, a * 2 + 1
        uL, uR = b * 2, b * 2 + 1
        bL, bR = NB + a * 2, NB + a * 2 + 1
        cL, cR = NB + b * 2, NB + b * 2 + 1
        faces.append((tL, tR, uL))          # top (normals UP — THE RULE)
        faces.append((tR, uR, uL))
        faces.append((bL, cL, cR, bR))      # underside (normals DOWN)
        faces.append((tL, uL, cL, bL))      # left wall (outward)
        faces.append((tR, bR, cR, uR))      # right wall (outward)
    for s in skip_faces:                    # jump gap end caps
        faces.append((s * 2, s * 2 + 1, NB + s * 2 + 1, NB + s * 2))              # take-off lip
        faces.append((NB + (s + 1) * 2, NB + (s + 1) * 2 + 1, (s + 1) * 2 + 1, (s + 1) * 2))  # landing face

    mesh = bpy.data.meshes.new("Road")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("Road", mesh)
    bpy.context.collection.objects.link(obj)

    if surface:
        h = surface["hex"].lstrip("#")
        color = tuple((int(h[i:i + 2], 16) / 255.0) ** 2.2 for i in (0, 2, 4))
        rough = surface.get("roughness", 0.9)
    else:
        color, rough = (0.011, 0.009, 0.020), 0.9  # near-black asphalt #211E2B
    mat = make_material("MAT_Road", color)
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Roughness"].default_value = rough
    obj.data.materials.append(mat)

    # --- FULL-ROUTE RACING KERBS (Boaz 2026-07-24: red/white striped shoulders
    # along the ENTIRE route, high density): a ribbon riding each road edge for
    # the whole lap — half on the shoulder, half apron beyond it. Ribbons break
    # at jump gaps and close around the lap weld. Stripe density comes from
    # build_kerbs, which resamples these spans down to ~2.5m segments.
    if want_kerbs:
        KERB_IN, KERB_OUT = 1.5, 1.5
        for side in (0, 1):
            strip = []
            for k in range(n_sections + 1):
                s_i = k % n_sections
                L, R = verts[s_i * 2], verts[s_i * 2 + 1]
                ux, uy = R[0] - L[0], R[1] - L[1]
                w = math.hypot(ux, uy) or 1.0
                ux, uy = ux / w, uy / w
                e, sgn = (L, 1.0) if side == 0 else (R, -1.0)
                kz = e[2] + 0.07
                strip.append(((e[0] + sgn * ux * KERB_IN, e[1] + sgn * uy * KERB_IN, kz),
                              (e[0] - sgn * ux * KERB_OUT, e[1] - sgn * uy * KERB_OUT, kz)))
                if s_i in skip_faces:  # the gap starts after this section
                    if len(strip) >= 2:
                        kerb_strips.append(strip)
                    strip = []
            if len(strip) >= 2:
                kerb_strips.append(strip)

    # --- road paint: edge lines, dashed lane dividers, start line ---
    def section_frame(s_i):
        L, R = verts[s_i * 2], verts[s_i * 2 + 1]
        ux, uy = R[0] - L[0], R[1] - L[1]
        w = math.hypot(ux, uy) or 1.0
        return L, R, ux / w, uy / w, w * 0.5

    lv, lf = [], []
    # Solid white edge lines pulled INWARD to the rim of the striped shoulder —
    # the band between this line and the kerb reads as a wide pro-circuit
    # shoulder (Boaz: "make the road shoulders wider"). Offsets scale with the
    # local half-width so the paint converges naturally on narrow bridges.
    for side in (0, 1):
        base = len(lv)
        for s_i in range(n_sections):
            L, R, ux, uy, hw = section_frame(s_i)
            f = hw / HALF
            o, sgn = (L, 1.0) if side == 0 else (R, -1.0)
            for d in (4.4 * f, 5.0 * f):
                lv.append((o[0] + sgn * ux * d, o[1] + sgn * uy * d, o[2] + 0.05))
        for s_i in range(n_sections - 1):
            if s_i in skip_faces:
                continue
            v = base + s_i * 2
            lf.append((v, v + 2, v + 3, v + 1))
    # THREE LANES (Boaz): two dashed white divider lines splitting the drivable
    # band between the edge lines into three equal highway-style lanes.
    for lane in (-1, 1):
        base = len(lv)
        for s_i in range(n_sections):
            L, R, ux, uy, hw = section_frame(s_i)
            f = hw / HALF
            cx_, cy_, cz_ = (L[0] + R[0]) / 2, (L[1] + R[1]) / 2, (L[2] + R[2]) / 2
            off = lane * 5.8 * f
            for d in (off - 0.3 * f, off + 0.3 * f):
                lv.append((cx_ + ux * d, cy_ + uy * d, cz_ + 0.05))
        for s_i in range(n_sections - 1):
            if s_i in skip_faces or s_i % 2 == 1:  # dash: paint, gap, paint...
                continue
            v = base + s_i * 2
            lf.append((v, v + 2, v + 3, v + 1))
    L0, R0, L1, R1 = verts[0], verts[1], verts[2], verts[3]
    sbase = len(lv)
    for pt in (L0, R0, L1, R1):
        lv.append((pt[0], pt[1], pt[2] + 0.06))
    lf.append((sbase, sbase + 2, sbase + 3, sbase + 1))

    lmesh = bpy.data.meshes.new("EdgeLines")
    lmesh.from_pydata(lv, [], lf)
    lmesh.update()
    lobj = bpy.data.objects.new("EdgeLines", lmesh)
    bpy.context.collection.objects.link(lobj)
    lobj.data.materials.append(make_material("MAT_EdgeLine", (0.94, 0.87, 0.76)))

    # --- SPEED-ADAPTIVE RUNOFF APRONS (Boaz: slow-down strips beside the road,
    # -20% speed, "width adjusts according to the speed"): gravel/sand shoulders
    # from the road edge outward — 2m at hairpins, up to 8m where cars arrive
    # flat-out. Color complements the road surface. Installer: Runoff profile 0.8.
    def apron_w(si):
        return 2.0 + 6.0 * section_speed[si]

    av, af_ = [], []
    for side in (0, 1):
        base_prev = None
        for s in range(n_sections):
            s2 = (s + 1) % n_sections
            ok = (s not in skip_faces and section_modes[s] == "road"
                  and section_modes[s2] == "road")
            if ok:
                for si in (s, s2):
                    L_, R_ = verts[si * 2], verts[si * 2 + 1]
                    if math.hypot(R_[0] - L_[0], R_[1] - L_[1]) < HALF * 2 - 1.0:
                        ok = False
            if not ok:
                base_prev = None
                continue

            def ap_section(si):
                L_, R_ = verts[si * 2], verts[si * 2 + 1]
                e = L_ if side == 0 else R_
                ox, oy = L_[0] - R_[0], L_[1] - R_[1]
                m_ = math.hypot(ox, oy) or 1.0
                ox, oy = ox / m_, oy / m_
                if side == 1:
                    ox, oy = -ox, -oy
                b = len(av)
                av.append((e[0], e[1], e[2] - 0.03))
                av.append((e[0] + ox * apron_w(si), e[1] + oy * apron_w(si), e[2] - 0.03))
                return b

            a_ = base_prev if base_prev is not None else ap_section(s)
            b_ = ap_section(s2)
            af_.append((a_, b_, b_ + 1, a_ + 1) if side == 0 else (a_ + 1, b_ + 1, b_, a_))
            base_prev = b_ if s2 != 0 else None

    amesh = bpy.data.meshes.new("Runoff")
    amesh.from_pydata(av, [], af_)
    amesh.update()
    aobj = bpy.data.objects.new("Runoff", amesh)
    if not wild:
        bpy.context.collection.objects.link(aobj)
    if surface:
        rc = surface["hex"].lstrip("#")
        rcol = tuple((int(rc[i:i + 2], 16) / 255.0) ** 2.2 for i in (0, 2, 4))
    else:
        rcol = (0.055, 0.05, 0.095)
    gravel = tuple(rcol[i] * 0.35 + (0.36, 0.31, 0.22)[i] * 0.65 for i in range(3))
    aobj.data.materials.append(make_material("MAT_RunoffGravel", gravel))
    print(f"[LAP] runoff aprons: {len(af_)} faces, width 2-8m by section speed")

    # --- GP BARRIER WALLS (Boaz: "grand-prix look — low cement wall next to the
    # road"): a 1.1m concrete wall OUTSIDE the runoff apron, following elevation,
    # broken at jump gaps and bridge spans (falling there is gameplay). Red accent
    # blocks every few segments give the GP rhythm. The Unity installer makes
    # them Barrier surfaces: glide + energy penalty, never ground.
    wv, wf_, wmat = [], [], []
    WALL_T, WALL_H = 0.9, 2.6
    WALL_SKIRT = 3.0  # extend below ground to seal terrain dips
    WALL_LEAN = 0.7071  # sin(45°) — top leans inward toward road by WALL_H * WALL_LEAN
    # SYMMETRIC PRO FENCE (Boaz 2026-07-24: "both sides, look alike, professional"):
    # the wall used to trail the speed-adaptive apron edge (2-8m), so the two
    # fences wandered in and out. Now both run PARALLEL at one constant offset —
    # past the widest apron — like a real circuit. The apron gameplay underneath
    # keeps its adaptive width; only the fence line is uniform.
    WALL_GAP = 8.6

    def pair_ok(s):
        s2 = (s + 1) % n_sections
        if s in skip_faces:
            return False
        if section_modes[s] != "road" or section_modes[s2] != "road":
            return False
        for si in (s, s2):
            L_, R_ = verts[si * 2], verts[si * 2 + 1]
            if math.hypot(R_[0] - L_[0], R_[1] - L_[1]) < HALF * 2 - 1.0:
                return False  # bridge taper — no walls on the narrow deck
        return True

    for side in (0, 1):  # 0 = left edge, 1 = right edge
        def wall_section(si):
            L_, R_ = verts[si * 2], verts[si * 2 + 1]
            e = L_ if side == 0 else R_
            ox, oy = L_[0] - R_[0], L_[1] - R_[1]
            m_ = math.hypot(ox, oy) or 1.0
            ox, oy = ox / m_, oy / m_
            if side == 1:
                ox, oy = -ox, -oy
            gap = WALL_GAP  # constant on both sides — symmetric parallel fences
            base = len(wv)
            lean = WALL_H * WALL_LEAN  # how far the top leans inward
            for d in (gap, gap + WALL_T):
                wv.append((e[0] + ox * d, e[1] + oy * d, e[2] - WALL_SKIRT))                     # bottom
                wv.append((e[0] + ox * (d - lean), e[1] + oy * (d - lean), e[2] + WALL_H))       # top (leaned in)
            return base  # base+0 inB, +1 inT, +2 outB, +3 outT

        def q(a, b, c, d):
            wf_.append((a, b, c, d) if side == 0 else (d, c, b, a))

        prev = None
        run_start = None
        for s in list(range(n_sections)):
            if pair_ok(s):
                a = prev if prev is not None else wall_section(s)
                b = wall_section((s + 1) % n_sections)
                # DENSE RED/WHITE ON THE FENCE (Boaz 2026-08-09: this is where he wanted the
                # tight pattern -- I had put it on the kerb instead, and the kerb is back to
                # 2.5 m). It was `(s // 6) % 5 == 0`: six sections of red followed by
                # twenty-four of bare concrete, i.e. about 48 m on and 192 m off, which reads
                # as an occasional stain rather than as a pattern. Alternating every section
                # gives a continuous barrier stripe.
                #
                # GRANULARITY IS THE SECTION SPACING, ~8 m. Finer than that needs the wall
                # subdivided along its length, which doubles its face count -- worth doing if 8 m
                # still reads as coarse at speed, but not worth spending the budget on blind.
                accent = s % 2
                q(a, b, b + 1, a + 1)          # inner face (toward road)
                q(a + 2, a + 3, b + 3, b + 2)  # outer face
                q(a + 1, b + 1, b + 3, a + 3)  # top
                wmat += [accent, accent, accent]
                if run_start is None:
                    run_start = a
                    q(a, a + 1, a + 3, a + 2)  # start cap
                    wmat.append(accent)
                prev = b
            else:
                if prev is not None:
                    q(prev, prev + 2, prev + 3, prev + 1)  # end cap
                    wmat.append(0)
                prev = None
                run_start = None

    wmesh = bpy.data.meshes.new("Walls")
    wmesh.from_pydata(wv, [], wf_)
    wmesh.update()
    for poly, mi in zip(wmesh.polygons, wmat):
        poly.material_index = mi
    wobj = bpy.data.objects.new("Walls", wmesh)
    if not wild:
        bpy.context.collection.objects.link(wobj)
    wobj.data.materials.append(make_material("MAT_WallConcrete", (0.52, 0.50, 0.56)))
    wobj.data.materials.append(make_material("MAT_WallAccent", (0.79, 0.04, 0.06)))
    if wild:
        print("[LAP] WILD ROAD: no walls, no kerbs, no runoff aprons, no flags — "
              "tarmac meets terrain directly")
    else:
        print(f"[LAP] GP walls: {len(wf_)} faces on both edges")

    centerline = [((verts[i * 2][0] + verts[i * 2 + 1][0]) / 2,
                   (verts[i * 2][1] + verts[i * 2 + 1][1]) / 2,
                   verts[i * 2][2]) for i in range(n_sections)]
    return (obj, centerline, section_modes, turn_infos, kerb_strips, bridge_infos,
            billboard_spots)


def render_beauty(path, centerline):
    scene = bpy.context.scene
    i = max(2, len(centerline) // 8)
    px, py, pz = centerline[i]
    tx, ty, tz = centerline[min(i + 10, len(centerline) - 1)]
    back = Vector((px - tx, py - ty, 0.0))
    back.normalize()
    cam_pos = Vector((px, py, pz)) + back * 30 + Vector((0, 0, 14))
    look = Vector((tx, ty, tz + 4))

    cam_data = bpy.data.cameras.new("BeautyCam")
    cam_data.lens = 30
    cam_data.clip_end = 6000.0
    cam = bpy.data.objects.new("BeautyCam", cam_data)
    cam.location = cam_pos
    direction = look - cam_pos
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    sun_data = bpy.data.lights.new("BeautySun", type="SUN")
    sun_data.energy = 3.0
    sun = bpy.data.objects.new("BeautySun", sun_data)
    sun.rotation_euler = (1.15, 0.2, 0.8)
    bpy.context.collection.objects.link(sun)

    try:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.objects.remove(sun, do_unlink=True)
    print(f"[LAP] Beauty shot rendered: {path}")


def render_preview(path):
    scene = bpy.context.scene
    xs, ys = [], []
    for obj in scene.objects:
        if obj.type == "MESH":
            for v in obj.data.vertices:
                w = obj.matrix_world @ v.co
                xs.append(w.x)
                ys.append(w.y)
    if not xs:
        return
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    span = max(max(xs) - min(xs), max(ys) - min(ys)) * 1.15

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = span
    cam_data.clip_end = 6000.0
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    cam.location = (cx, cy, 900)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    sun_data = bpy.data.lights.new("PreviewSun", type="SUN")
    sun_data.energy = 3.0
    sun = bpy.data.objects.new("PreviewSun", sun_data)
    sun.rotation_euler = (0.6, 0.2, 0)
    bpy.context.collection.objects.link(sun)

    try:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 800
    scene.render.resolution_y = 800
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.objects.remove(sun, do_unlink=True)
    print(f"[LAP] Preview rendered: {path}")


def main():
    params_path = get_arg("--params_file")
    preview_path = get_arg("--preview")
    if not params_path or not os.path.isfile(params_path):
        print(f"[LAP] ERROR: params file missing: {params_path}")
        sys.exit(2)
    try:
        with open(params_path, "r", encoding="utf-8-sig") as f:
            text = f.read()
        try:
            params = json.loads(text)
        except json.JSONDecodeError:
            cleaned = re.sub(r"[^\x00-\x7F]+", "", text)
            cleaned = re.sub(r"```[a-zA-Z]*", "", cleaned)
            cleaned = re.sub(r",\s*([\]}])", r"\1", cleaned)
            params = json.loads(cleaned)
            print("[LAP] WARNING: spec JSON needed cleanup (stripped plus-minus signs / fences / trailing commas)")
    except Exception as e:
        print(f"[LAP] ERROR reading params: {e}")
        sys.exit(3)

    if isinstance(params, dict):
        pieces = params.get("pieces")
        theme = params.get("theme")
        seed = int(params.get("seed", 7) or 7)
        surface_name = params.get("surface")
        rock_density = max(0.2, min(2.5, float(params.get("rock_density", 1.0) or 1.0)))
        peak_scale = max(0.4, min(1.6, float(params.get("peak_scale", 1.0) or 1.0)))
        flora_density = max(0.0, min(2.5, float(params.get("flora_density", 1.0) or 1.0)))
        # Frame furniture (lap_landmarks): 0 turns it off, 1 gives the ~3-per-second beat
        # the speed cue is designed around. Separate from flora_density on purpose --
        # small scatter and big silhouettes are different jobs and tune independently.
        landmark_density = max(0.0, min(3.0, float(params.get("landmark_density", 1.0) or 1.0)))
        obstacles = max(0.0, min(1.5, float(params.get("obstacles", 0.0) or 0.0)))
        max_slope = params.get("max_slope")          # None = safe default 0.15
        center_peak = max(0.0, min(280.0, float(params.get("center_peak", 0.0) or 0.0)))
    else:
        pieces, theme, seed, surface_name = params, None, 7, None
        rock_density = peak_scale = flora_density = landmark_density = 1.0
        obstacles = 0.0
        max_slope = None
        center_peak = 0.0
    if not isinstance(pieces, list) or not pieces:
        print("[LAP] ERROR: params must contain a non-empty array of pieces")
        sys.exit(3)

    surface = None
    try:
        db_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "road_surfaces.json")
        with open(db_path, "r", encoding="utf-8-sig") as f:
            db = json.load(f)
        if not surface_name and theme:
            surface_name = db.get("theme_defaults", {}).get(theme)
        if surface_name:
            surface = db["surfaces"].get(surface_name)
            if surface is None:
                print(f"[LAP] WARNING: unknown surface {surface_name!r}, using asphalt")
                surface = db["surfaces"]["asphalt"]
            else:
                print(f"[LAP] road surface: {surface_name} ({surface.get('desc', '')})")
    except Exception as e:
        print(f"[LAP] WARNING: surface database unavailable ({e}); using default road look")

    print(f"[LAP] {len(pieces)} pieces proposed by AI")
    sequence, report = repair_lap(pieces, max_slope)
    for line in report:
        print(f"[LAP] repair: {line}")
    n_left = sum(1 for p in sequence if p["trackType"] == "turn" and p["dir"] < 0)
    n_right = sum(1 for p in sequence if p["trackType"] == "turn" and p["dir"] > 0)
    print(f"[LAP] layout: {len(sequence)} pieces, {n_right} right / {n_left} left turns")
    ex, ey, ez = closure_error(sequence)
    print(f"[LAP] closure error after repair: dx={ex:.3f} dy={ey:.3f} dz={ez:.3f}")
    if max(abs(ex), abs(ey), abs(ez)) > 0.5:
        print("[LAP] ERROR: loop failed to close — validator bug, aborting")
        sys.exit(5)

    try:
        clear_scene()
        from lap_theme import THEMES
        wild = bool(THEMES.get(theme, {}).get("wild", False))
        _, centerline, modes, turn_infos, kerb_strips, bridge_infos, billboard_spots = \
            build_lap_mesh(sequence, surface, wild=wild)
        create_empty("START", (0, 0, 0))
        from lap_props import build_props, build_kerbs, build_obstacles, build_billboards
        build_props(turn_infos, HALF, bridge_infos, wild=wild)
        build_kerbs(kerb_strips)
        build_billboards(billboard_spots, HALF)
        if obstacles > 0:
            build_obstacles(centerline, obstacles, seed, HALF)
        if theme:
            from lap_theme import build_environment, THEMES
            if theme not in THEMES:
                aliases = {
                    "medieval": "highland_castle", "medival": "highland_castle",
                    "castle": "highland_castle", "scotland": "highland_castle",
                    "scottish": "highland_castle", "highland": "highland_castle",
                    "highlands": "highland_castle", "kingdom": "highland_castle",
                    # lava/volcano now resolve to the purpose-built volcano_lava
                    # (black basalt, red sky, glowing fissures). dragon_nest stays
                    # reachable by name — it is a dragon theme that happens to have lava.
                    "volcano": "volcano_lava", "lava": "volcano_lava",
                    "volcanic": "volcano_lava", "magma": "volcano_lava",
                    "basalt": "volcano_lava", "eruption": "volcano_lava",
                    "inferno": "volcano_lava", "dark": "dragon_nest",
                    "dragon": "dragon_nest",
                    "desert": "pirate_shore", "beach": "pirate_shore", "island": "pirate_shore",
                    "ocean": "pirate_shore", "sea": "pirate_shore", "tropical": "pirate_shore",
                    "jungle": "amazon_forest", "forest": "amazon_forest", "woods": "amazon_forest",
                    "rainforest": "amazon_forest",
                    "winter": "snow_mountain", "ice": "snow_mountain", "alpine": "snow_mountain",
                    "mountain": "snow_mountain", "arctic": "snow_mountain",
                }
                key = theme.lower().strip()
                resolved = aliases.get(key)
                if not resolved:
                    resolved = next((v for k, v in aliases.items() if k in key), "snow_mountain")
                print(f"[LAP] WARNING: unknown theme {theme!r} -> using '{resolved}' "
                      f"(available: {', '.join(THEMES)})")
                theme = resolved
            build_environment(centerline, theme, seed, rock_density, peak_scale,
                              flora_density, modes, center_peak)

            # FRAME FURNITURE — the big near-field silhouettes (lap_landmarks). Must run
            # AFTER build_environment: it ray-casts the finished terrain so a trunk sits on
            # the land instead of floating at road height. Cosmetic only, merged into one
            # "Landmarks" mesh the installer imports with no collider.
            try:
                from lap_landmarks import build_landmarks
                from lap_camera import ground_z as _gz
                # default=None, NOT 0.0: a missed ray must report "no ground here" so the
                # placer can skip the piece. Defaulting to 0.0 silently hung every landmark
                # outside the terrain at sea level -- the floating objects Boaz reported.
                build_landmarks(centerline, HALF, world=theme, seed=seed,
                                density=landmark_density,
                                ground_z=(lambda x, y: _gz(x, y, None)))
            except Exception as e:
                # Never let decoration kill a lap build -- the track still has to ship.
                print(f"[LANDMARK] SKIPPED ({type(e).__name__}: {e})")

        # THE RULE: every surface must face up — verified on every build.
        # Flat ribbons are checked PER FACE; only the solid road slab and the terrain get
        # the whole-mesh vote, because a slab is supposed to have a downward side.
        ribbons = ["EdgeLines", "Kerbs", "Runoff", "Obstacles"]
        bad_faces = sum(ensure_ribbon_upfacing(n) for n in ribbons)
        checked = ["Road", "Terrain"]
        flipped = [n for n in checked if not ensure_upfacing(n)]
        status = "PASS" if not flipped and not bad_faces else \
            f"FIXED {bad_faces} inside-out ribbon faces" + \
            (f" + flipped {','.join(flipped)}" if flipped else "")
        print(f"[LAP] normals check: {status}")

        if preview_path:
            render_preview(preview_path)
            beauty = preview_path.rsplit(".", 1)[0] + "_beauty.png"
            render_beauty(beauty, centerline)
            # THE LOOK SHEET (TERRAIN_AND_TRACK_GENERATION.md §3.8): deterministic
            # composed frames at reveal points, with the theme's real atmosphere.
            # These are the instrument — look work without a stable A/B is guessing.
            if theme:
                try:
                    from lap_camera import render_look_sheet
                    from lap_theme import THEMES as _TH
                    cx_ = sum(c[0] for c in centerline) / len(centerline)
                    cy_ = sum(c[1] for c in centerline) / len(centerline)
                    render_look_sheet(os.path.dirname(preview_path), centerline,
                                      _TH[theme], (cx_, cy_))
                except Exception as e:      # noqa: BLE001 — never block the export
                    print(f"[LOOK] WARNING: look sheet failed ({e})")
                    traceback.print_exc()
        # PER-TRACK OUTPUT NAME. The pipeline used to write every generated world to the
        # single slot GEO_Track_Custom_Lap.*, so each new track SILENTLY OVERWROTE the last
        # one — and any scene already referencing that FBX by GUID kept the reference but
        # started rendering the new geometry. That is how the lava world turned into a
        # pirate island without anyone touching its scene (Boaz, 2026-08-05).
        # A spec may now carry "name"; without one the old slot is used, so existing
        # callers keep working.
        track_name = str(params.get("name") or "Custom_Lap").strip()
        track_name = re.sub(r"[^A-Za-z0-9_]+", "_", track_name)
        base = "GEO_Track_" + track_name
        # ── BUDGET CENSUS (2026-08-06) ────────────────────────────────────────────
        # §2 governs this pipeline with a 300 k on-screen triangle budget, and until now
        # nothing ever printed what the world actually costs — so "can we afford more
        # terrain resolution?" was unanswerable without guessing. Now every build says.
        census = []
        # scene.objects, NOT data.objects: `wild` builds the walls and aprons and then
        # declines to link them, so the datablocks still exist and the first census
        # counted 10.8 k tris that are neither rendered nor exported.
        for o in bpy.context.scene.objects:
            if o.type != "MESH":
                continue
            census.append((sum(len(p.vertices) - 2 for p in o.data.polygons), o.name,
                           max(1, len(o.data.materials))))
        census.sort(reverse=True)
        tri_total = sum(c[0] for c in census)
        # Material slots, not objects, are what become DRAW CALLS: one submesh per slot.
        # TEST_LAB SS6 budgets <=150 draw calls in race, and that ceiling has to cover the
        # car, twelve bots, VFX and UI as well as the world — so this number matters more
        # than the triangle count on a mobile tile GPU.
        mat_total = sum(c[2] for c in census)
        print(f"[BUDGET] {tri_total:,} tris = {100 * tri_total / 300000:.0f}% of the 300k "
              f"budget · {mat_total} material slots = ~{mat_total} draw calls of the 150 "
              f"budget, before car/bots/VFX")
        for tris, name, nmat in census:
            print(f"[BUDGET]   {name:20s} {tris:8,d} tris  {nmat:3d} mats  "
                  f"{100 * tris / max(1, tri_total):5.1f}%")

        export_fbx(base)
        # waypoints sidecar (Blender coords; Unity installer converts) — powers
        # "resume from where you lost it" resets, minimap and future bots
        wp_path = os.path.join(EXPORT_DIR, base + "_waypoints.txt")
        with open(wp_path, "w") as f:
            for i in range(0, len(centerline), 3):
                cx_, cy_, cz_ = centerline[i]
                f.write(f"{cx_:.2f} {cy_:.2f} {cz_:.2f}\n")
        print(f"[LAP] waypoints sidecar: {(len(centerline) + 2) // 3} samples -> {wp_path}")

        # theme sidecar — the FBX carries geometry but not which world it is, and
        # the Unity installer needs the RESOLVED name (post-alias) to pick the
        # right ambient atmosphere. Without this it cannot tell lava from snow.
        th_path = os.path.join(EXPORT_DIR, base + "_theme.txt")
        with open(th_path, "w") as f:
            f.write((theme or "") + "\n")
            # ATMOSPHERE LINES (2026-08-10). The game had NO distance fog: the Blender
            # look-sheets render with per-theme fog, the installer never set any, and that
            # single omission is most of why the phone build reads flatter than the renders
            # — far hills arrive fully saturated instead of dissolving into the sky.
            # The generator is the single source of truth for atmosphere, so it hands the
            # resolved values to Unity here. Colours are LINEAR floats; Unity converts.
            try:
                from lap_theme import THEMES as _T
                _atmos = (_T.get(theme) or {}).get("atmos") or {}
                _hz = _atmos.get("horizon")
                if isinstance(_hz, str):
                    from lap_theme import hex_to_linear as _h2l
                    _hz = _h2l(_hz)
                if _hz:
                    f.write(f"fog_color_linear={_hz[0]:.4f} {_hz[1]:.4f} {_hz[2]:.4f}\n")
                f.write(f"fog_density={float(_atmos.get('fog_density', 0.0016)):.5f}\n")
            except Exception as e:
                print(f"[LAP] WARN: no atmosphere in sidecar ({e})")
        print(f"[LAP] theme sidecar: '{theme}' + atmosphere -> {th_path}")
    except Exception:
        print("[LAP] ERROR during build/export:")
        traceback.print_exc()
        sys.exit(4)

    total = sum(p.get("length", 0.0) for p in sequence) + \
        sum(math.radians(p["angle"]) * p["radius"] for p in sequence if p["trackType"] == "turn")
    themed = f", theme '{theme}'" if theme else ""
    print(f"[LAP] SUCCESS: closed lap, ~{total:.0f}m long{themed}, exported {base}.fbx")


if __name__ == "__main__":
    main()
