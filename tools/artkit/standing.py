"""Heroes from head to foot for the hero page, cut from photographs of their models.

  python standing.py folder photo.png …

The photographs come from the stand-in's order `standing=`: five units wide and high, everybody else left out, the feet an
eighth of a unit above the lower edge. Each picture keeps its name and is cut to the hero and the shadow under his feet. It
has 200 pixels for a unit, his feet in the middle and FEET pixels above its lower edge (`Art.Standing` in the mod counts
on all three).
What comes out shows the game's own models: it belongs into the private folder of hero models, never into this repository.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

UNIT, WIDE, BELOW, FEET = 200, 5, .125, 24


def standing(photo):
    """The photograph, cut out, with a shadow on the floor."""
    pixels = np.asarray(photo.convert('RGBA'), np.float32) / 255
    solid = Image.fromarray((pixels * 255 + .5).astype(np.uint8), 'RGBA')   # laid on black already: shrinks without a seam
    small = solid.resize((WIDE * UNIT, WIDE * UNIT), Image.BOX)
    pixels = np.asarray(small, np.float32) / 255
    cover = pixels[..., 3]
    floor = WIDE * UNIT - round(BELOW * UNIT)
    rows, columns = np.nonzero(cover > .02)
    left, right, top = columns.min(), columns.max() + 1, rows.min()
    # Whoever stands there darkens the floor: as wide as what is near it.
    near = np.nonzero(cover[floor - UNIT // 2:floor].max(axis=0) > .3)[0]
    middle, half = (near.min() + near.max()) / 2, max(40., (near.max() - near.min()) / 2)
    y, x = np.mgrid[0:cover.shape[0], 0:cover.shape[1]]
    away = ((x - middle) / (half * 1.12)) ** 2 + ((y - floor + 2) / (FEET * .62)) ** 2
    shade = Image.fromarray((np.clip(1.25 - away, 0, 1) * 178).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))
    shadow = np.asarray(shade, np.float32) / 255
    whole = cover + shadow * (1 - cover)
    colours = pixels[..., :3] / np.maximum(whole, 1e-3)[..., None]
    # As much on one side of the feet as on the other: whoever draws it puts its middle where the hero shall stand.
    margin, middle = 6, round(middle)
    reach = min(max(middle - left, right - middle) + margin, middle, cover.shape[1] - middle)
    picture = np.dstack([np.clip(colours, 0, 1), whole])[max(0, top - margin):floor + FEET, middle - reach:middle + reach]
    return Image.fromarray((picture * 255 + .5).astype(np.uint8), 'RGBA')


if __name__ == '__main__':
    os.makedirs(sys.argv[1], exist_ok=True)
    for path in sys.argv[2:]:
        picture = standing(Image.open(path))
        out = os.path.join(sys.argv[1], os.path.basename(path))
        picture.save(out, optimize=True)
        print(f'{out}: {picture.width} x {picture.height}, {os.path.getsize(out) // 1024} KB')
