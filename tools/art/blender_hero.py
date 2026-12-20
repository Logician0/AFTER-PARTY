"""Makes the Owner's new playable character (Leather Jacket Man, CGTrader item 6099796, Mixamo rig; D-164) ready for
the game without changing the source files: his own Mixamo skeleton (65 bones, fingers) and skin weights kept, his
scaled from 1.98 m to 1.85 m so he fits the 1.8 m player capsule and 2.1 m doors, the full detail mesh kept as the close level plus two lighter levels for distance, his four 2K
textures copied, (previews are rendered in Unity).

Run: Blender -b --factory-startup -P tools/art/blender_hero.py -- <peoplemanIdle.fbx> <textures folder> <out folder>
Writes <out>/Models/CHR_Hero.fbx and <out>/Textures/CHR_Hero_<part>.png.
"""
import os
import shutil
import sys

import bpy

src, tex, out = sys.argv[sys.argv.index("--") + 1:][:3]
NAME, HEIGHT = "CHR_Hero", 1.85
LODS = (None, 60000, 15000)  # triangles per level; None keeps the full mesh close to the camera
PARTS = {"head": "face", "body": "body", "hand": "hand", "boot": "boot"}  # material -> texture file
for d in ("Models", "Textures"):
    os.makedirs(f"{out}/{d}", exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
sc = bpy.context.scene
rig = next(o for o in sc.objects if o.type == "ARMATURE")
body = next(o for o in sc.objects if o.type == "MESH")
for o in (rig, body):
    o.animation_data_clear()  # the rest pose only; his idle is imported from the source file in Unity

# Textures: copy them beside the model and point each material at its own.
for m in body.data.materials:
    part = PARTS[m.name]
    dst = f"{out}/Textures/{NAME}_{part}.png"
    shutil.copyfile(f"{tex}/{part}.png", dst)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.7
    img = nt.nodes.new("ShaderNodeTexImage")
    img.image = bpy.data.images.load(dst)
    o_ = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], o_.inputs["Surface"])

# Metres, upright, scale 1 (the source is in centimetres with a 0.01 scale and a 90 degree turn).
tall = max((body.matrix_world @ v.co).z for v in body.data.vertices) - min((body.matrix_world @ v.co).z for v in body.data.vertices)
rig.scale = [s * HEIGHT / tall for s in rig.scale]
bpy.context.view_layer.update()
bpy.ops.object.select_all(action="DESELECT")
for o in (rig, body):
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
zs = [(body.matrix_world @ v.co).z for v in body.data.vertices]
print("HEIGHT", round(min(zs), 3), round(max(zs), 3))

tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
body.name = "Hero_LOD0"
levels = [body]
for lod, target in enumerate(LODS[1:], 1):
    o = body.copy()
    o.data = body.data.copy()
    o.name = f"Hero_LOD{lod}"
    sc.collection.objects.link(o)
    d = o.modifiers.new("d", "DECIMATE")
    d.ratio = min(1.0, target / tris)
    d.use_collapse_triangulate = True
    o.modifiers.move(len(o.modifiers) - 1, 0)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier="d")
    levels.append(o)
for o in levels:
    for a in list(o.data.color_attributes):
        o.data.color_attributes.remove(a)
    print("LOD", o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), "vertices", len(o.data.vertices))

bpy.ops.object.select_all(action="DESELECT")
for o in [rig] + levels:
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=f"{out}/Models/{NAME}.fbx", use_selection=True, object_types={"ARMATURE", "MESH"},
                         use_mesh_modifiers=False, add_leaf_bones=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                         axis_forward="-Z", axis_up="Y", primary_bone_axis="Y", secondary_bone_axis="X", bake_space_transform=False,
                         armature_nodetype="NULL", bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
print("exported", out)
