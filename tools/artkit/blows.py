"""Draws what a blow leaves and throws about: wounds, holes, burns, blight, the ball and its smoke, sparks, a chipped stone.

    python blows.py <repository>/data/blows

All of it is our own. A cut lies along the picture, from where the blade came to where it left; the others stand upright.
"""
import os
import sys

import cv2
import numpy as np

FINE, SHIFT = 3, 4


class Sheet:
    """A see-through picture, painted with the same few strokes as the walls (masonry.py)."""

    def __init__(self, width, height, seed):
        self.w, self.h = width, height
        self.rgb = np.zeros((height * FINE, width * FINE, 3), np.float32)
        self.a = np.zeros((height * FINE, width * FINE), np.float32)
        self.dice = np.random.default_rng(seed)

    def mask(self, *shapes, soft=0.):
        m = np.zeros(self.a.shape, np.uint8)
        for s in shapes:
            cv2.fillPoly(m, [np.round(np.asarray(s, float) * FINE * (1 << SHIFT)).astype(np.int32)], 255, cv2.LINE_AA, SHIFT)
        m = m.astype(np.float32) / 255
        return cv2.GaussianBlur(m, (0, 0), soft * FINE) if soft > 0 else m

    def lay(self, m, colour, much=1.):
        """One layer over the others, straight alpha."""
        m = np.clip(m * much, 0, 1)
        out = m + self.a * (1 - m)
        k = np.where(out > 1e-5, m / np.maximum(out, 1e-5), 0)[..., None]
        self.rgb = self.rgb * (1 - k) + np.asarray(colour, np.float32) * k
        self.a = out

    def shape(self, points, colour, much=1., soft=0., within=None):
        m = self.mask(points, soft=soft)
        self.lay(m if within is None else m * within, colour, much)

    def stroke(self, line, wide, colour, much=1., soft=0., within=None):
        p = np.asarray(line, float)
        w = np.interp(np.linspace(0, 1, len(p)), np.linspace(0, 1, np.size(wide)), np.atleast_1d(wide)) / 2
        way = np.gradient(p, axis=0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        side = np.column_stack([-way[:, 1], way[:, 0]]) * w[:, None]
        self.shape(np.concatenate([p + side, (p - side)[::-1]]), colour, much, soft, within)

    def noise(self, cells):
        small = self.dice.random((max(3, int(cells * self.h / self.w)) + 3, cells + 3)).astype(np.float32)
        return np.clip(cv2.resize(small, (self.a.shape[1], self.a.shape[0]), interpolation=cv2.INTER_CUBIC), 0, 1)

    def save(self, path):
        a = cv2.resize(self.a, (self.w, self.h), interpolation=cv2.INTER_AREA)
        rgb = cv2.resize(self.rgb * self.a[..., None], (self.w, self.h), interpolation=cv2.INTER_AREA) / np.maximum(a, 1e-4)[..., None]
        # colour goes on under what is see-through, or a dark rim shows where the picture is made smaller
        known = a > .02
        spread = cv2.GaussianBlur(np.where(known[..., None], rgb, 0), (0, 0), 6) / np.maximum(cv2.GaussianBlur(known.astype(np.float32), (0, 0), 6), 1e-3)[..., None]
        rgb = np.where(known[..., None], rgb, spread)
        out = np.clip(np.dstack([rgb[..., ::-1], a]) * 255 + .5, 0, 255).astype(np.uint8)
        out[0], out[-1], out[:, 0], out[:, -1] = [np.concatenate([v[..., :3], np.zeros_like(v[..., :1])], -1) for v in (out[0], out[-1], out[:, 0], out[:, -1])]
        cv2.imwrite(path, out, [cv2.IMWRITE_PNG_COMPRESSION, 9])


INK, DEEP, RED, WET, FLESH = (.035, .012, .014), (.20, .014, .016), (.42, .030, .026), (.74, .10, .075), (.86, .46, .36)


def ragged(points, rough, dice, step=3.):
    p = np.asarray(points, float)
    q = np.roll(p, -1, 0)
    out = []
    for a, b in zip(p, q):
        n = max(1, int(np.linalg.norm(b - a) / step))
        t = np.arange(n)[:, None] / n
        out.append(a + (b - a) * t + dice.normal(0, rough, (n, 2)))
    return np.concatenate(out)


def cut(seed):
    s = Sheet(512, 200, seed)
    d, w, m = s.dice, 512, 92
    x = np.linspace(22, w - 38, 60)
    t = (x - x[0]) / (x[-1] - x[0])
    bend = -12 * np.sin(t * np.pi) + np.interp(t, np.linspace(0, 1, 7), d.normal(0, 3.4, 7))
    open_ = 42 * np.sin(np.clip(t * 1.05, 0, 1) ** .66 * np.pi) ** .72 * (1 - .28 * t) + np.abs(np.interp(t, np.linspace(0, 1, 18), d.normal(0, 3, 18))) * np.sin(t * np.pi)
    up, low = np.column_stack([x, m + bend - open_ * .42]), np.column_stack([x, m + bend + open_ * .58])
    gape = np.concatenate([up, low[::-1]])
    s.shape(np.concatenate([up - [0, 13], (low + [0, 17])[::-1]]), DEEP, .55, soft=6)          # blood under the skin round it
    s.stroke(up - [0, 4], [1, 15, 12, 1], INK, .97)
    s.stroke(low + [0, 4.4], [1, 18, 14, 1], INK, .97)
    s.shape(gape, DEEP)
    inside = s.mask(gape)
    s.stroke(low - [0, 7], [1, 18, 15, 3], RED, 1, soft=.8, within=inside)
    s.stroke(low[6:-10] - [0, 8], [0, 9, 7, 0], WET, .95, within=inside)
    s.stroke(up[3:-7] + [0, 3], [0, 6, 5, 0], FLESH, .9, within=inside)
    for _ in range(11):                                                                         # light on what is wet
        k = d.integers(9, 46)
        s.stroke(low[k:k + 4] - [0, d.uniform(6, 13)], [0, 3.6, 0], (1., .78, .70), .95, within=inside)
    for _ in range(12):                                                                         # torn skin
        k, side = d.integers(3, 56), d.choice([-1, 1])
        a = up[k] - [0, 6] if side < 0 else low[k] + [0, 6]
        s.stroke(np.linspace(a, a + [d.uniform(6, 18), side * d.uniform(8, 19)], 5), [7, 4, 0], INK, .92)
    for _ in range(4):                                                                          # it runs
        k = d.integers(9, 44)
        long = d.uniform(22, 60)
        line = np.column_stack([low[k, 0] + np.cumsum(d.normal(0, .6, 12)), np.linspace(low[k, 1] - 3, min(192, low[k, 1] + long), 12)])
        s.stroke(line, [15, 9, 11, 5], INK, .9)
        s.stroke(line[:-1], [9, 4.6, 7, 2], RED)
    for _ in range(13):                                                                         # drops leave with the tip
        a = np.array([w - 40 + d.uniform(-26, 32), m + bend[-1] + d.normal(0, 17)])
        s.stroke(np.linspace(a, a + [d.uniform(4, 15), d.normal(0, 3)], 4), [0, d.uniform(4, 8), d.uniform(1.5, 4)], d.choice([DEEP, RED], axis=0))
    return s


def stab(seed):
    s = Sheet(256, 176, seed)
    d = s.dice
    c = np.array([118, 74])
    x = np.linspace(-56, 60, 30)
    t = (x + 56) / 116
    half = 15 * np.sin(np.clip(t, 0, 1) ** .8 * np.pi) ** .75
    hole = np.concatenate([c + np.column_stack([x, -half * .8]), (c + np.column_stack([x, half]))[::-1]])
    hole = hole + d.normal(0, .8, hole.shape)
    s.shape(c + (hole - c) * [1.3, 2.1], DEEP, .55, soft=6)
    s.shape(c + (hole - c) * [1.13, 1.42], INK, .95)
    s.shape(hole, DEEP)
    inside = s.mask(hole)
    s.shape(c + (hole - c) * [.72, .55] + [2, 1], (.03, .004, .006), 1, soft=1.2, within=inside)
    s.stroke(hole[34:56] - [0, 2], [0, 4, 3, 0], WET, 1, within=inside)
    s.stroke(hole[5:22] + [0, 1.5], [0, 2.4, 0], FLESH, .9, within=inside)
    for k in range(11):
        a = d.uniform(0, 6.28)
        way = np.array([np.cos(a), np.sin(a) * .8])
        p = c + way * [58, 20]
        s.stroke(np.linspace(p, p + way * d.uniform(6, 18), 4), [4, 2, 0], INK, .9)
    line = np.column_stack([c[0] + 6 + np.cumsum(d.normal(0, .7, 14)), np.linspace(c[1] + 12, 166, 14)])
    s.stroke(line, [13, 7, 6, 9, 3], INK, .9)
    s.stroke(line[:-1], [9, 4.2, 3.4, 6, 1], RED)
    s.stroke(line[2:-3] - [1.2, 0], [0, 1.5, 0], WET)
    return s


def hole(seed):
    s = Sheet(256, 256, seed)
    d = s.dice
    c = np.array([128, 104])
    a = np.linspace(0, 2 * np.pi, 46, endpoint=False)
    rough = lambda r, much: c + (r * (1 + np.interp(a, np.linspace(0, 2 * np.pi, 15), np.r_[v := d.normal(0, much, 14), v[0]])))[:, None] * np.column_stack([np.cos(a), np.sin(a) * .92])  # noqa: E731
    s.shape(rough(66, .16), DEEP, .5, soft=8)
    for k in range(17):                                                                         # powder and torn skin
        b = d.uniform(0, 6.28)
        way = np.array([np.cos(b), np.sin(b)])
        s.stroke(np.linspace(c + way * 32, c + way * d.uniform(46, 78), 5), [7, 4, 0], INK, .92)
    s.shape(rough(41, .11), INK)
    s.shape(rough(33, .10), RED)
    inside = s.mask(rough(32, .06))
    s.shape(rough(22, .08) + [-1, -2], (.022, .004, .006), 1, soft=1.2)
    low = c + np.column_stack([np.cos(b := np.linspace(.25, 2.7, 16)) * 27, np.sin(b) * 25])
    s.stroke(low, [0, 6, 5, 0], WET, 1, within=inside)
    top = c + np.column_stack([np.cos(b := np.linspace(3.5, 5.7, 14)) * 30, np.sin(b) * 28])
    s.stroke(top, [0, 4, 3, 0], FLESH, .9)
    for x0, long, w in ((c[0] + 2, 118, 12), (c[0] - 16, 58, 7)):
        line = np.column_stack([x0 + np.cumsum(d.normal(0, .8, 18)), np.linspace(c[1] + 22, c[1] + 22 + long, 18)])
        s.stroke(line, [w, w * .55, w * .5, w * .85, w * .3], INK, .92)
        s.stroke(line[:-1], [w * .7, w * .3, w * .28, w * .55, 1], RED)
        s.stroke(line[3:-4] - [w * .1, 0], [0, w * .13, 0], WET)
    for _ in range(9):
        p = c + d.normal(0, 46, 2)
        s.shape(p + d.uniform(1.5, 4) * np.column_stack([np.cos(a[::5]), np.sin(a[::5])]), d.choice([DEEP, RED, INK], axis=0))
    return s


def bruise(seed):
    s = Sheet(384, 304, seed)
    d = s.dice
    y, x = np.mgrid[:s.a.shape[0], :s.a.shape[1]].astype(np.float32) / FINE
    r = np.sqrt(((x - 192) / 168) ** 2 + ((y - 152) / 128) ** 2) + (s.noise(5) - .5) * .5
    s.lay(np.clip((1 - r) * 2.4, 0, 1), (.17, .055, .13), .62)
    s.lay(np.clip((.62 - r) * 4, 0, 1), (.27, .035, .055), .75)
    s.lay(np.clip((.3 - r) * 5, 0, 1), (.10, .012, .03), .8)
    for _ in range(15):
        a = d.uniform(0, 6.28)
        way = np.array([np.cos(a), np.sin(a) * .8])
        p = np.array([192, 152]) + way * d.uniform(10, 46)
        turn = np.array([-way[1], way[0]])
        long = d.uniform(30, 92)
        s.stroke(np.array([p, p + way * long * .5 + turn * d.normal(0, 7), p + way * long + turn * d.normal(0, 13)]), [7, 4, 0], INK, .85)
    for _ in range(5):
        p = np.array([192, 152]) + d.normal(0, 24, 2)
        s.stroke(np.linspace(p, p + d.normal(0, 13, 2), 4), [0, 4, 0], WET, .7)
    return s


def blob(s, c, r, rough, points=150, high=1.):
    """An uneven patch round a centre: r is its radius, rough how uneven; "high" draws its upper half out into tongues."""
    a = np.linspace(0, 2 * np.pi, points, endpoint=False)
    out = np.ones(points)
    for turns, much in ((2, .5), (3, .5), (5, .42), (8, .30), (13, .2), (21, .12)):
        out += rough * much * np.sin(a * turns + s.dice.uniform(0, 6.283)) * s.dice.uniform(.6, 1.)
    up = np.clip(-np.sin(a), 0, 1)
    out *= 1 + (high - 1) * up * (.55 + .45 * np.sin(a * 9 + s.dice.uniform(0, 6.283)))
    return np.asarray(c, float) + r * out[:, None] * np.column_stack([np.cos(a), np.sin(a)])


def burn(seed, glow=False):
    """Charred skin, cracked into scales like burnt wood; "glow" is the fire that is left in the cracks."""
    s = Sheet(384, 384, seed)
    d = s.dice
    c = np.array([192., 214.])
    scorched = blob(s, c, 118, .30, high=1.42)
    char = c + (scorched - c) * .76 + d.normal(0, 1.6, scorched.shape)
    body = s.mask(char)
    seeds = c + (d.random((62, 2)) - .5) * [300, 330] - [0, 20]
    y, x = np.mgrid[:s.a.shape[0], :s.a.shape[1]].astype(np.float32) / FINE
    wave = (s.noise(11) - .5) * 16, (s.noise(11) - .5) * 16
    near = np.full((2,) + s.a.shape, 1e9, np.float32)
    for q in seeds:
        r = np.hypot(x + wave[0] - q[0], y + wave[1] - q[1])
        near[1] = np.where(r < near[0], near[0], np.minimum(near[1], r))
        near[0] = np.minimum(near[0], r)
    gap, big = near[1] - near[0], s.noise(5)
    crack = np.clip((3.0 + 5.5 * big - gap) / 1.6, 0, 1) * body
    if not glow:
        s.shape(scorched, (.13, .050, .028), .72, soft=7)
        for k in range(0, len(char), 6):                                                        # soot drawn out by the flame
            way = (char[k] - c) / np.linalg.norm(char[k] - c) * [.55, 1] + [0, -.45]
            s.stroke(np.linspace(char[k] - way * 8, char[k] + way * d.uniform(12, 34), 5), [11, 7, 0], INK, .9)
        s.shape(char, (.050, .036, .034), .97)
        s.lay(np.clip((gap - 9) / 7, 0, 1) * np.clip((s.noise(9) - .42) * 5, 0, 1) * body, (.155, .128, .120), .9)      # grey on the scales
        s.lay(crack, (.006, .004, .004))
    else:
        hot = np.clip((s.noise(4) - .36) * 4, 0, 1)
        s.lay(cv2.GaussianBlur(crack * hot, (0, 0), 3.2 * FINE) * 1.5 * body, (1., .22, .03), .8)
        s.lay(crack * hot, (1., .36, .05))
        s.lay(np.clip((1.2 + 4.2 * big - gap) / 1.4, 0, 1) * hot * body, (1., .80, .34))
        rim = np.clip(1 - np.abs(cv2.GaussianBlur(body, (0, 0), 3 * FINE) - .5) * 5, 0, 1) * np.clip((s.noise(8) - .46) * 6, 0, 1)
        s.lay(rim, (1., .42, .07), .95)
    return s


def blight(seed):
    """Skin that rots: dark veins run out from an open sore with blisters round it."""
    s = Sheet(384, 384, seed)
    d = s.dice
    dark, sore, ripe = (.018, .030, .014), (.155, .225, .045), (.27, .345, .075)
    c = np.array([192., 170.])
    y, x = np.mgrid[:s.a.shape[0], :s.a.shape[1]].astype(np.float32) / FINE
    r = np.hypot((x - c[0]) / 158, (y - c[1]) / 150) + (s.noise(5) - .5) * .62
    inside = np.clip((1 - np.hypot(x - 192, y - 192) / 186) * 6, 0, 1)                               # nothing ends at the picture's edge
    s.lay(np.clip((1 - r) * 2.2, 0, 1) * inside, (.085, .125, .040), .66)
    s.lay(np.clip((.64 - r) * 3.6, 0, 1), (.125, .180, .045), .70)
    for a in np.linspace(0, 6.283, 11, endpoint=False) + d.normal(0, .16, 11):
        way, long = np.array([np.cos(a), np.sin(a)]), d.uniform(88, 172)
        t = np.linspace(0, 1, 9)[:, None]
        bend = np.cumsum(d.normal(0, 5.5, 9))[:, None] * np.array([-way[1], way[0]])
        vein = c + way * (34 + (long - 34) * t) + bend * t
        s.stroke(vein, [9, 5.5, 3.5, 0], dark, .88)
        for k in d.integers(2, 7, 2):                                                               # they part into finer ones
            turn = a + d.choice([-1, 1]) * d.uniform(.5, .95)
            s.stroke(np.linspace(vein[k], vein[k] + np.array([np.cos(turn), np.sin(turn)]) * d.uniform(20, 48), 4) + d.normal(0, 1.4, (4, 2)), [4, 2.4, 0], dark, .85)
    open_ = blob(s, c, 50, .34)
    body = s.mask(open_)
    runs = []
    for x0 in c[0] + d.uniform(-32, 32, 3):
        wet = np.flatnonzero(body[:, int(x0 * FINE)] > .9)
        if len(wet):
            top = wet[-1] / FINE - 10
            runs.append(np.column_stack([x0 + np.cumsum(d.normal(0, .7, 12)), np.linspace(top, top + 10 + d.uniform(26, 92), 12)]))
    s.shape(c + (open_ - c) * 1.15, dark, .95)
    for line in runs:
        s.stroke(line, [15, 9, 8, 11, 6], dark, .92)
    s.shape(open_, sore)
    for line in runs:
        s.stroke(line[:-1], [11, 4.5, 3.5, 6, 2], sore)
    s.shape(c + (open_ - c) * .62 - [3, 5], ripe, .85, soft=1.4)
    ring = np.column_stack([np.cos(np.linspace(0, 6.3, 22)), np.sin(np.linspace(0, 6.3, 22))])
    for _ in range(12):
        a = d.uniform(0, 6.283)
        p, q = c + np.array([np.cos(a), np.sin(a)]) * d.uniform(16, 74), d.uniform(4.5, 12)
        s.shape(p + ring * (q + 2.4), dark, .95)
        s.shape(p + ring * q, (.235, .300, .070))
        s.shape(p + ring * q * .62 - [q * .16, q * .18], (.36, .435, .115), .9)
        s.shape(p + ring * q * .24 - [q * .34, q * .38], (.78, .84, .52), .95)
    return s


def ball():
    s = Sheet(64, 64, 1)
    ring = np.column_stack([np.cos(np.linspace(0, 6.283, 40, endpoint=False)), np.sin(np.linspace(0, 6.283, 40, endpoint=False))])
    s.shape([32, 32] + ring * 28, (.02, .02, .025))
    s.shape([32, 32] + ring * 23, (.16, .16, .18))
    inside = s.mask([32, 32] + ring * 23)
    s.shape([34, 36] + ring * 20, (.07, .07, .085), 1, soft=2, within=inside)
    b = np.linspace(3.3, 5.3, 14)
    s.stroke([32, 32] + 18 * np.column_stack([np.cos(b), np.sin(b)]), [0, 5, 4, 0], (.93, .95, 1.))
    return s


def streak():
    s = Sheet(256, 48, 2)
    x = np.linspace(4, 250, 40)
    s.stroke(np.column_stack([x, np.full(40, 24.)]), [0, 8, 20, 30], (.02, .02, .025), .75, soft=.8)
    s.stroke(np.column_stack([x, np.full(40, 22.)]), [0, 1, 5, 10], (.95, .93, .88), .8, soft=.6)
    return s


def smoke(seed):
    s = Sheet(256, 256, seed)
    d = s.dice
    ring = np.column_stack([np.cos(np.linspace(0, 6.283, 40, endpoint=False)), np.sin(np.linspace(0, 6.283, 40, endpoint=False))])
    puffs = [(np.array([128, 132]) + d.normal(0, 30, 2), d.uniform(30, 52)) for _ in range(9)]
    for p, r in puffs:
        s.shape(p + ring * (r + 5), (.13, .125, .13), .85, soft=1.2)
    for p, r in puffs:
        s.shape(p + ring * r, (.52, .50, .48), .95, soft=1.4)
    body = s.mask(*[p + ring * r for p, r in puffs])
    for p, r in puffs:
        s.shape(p + ring * r * .72 - [r * .18, r * .22], (.78, .76, .72), .8, soft=3., within=body)
        b = np.linspace(.1, 1.9, 12) + d.uniform(-.4, .4)
        s.stroke(p + r * .82 * np.column_stack([np.cos(b), np.sin(b)]), [0, 5, 3, 0], (.17, .16, .17), .8, within=body)
    hold = 1 - .35 * s.noise(9)
    s.a *= hold
    return s


def spark():
    s = Sheet(128, 24, 3)
    x = np.linspace(3, 124, 30)
    s.stroke(np.column_stack([x, np.full(30, 12.)]), [0, 9, 17, 6], (1., .42, .07), .95, soft=1.2)
    s.stroke(np.column_stack([x[6:], np.full(24, 12.)]), [0, 5, 9, 2], (1., .95, .72))
    return s


def drop():
    s = Sheet(96, 48, 4)
    x = np.linspace(0, 1, 40)
    line = np.column_stack([6 + x * 82, np.full(40, 24.)])
    s.stroke(line, [0, 9, 20, 32, 34, 22], INK)
    s.stroke(line[5:-2], [0, 6, 15, 24, 23, 10], (.50, .030, .026))
    s.stroke(line[17:-8] - [0, 4.5], [0, 6, 0], (.95, .42, .36))
    return s


def flash(seed):
    s = Sheet(256, 256, seed)
    d = s.dice
    c = np.array([128., 128.])
    points = []
    for k in range(18):
        a = k / 18 * 6.283 + d.normal(0, .06)
        r = d.uniform(74, 120) if k % 2 == 0 else d.uniform(18, 34)
        points.append(c + r * np.array([np.cos(a), np.sin(a)]))
    points = np.array(points)
    s.shape(points, (1., .50, .10), .95, soft=1.6)
    s.shape(c + (points - c) * .72, (1., .86, .46))
    s.shape(c + (points - c) * .42, (1., 1., .95))
    return s


def splinter(seed):
    s = Sheet(64, 64, seed)
    d = s.dice
    a = np.sort(d.uniform(0, 6.283, 6))
    rim = np.array([32., 32.]) + d.uniform(15, 27, 6)[:, None] * np.column_stack([np.cos(a), np.sin(a) * .7])
    s.shape(32 + (rim - 32) * 1.18, INK)
    s.shape(rim, (.40, .385, .37))
    s.shape(np.vstack([rim[:3], [[32, 32]]]), (.66, .64, .60), .95, within=s.mask(rim))
    return s


def chip(seed):
    s = Sheet(256, 256, seed)
    d = s.dice
    c = np.array([128., 128.])
    a = np.sort(d.uniform(0, 6.283, 13))
    rim = c + (d.uniform(34, 62, 13))[:, None] * np.column_stack([np.cos(a), np.sin(a)])
    for k in range(11):
        b = d.uniform(0, 6.283)
        way = np.array([np.cos(b), np.sin(b)])
        p = c + way * 40
        line = np.array([p, p + way * 26 + d.normal(0, 8, 2), p + way * d.uniform(48, 80) + d.normal(0, 12, 2)])
        s.stroke(line, [6, 4, 0], (.02, .019, .02))
    s.shape(rim + d.normal(0, 2, rim.shape) + (rim - c) * .12, (.02, .019, .02))
    s.shape(rim, (.47, .45, .43))
    inside = s.mask(rim)
    s.shape(rim + [9, 11], (.16, .15, .155), .95, within=inside)
    s.shape(c + (rim - c) * .42 + [4, 5], (.035, .033, .036), 1, within=inside)
    for k in range(7):
        i = d.integers(0, 13)
        s.stroke(np.linspace(c + (rim[i] - c) * .45, rim[i], 5), [0, 4, 2], (.70, .68, .64) if d.random() < .5 else (.03, .03, .03), .9, within=inside)
    return s


# ---- what is thrown: it flies to the right ----

EDGE, STEEL, SHINE, WOOD, HIDE, BRASS = (.022, .020, .024), (.36, .37, .40), (.90, .92, .96), (.30, .17, .085), (.23, .12, .075), (.62, .42, .13)
ROUND = np.column_stack([np.cos(np.linspace(0, 6.283, 44, endpoint=False)), np.sin(np.linspace(0, 6.283, 44, endpoint=False))])


def outlined(s, points, colour, rim=4.5):
    """A body of one colour in ink; returns the place inside it."""
    p = np.asarray(points, float)
    hull = np.concatenate([p, p[:1]])
    s.shape(p, EDGE)
    for a, b in zip(hull, hull[1:]):
        s.stroke(np.linspace(a, b, 3), [rim * 2, rim * 2, rim * 2], EDGE)
    s.shape(p, colour)
    return s.mask(p)


def dagger():
    s = Sheet(256, 64, 31)
    outlined(s, [(100, 22), (206, 20), (249, 32), (206, 43), (100, 42)], STEEL)
    blade = s.mask([(100, 22), (206, 20), (249, 32), (206, 43), (100, 42)])
    s.shape([(100, 22), (206, 20), (249, 32), (100, 32)], (.62, .64, .68), within=blade)
    s.stroke([(104, 25), (204, 23), (238, 30)], [0, 4, 0], SHINE, within=blade)
    s.stroke([(106, 34), (190, 34)], [4, 0], EDGE, .8, within=blade)
    outlined(s, [(28, 25), (92, 27), (92, 38), (28, 40)], HIDE, 4)
    for x in range(36, 90, 11):
        s.stroke([(x, 25), (x + 5, 40)], [3.5, 3.5], EDGE, .9)
    outlined(s, [(90, 12), (101, 12), (101, 53), (90, 53)], BRASS, 3.5)
    s.stroke([(93, 15), (93, 34)], [3, 2], (.96, .80, .42))
    outlined(s, [18, 32.5] + ROUND * 9, BRASS, 3.5)
    return s


def dart():
    s = Sheet(192, 48, 32)
    for up in (-1, 1):
        outlined(s, [(12, 24 + up * 17), (50, 24 + up * 13), (66, 24), (30, 24)], (.20, .30, .12) if up < 0 else (.13, .20, .08), 3)
        for x in (24, 36, 48):
            s.stroke([(x, 24 + up * 13), (x + 9, 24 + up * 3)], [2.6, 1.5], EDGE, .9)
    outlined(s, [(28, 21), (118, 20.5), (118, 28), (28, 27.5)], WOOD, 3)
    outlined(s, [(114, 16), (134, 18), (186, 24.5), (134, 31), (114, 33)], STEEL, 3)
    s.stroke([(118, 20), (136, 21), (172, 24)], [0, 3.4, 0], SHINE)
    s.shape([158, 24.5] + ROUND * [9, 4.5], (.42, .58, .12), .95)         # what it is dipped in
    s.shape([168, 27] + ROUND * [3, 6], (.42, .58, .12), .95)
    return s


def hatchet():
    s = Sheet(192, 192, 33)
    turn = lambda p: np.asarray(p, float) @ np.array([[.707, .707], [-.707, .707]]) + [96, 96]  # noqa: E731
    outlined(s, turn([(-92, -6), (52, -8), (52, 8), (-92, 7)]), WOOD, 5)
    for x in range(-84, -36, 12):
        s.stroke(turn([(x, -7), (x + 7, 7)]), [5, 5], (.13, .075, .05))
    head = turn([(24, -16), (52, -16), (64, -52), (40, -72), (6, -66), (14, -34)])
    inside = outlined(s, head, STEEL, 5)
    s.shape(turn([(64, -52), (40, -72), (6, -66), (12, -56), (38, -61), (57, -46)]), (.74, .76, .80), within=inside)
    s.stroke(turn([(61, -53), (40, -69), (10, -64)]), [0, 4.5, 0], SHINE, within=inside)
    outlined(s, turn([(22, -17), (54, -17), (54, 17), (22, 17)]), (.24, .245, .27), 5)
    s.stroke(turn([(27, -13), (49, -13)]), [4, 3], (.66, .68, .72))
    return s


def flask():
    s = Sheet(160, 160, 34)
    body = [74, 94] + ROUND * 44
    neck = np.array([(80, 60), (98, 64), (108, 30), (92, 25)])
    outlined(s, neck, (.42, .50, .47), 5)
    outlined(s, np.array([(90, 27), (110, 32), (114, 17), (95, 12)]), WOOD, 5)
    inside = outlined(s, body, (.30, .37, .34), 5.5)
    s.shape([(20, 90), (54, 82), (90, 92), (130, 84), (130, 150), (20, 150)], (.27, .40, .06), within=inside)
    s.shape([74, 106] + ROUND * [34, 25], (.42, .58, .10), .9, soft=3, within=inside)
    for x, y, r in ((58, 100, 6), (84, 112, 8), (94, 96, 4.5), (66, 118, 4)):
        s.shape([x, y] + ROUND * r, (.66, .80, .26), within=inside)
        s.shape([x - r * .3, y - r * .3] + ROUND * r * .35, (.93, .98, .72), within=inside)
    b = np.linspace(3.35, 4.75, 14)
    s.stroke([74, 94] + 34 * np.column_stack([np.cos(b), np.sin(b)]), [0, 9, 7, 0], (.93, .98, .95))
    return s


def bomb():
    s = Sheet(160, 160, 35)
    inside = outlined(s, [72, 92] + ROUND * 45, (.145, .145, .165), 5.5)
    s.shape([82, 104] + ROUND * 40, (.065, .065, .08), 1, soft=3, within=inside)
    b = np.linspace(3.4, 4.9, 14)
    s.stroke([72, 92] + 33 * np.column_stack([np.cos(b), np.sin(b)]), [0, 9, 7, 0], (.80, .82, .88))
    outlined(s, np.array([(84, 54), (102, 62), (110, 45), (92, 37)]), (.24, .245, .27), 5)
    s.stroke([(101, 41), (108, 26), (120, 22)], [8, 7, 6], EDGE)
    s.stroke([(101, 41), (108, 26), (120, 22)], [4, 3.5, 3], (.66, .56, .40))
    a = np.arange(14) / 14 * 6.283
    star = np.where(np.arange(14) % 2 == 0, 26., 9.)[:, None] * np.column_stack([np.cos(a), np.sin(a)])
    s.shape([126, 24] + star * .95, (1., .52, .10), .95, soft=1.2)
    s.shape([126, 24] + star * .55, (1., .95, .74))
    return s


def hook():
    s = Sheet(224, 112, 36)
    line = np.column_stack([np.linspace(4, 92, 12), 56 + 5 * np.sin(np.linspace(0, 7, 12))])
    s.stroke(line, [15, 15], EDGE)
    s.stroke(line, [8.5, 8.5], (.50, .40, .26))
    for k in range(1, 11):
        s.stroke([line[k] + [-4, -5], line[k] + [4, 5]], [3, 3], EDGE)
    b = np.linspace(-1.75, 2.35, 26)
    bow = [158, 56] + np.column_stack([np.cos(b) * 44, np.sin(b) * 40])
    s.stroke(np.concatenate([[(88, 24), (120, 18)], bow]), [15, 20, 22, 22, 18, 3], EDGE)
    s.stroke(np.concatenate([[(90, 25), (120, 19)], bow[:-1]]), [6, 11, 13, 13, 9, 0], STEEL)
    s.stroke(bow[2:19] - [3, 3], [0, 4.5, 4.5, 0], SHINE)
    outlined(s, [88, 40] + ROUND * [13, 17], (.24, .245, .27), 5)
    s.shape([88, 41] + ROUND * [6, 9], EDGE)
    barb = np.array([bow[-1], bow[-1] + [6, -30], bow[-1] + [-20, -13]])
    outlined(s, barb, STEEL, 4)
    return s


def brand():
    s = Sheet(224, 112, 37)
    d = s.dice
    c = np.array([168., 58.])
    for much, colour, wide in ((1., (.86, .16, .02), 1.), (.80, (1., .46, .05), .74), (.56, (1., .84, .34), .46)):
        for k in range(9):                                                      # the flame lies back on its way
            y = (k - 4) * 6.2 * wide
            long = (150 - abs(k - 4) * 17) * much * d.uniform(.78, 1.)
            line = np.column_stack([np.linspace(c[0] + 14, c[0] - long, 9), c[1] + y * np.linspace(1, 1.25, 9) + np.cumsum(d.normal(0, 1.7, 9))])
            s.stroke(line, [21 * wide, 20 * wide, 12 * wide, 0], colour, .95, soft=1.)
    outlined(s, np.array([(142, 43), (176, 42), (190, 51), (214, 53), (214, 64), (190, 66), (176, 74), (142, 73)]), (.16, .20, .10), 4.5)
    s.stroke([(148, 48), (175, 47)], [0, 5, 0], (.74, .84, .52))
    s.shape(np.array([(136, 40), (158, 46), (152, 58), (160, 70), (136, 76), (120, 58)]), (1., .70, .20), .92, soft=2.4)
    return s


if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    made = {**{f'cut_{k}': cut(k + 3) for k in range(3)}, **{f'stab_{k}': stab(k + 5) for k in range(2)}, **{f'hole_{k}': hole(k + 7) for k in range(2)},
            **{f'bruise_{k}': bruise(k + 9) for k in range(2)}, 'burn_0': burn(11), 'burn_1': burn(12), 'ember_0': burn(11, True), 'ember_1': burn(12, True),
            **{f'blight_{k}': blight(k + 13) for k in range(2)}, 'ball': ball(), 'streak': streak(), **{f'smoke_{k}': smoke(k + 15) for k in range(3)},
            'spark': spark(), 'drop': drop(), **{f'flash_{k}': flash(k + 18) for k in range(2)}, **{f'chip_{k}': chip(k + 20) for k in range(2)}, **{f'splinter_{k}': splinter(k + 23) for k in range(2)},
            **{f.__name__: f() for f in (dagger, dart, hatchet, flask, bomb, hook, brand)}}
    only = sys.argv[2:]
    made = {name: sheet for name, sheet in made.items() if not only or name in only}
    for name, sheet in made.items():
        sheet.save(f'{out}/{name}.png')
    print(len(made), 'pictures,', sum(os.path.getsize(f'{out}/{n}.png') for n in made) >> 10, 'KB')
