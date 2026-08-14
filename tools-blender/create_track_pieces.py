import bpy
import math
import os

# 13.0, was 20.0 (Boaz 2026-08-09: "maybe the car is too small on the road"). He read it as
# a proportion problem and he was right, but it is worse than that -- it was geometrically
# broken. At 20.0 the road is 45 m wide while the generator is allowed to request 18 m turn
# radii, so the inner edge of a hairpin came out at 18 - 22.5 = -4.5 m: the ribbon folds
# through itself. Narrowing fixes three things at once:
#   · PROPORTION -- a ~2 m car in a 45 m road reads as a toy on an airfield.
#   · GEOMETRY   -- 13 + 2.5 = 15.5 m half-width now clears the tightest legal radius.
#   · SPEED      -- the kerbs and walls come 7 m closer to the camera on both sides, and
#                   near-field is exactly what the sense of speed is made of.
# Everything downstream derives from this: kerbs, walls, runoff, gate spans and landmark
# offsets all read road_half, so this single constant retunes the whole lap.
ROAD_HALF = 13.0
SHOULDER = 2.5
PIECE_LENGTH = 40.0

# FIXED: __file__ instead of file
EXPORT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "Assets", "_Project", "Art", "TrackPieces"))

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
    verts, faces = [], []
    half = ROAD_HALF + SHOULDER
    for i in range(segments + 1):
        t = i / segments
        y = length * t
        z = y0 + (y1 - y0) * t
        verts.append((-half, y, z))
        verts.append((half, y, z))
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

def create_empty(name, location, rotation_euler=(0, 0, 0)):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "ARROWS"
    empty.location = location
    empty.rotation_euler = rotation_euler
    bpy.context.collection.objects.link(empty)
    return empty

def build_hill_up():
    clear_scene()
    create_road_strip("GEO_Track_Custom_Hill", PIECE_LENGTH, 0, 8)
    create_empty("ENTRY", (0, 0, 0))
    create_empty("EXIT", (0, PIECE_LENGTH, 8))
    export_fbx("GEO_Track_Custom_Hill")

def export_fbx(base_name):
    os.makedirs(EXPORT_DIR, exist_ok=True)
    path = os.path.join(EXPORT_DIR, base_name + ".fbx")
    bpy.ops.object.select_all(action="SELECT")
    # colors_type='LINEAR' (2026-08-08): the terrain carries a baked "Col" vertex-colour
    # attribute (lap_theme._bake_terrain_vertex_colors), and without this flag the FBX
    # exporter DROPS it silently -- which is the first broken link in the vertex-colour
    # chain that kept the smooth shoreline from ever reaching the game. The baked values
    # are already linear (hex_to_linear), so LINEAR preserves them without a gamma munge.
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", colors_type="LINEAR")
    print(f"Exported {path}")

# FIXED: __name__ and __main__
if __name__ == "__main__":
    build_hill_up()
    print("Done — import FBX from Assets/_Project/Art/TrackPieces")
