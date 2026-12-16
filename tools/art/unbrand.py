"""Paints over real names and pictures of unknown origin on downloaded textures (D-158, D-161).
Run after tools/art/blender_sketchfab_props.py: python3 tools/art/unbrand.py <folder with the converted props> [id ...]"""
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONT = "/System/Library/Fonts/Supplemental/Impact.ttf"


def plate(size, text, font, round_plate=False):
    """A worn cream plate with a word, upright."""
    rng = random.Random(7)
    im = Image.new("RGB", size, (214, 209, 192))
    d = ImageDraw.Draw(im)
    for _ in range(size[0] * size[1] // 40):
        x, y, k = rng.randrange(size[0]), rng.randrange(size[1]), rng.randrange(-16, 10)
        d.point((x, y), fill=(214 + k, 209 + k, 192 + k))
    if not round_plate:
        d.rectangle((3, 3, size[0] - 4, size[1] - 4), outline=(60, 50, 45), width=2)
    if text:
        f = ImageFont.truetype(FONT, font)
        box = d.textbbox((0, 0), text, font=f)
        d.text(((size[0] - box[2] - box[0]) / 2, (size[1] - box[3] - box[1]) / 2), text, font=f, fill=(170, 30, 24))
    return im.filter(ImageFilter.GaussianBlur(0.6))


def pump(path):
    im = Image.open(path).convert("RGB")
    assert im.size == (1024, 1024), im.size

    def put(box, text, font, disc=False):
        size = (box[2] - box[0], box[3] - box[1])
        art = plate(size, text, font, disc).transpose(Image.FLIP_TOP_BOTTOM)  # the atlas lies upside down
        mask = Image.new("L", size, 0 if disc else 255)
        if disc:
            ImageDraw.Draw(mask).ellipse((0, 0, size[0] - 1, size[1] - 1), fill=255)
            mask = mask.filter(ImageFilter.GaussianBlur(2))
        im.paste(art, box[:2], mask)

    put((714, 250, 866, 491), "FUEL", 66)
    put((132, 750, 300, 924), "FUEL", 62, disc=True)
    put((871, 894, 1001, 1003), "", 10)
    ImageDraw.Draw(im).rectangle((766, 622, 812, 643), fill=(222, 222, 224))  # maker's name under the counter
    ImageDraw.Draw(im).rectangle((3, 866, 80, 940), fill=(205, 40, 36))
    im.save(path, quality=92)


def ticket_machine(path):
    """The screen names no real station or card company, and a drawn train replaces the photo."""
    im = Image.open(path).convert("RGB").transpose(Image.FLIP_TOP_BOTTOM)  # the atlas lies upside down
    assert im.size == (1024, 1024), im.size
    d = ImageDraw.Draw(im)
    navy, pink = (46, 40, 84), (236, 36, 110)
    d.rectangle((66, 67, 291, 98), fill=navy)
    f = ImageFont.truetype(FONT, 25)
    w = d.textlength("METRO TICKETS", font=f)
    d.text((179 - w / 2, 67), "METRO TICKETS", font=f, fill="white")
    d.rectangle((246, 113, 284, 230), fill="white")
    d.rectangle((140, 118, 284, 226), outline=navy, width=2)  # a line map: three stops on two lines
    d.line((152, 200, 190, 160, 270, 160), fill=pink, width=5)
    d.line((152, 140, 200, 190, 270, 205), fill=(40, 130, 190), width=5)
    for x, y in ((152, 200), (190, 160), (270, 160), (152, 140), (200, 190), (270, 205)):
        d.ellipse((x - 5, y - 5, x + 5, y + 5), fill="white", outline=navy, width=2)
    d.rectangle((481, 555, 522, 576), fill=(166, 42, 40))
    d.rectangle((479, 605, 573, 700), fill=(196, 224, 232))
    d.rectangle((479, 676, 573, 700), fill=(96, 100, 106))
    d.rounded_rectangle((494, 618, 558, 684), 12, fill=(214, 219, 222), outline=(70, 76, 84), width=2)
    d.rounded_rectangle((501, 626, 551, 652), 5, fill=(30, 40, 52))
    d.rectangle((495, 658, 557, 665), fill=pink)
    for x in (505, 547):
        d.ellipse((x - 4, 669, x + 4, 677), fill=(255, 244, 190))
    im.transpose(Image.FLIP_TOP_BOTTOM).save(path, quality=92)


def clothes(path):
    """Garments, rail and hangers painted anew: the original texture was put together from stock photos."""
    n = 1024
    rng = np.random.default_rng(161)
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)

    def noise(sx, sy):
        """Smooth noise from 0 to 1 with cells of sx by sy pixels."""
        small = Image.fromarray((rng.random((max(2, n // sy), max(2, n // sx))) * 255).astype(np.uint8))
        return np.asarray(small.resize((n, n), Image.BICUBIC), np.float32) / 255

    folds = 0.74 + 0.2 * noise(26, 210) + 0.16 * noise(60, 120)
    weave = 0.96 + 0.05 * ((xx.astype(int) + yy.astype(int)) % 2) + 0.03 * rng.random((n, n))
    cloth = (folds * weave)[..., None]

    def flat_colour(c):
        return np.ones((n, n, 3), np.float32) * np.array(c, np.float32)

    def where(mask, a, b):
        return np.where(mask[..., None], flat_colour(a), b)

    def dots(base, spot, step, r):
        row = np.floor(yy / step)
        u, v = (xx + row % 2 * step / 2) % step - step / 2, yy % step - step / 2
        return where(u * u + v * v < r * r, spot, flat_colour(base))

    def flowers(base, petal, heart, step):
        u, v = (xx + np.floor(yy / step) % 2 * step / 2) % step - step / 2, yy % step - step / 2
        r, a = np.hypot(u, v), np.arctan2(v, u)
        leaf = where((np.abs(u + v) < 4) & (r < step * 0.46), (74, 120, 70), flat_colour(base))
        return where(r < step * 0.09, heart, where(r < step * (0.24 + 0.08 * np.cos(5 * a)), petal, leaf))

    steel = flat_colour((176, 180, 184)) * (0.9 + 0.12 * noise(300, 4) + 0.05 * noise(90, 90))[..., None]
    wood = flat_colour((214, 184, 142)) * (0.86 + 0.16 * noise(260, 6) + 0.06 * noise(80, 30))[..., None]
    denim = flat_colour((52, 84, 132)) * (0.86 + 0.22 * noise(70, 190) + 0.1 * rng.random((n, n)))[..., None]
    stripes = where((yy % 34) < 12, (34, 58, 96), flat_colour((238, 236, 228)))
    art = steel.copy()

    def fill(box, look):
        x0, y0, x1, y1 = box
        art[y0:y1, x0:x1] = look[y0:y1, x0:x1]

    fill((0, 24, 265, 440), dots((178, 34, 44), (246, 238, 230), 15, 3.6) * cloth)
    fill((262, 30, 442, 412), flat_colour((226, 136, 96)) * cloth)
    fill((440, 24, 705, 440), flowers((240, 226, 186), (206, 62, 60), (250, 206, 90), 46) * cloth)
    fill((440, 170, 705, 220), flat_colour((190, 60, 62)) * cloth)
    fill((672, 55, 985, 240), stripes * cloth)
    fill((706, 240, 985, 400), stripes * cloth)
    fill((20, 440, 285, 812), wood)
    fill((287, 412, 460, 792), flowers((244, 242, 236), (60, 132, 160), (250, 206, 90), 58) * cloth)
    fill((458, 452, 716, 758), flat_colour((44, 46, 50)) * cloth)
    fill((434, 540, 716, 758), flat_colour((44, 46, 50)) * cloth)
    fill((712, 400, 960, 640), denim)
    fill((680, 640, 960, 860), denim)
    fill((36, 812, 158, 1012), flat_colour((40, 104, 98)) * cloth)
    fill((166, 812, 288, 1012), flat_colour((198, 198, 196)) * cloth)
    im = Image.fromarray(np.clip(art, 0, 255).astype(np.uint8))
    im.transpose(Image.FLIP_TOP_BOTTOM).save(path, quality=92)


WORKS = {
    "gas_pump": (pump, "gas_pump_1_diff.jpg"),
    "ticket_machine": (ticket_machine, "ticket_machine_0_diff.jpg"),
    "clothes_rack_a": (clothes, "clothes_rack_a_0_diff.jpg"),
    "clothes_rack_b": (clothes, "clothes_rack_b_0_diff.jpg"),
}

if __name__ == "__main__":
    for name in sys.argv[2:] or WORKS:
        paint, file = WORKS[name]
        paint(os.path.join(sys.argv[1], name, file))
