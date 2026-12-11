"""Textures for the MPFB characters (D-135): clean copies for the living, and zombie versions.

Reads each <id>.json manifest written by blender_humans.py and, for every texture it names:
* copies it to Assets/_Game/Art/Characters/Humans/Textures/<name> (living characters), and
* writes Z_<name>: skin turned grey green and mottled with bruises and veins, clothes dirtied and stained with
  blood, eyes clouded. Hair, eyebrows and normal maps are shared (copied once).
Deterministic (seeded per file name).

Run: python3 tools/art/paint_humans.py SourceArt/Work/humans
"""
import glob
import json
import os
import sys
import zlib

import numpy as np
from PIL import Image, ImageFile

ImageFile.LOAD_TRUNCATED_IMAGES = True  # a community texture (bratex2.png) has a bad checksum in its colour profile chunk

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Characters", "Humans", "Textures")
MODELS = os.path.join(ROOT, "Assets", "_Game", "Art", "Characters", "Humans", "Models")
MAX = 2048


def noise(h, w, rng, cells):
    small = Image.fromarray((rng.random((cells, cells)) * 255).astype(np.uint8))
    return np.asarray(small.resize((w, h), Image.BICUBIC), np.float32) / 255


def fractal(h, w, rng, base=6, octaves=4):
    out, amp, total = np.zeros((h, w), np.float32), 1.0, 0.0
    for o in range(octaves):
        out += noise(h, w, rng, base * 2 ** o) * amp
        total += amp
        amp *= 0.5
    return out / total


def blobs(h, w, rng, count, radius, softness=0.35):
    """Soft irregular patches (grime, bruises): noisy discs scattered at random."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    edge = noise(h, w, rng, 24)
    out = np.zeros((h, w), np.float32)
    for _ in range(count):
        cx, cy, r = rng.random() * w, rng.random() * h, radius * (0.4 + rng.random()) * w
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / r + (edge - 0.5) * 0.9
        out = np.maximum(out, np.clip((1 - d) / softness, 0, 1))
    return out


def splatter(h, w, rng, count, radius):
    """Blood: ragged soaked patches with drips running down and droplets around them, varying in strength."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    grain = fractal(h, w, rng, 16, 4)
    out = np.zeros((h, w), np.float32)
    for _ in range(count):
        cx, cy = rng.random() * w, rng.random() * h
        r = radius * (0.3 + rng.random()) * w
        d = np.sqrt((xx - cx) ** 2 + ((yy - cy) * (0.7 + 0.6 * rng.random())) ** 2) / r
        soak = np.clip((1.0 - d + (grain - 0.5) * 1.3) * 4, 0, 1) * (0.55 + 0.45 * rng.random())
        for _ in range(rng.integers(1, 4)):  # drips (image v runs down the cloth on most MakeHuman UV islands)
            dx = cx + (rng.random() - 0.5) * r * 1.2
            length = r * (1 + 2.5 * rng.random())
            width = max(1.5, r * 0.06 * (0.5 + rng.random()))
            run = np.clip(1 - np.abs(xx - dx) / width, 0, 1) * ((yy > cy) & (yy < cy + length))
            soak = np.maximum(soak, run * np.clip(1 - (yy - cy) / length, 0, 1) * 0.8)
        for _ in range(rng.integers(6, 18)):  # droplets
            a, dist = rng.random() * 6.283, r * (1 + 1.5 * rng.random())
            px, py, pr = cx + np.cos(a) * dist, cy + np.sin(a) * dist, max(1.2, r * 0.05 * rng.random())
            soak = np.maximum(soak, np.clip(1 - np.sqrt((xx - px) ** 2 + (yy - py) ** 2) / pr, 0, 1) * 0.9)
        out = np.maximum(out, soak)
    return out


def bleed(rgb, mask, fresh=0.3):
    """Multiplies blood into the surface so the fabric or skin detail shows through; dried brown to fresh red."""
    dried, wet = np.array([0.32, 0.1, 0.07]), np.array([0.42, 0.04, 0.03])
    tint = dried * (1 - fresh) + wet * fresh
    m = mask[..., None]
    return rgb * (1 - m) + rgb * tint * 1.6 * m * 0.75 + tint * 0.25 * m


def skin(rgb, rng):
    h, w, _ = rgb.shape
    lum = rgb.mean(axis=2, keepdims=True)
    dead = lum * np.array([0.86, 0.95, 0.78]) * 0.95 + rgb * 0.15          # drained, grey green
    mottle = (noise(h, w, rng, 40)[..., None] - 0.5) * 0.18
    bruise = blobs(h, w, rng, 18, 0.05)[..., None]
    veins = (np.abs(noise(h, w, rng, 90) - 0.5) < 0.012)[..., None] * 0.25
    out = dead * (1 + mottle)
    out = out * (1 - bruise * 0.45) + np.array([0.3, 0.2, 0.28]) * bruise * 0.45
    out = out * (1 - veins) + np.array([0.25, 0.22, 0.3]) * veins
    return bleed(out, splatter(h, w, rng, 4, 0.025), fresh=0.5)


def clothes(rgb, rng):
    h, w, _ = rgb.shape
    dirt = fractal(h, w, rng, 8, 4)[..., None]
    out = rgb * (0.8 + 0.2 * dirt) * np.array([0.97, 0.93, 0.86])      # grime, faded
    grime = blobs(h, w, rng, 14, 0.07, 0.6)[..., None]
    out = out * (1 - grime * 0.35) + np.array([0.24, 0.19, 0.13]) * grime * 0.35
    out = bleed(out, blobs(h, w, rng, 5, 0.08, 0.8) * 0.5, fresh=0.0)    # old, soaked in
    return bleed(out, splatter(h, w, rng, 7, 0.045), fresh=0.35)


def eyes(rgb, rng):
    lum = rgb.mean(axis=2, keepdims=True)
    return np.clip(lum * 0.4 + 0.55, 0, 1) * np.array([0.92, 0.93, 0.85])  # clouded, milky


def out_name(src, prefix=""):
    """Texture file name in Assets: maps with transparency stay PNG, the rest become JPEG (smaller repo)."""
    stem = os.path.splitext(os.path.basename(src))[0]
    return prefix + stem + (".png" if Image.open(src).mode in ("RGBA", "LA") else ".jpg")


def process(src, kind, done):
    if src in done:
        return
    done.add(src)
    img = Image.open(src)
    alpha = img.mode in ("RGBA", "LA")
    if max(img.size) > MAX:
        img = img.resize((MAX, MAX * img.size[1] // img.size[0]), Image.LANCZOS)
    img = img.convert("RGBA" if alpha else "RGB")
    save(img, os.path.join(OUT, out_name(src)))
    if kind in ("Hair", "Eyebrows", "normal"):
        return
    rng = np.random.default_rng(zlib.crc32(os.path.basename(src).encode()))
    rgba = np.asarray(img.convert("RGBA"), np.float32) / 255
    out = {"Body": skin, "Eyes": eyes}.get(kind, clothes)(rgba[..., :3], rng)
    rgba[..., :3] = np.clip(out, 0, 1)
    z = Image.fromarray((rgba * 255).astype(np.uint8))
    save(z if alpha else z.convert("RGB"), os.path.join(OUT, out_name(src, "Z_")))


def save(img, path):
    if path.endswith(".jpg"):
        img.save(path, quality=90)
    else:
        img.save(path, optimize=True)


def main():
    src = sys.argv[1]
    os.makedirs(OUT, exist_ok=True)
    done = set()
    for manifest in sorted(glob.glob(os.path.join(src, "*.json"))):
        info = json.load(open(manifest))
        unity = {"meshes": []}
        for name, mesh in info["meshes"].items():
            entry = {"name": name, "kind": mesh["kind"], "diff": "", "nor": ""}
            for key in ("diff", "nor"):
                if key in mesh:
                    process(mesh[key], mesh["kind"] if key == "diff" else "normal", done)
                    entry[key] = out_name(mesh[key])
            unity["meshes"].append(entry)
        # Manifest for Unity (ZombieAssets): mesh name, kind and texture file names in Humans/Textures.
        with open(os.path.join(MODELS, os.path.basename(manifest)), "w") as f:
            json.dump(unity, f, indent=1)
        print("painted", os.path.basename(manifest)[:-5])


if __name__ == "__main__":
    main()
