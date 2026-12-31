"""The DD2 finish: a painted part as DD2's own artists would leave it.

DD2's two pages are of another kind than DD1's drawings. The ink is cut, not brushed: hard edges, and from the shaded side of every form tapered slashes
that run with it; the lit side stays clean and has a thin bright edge. The colour under it is dark and painted: warm where the light falls,
cool where it does not, and black areas keep a dark colour, so that a cut in them shows cloth and not a hole. Seams, hems and whatever
touches something else has a line.

    python do.py <folder> finish [names]     after export: the first time it paints the figure again and keeps its parts (4 to 7 minutes), then 2 to 5 minutes;
                                             with names only the parts that start so, on top of the last whole run

The figure's coat.py says what each part is made of: FINISH = [('how a name starts', 'cloth', {changes}), ...], the first that fits. It stands at the end,
under a line `# ---- finish ----`: what is changed below that line does not ask for new paint. What it writes are the
exported figure's own pages, out/<name>_colour.png and _ink.png; the ones before are kept beside them as drawn_colour.png and drawn_ink.png.

`Finish(part, stuff, ...).pages()` works on the surface, in centimetres: a part is what painter.Look holds (see keep()), a stuff one of STUFFS."""
import glob
import hashlib
import os
import pickle
import time

import paths  # noqa: F401
import cv2
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

import paint
import painter
import soft

unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)  # noqa: E731
smooth = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))  # noqa: E731
A = np.radians(-55.)                                     # whence the fight sees them, and the light it has there (BossPaint.Light)
SIDE, SEEN = np.array([np.cos(A), 0, -np.sin(A)]), np.array([np.sin(A), 0, np.cos(A)])
KEY = unit(.45 * SIDE + np.array([0, .62, 0]) + .64 * SEEN)

STUFFS = {
    # hues: five colours from shade to light, or 'own': made from what DD1 painted there (ramp); edge: the bright line, 'own' too; slash: how far, how wide, how close together the cuts are (cm); folds: long cuts for each square metre, in the light and in the dark;
    # own: how much of DD1's own hue a place keeps; pits: black spots narrower than this (cm) are spots, not shade: no slashes, no bright edge; band: light lies in bars across a flat face;
    # broad: how much of what DD1 painted light or dark over a wide place stays so; plain: the black comes from the form and not from DD1's ink (borrowed paint, small things);
    # low: how much of its light the floor's end of a figure keeps (.62);
    # keep: how much of DD1's own light stays, whatever the light does here (eyes, embers, lamps: 'kept')
    'cloth': dict(hues='own', edge='own', slash=(8., 1.2, 2.5), folds=(22, 46), long=(9, 26), soft=.30, own=.14),
    'leather': dict(hues='own', edge='own', slash=(3.6, .85, 1.7), deep=3.4, folds=(16, 40), long=(4, 10), soft=.16, own=.2),
    'hide': dict(hues='own', edge='own', slash=(5.5, 1.05, 2.1), folds=(10, 14), long=(5, 14), soft=.22, own=.8, pits=1.1, broad=.9),
    'hair': dict(hues='own', edge='own', slash=(3.4, .55, 1.15), folds=(60, 90), long=(9, 30), deep=5., soft=.12, own=.45, line=.4),
    'iron': dict(hues=[(12, 15, 23), (31, 38, 48), (56, 65, 74), (96, 106, 111), (156, 165, 163)], edge=(192, 199, 192), slash=(2.4, .6, 1.2), folds=(0, 0), long=(2, 5), soft=.12, own=.0, metal=1.),
    'plate': dict(hues=[(10, 13, 20), (25, 31, 41), (45, 53, 62), (80, 90, 96), (146, 156, 156)], edge=(186, 194, 190), slash=(5., 1., 1.9), folds=(0, 0), long=(3, 9), soft=.14, own=.4, metal=1., band=True),
    'brass': dict(hues=[(18, 19, 21), (43, 44, 35), (80, 77, 51), (126, 118, 76), (186, 175, 119)], edge=(222, 212, 160), slash=(4.5, .9, 1.7), folds=(0, 30), long=(4, 9), soft=.16, own=.15, metal=.45),
    'gold': dict(hues=[(22, 13, 13), (58, 37, 22), (106, 74, 35), (160, 118, 58), (218, 180, 108)], edge=(236, 208, 150), slash=(3., .7, 1.4), folds=(0, 0), long=(3, 8), soft=.14, own=.1, metal=.45),
    'wood': dict(hues=[(20, 11, 12), (50, 25, 18), (92, 48, 25), (140, 82, 42), (190, 126, 72)], edge=(222, 170, 116), slash=(3., .7, 1.3), folds=(60, 60), long=(3, 9), soft=.13, own=.15),
    'paper': dict(hues=[(34, 25, 25), (76, 58, 45), (116, 95, 67), (150, 128, 90), (184, 164, 120)], edge=(208, 192, 150), slash=(0, 0, 1), folds=(0, 0), long=(4, 9), soft=.07, own=.2),
    'skin': dict(hues=[(33, 20, 25), (72, 48, 43), (115, 85, 68), (156, 126, 98), (202, 177, 143)], edge=(224, 206, 176), slash=(1.6, .42, .85), folds=(0, 0), long=(2, 4), soft=.12, own=.2),
    'gem': dict(hues='own', edge='own', slash=(0, 0, 1), folds=(0, 0), long=(1, 2), soft=.05, own=.8, small=True, line=0., lift=.35),
    'kept': dict(hues='own', edge='own', slash=(0, 0, 1), folds=(0, 0), long=(1, 2), soft=.05, own=1., small=True, line=0., keep=.9),
    'meat': dict(hues=[(28, 8, 15), (70, 15, 21), (120, 36, 33), (166, 82, 64), (214, 162, 130)], edge=(232, 196, 166), slash=(3., .8, 1.5), folds=(0, 0), long=(3, 7), soft=.16, own=.35),
}


def ramp(rgb, ink):
    """Five colours from shade to light, and the bright edge, out of what DD1 painted on a part: its own hue, as dark as DD2 paints, purple where the
    light does not come, warm where it does."""
    lum = np.array([.30, .59, .11], np.float32)
    f = rgb[ink > .6].reshape(-1, 3)
    f = f if len(f) > 50 else rgb.reshape(-1, 3)
    l = f @ lum
    mid = np.median(f[(l >= np.percentile(l, 45)) & (l <= np.percentile(l, 92))], 0)
    top = float(np.clip(mid @ lum * 1.10 + .03, .20, .66))
    one = lambda c: np.asarray(c, float) / max(float(np.dot(c, lum)), 1e-3)  # noqa: E731
    out = []
    for part, cool, warm in ((.14, .60, 0), (.27, .32, 0), (.46, .08, 0), (.70, 0, .06), (1., 0, .20)):
        c = one(mid) * (1 - cool - warm) + one((.34, .20, .46)) * cool + one((1., .76, .52)) * warm
        out.append(np.clip(c * part * top, 0, 1) * 255)
    return out, mid, np.clip((one(mid) * .6 + one((1., .86, .72)) * .4) * min(.80, top * 1.35), 0, 1) * 255


def lines_of(P, F, crease=52.):
    """Points along the hems and sharp edges of a mesh, half a centimetre apart."""
    _, one = np.unique(np.round(P, 3), axis=0, return_inverse=True)
    f = one.reshape(-1)[F]
    keep = (f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])
    f, F = f[keep], F[keep]
    n = unit(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]))
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    at = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    t = np.tile(np.arange(len(f)), 3)
    key = np.sort(e, 1) @ np.array([len(P) + 1, 1])
    order = np.argsort(key, kind='stable')
    key, at, t = key[order], at[order], t[order]
    first = np.flatnonzero(np.r_[True, key[1:] != key[:-1]])
    many = np.diff(np.r_[first, len(key)])
    two = first[many == 2]
    sharp = two[(n[t[two]] * n[t[two + 1]]).sum(1) < np.cos(np.radians(crease))]
    out = []
    for i in np.r_[first[many == 1], sharp]:
        a, b = P[at[i, 0]], P[at[i, 1]]
        out.append(a + (b - a) * np.linspace(0, 1, max(2, int(np.linalg.norm(b - a) / .4) + 1))[:, None])
    return np.concatenate(out) if out else np.zeros((0, 3))


def _nearest(tree, places, reach):
    """How far the nearest of them is, 99 where none is within reach."""
    p = places.reshape(-1, 3)
    out = np.empty(len(p), np.float32)
    for a in range(0, len(p), 1 << 20):
        out[a:a + (1 << 20)] = np.minimum(tree.query(p[a:a + (1 << 20)], workers=2, distance_upper_bound=reach)[0], 99.)
    return out


class Finish:
    def __init__(s, d, stuff, lines=None, others=None, seed=0, low=.62, text=False):
        """d: the part. lines: points of its hems and creases (as modelled). others: a tree of everybody else's surface (as it stands).
        low: how dark the feet are."""
        s.m, s.cm, s.text, s.low = stuff, float(d['step']), text, stuff.get('low', low)      # a plain float: numpy's own would make every page twice as large
        s.rng = np.random.default_rng(seed)
        s.seed = seed
        on = d['on']
        s.own_ramp = ramp(d['rgb'][on], d['ink'][on]) if 'own' in (str(stuff['hues']), str(stuff['edge'])) else None
        s.pad = p = min(d['w'] // 2, int(12 / s.cm)) if d['wrap'] else 0
        round_ = lambda a: np.pad(a, ((0, 0), (p, p)) + ((0, 0),) * (a.ndim - 2), mode='wrap') if p else a  # noqa: E731
        s.near = ndimage.distance_transform_edt(~on, return_distances=False, return_indices=True) if not on.all() else None

        def full(v):
            a = np.zeros(on.shape + v.shape[1:], np.float32)
            a[on] = v
            return round_(a if s.near is None else a[s.near[0], s.near[1]])

        s.N, s.P, s.sky = full(d['N']), full(d['P']), full(d['sky'])
        s.Q = full(d['Q'])
        s.rgb, s.ink = (round_(a if s.near is None else a[s.near[0], s.near[1]]) for a in (d['rgb'], d['ink']))
        s.h, s.w = s.ink.shape
        s.lines, s.others = lines, others
        if 'own' in (str(stuff['hues']), str(stuff['edge'])):
            hues, s.mid, edge = s.own_ramp
            s.m = dict(stuff, hues=hues if isinstance(stuff['hues'], str) else stuff['hues'], edge=edge if isinstance(stuff['edge'], str) else stuff['edge'])
        for k in ('N', 'P', 'Q', 'sky', 'rgb', 'ink'):                       # a large part has fifteen million dots: nothing of it is kept twice
            d.pop(k)
        s.near = None
        s.on = round_(cv2.dilate(on.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool))        # what is looked at in the end, and a dot around it
        s.y, s.x = (np.indices((s.h, s.w), np.float32) * s.cm)

    def blur(s, a, cm):
        return cv2.GaussianBlur(a.astype(np.float32), (0, 0), max(.4, cm / s.cm), borderType=cv2.BORDER_REPLICATE)

    # ---- where the light is ----
    def measured(s):
        m = s.m
        ink = s.ink if not m.get('plain') else smooth(s.N @ KEY + .5 * (s.sky - .6) + .25 * (paint.noise(s.x / 3., s.y / 3., s.seed + 21).astype(np.float32) - .5), -.30, .10).astype(np.float32)
        K = s.blur(ink, m['soft'])
        B = (K > .5).astype(np.uint8)
        if not s.text:                                                       # no crumbs: DD2's knife leaves none
            for v in (0, 1):
                n, lab, st, _ = cv2.connectedComponentsWithStats((B == v).astype(np.uint8), connectivity=4)
                small = st[:, cv2.CC_STAT_AREA] < (.9 if m['slash'][1] > 1 else .35) / s.cm ** 2
                small[0] = False
                B[small[lab]] = 1 - v
        s.B = B.astype(bool)
        del K, ink
        s.lit, s.dark = cv2.distanceTransform(B, cv2.DIST_L2, 5) * s.cm, cv2.distanceTransform(1 - B, cv2.DIST_L2, 5) * s.cm
        s.d = s.lit - s.dark
        g = s.blur(s.d, .5)
        s.gy, s.gx = np.gradient(g)
        n = np.maximum(np.hypot(s.gx, s.gy), 1e-6)
        s.gx, s.gy = s.gx / n, s.gy / n
        Py, Px = np.gradient(s.P, axis=(0, 1))
        lx, ly = (Px @ KEY), (Py @ KEY)
        n = np.maximum(np.hypot(lx, ly), 1e-6)
        s.lx, s.ly = s.blur(lx / n, 1.5), s.blur(ly / n, 1.5)
        s.side = s.blur(s.gx * s.lx + s.gy * s.ly, .5)                       # > 0: the black lies on the side the light does not come from
        k = int(5 / s.cm) | 1
        s.room = cv2.dilate(s.lit, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k)))
        s.ndl = s.N @ KEY
        s.mass = cv2.dilate(s.dark, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k))) * 2 if m.get('pits') else None
        # which way the forms run: along the edges of the drawing, and where there are none, down the part
        gy, gx = np.gradient(s.blur(s.ink, .8))
        a, b, c = s.blur(gx * gx, 3.), s.blur(gx * gy, 3.), s.blur(gy * gy, 3.)
        calm = np.percentile(a + c, 60) + 1e-9
        hang = -1 if m.get('hangs') else 1                                   # a sleeve's folds hang from the arm, across the part; all others run down it
        s.way = .5 * np.arctan2(2 * b, a - c + hang * calm * 1.1) + np.pi / 2
        return s

    def combed(s, fine, far, seed):
        """Brush marks that run with the forms, -.5 to .5: noise drawn out along the way."""
        rng = np.random.default_rng(seed)
        n = cv2.resize(rng.random((max(2, int(s.h * s.cm / fine)), max(2, int(s.w * s.cm / fine))), np.float32), (s.w, s.h), interpolation=cv2.INTER_CUBIC)
        y0, x0 = np.indices((s.h, s.w), np.float32)
        v0, total, step = np.stack([np.cos(s.way), np.sin(s.way)], -1).astype(np.float32), n.copy(), max(1., far / s.cm / 20)
        for sign in (-1, 1):
            x, y, go = x0.copy(), y0.copy(), v0 * sign
            for _ in range(10):
                x, y = x + go[..., 0] * step, y + go[..., 1] * step
                v = cv2.remap(v0, x, y, cv2.INTER_NEAREST, borderMode=cv2.BORDER_REPLICATE)
                go = v * np.where((v * go).sum(-1, keepdims=True) < 0, -1, 1).astype(np.float32)
                total += cv2.remap(n, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        a, b = np.percentile(total, (3, 97))
        return np.clip((total - a) / max(b - a, 1e-6), 0, 1) - .5

    # ---- the knife ----
    def _along(s):
        """How far along the edge the nearest place of it lies, cm, for every dot."""
        run = np.zeros((s.h, s.w), np.float32)
        got = np.zeros((s.h, s.w), bool)
        lines, _ = cv2.findContours((~s.B).astype(np.uint8), cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
        for i, c in enumerate(lines):
            c = c[:, 0]
            if len(c) < 5:
                continue
            q = ndimage.uniform_filter1d(c.astype(np.float32), min(9, len(c)), axis=0, mode='wrap')
            t = np.r_[0, np.cumsum(np.hypot(*np.diff(q, axis=0).T))] * s.cm
            run[c[:, 1], c[:, 0]], got[c[:, 1], c[:, 0]] = t + 977. * i, True
        if not got.any():
            return run
        i = ndimage.distance_transform_edt(~got, return_distances=False, return_indices=True)
        return run[i[0], i[1]]

    def cuts(s):
        far, wide, step = s.m['slash']
        ink = np.clip(s.d / s.cm + .5, 0, 1)
        if far <= 0:
            return ink
        t = s._along()
        table = np.random.default_rng(s.seed + 5).random((4, 4096)).astype(np.float32)

        def teeth(depth, reach, wide, step, lean, shift):
            u = (t + depth * lean) / step + shift
            u = u + .35 * paint.noise(t / step / 1.7, np.zeros_like(t), s.seed + 3).astype(np.float32)
            k = np.floor(u)
            i = k.astype(np.int64) % 4096
            long_ = reach * (.35 + .65 * table[0, i] ** 1.3)
            half = wide * (.65 + .5 * table[1, i]) * .5 * np.clip(1 - depth / np.maximum(long_, .05), 0, 1) ** .85
            return np.where(half > 1e-4, (half - np.abs(u - k - .5) * step) / s.cm, -9.)               # > 0 in the tooth
        s.gx = s.gy = s.lx = s.ly = None
        shaded = smooth(s.side, .02, .35)
        reach = np.minimum(far, s.room * 1.5) * shaded
        if s.mass is not None:
            reach = reach * smooth(s.mass, s.m['pits'], s.m['pits'] * 3)
        black = teeth(np.maximum(s.lit, 0), reach, wide, step, .55, 0.)
        ink = np.where(s.B, np.minimum(ink, np.clip(.5 - black, 0, 1)), ink)
        pale = teeth(np.maximum(s.dark, 0), np.minimum(far * .5, s.room * .9 + .4) * (.25 + .75 * shaded), wide * .62, step, -.55, .5)
        return np.where(~s.B, np.maximum(ink, np.clip(pale + .5, 0, 1)), ink)

    def _strokes(s, many, long_, wide, where, ink):
        """Long cuts that run with the forms. where: how likely a place is."""
        area = s.h * s.w * s.cm ** 2 / 1e4
        n = s.rng.poisson(many * area)
        out = np.zeros((s.h, s.w), np.uint8)
        w = np.maximum(where, 0).reshape(-1)
        if not n or w.sum() <= 0:
            return out
        cum = np.cumsum(w, dtype=np.float64)
        at = np.searchsorted(cum, s.rng.random(n) * cum[-1])
        for y, x in zip(*np.divmod(at, s.w)):
            L, W, bend = s.rng.uniform(*long_) / s.cm, s.rng.uniform(.6, 1.15) * wide / s.cm, s.rng.normal(0, .004)
            pts = []
            for way in (-1, 1):
                q, go, line = np.array([x, y], float), None, []
                for k in range(int(L / 2 / 2)):
                    i, j = int(np.clip(q[1], 0, s.h - 1)), int(np.clip(q[0], 0, s.w - 1))
                    a = s.way[i, j]
                    v = np.array([np.cos(a), np.sin(a)])
                    go = v * way * (1 if v[1] >= 0 else -1) if go is None else unit(go * .8 + v * (1 if v @ go > 0 else -1) * .2)
                    go = go + np.array([-go[1], go[0]]) * bend
                    q = q + go * 2
                    if not (0 <= q[0] < s.w and 0 <= q[1] < s.h) or where[int(q[1]), int(q[0])] <= 0:
                        break
                    line.append(q)
                pts = pts[::-1] + line if way < 0 else pts + line
                pts = pts[::-1] if way < 0 and False else pts
                if way < 0:
                    pts = line[::-1] + [np.array([x, y], float)]
            if len(pts) < 5:
                continue
            p = np.array(pts)
            v = unit(np.gradient(p, axis=0))
            u = np.linspace(0, 1, len(p))
            half = (W / 2 * np.minimum(1, len(p) * 2 / (L * .5)) * np.sin(np.pi * u ** .62) ** .9)[:, None]
            nrm = np.stack([-v[:, 1], v[:, 0]], 1)
            poly = np.concatenate([p + nrm * half, (p - nrm * half)[::-1]])
            cv2.fillPoly(out, [np.round(poly * 16).astype(np.int32)], 255, lineType=cv2.LINE_AA, shift=4)
        return out

    def pages(s):
        s.measured()
        m, cm = s.m, s.cm
        ink = s.cuts()
        dark_folds = np.zeros_like(ink)
        if m['folds'][0]:
            k = s._strokes(m['folds'][0], m['long'], m['slash'][1] * .62, (s.lit > 1.) * (1.2 - s.ndl), ink) / 255.
            ink = np.minimum(ink, 1 - k)
        if m['folds'][1]:
            open_ = (s.dark > m['slash'][1] * .8) * (s.dark < m.get('deep', 99.)) * np.clip(s.sky * 1.2 - .1, 0, 1) * np.clip(.55 + s.ndl, .08, 1) ** 1.5
            dark_folds = s._strokes(m['folds'][1], (m['long'][0] * 1.2, m['long'][1] * 1.5), m['slash'][1] * .75, open_, ink) / 255.
            ink = np.maximum(ink, dark_folds)

        # From here on every dot is on its own: only those that are looked at, one after the other. A large part fills a fifth of its picture.
        here = s.on
        full, ink = ink, ink[here]
        lum = np.array([.30, .59, .11], np.float32)
        x, y, lit, dark_side, room, ndl, sky = (a[here] for a in (s.x, s.y, s.lit, s.B, s.room, s.ndl, s.sky))
        hills = lambda size, seed: np.concatenate([paint.noise(x[a:a + (1 << 20)] / size, y[a:a + (1 << 20)] / size, s.seed + seed).astype(np.float32) for a in range(0, len(x), 1 << 20)])  # noqa: E731
        # hems, creases, and what touches something else
        far_ = np.full(len(x), 99., np.float32)
        edge = _nearest(cKDTree(s.lines), s.Q[here], 6.) if s.lines is not None and len(s.lines) else far_
        s.Q = None
        thick = m.get('line', {'cloth': .85, 'leather': .7, 'hide': .7}.get(m.get('name'), .55) if not s.text else .5)
        wob = .7 + .6 * hills(5., 8)
        if thick > 0:
            ink = np.minimum(ink, np.clip((edge - thick * wob) / cm + .5, 0, 1))
        P, N = s.P[here], s.N[here]
        s.P = s.N = None
        touch = far_
        if s.others is not None:
            touch = _nearest(s.others, P, 8.)
            if not m.get('small'):
                ink = np.minimum(ink, np.clip((touch - .55 * wob) / cm + .5, 0, 1))

        # ---- colour ----
        light = s.rgb @ lum
        own = (s.blur(light, .25) - s.blur(np.where(s.B, light, s.blur(light * s.B, 3.) / np.maximum(s.blur(s.B, 3.), .05)), 3.))[here]
        streak = (s.combed(.55, 7., s.seed + 1) * .6 + s.combed(1.6, 12., s.seed + 2) * .4)[here]
        swell = np.clip(lit / (room + .4), 0, 1) ** .7
        form = .40 * smooth(ndl, -.35, .95) + .22 * np.clip(sky, 0, 1) + .38 * swell
        if m.get('metal'):                                                   # a hard streak of light, and a dull one that comes from below
            H = unit(KEY + SEEN)
            nh, up = N @ H, N @ unit(np.array([.25, -.5, .4]))
            bar = 1. if not m.get('band') else smooth(np.sin((x * .8 + y * .6) / (.5 * min(s.h, s.w) * cm) * 2 * np.pi + streak * .8), .62, .74)
            shine = smooth(nh + streak * .05, .87, .91) * bar * .50 + smooth(up + streak * .06, .70, .78) * .16
            form = form * (1 - .45 * m['metal']) + m['metal'] * shine - .06 * m['metal']
        tall = P[:, 1] / (max(1e-6, P[:, 1].max()) if s.top is None else s.top)
        value = form + streak * .20 + own * 1.1
        if m.get('broad'):
            wide = s.blur(light * s.B, 5.) / np.maximum(s.blur(s.B, 5.), .05)
            value = value + m['broad'] * np.clip(wide[here] - np.median(wide[s.B]) if s.B.any() else 0., -.15, .30)
        value = np.where(ink > .5, value, value * .5) + m.get('lift', 0.)
        value = value * np.where(dark_side, 1., .52) * (1. if m.get('small') else .55 + .45 * smooth(touch, .3, 5.)) * (s.low + (1 - s.low) * smooth(tall, .05, .75))
        hues = np.array(m['hues'], np.float32) / 255.
        t = np.clip(value * 1.02, 0, 1) * (len(hues) - 1)
        i = np.minimum(t.astype(np.int32), len(hues) - 2)
        f = (t - i)[:, None].astype(np.float32)
        C = hues[i] * (1 - f) + hues[i + 1] * f
        # what DD1's painter chose for the place stays in it, at the lightness it has here
        l = C @ lum
        tone = s.blur3(s.rgb, .3, here)
        tone = tone / np.maximum(tone @ lum, .03)[:, None]
        if s.mid is not None:                                                # its hue, turned as the part's own is: warm in the light, cool out of it
            tone = tone * (C / np.maximum(l, 1e-3)[:, None]) / np.maximum(s.mid / max(1e-3, float(s.mid @ np.array([.30, .59, .11]))), .15).astype(np.float32)
            tone = tone / np.maximum(tone @ lum, .03)[:, None]
        tone = tone * l[:, None]
        C = C * (1 - m['own']) + np.clip(tone, 0, 1) * m['own']
        # the bright edge: on the side of the light, just inside the ink, and along the hems
        fine = .30 * max(thick, .3) / .55
        broken = smooth(hills(6., 11), .34, .46)
        line = lambda far, at: np.clip((fine - np.abs(far - at)) / cm + .5, 0, 1)  # noqa: E731
        rim = (s.side[here] < -.45) * line(lit, fine * 1.1) * (room > 1.4) * (1. if s.mass is None else smooth(s.mass[here], m['pits'], m['pits'] * 2))
        hem = line(edge, thick * 1.35 + fine) * (ndl > .1)
        r = np.clip(np.maximum(rim, hem) * broken * smooth(ndl, -.05, .45), 0, 1)[:, None] * (.62 if not s.text else .4)
        C = C * (1 - r) + np.array(m['edge'], np.float32) / 255. * r
        if m.get('keep'):
            C = C * (1 - m['keep']) + np.clip(s.blur3(s.rgb, .12, here) * .86, 0, 1) * m['keep']
        page = np.zeros((s.h, s.w, 3), np.float32)
        page[here], full[here] = np.clip(C, 0, 1), ink
        p = s.pad
        cut = lambda z: z[:, p:s.w - p] if p else z  # noqa: E731
        return cut(page), np.clip(cut(full), 0, 1).astype(np.float32)

    top = mid = None

    def blur3(s, a, cm, here):
        return np.stack([s.blur(a[..., k], cm)[here] for k in range(3)], -1)


# ---- a whole figure ----

def _made_of(folder):
    """The figure's own files, without what is said about its finish."""
    text = [open(f, encoding='utf-8').read().split('# ---- finish ----')[0].rstrip() for f in sorted(glob.glob(folder + '/*.py') + glob.glob(folder + '/*.sculta'))]
    return hashlib.md5('\0'.join(text).encode()).hexdigest()


def stale(folder, out):
    """Whether the parts have to be painted again."""
    try:
        return open(out + '/parts/whole').read() != _made_of(folder)
    except OSError:
        return True


def kept(folder, out):
    open(out + '/parts/whole', 'w').write(_made_of(folder))


def material(coat, names):
    """What each part is made of: name -> (stuff, changes). Says at once which part was forgotten."""
    table = getattr(coat, 'FINISH', None)
    assert table, "coat.py has no FINISH: a table that says what each part is made of (see the top of finish.py)"
    made = {n: next(((w, x) for s, w, x in table if n.startswith(s)), None) for n in names}
    missing = [n for n, m in made.items() if m is None or m[0] not in STUFFS]
    assert not missing, f"FINISH says nothing usable about: {', '.join(missing)}. Stuffs: {', '.join(STUFFS)}"
    return made


def _fits(out, name):
    """The exported figure must lie on the same page: its colours and what has just been painted are compared."""
    old = next(f for f in (f'{out}/drawn_colour.png', f'{out}/{name}_colour.png') if os.path.exists(f))
    a, b = (np.asarray(Image.open(f).convert('RGB').resize((512, 512))).astype(float) for f in (old, out + '/base.png'))
    assert np.abs(a - b).mean() < 8, 'the exported figure was laid out differently: run export, then finish'


def keep(coat, pieces, out):
    """Paints the figure and keeps every part as it stood before it went on the page: out/parts (a gigabyte)."""
    folder, now = os.path.join(out, 'parts'), {}
    os.makedirs(folder, exist_ok=True)
    p = coat.made()
    over, read, f = p.over, painter.Look.read, lambda a: np.asarray(a, np.float32)  # noqa: E731

    def last(piece, c, rgb, ink):
        rgb, ink = over(piece, c, rgb, ink) if over else (rgb, ink)
        now.update(name=piece.name, c=c, rgb=rgb, ink=ink)
        return rgb, ink

    def reading(c, picture, st):
        if now.get('c') is c:
            d = dict(name=now['name'], w=c.w, h=c.h, on=c.on, wrap=c.wrap, up=c.up, low=c.low, size=c.size, step=painter.dress_step(c), Q=f(c.Q), N=f(c.N), P=f(c.P), sky=f(c.sky), rgb=f(np.clip(now['rgb'], 0, 1)), ink=f(np.clip(now['ink'], 0, 1)), st=f(st))
            with open(f"{folder}/{now['name']}.pickle", 'wb') as t:
                pickle.dump(d, t, protocol=4)
            now.clear()
        return read(c, picture, st)
    p.over, painter.Look.read = last, reading
    try:
        p.run(pieces, out)
    finally:
        painter.Look.read = read


def _read(d, picture):
    q = (d['st'] - d['low']) / d['size'] * [d['w'], d['h']]
    if d['up']:
        q[:, 1] = d['h'] - q[:, 1]
    q = q.astype(np.float32) - .5
    return np.concatenate([cv2.remap(picture, q[a:a + 30000, :1], q[a:a + 30000, 1:], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE).reshape((-1,) + picture.shape[2:]) for a in range(0, len(q), 30000)])


def run(coat, name, out, only=(), group=lambda n: 'body', size=4096):
    began = time.time()
    _fits(out, name)
    with open(f'{out}/{name}.pickle', 'rb') as f:
        k = pickle.load(f)
    part = lambda n: pickle.load(open(f'{out}/parts/{n}.pickle', 'rb'))  # noqa: E731
    count, near, made = k['count'], {}, material(coat, k['names'])
    for n in k['names']:
        d = part(n)
        near[n] = d['P'][::max(1, int((.5 / d['step']) ** 2))]
    top = max(p[:, 1].max() for p in near.values())
    at = np.column_stack([k['uv'][:, 0] * size, (1 - k['uv'][:, 1]) * size, np.zeros(len(k['uv'])), np.ones(len(k['uv']))]).astype(np.float32)
    sheet = soft.Picture(size, size)
    sheet.draw(at, k['F'])
    face = sheet.face.reshape(-1)
    seen = np.flatnonzero(face >= 0)
    owner = (np.searchsorted(count, k['F'][:, 0], 'right') - 1)[face[seen]]
    kept = out + '/parts/finished.npz'
    base, ink = (np.load(kept)[q] for q in ('base', 'ink')) if only else (np.zeros((size * size, 3), np.float32), np.ones(size * size, np.float32))
    for j, n in enumerate(k['names']):
        there = np.flatnonzero(owner == j)
        if not len(there) or only and not n.startswith(tuple(only)):
            continue
        d = part(n)
        assert len(d['st']) == len(there), 'the figure was laid out anew since its parts were kept: paint it again'
        kind, more = made[n]
        m = dict(STUFFS[kind], name=kind, **{a: b for a, b in more.items() if a not in STUFFS[kind]})
        m.update(more)
        F = k['F'][(k['F'][:, 0] >= count[j]) & (k['F'][:, 0] < count[j + 1])] - count[j]
        rest = [p for q, p in near.items() if q != n and group(q) == group(n)]
        f = Finish(d, m, lines_of(k['P'][count[j]:count[j + 1]], F), cKDTree(np.concatenate(rest)) if rest else None, seed=j, text=m.get('text', False))
        f.top = top
        c, i = f.pages()
        base[seen[there]], ink[seen[there]] = _read(d, c), _read(d, i)
        print(f"{time.time() - began:6.1f} s {n}: {(i[d['on']] < .5).mean():.0%} black", flush=True)
    np.savez(kept, base=base, ink=ink)
    empty = np.ones(size * size, bool)
    empty[seen] = False
    i = ndimage.distance_transform_edt(empty.reshape(size, size), return_distances=False, return_indices=True)
    for what, a in (('colour', base.reshape(size, size, 3)), ('ink', ink.reshape(size, size))):
        file, old = f'{out}/{name}_{what}.png', f'{out}/drawn_{what}.png'
        if os.path.exists(file) and not os.path.exists(old):
            os.rename(file, old)
        Image.fromarray((np.clip(a[i[0], i[1]], 0, 1) * 255 + .5).astype(np.uint8)).save(file, compress_level=3)
