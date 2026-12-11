"""Crown Mansion textures (D-131): a Persian rug and oil painting canvases for the bedroom.

* T_Damask.png: tileable green and gold damask wallpaper. Generated.
* T_PersianRug.png: deep red field, ivory and navy medallion, lattice of small motifs, layered borders. Generated.
* The two Poly Haven picture frames ship with blank, smeared canvases; their artwork maps are replaced with oil
  painting renderings of CC0 Poly Haven landscape panoramas (the preview band of each HDRI's thumbnail).
Deterministic. Run after blender_slim_interiors.py:  python3 tools/art/paint_mansion.py
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageEnhance, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
THUMBS = os.path.join(ROOT, "SourceArt", "Downloads", "polyhaven_thumbs")
INTERIOR = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Interior")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Mansion")

# frame id -> (landscape, horizontal window start 0..1, aspect w/h)
CANVASES = {
    "hanging_picture_frame_02": ("autumn_hill_view", 0.05, 1.5),
    "hanging_picture_frame_03": ("blau_river", 0.12, 0.78),
}


def oil_painting(path, start, aspect, size=1024):
    band = Image.open(path).convert("RGB")
    w, h = band.size
    band = band.crop((0, 0, w, int(h * 0.62)))  # panorama band above the material spheres
    bh = band.height
    cw = min(w, int(bh * aspect))
    x0 = int((w - cw) * start)
    img = band.crop((x0, 0, x0 + cw, bh)).resize((size, size), Image.LANCZOS)
    for _ in range(3):
        img = img.filter(ImageFilter.ModeFilter(7))  # flat paint dabs
    img = img.filter(ImageFilter.SMOOTH_MORE)
    img = ImageEnhance.Color(img).enhance(1.25)
    a = np.asarray(img, np.float32) / 255
    a = a * np.array([1.04, 0.97, 0.82]) + np.array([0.03, 0.02, 0.0])  # aged varnish
    rng = np.random.default_rng(3)
    weave = (np.sin(np.arange(size) * 2.1)[None, :] * np.sin(np.arange(size) * 2.3)[:, None]) * 0.025
    strokes = np.asarray(Image.fromarray((rng.random((size // 4, size // 4)) * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
                         .filter(ImageFilter.GaussianBlur(1)), np.float32) / 255 - 0.5
    a = a + weave[..., None] + strokes[..., None] * 0.05
    yy, xx = np.mgrid[0:size, 0:size] / size - 0.5
    a *= (1 - 0.35 * (xx ** 2 + yy ** 2))[..., None]  # darker edges, old master look
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))


def persian_rug(w=2048, h=1408, seed=11):
    rng = random.Random(seed)
    red, navy, ivory, gold, green = (122, 20, 26), (24, 32, 62), (226, 212, 180), (196, 146, 60), (40, 70, 58)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = (xx - w / 2) / (w / 2), (yy - h / 2) / (h / 2)
    img = np.zeros((h, w, 3), np.float32)
    img[:] = red
    # field lattice of small diamonds and dots
    lx, ly = (xx % 64) - 32, (yy % 64) - 32
    diamond = (np.abs(lx) + np.abs(ly)) < 9
    img[diamond] = navy
    img[(np.abs(lx) + np.abs(ly) < 4)] = gold
    img[((np.abs(lx) == 31) | (np.abs(ly) == 31)) & ((xx + yy) % 6 < 3)] = (150, 40, 40)
    # central medallion: lobed star with rings
    r = np.hypot(u * 1.45, v)
    ang = np.arctan2(v, u * 1.45)
    lobe = 0.42 + 0.06 * np.cos(ang * 12) + 0.03 * np.cos(ang * 24)
    img[r < lobe + 0.03] = ivory
    img[r < lobe] = navy
    img[(r < lobe * 0.72) & (np.cos(ang * 16) > 0.2)] = red
    img[r < 0.2 + 0.02 * np.cos(ang * 8)] = ivory
    img[r < 0.12] = gold
    img[r < 0.05] = navy
    # spandrels in the corners
    for cx, cy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        rc = np.hypot((u - cx * 0.86) * 1.45, v - cy * 0.82)
        img[(rc < 0.34) & (np.abs(u) < 0.86) & (np.abs(v) < 0.82)] = navy
        img[(rc < 0.3) & (rc > 0.26) & (np.abs(u) < 0.86) & (np.abs(v) < 0.82)] = gold
    # borders: guard stripes and a main band with a running motif
    edge = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    img[edge < 150] = navy
    run = ((np.where(np.minimum(xx, w - 1 - xx) < np.minimum(yy, h - 1 - yy), yy, xx)) % 90) - 45
    img[(edge >= 40) & (edge < 110) & (np.abs(run) + np.abs(edge - 75) < 26)] = ivory
    img[(edge >= 40) & (edge < 110) & (np.abs(run) + np.abs(edge - 75) < 12)] = red
    for e0, col in ((0, (70, 14, 18)), (28, ivory), (34, green), (116, gold), (124, ivory), (130, green), (150, ivory)):
        img[(edge >= e0) & (edge < e0 + 6)] = col
    img[edge < 22] = (88, 16, 20)
    # wool: knot grain, abrash (dye bands), wear
    grain = np.asarray(Image.fromarray((np.random.default_rng(seed).random((h // 2, w // 2)) * 255).astype(np.uint8)).resize((w, h)), np.float32) / 255
    abrash = 1 + 0.06 * np.sin(yy / h * 9 + rng.random() * 6)[..., None]
    wear = np.asarray(Image.fromarray((np.random.default_rng(seed + 1).random((12, 16)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255
    img = img * abrash * (0.86 + 0.22 * grain[..., None]) * (0.82 + 0.25 * wear[..., None])
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))


def damask(size=1024, seed=5):
    """Tileable damask wallpaper: deep green ground, muted gold ogee lattice and mirrored medallions."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / size
    ground = np.array([22, 52, 40], np.float32)
    gold = np.array([150, 120, 62], np.float32)
    motif = np.zeros((size, size), bool)
    for cx, cy in ((0.5, 0.5), (0, 0), (1, 0), (0, 1), (1, 1)):  # centre and corners (tile repeats)
        u, v = (xx - cx) * 1.6, yy - cy
        r, ang = np.hypot(u, v), np.arctan2(v, np.abs(u))  # mirrored left/right
        petals = r < 0.16 * (1 + 0.45 * np.cos(5 * ang)) + 0.02 * np.cos(11 * ang)
        hole = r < 0.06 * (1 + 0.3 * np.cos(4 * ang))
        motif |= petals & ~hole
        motif |= (np.abs(r - 0.2) < 0.008) & (np.cos(ang * 9) > 0)
    ogee = np.abs((yy + 0.25) % 0.5 - 0.25 - 0.13 * np.sin(2 * np.pi * xx * 2) * np.sign(np.sin(2 * np.pi * yy))) < 0.006
    motif |= ogee & (np.abs(((xx * 4) % 1) - 0.5) > 0.12)
    img = np.where(motif[..., None], gold, ground)
    rng = np.random.default_rng(seed)
    paper = np.asarray(Image.fromarray((rng.random((size // 8, size // 8)) * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC), np.float32) / 255
    fibre = rng.random((size, size)).astype(np.float32)
    img = img * (0.9 + 0.12 * paper[..., None]) * (0.95 + 0.07 * fibre[..., None])
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).filter(ImageFilter.SMOOTH)


def main():
    os.makedirs(OUT, exist_ok=True)
    persian_rug().save(os.path.join(OUT, "T_PersianRug.png"))
    damask().save(os.path.join(OUT, "T_Damask.png"))
    for frame, (scene, start, aspect) in CANVASES.items():
        painting = oil_painting(os.path.join(THUMBS, scene + ".png"), start, aspect)
        painting.save(os.path.join(INTERIOR, frame, f"{frame}_artwork_diff_1k.jpg"), quality=92)
        painting.save(os.path.join(OUT, f"T_Painting_{scene}.jpg"), quality=85)  # preview copy for docs
    print("mansion textures done")


if __name__ == "__main__":
    main()
