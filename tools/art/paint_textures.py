#!/usr/bin/env python3
"""Prepare island textures for Unity (DECISIONS D-123). Needs Pillow; run tools/fetch_assets.py first.

* Terrain maps (Poly Haven, 2k diffuse and normal): copied to Assets/_Game/Art/World/Terrain/<id>/.
* Building maps (Poly Haven, 1k diffuse and normal): copied to Assets/_Game/Art/World/Buildings/<id>/.
* Plant maps: colour and alpha merged into one RGBA PNG (Unity cut-out), normals copied, to .../Nature/<id>/.
* Rock maps: colour and normal copied to .../Nature/<id>/.
* Painted by this script, seeded (no source asset): T_JungleLeaves.png (a cluster of broad tropical leaves, RGBA,
  for the mangroves) to .../Nature/Generated/.
Palms and grass now come from scanned and modelled sources (D-139, D-140), not from this script.
"""
import math
import os
import random
import shutil

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads")
ART = os.path.join(ROOT, "Assets", "_Game", "Art", "World")

TERRAIN = ["coast_sand_01", "damp_beach_sand", "leafy_grass", "forest_leaves_04", "brown_mud_leaves_01",
           "mossy_rock", "red_laterite_soil_stones", "asphalt_02", "palm_tree_bark", "forrest_ground_01", "grass_path_3"]
PLANTS = ["fern_02", "calathea_orbifolia_01", "anthurium_botany_01", "dandelion_01", "weed_plant_02", "shrub_sorrel_01", "flower_gazania", "nettle_plant"]
OPAQUE = ["pachira_aquatica_01", "rock_07", "stone_01", "boulder_01", "rock_face_01", "rock_face_02", "periwinkle_plant"]


def copy(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if not os.path.exists(dst) or os.path.getmtime(src) > os.path.getmtime(dst):
        shutil.copyfile(src, dst)


def terrain():
    for t in TERRAIN:
        for kind in ("diff", "nor_gl"):
            name = f"{t}_{kind}_2k.jpg"
            copy(os.path.join(SRC, "polyhaven", t, name), os.path.join(ART, "Terrain", t, name))


def plants():
    for p in PLANTS:
        tex = os.path.join(SRC, "polyhaven", p, "textures")
        colour = Image.open(os.path.join(tex, f"{p}_diff_1k.jpg")).convert("RGB")
        alpha = Image.open(os.path.join(tex, f"{p}_alpha_1k.png")).convert("L").resize(colour.size)
        out = os.path.join(ART, "Nature", p)
        os.makedirs(out, exist_ok=True)
        rgba = colour.copy()
        rgba.putalpha(alpha)
        rgba.save(os.path.join(out, f"{p}_diff_alpha_1k.png"))
        copy(os.path.join(tex, f"{p}_nor_gl_1k.jpg"), os.path.join(out, f"{p}_nor_gl_1k.jpg"))
    for p in OPAQUE:
        tex = os.path.join(SRC, "polyhaven", p, "textures")
        for name in os.listdir(tex):
            if ("_diff_" in name or "_nor_gl_" in name) and name.endswith(".jpg"):
                copy(os.path.join(tex, name), os.path.join(ART, "Nature", p, name))


BUILDINGS = ["white_stucco", "painted_plaster_wall", "red_plaster_weathered", "concrete_wall_008", "corrugated_iron_02",
             "rusty_corrugated_iron", "clay_roof_tiles", "grey_roof_tiles", "distressed_painted_planks", "brown_planks_05",
             "rusty_metal_02",
             # interior floors and walls (D-128)
             "laminate_floor_02", "floor_tiles_06", "wood_floor_worn", "worn_concrete_floor", "old_linoleum_flooring_01",
             "white_plaster_02"]


def buildings():
    for t in BUILDINGS:
        for kind in ("diff", "nor_gl"):
            name = f"{t}_{kind}_1k.jpg"
            copy(os.path.join(SRC, "polyhaven", t, name), os.path.join(ART, "Buildings", t, name))


MANSION = ["velour_velvet", "laminate_floor_02", "american_walnut_veneer"]  # modern wake-up room (D-132)


def mansion():
    """Crown Mansion finishes at 2k (D-132): seen up close in the wake-up room."""
    for t in MANSION:
        for kind in ("diff", "nor_gl"):
            name = f"{t}_{kind}_2k.jpg"
            copy(os.path.join(SRC, "polyhaven", t, name), os.path.join(ART, "Buildings", t, name))


SKY = "kloofendal_48d_partly_cloudy_puresky"


def sky():
    """The HDRI sky (D-129) as is: Unity imports the .hdr and the world builder makes it the skybox."""
    name = f"{SKY}_4k.hdr"
    copy(os.path.join(SRC, "polyhaven", SKY, name), os.path.join(ART, "Sky", name))


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def jungle_leaves(size=512, seed=11):
    """Overlapping broad, glossy tropical leaves with midribs; transparent gaps between them."""
    rnd = random.Random(seed)
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for _ in range(92):
        cx, cy = rnd.uniform(0.15, 0.85) * size, rnd.uniform(0.15, 0.85) * size
        length, width = rnd.uniform(0.18, 0.3) * size, rnd.uniform(0.07, 0.11) * size
        angle = rnd.uniform(0, math.tau)
        colour = lerp((30, 70, 22), (78, 120, 36), rnd.random())
        pts = []
        for k in range(24):  # leaf outline: pointed ellipse
            u = k / 23
            r = math.sin(math.pi * u) ** 0.8 * width
            pts.append((u * length, r))
        pts += [(x, -y) for x, y in reversed(pts)]
        ca, sa = math.cos(angle), math.sin(angle)
        poly = [(cx + x * ca - y * sa, cy + x * sa + y * ca) for x, y in pts]
        d.polygon(poly, fill=colour + (255,))
        d.line([(cx, cy), (cx + length * ca, cy + length * sa)], fill=lerp(colour, (150, 170, 90), 0.4) + (255,), width=2)
    return img.filter(ImageFilter.SMOOTH)


if __name__ == "__main__":
    terrain()
    buildings()
    sky()
    mansion()
    plants()
    gen = os.path.join(ART, "Nature", "Generated")
    os.makedirs(gen, exist_ok=True)
    jungle_leaves().save(os.path.join(gen, "T_JungleLeaves.png"))
    print("done")
