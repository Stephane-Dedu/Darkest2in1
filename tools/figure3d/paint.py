"""Paint in DD2's manner: a soft colour, and over it ink that is either there or not, cut like a woodcut.

A piece's paper (st) is drawn on by hand (Canvas); shadows are found from its shape: what little light reaches, and what looks down.
"""
import os
import sys

import cv2
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree



def artkit():
    """The art kit of the repository (tools/artkit): DD3_ARTKIT, or found beside one of the folders above this one."""
    if os.environ.get('DD3_ARTKIT'):
        return os.environ['DD3_ARTKIT']
    here = os.path.dirname(os.path.abspath(__file__))
    while True:
        for name in ('', 'mod', 'dd3-codex'):
            if os.path.isfile(os.path.join(here, name, 'tools', 'artkit', 'soft.py')):
                return os.path.join(here, name, 'tools', 'artkit')
        if os.path.dirname(here) == here:
            raise SystemExit('Set DD3_ARTKIT to the tools/artkit folder of the repository.')
        here = os.path.dirname(here)


sys.path.append(artkit())
import paths  # noqa: E402,F401
import soft  # noqa: E402

from forms import ramp, unit  # noqa: E402

DOTS = 14           # of a canvas, a centimetre


class Canvas:
    """What is drawn on a sheet by hand: ink (1 is bare), light (-1 to 1) and patches of another colour."""

    def __init__(self, low, high, seed=1):
        self.low = np.asarray(low, float)
        self.size = np.maximum(1, np.ceil((np.asarray(high, float) - self.low) * DOTS)).astype(int) + 1
        w, h = self.size
        self.ink, self.light = np.ones((h, w), np.float32), np.zeros((h, w), np.float32)
        self.colour, self.over = np.zeros((h, w, 3), np.float32), np.zeros((h, w), np.float32)
        self.dice = np.random.default_rng(seed)
        self.done = []                  # every stroke, for whoever shapes the sheet after them

    def _fill(self, points, soften=0.):
        p = (np.asarray(points, float) - self.low) * DOTS
        out = np.zeros(self.ink.shape, np.float32)
        cv2.fillPoly(out, [np.round(p * 16).astype(np.int32)], 1., cv2.LINE_AA, 4)
        return cv2.GaussianBlur(out, (0, 0), soften * DOTS) if soften else out

    @staticmethod
    def _outline(line, widths, dice=None, rough=.0):
        p = np.asarray(line, float)
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        n = max(6, int(far[-1] * 3))
        at = np.linspace(0, far[-1], n)
        q = np.stack([np.interp(at, far, p[:, k]) for k in range(2)], 1)
        if n > 8:
            q[1:-1] = ndimage.uniform_filter1d(q, 5, axis=0, mode='nearest')[1:-1]
        w = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(widths)), widths) / 2
        if dice is not None and rough:
            w = w * (1 + rough * dice.normal(0, 1, n))
        way = np.gradient(q, axis=0)
        side = np.column_stack([-way[:, 1], way[:, 0]]) / np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        return np.concatenate([q + side * w[:, None], (q - side * w[:, None])[::-1]])

    def stroke(self, line, widths=(0, .5, .35, 0), rough=.10):
        """A line of ink that swells and ends in a point."""
        self.ink *= 1 - self._fill(self._outline(line, widths, self.dice, rough))
        self.done.append((np.asarray(line, float), max(widths)))
        return self

    def shape(self, points, soften=0.):
        self.ink *= 1 - self._fill(points, soften)
        return self

    def glint(self, line, widths=(0, .4, 0), much=.6, soften=.05):
        self.light += self._fill(self._outline(line, widths), soften) * much
        return self

    def patch(self, points, colour, much=1., soften=.03):
        m = self._fill(points, soften) * much
        self.colour = self.colour * (1 - m[..., None]) + np.array(colour, np.float32) * m[..., None]
        self.over = 1 - (1 - self.over) * (1 - m)
        return self

    def teeth(self, low, high, base, tooth, step=.9, down=True):
        """A dark edge from (low, base) to (high, base) that ends in wedges, no two alike: as shadows do in the game's drawings."""
        d, way = self.dice, 1 if down else -1
        points, x = [(low, base)], low
        while x < high:
            wide = step * d.uniform(.5, 2.2)
            far = tooth * (.25 + 1.0 * d.random() ** 1.7) * min(1., .5 + .5 * wide / step)
            points += [(x, base + way * d.uniform(0, .12) * tooth), (x + wide * d.uniform(.3, .8), base + way * far)]
            x += wide
        return self.shape(points + [(high, base), (high, base - way * .3), (low, base - way * .3)])

    def at(self, st):
        q = (np.asarray(st, np.float32) - self.low.astype(np.float32)) * DOTS
        read = lambda a: cv2.remap(a, q[:, 0].reshape(-1, 1).astype(np.float32), q[:, 1].reshape(-1, 1).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE).reshape((len(q),) + a.shape[2:])  # noqa: E731
        whole = [np.concatenate(parts) for parts in zip(*(self._read(q[a:a + 30000]) for a in range(0, len(q), 30000)))] if len(q) > 30000 else self._read(q)
        return whole

    def _read(self, q):
        x, y = q[:, 0].reshape(-1, 1).astype(np.float32), q[:, 1].reshape(-1, 1).astype(np.float32)
        return [cv2.remap(a, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE).reshape((len(q),) + a.shape[2:]) for a in (self.ink, self.light, self.colour, self.over)]


_table = np.random.default_rng(77).random((512, 512)).astype(np.float32)


def noise(x, y, seed=0):
    """Smooth, from 0 to 1, one hill for every unit."""
    x, y = x + seed * 37.13, y + seed * 91.7
    i, j = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    u, v = (x - i).astype(np.float32), (y - j).astype(np.float32)
    u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
    get = lambda a, b: _table[a % 512, b % 512]  # noqa: E731
    return (get(i, j) * (1 - u) + get(i + 1, j) * u) * (1 - v) + (get(i, j + 1) * (1 - u) + get(i + 1, j + 1) * u) * v


def hatch(st, angle, long=5., wide=.42, seed=0):
    """Strokes in one direction: long hills of noise, from -1 to 1."""
    a = np.radians(angle)
    along, beside = st[:, 0] * np.cos(a) + st[:, 1] * np.sin(a), -st[:, 0] * np.sin(a) + st[:, 1] * np.cos(a)
    beside = beside + .55 * (noise(along / 7., beside / 7., seed + 5) - .5) * 4 * wide
    return (noise(along / long, beside / wide, seed) * .7 + noise(along / long * 2.1, beside / wide * 1.9, seed + 3) * .3) * 2 - 1


def cut(st, angle, wide=1.0, seed=0):
    """The edge of a shadow as a knife leaves it: wedges side by side, each with a length of its own. From -1 to 1."""
    a = np.radians(angle)
    along, beside = st[:, 0] * np.cos(a) + st[:, 1] * np.sin(a), -st[:, 0] * np.sin(a) + st[:, 1] * np.cos(a)
    b = beside / wide + 1.3 * noise(beside / wide / 2.7, along / 16., seed + 6) + .9 * noise(along / 11., beside / 11., seed + 5)
    i = np.floor(b)
    tip = 1 - np.abs(2 * (b - i) - 1)
    k = (i.astype(np.int64) * 17 + seed * 31) % 512
    own = _table[k, (k * 7 + 3) % 512]
    return np.clip((tip * (.35 + 1.1 * own) - .42) * 1.5 + .35 * (noise(along / 3.5, beside / .5, seed + 9) - .5), -1, 1)


# colour (sRGB, 0..255), how much of the shape's shade it takes to turn black, how ragged that is, the direction of the strokes,
# how much lighter its edges are, how much it shines
PAINTS = {
    'gold': dict(colour=(98, 68, 26), dark=(42, 26, 12), thr=.70, rag=.17, angle=70, edge=.10, wide=1.3),
    'gold_wrap': dict(colour=(101, 71, 28), dark=(44, 28, 13), thr=.68, rag=.17, angle=12, edge=.12, wide=.9),
    'cream': dict(colour=(114, 102, 84), dark=(55, 46, 39), thr=.66, rag=.16, angle=80, edge=.14, wide=.9),
    'foot': dict(colour=(96, 82, 63), dark=(44, 35, 28), thr=.68, rag=.17, angle=20, edge=.14, wide=.9),
    'green': dict(colour=(54, 75, 21), dark=(19, 30, 12), thr=.68, rag=.17, angle=8, edge=.16, wide=.8),
    'ribbon': dict(colour=(58, 80, 23), dark=(19, 30, 12), thr=.66, rag=.14, angle=88, edge=.16, wide=1.2),
    'steel': dict(colour=(60, 72, 78), dark=(21, 28, 33), thr=.69, rag=.18, angle=60, edge=.42, shine=.42, wide=.8),
    'dark_steel': dict(colour=(42, 51, 56), dark=(17, 21, 25), thr=.73, rag=.20, angle=60, edge=.42, shine=.26, wide=.7),
    'brass': dict(colour=(106, 75, 30), dark=(41, 25, 13), thr=.68, rag=.18, angle=60, edge=.42, shine=.34, glow=(172, 150, 102), wide=.7),
    'leather': dict(colour=(54, 34, 26), dark=(23, 15, 12), thr=.72, rag=.18, angle=4, edge=.20, wide=.7),
    'black_leather': dict(colour=(33, 28, 30), dark=(13, 11, 13), thr=.74, rag=.20, angle=30, edge=.26, wide=.7),
    'skin': dict(colour=(80, 44, 31), dark=(39, 20, 16), thr=.62, rag=.14, angle=65, edge=.05, wide=1.0),
    'shield': dict(colour=(57, 62, 24), dark=(25, 28, 13), thr=.56, rag=.17, angle=35, edge=.18, wide=1.2),
    'wood': dict(colour=(50, 35, 26), dark=(21, 15, 12), thr=.70, rag=.20, angle=90, edge=.15, wide=.6),
    'eye': dict(colour=(126, 182, 34), dark=(56, 104, 21), thr=.05, rag=.02, angle=0, edge=.0, wide=1.),
    'cord': dict(colour=(64, 77, 29), dark=(26, 33, 15), thr=.60, rag=.14, angle=0, edge=.20, wide=.6),
}


def openness(points, normals, corners, reach=26., rays=48):
    """How much of the sky over each point is free, seen from its surface (1 is all of it)."""
    tree = soft.Rays(corners)
    n = 48
    k = np.arange(n) + .5
    r, a = np.sqrt(k / n), np.pi * (1 + 5 ** .5) * k
    way = np.column_stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - r * r)])          # evenly over the disc: more straight up
    up = np.where(np.abs(normals[:, 1:2]) < .9, np.array([[0, 1., 0]]), np.array([[1., 0, 0]]))
    x = unit(np.cross(up, normals))
    y = np.cross(normals, x)
    free = np.zeros(len(points), np.float32)
    start = points + normals * .12
    for w in way[::max(1, n // rays)]:
        d = x * w[0] + y * w[1] + normals * w[2]
        hit = tree.reach(start.astype(np.float32), d.astype(np.float32), reach)
        free += np.clip(hit / reach, 0, 1) ** .55
    return free / len(way[::max(1, n // rays)])


def edges(piece):
    """Points along the sharp edges of a hard piece: those that stand out, and those that go in."""
    n = piece.normals
    flat = unit(n)
    middle = piece.P[piece.F].mean(1)
    _, spot = np.unique(np.round(piece.P, 3), axis=0, return_inverse=True)
    spot = spot.reshape(-1)
    at = {}
    for f, row in enumerate(piece.F):
        for a, b in ((0, 1), (1, 2), (2, 0)):
            at.setdefault(tuple(sorted((spot[row[a]], spot[row[b]]))), []).append((f, row[a], row[b]))
    out, into = [], []
    for g in at.values():
        if len(g) != 2:
            continue
        (f, a, b), (h, _, _) = g
        if flat[f] @ flat[h] > np.cos(np.radians(piece.sharp or 40)):
            continue
        p, q = piece.P[a], piece.P[b]
        line = p + (q - p) * np.linspace(0, 1, max(2, int(np.linalg.norm(q - p) / .12)))[:, None]
        (out if (middle[h] - middle[f]) @ flat[f] < 0 else into).append(line)
    return tuple(np.concatenate(x) if x else np.zeros((0, 3)) for x in (out, into))


def painted(piece, P, N, st, sky, dice=0, step=0.):
    """Colour (0..255) and ink (0..1) for places on a piece. step: how far apart two dots of the page lie, in centimetres."""
    k = PAINTS[piece.paint]
    seed = (sum(map(ord, piece.name)) + dice) % 97
    light = unit([.34, .74, .58])                                              # from above, ahead and her right: where she is seen from
    if piece.name.startswith('spear'):                                         # it is turned about in her hand: neither side is the dark one
        N = np.column_stack([np.abs(N[:, 0]), N[:, 1], np.abs(N[:, 2])])
    facing = .5 + .5 * (N @ light)
    form = .54 * np.clip(sky / .92, 0, 1) + .46 * facing
    # a wedge can be thinner than a dot: ink is looked up in four corners of each
    corners = [st + np.array(c) * step for c in ((-.25, -.25), (.25, -.25), (-.25, .25), (.25, .25))] if step else [st]
    roughs = [cut(c, k['angle'], k['wide'], seed) for c in corners]
    broken = noise(st[:, 0] / 2.4, st[:, 1] / 2.4, seed + 21)
    ink = sum(np.clip((form + k['rag'] * r - k['thr']) / .03 + .5, 0, 1) for r in roughs) / len(roughs)
    soft_ = noise(st[:, 0] / 5.5, st[:, 1] / 5.5, seed + 11) * .6 + noise(st[:, 0] / 1.9, st[:, 1] / 1.9, seed + 12) * .4
    grain = noise(st[:, 0] / .35, st[:, 1] / .35, seed + 13)
    lit = np.clip(.12 + 1.02 * (form - .42) / .50 + .42 * (soft_ - .5), 0, 1.15)[:, None]
    colour = np.array(k['dark'], float) * (1 - lit) + np.array(k['colour'], float) * lit
    colour = colour * (1 + .10 * (grain - .5))[:, None]
    if k.get('shine'):
        glow = ramp(noise(st[:, 0] / 3.2 + st[:, 1] / 9., st[:, 1] / 3.2, seed + 17), .56, .78) * ramp(form, .50, .80)
        colour = colour + (np.array(k.get('glow', (138, 154, 158)), float) - colour) * (glow * k['shine'])[:, None]
    if piece.sharp:
        out, into = piece.extra.setdefault('edges', edges(piece))
        if len(out):
            d = cKDTree(out).query(P, distance_upper_bound=1.2)[0]
            much = k['edge'] * ramp(-d, -.42 - .3 * (soft_ - .5), -.10)
            colour = colour + (np.array([148, 159, 160.]) * .5 + colour * 1.1 - colour) * much[:, None]
            # ink runs beside a bright edge, broken off here and there
            beside = np.clip(1 - np.abs(d - .60) / (.07 + .34 * ramp(broken, .30, .80)), 0, 1) * (broken > .30)
            ink = ink * (1 - np.clip(beside * 3, 0, 1) * (1 if k.get('shine') else .5))
        if len(into):
            d = cKDTree(into).query(P, distance_upper_bound=1.2)[0]
            ink = ink * np.clip((d - .12 - .26 * broken) / .08, 0, 1)
    if piece.canvas is not None:
        i, l, c, o = piece.canvas.at(st)
        if step:
            i = sum(piece.canvas.at(c_)[0] for c_ in corners) / len(corners)
        colour = colour * (1 - o[:, None]) + c * o[:, None]
        colour = colour * (1 + np.clip(l, -.9, 1.4))[:, None]
        ink = ink * i
    return np.clip(colour, 0, 255), np.clip(ink, 0, 1)
