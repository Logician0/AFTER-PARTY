"""Draws the map icon sheet (D-159): white Maki symbols (CC0, github.com/mapbox/maki) on coloured discs.

usage: python3 tools/art/map_icons.py <folder of maki pngs, 120 px> Assets/_Game/Art/UI/Map/MapIcons.png
The order is the order of the MapIcon enum in Assets/_Game/Scripts/UI/Map/MapData.cs.
"""
import sys
from PIL import Image, ImageDraw

CELL, COLUMNS, ROWS, SS = 128, 8, 6, 4
RED, ORANGE, GOLD, GREEN = (200, 52, 52), (226, 120, 38), (214, 160, 24), (58, 142, 70)
TEAL, BLUE, PURPLE, PINK, GREY, BROWN = (24, 140, 140), (44, 106, 190), (124, 70, 184), (204, 74, 140), (86, 94, 106), (140, 98, 60)
ICONS = [
    ("player", None), ("marker", None), ("objective", None), ("north", None),
    ("home", (20, 150, 90)), ("car", GREY), ("shop", GREEN), ("grocery", GREEN),
    ("clothing-store", PINK), ("mobile-phone", BLUE), ("pharmacy", RED), ("hospital", RED), ("restaurant", ORANGE), ("fast-food", ORANGE), ("cafe", BROWN), ("bar", PURPLE),
    ("nightclub", PURPLE), ("casino", PURPLE), ("lodging", BLUE), ("theatre", PURPLE), ("bank", GREEN), ("rail-metro", BLUE), ("fuel", GREY), ("car-repair", GREY),
    ("police", BLUE), ("fire-station", RED), ("town-hall", GREY), ("industry", GOLD), ("warehouse", BROWN), ("communications-tower", GREY), ("airfield", BLUE), ("heliport", GREY),
    ("harbor", TEAL), ("golf", GREEN), ("monument", BROWN), ("waterfall", TEAL), ("mountain", GREY), ("lighthouse", TEAL), ("beach", GOLD), ("farm", BROWN),
    ("park", GREEN), ("playground", GREEN), ("town", BROWN), ("shelter", GREY), ("swimming", TEAL), ("viewpoint", TEAL), ("danger", RED), ("star", GOLD),
]


def shape(points, fill, edge=(18, 20, 24, 255), width=7):
    n = CELL * SS
    im = Image.new("RGBA", (n, n))
    d = ImageDraw.Draw(im)
    p = [(x * n, y * n) for x, y in points]
    d.line(p + p[:2], fill=edge, width=width * SS * 2, joint="curve")
    d.polygon(p, fill=fill)
    return im.resize((CELL, CELL), Image.LANCZOS)


def cell(name, colour, folder):
    n = CELL * SS
    if name == "player":
        return shape([(0.5, 0.1), (0.82, 0.86), (0.5, 0.68), (0.18, 0.86)], (255, 255, 255, 255))
    if name == "objective":
        return shape([(0.5, 0.12), (0.88, 0.5), (0.5, 0.88), (0.12, 0.5)], (255, 204, 51, 255))
    im = Image.new("RGBA", (n, n))
    d = ImageDraw.Draw(im)
    if name == "marker":  # a pin whose tip is the middle of the cell's lower edge region
        im = Image.open(f"{folder}/marker.png").convert("RGBA").resize((int(n * 0.86),) * 2, Image.LANCZOS)
        out = Image.new("RGBA", (n, n))
        for grow, colour in ((1.0, (255, 255, 255, 255)), (0.8, (184, 92, 255, 255))):
            size = int(im.width * grow)
            solid = Image.new("RGBA", (size, size), colour)
            out.paste(solid, ((n - size) // 2, (n - size) // 2 - int(n * (1 - grow) * 0.1)), im.resize((size, size)).getchannel("A"))
        ImageDraw.Draw(out).ellipse([n * 0.42, n * 0.3, n * 0.58, n * 0.46], fill=(255, 255, 255, 255))
        return out.resize((CELL, CELL), Image.LANCZOS)
    r = n * 0.46
    box = lambda q: [n / 2 - q, n / 2 - q, n / 2 + q, n / 2 + q]
    if name == "north":
        d.ellipse(box(r * 0.86), fill=(18, 20, 24, 235))
        w = int(n * 0.075)
        d.line([(n * .37, n * .68), (n * .37, n * .32), (n * .63, n * .68), (n * .63, n * .32)], fill=(255, 255, 255, 255), width=w, joint="curve")
        return im.resize((CELL, CELL), Image.LANCZOS)
    d.ellipse(box(r), fill=(255, 255, 255, 255))
    d.ellipse(box(r * 0.9), fill=colour + (255,))
    glyph = Image.open(f"{folder}/{name}.png").convert("RGBA")
    size = int(n * 0.54)
    alpha = glyph.getchannel("A").resize((size, size), Image.LANCZOS)
    im.paste(Image.new("RGBA", (size, size), (255, 255, 255, 255)), ((n - size) // 2,) * 2, alpha)
    return im.resize((CELL, CELL), Image.LANCZOS)


sheet = Image.new("RGBA", (CELL * COLUMNS, CELL * ROWS))
assert len(ICONS) == COLUMNS * ROWS, len(ICONS)
for i, (name, colour) in enumerate(ICONS):
    sheet.paste(cell(name, colour, sys.argv[1]), (i % COLUMNS * CELL, i // COLUMNS * CELL))
sheet.save(sys.argv[2])
