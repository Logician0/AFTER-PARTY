"""Paints over real company names on downloaded textures (D-158): the fuel pump's signs say FUEL instead.
Run after tools/art/blender_sketchfab_props.py: python3 tools/art/unbrand.py <folder with the converted props>"""
import os
import random
import sys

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


if __name__ == "__main__":
    pump(os.path.join(sys.argv[1], "gas_pump", "gas_pump_1_diff.jpg"))
