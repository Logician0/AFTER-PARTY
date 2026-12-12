"""Cut single grass blades out of a photographed atlas and lay them straight, side by side (DECISIONS D-155).

Source: Poly Haven "Grass Medium 02" (CC0), diffuse at 4k, black background. Each blade is followed row by row and
stretched to a full column, root at the bottom. Every column is divided by its own mean colour, so 0.5 means "as the
material says": Game/Grass multiplies its colours by the photographed veins, edges and stains.
Columns 0 to 4 are green blades, 5 to 7 dry ones.
Usage: python3 tools/art/paint_blades.py
"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads", "polyhaven_grass", "grass_medium_02", "textures", "grass_medium_02_diff_4k.jpg")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Terrain", "Grass", "T_Blades.png")
W, H, GREEN, DRY = 64, 1024, 5, 3

image = np.asarray(Image.open(SRC).convert("RGB")).astype(np.float32) / 255
size = image.shape[0]
labels, count = ndimage.label(ndimage.binary_opening(image.max(2) > 0.12, iterations=2))
green, dry = [], []
for k, box in enumerate(ndimage.find_objects(labels), 1):
    tall, wide = box[0].stop - box[0].start, box[1].stop - box[1].start
    if tall < size * 0.22 or wide > tall * 0.6:
        continue
    part, colour = labels[box] == k, image[box]
    rows = []
    for y in range(tall):
        xs = np.flatnonzero(part[y])
        if len(xs) < 14:
            continue
        runs = np.split(xs, np.flatnonzero(np.diff(xs) > 1) + 1)
        run = max(runs, key=len)
        if len(run) < 14:
            continue
        at = np.linspace(run[0] + len(run) * 0.08, run[-1] - len(run) * 0.08, W)
        rows.append(np.stack([np.interp(at, np.arange(wide), colour[y, :, c]) for c in range(3)], -1))
    if len(rows) < size * 0.15:
        continue
    strip = np.array(rows)[len(rows) // 9:-len(rows) // 25]  # the withered tip and the cut foot stretch badly
    strip = strip[np.linspace(0, len(strip) - 1, H).astype(int)]
    mean = strip.reshape(-1, 3).mean(0)
    print(f"blade {k}: {tall} px tall, {len(rows)} rows, mean {np.round(mean, 2)}")
    (green if mean[1] > mean[0] * 0.95 else dry).append((len(rows), strip / mean * 0.5))
for group in (green, dry):
    group.sort(key=lambda b: -b[0])
columns = [green[i % len(green)][1] for i in range(GREEN)] + [dry[i % len(dry)][1] for i in range(DRY)]
atlas = np.clip(np.concatenate(columns, 1), 0.22, 1)  # splits in the old blades stay soft
Image.fromarray((atlas * 255).astype(np.uint8)).save(OUT)
print(f"{len(green)} green, {len(dry)} dry blades ->", os.path.relpath(OUT, ROOT))
