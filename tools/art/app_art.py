#!/usr/bin/env python3
"""Draws the main menu picture and the application icon: the island at sunset, the morning lights of the party still
hanging. Original art, no outside material. Same seed, same picture.

Usage: python3 tools/art/app_art.py <project root>
Writes Assets/_Game/Resources/Menu/MenuPicture.jpg and Assets/_Game/Art/UI/AppIcon.png."""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

INK = (22, 12, 34)


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def sky(w, h, horizon, sun, radius):
    """Sunset sky over the sea with the sun and its track on the water."""
    stops = [(0.0, (38, 20, 74)), (0.35, (118, 38, 104)), (0.68, (232, 88, 84)), (0.9, (255, 156, 84)), (1.0, (255, 196, 116))]
    y = np.arange(h) / horizon
    rows = np.zeros((h, 3))
    for c in range(3):
        rows[:, c] = np.interp(np.clip(y, 0, 1), [s[0] for s in stops], [s[1][c] for s in stops])
    a = np.repeat(rows[:, None, :], w, axis=1)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.hypot(xx - sun[0], yy - sun[1])
    glow = np.exp(-d / (radius * 2.4))[..., None]
    a = a + (np.array([255, 214, 140]) - a) * glow * 0.75
    disc = np.clip(radius - d + 0.5, 0, 1)[..., None]
    a = a + (np.array([255, 240, 200]) - a) * disc
    # Water: the sky upside down, darker, with broken light below the sun.
    rng = np.random.default_rng(7)
    sea = yy > horizon
    depth = np.clip((yy - horizon) / (h - horizon), 0, 1)
    water = np.array([150, 62, 92]) * (1 - depth[..., None]) + np.array([34, 20, 62]) * depth[..., None]
    line = np.repeat(rng.random((h, 1)), w, axis=1)
    wave = np.sin(xx / (w * 0.006 * (1 + 5 * depth)) + line * 40) * 0.5 + 0.5
    track = np.exp(-((xx - sun[0]) / (radius * (0.75 + 1.9 * depth))) ** 2) * (0.35 + 0.65 * (wave * line > 0.24)) * (1 - 0.55 * depth)
    water = water + (np.array([255, 196, 120]) - water) * track[..., None]
    a[sea] = water[sea]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def clouds(img, horizon, seed):
    rnd = random.Random(seed)
    w, h = img.size
    layer = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(layer)
    for _ in range(26):
        x, y = rnd.uniform(-0.1, 1.05) * w, rnd.uniform(0.12, 0.86) * horizon
        length, tall = rnd.uniform(0.1, 0.34) * w, rnd.uniform(0.004, 0.014) * h
        t = y / horizon
        colour = tuple(int(c) for c in mix((96, 40, 112), (255, 170, 120), t)) + (int(70 + 70 * t),)
        for k in range(7):
            o = rnd.uniform(-0.4, 0.4)
            s = length * rnd.uniform(0.3, 0.6)
            d.ellipse([x + o * length - s, y + rnd.uniform(-1, 1) * tall - tall, x + o * length + s, y + tall], fill=colour)
    layer = layer.filter(ImageFilter.GaussianBlur(h * 0.006))
    img.paste(layer, (0, 0), layer)


def island(d, w, horizon, left, right, tall, seed, colour, city):
    """A far island: a mountain ridge, and the towers of a town with a few lights left on."""
    rnd = random.Random(seed)
    phases = [(rnd.uniform(0, 6.3), f, 1 / f) for f in (2, 3, 5, 9, 17)]
    points = [(left, horizon)]
    n = 220
    for i in range(n + 1):
        t = i / n
        shape = math.sin(math.pi * t) ** 0.7
        ridge = 0.62 + 0.38 * sum(a * math.sin(f * 3 * t + p) for p, f, a in phases)
        points.append((left + (right - left) * t, horizon - tall * shape * max(0.1, ridge)))
    d.polygon(points + [(right, horizon)], fill=colour)
    if not city:
        return
    x = left + (right - left) * 0.18
    while x < left + (right - left) * 0.52:
        bw, bh = rnd.uniform(0.006, 0.013) * w, tall * rnd.uniform(0.5, 1.25)
        d.rectangle([x, horizon - bh, x + bw, horizon], fill=colour)
        cell = max(2.0, w * 0.0016)
        for r in range(int(bh / (cell * 2.4))):
            for c in range(int(bw / (cell * 2))):
                if rnd.random() < 0.09:
                    px, py = x + cell * (0.6 + c * 2), horizon - bh + cell * (1 + r * 2.4)
                    d.rectangle([px, py, px + cell, py + cell], fill=(255, 196, 110))
        x += bw * rnd.uniform(1.05, 1.9)


def palm(d, x, y, height, lean, seed, colour=INK):
    """A palm from its foot: a bent trunk and long hanging leaves. Returns the crown."""
    rnd = random.Random(seed)
    pts, steps = [], 40
    for i in range(steps + 1):
        t = i / steps
        pts.append((x + lean * height * t * t, y - height * t, height * (0.03 - 0.014 * t)))
    for px, py, r in pts:
        d.ellipse([px - r, py - r, px + r, py + r], fill=colour)
    cx, cy, _ = pts[-1]
    leaves = 13
    for k in range(leaves):
        a = math.pi * (-0.12 + 1.24 * k / (leaves - 1)) + rnd.uniform(-0.09, 0.09)
        length = height * rnd.uniform(0.42, 0.56)
        previous = (cx, cy)
        for i in range(1, 25):
            t = i / 24
            px = cx + math.cos(a) * length * t
            py = cy - math.sin(a) * length * t * 0.75 + length * 0.72 * t * t
            d.line([previous, (px, py)], fill=colour, width=max(1, int(height * 0.012 * (1.2 - t))))
            blade = height * 0.13 * math.sin(math.pi * min(1, t * 0.92 + 0.08)) + 1
            for side in (-1, 1):
                tip = (px + side * blade * 0.42 + math.cos(a) * blade * 0.4, py + blade * 0.9)
                d.polygon([previous, (px, py), tip], fill=colour)
            previous = (px, py)
    for k in range(4):
        r = height * 0.022
        ox, oy = rnd.uniform(-1, 1) * r * 1.6, rnd.uniform(0.2, 1.4) * r
        d.ellipse([cx + ox - r, cy + oy - r, cx + ox + r, cy + oy + r], fill=colour)
    return cx, cy


def limb(d, a, b, r0, r1, colour):
    for i in range(31):
        t = i / 30
        x, y, r = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, r0 + (r1 - r0) * t
        d.ellipse([x - r, y - r, x + r, y + r], fill=colour)


def walker(d, x, y, s, way, pose, colour=INK):
    """An infected guest, dressed, walking: s is the body height, way +1 or -1."""
    def p(u, v):
        return x + u * s * way, y - v * s
    lean, step = pose
    hip, neck = p(0.0, 0.48), p(0.06 + lean, 0.82)
    limb(d, hip, p(0.10 * step, 0.25), 0.062 * s, 0.045 * s, colour)
    limb(d, p(0.10 * step, 0.25), p(0.13 * step, 0.02), 0.045 * s, 0.034 * s, colour)
    limb(d, hip, p(-0.03 * step, 0.25), 0.062 * s, 0.045 * s, colour)
    limb(d, p(-0.03 * step, 0.25), p(-0.17 * step, 0.03), 0.045 * s, 0.034 * s, colour)
    limb(d, hip, neck, 0.085 * s, 0.098 * s, colour)
    d.polygon([p(-0.11, 0.42), p(0.11, 0.42), p(0.17 + lean, 0.8), p(-0.07 + lean, 0.82)], fill=colour)  # jacket
    limb(d, p(0.09 + lean, 0.78), p(0.29 + lean, 0.68), 0.042 * s, 0.034 * s, colour)
    limb(d, p(0.29 + lean, 0.68), p(0.46 + lean, 0.73), 0.034 * s, 0.024 * s, colour)
    limb(d, p(0.02 + lean, 0.77), p(0.17 + lean, 0.58), 0.042 * s, 0.034 * s, colour)
    limb(d, p(0.17 + lean, 0.58), p(0.35 + lean, 0.55), 0.034 * s, 0.024 * s, colour)
    hx, hy = p(0.12 + lean, 0.925)
    d.ellipse([hx - 0.066 * s, hy - 0.08 * s, hx + 0.066 * s, hy + 0.08 * s], fill=colour)


def lights(img, a, b, sag, count, seed, size):
    """Party lights on a slack wire; some are out."""
    rnd = random.Random(seed)
    d = ImageDraw.Draw(img)
    def at(t):
        return a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t + sag * 4 * t * (1 - t)
    d.line([at(i / 60) for i in range(61)], fill=INK, width=max(2, int(size * 0.22)))
    glow = Image.new("RGBA", img.size)
    g = ImageDraw.Draw(glow)
    bulbs = []
    for i in range(count):
        x, y = at((i + 0.5) / count)
        colour = rnd.choice([(255, 214, 120), (255, 120, 120), (120, 224, 214), (255, 236, 190)])
        bulbs.append((x, y + size * 0.9, colour, rnd.random() < 0.72))
        if bulbs[-1][3]:
            g.ellipse([x - size * 2.4, y - size * 1.5, x + size * 2.4, y + size * 3.3], fill=colour + (110,))
    glow = glow.filter(ImageFilter.GaussianBlur(size * 1.1))
    img.paste(glow, (0, 0), glow)
    d = ImageDraw.Draw(img)
    for x, y, colour, on in bulbs:
        d.ellipse([x - size * 0.6, y - size * 0.8, x + size * 0.6, y + size * 0.8], fill=colour if on else (62, 40, 66))


def shore(d, w, h, top, bump, seed):
    rnd = random.Random(seed)
    p = [rnd.uniform(0, 6.3) for _ in range(3)]
    def y(x):
        t = x / w
        return top + bump * (math.sin(2.1 * t + p[0]) + 0.35 * math.sin(6 * t + p[1]) + 0.12 * math.sin(17 * t + p[2]))
    d.polygon([(0, h)] + [(x, y(x)) for x in range(0, w + 8, 8)] + [(w, h)], fill=INK)
    return y


def menu_picture():
    w, h = 3840, 2160
    horizon = int(h * 0.66)
    img = sky(w, h, horizon, (w * 0.7, horizon - h * 0.07), h * 0.115)
    clouds(img, horizon, 3)
    d = ImageDraw.Draw(img)
    island(d, w, horizon + 2, w * 0.30, w * 0.66, h * 0.17, 5, (96, 38, 84), False)
    island(d, w, horizon + 2, w * 0.76, w * 1.12, h * 0.125, 11, (70, 28, 72), True)
    y = shore(d, w, h, h * 0.875, h * 0.02, 4)
    for x, s, way, pose in ((0.565, 0.17, 1, (0.02, 1)), (0.655, 0.155, 1, (0.07, -1)), (0.775, 0.18, -1, (0.04, 1)), (0.49, 0.125, 1, (0.0, 1))):
        walker(d, w * x, y(w * x) + h * 0.008, h * s, way, pose)
    a = palm(d, w * 0.935, h * 0.95, h * 0.66, -0.16, 2)
    palm(d, w * 1.0, h * 0.98, h * 0.5, 0.05, 9)
    b = palm(d, w * 0.41, h * 0.95, h * 0.45, 0.1, 6)
    lights(img, (a[0], a[1] + h * 0.05), (b[0], b[1] + h * 0.04), h * 0.05, 26, 8, h * 0.0085)
    img = img.resize((1920, 1080), Image.LANCZOS)
    # Quiet and dark on the left, where the buttons are.
    a = np.asarray(img).astype(np.float32)
    shade = np.clip(1.15 - np.arange(1920) / 1920 * 1.9, 0, 0.72)[None, :, None]
    return Image.fromarray((a * (1 - shade) + np.array([14, 8, 24]) * shade).astype(np.uint8))


def icon():
    s = 2048
    horizon = int(s * 0.62)
    img = sky(s, s, horizon, (s * 0.54, horizon - s * 0.12), s * 0.2)
    d = ImageDraw.Draw(img)
    island(d, s, horizon + 2, s * 0.52, s * 1.15, s * 0.11, 11, (92, 34, 82), False)
    y = shore(d, s, s, s * 0.83, s * 0.018, 4)
    walker(d, s * 0.55, y(s * 0.55) + s * 0.012, s * 0.42, 1, (0.03, 1))
    a = palm(d, s * 0.21, s * 0.93, s * 0.66, 0.06, 2)
    lights(img, (a[0], a[1] + s * 0.03), (s * 1.0, s * 0.2), s * 0.075, 8, 21, s * 0.021)
    # The rounded tile of macOS icons: 824 of 1024 with a margin and a soft shadow.
    tile = 1648
    art = img.resize((tile, tile), Image.LANCZOS)
    mask = Image.new("L", (tile * 2, tile * 2))
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, tile * 2 - 1, tile * 2 - 1], radius=int(tile * 2 * 0.225), fill=255)
    mask = mask.resize((tile, tile), Image.LANCZOS)
    out = Image.new("RGBA", (s, s))
    at = (s - tile) // 2
    shadow = Image.new("RGBA", (s, s))
    shadow.paste((0, 0, 0, 120), (at, at + 20), mask)
    out = Image.alpha_composite(out, shadow.filter(ImageFilter.GaussianBlur(22)))
    out.paste(art, (at, at), mask)
    return out.resize((1024, 1024), Image.LANCZOS)


if __name__ == "__main__":
    root = sys.argv[1]
    for path, picture, extra in (("Assets/_Game/Resources/Menu/MenuPicture.jpg", menu_picture(), {"quality": 92}), ("Assets/_Game/Art/UI/AppIcon.png", icon(), {})):
        full = os.path.join(root, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        picture.save(full, **extra)
        print(full, picture.size, os.path.getsize(full) // 1024, "KB")
