#!/usr/bin/env python3
"""Prepare island textures for Unity (DECISIONS D-123). Needs Pillow; run tools/fetch_assets.py first.

* Terrain maps (Poly Haven, 2k diffuse and normal): copied to Assets/_Game/Art/World/Terrain/<id>/.
* Building maps (Poly Haven, 1k diffuse and normal): copied to Assets/_Game/Art/World/Buildings/<id>/.
* Plant maps: colour and alpha merged into one RGBA PNG (Unity cut-out), normals copied, to .../Nature/<id>/.
* Rock maps: colour and normal copied to .../Nature/<id>/.
* Painted by this script, seeded (no source asset): T_PalmFrond.png (one coconut palm frond: rachis and
  leaflets) and T_JungleLeaves.png (a cluster of broad tropical leaves), both RGBA, to .../Nature/Generated/.
* Grass (ambientCG Foliage001): its single blades composited into one dense tuft, .../Terrain/Foliage001/T_Grass.png.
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
           "mossy_rock", "red_laterite_soil_stones", "asphalt_02", "palm_tree_bark"]
PLANTS = ["fern_02", "calathea_orbifolia_01", "anthurium_botany_01"]
OPAQUE = ["pachira_aquatica_01", "rock_07", "stone_01", "boulder_01", "rock_face_01", "rock_face_02"]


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


MANSION = ["velour_velvet", "laminate_floor_02", "american_walnut_veneer", "leather_white"]  # modern wake-up room (D-132)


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


def palm_frond(size=(1024, 256), seed=7):
    """Frond along x (base at left), leaflets angled toward the tip on both sides of the rachis."""
    rnd = random.Random(seed)
    w, h = size
    img = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    mid = h / 2
    count = 64
    for i in range(count):
        t = (i + 0.5) / count
        x0 = 30 + t * (w - 60)
        length = h * 0.48 * math.sin(math.pi * min(1.0, 0.15 + t * 0.95)) * (0.85 + 0.15 * rnd.random())
        for side in (-1, 1):
            angle = math.radians(38 + 10 * rnd.random())
            x1 = x0 + math.cos(angle) * length
            y1 = mid + side * math.sin(angle) * length
            base = lerp((52, 92, 28), (88, 128, 40), rnd.random())
            tip = lerp(base, (150, 150, 60), 0.35 + 0.3 * t)
            width = 5 + 3 * (1 - abs(t - 0.45))
            steps = 10
            for s in range(steps):  # tapered leaflet as a chain of quads, darker midrib
                a0, a1 = s / steps, (s + 1) / steps
                p0 = (x0 + (x1 - x0) * a0, mid + (y1 - mid) * a0)
                p1 = (x0 + (x1 - x0) * a1, mid + (y1 - mid) * a1)
                wid0, wid1 = width * (1 - a0 * 0.9), width * (1 - a1 * 0.9)
                nx, ny = -(p1[1] - p0[1]), p1[0] - p0[0]
                n = math.hypot(nx, ny) or 1
                nx, ny = nx / n, ny / n
                quad = [(p0[0] + nx * wid0, p0[1] + ny * wid0), (p1[0] + nx * wid1, p1[1] + ny * wid1),
                        (p1[0] - nx * wid1, p1[1] - ny * wid1), (p0[0] - nx * wid0, p0[1] - ny * wid0)]
                d.polygon(quad, fill=lerp(base, tip, a1) + (255,))
            d.line([(x0, mid), (x1, y1)], fill=lerp(base, (40, 60, 20), 0.5) + (255,), width=1)
    d.line([(0, mid), (w - 10, mid)], fill=(120, 110, 60, 255), width=7)  # rachis
    return img.filter(ImageFilter.SMOOTH)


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


def grass(seed=5):
    """Grass tuft from ambientCG Foliage001's single blades (D-129): narrow blades rooted along the bottom, bunched
    toward the middle so the card has no straight edges, mixed heights, a few dry straw tips, darker roots."""
    src = os.path.join(SRC, "ambientcg", "Foliage001")
    atlas = Image.open(os.path.join(src, "Foliage001_2K-PNG_Color.png")).convert("RGB")
    atlas.putalpha(Image.open(os.path.join(src, "Foliage001_2K-PNG_Opacity.png")).convert("L"))
    w, h = atlas.size
    blades = []
    for k in range(8):  # columns of the atlas; the ninth (a dry curl) reads as noise
        crop = atlas.crop((k * w // 9, 0, (k + 1) * w // 9, h))
        box = crop.getchannel("A").getbbox()
        if box:
            blades.append(crop.crop(box))
    rnd = random.Random(seed)
    size = 512
    tuft = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    for _ in range(92):
        blade = rnd.choice(blades)
        x = min(0.94, max(0.06, rnd.gauss(0.5, 0.17)))
        edge = 1 - abs(x - 0.5) * 1.6  # shorter toward the card's sides
        scale = rnd.uniform(0.35, 1.0) * max(0.3, edge) * size / blade.height
        blade = blade.resize((max(1, int(blade.width * scale * rnd.uniform(0.55, 0.85))), max(1, int(blade.height * scale))), Image.LANCZOS)
        if rnd.random() < 0.22:  # dry tip: straw toward the top
            px = blade.load()
            for y in range(blade.height):
                t = max(0.0, 1 - y / (blade.height * 0.55))
                for bx in range(blade.width):
                    r, g, b, a = px[bx, y]
                    if a:
                        px[bx, y] = (int(r + (200 - r) * t * 0.8), int(g + (180 - g) * t * 0.6), int(b + (95 - b) * t * 0.8), a)
        blade = blade.rotate(rnd.uniform(-20, 20), resample=Image.BICUBIC, expand=True)
        tuft.alpha_composite(blade, (max(0, min(size - blade.width, int(x * size - blade.width / 2))), size - blade.height))
    # Darken toward the roots so tufts sit in the ground.
    px = tuft.load()
    for y in range(size):
        f = 0.72 + 0.28 * (1 - y / size) ** 0.6
        for x in range(size):
            r, g, b, a = px[x, y]
            if a:
                px[x, y] = (int(r * f), int(g * f), int(b * f), a)
    out = os.path.join(ART, "Terrain", "Foliage001")
    os.makedirs(out, exist_ok=True)
    tuft.save(os.path.join(out, "T_Grass.png"))


if __name__ == "__main__":
    terrain()
    buildings()
    sky()
    mansion()
    plants()
    grass()
    gen = os.path.join(ART, "Nature", "Generated")
    os.makedirs(gen, exist_ok=True)
    palm_frond().save(os.path.join(gen, "T_PalmFrond.png"))
    jungle_leaves().save(os.path.join(gen, "T_JungleLeaves.png"))
    print("done")
