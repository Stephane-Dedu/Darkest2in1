#!/usr/bin/env python3
"""What a DD1 monster is drawn from.   python parts.py <family> [state] -> look: a sheet of its parts with their names and a grid of dots every 100

Every part by itself, as `wrap.Part` sees it, so that places on it can be read off."""
import os, sys
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__))]
import paths  # noqa: F401
import numpy as np, spine
from PIL import Image, ImageDraw


def sheet(family, state, wide=1900, back=(120, 120, 125)):
    stem = f"{os.environ['DD1_MONSTERS']}/{family}/anim/{family}.sprite.{state}"
    r = spine.atlas(open(stem + '.atlas').read()); r = r[0] if isinstance(r, tuple) else r
    pic = Image.open(stem + '.png').convert('RGBA')
    ims = []
    for n, a in r.items():
        p = Image.fromarray(np.asarray(spine.region_picture(pic, a)).astype(np.uint8), 'RGBA')
        b = Image.new('RGB', (p.width + 6, p.height + 20), back); b.paste(p, (0, 16), p); d = ImageDraw.Draw(b)
        for x in range(0, p.width, 50):
            d.line((x, 16, x, 16 + p.height), fill=(0, 190, 190) if x % 100 == 0 else (90, 140, 140)); x % 100 or d.text((x + 1, 16), str(x), fill=(255, 255, 0))
        for y in range(0, p.height, 50):
            d.line((0, y + 16, p.width, y + 16), fill=(0, 190, 190) if y % 100 == 0 else (90, 140, 140)); y % 100 or d.text((1, y + 17), str(y), fill=(255, 255, 0))
        d.text((2, 2), f'{n} {p.width}x{p.height}', fill=(255, 255, 255)); ims.append(b)
    ims.sort(key=lambda i: -i.height)
    out, x, y, h = [], 0, 0, 0
    for i in ims:
        if x + i.width > wide: x, y, h = 0, y + h + 6, 0
        out.append((i, x, y)); x += i.width + 6; h = max(h, i.height)
    im = Image.new('RGB', (wide, y + h), (30, 30, 30))
    for i, x, y in out: im.paste(i, (x, y))
    return im


if __name__ == '__main__':
    sheet(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else 'combat').save(sys.argv[3] if len(sys.argv) > 3 else '/tmp/parts.png')
