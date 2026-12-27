"""Quick pictures of DD2's models, many on a sheet: look.py out.png columns size bundle[,bundle] name..."""
import sys

import numpy as np
from PIL import Image, ImageDraw

import soft

_seen = {}


def texture(reader, limit=1024):
    """A texture as float colours 0..1 in rows from the top, no larger than limit."""
    key = (id(reader.assets_file), reader.path_id, limit)
    if key not in _seen:
        image = reader.read().image.convert('RGBA')
        if image.width > limit:
            image = image.resize((limit, limit * image.height // image.width), Image.BOX)
        _seen[key] = np.asarray(image, np.float32) / 255
    return _seen[key]


def picture(parts, size=300, yaw=0., pitch=12., back=(70, 74, 82), bright=1.6, skip=True):
    parts = [p for p in parts if p[1] is not None and len(p[4])]
    if skip:
        parts = [p for p in parts if p[2] is not None and not any(w in (p[0] + p[5][0]).lower() for w in
                 ('vfx', 'smoke', 'glow', 'collider', 'collision', 'shadow'))]
    if not parts:
        return Image.new('RGB', (size, size), (90, 0, 0)), None
    everything = np.concatenate([p[1][np.unique(p[4])] for p in parts])
    low, high = everything.min(0), everything.max(0)
    centre, reach = (low + high) / 2, max(high - low) * .5
    a, b = np.radians(yaw), np.radians(pitch)
    turn = np.array([[np.cos(a), 0, -np.sin(a)], [0, 1, 0], [np.sin(a), 0, np.cos(a)]])
    tilt = np.array([[1, 0, 0], [0, np.cos(b), np.sin(b)], [0, -np.sin(b), np.cos(b)]])
    view = tilt @ turn
    flat = (everything - centre) @ view.T
    reach = max(np.abs(flat[:, :2]).max(), 1e-3)
    scale = size * .47 / reach
    big = soft.Picture(size * 2, size * 2)
    start = []
    for p in parts:
        q = (p[1] - centre) @ view.T
        v = np.column_stack([size + q[:, 0] * scale * 2, size - q[:, 1] * scale * 2, q[:, 2], np.ones(len(q))])
        alpha = p[5][4].get('_AlphaClip', 0) or p[5][4].get('_Surface', 0)
        start.append(big.draw(v, p[4]))
    colour = np.zeros((size * 2, size * 2, 3), np.float32) + np.array(back, np.float32) / 255
    for first, p in zip(start, parts):
        mine = (big.face >= first) & (big.face < first + len(p[4]))
        if not mine.any():
            continue
        t = p[4][big.face[mine] - first]
        w = big.bary[mine][:, :, None]
        uv = (p[2][t] * w).sum(1)
        name, reader, tint, tiling, _, _ = p[5]
        base = np.ones((len(uv), 4), np.float32) if reader is None else soft.sample(
            texture(reader), uv[:, 0] * tiling[0] + tiling[2], uv[:, 1] * tiling[1] + tiling[3])
        points = (p[1][t] * w).sum(1)
        e = p[1][t]
        n = np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0])
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        lamp = .72 + .28 * np.abs(n @ np.array([-.45, .6, -.66]))
        c = base[:, :3] * np.array(tint[:3], np.float32) * lamp[:, None] * bright
        cut = base[:, 3] < .4
        c = np.where(cut[:, None], colour[mine], c)
        colour[mine] = c
    image = Image.fromarray((colour.clip(0, 1) * 255).astype(np.uint8)).resize((size, size), Image.BOX)
    return image, (high - low)


def sheet(out, columns, cells):
    """cells: (words, picture)"""
    size = max(c[1].width for c in cells)
    rows = (len(cells) + columns - 1) // columns
    page = Image.new('RGB', (columns * (size + 4), rows * (size + 16)), (40, 0, 40))
    pen = ImageDraw.Draw(page)
    for i, (words, image) in enumerate(cells):
        x, y = i % columns * (size + 4), i // columns * (size + 16)
        page.paste(image, (x, y + 14))
        pen.text((x + 2, y + 1), words, fill=(255, 240, 90))
    page.save(out)
    return page.size


if __name__ == '__main__':
    import bundles
    out, columns, size, names = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[5:]
    library = bundles.Bundles(*sys.argv[4].split(','))
    if names and names[0].startswith('~'):
        words = names[0][1:].split(',')
        names = sorted(n for n in library.roots if any(w in n.lower() for w in words) and 'Combined' not in n and 'COLLISION' not in n)
    cells = []
    for name in names:
        turn = 0.
        if '@' in name:
            name, turn = name.split('@')
        try:
            image, box = picture(library.parts(name), size, float(turn))
        except Exception as error:
            print(name, repr(error)[:120])
            continue
        cells.append((f'{name} ' + (' '.join(f'{v:.1f}' for v in box) if box is not None else ''), image))
    print(len(cells), sheet(out, columns, cells))
