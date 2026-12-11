"""Crown Mansion textures (D-131, D-132): canvases and a rug for the wake-up room.

* T_Art_ColourField.jpg, T_Art_Arcs.jpg: contemporary abstract canvases. Generated.
* T_WoolRug.jpg: greige wool rug with a tonal grid and border. Generated.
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


def grain(h, w, rng, amount):
    """Canvas weave and fine noise, centred on 1."""
    y, x = np.mgrid[0:h, 0:w]
    weave = 0.5 + 0.25 * (np.sin(x * 1.9) + np.sin(y * 1.9))
    return 1 + amount * (weave - 0.5) + amount * 0.8 * (rng.random((h, w)) - 0.5)


def smooth_noise(h, w, rng, cells):
    small = Image.fromarray((rng.random((cells, max(2, cells * w // h))) * 255).astype(np.uint8))
    return np.asarray(small.resize((w, h), Image.BICUBIC), dtype=np.float32) / 255


def colour_field(w, h, seed, bands):
    """Soft stacked colour fields with feathered, brushy edges (contemporary abstract)."""
    rng = np.random.default_rng(seed)
    img = np.zeros((h, w, 3), np.float32)
    y = np.linspace(0, 1, h)[:, None]
    edge = (smooth_noise(h, w, rng, 18) - 0.5) * 0.05
    base = np.array(bands[0][1], np.float32) / 255
    img[:] = base
    for top, colour in bands[1:]:
        mask = np.clip((y + edge - top) / 0.025, 0, 1)[..., None]
        tone = np.array(colour, np.float32) / 255
        streak = (smooth_noise(h, w, rng, 6)[..., None] - 0.5) * 0.12
        img = img * (1 - mask) + (tone * (1 + streak)) * mask
    strokes = Image.fromarray((rng.random((h // 6, w)) * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)
    img *= (0.95 + 0.1 * np.asarray(strokes, np.float32)[..., None] / 255)
    img *= grain(h, w, rng, 0.06)[..., None]
    return Image.fromarray(np.clip(img * 255, 0, 255).astype(np.uint8))


def arcs(w, h, seed):
    """Warm mid-century composition: overlapping discs and arches on a chalk ground, one fine charcoal line."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    img = np.ones((h, w, 3), np.float32) * np.array([0.93, 0.9, 0.84])
    shapes = [((0.34, 0.62), 0.27, (0.76, 0.44, 0.3)), ((0.62, 0.42), 0.2, (0.85, 0.74, 0.55)),
              ((0.58, 0.78), 0.16, (0.55, 0.6, 0.5)), ((0.3, 0.3), 0.08, (0.18, 0.2, 0.22))]
    for (cx, cy), r, colour in shapes:
        d = np.sqrt((xx / w - cx) ** 2 + ((yy / h - cy) * h / w) ** 2)
        mask = np.clip((r - d) * w / 2.5, 0, 1)[..., None]
        tone = np.array(colour, np.float32) * (1 + (smooth_noise(h, w, rng, 8)[..., None] - 0.5) * 0.12)
        img = img * (1 - mask * 0.92) + tone * mask * 0.92
    # an arch outline
    d = np.sqrt((xx / w - 0.5) ** 2 + ((yy / h - 0.55) * h / w) ** 2)
    line = (np.abs(d - 0.33) < 0.0035) & (yy / h < 0.55)
    img[line] = img[line] * 0.2 + np.array([0.12, 0.12, 0.13]) * 0.8
    img *= grain(h, w, rng, 0.05)[..., None]
    return Image.fromarray(np.clip(img * 255, 0, 255).astype(np.uint8))


def wool_rug(w=1024, h=768, seed=21):
    """Hand tufted wool: greige heather, a quiet tonal grid and a darker border band."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    base = np.array([0.66, 0.62, 0.56])
    heather = 1 + (rng.random((h, w)) - 0.5) * 0.12 + (smooth_noise(h, w, rng, 30) - 0.5) * 0.08
    grid = ((np.abs(((xx / w * 6) % 1) - 0.5) < 0.012) | (np.abs(((yy / h * 4.5) % 1) - 0.5) < 0.016)) * -0.06
    border = (np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy)) < 0.05 * w)
    band = (np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy)) < 0.065 * w) & ~border
    tone = np.where(border[..., None], base * 0.8, np.where(band[..., None], base * 1.04, base))
    img = tone * (heather + grid)[..., None]
    return Image.fromarray(np.clip(img * 255, 0, 255).astype(np.uint8))


def main():
    os.makedirs(OUT, exist_ok=True)
    # Modern wake-up room (D-132): two contemporary canvases and a wool rug.
    colour_field(1536, 1024, 3, [(0, (196, 160, 118)), (0.42, (176, 104, 72)), (0.7, (64, 78, 82))]).save(
        os.path.join(OUT, "T_Art_ColourField.jpg"), quality=92)
    arcs(768, 1024, 9).save(os.path.join(OUT, "T_Art_Arcs.jpg"), quality=92)
    wool_rug().save(os.path.join(OUT, "T_WoolRug.jpg"), quality=90)
    for frame, (scene, start, aspect) in CANVASES.items():
        painting = oil_painting(os.path.join(THUMBS, scene + ".png"), start, aspect)
        painting.save(os.path.join(INTERIOR, frame, f"{frame}_artwork_diff_1k.jpg"), quality=92)
        painting.save(os.path.join(OUT, f"T_Painting_{scene}.jpg"), quality=85)  # preview copy for docs
    print("mansion textures done")


if __name__ == "__main__":
    main()
