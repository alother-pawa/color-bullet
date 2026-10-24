"""Cuts the effect animations FeelDirector plays out of BDragon1727's "Free Effect Bullet Impact Explosion 32x32".

Usage: python build_fx.py <pack dir> <output dir>      (output: Assets/Resources/Fx)
Each effect is a horizontal strip of 32x32 frames, <effect>-<colour>.png; FeelDirector slices it by height.
The pack's sheets are 20x16 cells of 32 px; an effect is a run of frames on one row. Its "Red" sheet stands for the
game's red, "Yellow" for its orange and for the white player's plain gun.
"""
import sys
from pathlib import Path

from PIL import Image

CELL = 32
SHEET = "{} Effect Bullet Impact Explosion 32x32.png"
COLOURS = {"orange": "Yellow", "purple": "Purple", "red": "Red"}

# effect -> (row, first column, frames)
EFFECTS = {
    "hit": (11, 16, 4),     # spike flash opening into a ring
    "death": (12, 16, 4),   # blast opening into a ring
    "power": (7, 16, 4),    # orb turning into a widening crosshair ring
    "muzzle": (10, 2, 3),   # star flash
}
EXTRA = {
    "muzzle-white": ("Yellow", 10, 2, 3),
    "player-hit": ("Red", 13, 6, 4),  # crackle
}


def strip(sheet: Image.Image, row: int, column: int, frames: int) -> Image.Image:
    out = Image.new("RGBA", (frames * CELL, CELL))
    for i in range(frames):
        x = (column + i) * CELL
        out.alpha_composite(sheet.crop((x, row * CELL, x + CELL, (row + 1) * CELL)), (i * CELL, 0))
    return out


def main(pack: Path, out: Path) -> None:
    out.mkdir(parents=True, exist_ok=True)
    sheets = {}

    def sheet(name: str) -> Image.Image:
        if name not in sheets:
            sheets[name] = Image.open(pack / SHEET.format(name)).convert("RGBA")
        return sheets[name]

    jobs = {f"{e}-{c}": (s, *spec) for e, spec in EFFECTS.items() for c, s in COLOURS.items()}
    jobs.update(EXTRA)
    for name, (source, row, column, frames) in sorted(jobs.items()):
        strip(sheet(source), row, column, frames).save(out / f"{name}.png")
        print(f"{name}.png  <- {source} row {row} col {column} x{frames}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(Path(sys.argv[1]), Path(sys.argv[2]))
