"""Lays the minimap pictures of tools/unity.sh map over the views from the same places (docs/screenshots/map_*.png)."""
from pathlib import Path
from PIL import Image

folder = Path("docs/screenshots")
for mini in sorted(folder.glob("map_mini_*.png")):
    name = mini.stem.removeprefix("map_mini_")
    top = Image.open(mini).convert("RGBA")
    view = Image.open(folder / f"map_view_{name}.png").convert("RGBA").resize(top.size, Image.LANCZOS)
    view.alpha_composite(top)
    view.convert("RGB").save(folder / f"minimap_{name}.png")
