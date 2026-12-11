"""Copies the converted Sketchfab models (D-138) into Assets with game ready textures.

For each SourceArt/Work/sketchfab/<id>/<id>.json written by blender_sketchfab.py:
* the FBX and manifest go to Assets/_Game/Art/Animals/<id>/, Vehicles/<id>/ or World/Trees/<id>/,
* base colour maps are resized (2048 max, trees 1024) and saved as JPEG, or PNG when the material is alpha clipped or blended,
* glTF metal/roughness maps (G rough, B metal) become URP metallic maps (R metal, A smoothness), 1024 max,
* normal maps are kept as PNG (1024 max),
* an animal sold without textures (the boar) gets a painted bristle coat,
* animals also get a Z_ base colour: mangy, drained and blood stained (seeded per file, deterministic).
The manifest's texture names are rewritten to the files written here.

Run: python3 tools/art/paint_sketchfab.py SourceArt/Work/sketchfab
"""
import glob
import json
import os
import shutil
import sys
import zlib

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from paint_humans import bleed, blobs, fractal, noise, splatter  # noqa: E402

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
ART = os.path.join(ROOT, "Assets", "_Game", "Art")


def resized(img, limit):
    if max(img.size) > limit:
        f = limit / max(img.size)
        img = img.resize((max(1, int(img.size[0] * f)), max(1, int(img.size[1] * f))), Image.LANCZOS)
    return img


def zombie_fur(rgb, rng):
    """Mange, drained colour, crusted wounds and blood."""
    h, w, _ = rgb.shape
    lum = rgb.mean(axis=2, keepdims=True)
    out = rgb * 0.55 + lum * np.array([0.42, 0.4, 0.36])               # drained toward grey
    out *= 0.78 + 0.22 * fractal(h, w, rng, 8, 4)[..., None]               # dirt
    mange = blobs(h, w, rng, 22, 0.05, 0.5)[..., None]
    out = out * (1 - mange * 0.55) + np.array([0.42, 0.3, 0.29]) * mange * 0.55  # bald, raw skin
    rot = (noise(h, w, rng, 60) > 0.72)[..., None] * 0.2
    out = out * (1 - rot) + np.array([0.2, 0.17, 0.1]) * rot
    out = bleed(out, blobs(h, w, rng, 6, 0.06, 0.8) * 0.6, fresh=0.1)
    return bleed(out, splatter(h, w, rng, 9, 0.04), fresh=0.45)


def bristles(path, seed):
    """A dark brown, grizzled coat for a model that came without a texture (its UVs still give it grain)."""
    rng = np.random.default_rng(seed)
    h = w = 1024
    streak = np.asarray(Image.fromarray((rng.random((h, w // 8)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255
    base = np.array([0.2, 0.15, 0.11]) * (0.6 + 0.6 * fractal(h, w, rng, 6, 4))[..., None]
    grizzle = (streak > 0.78)[..., None] * 0.35
    out = base * (1 - grizzle) + np.array([0.48, 0.42, 0.36]) * grizzle
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(path, quality=90)


def copy(src_dir, name, dst_dir, kind, zombie, limit=2048):
    """Writes one texture; returns (file name, zombie file name or None)."""
    if not name:
        return None, None
    img = Image.open(os.path.join(src_dir, name))
    stem = os.path.splitext(name)[0]
    if kind == "mr":
        img = resized(img.convert("RGB"), 1024)
        a = np.asarray(img, np.float32) / 255
        out = np.zeros(a.shape[:2] + (4,), np.float32)
        out[..., 0] = a[..., 2]
        out[..., 3] = 1 - a[..., 1]
        dst = stem + "_ms.png"
        Image.fromarray((out * 255).astype(np.uint8)).save(os.path.join(dst_dir, dst), optimize=True)
        return dst, None
    if kind == "nor":
        dst = stem + ".png"
        resized(img.convert("RGB"), 1024).save(os.path.join(dst_dir, dst), optimize=True)
        return dst, None
    alpha = kind == "alpha"
    img = resized(img.convert("RGBA" if alpha else "RGB"), limit)
    ext = ".png" if alpha else ".jpg"
    dst = stem + ext
    save(img, os.path.join(dst_dir, dst))
    zdst = None
    if zombie:
        rng = np.random.default_rng(zlib.crc32(name.encode()))
        rgba = np.asarray(img.convert("RGBA"), np.float32) / 255
        rgba[..., :3] = np.clip(zombie_fur(rgba[..., :3], rng), 0, 1)
        z = Image.fromarray((rgba * 255).astype(np.uint8))
        zdst = "Z_" + dst
        save(z if alpha else z.convert("RGB"), os.path.join(dst_dir, zdst))
    return dst, zdst


def save(img, path):
    if path.endswith(".jpg"):
        img.save(path, quality=90)
    else:
        img.save(path, optimize=True)


def main():
    work = sys.argv[1]
    for manifest_path in sorted(glob.glob(os.path.join(work, "*", "*.json"))):
        src = os.path.dirname(manifest_path)
        aid = os.path.basename(src)
        m = json.load(open(manifest_path))
        animal = m["kind"] == "animal"
        tree = m["kind"] == "tree"
        dst = os.path.join(ART, {"animal": "Animals", "vehicle": "Vehicles", "tree": os.path.join("World", "Trees")}[m["kind"]], aid)
        os.makedirs(dst, exist_ok=True)
        untextured = animal and not any(mat["diff"] for mat in m["materials"])
        for mat in m["materials"]:
            if untextured and mat["alpha"] == "OPAQUE":
                mat["diff"] = f"{aid}_coat.jpg"
                bristles(os.path.join(src, mat["diff"]), zlib.crc32(aid.encode()))
            # Fur cards and whiskers stay clean; the body texture gets the zombie paint.
            zombie = animal and mat["alpha"] == "OPAQUE" and not any(k in mat["name"].lower() for k in ("eye", "cornea", "tongue", "mouth", "armor"))
            mat["diff"], mat["zdiff"] = copy(src, mat["diff"], dst, "alpha" if mat["alpha"] != "OPAQUE" else "diff", zombie, 1024 if tree else 2048)
            mat["nor"], _ = copy(src, mat["nor"], dst, "nor", False)
            mat["mr"], _ = copy(src, mat["mr"], dst, "mr", False)
        shutil.copyfile(os.path.join(src, aid + ".fbx"), os.path.join(dst, aid + ".fbx"))
        if os.path.exists(os.path.join(src, aid + "_lod1.fbx")):  # trees: the distance version
            shutil.copyfile(os.path.join(src, aid + "_lod1.fbx"), os.path.join(dst, aid + "_lod1.fbx"))
        json.dump(m, open(os.path.join(dst, aid + ".json"), "w"), indent=1)
        print(f"[paint_sketchfab] {aid}: {len(m['materials'])} materials -> {os.path.relpath(dst, ROOT)}")


if __name__ == "__main__":
    main()
