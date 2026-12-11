"""Paints the zombie outfit textures (D-130) onto Quaternius' Universal Base Characters skin textures (CC0).

blender_characters.py writes, per body, every UV triangle with its rest-pose positions and dominant bones. This
script rasterises that into UV-space maps (body position, bone group), cuts clothing regions from them (suit,
shirt, jeans, dress, bikini...), shades the cloth with the skin texture's own folds and muscle shading, then
decays everything: grey green skin, bruises, veins, dirt, torn cloth and blood. Deterministic per variant name.

Run: python3 tools/art/paint_characters.py <ubc folder> <work folder> <out folder>
"""
import hashlib
import json
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

SIZE = 2048

GROUPS = {
    "head": ("Head", "neck_01"),
    "hand": ("hand_", "index_", "middle_", "pinky_", "ring_", "thumb_"),
    "upperarm": ("upperarm_", "clavicle_"),
    "lowerarm": ("lowerarm_",),
    "torso": ("spine_",),
    "pelvis": ("pelvis", "root"),
    "thigh": ("thigh_",),
    "calf": ("calf_",),
    "foot": ("foot_", "ball_"),
}
GROUP_IDS = {name: i + 1 for i, name in enumerate(GROUPS)}


def group_of(bone):
    for name, prefixes in GROUPS.items():
        if any(bone == p or bone.startswith(p) for p in prefixes):
            return GROUP_IDS[name]
    return GROUP_IDS["torso"]


def rasterise(tris):
    """UV space maps: position (x, y, z) per texel and bone group id, with seams dilated outward."""
    pos = np.zeros((SIZE, SIZE, 3), np.float32)
    grp = np.zeros((SIZE, SIZE), np.uint8)
    for t in tris:
        uv = np.array(t["uv"], np.float32) * [SIZE, SIZE]
        uv[:, 1] = SIZE - uv[:, 1]
        p = np.array(t["p"], np.float32)
        g = [group_of(b) for b in t["b"]]
        g = max(set(g), key=g.count)
        x0, y0 = np.floor(uv.min(0)).astype(int)
        x1, y1 = np.ceil(uv.max(0)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, SIZE - 1), min(y1, SIZE - 1)
        if x1 < x0 or y1 < y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        (ax, ay), (bx, by), (cx, cy) = uv
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-9:
            continue
        w0 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / d
        w1 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / d
        w2 = 1 - w0 - w1
        inside = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
        if not inside.any():
            continue
        pt = w0[..., None] * p[0] + w1[..., None] * p[1] + w2[..., None] * p[2]
        sub = (slice(y0, y1 + 1), slice(x0, x1 + 1))
        pos[sub][inside] = pt[inside]
        grp[sub][inside] = g
    for _ in range(6):  # dilate into the gutters so seams never show the wrong region
        empty = grp == 0
        if not empty.any():
            break
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            sg = np.roll(grp, (dy, dx), (0, 1))
            sp = np.roll(pos, (dy, dx), (0, 1))
            fill = empty & (sg > 0)
            grp[fill] = sg[fill]
            pos[fill] = sp[fill]
            empty = grp == 0
    return pos, grp


def noise(seed, scale, octaves=4):
    """Fractal value noise in [0, 1] over the texture (deterministic)."""
    rng = np.random.default_rng(seed)
    out = np.zeros((SIZE, SIZE), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        n = max(2, int(scale * (2 ** o)))
        small = rng.random((n, n)).astype(np.float32)
        out += amp * np.asarray(Image.fromarray(small).resize((SIZE, SIZE), Image.BICUBIC))
        total += amp
        amp *= 0.5
    out /= total
    return np.clip((out - out.min()) / (np.ptp(out) + 1e-6), 0, 1)


class Body:
    """Region helpers over the rasterised maps of one body."""

    def __init__(self, pos, grp):
        self.pos, self.grp = pos, grp
        valid = grp > 0
        z = pos[..., 2][valid]
        self.height = float(z.max())
        head = (grp == GROUP_IDS["head"])
        hy = pos[..., 1][head]
        # the nose is the head's most protruding point: its side of y is the front
        self.front = -1.0 if abs(hy.min() - np.median(hy)) > abs(hy.max() - np.median(hy)) else 1.0
        self.front = -self.front  # checked on renders: the protruding side measured is the back of the skull
        self.x, self.y, self.z = pos[..., 0], pos[..., 1] * self.front, pos[..., 2] / self.height  # y > 0 is front

    def g(self, *names):
        m = np.zeros(self.grp.shape, bool)
        for n in names:
            m |= self.grp == GROUP_IDS[n]
        return m

    def below(self, frac):
        return self.z < frac

    def above(self, frac):
        return self.z >= frac


def colour(rgb):
    return np.array(rgb, np.float32) / 255.0


def cloth(base_lum, mask, rgb, seed, weave=0.06, pattern=None):
    """Cloth colour shaded by the skin texture's own light/shade detail plus a fine weave."""
    shade = np.clip(0.95 + 0.6 * (base_lum - base_lum[mask].mean() if mask.any() else 0), 0.35, 1.25)
    fine = noise(seed, 256, 2) - 0.5
    c = (pattern if pattern is not None else np.broadcast_to(colour(rgb), (SIZE, SIZE, 3))) * shade[..., None]
    return np.clip(c + weave * fine[..., None], 0, 1)


def hawaiian(seed, a, b, c):
    """Big soft flower print for party shirts."""
    rng = np.random.default_rng(seed)
    img = np.broadcast_to(colour(a), (SIZE, SIZE, 3)).copy()
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    for _ in range(220):
        cx, cy, r = rng.integers(0, SIZE), rng.integers(0, SIZE), rng.integers(14, 40)
        col = colour(b if rng.random() < 0.6 else c)
        y0, y1, x0, x1 = max(cy - r, 0), min(cy + r, SIZE), max(cx - r, 0), min(cx + r, SIZE)
        sy, sx = yy[y0:y1, x0:x1] - cy, xx[y0:y1, x0:x1] - cx
        ang = np.arctan2(sy, sx)
        petal = np.hypot(sy, sx) < r * (0.55 + 0.45 * np.abs(np.cos(2.5 * ang)))
        img[y0:y1, x0:x1][petal] = col
    return img


def sequins(seed, rgb):
    base = np.broadcast_to(colour(rgb), (SIZE, SIZE, 3)).copy()
    sparkle = np.random.default_rng(seed).random((SIZE, SIZE)) > 0.93
    base[sparkle] = np.clip(base[sparkle] * 1.8 + 0.15, 0, 1)
    return base


def outfit(body, base, name, spec, seed):
    """Applies one outfit spec. Returns the clothed texture and the cloth mask."""
    lum = base.mean(2)
    out = base.copy()
    worn = np.zeros(lum.shape, bool)
    b = body
    front = b.y > 0
    waist, knee, hip = 0.555, 0.29, 0.50
    regions = {
        "jacket": b.g("torso", "upperarm", "lowerarm") | (b.g("pelvis") & b.above(waist - 0.04)),
        "shirt_long": b.g("torso", "upperarm", "lowerarm") | (b.g("pelvis") & b.above(waist - 0.02)),
        "tee": b.g("torso") | (b.g("upperarm") & (np.abs(b.x) < 0.33 * b.height * 0.55)) | (b.g("pelvis") & b.above(waist - 0.03)),
        "tank": b.g("torso") & ~(b.above(0.79) & (np.abs(b.x) > 0.085 * b.height)) | (b.g("pelvis") & b.above(waist - 0.03)),
        "trousers": (b.g("pelvis") & b.below(waist)) | b.g("thigh", "calf"),
        "shorts": (b.g("pelvis") & b.below(waist)) | (b.g("thigh") & b.above(knee + 0.1)),
        "skirt": (b.g("pelvis") & b.below(waist)) | (b.g("thigh") & b.above(knee + 0.12)),
        "dress": b.g("torso") & ~(b.above(0.785)) | b.g("pelvis") | (b.g("thigh") & b.above(knee + 0.1)),
        "shoes": b.g("foot") | (b.g("calf") & b.below(0.06)),
        "boots": b.g("foot") | (b.g("calf") & b.below(0.13)),
    }
    for layer in spec["layers"]:
        kind, rgb = layer[0], layer[1]
        m = regions[kind].copy()
        if kind in ("jacket", "shirt_long", "tee", "tank", "dress"):
            m &= ~b.g("head", "hand")
        pattern = None
        if len(layer) > 2 and layer[2] == "hawaiian":
            pattern = hawaiian(seed + 7, rgb, layer[3], layer[4])
        elif len(layer) > 2 and layer[2] == "sequins":
            pattern = sequins(seed + 9, rgb)
        out[m] = cloth(lum, m, rgb, seed + len(kind), pattern=pattern)[m]
        worn |= m
        if kind == "jacket" and spec.get("shirt"):  # open jacket: shirt and tie down the chest
            v = front & b.g("torso") & (np.abs(b.x) < (b.z - 0.56) * 0.2 * b.height) & b.above(0.56)
            out[v] = cloth(lum, v, spec["shirt"], seed + 3)[v]
            if spec.get("tie"):
                t = v & (np.abs(b.x) < 0.018 * b.height)
                out[t] = cloth(lum, t, spec["tie"], seed + 4)[t]
        if kind == "shirt_long" and spec.get("badge"):
            bd = front & b.g("torso") & (np.abs(b.x - 0.07 * b.height * np.sign(b.x.mean() or 1)) < 0.022 * b.height) & (np.abs(b.z - 0.73) < 0.02)
            out[bd] = colour(spec["badge"])
    if spec.get("swim"):  # recolour the base's dark underwear into swimwear
        dark = (lum < 0.22) & ~b.g("head") & ~worn
        dark = np.asarray(Image.fromarray(dark.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(5))) > 0
        dark &= (lum < 0.3)
        pattern = hawaiian(seed + 11, spec["swim"], spec.get("swim2", spec["swim"]), (250, 250, 240)) if spec.get("swim2") else None
        out[dark] = cloth(lum, dark, spec["swim"], seed + 5, pattern=pattern)[dark]
        worn |= dark
    return out, worn


def decay(body, tex, worn, seed, level):
    """Zombie skin, bruises, veins, dirt, torn cloth and blood."""
    lum = tex.mean(2)
    skin = ~worn
    grey_green = np.stack([lum * 0.86, lum * 0.95, lum * 0.78], -1)
    tint = 0.55 + 0.25 * level
    out = tex.copy()
    out[skin] = out[skin] * (1 - tint) + grey_green[skin] * tint
    bruise = np.clip((noise(seed + 1, 6) - 0.6) * 3, 0, 1) * skin
    out = out * (1 - 0.45 * bruise[..., None]) + np.array([0.28, 0.16, 0.26]) * 0.45 * bruise[..., None]
    ridge = 1 - np.abs(noise(seed + 2, 24, 3) - 0.5) * 2
    veins = np.clip((ridge - 0.93) * 12, 0, 1) * skin * 0.5
    out = out * (1 - veins[..., None]) + np.array([0.18, 0.2, 0.28]) * veins[..., None]
    dirt = np.clip((noise(seed + 3, 10) - 0.45) * 1.6, 0, 1) * 0.5
    out *= (1 - dirt[..., None] * np.array([0.35, 0.4, 0.5]))
    # torn cloth: holes that show decayed skin, with dark frayed edges
    tear_n = noise(seed + 4, 14, 3)
    hole = worn & (tear_n > 0.86 - 0.04 * level)
    edge = worn & (tear_n > 0.82 - 0.04 * level) & ~hole
    under = np.stack([lum * 0.62, lum * 0.66, lum * 0.52], -1) + 0.12
    out[hole] = np.clip(under[hole], 0, 1)
    out[edge] *= 0.45
    # blood: around the mouth and down the chest, on hands and forearms, random splashes
    b = body
    mouth = (b.g("head") & (b.y > 0) & (np.abs(b.z - 0.885) < 0.035)) | (b.g("torso") & (b.y > 0) & b.above(0.7) & (np.abs(b.x + 0.02 * b.height) < 0.035 * b.height))
    hands = b.g("hand") | (b.g("lowerarm") & (noise(seed + 5, 16) > 0.5))
    splash = noise(seed + 6, 18, 3)
    drips = np.clip((noise(seed + 8, 40, 2) - 0.55) * 3, 0, 1) * (b.y > 0)  # irregular, never symmetric
    blood = np.clip(((mouth * 0.7 + hands * 0.7 + drips * 0.5 + 0.15) * splash - 0.4) * 4, 0, 1) * (0.55 + 0.45 * level)
    wet = noise(seed + 7, 64, 2)
    red = np.stack([0.32 + 0.12 * wet, 0.02 + 0.02 * wet, 0.02 + 0.015 * wet], -1)
    out = out * (1 - blood[..., None]) + red * blood[..., None]
    return np.clip(out, 0, 1)


# variant: body, skin ("Light"/"Dark"), spec
VARIANTS = {
    "business_grey": ("Male", "Light", {"layers": [("jacket", (98, 100, 106)), ("trousers", (88, 90, 96)), ("shoes", (22, 20, 20))], "shirt": (225, 225, 220), "tie": (130, 20, 30)}),
    "business_navy": ("Male", "Dark", {"layers": [("jacket", (30, 38, 62)), ("trousers", (28, 34, 54)), ("shoes", (40, 26, 18))], "shirt": (200, 215, 235), "tie": (40, 40, 44)}),
    "casual_tee": ("Male", "Light", {"layers": [("tee", (196, 70, 48)), ("trousers", (54, 78, 118)), ("shoes", (230, 230, 225))]}),
    "casual_tee_b": ("Male", "Dark", {"layers": [("tee", (220, 214, 196)), ("shorts", (118, 106, 78)), ("shoes", (50, 50, 55))]}),
    "guard": ("Male", "Light", {"layers": [("shirt_long", (28, 32, 44)), ("trousers", (20, 20, 24)), ("boots", (14, 12, 12))], "badge": (210, 170, 40)}),
    "guard_b": ("Male", "Dark", {"layers": [("tee", (24, 26, 30)), ("trousers", (20, 22, 26)), ("boots", (14, 12, 12))]}),
    "party_shirt": ("Male", "Light", {"layers": [("tee", (24, 120, 150), "hawaiian", (240, 120, 60), (250, 220, 90)), ("shorts", (226, 214, 180)), ("shoes", (180, 120, 70))]}),
    "swim_trunks": ("Male", "Dark", {"layers": [], "swim": (30, 110, 200), "swim2": (250, 160, 40)}),
    "bikini_red": ("Female", "Light", {"layers": [], "swim": (200, 30, 50)}),
    "bikini_floral": ("Female", "Dark", {"layers": [], "swim": (240, 90, 140), "swim2": (250, 230, 120)}),
    "party_dress_red": ("Female", "Light", {"layers": [("dress", (170, 18, 34)), ("shoes", (20, 18, 18))]}),
    "party_dress_gold": ("Female", "Dark", {"layers": [("dress", (196, 160, 70), "sequins"), ("shoes", (30, 26, 22))]}),
    "party_dress_black": ("Female", "Light", {"layers": [("dress", (22, 22, 26), "sequins"), ("shoes", (120, 20, 30))]}),
    "casual_tank": ("Female", "Light", {"layers": [("tank", (240, 240, 236)), ("shorts", (70, 100, 150)), ("shoes", (235, 235, 235))]}),
    "business_skirt": ("Female", "Dark", {"layers": [("jacket", (40, 40, 46)), ("skirt", (40, 40, 46)), ("shoes", (16, 14, 14))], "shirt": (235, 235, 230)}),
    "guard_f": ("Female", "Light", {"layers": [("shirt_long", (28, 32, 44)), ("trousers", (20, 20, 24)), ("boots", (14, 12, 12))], "badge": (210, 170, 40)}),
}


def main():
    src, work, out_dir = sys.argv[1:4]
    tex_dir = os.path.join(src, "Base Characters", "Textures")
    os.makedirs(out_dir, exist_ok=True)
    maps = {}
    for body in ("Male", "Female"):
        with open(os.path.join(work, f"Superhero_{body}_FullBody_uv.json")) as f:
            maps[body] = Body(*rasterise(json.load(f)))
        print("rasterised", body, "front", maps[body].front, "height", round(maps[body].height, 2))
    skins = {
        ("Male", "Light"): "T_Superhero_Male_Ligh.png", ("Male", "Dark"): "T_Superhero_Male_Dark.png",
        ("Female", "Light"): "T_Superhero_Female_Light_BaseColor.png", ("Female", "Dark"): "T_Superhero_Female_Dark_BaseColor.png",
    }
    for name, (body, skin, spec) in VARIANTS.items():
        seed = int(hashlib.md5(name.encode()).hexdigest()[:8], 16)
        base = np.asarray(Image.open(os.path.join(tex_dir, skins[(body, skin)])).convert("RGB").resize((SIZE, SIZE)), np.float32) / 255
        tex, worn = outfit(maps[body], base, name, spec, seed)
        tex = decay(maps[body], tex, worn, seed, level=0.6 + 0.4 * ((seed % 100) / 100))
        Image.fromarray((tex * 255).astype(np.uint8)).save(os.path.join(out_dir, f"T_ZMB_{name}_D.jpg"), quality=90)
        print("painted", name)


if __name__ == "__main__":
    main()
