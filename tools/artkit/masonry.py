"""Draws house walls of our own: courses of rough stone under old plaster, with notices nailed to it, in ink and paint.

    python masonry.py out.png [width height seed]

Everything is measured in the places' units (a hero is 2.1 tall). Rows run from the top, y counts from the ground.
`again.py` lays these walls over fronts whose own paint is too coarse for the screen (its table OWN).
"""
import cv2
import numpy as np

FINE = 2                     # drawn in twice the size, then halved
SHIFT = 4                    # cv2 draws to a sixteenth of a dot


def smooth(shape, cells, dice):
    """Soft noise from 0 to 1 with about this many spots across and down."""
    small = dice.random((max(2, int(cells[1])) + 3, max(2, int(cells[0])) + 3)).astype(np.float32)
    big = cv2.resize(small, (shape[1], shape[0]), interpolation=cv2.INTER_CUBIC)
    return np.clip(big, 0, 1)


def ragged(points, step, rough, dice, closed=True):
    """A line through these points as a hand draws it: in short steps that never run quite straight."""
    p = np.asarray(points, float)
    q = np.roll(p, -1, 0) if closed else p[1:]
    p = p if closed else p[:-1]
    out = []
    for a, b in zip(p, q):
        long = np.linalg.norm(b - a)
        n = max(1, int(long / step))
        along = np.arange(n) / n
        side = np.array([a[1] - b[1], b[0] - a[0]]) / max(long, 1e-6)
        away = np.interp(along, np.linspace(0, 1, max(2, n // 3 + 1)), dice.normal(0, rough, max(2, n // 3 + 1)))
        away *= np.minimum(1, 4 * np.minimum(along, 1 - along) + .25)
        out.append(a + (b - a) * along[:, None] + side * away[:, None])
    if not closed:
        out.append(q[-1:])
    return np.concatenate(out)


def curve(points, step=.02):
    """A smooth line through a few points."""
    p = np.asarray(points, float)
    if len(p) < 3:
        return np.linspace(p[0], p[-1], max(3, int(np.linalg.norm(p[-1] - p[0]) / step)))
    q = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    out = []
    for k in range(1, len(q) - 2):
        a, b, c, d = q[k - 1:k + 3]
        t = np.linspace(0, 1, max(3, int(np.linalg.norm(c - b) / step)), endpoint=False)[:, None]
        out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    return np.concatenate([*out, p[-1:]])


def washes(noise, steps=5, soft=.16):
    """Noise in a few flat tones with a firm edge between them, as paint dries."""
    x = noise * steps
    low = np.floor(x)
    return (low + np.clip((x - low - .5) / soft + .5, 0, 1)) / steps


class Wall:
    def __init__(self, width, height, per=256, seed=1):
        self.width, self.height, self.per = width, height, per * FINE
        self.dice = np.random.default_rng(seed)
        self.rows, self.columns = int(round(height * self.per)), int(round(width * self.per))
        self.dots = np.zeros((self.rows, self.columns, 3), np.float32)
        self.dots[:] = (.035, .034, .036)

    # ---- the brush ----

    def _at(self, points):
        p = np.asarray(points, float)
        return np.column_stack([p[:, 0] * self.per, (self.height - p[:, 1]) * self.per])

    def _box(self, p, rim):
        x0, y0 = np.floor(p.min(0) - rim).astype(int)
        x1, y1 = np.ceil(p.max(0) + rim + 1).astype(int)
        x0, y0, x1, y1 = max(0, x0), max(0, y0), min(self.columns, x1), min(self.rows, y1)
        return None if x0 >= x1 or y0 >= y1 else (x0, y0, x1, y1)

    def mask(self, shapes, soft=0.):
        """How far these shapes cover the dots of the box around them."""
        flat = [self._at(s) for s in shapes]
        soft *= self.per
        box = self._box(np.concatenate(flat), soft * 2 + 2)
        if box is None:
            return None, None
        x0, y0, x1, y1 = box
        cover = np.zeros((y1 - y0, x1 - x0), np.uint8)
        for p in flat:
            cv2.fillPoly(cover, [np.round((p - [x0, y0]) * (1 << SHIFT)).astype(np.int32)], 255, cv2.LINE_AA, SHIFT)
        cover = cover.astype(np.float32) / 255
        if soft > .6:
            cover = cv2.GaussianBlur(cover, (0, 0), soft)
        return box, cover

    def lay(self, box, cover, colour, much=1.):
        """Paint over what is there. A colour may be one, or a picture as large as the box."""
        if box is None:
            return
        x0, y0, x1, y1 = box
        a = (cover * much)[..., None]
        here = self.dots[y0:y1, x0:x1]
        here *= 1 - a
        here += a * np.asarray(colour, np.float32)

    def shape(self, points, colour, much=1., soft=0., within=None):
        box, cover = self.mask([points], soft)
        if box is not None and within is not None:
            cover = cover * self._part(within, box)
        self.lay(box, cover, colour, much)

    @staticmethod
    def _part(other, box):
        """The part of another mask that lies in this box."""
        (a0, b0, a1, b1), cover = other
        x0, y0, x1, y1 = box
        out = np.zeros((y1 - y0, x1 - x0), np.float32)
        u0, v0, u1, v1 = max(a0, x0), max(b0, y0), min(a1, x1), min(b1, y1)
        if u0 < u1 and v0 < v1:
            out[v0 - y0:v1 - y0, u0 - x0:u1 - x0] = cover[v0 - b0:v1 - b0, u0 - a0:u1 - a0]
        return out

    def ribbon(self, line, wide):
        """A stroke along a line; its width may change on the way."""
        p = np.asarray(line, float)
        wide = np.broadcast_to(np.asarray(wide, float), len(p)) / 2
        way = np.gradient(p, axis=0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        side = np.column_stack([-way[:, 1], way[:, 0]]) * wide[:, None]
        return np.concatenate([p + side, (p - side)[::-1]])

    def stroke(self, line, wide, colour=(.012, .011, .013), much=1., soft=0., within=None):
        self.shape(self.ribbon(line, wide), colour, much, soft, within)

    def wedge(self, start, way, long, wide, **how):
        """A short stroke of the pen that ends in a point."""
        t = np.linspace(0, 1, 6)[:, None]
        bend = np.array([-way[1], way[0]]) * self.dice.normal(0, .06) * long
        self.stroke(np.asarray(start) + np.asarray(way) * long * t + bend * np.sin(t * np.pi), wide * (1 - t[:, 0]) ** .7 + .0015, **how)

    # ---- stones ----

    def stone(self, corners, tone, chipped=.35):
        """One stone: colour, light from the upper left, brush marks, then the ink."""
        d = self.dice
        c = np.asarray(corners, float)
        low, high = c.min(0), c.max(0)
        size = high - low
        # a chipped corner here and there
        out = []
        for k in range(4):
            a, b, e = c[k - 1], c[k], c[(k + 1) % 4]
            if d.random() < chipped:
                cut = d.uniform(.03, .11)
                out += [b + (a - b) / np.linalg.norm(a - b) * cut * d.uniform(.6, 1.4), b + (e - b) / np.linalg.norm(e - b) * cut * d.uniform(.6, 1.4)]
            else:
                out.append(b + (c.mean(0) - b) * .03)
        edge = ragged(out, .035, .009, d)
        box, cover = self.mask([edge])
        if box is None:
            return
        inside = box, cover
        self.lay(box, cover, tone)
        tone = np.asarray(tone)
        # broad brush marks, lighter above and to the left, darker below
        for _ in range(int(4 + 9 * size[0])):
            x, y = d.uniform(low, high)
            up = (y - low[1]) / size[1] * .8 + (1 - (x - low[0]) / size[0]) * .4 - .55
            long, turn = d.uniform(.08, .3), d.normal(0, .35)
            line = np.array([[x - long / 2, y], [x, y + d.normal(0, .012)], [x + long / 2, y]])
            line = (line - [x, y]) @ np.array([[np.cos(turn), np.sin(turn)], [-np.sin(turn), np.cos(turn)]]) + [x, y]
            shade = tone * (1 + .75 * up + d.normal(0, .12)) + d.normal(0, .012, 3)
            self.stroke(line, np.array([.01, d.uniform(.03, .1), .012]), np.clip(shade, .01, 1), d.uniform(.25, .6), soft=.004, within=inside)
        self.stroke(np.array([[low[0], low[1] + .02], [high[0], low[1] + .02]]), min(.13, size[1] * .42), tone * .32, .62, soft=.02, within=inside)
        self.stroke(np.array([[high[0] - .01, low[1]], [high[0] - .01, high[1]]]), .07, tone * .38, .5, soft=.014, within=inside)
        # the light on the upper edge, broken as a dry brush leaves it
        y = high[1] - d.uniform(.018, .03)
        x = low[0] + .03
        while x < high[0] - .05:
            long = d.uniform(.05, .28)
            if d.random() < .8:
                t = np.linspace(x, min(x + long, high[0] - .03), 5)
                self.stroke(np.column_stack([t, y + d.normal(0, .004, 5)]), np.array([.004, .02, .024, .016, .003]) * d.uniform(.7, 1.3), np.clip(tone * 1.75 + .03, 0, 1), .75, within=inside)
            x += long + d.uniform(.01, .06)
        # grain: the smallest marks
        for _ in range(int(26 * size[0] * size[1] / .2)):
            x, y = d.uniform(low, high)
            light = d.random() < .4
            self.wedge((x, y), (np.cos(a := d.uniform(-.7, .3)), np.sin(a)), d.uniform(.012, .04), d.uniform(.004, .009),
                       colour=np.clip(tone * (1.6 if light else .35), 0, 1), much=.55, within=inside)
        # hatching out of the lower right corner
        for k in range(d.integers(2, 6)):
            self.wedge((high[0] - .005, low[1] + .03 + k * d.uniform(.022, .034)), (-1, -.16 + d.normal(0, .1)), d.uniform(.05, .15), d.uniform(.009, .016), within=inside)
        for _ in range(d.integers(0, 4)):
            x = d.uniform(low[0] + .05, high[0] - .03)
            self.wedge((x, low[1] + .004), (d.normal(0, .25), 1), d.uniform(.03, .1), d.uniform(.008, .016), within=inside)
        if d.random() < .3 and size[0] > .35:
            self.crack((d.uniform(low[0] + .1, high[0] - .1), high[1] if d.random() < .6 else low[1]), size[1] * d.uniform(.5, 1.), within=inside)
        # the outline, heavy below and to the right
        way = np.roll(edge, -1, 0) - np.roll(edge, 1, 0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        out_ = np.column_stack([way[:, 1], -way[:, 0]])
        if np.mean(np.einsum('ij,ij->i', out_, edge - edge.mean(0))) < 0:
            out_ = -out_
        heavy = np.clip(.5 + .5 * (out_ @ [.45, -.85]), 0, 1)
        wide = .010 + .022 * heavy + np.interp(np.arange(len(edge)), np.linspace(0, len(edge), 12), d.normal(0, .004, 12))
        ring = np.r_[edge, edge[:2]]
        self.stroke(ring, np.maximum(np.r_[wide, wide[:2]], .006))

    def crack(self, start, long, within=None, wide=.013):
        d = self.dice
        start = np.asarray(start, float)
        down = -1 if start[1] > self.height / 2 or d.random() < .7 else 1
        p, way = [start], np.array([d.normal(0, .35), down])
        while long > 0:
            step = d.uniform(.03, .09)
            way = way + d.normal(0, .5, 2) * [1, .3]
            way /= np.linalg.norm(way)
            p.append(p[-1] + way * step)
            long -= step
        p = np.array(p)
        self.stroke(p, wide * np.linspace(1, .15, len(p)) + .0015, within=within)
        for k in range(1, len(p) - 1):
            if d.random() < .35:
                side = np.array([d.choice([-1, 1]) * .9, down * .5])
                self.wedge(p[k], side / np.linalg.norm(side), d.uniform(.03, .1), wide * .6, within=within)

    def courses(self, tone=(.30, .31, .335), low=.24, high=.43):
        """The whole wall in stones, course upon course."""
        d = self.dice
        y, before = -.12, np.array([])
        tone = np.asarray(tone)
        while y < self.height:
            tall = d.uniform(low, high)
            x, joints = -d.uniform(0, .5), []
            while x < self.width:
                wide = d.uniform(.3, .55) if d.random() < .35 else d.uniform(.5, 1.0)
                if len(before) and np.abs(before - (x + wide)).min() < .09:
                    wide += .14
                gap = .016
                corners = np.array([[x + gap, y + tall - gap], [x + wide - gap, y + tall - gap], [x + wide - gap, y + gap], [x + gap, y + gap]])
                corners += d.normal(0, .011, (4, 2))
                own = tone * d.uniform(.62, 1.2) + np.array([.016, .004, -.016]) * np.clip(d.normal(0, .8), -1.4, 1.4)
                self.stone(corners, np.clip(own, .03, 1))
                x += wide
                joints.append(x)
            before = np.array(joints)
            y += tall
        return self

    # ---- plaster ----

    def plaster(self, where, tone=(.35, .335, .305), least=.06):
        """Old plaster over the stones where `where` (a picture of 64 dots a unit, rows from the top) is above .5."""
        d, coarse, rim = self.dice, 64, 24                  # it goes on beyond the picture, or its rim would be inked there
        blobs, _ = cv2.findContours(cv2.copyMakeBorder((where > .5).astype(np.uint8), *[rim] * 4, cv2.BORDER_REPLICATE), cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
        lines = [np.column_stack([(b[:, 0, 0] - rim) / coarse, self.height - (b[:, 0, 1] - rim) / coarse]) for b in blobs if cv2.contourArea(b) > least * coarse * coarse]
        lines = [ragged(l[::3], .02, .006, d) for l in lines if len(l) > 24]
        if not lines:
            return self
        flat = [self._at(l) for l in lines]
        box = self._box(np.concatenate(flat), 40)
        x0, y0, x1, y1 = box
        cover = np.zeros((y1 - y0, x1 - x0), np.uint8)
        cv2.fillPoly(cover, [np.round((p - [x0, y0]) * (1 << SHIFT)).astype(np.int32) for p in flat], 255, cv2.LINE_AA, SHIFT)
        cover = cover.astype(np.float32) / 255
        shape = cover.shape
        wide, tall = shape[1] / self.per, shape[0] / self.per
        # its thickness throws a shadow on the stones below and to the right
        off = int(.035 * self.per)
        shadow = cv2.GaussianBlur(np.roll(np.roll(cover, off, 0), off // 2, 1), (0, 0), .012 * self.per)
        self.dots[y0:y1, x0:x1] *= 1 - .72 * np.clip(shadow - cover, 0, 1)[..., None]
        # clouds, brush and damp
        cloud = washes(.6 * smooth(shape, (wide * 1.1, tall * 1.4), d) + .4 * smooth(shape, (wide * 3.4, tall * 4.2), d), 9, .3)
        patch = washes(.5 * smooth(shape, (wide * 2.6, tall * 5), d) + .5 * smooth(shape, (wide * 9, tall * 16), d), 7, .22)
        fine = smooth(shape, (wide * 34, tall * 60), d) - .5
        colour = np.asarray(tone, np.float32) * (.42 + .72 * cloud + .42 * patch + .10 * fine)[..., None]
        drip = washes(smooth(shape, (wide * 8, max(2, tall * .8)), d), 5, .4)
        colour *= (1 - .26 * np.clip(drip * 2.2 - 1.1, 0, 1))[..., None]
        damp = washes(np.clip(smooth(shape, (wide * 1.1, tall * 1.1), d) * 2 - 1.05, 0, 1), 4, .3)[..., None]
        colour = colour * (1 - .45 * damp) + np.array((.15, .15, .13), np.float32) * .35 * damp
        self.lay(box, cover, colour)
        inside = box, cover
        # light on the edges that look up, ink all round, cracks inwards
        for l in lines:
            if len(l) < 30:
                continue
            way = np.gradient(np.r_[l, l[:1]], axis=0)[:-1]
            way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
            out_ = np.column_stack([way[:, 1], -way[:, 0]])
            heavy = np.clip(.5 + .5 * (out_ @ [.4, -.9]), 0, 1)
            heavy = heavy if self._holds(l) else 1 - heavy
            n = len(l)
            wide_ = .007 + .024 * heavy + np.interp(np.arange(n), np.linspace(0, n, max(4, n // 12)), d.normal(0, .005, max(4, n // 12)))
            self.stroke(np.r_[l, l[:2]], np.maximum(np.r_[wide_, wide_[:2]], .004))
            for k in range(0, n, 7):
                r = d.random()
                into = -out_[k] if self._holds(l) else out_[k]
                if r < .10:
                    self.crack(l[k], d.uniform(.12, .5), within=inside, wide=.009)
                elif r < .45:
                    self.wedge(l[k], into + d.normal(0, .3, 2), d.uniform(.02, .07), d.uniform(.007, .014), within=inside)
        for _ in range(int(wide * tall * 1.1)):         # hair cracks and pits of its own
            x, y = x0 / self.per + d.uniform(0, wide), self.height - y0 / self.per - d.uniform(0, tall)
            if d.random() < .3:
                self.crack((x, y), d.uniform(.15, .55), within=inside, wide=.007)
            for _ in range(d.integers(1, 5)):
                a = d.uniform(-.6, .6)
                self.wedge((x + d.normal(0, .12), y + d.normal(0, .12)), (np.cos(a), np.sin(a)), d.uniform(.012, .045), d.uniform(.004, .011),
                           colour=(.05, .045, .04) if d.random() < .7 else np.clip(np.asarray(tone) * 1.7, 0, 1), much=.7, within=inside)
        return self

    @staticmethod
    def _holds(line):
        """True for an outline, False for a hole (cv2 runs round them the other way)."""
        x, y = line[:, 0], line[:, 1]
        return np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y) > 0

    # ---- what people leave on walls ----

    def notice(self, x, y, wide, tall, turn=0., kind=None, burnt=0.):
        """A sheet nailed to the wall. (x, y) is the middle of its upper edge."""
        d = self.dice
        kind = kind or d.choice(['words', 'candle', 'key', 'face', 'moth', 'words'])
        c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        put = lambda p: np.asarray(p, float) @ np.array([[c, s], [-s, c]]) + [x, y]  # noqa: E731
        half = wide / 2
        curl = d.uniform(.06, .15) if d.random() < .7 else 0
        side = d.choice([-1, 1])
        foot = [[half, -tall], [-half, -tall]]
        if curl:
            foot = [[half, -tall + curl], [half - curl, -tall], [-half, -tall]] if side > 0 else [[half, -tall], [-half + curl, -tall], [-half, -tall + curl]]
        body = ragged(np.array([[-half, 0], [half, 0], *foot]), .03, .0055, d)
        if burnt:                               # the fire took its lower edge
            low = body[:, 1] < -tall * (1 - burnt)
            body[low, 1] = -tall * (1 - burnt) + np.interp(body[low, 0], np.linspace(-half, half, 9), d.normal(0, .035, 9)) + .02
        whole = put(body)
        self.shape(whole + [.022, -.028], (.008, .008, .01), .62, soft=.016)
        tone = np.array([.60, .52, .385]) * d.uniform(.76, 1.06) + np.array([.012, 0, -.02]) * d.normal(0, 1)
        box, cover = self.mask([whole])
        if box is None:
            return self
        shape = cover.shape
        stain = washes(.6 * smooth(shape, (2.5, 3), d) + .4 * smooth(shape, (7, 9), d), 6, .3)
        colour = tone.astype(np.float32) * (.62 + .72 * stain)[..., None]
        fold = np.abs(np.linspace(0, 1, shape[0]) - d.uniform(.4, .6))
        colour *= (1 - .22 * np.exp(-(fold / .012) ** 2) + .10 * np.exp(-((fold - .02) / .014) ** 2)).astype(np.float32)[:, None, None]
        self.lay(box, cover, colour)
        inside = box, cover
        ink = dict(colour=(.045, .035, .03), much=.9, within=inside)
        line = lambda points, w, **more: self.stroke(put(points), w, **{**ink, **more})  # noqa: E731
        end = tall * (1 - burnt) - .06
        # a heading in broad strokes of the pen, as if from a distance: nobody can read it any more
        at, top = -half + wide * .14, -.075 - tall * .02
        big = min(.085, wide * .15)
        while at < half - wide * .16:
            w = big * d.uniform(.5, .85)
            for _ in range(d.integers(2, 4)):
                a, b = (at + d.uniform(0, w), top - d.uniform(0, big * .2)), (at + d.uniform(0, w), top - big * d.uniform(.7, 1.))
                line(np.linspace(a, b, 4), np.array([.012, .017, .015, .006]) * wide / .55)
            if d.random() < .7:
                h = top - big * d.uniform(.15, .8)
                line(np.linspace((at, h), (at + w, h + d.normal(0, .008)), 4), np.array([.004, .010, .010, .004]) * wide / .55)
            at += w + .018
        down = top - big - .05

        def words(low, high):
            y_ = high
            while y_ > low:
                x_ = -half + wide * d.uniform(.10, .16)
                while x_ < half - wide * .14:
                    long = d.uniform(.03, .12) * wide / .55
                    t = np.linspace(x_, min(x_ + long, half - wide * .1), 7)
                    line(np.column_stack([t, y_ + d.normal(0, .0045, 7)]), d.uniform(.004, .009, 7), much=.8)
                    x_ += long + d.uniform(.012, .03)
                y_ -= .034 * max(1, wide / .6)
        middle = (down - end) / 2
        r = min(wide * .40, (down + end) * .42)
        if kind == 'words' or r < .06:
            words(-end, down)
        else:
            words(-end, -end + .05)
            pen = lambda points, w: line(curve(points, .015), np.interp(np.linspace(0, 1, len(curve(points, .015))), np.linspace(0, 1, np.size(w)), np.atleast_1d(w)) * 1.25)  # noqa: E731
            {'candle': self._candle, 'key': self._key, 'face': self._face, 'moth': self._moth}[kind](pen, middle + .035, r)
        # the paper's own edge, the corner that rolls up, the nail
        self.stroke(np.r_[whole, whole[:2]], .010 + .008 * d.random(), (.02, .015, .012))
        if burnt:
            self.stroke(put(np.column_stack([np.linspace(-half, half, 14), np.interp(np.linspace(-half, half, 14), *self._foot(body))])) + [0, .012],
                        np.abs(d.normal(.05, .015, 14)), (.02, .012, .008), .85, soft=.006, within=inside)
        if curl and not burnt:
            a, b = ([half, -tall + curl], [half - curl, -tall]) if side > 0 else ([-half + curl, -tall], [-half, -tall + curl])
            tip = [(a[0] + b[0]) / 2 - side * curl * .42, (a[1] + b[1]) / 2 + curl * .42]
            roll = put([a, b, tip])
            self.shape(roll + [-.006 * side, .010], (.02, .016, .012), .6, soft=.008, within=inside)
            self.shape(roll, tone * .52)
            self.stroke(np.r_[roll, roll[:2]], .010, (.02, .015, .012))
        nail = put([[d.normal(0, .015), -.03]])[0]
        dot = nail + .017 * np.column_stack([np.cos(np.linspace(0, 6.283, 12)), np.sin(np.linspace(0, 6.283, 12))])
        self.shape(dot + [.008, -.012], (.01, .01, .01), .8)
        self.shape(dot, (.13, .12, .12))
        self.shape(nail + [-.004, .005] + (dot - nail) * .35, (.55, .53, .5))
        return self

    @staticmethod
    def _foot(body):
        order = np.argsort(body[:, 0])
        low = body[order][body[order][:, 1] < np.median(body[:, 1])]
        return low[:, 0], low[:, 1]

    # small pictures of our own for the notices

    def _candle(self, line, y, r):
        """A candle that has been put out, its smoke still rising."""
        for side in (-1, 1):
            line([[side * r * .24, y - r * .8], [side * r * .21, y - r * .3], [side * r * .22, y + r * .12]], .011)
        line([[-r * .6, y - r * .80], [-r * .25, y - r * .95], [r * .25, y - r * .95], [r * .6, y - r * .80]], [.004, .016, .016, .004])
        line([[-r * .22, y + r * .12], [0, y + r * .20], [r * .22, y + r * .10]], .009)
        line([[0, y + r * .16], [r * .03, y + r * .32]], .010)
        line([[r * .02, y + r * .36], [r * .16, y + r * .5], [-r * .10, y + r * .66], [r * .12, y + r * .84], [0, y + r]], [.010, .008, .007, .005, .002])
        for k in range(5):
            line([[r * .05, y - r * (.70 - k * .17)], [r * .19, y - r * (.75 - k * .17)]], [.003, .010])
        line([[-r * .21, y - r * .05], [-r * .30, y - r * .18], [-r * .25, y - r * .32]], [.008, .012, .003])     # wax

    def _key(self, line, y, r):
        """A key with a broken bit."""
        a = np.linspace(0, 6.4, 14)
        line(np.column_stack([np.cos(a) * r * .30, y + r * .62 + np.sin(a) * r * .30]), .013)
        line(np.column_stack([np.cos(a) * r * .14, y + r * .62 + np.sin(a) * r * .14]), .007)
        line([[0, y + r * .32], [0, y - r * .92]], .018)
        line([[0, y - r * .86], [r * .36, y - r * .86]], [.016, .012])
        line([[r * .34, y - r * .88], [r * .33, y - r * .66]], .012)
        line([[0, y - r * .58], [r * .18, y - r * .56]], [.014, .005])
        line([[-r * .13, y + r * .18], [r * .13, y + r * .20]], .010)

    def _face(self, line, y, r):
        """Somebody is missing: a head without a face."""
        a = np.linspace(.4, 6.75, 16)
        line(np.column_stack([np.cos(a) * r * .38, y + r * .36 + np.sin(a) * r * .52]), [.008, .014, .012, .007])
        line([[-r * .95, y - r * .9], [-r * .72, y - r * .48], [-r * .16, y - r * .22]], [.004, .014, .010])
        line([[r * .95, y - r * .9], [r * .72, y - r * .48], [r * .16, y - r * .22]], [.004, .014, .010])
        line([[-r * .15, y - r * .2], [0, y - r * .5], [r * .15, y - r * .2]], .008)
        for k in range(8):
            h = y + r * (.74 - k * .105)
            line([[-r * (.20 + .06 * (k in (2, 3, 4))), h - r * .05], [r * (.22 + .06 * (k in (2, 3, 4))), h + r * .06]], [.003, .010, .004])

    def _moth(self, line, y, r):
        """A moth, wings open."""
        line([[0, y + r * .45], [0, y - r * .1], [0, y - r * .6]], [.012, .024, .006])
        for s in (-1, 1):
            line([[0, y + r * .3], [s * r * .5, y + r * .8], [s * r * .98, y + r * .62], [s * r * .72, y + r * .08], [0, y + r * .02]], [.008, .013, .012, .008])
            line([[0, y - r * .02], [s * r * .55, y - r * .12], [s * r * .62, y - r * .60], [s * r * .28, y - r * .72], [0, y - r * .22]], [.006, .012, .011, .006])
            a = np.linspace(0, 6.4, 9)
            line(np.column_stack([s * r * .60 + np.cos(a) * r * .11, y + r * .45 + np.sin(a) * r * .11]), .009)
            line([[0, y + r * .45], [s * r * .12, y + r * .8], [s * r * .30, y + r * .95]], [.006, .003])
            for k in range(3):
                line([[s * r * .16, y + r * (.22 - k * .09)], [s * r * (.52 - k * .06), y + r * (.18 - k * .07)]], [.006, .002])

    def daub(self, x, y, r, colour=(.30, .055, .045), much=.62):
        """Red paint on the wall: an open book, and a flame over it. Those who hold this quarter burn what others wrote."""
        d = self.dice

        def dry(points, wide):
            p = curve(np.asarray(points, float) * r + [x, y], .03)
            way = np.gradient(p, axis=0)
            way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
            side, t = np.column_stack([-way[:, 1], way[:, 0]]), np.linspace(0, 1, len(p))
            self.stroke(p, wide * .80 * np.interp(t, (0, .08, .7, 1), (.6, 1, .9, .1)), colour, much)
            for k in range(7):                  # a dry brush leaves its hairs apart
                off = (k - 3) / 6 * wide * 1.05 + d.normal(0, wide * .05)
                a, b = sorted((d.uniform(0, .25), d.uniform(.55, 1.05)))
                part = (t >= a) & (t <= b)
                if part.sum() > 3:
                    q = p[part] + side[part] * off + d.normal(0, .0015, (part.sum(), 2))
                    self.stroke(q, wide * d.uniform(.06, .16) * np.interp(np.linspace(0, 1, len(q)), (0, .2, .8, 1), (.3, 1, .8, .1)), np.asarray(colour) * d.uniform(.8, 1.25), much)

        w = .13 * r / .6
        dry([[-1.05, -.30], [-.55, -.12], [-.08, -.42]], w)
        dry([[1.05, -.28], [.55, -.10], [.02, -.42]], w)
        dry([[-1.03, -.30], [-1.0, -.62], [-.98, -.86]], w * .8)
        dry([[1.03, -.28], [1.0, -.62], [.98, -.84]], w * .8)
        dry([[-1.0, -.84], [-.5, -.68], [-.02, -.96]], w)
        dry([[1.0, -.82], [.5, -.66], [0, -.96]], w)
        dry([[-.02, -.42], [-.01, -.9]], w * .6)
        dry([[-.28, -.02], [-.52, .32], [-.22, .66], [-.20, 1.15]], w)
        dry([[-.20, 1.15], [.10, .84], [.12, .62], [.38, .78], [.50, .34], [.26, -.02]], w)
        dry([[-.04, .02], [-.14, .24], [.06, .46]], w * .7)
        for _ in range(5):                      # it ran down while it was wet
            a, b = d.uniform(-.95, .95), d.uniform(-.75, -.25)
            long = d.uniform(.15, .6) * r
            self.stroke(np.array([[x + a * r, y + b * r], [x + a * r + d.normal(0, .004), y + b * r - long]]), [.016, .005], colour, much)
        return self

    def soot(self, foot=2.0, much=.70):
        """Damp and dirt from the ground up."""
        rise = np.linspace(self.height, 0, self.rows)
        edge = foot * (.55 + .9 * smooth((1, self.columns), (self.width * 1.2, 1), self.dice)[0])
        for top in range(0, self.rows, 512):
            y = rise[top:top + 512, None]
            dark = np.clip(1 - y / edge[None], 0, 1) ** 1.4 * much
            self.dots[top:top + 512] *= (1 - dark)[..., None]
        return self

    def picture(self):
        """Rows from the top, 8 bit."""
        small = cv2.resize(self.dots, (self.columns // FINE, self.rows // FINE), interpolation=cv2.INTER_AREA)
        return np.clip(small * 255 + .5, 0, 255).astype(np.uint8)


def house(width, height, seed=1, per=256, covered=.5, notices=(), daubs=(), tone=(.30, .31, .335)):
    """A house wall: stones, plaster over about this share of it above a man's knee, and what hangs there."""
    w = Wall(width, height, per, seed)
    w.courses(tone)
    shape = int(height * 64), int(width * 64)
    d = w.dice
    where = .62 * smooth(shape, (width * .55, height * .55), d) + .26 * smooth(shape, (width * 1.7, height * 1.7), d) + .12 * smooth(shape, (width * 6, height * 6), d)
    rise = np.linspace(height, 0, shape[0])[:, None]
    where = where + .20 * np.clip((rise - 1.1) / 1.6, -1, 1)
    level = np.quantile(where, 1 - covered)
    w.plaster(np.clip(where - level + .5, 0, 1))
    for x, y, r in daubs:
        w.daub(x, y, r)
    for n in notices:
        w.notice(*n[:4], **(n[4] if len(n) > 4 else {}))
    return w.soot()


class Front:
    """A plain house front of a baked place: which triangles it is, and the wall that is drawn on it. x and y are the place's own."""

    def __init__(self, prefab, z, left, right, top=8.4, dark=(), askew=.06, **how):
        self.prefab, self.z, self.left, self.right, self.top, self.dark, self.askew, self.how = prefab, z, left, right, top, dark, askew, how

    def picture(self, per=256):
        how = dict(self.how)
        for name in ('notices', 'daubs'):
            how[name] = [(one[0] - self.left, *one[1:]) for one in how.get(name, ())]
        out = house(self.right - self.left, self.top, per=per, **how).picture()
        for x0, y0, x1, y1 in self.dark:                # behind bars and frames there is no wall
            a, b = int((x0 - self.left) * per), int((x1 - self.left) * per)
            out[int((self.top - y1) * per):int((self.top - y0) * per), max(0, a):b] = 3
        return out


FRONTS = {
    ('dd2_city', 'room-gatehouse.gltf'): [Front('city_bigwall_main', 9.77, -6.4, 12.2, seed=5, covered=.55, daubs=[(-3.5, 6.1, .62), (10.6, 5.5, .66)], notices=[
        (-4.55, 5.05, .62, .92, dict(turn=-4, kind='face')), (-3.92, 4.72, .52, .70, dict(turn=5, kind='words')),
        (-4.95, 3.70, .66, .95, dict(turn=3, kind='key', burnt=.22)), (-4.02, 3.62, .72, 1.02, dict(turn=-3, kind='candle')),
        (-3.18, 4.05, .60, .86, dict(turn=4, kind='moth')), (-3.05, 2.86, .54, .74, dict(turn=-6, kind='words')),
        (8.35, 4.9, .60, .84, dict(turn=4, kind='words')), (9.75, 4.35, .66, .94, dict(turn=-3, kind='face')), (10.55, 4.1, .52, .72, dict(turn=5, kind='moth', burnt=.3))])],
    ('dd2_city', 'room-court.gltf'): [
        Front('city_big_wall_sides_01', 10.44, -32.2, -7.3, seed=11, covered=.5, daubs=[(-12.6, 5.3, .75), (-20.5, 4.8, .8)], notices=[
            (-13.7, 3.6, .62, .9, dict(turn=4, kind='candle')), (-11.4, 3.9, .56, .8, dict(turn=-5, kind='words'))]),
        Front('city_big_wall_sides_01', 10.44, 7.6, 32.7, seed=12, covered=.5, daubs=[(12.9, 5.4, .75), (21.0, 4.9, .8)], notices=[
            (11.7, 4.0, .6, .86, dict(turn=-4, kind='face')), (13.9, 3.7, .56, .8, dict(turn=5, kind='words', burnt=.25))])],
    ('dd2_city', 'room-pyre.gltf'): [Front('city_big_wall_sides_01', 10.54, 7.0, 32.2, seed=14, covered=.45, daubs=[(12.9, 5.7, .8), (21.4, 5.0, .8)], notices=[
        (8.7, 4.9, .6, .86, dict(turn=4, kind='words', burnt=.3)), (13.6, 3.9, .62, .9, dict(turn=-4, kind='key', burnt=.2))])],
}


if __name__ == '__main__':
    import sys
    from PIL import Image
    out, *rest = sys.argv[1:]
    width, height, seed = [float(v) for v in rest] if len(rest) == 3 else (6., 6., 3.)
    hang = [(1.2, 4.6, .55, .8, dict(turn=-3, kind='face')), (1.75, 4.3, .5, .66, dict(turn=5)), (2.7, 4.0, .7, .95, dict(turn=2, kind='candle')),
            (3.45, 3.6, .55, .75, dict(turn=-6, kind='moth')), (2.2, 3.0, .6, .85, dict(turn=4, kind='key', burnt=.25)), (3.1, 2.5, .5, .6, dict(turn=-4))]
    Image.fromarray(house(width, height, int(seed), notices=hang, daubs=[(4.7, 4.6, .62)]).picture()).save(out)
