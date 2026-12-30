"""Paint by example. A new sheet is painted with what DD2's own painters have put on theirs.

Every dot of the sheet takes its colour and its ink from the place on an example that looks most alike there: as light or as
dark, as near to an edge, with the same neighbours. It is done from coarse to fine (after "StyLit" and Wexler's texture
optimisation), so that whole strokes and folds are carried over and not only their grain. alike.c does the counting.
"""
import ctypes
import os
import subprocess

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
_lib = None


def lib():
    global _lib
    if _lib is None:
        so, c = os.path.join(HERE, 'alike.so'), os.path.join(HERE, 'alike.c')
        if not os.path.exists(so) or os.path.getmtime(so) < os.path.getmtime(c):
            subprocess.run(['gcc', '-O3', '-march=native', '-ffast-math', '-fopenmp', '-shared', '-fPIC', c, '-o', so], check=True)
        _lib = ctypes.CDLL(so)
    return _lib


def _p(a, t):
    return a.ctypes.data_as(ctypes.POINTER(t))


F, B, I = ctypes.c_float, ctypes.c_uint8, ctypes.c_int32


def search(src, ok, tgt, tm, r, wrap, nnf, use, lam, rounds, fresh, seed):
    sh, sw, c = src.shape
    th, tw, _ = tgt.shape
    d = np.zeros((th, tw), np.float32)
    lib().search(_p(src, F), _p(ok, B), sw, sh, _p(tgt, F), _p(tm, B), tw, th, c, r, int(wrap), _p(nnf, I), _p(d, F), _p(use, F), F(lam), rounds, int(fresh), seed)
    return d


def vote(values, tm, r, wrap, nnf, d, soft):
    sh, sw, v = values.shape
    th, tw = tm.shape
    out = np.zeros((th, tw, v), np.float32)
    lib().vote(_p(values, F), v, sw, sh, _p(tm, B), tw, th, r, int(wrap), _p(nnf, I), _p(d, F), F(soft), _p(out, F))
    return out


def shrink(a, k, mask=None):
    """A picture k times smaller; only what lies in the mask counts."""
    if k == 1:
        return a.astype(np.float32)
    h, w = (np.array(a.shape[:2]) + k - 1) // k
    pad = lambda x: np.pad(x, [(0, h * k - x.shape[0]), (0, w * k - x.shape[1])] + [(0, 0)] * (x.ndim - 2), mode='edge')  # noqa: E731
    box = lambda x: pad(x).reshape((h, k, w, k) + x.shape[2:]).mean((1, 3))  # noqa: E731
    a = a.astype(np.float32)
    if mask is None:
        return box(a)
    m = mask.astype(np.float32)
    mm = box(m)
    aa = box(a * (m[..., None] if a.ndim == 3 else m))
    q = np.maximum(mm, 1e-4)
    out = aa / (q[..., None] if a.ndim == 3 else q)
    return out.astype(np.float32)


def blurred(a, mask, sigma, wrap=False):
    """Soft, but nothing from outside the mask runs in."""
    m = mask.astype(np.float32)
    if wrap:
        n = min(a.shape[1], int(sigma * 4) + 1)
        a, m = (np.concatenate([x[:, -n:], x, x[:, :n]], 1) for x in (a, m))
    s = max(sigma, .3)
    k = max(1, int(s / 5))
    x, y = a.astype(np.float32) * m, m
    if k > 1:                                   # wide blurs are done on a smaller picture
        size = (x.shape[1] // k + 1, x.shape[0] // k + 1)
        full = (x.shape[1], x.shape[0])
        x, y = (cv2.GaussianBlur(cv2.resize(q, size, interpolation=cv2.INTER_AREA), (0, 0), s / k) for q in (x, y))
        x, y = (cv2.resize(q, full, interpolation=cv2.INTER_LINEAR) for q in (x, y))
    else:
        x, y = cv2.GaussianBlur(x, (0, 0), s), cv2.GaussianBlur(y, (0, 0), s)
    out = x / np.maximum(y, 1e-3)
    return out[:, n:-n] if wrap else out


def like(values, others):
    """values, spread over the same range and as often as the others: the darkest becomes their darkest, and so on."""
    order = np.argsort(values, kind='stable')
    rank = np.empty(len(values))
    rank[order] = (np.arange(len(values)) + .5) / len(values)
    grid = np.linspace(0, 1, 513)
    return np.interp(rank, grid, np.quantile(others, grid)).astype(np.float32)


def tone_of(value, ink):
    return value * (.10 + .90 * ink)


class Sheet:
    """What one is painted with, or is to be painted: value (0..1, how light), hue (two numbers), ink (0..1), where it is there at all,
    and what it is to be judged by: light (how light the colour is at large), cover (how much of it ink leaves bare), near (both, close by),
    edge, and place (where on the piece it belongs)."""

    def __init__(self, value, hue, ink, mask, light=None, cover=None, edge=None, near=None, place=None):
        self.value, self.hue, self.ink, self.mask, self.light, self.cover, self.edge, self.near, self.place = value, hue, ink, mask, light, cover, edge, near, place


def edge_of(mask, per, far=1.6, wrap=False):
    """0 at the edge of the sheet, 1 from so many centimetres inwards."""
    m = np.pad(mask.astype(np.uint8), 1)
    if wrap:
        m = np.concatenate([m[:, -80:-1], m[:, 1:-1], m[:, 1:81]], 1)
    d = cv2.distanceTransform(m, cv2.DIST_L2, 5)
    d = d[1:-1, 79:-80] if wrap else d[1:-1, 1:-1]
    return np.clip(d / (far * per), 0, 1).astype(np.float32)


def repaint(example, target, per, wrap=False, levels=(16, 8, 4, 2, 1), say=None, seed=1, light=(1., .9, .7, .4, .25), cover=(1.2, 1.2, 1., .6, .35), near=(.2, .3, .3, .2, .1), edge=(.5, .5, .5, .35, .25),
            place=(.012, .011, .009, .006, .004), hint=(0, 0, 0, 0, 0), lam=.012, style=(1.3, .6, 1.1), rounds=(4, 4, 4, 3, 2)):
    """nnf (which dot of the example each dot is painted with) and how well each fits."""
    nnf = None
    for n, k in enumerate(levels):
        sm = shrink(example.mask, k) > .55
        tm = (shrink(target.mask, k) > (.35 if k > 1 else .5)).astype(np.uint8)
        s_style = np.dstack([shrink(example.value, k, example.mask) * style[0], shrink(example.hue, k, example.mask) * style[1], shrink(example.ink, k, example.mask) * style[2]])
        gs, gt = [], []
        for what, much in (('light', light[n]), ('cover', cover[n]), ('near', near[n]), ('edge', edge[n]), ('place', place[n])):
            a, b = getattr(example, what), getattr(target, what)
            if a is None or b is None or not much:
                continue
            gs.append(shrink(a, k, example.mask) * much)
            gt.append(shrink(b, k, target.mask) * much)
        if hint[n] and target.ink is not None:
            gs.append(shrink(blurred(example.ink, example.mask, .30 * per), k, example.mask) * hint[n])
            gt.append(shrink(blurred(np.ascontiguousarray(target.ink.astype(np.float32)), target.mask, .30 * per, wrap), k, target.mask) * hint[n])
        out_mark = np.where(sm, 0, 3.).astype(np.float32)                     # nothing from outside an island
        src = np.dstack([s_style, *gs, out_mark]).astype(np.float32)
        th, tw = tm.shape
        guide = np.dstack([*gt, np.zeros((th, tw), np.float32)]).astype(np.float32)
        r = 3 if min(sm.shape) > 12 else 2
        ok = cv2.erode(sm.astype(np.uint8), np.ones((3, 3), np.uint8))
        c_style = s_style.shape[2]
        if nnf is None:
            nnf = np.zeros((th, tw, 2), np.int32)
            tgt = np.dstack([np.zeros((th, tw, c_style), np.float32), guide])
            only = src.copy()                                                 # nothing is painted yet: only what the sheet asks for counts
            only[..., :c_style] = 0
            use = np.zeros(sm.shape, np.float32)
            nnf = np.ascontiguousarray(nnf)
            d = search(only, ok, np.ascontiguousarray(tgt), tm, r, wrap, nnf, use, 0., 6, True, seed)
        else:
            up = np.repeat(np.repeat(nnf, 2, 0), 2, 1)[:th, :tw] * 2
            up[..., 0] += np.arange(tw)[None, :] % 2
            up[..., 1] += np.arange(th)[:, None] % 2
            nnf = np.ascontiguousarray(up.astype(np.int32))
            d = np.ones((th, tw), np.float32)
        area = tm.sum() / max(1, ok.sum())
        for q in range(rounds[n]):
            painted = vote(np.ascontiguousarray(s_style), tm, r, wrap, nnf, np.maximum(d, 0), .05)
            if hint[n] and target.ink is not None and q < max(1, rounds[n] - 1):        # strokes that are wanted must be there once to be found
                want = shrink(target.ink, k, target.mask) * style[2]
                painted[..., c_style - 1] += (np.minimum(want, painted[..., c_style - 1]) - painted[..., c_style - 1]) * .8
            tgt = np.ascontiguousarray(np.dstack([painted, guide]).astype(np.float32))
            use = np.zeros(sm.shape, np.float32)
            lib().count(_p(nnf, I), _p(tm, B), tw, th, sm.shape[1], sm.shape[0], _p(use, F))
            use = np.ascontiguousarray(cv2.boxFilter(use, -1, (2 * r + 1, 2 * r + 1)))
            d = search(src, ok, tgt, tm, r, wrap, nnf, use, lam * {1: 0., 2: .15, 4: .6}.get(k, 1.) / max(area, .05) / (2 * r + 1) ** 2, 4 if k > 1 else 3, False, seed + 10 * n + q)
        if say:
            say(f'  1/{k}: {tw} x {th}, cost {d[tm > 0].mean():.4f}')
    return nnf, d, tm
