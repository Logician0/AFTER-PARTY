#!/usr/bin/env python3
"""Size report (Bible 30.1). Writes docs/SIZE_REPORT.md with asset folder sizes and build sizes.

Usage: python3 tools/size_report.py
"""
from datetime import date
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GB = 1024 ** 3
BUILD_TARGET_GB, BUILD_CEILING_GB = 25.0, 40.0  # Bible 2.7

# Asset folders mapped to the Bible 30.1 budget rows (target GB, ceiling GB).
BUDGET = {
    "Terrain data": (["Assets/_Game/Scenes/World"], 2, 4),
    "Environment art": (["Assets/_Game/Art/Environment", "Assets/_Game/Art/Textures", "Assets/_Game/Art/Materials"], 6, 10),
    "Buildings and items": (["Assets/_Game/Art/Buildings", "Assets/_Game/Art/Items"], 1.5, 3),
    "Characters, creatures": (["Assets/_Game/Art/Characters", "Assets/_Game/Art/Creatures"], 3, 5),
    "Vehicles": (["Assets/_Game/Art/Vehicles"], 0.7, 1.5),
    "Audio": (["Assets/_Game/Audio"], 2, 4),
    "VFX and UI": (["Assets/_Game/Art/VFX", "Assets/_Game/Art/UI"], 0.5, 1),
    "Owner cutscene videos": (["Assets/StreamingAssets/Cutscenes"], 3, 6),
}


def folder_size(path: Path) -> int:
    if not path.exists():
        return 0
    return sum(f.stat().st_size for f in path.rglob("*")
               if f.is_file() and not f.name.startswith("._") and f.suffix != ".meta")


def fmt(n: int) -> str:
    return f"{n / GB:.2f} GB" if n >= GB / 10 else f"{n / 1024 ** 2:.1f} MB"


def main() -> None:
    lines = [f"# Size Report ({date.today().isoformat()})", "",
             "Source asset sizes are raw files in the project; built sizes are smaller after compression.", "",
             "| Budget row | Source size | Target | Ceiling | Status |", "|---|---|---|---|---|"]
    for name, (folders, target, ceiling) in BUDGET.items():
        size = sum(folder_size(ROOT / f) for f in folders)
        status = "OVER CEILING" if size > ceiling * GB else "over target" if size > target * GB else "ok"
        lines.append(f"| {name} | {fmt(size)} | {target} GB | {ceiling} GB | {status} |")

    lines += ["", "| Build | Size | Status |", "|---|---|---|"]
    builds = ROOT / "Builds"
    found = False
    for build in sorted(p for p in builds.iterdir() if p.is_dir()) if builds.exists() else []:
        found = True
        size = folder_size(build)
        status = ("OVER CEILING" if size > BUILD_CEILING_GB * GB
                  else "over target" if size > BUILD_TARGET_GB * GB else "ok")
        lines.append(f"| {build.name} | {fmt(size)} | {status} |")
    if not found:
        lines.append("| (no builds yet) | | |")

    out = ROOT / "docs" / "SIZE_REPORT.md"
    out.write_text("\n".join(lines) + "\n")
    print("\n".join(lines))
    print(f"\nWrote {out.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
