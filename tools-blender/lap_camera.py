"""lap_camera.py — atmosphere + composed look shots.

Two jobs, both from TERRAIN_AND_TRACK_GENERATION.md §3:

1. ATMOSPHERE (§3.1, §3.5) — a gradient sky and distance fog that share one
   colour, plus one committed low sun. This is what turns a flat single-value
   frame into layered depth. It costs almost nothing and it is the single
   biggest visual lever in the pipeline.

2. LOOK SHOTS (§3.8) — deterministic, composed frames rendered at REVEAL POINTS
   (corner exits and crests), at fixed fractions of the lap, in fixed aspect
   ratios. Same lap + same seed = same cameras, so every change to terrain, fog,
   materials or scatter is an honest before/after instead of a guess.

   `drive` shots answer "what does the player see?"
   `hero`  shots are the marketing / menu frames.

Blender-side only. The atmosphere values live in the theme and are also written
to the manifest so Unity can reproduce the same look in-engine.
"""

import math
import os

import bpy
from mathutils import Vector

from lap_scatter import reveal_points

# ------------------------------------------------------------------ atmosphere

ATMOS_DEFAULTS = {
    # The sky must be the LIGHTEST value in frame (§3.1) — everything else reads
    # its depth against it. A sky darker than the terrain is why a world looks
    # like a cave.
    "zenith": (0.05, 0.04, 0.09),     # top of the dome — deepest
    "horizon": (0.42, 0.30, 0.34),    # the bright band; also the fog colour
    "fog_density": 0.0016,            # 1/m — visible falloff over ~600 m
    "sun_elev_deg": 28.0,             # LOW (§3.5): long shadows, rim on every edge
    "sun_azim_deg": 215.0,
    "sun_energy": 4.0,
    "sun_color": (1.0, 0.96, 0.92),
    "exposure": 0.0,
}


def _hex(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def _srgb_to_linear(c):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


def resolve_atmos(theme_dict):
    """Theme `atmos` block over the defaults, accepting hex strings or tuples."""
    a = dict(ATMOS_DEFAULTS)
    a.update(theme_dict.get("atmos") or {})
    for k in ("zenith", "horizon", "sun_color"):
        if isinstance(a[k], str):
            a[k] = _srgb_to_linear(_hex(a[k]))

    # ── SHOWCASE MODE: RQ_CINEMATIC=1 ────────────────────────────────────────────────
    # Boaz asked whether we can reach the quality of a AAA racing screenshot, and the honest
    # answer needed a demonstration rather than a paragraph. This mode changes NOTHING about
    # the assets -- same meshes, same palette, same tri budget -- and only moves the four
    # values that decide whether a landscape looks cheap or expensive:
    #
    #   · SUN ELEVATION. The single biggest one. A sun at 28 deg lights everything from
    #     nearly head-on, so every surface returns roughly the same value and the frame goes
    #     flat. Dropping to 11 deg makes shadows long, puts a rim on every silhouette, and
    #     separates the planes -- this is what "golden hour" actually buys you.
    #   · FOG DENSITY (aerial perspective). Distant geometry must lose contrast AND saturation
    #     or the eye reads no depth. Tripling the density is what turns far ridges into pale
    #     silhouettes instead of fully-saturated cardboard.
    #   · SUN COLOUR + EXPOSURE. Warm light against the cool sky fill is the oldest depth cue
    #     there is, and a touch more exposure keeps the shadows from crushing.
    #
    # Production keeps the neutral values, because gameplay needs an even, readable frame at
    # any hour -- this is for store shots and for answering "how good can it look".
    if os.environ.get("RQ_CINEMATIC") == "1":
        a["sun_elev_deg"] = 11.0
        a["sun_energy"] = float(a["sun_energy"]) * 1.35
        a["sun_color"] = (1.0, 0.86, 0.66)
        a["fog_density"] = float(a["fog_density"]) * 3.0
        a["exposure"] = float(a["exposure"]) + 0.35
        print(f"[CINEMATIC] sun {a['sun_elev_deg']:.0f}deg warm, fog x3, exposure "
              f"{a['exposure']:+.2f} — assets unchanged")
    return a


def setup_world(atmos):
    """Gradient sky + matching distance fog — the depth stack of §3.1.

    The gradient runs bright at the horizon to dark at the zenith, and the fog
    is the SAME horizon colour. That shared colour is what makes distant ridges
    dissolve into the sky instead of sitting on top of it.
    """
    world = bpy.context.scene.world or bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputWorld")
    out.location = (600, 0)
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.location = (400, 100)

    # vertical gradient driven by the view direction's Z
    coord = nt.nodes.new("ShaderNodeTexCoord")
    coord.location = (-200, 100)
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    sep.location = (0, 100)
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.location = (150, 100)
    # `Normal` on a world shader is the view direction in world space, so its Z is
    # "how far up am I looking" — the gradient stays locked to the horizon no
    # matter where the camera turns. (Window coords would stick it to the screen.)
    nt.links.new(coord.outputs["Normal"], sep.inputs["Vector"])

    # THE SIGN IS THE OTHER WAY ROUND (measured 2026-08-06, Blender 5.1 EEVEE).
    # This code assumed "Z runs -1 (straight down) .. +1 (zenith)". It does not: looking
    # UP yields NEGATIVE Z here, so the ramp clamped at position 0 and every world has
    # rendered a FLAT horizon-coloured wall above the skyline ever since L1a "shipped".
    # A measured A/B of TexCoord>Normal vs Geometry>Incoming, both with and without the
    # negation, is what settled it — the two source nodes agree, the sign was the bug.
    # The sky is the largest area in most frames, so this was the single biggest thing
    # standing between these renders and depth (§3.1).
    flip = nt.nodes.new("ShaderNodeMath")
    flip.operation = "MULTIPLY"
    flip.inputs[1].default_value = -1.0
    flip.location = (75, 100)

    ramp.color_ramp.interpolation = "EASE"
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (*atmos["horizon"], 1.0)
    # 0.22, not 0.55 (2026-08-06). Hero and drive shots aim LEVEL (§4.1 finding 3), so
    # a 16:9 frame only ever shows Z ≈ 0 .. 0.25 of the sky dome. With the zenith stop at
    # 0.55 the entire gradient sat above the frame and every render came back with a flat
    # single-colour sky wall — the largest area in the picture carrying no information.
    # Completing the ramp inside the visible band is what turns the sky back into depth.
    ramp.color_ramp.elements[1].position = 0.22
    ramp.color_ramp.elements[1].color = (*atmos["zenith"], 1.0)
    nt.links.new(sep.outputs["Z"], flip.inputs[0])
    nt.links.new(flip.outputs["Value"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.0
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])

    scene = bpy.context.scene
    _setup_fog(scene, world, atmos)
    try:
        scene.view_settings.exposure = atmos["exposure"]
        scene.view_settings.view_transform = "AgX"
    except Exception:
        pass
    return world


def _setup_fog(scene, world, atmos):
    """Fog is UNITY-SIDE. Off in the Blender preview by default — here is why.

    Investigated 2026-08-05 on Blender 5.1, both paths are dead:
      * World Volume Scatter renders the whole frame pure black, at every density
        from 0.0018 down to 0.0004, with and without `use_volume_custom_range`
        + volumetric_start/end/samples set (scratchpad sky_B/C_fog.png).
      * The classic "mist pass into a mix node" recipe no longer exists: the 5.x
        compositor rewrite removed `scene.node_tree` and the CompositorNodeMixRGB
        / CompositorNodeMix / CompositorNodeComposite node types outright.

    This costs less than it looks. The game renders in Unity, where fog is one
    cheap exponential setting that actually ships on mobile — so `fog_density`
    and `horizon` stay in the theme and travel to the engine via the manifest,
    and the Blender sheet previews composition, silhouette and light instead.
    Set atmos["preview_fog"]=True to re-test if a later Blender fixes volumes.
    """
    if not atmos.get("preview_fog") or atmos["fog_density"] <= 0.0:
        return
    nt = world.node_tree
    out = next(n for n in nt.nodes if n.type == "OUTPUT_WORLD")
    scat = nt.nodes.new("ShaderNodeVolumeScatter")
    scat.location = (400, -200)
    scat.inputs["Color"].default_value = (*atmos["horizon"], 1.0)
    scat.inputs["Density"].default_value = atmos["fog_density"]
    nt.links.new(scat.outputs["Volume"], out.inputs["Volume"])
    for attr, val in (("use_volume_custom_range", True), ("volumetric_start", 0.5),
                      ("volumetric_end", max(1500.0, 2.5 / atmos["fog_density"])),
                      ("volumetric_samples", 96)):
        try:
            setattr(scene.eevee, attr, val)
        except Exception:
            pass


def ground_z(x, y, default=0.0):
    """Terrain height under a point — a camera must never sit inside a mountain.

    Casts against the Terrain object ONLY, never the scene. A scene-level ray_cast
    hits the cloud meshes first (build_clouds puts real geometry at 150-250 m), so
    every camera got "lifted clear of the ground" to cloud altitude and rendered a
    black frame — mean luminance 0.0003 (2026-08-05).
    """
    # ...and against the ROAD too (2026-08-06). Terrain-only was half a fix: the road is a
    # separate SLAB that sits ABOVE the terrain wherever the lap runs on an embankment, so
    # a camera clamped to terrain height ends up INSIDE the tarmac. What you then see is
    # the slab's underside filling the lower frame — one flat surface, facing down, lit by
    # ambient alone, which on this world is a saturated cyan sky dome.
    #
    # That is the "cyan road" (Boaz 2026-08-06). It cost four wrong hypotheses to corner:
    # not the water plane, not a shadow (it survived shadows off), not the 2 855 inside-out
    # ribbon faces (real bug, fixed separately), not z-fighting (the ribbons are 5–7 cm
    # apart). The tell was that the road surface, the kerb and the centre dash all returned
    # a bit-identical pixel — three materials cannot do that, so none of them was being
    # drawn there.
    best = default
    hit_any = False
    for name in ("Terrain", "Road"):
        obj = bpy.data.objects.get(name)
        if obj is None:
            continue
        try:
            inv = obj.matrix_world.inverted()
            o = inv @ Vector((x, y, 3000.0))
            d = (inv.to_3x3() @ Vector((0.0, 0.0, -1.0))).normalized()
            hit, loc = obj.ray_cast(o, d)[:2]
            if hit:
                z = (obj.matrix_world @ loc).z
                best = z if not hit_any else max(best, z)
                hit_any = True
        except Exception:      # noqa: BLE001 — a missing/degenerate mesh must not stop a render
            continue
    return best


def setup_sun(atmos, center):
    """One committed key light, low (§3.5). Never overhead — noon flattens."""
    old = bpy.data.objects.get("LookSun")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    data = bpy.data.lights.new("LookSun", type="SUN")
    data.energy = atmos["sun_energy"]
    data.color = atmos["sun_color"]
    data.angle = math.radians(2.0)          # slightly soft shadow edges
    sun = bpy.data.objects.new("LookSun", data)
    elev = math.radians(atmos["sun_elev_deg"])
    azim = math.radians(atmos["sun_azim_deg"])
    # point the -Z axis along the incoming light direction
    d = Vector((math.cos(elev) * math.cos(azim),
                math.cos(elev) * math.sin(azim),
                -math.sin(elev)))
    sun.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    sun.location = (center[0], center[1], 400.0)
    bpy.context.collection.objects.link(sun)
    return sun


# ------------------------------------------------------------------ shots

SHOTS = {
    # h = eye height, back = metres behind the reveal, lens = mm, ahead = aim
    # distance, pitch = bias in degrees, level = aim at the horizon instead of at
    # the road.
    #
    # `level` matters: aiming a raised camera at the road tips it down until the
    # sky leaves the frame entirely, and a frame with no sky has no lightest value
    # for the rest to read against (§3.1) — the first hero renders were a wall of
    # brown for exactly this reason. Marketing frames aim level and let the road
    # enter from below as a leading line.
    "drive": {"h": 1.6, "back": 14.0, "lens": 24.0, "ahead": 130.0,
              "pitch": 1.5, "level": False},
    "hero": {"h": 40.0, "back": 150.0, "lens": 42.0, "ahead": 420.0,
             "pitch": -4.0, "level": True},
}

ASPECTS = {
    "16x9": (1920, 1080),
    "9x16": (1080, 1920),
    "1x1": (1200, 1200),
}


def _camera_for(reveal, kind, centerline):
    s = SHOTS[kind]
    h, back, lens, ahead, pitch = s["h"], s["back"], s["lens"], s["ahead"], s["pitch"]
    f = Vector((reveal["fx"], reveal["fy"], 0.0))
    pos = Vector((reveal["x"], reveal["y"], reveal["z"])) - f * back + Vector((0, 0, h))
    # A hero camera set 105 m back sits well outside the flattened road corridor
    # (CORRIDOR_FLAT is 40 m), so on a mountain world it lands INSIDE the terrain
    # and renders black. Lift it clear of whatever is actually under it.
    clearance = max(2.0, h * 0.35)
    pos.z = max(pos.z, ground_z(pos.x, pos.y, reveal["z"]) + clearance)

    # aim at the road some way ahead, so it leads the eye into the frame
    best, best_d = None, 1e18
    for c in centerline:
        d = abs(math.hypot(c[0] - reveal["x"], c[1] - reveal["y"]) - ahead)
        fwd = (c[0] - reveal["x"]) * f.x + (c[1] - reveal["y"]) * f.y
        if fwd > 0 and d < best_d:
            best, best_d = c, d
    if best is None:
        best = (reveal["x"] + f.x * ahead, reveal["y"] + f.y * ahead, reveal["z"])
    look = Vector((best[0], best[1], pos.z if s["level"] else best[2] + h * 0.6))

    data = bpy.data.cameras.new(f"LookCam_{kind}")
    data.lens = lens
    data.clip_start = 0.3
    data.clip_end = 8000.0
    cam = bpy.data.objects.new(f"LookCam_{kind}", data)
    cam.location = pos
    direction = look - pos
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    cam.rotation_euler.rotate_axis("X", math.radians(pitch))
    return cam


def _pick_reveals(centerline, n):
    """Evenly spaced by arc length so the shots sample the whole lap."""
    rv = reveal_points(centerline)
    if not rv:
        # no corner exits or crests — fall back to even fractions of the loop
        step = max(1, len(centerline) // max(1, n))
        rv = []
        for k in range(n):
            i = (k * step + 2) % len(centerline)
            j = (i + 4) % len(centerline)
            dx = centerline[j][0] - centerline[i][0]
            dy = centerline[j][1] - centerline[i][1]
            m = math.hypot(dx, dy) or 1.0
            rv.append({"x": centerline[i][0], "y": centerline[i][1], "z": centerline[i][2],
                       "fx": dx / m, "fy": dy / m, "s": 0.0, "kind": "even"})
        return rv
    if len(rv) <= n:
        return rv
    total = rv[-1]["s"] or 1.0
    picked, used = [], set()
    for k in range(n):
        want = total * (k + 0.5) / n
        best = min((i for i in range(len(rv)) if i not in used),
                   key=lambda i: abs(rv[i]["s"] - want))
        used.add(best)
        picked.append(rv[best])
    picked.sort(key=lambda r: r["s"])
    return picked


def render_look_sheet(out_dir, centerline, theme_dict, center,
                      count=4, kinds=("drive", "hero"), aspects=("16x9",),
                      hero_portrait=True, samples=32):
    """The instrument (§3.8).

    Renders `count` reveal points × `kinds` × `aspects` into out_dir as
    look_<idx>_<kind>_<aspect>.png — always the same cameras for the same lap,
    so look changes can be judged side by side instead of remembered.

    Returns the list of written paths.
    """
    import os

    # Blender resolves a relative render path against its own notion of "current",
    # not the shell's — a relative out_dir silently writes the sheet somewhere else.
    out_dir = os.path.abspath(out_dir)
    atmos = resolve_atmos(theme_dict)
    setup_world(atmos)
    setup_sun(atmos, center)

    scene = bpy.context.scene
    try:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        scene.render.engine = "BLENDER_EEVEE"
    for attr, val in (("taa_render_samples", samples), ("use_gtao", True),
                      ("use_bloom", True)):
        try:
            setattr(scene.eevee, attr, val)
        except Exception:
            pass
    scene.render.image_settings.file_format = "PNG"

    reveals = _pick_reveals(centerline, count)
    written = []
    for idx, rv in enumerate(reveals):
        for kind in kinds:
            cam = _camera_for(rv, kind, centerline)
            bpy.context.collection.objects.link(cam)
            scene.camera = cam
            shot_aspects = list(aspects)
            if hero_portrait and kind == "hero" and idx == 0 and "9x16" not in shot_aspects:
                shot_aspects.append("9x16")
            for asp in shot_aspects:
                w, h = ASPECTS[asp]
                scene.render.resolution_x, scene.render.resolution_y = w, h
                path = os.path.join(out_dir, f"look_{idx}_{kind}_{asp}.png")
                scene.render.filepath = path
                bpy.ops.render.render(write_still=True)
                written.append(path)
            bpy.data.objects.remove(cam, do_unlink=True)

    print(f"[LOOK] {len(written)} frames at {len(reveals)} reveal points "
          f"({', '.join(r['kind'] for r in reveals)}) -> {out_dir}")
    for p in written:
        st = analyze_frame(p)
        if st:
            print(f"[LOOK] {os.path.basename(p)}: {st['verdict']}  "
                  f"mean={st['mean']:.3f} range={st['range']:.3f} "
                  f"sky={st['sky']:.3f} ground={st['ground']:.3f} "
                  f"bright={st['bright']:.3f}")
    return written


def analyze_frame(path, step=53):
    """The squint and grayscale tests (ART_DIRECTION §8.1-8.2), as numbers.

    A frame needs a VALUE RANGE to read as depth. `range` (p90 - p10) is the whole
    story: a frame where light and dark pixels sit on top of each other is flat, no
    matter how good the geometry is. `bright` is the share of pixels above 0.15 —
    roughly the accent+sky budget, which §1.1 caps near 10% for accents.

    Judging renders by eye missed a fully black look sheet twice; this catches it
    in one line, so it runs on every frame the pipeline writes.
    """
    try:
        img = bpy.data.images.load(path)
    except Exception:
        return None
    px = img.pixels[:]
    w, h = img.size
    n = w * h
    lum, top, bottom = [], [], []
    for i in range(0, n, step):
        b = i * 4
        v = 0.2126 * px[b] + 0.7152 * px[b + 1] + 0.0722 * px[b + 2]
        lum.append(v)
        # Blender pixel rows run bottom-to-top
        row = (i // w) / max(1, h)
        if row > 0.75:
            top.append(v)
        elif row < 0.5:
            bottom.append(v)
    bpy.data.images.remove(img)
    if not lum:
        return None
    sky = (sum(top) / len(top)) if top else 0.0
    grd = (sum(bottom) / len(bottom)) if bottom else 0.0
    lum.sort()
    q = lambda f: lum[int(f * (len(lum) - 1))]      # noqa: E731
    mean = sum(lum) / len(lum)
    p10, p90 = q(0.10), q(0.90)
    rng = p90 - p10
    bright = sum(1 for v in lum if v > 0.15) / len(lum)
    if mean < 0.01:
        verdict = "BLACK — camera occluded or world unlit"
    elif rng < 0.06:
        verdict = "FLAT — no value separation (§3.1)"
    elif sky < grd * 1.15:
        verdict = "NO SKY — top of frame is not the lightest band (§3.1)"
    elif bright < 0.02:
        verdict = "MURKY — nothing carries the light"
    else:
        verdict = "OK"
    return {"mean": mean, "p10": p10, "p90": p90, "range": rng, "bright": bright,
            "sky": sky, "ground": grd, "verdict": verdict}
