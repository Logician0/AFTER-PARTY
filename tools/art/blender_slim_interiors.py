"""Headless Blender: slim the Poly Haven interior models (furniture, fixtures, props; DECISIONS D-128).

Run: blender -b --factory-startup --python tools/art/blender_slim_interiors.py
Imports each glTF from SourceArt/Downloads/polyhaven, keeps the first variant when a file lays out several
(nodes ending _a, _b, ...), joins it, decimates to a triangle budget, puts its base centre at the origin and
exports FBX (no textures) to Assets/_Game/Art/World/Interior/<id>/<id>.fbx. Next to it go the colour, normal and
alpha maps each material uses and <id>.json: per material slot its maps and whether it is glass, plus the size.
Unity (InteriorProps.cs) builds the materials and prefabs from that.
"""
import json
import os
import shutil
import bpy
import numpy

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads", "polyhaven")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Interior")

SMALL = 1500    # triangles for hand sized props
MEDIUM = 4000
LARGE = 7000
BUDGET = {
    "Sofa_01": LARGE, "sofa_02": LARGE, "ArmChair_01": MEDIUM, "CoffeeTable_01": MEDIUM, "wooden_table_02": MEDIUM,
    "WoodenChair_01": MEDIUM, "drawer_cabinet": MEDIUM, "painted_wooden_cabinet": MEDIUM,
    "painted_wooden_nightstand": SMALL, "Television_01": SMALL, "potted_plant_01": MEDIUM, "potted_plant_02": MEDIUM,
    "wooden_bookshelf_worn": MEDIUM, "metal_office_desk": MEDIUM, "SchoolChair_01": MEDIUM,
    "modern_arm_chair_01": MEDIUM, "classic_laptop": SMALL, "steel_frame_shelves_01": MEDIUM, "CashRegister_01": SMALL,
    "cardboard_box_01": SMALL, "plastic_crate_01": SMALL, "worn_metal_rack": MEDIUM, "wooden_crate_01": SMALL,
    "Barrel_01": SMALL, "metal_tool_chest": MEDIUM, "old_tyre": SMALL, "bar_chair_round_01": SMALL,
    "round_wooden_table_01": SMALL, "plastic_monobloc_chair_01": SMALL, "wheelchair_01": MEDIUM, "medical_box": SMALL,
    "metal_trash_can": SMALL, "industrial_microscope": SMALL, "mounted_fluorescent_lights": SMALL,
    "modern_ceiling_lamp_01": SMALL, "ceiling_fan": SMALL, "korean_fire_extinguisher_01": SMALL,
    "hanging_picture_frame_01": SMALL, "wall_clock": SMALL, "vintage_microwave": SMALL,
}
HERO = 12000   # Crown Mansion pieces seen up close in the wake-up room (D-131)
BUDGET.update({
    "bull_head": HERO, "horse_head": HERO, "lion_head": HERO, "fancy_picture_frame_01": MEDIUM, "fancy_picture_frame_02": MEDIUM,
    "hanging_picture_frame_02": SMALL, "hanging_picture_frame_03": SMALL, "ornate_mirror_01": HERO, "chinese_chandelier": HERO,
    "lantern_chandelier_01": MEDIUM, "marble_bust_01": HERO, "horse_statue_01": LARGE, "vintage_grandfather_clock_01": LARGE,
    "mantel_clock_01": MEDIUM, "GothicCabinet_01": HERO, "chinese_cabinet": LARGE, "chinese_sofa": HERO, "chinese_armchair": LARGE,
    "chinese_console_table": LARGE, "chinese_tea_table": LARGE, "gothic_coffee_table": LARGE, "antique_ceramic_vase_01": MEDIUM,
    "brass_vase_01": MEDIUM, "ceramic_vase_02": MEDIUM, "book_encyclopedia_set_01": MEDIUM, "brass_candleholders": MEDIUM,
    "vintage_oil_lamp": MEDIUM, "side_table_tall_01": MEDIUM, "Rockingchair_01": LARGE, "treasure_chest": LARGE,
    "carved_wooden_elephant": MEDIUM, "standing_picture_frame_01": SMALL, "potted_plant_04": MEDIUM, "vintage_cabinet_01": LARGE,
    "sofa_03": LARGE,
})
# Modern hotel style wake-up room (D-132)
BUDGET.update({
    "mid_century_lounge_chair": HERO,
    "modern_wooden_cabinet": LARGE, "Ottoman_01": MEDIUM, "side_table_01": MEDIUM, "desk_lamp_arm_01": MEDIUM,
    "ceramic_vase_01": MEDIUM, "ceramic_vase_03": MEDIUM, "brass_vase_02": MEDIUM,
    "wooden_bowl_01": SMALL, "standing_picture_frame_02": SMALL,
})
# Mission items, garage and street furniture in place of boxes (D-153)
BUDGET.update({
    "vintage_flashlight": 2500, "vintage_radio_transceiver": LARGE, "service_pistol": 5000, "portable_generator": LARGE,
    "metal_toolbox": 3000, "power_box_01": MEDIUM, "utility_box_01": 2500, "covered_car": LARGE, "security_camera_01": 2000,
    "metal_jerrycan": 2500, "oil_tin": SMALL, "tool_cart": LARGE, "adjustable_wrench": 800, "combination_wrench": 800,
    "barrel_stove": 5000, "hatchet": 1500, "wooden_axe_03": 1500, "rusted_spade_01": 1500, "wooden_lantern_01": 3000, "vintage_day_bed": 2800, "stone_fire_pit": 3000,  # mountain cabin (D-154)
    "ratchet_wrench": 800, "bolt_cutters_01": 1200, "clipboard": 600, "rollershutter_door": SMALL, "dining_table": SMALL,
    "dining_chair_02": MEDIUM, "television_02": 2300, "electric_stove": MEDIUM, "tea_set_01": MEDIUM, "baseball_bat": 800,
    "crowbar_01": 800, "steel_frame_shelves_02": MEDIUM, "hand_truck": MEDIUM, "retro_multimeter": 2500, "circuit_board": 2500,
    "tire_pump": 2500, "propane_tank": SMALL, "small_oil_can_01": 2500,
    "street_lamp_01": 2500, "fire_hydrant": 2000, "painted_wooden_bench": SMALL, "wooden_picnic_table": 1500,
    "outdoor_table_chair_set_01": 3000, "concrete_road_barrier": 600, "planter_box_01": 1200, "planter_box_02": 1200,
    "exterior_aircon_unit": 1500, "trashbag": 700, "security_light": 800, "lifebuoy": 1000, "water_manhole_cover": 400, "plastic_jerrycan": 2000, "bench_vice_01": 2500, "binder_notebook": 800, "fish_knife": 1200,
})
# A second copy, worn or painted over, laid out beside (or on) the clean one.
SKIP = {"metal_trash_can": "_rust", "fire_hydrant": "_aged", "exterior_aircon_unit": "_rusted", "rollershutter_door": "_graffiti"}


KEEP = {"vintage_radio_transceiver": {"vintage_radio_transceiver", "vintage_radio_transceiver_dial"}}  # the set without its loose cables


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def keep(asset, objects):
    """The first variant's objects: files with nodes named <x>_a, <x>_b ... lay variants side by side."""
    if asset in KEEP:
        return [o for o in objects if o.name in KEEP[asset]]
    objects = [o for o in objects if not (asset in SKIP and SKIP[asset] in o.name)]
    suffixed = [o for o in objects if len(o.name) > 2 and o.name[-2] == "_" and o.name[-1] in "abcdefgh"]
    return [o for o in objects if o.name.endswith("_a")] if len(suffixed) > 1 else objects


def maps(material):
    """The colour, normal and alpha image files a material samples, found by Poly Haven's file naming."""
    found = {}
    if material.node_tree:
        for node in material.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image:
                name = os.path.basename(node.image.filepath)
                for kind in ("diff", "nor_gl"):
                    if f"_{kind}_" in name:
                        found[kind] = name
    return found


def cutout(folder, out, diff):
    """Colour map with the separate leaf alpha mask in its alpha channel (PNG), or "" when there is no mask."""
    mask = diff.replace("_diff_", "_alpha_").rsplit(".", 1)[0] + ".png"
    if not diff or not os.path.exists(os.path.join(folder, "textures", mask)):
        return ""
    colour = bpy.data.images.load(os.path.join(folder, "textures", diff))
    alpha = bpy.data.images.load(os.path.join(folder, "textures", mask))
    w, h = colour.size
    if tuple(alpha.size) != (w, h):
        alpha.scale(w, h)
    rgba = numpy.empty(w * h * 4, dtype=numpy.float32)
    colour.pixels.foreach_get(rgba)
    a = numpy.empty(w * h * 4, dtype=numpy.float32)
    alpha.pixels.foreach_get(a)
    rgba[3::4] = a[0::4]
    name = diff.replace("_diff_", "_diff_alpha_").rsplit(".", 1)[0] + ".png"
    image = bpy.data.images.new(name, w, h, alpha=True)
    image.pixels.foreach_set(rgba)
    image.filepath_raw = os.path.join(out, name)
    image.file_format = "PNG"
    image.save()
    return name


def slim(asset, budget):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    folder = os.path.join(SRC, asset)
    bpy.ops.import_scene.gltf(filepath=os.path.join(folder, f"{asset}_1k.gltf"))
    meshes = keep(asset, [o for o in bpy.context.scene.objects if o.type == "MESH"])
    for o in bpy.context.scene.objects:
        if o.type == "MESH" and o not in meshes:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    if obj.data.shape_keys:
        obj.shape_key_clear()  # rigged props (clocks): keep the rest shape
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    before = triangles(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0001)
    bpy.ops.object.mode_set(mode="OBJECT")
    for _ in range(4):
        if triangles(obj) <= budget * 1.1:
            break
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = max(0.05, budget / triangles(obj))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    world = [obj.matrix_world @ v.co for v in obj.data.vertices]
    obj.location.x -= (min(v.x for v in world) + max(v.x for v in world)) / 2
    obj.location.y -= (min(v.y for v in world) + max(v.y for v in world)) / 2
    obj.location.z -= min(v.z for v in world)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    obj.name = asset

    out = os.path.join(OUT, asset)
    os.makedirs(out, exist_ok=True)
    slots = []
    for material in obj.data.materials:
        found = maps(material)
        for name in found.values():
            shutil.copyfile(os.path.join(folder, "textures", name), os.path.join(out, name))
        glass = material.blend_method == "BLEND" or "glass" in material.name.lower()
        slots.append({"name": material.name, "diff": found.get("diff", ""), "nor": found.get("nor_gl", ""),
                      "alpha": "" if glass else cutout(folder, out, found.get("diff", "")), "glass": glass})
    d = obj.dimensions
    with open(os.path.join(out, f"{asset}.json"), "w") as f:
        json.dump({"materials": slots, "size": [round(d.x, 3), round(d.z, 3), round(d.y, 3)]}, f, indent=1)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, f"{asset}.fbx"), use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    print(f"[slim] {asset}: {before} -> {triangles(obj)} tris, {d.x:.2f} x {d.y:.2f} m, {d.z:.2f} m tall, "
          f"materials {[s['name'] for s in slots]}")


import sys
ONLY = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []  # slim just these ids
for name, tris in BUDGET.items():
    if not ONLY or name in ONLY:
        slim(name, tris)
