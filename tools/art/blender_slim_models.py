"""Headless Blender: slim the Poly Haven models for use as scattered terrain props (DECISIONS D-123).

Run: Blender -b --factory-startup --python tools/art/blender_slim_models.py [-- id ...]
Imports each glTF from SourceArt/Downloads/polyhaven; each variant (the a, b, c, d meshes laid out side by side)
is joined, decimated to a triangle budget, centred on its base,
and exported as FBX (no textures, Unity builds the materials) to Assets/_Game/Art/World/Nature/<id>/<id>_<v>.fbx.
Multi-material models keep one material slot per source material, named after it.
"""
import os
import sys
import bpy

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads", "polyhaven")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Nature")

BUDGET = {  # triangles
    "fern_02": 2500, "calathea_orbifolia_01": 3000, "anthurium_botany_01": 3000,
    "pachira_aquatica_01": 2200, "rock_07": 1500, "stone_01": 1200,
    "boulder_01": 1500, "rock_face_01": 1500, "rock_face_02": 1500,
    "mountainside": 9000, "dead_tree_trunk": 1500, "tree_stump_01": 1200, "namaqualand_cliff_02": 6000,  # snow mountain (D-154)
    "dandelion_01": 900, "weed_plant_02": 600, "shrub_sorrel_01": 420, "periwinkle_plant": 900, "flower_gazania": 700, "nettle_plant": 900,  # city land (D-155)
}
FAR = {"mountainside": 1100, "namaqualand_cliff_02": 900}  # a second, far copy named <id>_far
LAND = ("dandelion_01", "weed_plant_02", "periwinkle_plant", "flower_gazania", "nettle_plant")  # one object per plant
ONLY = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def export_variant(objects, name, budget):
    """Join one variant's objects (one per material), decimate, put its base centre at the origin, export."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    before = triangles(obj)
    # glTF splits vertices along UV seams; merge them (UVs live on face corners) so collapse can proceed.
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0001)
    bpy.ops.object.mode_set(mode="OBJECT")
    for _ in range(4):  # collapse stalls on UV seams; repeat until within 10% of the budget
        if triangles(obj) <= budget * 1.1:
            break
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = max(0.05, budget / triangles(obj))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    world = [obj.matrix_world @ v.co for v in obj.data.vertices]
    cx = (min(v.x for v in world) + max(v.x for v in world)) / 2
    cy = (min(v.y for v in world) + max(v.y for v in world)) / 2
    obj.location.x -= cx
    obj.location.y -= cy
    obj.location.z -= min(v.z for v in world)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    obj.name = name
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    asset = name.rsplit("_", 1)[0]
    os.makedirs(os.path.join(OUT, asset), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, asset, f"{name}.fbx"), use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    d = obj.dimensions
    print(f"[slim] {name}: {before} -> {triangles(obj)} tris, {d.x:.2f} x {d.y:.2f} m, {d.z:.2f} m tall, "
          f"materials {[m.name for m in obj.data.materials]}")


for asset, budget in [(a, b) for a, b in BUDGET.items()] + [(a, -b) for a, b in FAR.items()]:
    if ONLY and asset not in ONLY:
        continue
    far, budget = budget < 0, abs(budget)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, asset, f"{asset}_1k.gltf"))
    variants = {}
    for o in sorted(bpy.context.scene.objects, key=lambda o: o.name):
        if o.type == "MESH" and asset in LAND:
            variants["abcdefgh"[len(variants)]] = [o]
        elif o.type == "MESH":
            variants.setdefault(o.name.rsplit("_", 1)[-1] if o.name.rsplit("_", 1)[-1] in "abcdefgh" else "a", []).append(o)
    for suffix, objects in sorted(variants.items()):
        export_variant(objects, f"{asset}_{'far' if far else suffix}", budget)
