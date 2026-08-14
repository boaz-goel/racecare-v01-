import bpy
import json
import sys
import os
import math

script_dir = os.path.dirname(os.path.abspath(__file__))
sys.path.append(script_dir)
sys.path.append(os.path.join(script_dir, "..", "..", "tools-blender"))

try:
    from create_track_pieces import (
        clear_scene, create_road_strip, create_empty, export_fbx,
        ROAD_HALF, SHOULDER, make_material
    )
except ImportError as e:
    print(f"ERROR: Could not import create_track_pieces.py. {e}")
    sys.exit(1)

def generate_track(params):
    track_type = params.get("trackType", "straight")
    length = params.get("length", 40.0)
    elevation_change = params.get("elevation_change", 0.0)
    radius = params.get("radius", 28.0)
    segments = params.get("segments", 8)
    
    print(f"[RaceQuest] Generating track: {track_type}, Length: {length}m, Elevation: {elevation_change}m")
    clear_scene()
    
    if track_type == "straight":
        create_road_strip("GEO_Track_Custom", length, 0, 0, segments)
        create_empty("ENTRY", (0, 0, 0))
        create_empty("EXIT", (0, length, 0))
        export_fbx("GEO_Track_Custom")
    elif track_type == "hill_up":
        create_road_strip("GEO_Track_Custom_Hill", length, 0, elevation_change, segments)
        create_empty("ENTRY", (0, 0, 0))
        create_empty("EXIT", (0, length, elevation_change))
        export_fbx("GEO_Track_Custom_Hill")
    elif track_type == "turn_90_right":
        r, segs, half = radius, segments, ROAD_HALF + SHOULDER
        verts, faces = [], []
        for i in range(segs + 1):
            t = i / segs
            ang = math.pi - t * (math.pi / 2)
            px = r + r * math.cos(ang)
            py = r * math.sin(ang)
            for side in (-1, 1):
                verts.append((px + side * half * math.sin(ang), py, 0))
        for i in range(segs):
            a, b, c, d = i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3
            faces.append((a, c, b))
            faces.append((b, c, d))
        mesh = bpy.data.meshes.new("GEO_Track_Custom_Turn")
        mesh.from_pydata(verts, [], faces)
        mesh.update()
        obj = bpy.data.objects.new("GEO_Track_Custom_Turn", mesh)
        bpy.context.collection.objects.link(obj)
        obj.data.materials.append(make_material("MAT_Asphalt", (0.28, 0.3, 0.34)))
        create_empty("ENTRY", (0, 0, 0))
        create_empty("EXIT", (r, r, 0), (0, 0, -math.pi / 2))
        export_fbx("GEO_Track_Custom_Turn")
    else:
        print(f"ERROR: Unknown track type '{track_type}'")
        sys.exit(1)
    print("[RaceQuest] SUCCESS: Track generated and exported.")

def main():
    if "--" in sys.argv:
        argv = sys.argv[sys.argv.index("--") + 1:]
        for i in range(len(argv)):
            if argv[i] == "--params_file" and i + 1 < len(argv):
                try:
                    with open(argv[i+1], 'r', encoding='utf-8') as f:
                        params = json.load(f)
                    generate_track(params)
                    return
                except Exception as e:
                    print(f"ERROR reading file: {e}")
                    sys.exit(1)
            if argv[i] == "--params" and i + 1 < len(argv):
                try:
                    generate_track(json.loads(argv[i+1]))
                    return
                except Exception as e:
                    print(f"ERROR parsing inline JSON: {e}")
                    sys.exit(1)
    print("ERROR: No arguments found.")
    sys.exit(1)

if __name__ == "__main__":
    main()
