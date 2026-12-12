#!/usr/bin/env python3
"""Textures of the snow mountain (D-154). Run after tools/fetch_assets.py and blender_fir_boughs.py.

Copies the Poly Haven CC0 snow ground and writes, derived from CC0 sources or painted from nothing (seeded):
alpine_rock: rock_face_03 turned to cold grey granite with darker cracks; T_Snowflakes.png: soft flakes, 2 x 2;
T_FrostEdge.png: ice crystals growing in from the edges of the screen.
"""
import math
import os
import random
import shutil

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
SRC = os.path.join(ROOT, "SourceArt", "Downloads", "polyhaven")
TERRAIN = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Terrain")
SNOW = os.path.join(ROOT, "Assets", "_Game", "Art", "World", "Snow")
os.makedirs(SNOW, exist_ok=True)

for t in ("snow_02", "snow_03"):
    os.makedirs(os.path.join(TERRAIN, t), exist_ok=True)
    for k in ("diff", "nor_gl"):
        shutil.copyfile(os.path.join(SRC, t, f"{t}_{k}_2k.jpg"), os.path.join(TERRAIN, t, f"{t}_{k}_2k.jpg"))

out = os.path.join(TERRAIN, "alpine_rock")
os.makedirs(out, exist_ok=True)
a = np.asarray(Image.open(os.path.join(SRC, "rock_face_03", "rock_face_03_diff_2k.jpg")).convert("RGB"), dtype=float) / 255
grey = a @ np.array([0.3, 0.55, 0.15])
grey = (grey - grey.mean()) * 1.3 + 0.50
rock = np.clip(grey[..., None] * np.array([0.97, 1.0, 1.05]) * 0.86 + (a - a.mean((0, 1))) * 0.14, 0.03, 0.9)
Image.fromarray((rock * 255).astype("uint8")).save(os.path.join(out, "alpine_rock_diff_2k.jpg"), quality=92)
shutil.copyfile(os.path.join(SRC, "rock_face_03", "rock_face_03_nor_gl_2k.jpg"), os.path.join(out, "alpine_rock_nor_gl_2k.jpg"))

# Flakes: two soft clumps, two six armed crystals.
S = 512
flakes = Image.new("L", (S * 2, S * 2))
rng = random.Random(154)
for q in range(4):
    im = Image.new("L", (S, S))
    d = ImageDraw.Draw(im)
    if q < 2:
        for _ in range(26):
            r, t, s = rng.uniform(0, 110), rng.uniform(0, 6.283), rng.uniform(22, 70)
            x, y = S / 2 + r * math.cos(t), S / 2 + r * math.sin(t)
            d.ellipse((x - s, y - s, x + s, y + s), fill=rng.randint(150, 255))
        im = im.filter(ImageFilter.GaussianBlur(26))
    else:
        arms = [(rng.uniform(0.3, 0.85), rng.uniform(0.2, 0.42)) for _ in range(5)]
        for k in range(6):
            t = k * math.pi / 3
            def P(r, o=0.0):
                return (S / 2 + 210 * (r * math.cos(t) - o * math.sin(t)), S / 2 + 210 * (r * math.sin(t) + o * math.cos(t)))
            d.line((P(0), P(1)), fill=255, width=16)
            for at, long in arms:
                for s in (-1, 1):
                    d.line((P(at), P(at + long * 0.5, s * long * 0.8)), fill=235, width=11)
        im = im.filter(ImageFilter.GaussianBlur(7))
    flakes.paste(im, (q % 2 * S, q // 2 * S))
white = Image.new("L", flakes.size, 255)
Image.merge("RGBA", (white, white, white, flakes)).resize((512, 512), Image.LANCZOS).save(os.path.join(SNOW, "T_Snowflakes.png"))

# Frost: needles branch inwards from the border.
W, H = 1920, 1080
ice = Image.new("L", (W, H))
d = ImageDraw.Draw(ice)


def grow(x, y, t, length, width, depth):
    steps = int(length / 9)
    for i in range(steps):
        nx, ny = x + 9 * math.cos(t), y + 9 * math.sin(t)
        d.line((x, y, nx, ny), fill=int(90 + 150 * (1 - i / steps)), width=max(1, round(width * (1 - i / steps))))
        x, y, t = nx, ny, t + rng.gauss(0, 0.035)
        if depth and rng.random() < 0.34:
            grow(x, y, t + rng.choice((-1, 1)) * rng.uniform(0.75, 1.15), length * rng.uniform(0.25, 0.5) * (1 - i / steps * 0.6), width * 0.6, depth - 1)


for _ in range(430):
    p = rng.uniform(0, 2 * (W + H))
    if p < W: x, y, t = p, 0, math.pi / 2
    elif p < 2 * W: x, y, t = p - W, H, -math.pi / 2
    elif p < 2 * W + H: x, y, t = 0, p - 2 * W, 0
    else: x, y, t = W, p - 2 * W - H, math.pi
    corner = (abs(x - W / 2) / (W / 2)) * (abs(y - H / 2) / (H / 2))
    grow(x, y, t + rng.gauss(0, 0.4), rng.uniform(60, 170) + 210 * corner ** 2, 4, 2)
X, Y = np.meshgrid(np.linspace(-1, 1, W), np.linspace(-1, 1, H))
haze = np.clip((np.maximum(np.abs(X), np.abs(Y)) ** 5 * 0.55 + (np.abs(X) * np.abs(Y)) ** 2.2 * 0.7), 0, 1)
fine = np.asarray(ice.filter(ImageFilter.GaussianBlur(1.1)), dtype=float) / 255
soft = np.asarray(ice.filter(ImageFilter.GaussianBlur(14)), dtype=float) / 255
alpha = np.clip(fine * 0.75 + soft * 0.5 + haze * 0.65, 0, 1)
rgba = np.dstack([np.full((H, W), 0.9), np.full((H, W), 0.96), np.ones((H, W)), alpha])
Image.fromarray((rgba * 255).astype("uint8")).save(os.path.join(SNOW, "T_FrostEdge.png"))
print("snow textures written")
