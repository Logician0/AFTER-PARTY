"""Headless Blender: flower beds and hedges out of scanned Poly Haven plants, in place of coloured blocks (DECISIONS D-158).

Run: blender -b --factory-startup --python tools/art/blender_planting.py
Beds are 1.2 x 0.8 m patches of slimmed plants (seeded). Hedges are 1.2 m long, 0.7 m deep and 0.7 m tall: sprigs of shrub_04
are photographed flat into one leaf atlas and some two hundred cards of it are set close on a trimmed core. Both are written
like blender_slim_interiors.py does (FBX, maps, manifest with sizes) for InteriorProps.cs.
"""
import json
import math
import os
import random
import sys
import bpy
import mathutils

sys.argv = sys.argv[:sys.argv.index("--")] + ["--", "nothing"] if "--" in sys.argv else sys.argv + ["--", "nothing"]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import blender_slim_interiors as slim  # its own list is skipped: no id is called "nothing"

# Bed: (source, mesh name parts to use, plants, triangles each, scale)
BEDS = {
    "bed_orange": [("flower_gazania", ["_h_", "_g_", "_f_", "_e_"], 10, 420, 1.0), ("flower_ursinia", ["_a_", "_b_", "_c_"], 5, 500, 1.0)],
    "bed_pink": [("periwinkle_plant", ["_01_", "_02_", "_03_", "_04_"], 34, 170, 0.85)],
    "bed_green": [("fern_02", ["_a", "_d"], 4, 420, 0.8), ("calathea_orbifolia_01", ["_b", "_c", "_e"], 6, 330, 1.0)],
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def plants(asset, parts, budget):
    """Slimmed plants of a source, each with its base centre on the origin."""
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(slim.SRC, asset, f"{asset}_1k.gltf"))
    new = [o for o in bpy.context.scene.objects if o not in before]
    kept = []
    for o in new:
        if o.type != "MESH" or not any(p in o.name + "_" if p.endswith("_") else o.name.endswith(p) for p in parts):
            continue
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.remove_doubles(threshold=0.0001)
        bpy.ops.object.mode_set(mode="OBJECT")
        for _ in range(4):
            if slim.triangles(o) <= budget * 1.15:
                break
            mod = o.modifiers.new("Decimate", "DECIMATE")
            mod.ratio = max(0.03, budget / slim.triangles(o))
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
        low = [v.co for v in o.data.vertices]
        foot = min(v.z for v in low)
        ring = [v for v in low if v.z < foot + 0.03] or low
        o.data.transform(mathutils.Matrix.Translation((-sum(v.x for v in ring) / len(ring), -sum(v.y for v in ring) / len(ring), -foot)))
        kept.append(o)
    for o in new:
        if o not in kept:
            bpy.data.objects.remove(o, do_unlink=True)
    if not kept:
        raise SystemExit("no plants in " + asset)
    return kept


def write(obj, name, slots):
    """FBX and manifest; the base centre is the origin already."""
    out = os.path.join(slim.OUT, name)
    obj.name = name
    d = obj.dimensions
    with open(os.path.join(out, f"{name}.json"), "w") as f:
        json.dump({"materials": slots, "size": [round(d.x, 3), round(d.z, 3), round(d.y, 3)]}, f, indent=1)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, f"{name}.fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    print(f"[planting] {name}: {slim.triangles(obj)} tris, {d.x:.2f} x {d.y:.2f} m, {d.z:.2f} m tall")


def bed(name, recipe):
    reset()
    rng = random.Random(name)
    out = os.path.join(slim.OUT, name)
    os.makedirs(out, exist_ok=True)
    placed, spots = [], []
    sources = {}
    for asset, parts, count, budget, scale in recipe:
        kinds = plants(asset, parts, budget)
        for k in kinds:
            for m in k.data.materials:
                sources[m.name] = asset
        for i in range(count):
            best = max(((rng.uniform(-0.5, 0.5), rng.uniform(-0.32, 0.32)) for _ in range(12)),
                       key=lambda p: min([math.dist(p, s) for s in spots] or [1]))
            spots.append(best)
            copy = kinds[i % len(kinds)].copy()
            copy.data = copy.data.copy()
            copy.matrix_world = mathutils.Matrix.Translation((best[0], best[1], -0.08 if asset == "periwinkle_plant" else -0.01)) @ mathutils.Matrix.Rotation(rng.uniform(0, 6.28), 4, "Z") \
                @ mathutils.Matrix.Scale(scale * rng.uniform(0.85, 1.2), 4)
            bpy.context.scene.collection.objects.link(copy)
            placed.append(copy)
        for k in kinds:
            bpy.data.objects.remove(k, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in placed:
        o.select_set(True)
    bpy.context.view_layer.objects.active = placed[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    slots = []
    for m in obj.data.materials:
        folder = os.path.join(slim.SRC, sources[m.name])
        found = slim.maps(m)
        for image in found.values():
            slim.shutil.copyfile(os.path.join(folder, "textures", image), os.path.join(out, image))
        slots.append({"name": m.name, "diff": found.get("diff", ""), "nor": found.get("nor_gl", ""), "alpha": slim.cutout(folder, out, found.get("diff", "")), "glass": False})
    write(obj, name, slots)


def photograph(out):
    """Four sprigs side by side, flat colour on clear ground: T_HedgeLeaves.png, four columns."""
    reset()
    bpy.ops.import_scene.gltf(filepath=os.path.join(slim.SRC, "shrub_04", "shrub_04_1k.gltf"))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    lo = [min((o.matrix_world @ mathutils.Vector(c))[i] for o in meshes for c in o.bound_box) for i in range(3)]
    hi = [max((o.matrix_world @ mathutils.Vector(c))[i] for o in meshes for c in o.bound_box) for i in range(3)]
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "FLAT"
    scene.display.shading.color_type = "TEXTURE"
    scene.view_settings.view_transform = "Standard"
    scene.render.film_transparent = True
    width, height = hi[0] - lo[0], hi[2] - lo[2]
    scene.render.resolution_x, scene.render.resolution_y = 1024, int(1024 * height / width) // 4 * 4
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = width
    camera.location = ((lo[0] + hi[0]) / 2, lo[1] - 2, (lo[2] + hi[2]) / 2)
    camera.rotation_euler = (math.pi / 2, 0, 0)
    path = os.path.join(out, "T_HedgeLeaves.png")
    scene.render.filepath = path
    scene.render.image_settings.color_mode = "RGBA"
    bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(path)  # clear pixels take the leaves' mean colour, or every leaf gets a dark rim from the mips
    pixels = slim.numpy.empty(len(image.pixels), dtype=slim.numpy.float32)
    image.pixels.foreach_get(pixels)
    rgba = pixels.reshape(-1, 4)
    solid = rgba[:, 3] > 0.5
    rgba[:, :3] *= slim.numpy.array([0.5, 0.72, 0.36])  # the scan is a pale grey green; a watered hedge is not
    rgba[~solid, :3] = rgba[solid, :3].mean(axis=0)
    grid = rgba.reshape(image.size[1], image.size[0], 4)
    grid[:, :8] = [*(rgba[solid, :3].mean(axis=0) * 0.45), 1]  # shade inside the hedge, for the core
    image.pixels.foreach_set(rgba.reshape(-1))
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    return height / width


def hedge(name, length, depth, tall, cards, seed):
    out = os.path.join(slim.OUT, name)
    os.makedirs(out, exist_ok=True)
    aspect = photograph(out)
    reset()
    rng = random.Random(seed)
    verts, faces, uvs, normals = [], [], [], []

    def quad(corners, uv, normal):
        i = len(verts)
        verts.extend(corners)
        faces.append((i, i + 1, i + 2, i + 3))
        uvs.extend(uv)
        normals.extend(normal)

    hx, hy = length / 2, depth / 2
    core = 0.8  # a dark leafy core closes the gaps between the cards
    for nx, ny in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        t = mathutils.Vector((-ny, nx, 0))
        c = mathutils.Vector((nx * hx * 0.93, ny * hy * core, 0))
        half = t * (hy * core if nx else hx * 0.93)
        u = (0.002, 0.005)
        quad([c - half, c + half, c + half + mathutils.Vector((0, 0, tall * 0.88)), c - half + mathutils.Vector((0, 0, tall * 0.88))],
             [(u[0], 0.5), (u[1], 0.5), (u[1], 0.56), (u[0], 0.56)], [mathutils.Vector((nx, ny, 0.2)).normalized()] * 4)
    z = tall * 0.88
    quad([mathutils.Vector(p) for p in ((-hx * .93, -hy * core, z), (hx * .93, -hy * core, z), (hx * .93, hy * core, z), (-hx * .93, hy * core, z))],
         [(0.002, 0.5), (0.005, 0.5), (0.005, 0.56), (0.002, 0.56)], [mathutils.Vector((0, 0, 1))] * 4)
    areas = [("side", 1, length * tall), ("side", -1, length * tall), ("end", 1, depth * tall), ("end", -1, depth * tall), ("top", 1, length * depth * 1.3)]
    total = sum(a[2] for a in areas)
    for kind, s, area in areas:
        for _ in range(round(cards * area / total)):
            if kind == "side":
                at, n = mathutils.Vector((rng.uniform(-hx, hx), s * hy * rng.uniform(0.8, 0.95), rng.uniform(0.03, tall * 0.9))), mathutils.Vector((0, s, 0))
            elif kind == "end":
                at, n = mathutils.Vector((s * hx * rng.uniform(0.9, 0.97), rng.uniform(-hy, hy), rng.uniform(0.03, tall * 0.9))), mathutils.Vector((s, 0, 0))
            else:
                at, n = mathutils.Vector((rng.uniform(-hx, hx), rng.uniform(-hy, hy), tall * rng.uniform(0.82, 0.9))), mathutils.Vector((0, 0, 1))
            tilt = (n + mathutils.Vector((rng.uniform(-.5, .5), rng.uniform(-.5, .5), rng.uniform(-.2, .6)))).normalized()
            grows = mathutils.Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0 if kind == "top" else 1.6))
            side = grows.cross(tilt).normalized()
            up = tilt.cross(side).normalized()
            size = rng.uniform(0.13, 0.2)
            column = rng.randrange(4)
            w, h = size * 0.5, size * 4 * aspect * 0.5
            c = at + tilt * 0.02
            flip = rng.random() < 0.5
            u0, u1 = column / 4 + 0.01, (column + 1) / 4 - 0.01
            if flip:
                u0, u1 = u1, u0
            lit = (n * 0.8 + tilt * 0.35 + mathutils.Vector((0, 0, 0.25))).normalized()  # lit as the trimmed block, not card by card
            quad([c - side * w - up * h, c + side * w - up * h, c + side * w + up * h, c - side * w + up * h], [(u0, 0), (u1, 0), (u1, 1), (u0, 1)], [lit] * 4)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    layer = mesh.uv_layers.new(name="UVMap")
    for i, uv in enumerate(uvs):
        layer.data[i].uv = uv
    mesh.materials.append(bpy.data.materials.new("hedge_leaves"))
    mesh.normals_split_custom_set(normals)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.update()
    write(obj, name, [{"name": "hedge_leaves", "diff": "T_HedgeLeaves.png", "nor": "", "alpha": "T_HedgeLeaves.png", "glass": False}])


if __name__ == "__main__":
    for bed_name, bed_recipe in BEDS.items():
        bed(bed_name, bed_recipe)
    hedge("hedge_block", 1.2, 0.7, 0.75, 520, 20261216)
    hedge("window_green", 1.2, 0.4, 0.34, 170, 20261217)
