"""Triangle features of a DD2 hero mesh, for rule-based costume selection (used by kitbash.py).

Each triangle gets: centroid (x, y, z), uv centroid, dominant bone name, mean painted colour (r, g, b, 0..1)
and the hue/value of that colour. Rules are Python expressions over those names.
"""
import colorsys
import json
from pathlib import Path

import numpy as np
from PIL import Image

_CACHE = {}


def load(parts, name):
    if name in _CACHE:
        return _CACHE[name]
    d = json.loads((parts / f'{name}.json').read_text())
    col = np.asarray(Image.open(parts / d['textures']['col']).convert('RGB'), dtype=np.float32) / 255
    v = np.asarray(d['vertices'], dtype=np.float32); uv = np.asarray(d['uv'], dtype=np.float32)[:, :2]
    t = np.asarray(d['triangles'], dtype=np.int64).reshape(-1, 3)
    h, w = col.shape[:2]
    feats = []
    for a, b, c in t:
        cen = (v[a] + v[b] + v[c]) / 3
        # Paint sampled at the centroid and the three corners pulled 30% toward it.
        cols = []
        for p in ((uv[a] + uv[b] + uv[c]) / 3, uv[a] * .7 + .3 * (uv[b] + uv[c]) / 2,
                  uv[b] * .7 + .3 * (uv[a] + uv[c]) / 2, uv[c] * .7 + .3 * (uv[a] + uv[b]) / 2):
            x = min(w - 1, max(0, int(p[0] * w))); y = min(h - 1, max(0, int((1 - p[1]) * h)))
            cols.append(col[y, x])
        rgb = np.mean(cols, axis=0)
        wts = {}
        if d.get('indices') and d.get('weights'):
            for i in (a, b, c):
                for bi, ww in zip(d['indices'][i], d['weights'][i]):
                    if ww > 0: wts[bi] = wts.get(bi, 0) + ww
        bone = d['bones'][max(wts, key=wts.get)] if wts else ''
        hue, sat, val = colorsys.rgb_to_hsv(*rgb)
        feats.append(dict(x=float(cen[0]), y=float(cen[1]), z=float(cen[2]), u=float((uv[a][0] + uv[b][0] + uv[c][0]) / 3),
                          v=float((uv[a][1] + uv[b][1] + uv[c][1]) / 3), bone=bone, r=float(rgb[0]), g=float(rgb[1]),
                          b=float(rgb[2]), hue=hue * 360, sat=sat, val=val))
    _CACHE[name] = (d, t, feats)
    return _CACHE[name]


def select(parts, name, rule):
    d, t, feats = load(parts, name)
    code = compile(rule, '<rule>', 'eval')
    return d, [i for i, f in enumerate(feats) if eval(code, {}, dict(f))]


def grow(d, tris, keep, rule_mask=None, steps=1):
    """Add triangles sharing an edge (at welded positions) with the selection, to close small holes."""
    t = np.asarray(d['triangles']).reshape(-1, 3); v = d['vertices']
    canon = {}
    weld = [canon.setdefault(tuple(round(x, 3) for x in p), i) for i, p in enumerate(v)]
    edges = {}
    for i, tri in enumerate(t):
        for a, b in ((0, 1), (1, 2), (2, 0)):
            e = tuple(sorted((weld[tri[a]], weld[tri[b]])))
            edges.setdefault(e, []).append(i)
    sel = set(keep)
    for _ in range(steps):
        new = set(sel)
        for i in sel:
            tri = t[i]
            for a, b in ((0, 1), (1, 2), (2, 0)):
                for j in edges[tuple(sorted((weld[tri[a]], weld[tri[b]])))]:
                    if rule_mask is None or j in rule_mask:
                        new.add(j)
        sel = new
    return sorted(sel)
