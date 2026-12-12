#!/usr/bin/env python3
"""City ground and fence textures (DECISIONS D-152). Needs Pillow and numpy. Seeded, no download.

* city_paving: large concrete pavers in a running bond, made from the CC0 photo texture concrete_wall_008 (Poly Haven,
  already in the project) with painted joints, a tone per slab and a matching normal map. Tileable.
  2k for the terrain layer, 1k for building and park surfaces.
* T_ChainLink.png: diamond wire mesh, RGBA, tileable.
* T_SoftDot.png: soft round particle for the waterfall mist.
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
ART = os.path.join(ROOT, "Assets", "_Game", "Art", "World")
SRC = os.path.join(ART, "Buildings", "concrete_wall_008", "concrete_wall_008_diff_1k.jpg")
SRC_N = os.path.join(ART, "Buildings", "concrete_wall_008", "concrete_wall_008_nor_gl_1k.jpg")


def paving(size=2048, rows=8, cols=4):
    rng = np.random.default_rng(152)
    photo = np.asarray(Image.open(SRC).convert("RGB").resize((size, size), Image.LANCZOS), dtype=np.float32) / 255.0
    grey = photo.mean(axis=2, keepdims=True)
    detail = (photo * 0.35 + grey * 0.65) / grey.mean()  # keep the wear, drop most of the colour cast
    detail = np.clip(1.0 + (detail - 1.0) * 0.55, 0.8, 1.15)
    tone = np.ones((size, size, 1), np.float32)
    height = np.ones((size, size), np.float32)
    row_h, col_w, joint = size // rows, size // cols, size // 300
    ys, xs = np.mgrid[0:size, 0:size]
    for r in range(rows):
        shift = col_w // 2 if r % 2 else 0
        for c in range(cols):
            shade = 0.9 + rng.random() * 0.17
            warm = (rng.random() - 0.5) * 0.03
            x0, y0 = (c * col_w + shift) % size, r * row_h
            mask = (ys >= y0) & (ys < y0 + row_h) & (((xs - x0) % size) < col_w)
            tone[mask] = shade + warm
            inner_x, inner_y = (xs - x0) % size, ys - y0
            edge = np.minimum(np.minimum(inner_x, col_w - 1 - inner_x), np.minimum(inner_y, row_h - 1 - inner_y))
            height[mask] = np.clip(edge[mask] / (joint * 1.6), 0.0, 1.0)
    base = np.array([0.60, 0.585, 0.55], np.float32)
    colour = base * detail * tone * (0.45 + 0.55 * height[..., None])
    dirt = np.asarray(Image.fromarray((height * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(size / 170)), dtype=np.float32)[..., None] / 255.0
    colour *= 0.86 + 0.14 * dirt
    h = np.asarray(Image.fromarray((height * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.6)), dtype=np.float32) / 255.0
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 1.4
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 1.4
    photo_n = np.asarray(Image.open(SRC_N).convert("RGB").resize((size, size), Image.LANCZOS), dtype=np.float32) / 127.5 - 1.0
    n = np.dstack([photo_n[..., 0] - dx, photo_n[..., 1] + dy, np.ones_like(h)])  # OpenGL: green points up the image
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    diff = Image.fromarray((np.clip(colour, 0, 1) * 255).astype(np.uint8))
    nor = Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8))
    for folder, px, tag in (("Terrain", 2048, "2k"), ("Buildings", 1024, "1k")):
        out = os.path.join(ART, folder, "city_paving")
        os.makedirs(out, exist_ok=True)
        diff.resize((px, px), Image.LANCZOS).save(os.path.join(out, f"city_paving_diff_{tag}.jpg"), quality=92)
        nor.resize((px, px), Image.LANCZOS).save(os.path.join(out, f"city_paving_nor_gl_{tag}.jpg"), quality=94)


def chain_link(size=512, cells=4):
    big = size * 4
    img = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(img)
    cell, wire = big / cells, big // 64
    for k in range(-cells, cells * 2 + 1):
        d.line([(k * cell, 0), (k * cell + big, big)], fill=255, width=wire)
        d.line([(k * cell, 0), (k * cell - big, big)], fill=255, width=wire)
    alpha = img.resize((size, size), Image.LANCZOS)
    shade = np.asarray(alpha.filter(ImageFilter.GaussianBlur(2)), np.float32) / 255.0
    rgb = np.clip(95 + shade * 95, 0, 255).astype(np.uint8)
    out = os.path.join(ART, "Fences")
    os.makedirs(out, exist_ok=True)
    Image.merge("RGBA", [Image.fromarray(rgb)] * 3 + [alpha]).save(os.path.join(out, "T_ChainLink.png"))


def soft_dot(size=128):
    y, x = np.mgrid[0:size, 0:size]
    r = np.hypot(x - (size - 1) / 2, y - (size - 1) / 2) / (size / 2)
    a = np.clip(1 - r, 0, 1) ** 1.7
    white = np.full((size, size), 255, np.uint8)
    out = os.path.join(ART, "Water")
    Image.merge("RGBA", [Image.fromarray(white)] * 3 + [Image.fromarray((a * 255).astype(np.uint8))]).save(os.path.join(out, "T_SoftDot.png"))


if __name__ == "__main__":
    paving()
    chain_link()
    soft_dot()
