"""Builds the wake-up room's king bed (D-134) as a soft, believable prop instead of boxes.

* Walnut platform and plinth, mattress with rounded edges (bevels).
* Duvet, turned-down top and a knitted runner draped by Blender's cloth simulation over the mattress, so they
  fall over the edges with real folds; pillows and cushions inflated by cloth pressure.
* Channel tufted headboard in velvet, wider than the bed.
* Poly Haven CC0 fabrics (rough linen, waffle pique cotton, velour velvet, knitted fleece, walnut veneer) tinted for the room;
  UVs in world scale so the weave keeps its real size.
Output: Assets/_Game/Art/World/Interior/hotel_bed (FBX + JSON manifest for InteriorProps). The foot faces -Y
(Unity -Z, the prop convention). Deterministic.

Run: Blender -b --factory-startup -P tools/art/blender_bed.py
"""
import json
import os
import shutil

import bpy
import numpy as np

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads", "polyhaven")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Interior", "hotel_bed")
ID = "hotel_bed"

L, W = 2.12, 1.96            # bed length (y) and width (x)
FOOT, HEAD = -L / 2, L / 2
TOP = 0.58                   # mattress top

# material name -> (source texture, target mean colour or None to keep, world metres per UV unit)
FABRICS = {
    "hotel_bed_linen": ("rough_linen", (0.93, 0.92, 0.9), 0.5),
    "hotel_bed_duvet": ("waffle_pique_cotton", (0.95, 0.94, 0.92), 0.45),
    "hotel_bed_boucle": ("velour_velvet", (0.6, 0.53, 0.46), 0.5),
    "hotel_bed_runner": ("knitted_fleece", (0.2, 0.23, 0.25), 0.4),
    "hotel_bed_cushion": ("velour_velvet", (0.6, 0.3, 0.2), 0.4),
    "hotel_bed_walnut": ("american_walnut_veneer", None, 1.0),
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.frame_start = 1
    scene.unit_settings.scale_length = 1.0
    return scene


def material(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    return m


def assign(obj, name):
    obj.data.materials.clear()
    obj.data.materials.append(material(name))


def select_only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def box(name, size, centre, bevel=0.0, segments=4, mat="hotel_bed_walnut"):
    bpy.ops.mesh.primitive_cube_add(size=1, location=centre)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = segments
        mod.limit_method = "NONE"
        bpy.ops.object.modifier_apply(modifier=mod.name)
    world_uv(obj, FABRICS[mat][2])
    assign(obj, mat)
    bpy.ops.object.shade_smooth_by_angle(angle=0.7)
    return obj


def world_uv(obj, metres):
    """Box projected UVs at world scale (one UV unit = `metres`)."""
    select_only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=metres, scale_to_bounds=False, correct_aspect=True)
    bpy.ops.object.mode_set(mode="OBJECT")


def sheet(name, size_x, size_y, centre, cuts, mat):
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=cuts[0], y_subdivisions=cuts[1], size=1, location=centre)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = (size_x, size_y, 1)
    bpy.ops.object.transform_apply(scale=True)
    metres = FABRICS[mat][2]
    for loop_uv in obj.data.uv_layers.active.data:
        loop_uv.uv = (loop_uv.uv[0] * size_x / metres, loop_uv.uv[1] * size_y / metres)
    assign(obj, mat)
    return obj


def collider(obj, thickness=0.006):
    mod = obj.modifiers.new("Collision", "COLLISION")
    obj.collision.thickness_outer = thickness
    obj.collision.cloth_friction = 8
    return mod


def simulate(objs, frames, scene, mass=0.3, stiffness=15.0, bending=0.6, pressure=0.0):
    for obj in objs:
        mod = obj.modifiers.new("Cloth", "CLOTH")
        s = mod.settings
        s.quality = 8
        s.mass = mass
        s.tension_stiffness = s.compression_stiffness = s.shear_stiffness = stiffness
        s.bending_stiffness = bending
        s.air_damping = 1.5
        if pressure:
            s.use_pressure = True
            s.uniform_pressure_force = pressure
            s.effector_weights.gravity = 0.0
        mod.collision_settings.distance_min = 0.006
        mod.collision_settings.use_self_collision = False
        mod.point_cache.frame_start = 1
        mod.point_cache.frame_end = frames
    scene.frame_end = frames
    for f in range(1, frames + 1):
        scene.frame_set(f)
    for obj in objs:
        select_only(obj)
        bpy.ops.object.modifier_apply(modifier="Cloth")
    scene.frame_set(1)


def thicken(obj, amount):
    mod = obj.modifiers.new("Solidify", "SOLIDIFY")
    mod.thickness = amount
    mod.offset = 1.0
    select_only(obj)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth()


def pillow(name, size, mat, scene):
    bpy.ops.mesh.primitive_cube_add(size=1)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(scale=True)
    select_only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.subdivide(number_cuts=9)
    bpy.ops.object.mode_set(mode="OBJECT")
    world_uv(obj, FABRICS[mat][2])
    assign(obj, mat)
    simulate([obj], 18, scene, mass=0.2, stiffness=12.0, bending=0.2, pressure=6.0)
    bpy.ops.object.shade_smooth()
    return obj


def textures():
    """Copies and tints each fabric's maps into the prop folder; returns manifest slots."""
    os.makedirs(OUT, exist_ok=True)
    slots = []
    for name, (tex, tint, _) in FABRICS.items():
        res = "2k" if tex in ("american_walnut_veneer", "velour_velvet") else "1k"
        diff_src = os.path.join(SRC, tex, f"{tex}_diff_{res}.jpg")
        nor_src = os.path.join(SRC, tex, f"{tex}_nor_gl_{res}.jpg")
        diff, nor = f"{name}_diff_1k.jpg", f"{name}_nor_gl_1k.jpg"
        shutil.copyfile(nor_src, os.path.join(OUT, nor))
        if tint is None:
            shutil.copyfile(diff_src, os.path.join(OUT, diff))
        else:
            img = bpy.data.images.load(diff_src)
            px = np.empty(len(img.pixels), np.float32)
            img.pixels.foreach_get(px)
            rgba = px.reshape(-1, 4)
            mean = rgba[:, :3].mean(axis=0)
            lum = rgba[:, :3].mean(axis=1, keepdims=True) / max(mean.mean(), 1e-4)
            rgba[:, :3] = np.clip(np.array(tint, np.float32) * (1 + (lum - 1) * 0.8), 0, 1)
            img.pixels.foreach_set(rgba.ravel())
            img.filepath_raw = os.path.join(OUT, diff)
            img.file_format = "JPEG"
            img.save()
        slots.append({"name": name, "diff": diff, "nor": nor, "alpha": "", "glass": False})
    return slots


def build():
    scene = reset()
    parts = []
    # Platform
    parts.append(box("Plinth", (W - 0.3, L - 0.3, 0.12), (0, 0, 0.06), mat="hotel_bed_runner"))
    parts.append(box("Base", (W, L, 0.2), (0, 0, 0.22), bevel=0.02, segments=3))
    mattress = box("Mattress", (W - 0.06, L - 0.06, 0.26), (0, 0, 0.32 + 0.13), bevel=0.07, segments=6, mat="hotel_bed_linen")
    parts.append(mattress)
    base = parts[1]

    # Duvet over the foot two thirds, overhanging both sides and the foot.
    collider(mattress)
    collider(base)
    duvet = sheet("Duvet", W + 0.62, 1.72, (0, FOOT + 0.8, TOP + 0.04), (64, 48), "hotel_bed_duvet")
    simulate([duvet], 60, scene, mass=0.35, stiffness=18.0, bending=1.2)
    thicken(duvet, 0.018)
    parts.append(duvet)

    # Turned-down top edge and a runner across the foot, draped over the duvet.
    collider(duvet, 0.004)
    fold = sheet("Duvet_Turn", W + 0.5, 0.34, (0, FOOT + 1.62, TOP + 0.07), (48, 10), "hotel_bed_duvet")
    runner = sheet("Runner", W + 0.5, 0.52, (0, FOOT + 0.42, TOP + 0.12), (48, 14), "hotel_bed_runner")
    simulate([fold, runner], 50, scene, mass=0.3, stiffness=16.0, bending=0.9)
    thicken(fold, 0.02)
    thicken(runner, 0.012)
    parts += [fold, runner]
    for obj in (mattress, base, duvet):
        obj.modifiers.remove(obj.modifiers["Collision"])

    # Pillows: two propped against the headboard, two lying in front, two accent cushions.
    template = pillow("Pillow", (0.74, 0.5, 0.15), "hotel_bed_linen", scene)
    cushion = pillow("Cushion", (0.46, 0.46, 0.13), "hotel_bed_cushion", scene)
    placed = [
        (template, (-0.46, HEAD - 0.2, TOP + 0.3), (68, 0, 0)),
        (template, (0.46, HEAD - 0.2, TOP + 0.3), (68, 0, 2)),
        (template, (-0.46, HEAD - 0.5, TOP + 0.1), (12, 0, -3)),
        (template, (0.46, HEAD - 0.5, TOP + 0.1), (12, 0, 4)),
        (cushion, (-0.24, HEAD - 0.72, TOP + 0.2), (72, 0, 8)),
        (cushion, (0.26, HEAD - 0.72, TOP + 0.2), (72, 0, -6)),
    ]
    for source, location, rotation in placed:
        copy = source.copy()
        copy.data = source.data.copy()
        bpy.context.collection.objects.link(copy)
        copy.location = location
        copy.rotation_euler = [r * 3.14159265 / 180 for r in rotation]
        parts.append(copy)
    bpy.data.objects.remove(template)
    bpy.data.objects.remove(cushion)

    # Channel tufted headboard on a walnut back, wider than the bed (the nightstands sit under its wings).
    hb_w, channels = 3.5, 9
    parts.append(box("Headboard_Back", (hb_w + 0.04, 0.04, 1.3), (0, HEAD + 0.12, 0.8), bevel=0.01, segments=2))
    cw = hb_w / channels
    for i in range(channels):
        x = -hb_w / 2 + cw * (i + 0.5)
        parts.append(box(f"Channel_{i}", (cw - 0.006, 0.1, 1.12), (x, HEAD + 0.05, 0.84), bevel=0.045, segments=6, mat="hotel_bed_boucle"))
    parts.append(box("Headboard_Cap", (hb_w + 0.06, 0.16, 0.035), (0, HEAD + 0.08, 1.46), bevel=0.008, segments=2))

    # One object, origin centred on x and y, on the floor.
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    bed = bpy.context.active_object
    bed.name = ID
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    world = [v.co for v in bed.data.vertices]
    bed.location.x -= (min(v.x for v in world) + max(v.x for v in world)) / 2
    bed.location.y -= (min(v.y for v in world) + max(v.y for v in world)) / 2
    bed.location.z -= min(v.z for v in world)
    bpy.ops.object.transform_apply(location=True)

    slots = textures()
    order = [m.name for m in bed.data.materials]
    slots = [next(s for s in slots if s["name"] == n) for n in order]
    d = bed.dimensions
    with open(os.path.join(OUT, f"{ID}.json"), "w") as f:
        json.dump({"materials": slots, "size": [round(d.x, 3), round(d.z, 3), round(d.y, 3)]}, f, indent=1)
    select_only(bed)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"{ID}.fbx"), use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    tris = sum(len(p.vertices) - 2 for p in bed.data.polygons)
    print(f"[bed] {ID}: {tris} tris, {d.x:.2f} x {d.y:.2f} m, {d.z:.2f} m tall, materials {order}")
    # Preview render for review.
    preview(bed)


def preview(bed):
    scene = bpy.context.scene
    for m in bed.data.materials:
        tex, tint, _ = FABRICS[m.name]
        m.use_nodes = True
        nodes = m.node_tree.nodes
        bsdf = nodes.get("Principled BSDF")
        image = nodes.new("ShaderNodeTexImage")
        image.image = bpy.data.images.load(os.path.join(OUT, f"{m.name}_diff_1k.jpg"))
        m.node_tree.links.new(image.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.85
    bpy.ops.object.camera_add(location=(2.6, -3.0, 1.7))
    cam = bpy.context.active_object
    direction = bed.location - cam.location
    direction.z += 0.55
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    bpy.ops.object.light_add(type="AREA", location=(1.5, -1.5, 3.0))
    bpy.context.active_object.data.energy = 600
    bpy.context.active_object.data.size = 3
    bpy.ops.object.light_add(type="SUN", location=(0, 0, 5))
    bpy.context.active_object.data.energy = 2.5
    bpy.context.active_object.rotation_euler = (0.7, 0.3, 0.8)
    scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.35, 0.35, 0.38)
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 1200, 750
    scene.render.filepath = os.path.join(ROOT, "SourceArt", "Work", "hotel_bed_preview.png")
    bpy.ops.render.render(write_still=True)
    print("[bed] preview", scene.render.filepath)


build()
