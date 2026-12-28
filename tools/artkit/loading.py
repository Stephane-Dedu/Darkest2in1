"""The loading pages' pictures: parts of the regions' own rooms, drawn large by the stand-in, as the pack "loading".

    python loading.py <folder with the drawings> <out folder>

The drawings: in the stand-in, one room a run, `DRAFT=1.875 LEAN=0 run L-<name> zone=<region> go peace film=.3 nogate look=<room>
raw=L-<name>` gives `L-<name>-scene.png`, 3600 x 1350. Then `pack.py write <out folder> <packs>/loading`.
"""
import os
import sys

import numpy as np
from PIL import Image

import fresh

# the room, and where in its 1920 pixels the 1280 begin that fill the page
PICK = {'dd2_city': [('city-court', 360), ('city-pyre', 200), ('city-gallows', 420)],
        'dd2_farm': [('farm-feast', 300), ('farm-yard', 170), ('farm-barricade', 470)],
        'dd2_forest': [('forest-coven', 510), ('forest-aqueduct', 260), ('forest-checkpoint', 440)],
        'dd2_coast': [('coast-loft', 100), ('coast-garden', 380), ('coast-strand', 240), ('coast-stones', 140)]}


def cut(drawing, left):
    s = drawing.width / 1920
    part = drawing.crop((round(left * s), 0, round((left + 1280) * s), drawing.height)).resize((2400, 1352), Image.LANCZOS)
    return np.dstack([np.asarray(part), np.full((1352, 2400), 255, np.uint8)])


if __name__ == '__main__':
    drawings, out = sys.argv[1:3]
    os.makedirs(out, exist_ok=True)
    for region, rooms in PICK.items():
        for n, (name, left) in enumerate(rooms):
            with open(f'{out}/{region}-{n}.dd3t', 'wb') as file:
                file.write(fresh.paint_file(cut(Image.open(f'{drawings}/L-{name}-scene.png').convert('RGB'), left), levels=2))
            print(region, n, name)
