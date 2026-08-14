"""Bridge script: Blender --background entry point for AI-generated track params.

Usage (args after "--" are passed through to this script untouched by Blender):
  blender --background --python generate_track_from_prompt.py -- --params_file "C:\\...\\track_params.json"

Reads the JSON with utf-8-sig so a PowerShell-written BOM never breaks parsing.
Exits non-zero on any failure so the calling shell can detect errors.
"""
import sys
import os
import json
import math
import traceback

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from create_track_pieces import (  # noqa: E402
    clear_scene,
    create_road_strip,
    create_empty,
    export_fbx,
    make_material,
    ROAD_HALF,
    SHOULDER,
)


def get_params_path():
    argv = sys.argv
    # Blender passes everything after "--" to the script; fall back to full argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    if "--params_file" in argv:
        i = argv.index("--params_file")
        if i + 1 < len(argv):
            return argv[i + 1]
    return None


def read_params(path):
    # utf-8-sig strips the BOM that PowerShell Set-Content/Out-File may add,
    # and is a no-op for BOM-less files
    with open(path, "r", encoding="utf-8-sig") as f:
        return json.load(f)


def create_turn_strip(name, radius, segments):
    """90-degree right turn: flat arc road centered on entry heading +Y."""
    verts, faces = [], []
    half = ROAD_HALF + SHOULDER
    # Arc center is to the right of the entry point at (radius, 0)
    for i in range(segments + 1):
        t = i / segments
        ang = math.pi / 2 * t  # 0..90 degrees
        cx, cy = radius, 0.0
        # inner and outer edge of the road along the arc
        for r in (radius + half, radius - half):
            x = cx - r * math.cos(ang)
            y = cy + r * math.sin(ang)
            verts.append((x, y, 0.0))
    for i in range(segments):
        a, b, c, d = i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3
        faces.append((a, c, b))
        faces.append((b, c, d))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_material("MAT_Asphalt", (0.28, 0.3, 0.34)))
    return obj


def build_from_params(params):
    track_type = params.get("trackType", "hill_up")
    length = float(params.get("length", 40.0))
    elevation = float(params.get("elevation_change", 0.0))
    radius = float(params.get("radius", 28.0))
    segments = int(params.get("segments", 8))

    clear_scene()

    if track_type == "hill_up":
        name = "GEO_Track_Custom_Hill"
        create_road_strip(name, length, 0.0, elevation, segments)
        create_empty("ENTRY", (0, 0, 0))
        create_empty("EXIT", (0, length, elevation))
    elif track_type == "straight":
        name = "GEO_Track_Custom_Straight"
        create_road_strip(name, length, 0.0, 0.0, segments)
        create_empty("ENTRY", (0, 0, 0))
        create_empty("EXIT", (0, length, 0))
    elif track_type == "turn_90_right":
        name = "GEO_Track_Custom_Turn90R"
        create_turn_strip(name, radius, segments)
        create_empty("ENTRY", (0, 0, 0))
        create_empty("EXIT", (radius, radius, 0), (0, 0, -math.pi / 2))
    else:
        raise ValueError(f"Unknown trackType: {track_type!r} "
                         "(expected straight | hill_up | turn_90_right)")

    export_fbx(name)
    return name


def main():
    path = get_params_path()
    if not path:
        print("[BRIDGE] ERROR: no --params_file argument found in sys.argv")
        sys.exit(2)
    if not os.path.isfile(path):
        print(f"[BRIDGE] ERROR: params file not found: {path}")
        sys.exit(2)
    print(f"[BRIDGE] Reading params: {path}")
    try:
        params = read_params(path)
    except Exception as e:
        print(f"[BRIDGE] ERROR reading params file: {e}")
        sys.exit(3)
    print(f"[BRIDGE] Params: {params}")
    try:
        name = build_from_params(params)
    except Exception:
        print("[BRIDGE] ERROR during build/export:")
        traceback.print_exc()
        sys.exit(4)
    print(f"[BRIDGE] SUCCESS: built and exported {name}")


if __name__ == "__main__":
    main()
