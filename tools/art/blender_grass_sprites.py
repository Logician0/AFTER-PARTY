"""Grass sprites from Poly Haven CC0 grass scans (D-140).

The scans (grass_medium_01, grass_medium_02) are modelled blades, too heavy to place by the million, so each chosen
clump is rendered from the side with a transparent background, evenly lit (white sky, no sun, Standard view) so the
texture carries albedo only. The sprite is cropped to the clump with the roots on the bottom edge, darkened a little
toward the roots (ambient occlusion), its colour bled into the transparent pixels (no dark fringes once mipmapped) and
written as a PNG for the terrain's grass billboards.

Run: Blender -b --factory-startup -P tools/art/blender_grass_sprites.py -- <polyhaven_grass dir> <out dir>
"""
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Vector

SRC, OUT = sys.argv[sys.argv.index("--") + 1:sys.argv.index("--") + 3]
# sprite name: (scan, clump object, or a list of clumps packed into a strip of turf)
# Turf: low clumps without seed heads, packed into a continuous carpet (the main lawn grass).
TURF = ["grass_medium_01_large_a_LOD0", "grass_medium_01_large_c_LOD0", "grass_medium_01_mid_c_LOD0",
        "grass_medium_01_small_a_LOD0", "grass_medium_01_small_b_LOD0", "grass_medium_01_large_b_LOD0"]
SPRITES = {
    "T_GrassScan_Turf": ("grass_medium_01", (TURF, 3)),
    "T_GrassScan_Turf2": ("grass_medium_01", (TURF, 11)),
    "T_GrassScan_Clump": ("grass_medium_01", "grass_medium_01_large_b_LOD0"),
    "T_GrassScan_Tall": ("grass_medium_02", "grass_medium_02_e"),
}
RES = 1024


def setup(scan):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, scan, scan + "_1k.gltf"))
    for m in bpy.data.materials:  # albedo only: no sky reflection on the blade edges
        bsdf = m.node_tree.nodes.get("Principled BSDF") if m.node_tree else None
        if bsdf:
            bsdf.inputs["Specular IOR Level"].default_value = 0.0
            bsdf.inputs["Roughness"].default_value = 1.0
            for link in list(bsdf.inputs["Roughness"].links) + list(bsdf.inputs["Metallic"].links):
                m.node_tree.links.remove(link)
            bsdf.inputs["Metallic"].default_value = 0.0
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x = sc.render.resolution_y = RES
    world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    sc.world = world
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def turf(names, seed):
    """Packs copies of small clumps side by side, overlapping, over 0.9 m: a strip of continuous low grass."""
    rng = random.Random(seed)
    copies = []
    x = 0.0
    while x < 1.0:
        src = bpy.data.objects[rng.choice(names)]
        o = src.copy()
        bpy.context.scene.collection.objects.link(o)
        o.location = (x, rng.uniform(-0.12, 0.12), 0)
        o.rotation_euler = (0, 0, rng.uniform(0, 6.283))
        o.scale = (rng.uniform(0.8, 1.15),) * 3
        copies.append(o)
        x += rng.uniform(0.06, 0.11)
    bpy.context.view_layer.update()
    return copies


def render(sc, cam, target, path):
    packed = isinstance(target, tuple)
    shown = turf(*target) if packed else [bpy.data.objects[target]]
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = o not in shown
    sc.render.resolution_y = RES // 2 if packed else RES
    pts = [o.matrix_world @ Vector(c) for o in shown for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    aspect = sc.render.resolution_x / sc.render.resolution_y
    size = max(hi.x - lo.x, (hi.z - lo.z) * aspect) * 1.04
    cam.data.ortho_scale = size
    cam.location = ((lo.x + hi.x) / 2, lo.y - 10, lo.z + size / aspect / 2)
    cam.rotation_euler = (1.5708, 0, 0)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def finish(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)  # bottom row first
    a = px[..., 3]
    rows, cols = np.where(a > 0.02)
    y0, y1, x0, x1 = rows.min(), rows.max() + 1, cols.min(), cols.max() + 1
    pad = 4
    x0, x1, y1 = max(0, x0 - pad), min(w, x1 + pad), min(h, y1 + pad)
    px = px[y0:y1, x0:x1].copy()  # roots on the bottom edge
    ch, cw = px.shape[:2]
    rgb, a = px[..., :3], px[..., 3:]
    rgb /= np.maximum(a, 1e-4)  # unpremultiply
    height = np.linspace(0, 1, ch)[:, None, None]
    rgb *= 0.72 + 0.28 * np.clip(height * 2.2, 0, 1)  # darker toward the roots
    # Bleed colour outward into empty pixels (a few passes of a neighbour average).
    filled = a[..., 0] > 0.02
    for _ in range(24):
        acc = np.zeros_like(rgb)
        cnt = np.zeros(filled.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            m = np.roll(filled, (dy, dx), (0, 1))
            acc += np.roll(rgb, (dy, dx), (0, 1)) * m[..., None]
            cnt += m
        grow = (~filled) & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]
        filled |= grow
    rgb[~filled] = rgb[filled].mean(axis=0)
    out = np.concatenate([np.clip(rgb, 0, 1), a], axis=2)
    res = bpy.data.images.new("out", cw, ch, alpha=True)
    res.pixels[:] = out.ravel()
    res.filepath_raw = path
    res.file_format = "PNG"
    res.save()
    print(f"[grass_sprites] {os.path.basename(path)} {cw} x {ch}")


def main():
    os.makedirs(OUT, exist_ok=True)
    for scan in sorted({s for s, _ in SPRITES.values()}):
        sc, cam = setup(scan)
        for name, (s, target) in SPRITES.items():
            if s == scan:
                path = os.path.join(OUT, name + ".png")
                render(sc, cam, target, path)
                finish(path)


main()
