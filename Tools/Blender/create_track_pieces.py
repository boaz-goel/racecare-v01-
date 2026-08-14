"""
Generate modular track piece meshes + ENTRY/EXIT empties for Unity import.
Run: blender --background --python create_track_pieces.py
Or paste into Blender MCP execute_python.

Blender Z-up → export FBX with Y-up for Unity.
Scale: 1 Blender unit = 1 Unity meter.
Road width default: 40 m (±20 m from centerline on X).
"""

import bpy
import math
import os

ROAD_HALF = 20.0
SHOULDER = 2.5
PIECE_LENGTH = 40.0
EXPORT_DIR = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Art", "TrackPieces")


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)


def make_material(name, color):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    return mat


def create_road_strip(name, length, y0=0.0, y1=0.0, segments=8):
    """Centerline along +Y (Blender forward); width on X."""
    verts = []
    faces = []
    half = ROAD_HALF + SHOULDER
    for i in range(segments + 1):
        t = i / segments
        y = length * t
        z = y0 + (y1 - y0) * t
        verts.append((-half, y, z))
        verts.append((half, y, z))
    for i in range(segments):
        a = i * 2
        b = a + 1
        c = a + 2
        d = a + 3
        faces.append((a, c, b))
        faces.append((b, c, d))

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)

    asp = make_material("MAT_Asphalt", (0.28, 0.3, 0.34))
    obj.data.materials.append(asp)
    return obj


def create_empty(name, location, rotation_euler=(0, 0, 0)):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "ARROWS"
    empty.location = location
    empty.rotation_euler = rotation_euler
    bpy.context.collection.objects.link(empty)
    return empty


def build_straight_s40():
    clear_scene()
    create_road_strip("GEO_Track_S40", PIECE_LENGTH, 0, 0)
    create_empty("ENTRY", (0, 0, 0))
    create_empty("EXIT", (0, PIECE_LENGTH, 0))
    export_fbx("GEO_Track_S40")


def build_hill_up():
    clear_scene()
    create_road_strip("GEO_Track_H40_Up8", PIECE_LENGTH, 0, 8)
    create_empty("ENTRY", (0, 0, 0))
    create_empty("EXIT", (0, PIECE_LENGTH, 8))
    export_fbx("GEO_Track_H40_Up8")


def build_turn_90_right():
    """Quarter arc, radius 28 m, center at (+28, 0, 0) in Blender Y-forward layout."""
    clear_scene()
    r = 28.0
    segs = 14
    half = ROAD_HALF + SHOULDER
    verts = []
    faces = []
    for i in range(segs + 1):
        t = i / segs
        ang = math.pi - t * (math.pi / 2)
        cx, cy = r, 0
        px = cx + r * math.cos(ang)
        py = cy + r * math.sin(ang)
        for side in (-1, 1):
            # offset along tangent normal in XZ plane → X in Blender (width)
            verts.append((px + side * half * math.sin(ang), py, 0))
    for i in range(segs):
        a = i * 2
        b = a + 1
        c = a + 2
        d = a + 3
        faces.append((a, c, b))
        faces.append((b, c, d))
    mesh = bpy.data.meshes.new("GEO_Track_T90_R")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("GEO_Track_T90_R", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(make_material("MAT_Asphalt", (0.28, 0.3, 0.34)))
    create_empty("ENTRY", (0, 0, 0))
    create_empty("EXIT", (r, r, 0), (0, 0, -math.pi / 2))
    export_fbx("GEO_Track_T90_R")


def export_fbx(base_name):
    os.makedirs(EXPORT_DIR, exist_ok=True)
    path = os.path.join(EXPORT_DIR, base_name + ".fbx")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
    )
    print(f"Exported {path}")


if __name__ == "__main__":
    build_straight_s40()
    build_hill_up()
    build_turn_90_right()
    print("Done — import FBX from Assets/_Project/Art/TrackPieces")
