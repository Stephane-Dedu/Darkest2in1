#!/usr/bin/env python3
"""Share of black, light and colour of a painted figure against DD1's drawing, from the same side:   python measure.py <folder> [state]"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); folder = os.path.abspath(sys.argv[1]); sys.path[:0] = [folder, HERE]
import paths  # noqa: F401
import numpy as np, body, clips, see, dd1ref
dd1ref.D = os.path.join(os.environ['DD1_MONSTERS'], body.DD1, 'anim', body.DD1 + '.sprite.')
st = sys.argv[2] if len(sys.argv) > 2 else 'combat'
B = (0, 0, 255)
a = np.asarray(dd1ref.drawn(st, 0., K=1.6, box=body.SHEET, back=B)[0]).astype(float)
m = see.Painted(folder + '/out', body.NAME, body.RIG)
b = np.asarray(see.view(m, clips.REST, -55, **dict(body.CAMERA, size=(900, 900), line=body.CAMERA['high'] / 380., back=B))).astype(float)
for n, i in (('DD1   ', a), ('figure', b)):
    p = i.reshape(-1, 3)
    p = p[~((p[:, 2] > 90) & (p[:, 2] > p[:, 0] * 1.6 + 30))]
    l = p @ [.3, .59, .11]
    lit = p[l > 26]
    print(n, 'black %.0f %%' % (100 * (l < 26).mean()), 'light 10/50/90/98', np.percentile(lit @ [.3, .59, .11], (10, 50, 90, 98)).round().astype(int).tolist(), 'median', np.median(lit, 0).round().astype(int).tolist(), 'colourful %.2f' % ((lit.max(1) - lit.min(1)) / lit.max(1)).mean())
