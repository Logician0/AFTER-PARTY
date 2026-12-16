"""Headless Blender: a double bed for homes (D-161), cut down from our own king size hotel bed (blender_bed.py): the headboard
ends at the mattress, the whole is narrower and it has few enough triangles to stand in every house.
Run: blender -b --factory-startup --python tools/art/blender_home_bed.py"""
import json
import os

import bmesh
import bpy

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "World", "Interior")
SRC, OUT, ID = os.path.join(ROOT, "hotel_bed"), os.path.join(ROOT, "home_bed"), "home_bed"
EDGE, NARROW, SHORT, BUDGET = 0.98, 0.78, 0.9, 9000

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "hotel_bed.fbx"))
bed = next(o for o in bpy.context.scene.objects if o.type == "MESH")
bpy.context.view_layer.objects.active = bed
bed.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

mesh = bmesh.new()
mesh.from_mesh(bed.data)
seen = set()
for start in list(mesh.verts):  # each loose part: tufts beyond the mattress go, boards longer than it end there
    if start in seen:
        continue
    part, queue = [], [start]
    seen.add(start)
    while queue:
        v = queue.pop()
        part.append(v)
        for e in v.link_edges:
            w = e.other_vert(v)
            if w not in seen:
                seen.add(w)
                queue.append(w)
    low, high = min(v.co.x for v in part), max(v.co.x for v in part)
    if low > EDGE - 0.05 or high < 0.05 - EDGE:
        bmesh.ops.delete(mesh, geom=part, context="VERTS")
    elif high > 1.5:
        for v in part:
            v.co.x = max(-EDGE, min(EDGE, v.co.x))
for v in mesh.verts:
    v.co.x *= NARROW
    v.co.y *= SHORT
mesh.to_mesh(bed.data)
mesh.free()

mod = bed.modifiers.new("Decimate", "DECIMATE")
mod.ratio = min(1, BUDGET / sum(len(p.vertices) - 2 for p in bed.data.polygons))
bpy.ops.object.modifier_apply(modifier=mod.name)
mesh = bmesh.new()  # Unity numbers the materials in the order in which the faces use them
mesh.from_mesh(bed.data)
mesh.faces.sort(key=lambda f: f.material_index)
mesh.to_mesh(bed.data)
mesh.free()
co = [v.co for v in bed.data.vertices]
mid = [(min(v[i] for v in co) + max(v[i] for v in co)) / 2 for i in range(3)]
low = min(v.z for v in co)
for v in bed.data.vertices:
    v.co = (v.co.x - mid[0], v.co.y - mid[1], v.co.z - low)
bed.name = ID

os.makedirs(OUT, exist_ok=True)
manifest = json.load(open(os.path.join(SRC, "hotel_bed.json")))
for slot in manifest["materials"]:
    for kind in ("diff", "nor"):
        image = bpy.data.images.load(os.path.join(SRC, slot[kind]))
        image.scale(512, 512)
        slot[kind] = slot[kind].replace("hotel_bed", ID).replace("_1k", "")
        image.filepath_raw = os.path.join(OUT, slot[kind])
        image.file_format = "JPEG"
        image.save()
    slot["name"] = slot["name"].replace("hotel_bed", ID)
bpy.context.view_layer.update()
d = bed.dimensions
manifest["size"] = [round(d.x, 3), round(d.z, 3), round(d.y, 3)]
json.dump(manifest, open(os.path.join(OUT, f"{ID}.json"), "w"), indent=1)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"{ID}.fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                         mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
print(f"[bed] {ID}: {sum(len(p.vertices) - 2 for p in bed.data.polygons)} tris, {d.x:.2f} x {d.y:.2f} m, {d.z:.2f} m tall, {[s.material.name for s in bed.material_slots]}")
