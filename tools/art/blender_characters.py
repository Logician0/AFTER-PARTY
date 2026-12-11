"""Builds the zombie body models from Quaternius' Universal Base Characters (CC0) for Unity (D-130).

For each body + hairstyle combination it writes an FBX (body, eyes, eyebrows and hair all skinned to the one
UE-style skeleton the Universal Animation Library uses) and, per body, a UV map JSON (every UV triangle with its
rest-pose corner positions and the dominant bone per corner) that paint_characters.py turns into outfits.

Run: Blender -b --factory-startup -P tools/art/blender_characters.py -- <ubc folder> <out folder>
"""
import json
import os
import sys

import bpy

SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
BODIES = os.path.join(SRC, "Base Characters", "Godot - UE")
HAIR = os.path.join(SRC, "Hairstyles", "Rigged to Head Bone", "glTF (Godot -Unreal)")
# model id: (body, hair pieces)
MODELS = {
    "ZMB_Male_A": ("Superhero_Male_FullBody", ["Hair_SimpleParted"]),
    "ZMB_Male_B": ("Superhero_Male_FullBody", ["Hair_Buzzed", "Hair_Beard"]),
    "ZMB_Female_A": ("Superhero_Female_FullBody", ["Hair_Long"]),
    "ZMB_Female_B": ("Superhero_Female_FullBody", ["Hair_Buns"]),
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_gltf(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def body_mesh(objects):
    return max((o for o in objects if o.type == "MESH"), key=lambda o: len(o.data.polygons))


def write_uv_map(mesh_obj, path):
    """Every UV triangle: uv (3x2), rest position (3x3, metres, z up) and dominant bone name per corner."""
    me = mesh_obj.data
    me.calc_loop_triangles()
    uv = me.uv_layers.active.data
    groups = {g.index: g.name for g in mesh_obj.vertex_groups}
    dominant = []
    for v in me.vertices:
        best = max(v.groups, key=lambda g: g.weight, default=None)
        dominant.append(groups.get(best.group, "root") if best else "root")
    m = mesh_obj.matrix_world
    tris = []
    for t in me.loop_triangles:
        tris.append({
            "uv": [list(uv[l].uv) for l in t.loops],
            "p": [list(m @ me.vertices[v].co) for v in t.vertices],
            "b": [dominant[v] for v in t.vertices],
        })
    with open(path, "w") as f:
        json.dump(tris, f)
    print("uv map", path, len(tris))


os.makedirs(OUT, exist_ok=True)
done_maps = set()
for model, (body, hair) in MODELS.items():
    reset()
    objects = import_gltf(os.path.join(BODIES, body + ".gltf"))
    arm = next(o for o in objects if o.type == "ARMATURE")
    for o in objects:
        if o.type == "MESH" and not o.data.polygons or (o.type == "MESH" and o.name.startswith("Icosphere")):
            bpy.data.objects.remove(o)
    if body not in done_maps:
        write_uv_map(body_mesh([o for o in bpy.data.objects if o.type == "MESH"]), os.path.join(OUT, body + "_uv.json"))
        done_maps.add(body)
    for piece in hair:
        new = import_gltf(os.path.join(HAIR, piece + ".gltf"))
        for o in new:
            if o.type == "MESH" and not o.name.startswith("Icosphere"):
                mods = [md for md in o.modifiers if md.type == "ARMATURE"]
                mw = o.matrix_world.copy()
                o.parent = arm
                o.matrix_world = mw
                if mods:
                    mods[0].object = arm
                else:
                    md = o.modifiers.new("Armature", "ARMATURE")
                    md.object = arm
                    vg = o.vertex_groups.new(name="Head")
                    vg.add(range(len(o.data.vertices)), 1.0, "REPLACE")
                o.name = piece
        for o in new:
            if o.name in bpy.data.objects and (o.type == "ARMATURE" or o.type == "EMPTY" or o.name.startswith("Icosphere")):
                bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, model + ".fbx"), use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP", object_types={"ARMATURE", "MESH"},
                             axis_forward="-Z", axis_up="Y", armature_nodetype="NULL", primary_bone_axis="Y", secondary_bone_axis="X")
    print("model", model, [o.name for o in bpy.data.objects])
