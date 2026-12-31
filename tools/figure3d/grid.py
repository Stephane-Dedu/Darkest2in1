#!/usr/bin/env python3
"""DD1's drawings of a monster on a grid of its units:   python grid.py <family> <out.png> state[:only,slots] …   [box=x0,y0,x1,y1] [k=2] [step=50]"""
import os, sys
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__))]
import paths, dd1ref  # noqa: F401
from PIL import Image, ImageDraw
fam, out, *more = sys.argv[1:]
opt = dict(m.split('=') for m in more if '=' in m)
box, K, step = tuple(float(v) for v in opt.get('box', '-330,-40,330,560').split(',')), float(opt.get('k', 2)), int(opt.get('step', 50))
dd1ref.D = f"{os.environ['DD1_MONSTERS']}/{fam}/anim/{fam}.sprite."
ims = []
for s in [m for m in more if '=' not in m]:
    st, only = (s.split(':') + [''])[:2]
    im, sk, info, _ = dd1ref.drawn(st, 0., K=K, box=box, only=only.split(',') if only else None, back=(120, 120, 125))
    if 'info' in opt: print(st, list(sk.anims), {n: [round(float(v)) for v in (*p.min(0), *p.max(0))] for n, p in info.items()})
    d = ImageDraw.Draw(im)
    for x in range(int(box[0] // step * step), int(box[2]) + 1, step):
        X = (x - box[0]) * K; d.line((X, 0, X, im.height), fill=(0, 210, 210) if x % (2 * step) == 0 else (90, 145, 145)); d.text((X + 2, 2), str(x), fill=(255, 255, 0))
    for y in range(int(box[1] // step * step), int(box[3]) + 1, step):
        Y = (box[3] - y) * K; d.line((0, Y, im.width, Y), fill=(0, 210, 210) if y % (2 * step) == 0 else (90, 145, 145)); d.text((2, Y + 2), str(y), fill=(255, 255, 0))
    ims.append(im)
w = sum(i.width + 6 for i in ims); p = Image.new('RGB', (w, ims[0].height), (20, 20, 20)); x = 0
for i in ims: p.paste(i, (x, 0)); x += i.width + 6
p.save(out)
