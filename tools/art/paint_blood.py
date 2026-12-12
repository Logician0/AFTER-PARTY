#!/usr/bin/env python3
"""Paints the blood that has seeped under the bedroom door (D-153): a pool thickest at the door with drag streaks.

Writes Assets/_Game/Art/World/Hardware/T_BloodPool.png (RGBA, the door edge at the bottom of the image). Seeded.
"""
import os
import numpy as np
from PIL import Image, ImageFilter

N = 1024
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "World", "Hardware", "T_BloodPool.png")
rng = np.random.default_rng(20261212)


def noise(cells):
    small = Image.fromarray((rng.random((cells, cells)) * 255).astype("uint8"))
    return np.asarray(small.resize((N, N), Image.BICUBIC), dtype=float) / 255


x = np.linspace(-1, 1, N)[None, :].repeat(N, 0)
y = np.linspace(1, 0, N)[:, None].repeat(N, 1)  # 0 at the door
wobble = 0.5 * noise(6) + 0.3 * noise(14) + 0.2 * noise(40)
reach = (0.62 + 0.5 * (wobble - 0.5)) * np.clip(1 - (np.abs(x + 0.08) / (0.8 + 0.3 * (wobble - 0.5))) ** 2.6, 0, 1)
depth = reach - y
for _ in range(26):  # drops thrown further out
    cx, cy, r = rng.uniform(-0.85, 0.85), rng.uniform(0.35, 0.95), rng.uniform(0.006, 0.026)
    depth = np.maximum(depth, (r - np.hypot(x - cx, (y - cy) * 1.0)) * 2.5)
alpha = np.clip(depth / 0.02, 0, 1)
thick = np.clip(depth / 0.3, 0, 1)
streak = np.clip(noise(90).mean(0)[None, :] * 0.4 + noise(60) * 0.6, 0, 1)
tone = 0.75 + 0.35 * streak - 0.45 * thick
rgb = np.stack([0.36 * tone, 0.018 * tone, 0.014 * tone], -1)
edge = np.clip(1 - np.abs(depth - 0.012) / 0.012, 0, 1)[..., None]
rgb = rgb * (1 - 0.35 * edge)  # the dried rim is darker
rgba = np.dstack([np.clip(rgb ** (1 / 1.6), 0, 1), alpha * (0.82 + 0.16 * thick)])
Image.fromarray((rgba * 255).astype("uint8"), "RGBA").filter(ImageFilter.GaussianBlur(0.8)).save(OUT)
print("wrote", os.path.abspath(OUT))
