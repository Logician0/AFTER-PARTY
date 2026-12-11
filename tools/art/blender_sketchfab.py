"""Turns the Owner approved CC-BY Sketchfab downloads (D-138) into game FBX files with a texture manifest.

Animals: keeps the rig and six clips renamed Idle, Walk, Run, Attack, Hit, Death (missing ones are skipped),
decimates heavy meshes, drops extra props (saddles). Size is not baked: the manifest's "scale" goes to Unity's
importer (globalScale) so bone animation stays intact, and "ground" lifts the feet onto the pivot.
Vehicles: removes scene junk (shadow planes, figures), splits packs holding two cars, scales by the main body's
length, centres on the ground with the front facing -Y (Unity +Z), decimates over budget.

Trees: picks one tree out of a pack by object name, bakes and joins it, scales it to a height, puts the trunk
base on the origin (sunk 0.15 m so it never floats on a slope) and decimates only the branches (leaf cards keep
their shape); leaf materials become alpha clipped.
Every material is written as {name, diff, nor, mr, color, metal, rough, alpha} with its textures saved beside
the FBX; tools/art/paint_sketchfab.py converts and copies them into Assets.

Run: Blender -b --factory-startup -P tools/art/blender_sketchfab.py -- <downloads dir> <out dir> [ids]
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT, ONLY = args[0], args[1], set(args[2:])

# id: file, length in metres along the body (nose to tail), clip names, meshes to drop, triangle budget
ANIMALS = {
    "boar": dict(file="boar", length=1.55, budget=12000,
                 clips=dict(Idle="Idle_1", Walk="Walk_F_IP", Run="Run_F_IP", Attack="Attack_F", Hit="Hit_F", Death="Death_L")),
    "pitbull": dict(file="pitbull", length=1.05, budget=12000,
                    clips=dict(Idle="IDdle", Walk="Walkl", Run="Run", Attack="Bark", Death="Die")),
    "police_dog": dict(file="police_dog", length=1.2, budget=16000,
                       clips=dict(Idle="Dog  idle 0_30", Walk="Dog Walk 1_55", Run="Dog run 1_18", Attack="Dog Bark 0_52", Death="Dog sleep 1_120")),
    "labrador": dict(file="labrador", length=1.1, budget=14000,
                     clips=dict(Idle="labrador_idle_rest_pose_01", Walk="labrador_walk_fwd_01", Run="labrador_run_fwd_01",
                                Attack="labrador_idle_bark_04_warning", Hit="labrador_idle_to_dodge_backstep_01", Death="labrador_idle_lay_pose_01")),
    "chimp": dict(file="chimp", length=1.0, budget=16000, axis="height",
                  clips=dict(Idle="01_Idle", Walk="02_KnuckleWalk", Run="03_Gallop", Attack="05_PantHoot_Display")),
}

# id: file, length (m) of the main body, optional mesh name filters, split group (by object centre x sign)
VEHICLES = {
    "wreck_suv_crashed": dict(file="car_crashed", length=4.6),
    "wreck_sedan_abandoned": dict(file="sedan_abandoned", length=4.8),
    "wreck_pickup_rusty": dict(file="truck_rusty", length=5.2),
    "wreck_sedan_burnt": dict(file="burned_cars", length=4.7, side=1),
    "wreck_wagon_burnt": dict(file="burned_cars", length=4.8, side=-1),
    "wreck_police_burnt": dict(file="burned_police", length=5.0, side=-1),
    "wreck_police_burnt2": dict(file="burned_police", length=5.0, side=1),
    "wreck_sedan_gutted": dict(file="destroyed_car03", length=5.3),
    "ambulance": dict(file="ambulance", length=6.2, drop=("shd_",)),
    "golf_cart": dict(file="golf_cart", length=2.4, min_tris=20),
    "heli_crashed": dict(file="heli_crashed", length=12.5, drop=("gore", "missing", "shambler")),
    "bus_destroyed": dict(file="bus_destroyed", length=11.0),
    "jeep_offroad": dict(file="jeep", length=4.2),
}
VEHICLE_BUDGET = 30000

# id: file, height (m), object name filters (any match keeps the object), triangle budget
TREES = {
    "palm_coconut_twin": dict(file="coconut_palm", height=10.5),
    "palm_0": dict(file="palm_lowpoly", height=12.5, keep=("Hamza_002",)),
    "palm_1": dict(file="palm_lowpoly", height=10.0, keep=("Hamza_003",)),
    "palm_2": dict(file="palm_lowpoly", height=8.5, keep=("Hamza_004",)),
    "palm_3": dict(file="palm_lowpoly", height=9.5, keep=("Hamza_005",)),
    "palm_4": dict(file="palm_lowpoly", height=9.0, keep=("Hamza_006",)),
    "jungle_giant": dict(file="jungle_tree", height=26.0, budget=24000),
    "broadleaf_0": dict(file="tree_collection", height=16.0, keep=("EZTree0.Large_",)),
    "broadleaf_1": dict(file="tree_collection", height=19.0, keep=("EZTree1.Large001",)),
    "broadleaf_2": dict(file="tree_collection", height=18.0, keep=("EZTree1.Large009",)),
    "broadleaf_3": dict(file="tree_collection", height=11.0, keep=("EZTree0.Medium010",)),
    "broadleaf_4": dict(file="tree_collection", height=9.0, keep=("EZTree0.Medium011",)),
    "broadleaf_5": dict(file="tree_collection", height=10.0, keep=("EZTree1.Medium002",)),
    "bush_0": dict(file="tree_collection", height=3.2, keep=("EZTree1.Bush006",), budget=6000),
    "palm_tall": dict(file="palm_tall", height=15.0, budget=9000),
    "banana_0": dict(file="plants_pack", height=3.2, keep=("Banana_B091",)),
    "banana_1": dict(file="plants_pack", height=3.0, keep=("Banana_B092",)),
    "palm_bush_0": dict(file="plants_pack", height=4.5, keep=("Palm_B081",)),
    "palm_bush_1": dict(file="plants_pack", height=5.5, keep=("Palm_B082",)),
    "monstera_0": dict(file="plants_pack", height=2.6, keep=("Monstera_B072",)),
    "monstera_1": dict(file="plants_pack", height=2.2, keep=("Monstera_B071",)),
    "fern_big": dict(file="plants_pack", height=1.5, keep=("SM_MZRa_Fern_B052_",)),
}
TREE_BUDGET = 16000


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load(name):
    path = next(os.path.join(SRC, d, name + ".glb") for d in ("animals", "vehicles", "trees") if os.path.exists(os.path.join(SRC, d, name + ".glb")))
    bpy.ops.import_scene.gltf(filepath=path)
    for o in list(bpy.data.objects):  # the importer's bone shape helper
        if o.type == "MESH" and o.name.startswith("Icosphere") and not o.data.materials:
            bpy.data.objects.remove(o)


def meshes():
    return [o for o in bpy.data.objects if o.type == "MESH"]


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def world_bounds(objs, depsgraph=None):
    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if depsgraph:
            e = o.evaluated_get(depsgraph)
            me = e.to_mesh()
            pts = [o.matrix_world @ v.co for v in me.vertices]
            e.to_mesh_clear()
        else:
            pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        for p in pts:
            lo = Vector(map(min, lo, p))
            hi = Vector(map(max, hi, p))
    return lo, hi


def decimate(o, budget):
    n = tris(o)
    if n <= budget:
        return
    mod = o.modifiers.new("decimate", "DECIMATE")
    mod.ratio = budget / n
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_move_to_index(modifier=mod.name, index=0)
    bpy.ops.object.modifier_apply(modifier=mod.name)


# ── Materials and textures ────────────────────────────────────────────────────

def upstream_image(socket, depth=0):
    """First image texture feeding a socket, looking through normal map, separate colour and mix nodes."""
    if not socket.is_linked or depth > 6:
        return None
    node = socket.links[0].from_node
    if node.type == "TEX_IMAGE":
        return node.image
    for s in node.inputs:
        img = upstream_image(s, depth + 1)
        if img is not None:
            return img
    return None


def save_image(img, folder, prefix):
    if img is None:
        return None
    ext = ".png"
    name = f"{prefix}_{bpy.path.clean_name(img.name)}{ext}"
    path = os.path.join(folder, name)
    if not os.path.exists(path):
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
    return name


def describe_materials(objs, folder, prefix):
    out, seen = [], set()
    for o in objs:
        for m in o.data.materials:
            if m is None or m.name in seen:
                continue
            seen.add(m.name)
            bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m.use_nodes else None
            entry = dict(name=m.name, diff=None, nor=None, mr=None, color=[1, 1, 1, 1], metal=0.0, rough=0.6, alpha="OPAQUE")
            if bsdf:
                entry["diff"] = save_image(upstream_image(bsdf.inputs["Base Color"]), folder, prefix)
                entry["nor"] = save_image(upstream_image(bsdf.inputs["Normal"]), folder, prefix)
                mr = upstream_image(bsdf.inputs["Roughness"]) or upstream_image(bsdf.inputs["Metallic"])
                entry["mr"] = save_image(mr, folder, prefix)
                entry["color"] = list(bsdf.inputs["Base Color"].default_value)
                entry["metal"] = bsdf.inputs["Metallic"].default_value
                entry["rough"] = bsdf.inputs["Roughness"].default_value
                a = bsdf.inputs["Alpha"]
                if a.is_linked:
                    entry["alpha"] = "CLIP"
                elif a.default_value < 0.99:
                    entry["alpha"] = "BLEND"
                    entry["color"][3] = a.default_value
            elif m.use_nodes:  # unlit glTF material: the image feeds an emission shader, its alpha the cut-out
                tex = next((n for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image), None)
                if tex:
                    entry["diff"] = save_image(tex.image, folder, prefix)
                    entry["rough"] = 0.8
                    if tex.outputs["Alpha"].is_linked:
                        entry["alpha"] = "CLIP"
            name = m.name.lower()
            if "glass" in name or "window" in name:
                entry["alpha"] = "BLEND"
            out.append(entry)
    return out


def export(folder, name, objects, animations):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + ".fbx"), use_selection=True,
                             object_types={"ARMATURE", "MESH", "EMPTY"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE",
                             bake_anim=animations, bake_anim_use_all_actions=animations, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5, use_armature_deform_only=True)


# ── Animals ───────────────────────────────────────────────────────────────────

def build_animal(aid, cfg):
    reset()
    load(cfg["file"])
    folder = os.path.join(OUT, aid)
    os.makedirs(folder, exist_ok=True)
    for o in meshes():
        if any(o.data.materials and m and m.name.startswith(d) for d in cfg.get("drop", ()) for m in o.data.materials):
            bpy.data.objects.remove(o)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    arm.name = "Rig"

    # Keep and rename the clips; drop the rest.
    actions = {a.name.split("|")[-1]: a for a in bpy.data.actions}
    keep = {}
    for role, source in cfg["clips"].items():
        act = actions.get(source)
        if act is None:
            raise SystemExit(f"[sketchfab] {aid}: no action '{source}' for {role}; have {sorted(actions)[:30]}")
        keep[role] = act
    for a in list(bpy.data.actions):
        if a not in keep.values():
            bpy.data.actions.remove(a)
    for role, act in keep.items():
        act.name = role
        act.use_fake_user = True

    # Size and ground from the idle pose.
    arm.animation_data_create()
    idle = keep["Idle"]
    arm.animation_data.action = idle
    if idle.slots:
        arm.animation_data.action_slot = idle.slots[0]
    bpy.context.scene.frame_set(int(idle.frame_range[0]))
    body = [o for o in meshes()]
    lo, hi = world_bounds(body, bpy.context.evaluated_depsgraph_get())
    size = hi - lo
    measure = size.z if cfg.get("axis") == "height" else max(size.x, size.y)
    scale = cfg["length"] / measure

    for o in body:
        decimate(o, cfg["budget"] * tris(o) // max(1, sum(tris(b) for b in body)))
    materials = describe_materials(body, folder, aid)
    arm.animation_data.action = None
    export(folder, aid, [arm] + body, True)
    root_bone = next(b.name for b in arm.data.bones if b.parent is None)
    manifest = dict(kind="animal", scale=scale, ground=-lo.z * scale, size=[size.x * scale, size.z * scale, size.y * scale],
                    root=root_bone, clips=list(keep), materials=materials, tris=sum(tris(o) for o in body))
    json.dump(manifest, open(os.path.join(folder, aid + ".json"), "w"), indent=1)
    print(f"[sketchfab] {aid}: scale {scale:.3f}, {manifest['tris']} tris, clips {list(keep)}, {len(materials)} materials")


# ── Vehicles ──────────────────────────────────────────────────────────────────

def build_vehicle(vid, cfg):
    reset()
    load(cfg["file"])
    folder = os.path.join(OUT, vid)
    os.makedirs(folder, exist_ok=True)
    for o in meshes():
        if any(d in o.name for d in cfg.get("drop", ())) or tris(o) < cfg.get("min_tris", 0):
            bpy.data.objects.remove(o)
    if "side" in cfg:  # a pack of two: keep the meshes on one side of the scene centre
        lo, hi = world_bounds(meshes())
        mid = (lo.x + hi.x) / 2
        for o in meshes():
            c = sum((o.matrix_world @ Vector(v) for v in o.bound_box), Vector()) / 8
            if (c.x - mid) * cfg["side"] < 0:
                bpy.data.objects.remove(o)
    objs = meshes()
    # Bake every transform into the meshes, then join into one object.
    for o in objs:
        o.data = o.data.copy()
        o.data.transform(o.matrix_world)
        o.parent = None
        o.matrix_world = o.matrix_world.Identity(4)
    for o in [o for o in bpy.data.objects if o.type != "MESH"]:
        bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = max(objs, key=tris)
    main = bpy.context.view_layer.objects.active
    lo_m, hi_m = world_bounds([main])
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = vid

    # Length runs along the longer horizontal axis of the main body; turn so it runs along Y, front at -Y.
    ext = hi_m - lo_m
    if ext.x > ext.y:
        obj.data.transform(Matrix.Rotation(math.pi / 2, 4, "Z"))
        lo_m, hi_m = Vector((-hi_m.y, lo_m.x, lo_m.z)), Vector((-lo_m.y, hi_m.x, hi_m.z))
    scale = cfg["length"] / max(ext.x, ext.y)
    obj.data.transform(Matrix.Scale(scale, 4))
    lo, hi = world_bounds([obj])
    centre_main = (lo_m + hi_m) / 2 * scale
    obj.data.transform(Matrix.Translation(Vector((-centre_main.x, -centre_main.y, -lo.z))))
    decimate(obj, VEHICLE_BUDGET)
    for p in obj.data.polygons:
        p.use_smooth = True
    materials = describe_materials([obj], folder, vid)
    export(folder, vid, [obj], False)
    lo, hi = world_bounds([obj])
    size = hi - lo
    manifest = dict(kind="vehicle", size=[size.x, size.z, size.y], materials=materials, tris=tris(obj))
    json.dump(manifest, open(os.path.join(folder, vid + ".json"), "w"), indent=1)
    print(f"[sketchfab] {vid}: {size.x:.2f} x {size.y:.2f} x {size.z:.2f} m, {manifest['tris']} tris, {len(materials)} materials")


# ── Trees ─────────────────────────────────────────────────────────────────────
def is_foliage(o):
    return any(m and m.use_nodes and any(n.type == "BSDF_PRINCIPLED" and n.inputs["Alpha"].is_linked for n in m.node_tree.nodes)
               for m in o.data.materials)


def far_copy(obj, tid):
    """Distance version: every other leaf card cluster (islands of connected faces) scaled up 1.35 about its own
    centre so the crown keeps its mass, wood decimated to a fifth. Seeded by the tree id."""
    import bmesh
    import random
    rng = random.Random(tid)
    lod = obj.copy()
    lod.data = obj.data.copy()
    lod.name = tid + "_lod1"
    bpy.context.collection.objects.link(lod)
    foliage = {i for i, m in enumerate(lod.data.materials) if m and m.use_nodes and any(
        (n.type == "BSDF_PRINCIPLED" and n.inputs["Alpha"].is_linked) or (n.type == "TEX_IMAGE" and n.outputs["Alpha"].is_linked)
        for n in m.node_tree.nodes)}
    bm = bmesh.new()
    bm.from_mesh(lod.data)
    bm.faces.ensure_lookup_table()
    seen, drop = set(), []
    for f in bm.faces:
        if f.index in seen or f.material_index not in foliage:
            continue
        island, stack = [], [f]
        seen.add(f.index)
        while stack:
            g = stack.pop()
            island.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen and h.material_index in foliage:
                        seen.add(h.index)
                        stack.append(h)
        if len(foliage) and rng.random() < 0.5:
            drop.extend(island)
        else:
            verts = {v for g in island for v in g.verts}
            c = sum((v.co for v in verts), Vector()) / len(verts)
            for v in verts:
                v.co = c + (v.co - c) * 1.35
    bmesh.ops.delete(bm, geom=list(set(drop)), context="FACES")
    bm.to_mesh(lod.data)
    bm.free()
    wood = sum(1 for p in lod.data.polygons if p.material_index not in foliage)
    if wood > 300:
        mod = lod.modifiers.new("decimate", "DECIMATE")
        mod.ratio = 0.2
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = lod
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return lod


def build_tree(tid, cfg):
    reset()
    load(cfg["file"])
    folder = os.path.join(OUT, tid)
    os.makedirs(folder, exist_ok=True)
    keep = cfg.get("keep")
    for o in meshes():
        if keep and not any(k in o.name for k in keep):
            bpy.data.objects.remove(o)
    objs = meshes()
    for o in objs:
        o.data = o.data.copy()
        o.data.transform(o.matrix_world)
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
    for o in [o for o in bpy.data.objects if o.type != "MESH"]:
        bpy.data.objects.remove(o)
    # Branches carry the budget left after the leaf cards.
    budget = cfg.get("budget", TREE_BUDGET)
    wood = [o for o in objs if not is_foliage(o)]
    spare = max(budget - sum(tris(o) for o in objs if is_foliage(o)), budget // 4)
    for o in wood:
        decimate(o, max(200, spare * tris(o) // max(1, sum(tris(w) for w in wood))))
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = tid
    lo, hi = world_bounds([obj])
    scale = cfg["height"] / (hi.z - lo.z)
    obj.data.transform(Matrix.Scale(scale, 4))
    lo, hi = world_bounds([obj])
    base = [v.co for v in obj.data.vertices if v.co.z < lo.z + 0.04 * (hi.z - lo.z)]
    centre = sum(base, Vector()) / max(1, len(base))
    obj.data.transform(Matrix.Translation(Vector((-centre.x, -centre.y, -lo.z - 0.15))))
    materials = describe_materials([obj], folder, tid)
    for m in materials:
        if m["alpha"] != "OPAQUE":
            m["alpha"] = "CLIP"
    export(folder, tid, [obj], False)
    lo, hi = world_bounds([obj])
    size = hi - lo
    full = tris(obj)
    lod1 = far_copy(obj, tid)
    export(folder, tid + "_lod1", [lod1], False)
    manifest = dict(kind="tree", size=[size.x, size.z, size.y], materials=materials, tris=full, lod1_tris=tris(lod1))
    json.dump(manifest, open(os.path.join(folder, tid + ".json"), "w"), indent=1)
    print(f"[sketchfab] {tid}: {size.x:.1f} x {size.y:.1f} x {size.z:.1f} m, {manifest['tris']} tris, {len(materials)} materials")


def main():
    for aid, cfg in ANIMALS.items():
        if not ONLY or aid in ONLY:
            build_animal(aid, cfg)
    for vid, cfg in VEHICLES.items():
        if (not ONLY or vid in ONLY) and os.path.exists(os.path.join(SRC, "vehicles", cfg["file"] + ".glb")):
            build_vehicle(vid, cfg)
    for tid, cfg in TREES.items():
        if (not ONLY or tid in ONLY) and os.path.exists(os.path.join(SRC, "trees", cfg["file"] + ".glb")):
            build_tree(tid, cfg)


main()
