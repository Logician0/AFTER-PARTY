"""Headless Blender: ready made props from Sketchfab (CC BY, credited in CREDITS.md) for parks, streets and shores (DECISIONS D-158).

Run: blender -b --factory-startup --python tools/art/blender_sketchfab_props.py [-- id ...]
The Owner downloads the archives; they are unpacked into SourceArt/Downloads/sketchfab/<folder>. Each entry of PROPS joins the
named meshes (all when None), slims them to a triangle budget, scales the model to a height in metres when one is given, turns
its front to -y, puts its base centre on the origin and writes FBX, maps and manifest like blender_slim_interiors.py.
"""
import glob
import json
import math
import os
import re
import sys
import bmesh
import bpy
import mathutils

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads", "sketchfab")
OUT = os.environ.get("SLIM_OUT") or os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Interior")

# id: dict(src folder, use = mesh name prefixes (all when left out), drop = prefixes left out, tris budget, height in metres
# (native size when left out), turn in degrees, keep_x = only the faces between these x values (one of several copies),
# squash = width factor, solid = ignore the transparency of the colour map, size of the colour maps, maps = colour and normal file for models that name none)
PROPS = {
    # playgrounds
    "play_swings": dict(src="abandoned_playground", use=["Cylinder006", "Cylinder007", "Cylinder008"], tris=1100, height=2.3, turn=90),
    "play_arch": dict(src="abandoned_playground", use=["Circle002"], tris=700, height=1.6, turn=90),
    "play_seesaw": dict(src="abandoned_playground", use=["Cylinder003", "Line001"], tris=700, height=1.0),
    "play_slide": dict(src="abandoned_childrens_slide", tris=1400, height=2.4, turn=90),
    "play_carousel": dict(src="abandoned_carousel", tris=1600, height=0.85),
    "play_tower": dict(src="playground-realisticwithered-version", tris=17000, height=3.4, size=2048,
                       maps=("inner/8k Redone PlayGround colour.png", "inner/8k Redone PlayGround Normals.png")),
    # parks, plazas and cafes
    "fountain_tiered": dict(src="fountain", tris=8000, height=3.4),
    "gazebo_round": dict(src="gazebo", tris=5200, height=3.7, size=2048),
    "gazebo_picnic": dict(src="gazebo_1", tris=3200, height=3.0, size=2048),
    "patio_set": dict(src="patio_set", tris=5500, height=2.56),
    "patio_parasol": dict(src="patio_set", use=["Object_15"], tris=1500, height=2.56),
    "street_stall": dict(src="street_stall", tris=6500, height=2.35),
    "food_cart": dict(src="avika_street_food_cart", tris=9000, height=2.6),
    "vending_machine": dict(src="vending_machine", drop=["Object_6", "Object_7", "Object_9", "Object_11"], tris=60000, height=1.95),
    # streets and stations
    "bus_stop": dict(src="modern_bus_stop_shelter", tris=3600, height=2.5, size=2048),
    "billboard_big": dict(src="metal_billboard_advertising_single_sided_free", turn=-90, tris=1700, height=7.4, size=2048),
    "traffic_light_gantry": dict(src="road_traffic_sign", use=["hang_04__0"], tris=1500, height=5.6),
    "traffic_light_double": dict(src="road_traffic_sign", use=["m_light1"], tris=1800, height=5.2),
    "traffic_light": dict(src="road_traffic_sign", use=["s_light"], tris=1250, height=4.4),
    "ticket_gate": dict(src="animated_ticket_gate", use=["ticketGateMain1", "frontDoor1", "backDoor1"], tris=900, height=1.05),
    # yards and works
    "shipping_container": dict(src="classic_shipping_container_freegameready", tris=2600, height=2.59, turn=90, size=2048),
    "pallet_pile": dict(src="low_poly__pallets", use=["Pallet_02"], tris=460),
    "pallet_stack": dict(src="low_poly__pallets", use=["Pallet_04"], tris=920),
    "gas_pump": dict(src="gasoline_pump", tris=2800, height=2.0),
    "site_pipes": dict(src="construction_site_asset_pack", use=["pipe_stack"], tris=4200, height=1.2),
    "site_cement": dict(src="construction_site_asset_pack", use=["Pallet1.002"], tris=2400, height=0.42),
    "site_reel": dict(src="construction_site_asset_pack", use=["Cylinder.001"], tris=850, height=1.1),
    "site_concrete_pipes": dict(src="construction_site_asset_pack", use=["Concrete_Pipe2"], tris=620, height=1.1),
    "golf_cart": dict(src="golf_cart", tris=5000, height=1.85, turn=0),
    # rooms, shops and stations
    "ticket_machine": dict(src="train_ticket_machine", turn=90, tris=1300, height=2.1),
    "atm": dict(src="atm_machine", turn=-90, tris=1500, height=1.57),
    "toilet": dict(src="toilet", tris=3200, height=0.8),
    "shower_cabin": dict(src="shower_cabin", tris=6000, height=2.2),
    "vanity_basin": dict(src="designer_vessel_on_wooden_vanity_unit", drop=["Backwall"], turn=90, tris=7000),
    "fridge": dict(src="not-too-modern_fridge", turn=180, tris=1400, height=1.85),
    "kitchen_unit": dict(src="small_kitchen_with_oven", tris=6000, solid=True),
    "hospital_bed": dict(src="hospital_bed", turn=90, tris=8000, height=1.1, squash=0.72),
    "shop_fridge": dict(src="food_shop_showcase", tris=4000, height=2.16),
    "clothes_rack_a": dict(src="wardrobe_rack", use=["rack 1"], turn=90, tris=2100, height=1.65),
    "clothes_rack_b": dict(src="wardrobe_rack", use=["rack 2"], turn=90, tris=2200, height=1.65),
    "slot_machine": dict(src="slot_machine", tris=1900, height=1.65),
    "locker_row": dict(src="locker", keep_x=(-1000, 60), tris=1300, height=1.9),
    "bunk_bed": dict(src="bunk_bed", tris=1300, height=1.67),
    "church_pew": dict(src="church_pew", tris=2200, height=1.05),
    # towers, beach and boats
    "lifeguard_tower": dict(src="lifeguard_tower", tris=8000, height=9.6, size=2048),
    "watch_tower": dict(src="watch_tower", tris=4200, height=11.5, size=2048),
    "radio_tower": dict(src="radio_tower", drop=["Floor"], tris=3400, height=52),
    "sunchair": dict(src="sunchair", tris=2600, height=0.95),
    "yacht_large": dict(src="yacht", tris=8600, height=9.4, size=2048),
    "yacht_small": dict(src="yacht", tris=5200, height=6.3, size=2048),
    "rowing_boat": dict(src="rowing_boat", tris=3600, height=0.95),
    # buildings
    "house_atelier": dict(src="stone_atelier__two-storey_shop_with_terrace", tris=26000),
    "house_gabled": dict(src="gabled_house_with_timber_terrace", drop=["Object_27", "Object_29", "Object_31", "Object_33", "Object_35", "Object_37", "Object_39"], tris=60000),
    "house_brooklyn": dict(src="brooklyn_street_twin_buildings_low_poly", turn=180, tris=7000, size=2048),
    "villa_white": dict(src="modern_luxury_villa_house_building", tris=20000),
    "villa_pool": dict(src="modern_luxury_villa_house_building_with_pool", tris=24000),
    "tower_flats": dict(src="modern_tower_office_apartment_house_home", drop=["Box079", "Box078", "Box205", "Box206"], tris=24000),
}


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def image_behind(socket):
    """The first image found upstream of a shader input, and whether its alpha feeds it."""
    seen, queue = set(), [link.from_node for link in socket.links]
    while queue:
        node = queue.pop(0)
        if node in seen:
            continue
        seen.add(node)
        if node.type == "TEX_IMAGE" and node.image:
            return node.image
        for s in node.inputs:
            queue.extend(link.from_node for link in s.links)
    return None


def save(image, path, size, colour=None):
    """A copy of the image no larger than size, times a flat colour."""
    copy = image.copy()
    w, h = copy.size
    if max(w, h) > size:
        copy.scale(max(1, w * size // max(w, h)), max(1, h * size // max(w, h)))
    copy.filepath_raw = path
    copy.file_format = "PNG" if path.endswith(".png") else "JPEG"
    copy.save(quality=92) if copy.file_format == "JPEG" else copy.save()


def flat(path, colour):
    """A small map of one colour for materials without a texture."""
    image = bpy.data.images.new(os.path.basename(path), 4, 4)
    image.pixels = [*(max(0, c) ** (1 / 2.2) for c in colour[:3]), 1] * 16
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()


def shrink(obj, budget):
    """Fewer triangles: flat faces merge first, then edges collapse."""
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0002)
    bpy.ops.object.mode_set(mode="OBJECT")
    mod = obj.modifiers.new("Flat", "DECIMATE")
    mod.decimate_type = "DISSOLVE"
    mod.angle_limit = math.radians(1.5)
    mod.delimit = {"MATERIAL", "UV"}
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for _ in range(5):
        if triangles(obj) <= budget * 1.1:
            break
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = max(0.03, budget / triangles(obj))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)


def palette(obj, name, out):
    """All opaque slots without a texture become one slot: their colours in one small map."""
    plain = []
    for k, slot in enumerate(obj.material_slots):
        shader = shader_of(slot.material)
        if shader is None or not (image_behind(shader.inputs["Base Color"]) or is_glass(slot.material, shader)):
            plain.append(k)
    if len(plain) < 2:
        return
    image = bpy.data.images.new(f"{name}_palette", 32, 32)
    pixels = [0.0] * (32 * 32 * 4)
    uv = obj.data.uv_layers.active or obj.data.uv_layers.new()
    centres = {}
    for n, k in enumerate(plain[:64]):
        shader = shader_of(obj.material_slots[k].material)
        colour = shader.inputs["Base Color"].default_value if shader else (0.6, 0.6, 0.6)
        cx, cy = n % 8, n // 8
        for y in range(4):
            for x in range(4):
                at = ((cy * 4 + y) * 32 + cx * 4 + x) * 4
                pixels[at:at + 4] = [*(max(0, min(1, c)) ** (1 / 2.2) for c in colour[:3]), 1]
        centres[k] = ((cx * 4 + 2) / 32, (cy * 4 + 2) / 32)
    image.pixels = pixels
    image.pack() # a copy of an image that only lives in memory would come out black
    material = bpy.data.materials.new(f"{name}_palette")
    material.use_nodes = True
    node = material.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = image
    material.node_tree.links.new(node.outputs[0], shader_of(material).inputs["Base Color"])
    for polygon in obj.data.polygons:
        if polygon.material_index in centres:
            for loop in polygon.loop_indices:
                uv.data[loop].uv = centres[polygon.material_index]
            polygon.material_index = plain[0]
    obj.material_slots[plain[0]].material = material
    bpy.ops.object.material_slot_remove_unused()


def merge_slots(obj):
    """Slots with the same colour and normal map become one: fewer draws."""
    first, target = {}, {}
    for k, slot in enumerate(obj.material_slots):
        shader = shader_of(slot.material)
        colour = image_behind(shader.inputs["Base Color"]) if shader else None
        key = (colour.name, getattr(image_behind(shader.inputs["Normal"]), "name", ""), is_glass(slot.material, shader)) if colour else k
        target[k] = first.setdefault(key, k)
    for polygon in obj.data.polygons:
        polygon.material_index = target[polygon.material_index]
    bpy.ops.object.material_slot_remove_unused()


def shader_of(material):
    return next((n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if material and material.node_tree else None


def is_glass(material, shader):
    alpha = shader.inputs["Alpha"]
    return (not alpha.links and alpha.default_value < 0.7) or shader.inputs["Transmission Weight"].default_value > 0.5 or "glass" in material.name.lower()


def convert(name, src, tris, use=None, drop=(), height=None, turn=0, size=1024, maps=None, keep_x=None, squash=1, solid=False):
    folder, parts, budget = src, use, tris
    bpy.ops.wm.read_factory_settings(use_empty=True)
    base = os.path.join(SRC, folder)
    files = [f for kind in ("gltf", "glb", "fbx") for f in glob.glob(f"{base}/**/*.{kind}", recursive=True) if not os.path.basename(f).startswith("._")]
    if not files:
        raise SystemExit("no model in " + base)
    (bpy.ops.import_scene.fbx if files[0].endswith("fbx") else bpy.ops.import_scene.gltf)(filepath=files[0])
    bpy.context.view_layer.update()
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and (not parts or any(o.name.startswith(p) for p in parts)) and not any(o.name.startswith(d) for d in drop)]
    if not meshes:
        raise SystemExit(f"no parts {parts} in {folder}")
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.data = o.data.copy()
        world = o.matrix_world.copy()
        for m in [m for m in o.modifiers if m.type != "ARMATURE"]:
            o.modifiers.remove(m)
        o.parent = None
        o.matrix_world = world
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    if obj.data.shape_keys:
        obj.shape_key_clear()
    obj.modifiers.clear()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if keep_x:
        part = bmesh.new()
        part.from_mesh(obj.data)
        bmesh.ops.delete(part, geom=[f for f in part.faces if not keep_x[0] < f.calc_center_median().x < keep_x[1]], context="FACES")
        part.to_mesh(obj.data)
        part.free()
    obj.data.transform(mathutils.Matrix.Rotation(math.radians(turn), 4, "Z"))
    before = triangles(obj)
    if before > budget * 1.1:
        shrink(obj, budget)
    co = [v.co for v in obj.data.vertices]
    low = [min(v[i] for v in co) for i in range(3)]
    high = [max(v[i] for v in co) for i in range(3)]
    obj.data.transform(mathutils.Matrix.Translation((-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -low[2])))
    if height:
        obj.data.transform(mathutils.Matrix.Scale(height / (high[2] - low[2]), 4))
    if squash != 1:
        obj.data.transform(mathutils.Matrix.Scale(squash, 4, (1, 0, 0)))
    bpy.context.view_layer.update()
    obj.name = name

    out = os.path.join(OUT, name)
    os.makedirs(out, exist_ok=True)
    if maps:
        material = obj.material_slots[0].material
        nodes, links = material.node_tree.nodes, material.node_tree.links
        for file, socket in zip(maps, ("Base Color", "Normal")):
            node = nodes.new("ShaderNodeTexImage")
            node.image = bpy.data.images.load(os.path.join(base, file))
            links.new(node.outputs[0], shader_of(material).inputs[socket])
    bpy.ops.object.material_slot_remove_unused()
    palette(obj, name, out)
    merge_slots(obj)
    # Unity numbers the materials in the order in which the faces use them: put the faces in the order of the slots.
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    mesh.faces.sort(key=lambda f: f.material_index)
    mesh.to_mesh(obj.data)
    mesh.free()
    slots = []
    for k, slot in enumerate(obj.material_slots):
        material = slot.material
        diff = nor = alpha = ""
        pane = False
        shader = shader_of(material)
        if shader:
            opacity = shader.inputs["Alpha"]
            colour = image_behind(shader.inputs["Base Color"])
            cut = bool(opacity.links) and colour is not None and colour.channels == 4 and not solid
            pane = is_glass(material, shader)
            if colour:
                diff = f"{name}_{k}_diff.{'png' if cut else 'jpg'}"
                save(colour, os.path.join(out, diff), size)
                alpha = diff if cut and not pane else ""
            else:
                diff = f"{name}_{k}_diff.png"
                flat(os.path.join(out, diff), shader.inputs["Base Color"].default_value)
            bumps = image_behind(shader.inputs["Normal"])
            if bumps:
                nor = f"{name}_{k}_nor.jpg"
                save(bumps, os.path.join(out, nor), size // 2)
        slots.append({"name": f"{name}_{k}", "diff": diff, "nor": nor, "alpha": alpha, "glass": pane})
    d = obj.dimensions
    with open(os.path.join(out, f"{name}.json"), "w") as f:
        json.dump({"materials": slots, "size": [round(d.x, 3), round(d.z, 3), round(d.y, 3)]}, f, indent=1)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, f"{name}.fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    print(f"[sketchfab] {name}: {before} -> {triangles(obj)} tris, {d.x:.2f} x {d.y:.2f} m, {d.z:.2f} m tall, {len(slots)} materials")


def credits():
    """Rows for CREDITS.md from the licence notes inside the archives."""
    for folder in sorted({p["src"] for p in PROPS.values()}):
        for note in glob.glob(f"{SRC}/{folder}/**/license.txt", recursive=True):
            text = open(note, encoding="utf-8").read()
            line = re.search(r"This work is based on .*", text)
            print("*", line.group(0) if line else f"{folder}: see {note}")


if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if only == ["credits"]:
        credits()
    else:
        for prop, recipe in PROPS.items():
            if not only or prop in only:
                convert(prop, **recipe)
