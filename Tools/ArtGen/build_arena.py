"""Composes the arena background (floor + surrounding wall ring) from 0x72's 16x16 DungeonTileset II frames.

Usage: python build_arena.py <0x72 frames dir> <output png>
The arena is 40x20 tiles of floor with a 1-tile wall ring (42x22 tiles), one tile per world unit at 16 PPU,
matching the scene's wall colliders (+-20.5, +-10.5). Deterministic: the same seed gives the same image.
"""
import random
import sys
from pathlib import Path

from PIL import Image

TILE = 16
FLOOR_W, FLOOR_H = 40, 20
SEED = 7
# floor_1 is plain stone; the others carry cracks/details and are sprinkled sparsely.
FLOOR_WEIGHTS = {"floor_1": 88, "floor_2": 3, "floor_3": 3, "floor_5": 4, "floor_4": 1, "floor_6": 1}
# Darkens the floor so the six bright enemy colours and the white player stay the most readable things on screen.
FLOOR_SHADE = 0.82


def load(frames: Path, name: str) -> Image.Image:
    return Image.open(frames / f"{name}.png").convert("RGBA")


def shade(img: Image.Image, k: float) -> Image.Image:
    r, g, b, a = img.split()
    r, g, b = (c.point(lambda v: int(v * k)) for c in (r, g, b))
    return Image.merge("RGBA", (r, g, b, a))


def main(frames: Path, out: Path) -> None:
    rng = random.Random(SEED)
    names, weights = zip(*FLOOR_WEIGHTS.items())
    floors = {n: shade(load(frames, n), FLOOR_SHADE) for n in names}
    wall_mid, wall_cap = load(frames, "wall_mid"), load(frames, "wall_top_mid")
    # Side walls are seen edge-on: a thin cap strip on the floor side, the void beyond.
    side_l, side_r = load(frames, "wall_outer_mid_left"), load(frames, "wall_outer_mid_right")

    w, h = FLOOR_W + 2, FLOOR_H + 2
    img = Image.new("RGBA", (w * TILE, h * TILE), (24, 20, 37, 255))

    def put(tile: Image.Image, x: int, y: int) -> None:  # x, y in tiles, origin top-left
        img.alpha_composite(tile, (x * TILE, y * TILE))

    for y in range(1, h - 1):
        for x in range(1, w - 1):
            put(floors[rng.choices(names, weights)[0]], x, y)
    for y in range(1, h - 1):
        put(side_l, 0, y)
        put(side_r, w - 1, y)
    for x in range(w):
        put(wall_mid, x, 0)        # top: brick face looking into the arena
        put(wall_mid, x, h - 1)    # bottom: brick face, its cap overlaps the last floor row
        put(wall_cap, x, h - 2)

    out.parent.mkdir(parents=True, exist_ok=True)
    img.save(out)
    print(f"{out} {img.size[0]}x{img.size[1]}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(Path(sys.argv[1]), Path(sys.argv[2]))
