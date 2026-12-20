"""Makes the protagonist Adrian (the Owner's rigged model, D-163) ready for the game without changing the source file:
real height 1.80 m, three detail levels made by collapsing triangles (the source has about 2 million), its own skin
weights and 41 bone skeleton kept, the 4K colour texture saved as a PNG.

Run: Blender -b --factory-startup -P tools/art/blender_adrian.py -- <main charecter.glb> <out folder>
Writes <out>/Models/CHR_Adrian.fbx and <out>/Textures/CHR_Adrian_D.png.
"""
import os
import sys

import bpy
from mathutils import Matrix

src, out = sys.argv[sys.argv.index("--") + 1:][:2]
NAME, HEIGHT = "CHR_Adrian", 1.80
LODS = (60000, 20000, 6000)  # triangles per level
for d in ("Models", "Textures"):
    os.makedirs(f"{out}/{d}", exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.type == "MESH" and not o.vertex_groups:  # a stray icosphere in the source
        bpy.data.objects.remove(o)
rig = next(o for o in sc.objects if o.type == "ARMATURE")
body = next(o for o in sc.objects if o.type == "MESH")

image = next(i for i in bpy.data.images if i.size[0] > 0)
image.filepath_raw = f"{out}/Textures/{NAME}_D.png"
image.file_format = "PNG"
image.save()
print("TEXTURE", image.size[:])

# Real height: the source stands 1.0 m tall.
tall = max((body.matrix_world @ v.co).z for v in body.data.vertices)
scale = HEIGHT / tall
bpy.ops.object.select_all(action="DESELECT")
for o in (rig, body):
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
rig.scale = [s * scale for s in rig.scale]
body.parent = rig
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

# The source is a triangle soup (three corners of its own for every triangle): weld matching corners first, or the
# reduction cannot join neighbours. Texture coordinates live on the corners, so the texture layout is kept.
import bmesh
b = bmesh.new()
b.from_mesh(body.data)
before = len(b.verts)
bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-5)
b.to_mesh(body.data)
b.free()
print("WELD", before, "->", len(body.data.vertices))
tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
body.name = "Adrian_LOD0"
levels = []
for lod, target in enumerate(LODS):
    o = body if lod == 0 else body.copy()
    if lod:
        o.data = body.data.copy()
        o.name = f"Adrian_LOD{lod}"
        sc.collection.objects.link(o)
    levels.append((o, target))
for o, target in levels:
    d = o.modifiers.new("d", "DECIMATE")
    d.ratio = min(1.0, target / tris)
    d.use_collapse_triangulate = True
    o.modifiers.move(len(o.modifiers) - 1, 0)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier="d")
    for a in list(o.data.color_attributes):
        o.data.color_attributes.remove(a)
    print("LOD", o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), "vertices", len(o.data.vertices))

zs = [v.co.z for v in body.data.vertices]
print("HEIGHT", round(min(zs), 3), round(max(zs), 3))
bpy.ops.object.select_all(action="DESELECT")
for o in [rig] + [o for o, _ in levels]:
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=f"{out}/Models/{NAME}.fbx", use_selection=True, object_types={"ARMATURE", "MESH"},
                         use_mesh_modifiers=False, add_leaf_bones=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                         axis_forward="-Z", axis_up="Y", primary_bone_axis="Y", secondary_bone_axis="X", bake_space_transform=False,
                         armature_nodetype="NULL", bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
print("exported", out)
