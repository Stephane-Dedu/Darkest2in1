"""The separate parts of big prefabs on a sheet: inside.py out.png columns size bundles name[@yaw]..."""
import sys

import bundles
import look

out, columns, size = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
library = bundles.Bundles(*sys.argv[4].split(','))
cells = []
for name in sys.argv[5:]:
    name, _, turn = name.partition('@')
    found = {}
    for p in library.parts(name):
        found.setdefault(p[0], []).append(p)
    for part, group in found.items():
        image, box = look.picture(group, size, float(turn or 0))
        if box is None or min(sorted(box)[1:]) < .15:
            continue
        cells.append((f'{part} ' + ' '.join(f'{v:.1f}' for v in box), image))
print(len(cells), look.sheet(out, columns, cells))
