"""Objects of our own hand: modelled and painted here, where DD2 has nothing that could stand for them.

Colours are what the screen shows (0 to 1); the paint already carries its ink, its brush marks and the light that lies on a
form, as DD2's does. Everything is measured in the places' units (a hero is 2.8 high)."""
import functools
import zlib

import cv2
import numpy as np
from PIL import Image

import masonry
from things import Mesh, Paint, Thing, flat_normals, tube

INK = (.020, .017, .022)


class Own:
    """A picture drawn here, in the shape in which the kit takes a texture of DD2's."""

    def __init__(self, name, rgb):
        self.m_Name, self.name, self.path_id, self.assets_file = name, name, zlib.crc32(name.encode()), self
        self.image = Image.fromarray(rgb).convert('RGBA')

    def read(self):
        return self


class Leaf(masonry.Wall):
    """A sheet to paint on: x to the right, y up, its corner (x0, y0) where one likes."""

    def __init__(self, x0, y0, x1, y1, per=330, seed=1, ground=(.3, .3, .3)):
        super().__init__(x1 - x0, y1 - y0, per, seed)
        self.x0, self.y0 = x0, y0
        self.dots[:] = ground
        rows, columns = np.mgrid[:self.rows, :self.columns]
        self.x = (x0 + (columns + .5) / self.per).astype(np.float32)
        self.y = (y1 - (rows + .5) / self.per).astype(np.float32)

    def _at(self, points):
        return super()._at(np.asarray(points, float) - [self.x0, self.y0])

    def wash(self, cover, colour):
        """Over the whole sheet: cover says how much where, the colour may be a picture too."""
        a = np.clip(cover, 0, 1)[..., None]
        self.dots *= 1 - a
        self.dots += a * np.asarray(colour, np.float32)

    def shade(self, by):
        self.dots *= np.asarray(by, np.float32)[..., None]

    def noise(self, across, down=None):
        return masonry.smooth(self.dots.shape[:2], (self.width * across, self.height * (down or across)), self.dice)

    def line(self, points, wide, colour=INK, much=1., taper=(.25, .25), rough=.003, soft=0., within=None):
        """A stroke of the brush along a few points, thin where it begins and ends."""
        p = masonry.ragged(masonry.curve(points, .03), .04, rough, self.dice, closed=False)
        t = np.linspace(0, 1, len(p))
        w = wide * np.minimum(np.clip(t / max(taper[0], 1e-6), .08, 1), np.clip((1 - t) / max(taper[1], 1e-6), .08, 1)) ** .7
        w = w * (1 + np.interp(t, np.linspace(0, 1, max(3, len(p) // 9)), self.dice.normal(0, .16, max(3, len(p) // 9))))
        self.stroke(p, np.maximum(w, .0025), colour, much, soft, within)

    def paint(self, name):
        return Paint(Own(name, self.picture()))

    def uv(self, x, y):
        return np.stack([(np.asarray(x) - self.x0) / self.width, (np.asarray(y) - self.y0) / self.height], -1)


def cel(value, steps, soft=.12):
    """A tone from 0 to 1 in a few flat steps with a firm edge, as DD2's painters lay it."""
    x = np.clip(value, 0, 1) * (steps - 1)
    low = np.floor(x)
    return (low + np.clip((x - low - .5) / soft + .5, 0, 1)) / (steps - 1)


def mix(a, b, t):
    t = np.asarray(t, np.float32)[..., None]
    return np.asarray(a, np.float32) * (1 - t) + np.asarray(b, np.float32) * t


def grid(points, uv, paint, name='made', flip=False, normals=None):
    """A sheet of rows and columns of points."""
    rows, columns = points.shape[:2]
    k = np.arange(rows * columns).reshape(rows, columns)
    a, b, c, d = k[:-1, :-1].ravel(), k[:-1, 1:].ravel(), k[1:, :-1].ravel(), k[1:, 1:].ravel()
    faces = np.concatenate([np.stack([a, b, c], 1), np.stack([b, d, c], 1)])
    if flip:
        faces = faces[:, ::-1]
    return Thing([Mesh(points.reshape(-1, 3), uv.reshape(-1, 2), normals, faces, paint, name)])


def inked(thing, wide=.016, name='ink'):
    """The ink round a form: the form again in black, a little larger, turned inside out, so that only its rim shows."""
    out = []
    black = Paint(Own('ink', np.full((16, 16, 3), 5, np.uint8)), ink=True)
    for m in thing.meshes:
        n = flat_normals(m.points, m.faces)
        out.append(Mesh(m.points + n * wide, np.full((len(m.points), 2), .5), None, m.faces[:, ::-1], black, name))
    return Thing(out)


# --- the giant oyster ------------------------------------------------------------------------------------------------

LONG, DEEP, HINGE = 1.36, 1.00, .80           # half its width, half its depth, how far behind the middle its hinge lies
FOLDS = 8
LIP = .60                                    # how high its lip is
LID = .74                                    # how deep the upper half is against the lower


def _reach(a):
    """From the hinge to the lip, in the direction a (0: toward the viewer)."""
    sx, sz = np.sin(a) / LONG, -np.cos(a) / DEEP
    uz = HINGE / DEEP
    p, q, r = sx ** 2 + sz ** 2, uz * sz, uz ** 2 - 1
    return (-q + np.sqrt(q * q - p * r)) / p


@functools.lru_cache(None)
def _turns(count=2000):
    """Direction and place along the lip: the folds are as wide at the sides as in front."""
    a = np.linspace(-np.pi, np.pi, count)
    r = _reach(a)
    x, z = r * np.sin(a), HINGE - r * np.cos(a)
    run = np.concatenate([[0], np.cumsum(np.hypot(np.diff(x), np.diff(z)))])
    return a, run / run[-1]


def _fold(a):
    """+1 on a crest, -1 in a furrow; the folds die away toward the hinge."""
    turns, run = _turns()
    phase = np.interp(a, turns, run) * FOLDS * 2 * np.pi
    return np.cos(phase + np.pi) * np.clip((np.cos(a) + .75) / .7, 0, 1) ** .7


def _valve(rows, a, outer, wave, deep=1., thick=.075):
    """Points of one half, hollow side up. rows: how far from the hinge (0 to 1) and how far that growth stands out."""
    s = np.array([r[0] for r in rows])[:, None]
    out = np.array([r[1] for r in rows])[:, None]
    r = _reach(a)[None] * s
    x, z = r * np.sin(a), HINGE - r * np.cos(a)
    rho = np.sqrt((x / LONG) ** 2 + (z / DEEP) ** 2)
    fold = _fold(a)[None]
    y = LIP * deep * rho ** 2.5 + wave * rho ** 3 * fold
    swell = 1 + .055 * rho ** 1.5 * fold
    if outer:
        swell = swell * (1 + (.05 + out) * rho)
        y = y - thick * (1 - .45 * rho ** 4)
    return np.stack([x * swell, y, z * swell], -1), rho


@functools.lru_cache(None)
def shell_outside():
    """The back of a half, seen from outside: folds that fan out from the hinge, crossed by the edges of its growth."""
    leaf = Leaf(-1.62, -1.35, 1.62, 1.35, seed=7, ground=(.33, .30, .26))
    d = leaf.dice
    x, z = leaf.x, -leaf.y                    # up in the picture is away from the viewer
    a = np.arctan2(x, HINGE - z)
    far = np.hypot(x, HINGE - z) / _reach(a)
    turns, run = _turns()
    fold = _fold(a)
    # flat tones: light on the crests, dark in the furrows, warmer and paler toward the lip
    tone = .52 + .34 * fold * np.clip(far * 1.6, 0, 1) + .16 * (far - .5) + .22 * (leaf.noise(3.2, 3.2) - .5) + .12 * (leaf.noise(11) - .5)
    tone = cel(tone, 6, .30)
    colour = mix((.115, .105, .125), (.60, .545, .455), tone)
    colour = mix(colour, (.42, .33, .27), .45 * masonry.washes(np.clip(leaf.noise(2.1) * 1.8 - .7, 0, 1), 3, .25))      # rust
    colour = mix(colour, (.18, .25, .20), .75 * masonry.washes(np.clip(1.25 - 1.7 * far + 1.1 * (leaf.noise(4.5) - .5), 0, 1), 4, .2))   # weed near the hinge
    leaf.dots[:] = colour
    lip = np.linspace(-np.pi, np.pi, 900)
    edges = [.20, .32, .43, .53, .62, .70, .78, .855, .925, .985]
    for j, s in enumerate(edges):             # each year's edge hangs over the one before
        wander = np.interp(lip, np.linspace(-np.pi, np.pi, 60), d.normal(0, .010, 60)) + np.interp(lip, np.linspace(-np.pi, np.pi, 230), d.normal(0, .006, 230))
        r = (_reach(lip) * (s + wander + .030 * _fold(lip) * s))
        line = np.column_stack([r * np.sin(lip), -(HINGE - r * np.cos(lip))])
        deep = np.column_stack([(r + .055) * np.sin(lip), -(HINGE - (r + .055) * np.cos(lip))])
        leaf.shape(np.concatenate([line, deep[::-1]]), (.045, .038, .05), .62, soft=.012)
        inner = np.column_stack([(r - .020) * np.sin(lip), -(HINGE - (r - .020) * np.cos(lip))])
        crest = np.clip(_fold(lip) * .5 + .5, 0, 1)
        leaf.stroke(inner, .004 + .022 * crest * np.interp(lip, np.linspace(-np.pi, np.pi, 80), d.uniform(.2, 1.2, 80)), (.80, .74, .62), .62)
        leaf.stroke(line, .010 + .016 * (1 - crest) + .012 * s * np.interp(lip, np.linspace(-np.pi, np.pi, 90), d.uniform(0, 1, 90)), INK)
        for _ in range(int(60 * s)):          # hatching that runs from each edge down the folds
            t = d.uniform(-2.7, 2.7)
            q = _reach(t) * s
            way = np.array([np.sin(t), np.cos(t) * 1.0])
            way = np.array([np.sin(t), np.cos(t)]) * [1, 1]
            start = np.array([q * np.sin(t), -(HINGE - q * np.cos(t))])
            out = np.array([np.sin(t), np.cos(t)])
            leaf.wedge(start + out * .01, out + d.normal(0, .12, 2), d.uniform(.04, .13) * (.6 + .6 * s), d.uniform(.007, .017), much=.9)
    for k in range(FOLDS + 1):                # the furrows themselves
        t = np.interp(k / FOLDS, run, turns)
        if abs(t) > 2.75:
            continue
        s = np.linspace(1.0, d.uniform(.22, .36), 14)
        q = _reach(t) * s
        bend = t + d.normal(0, .012, 14).cumsum() * .5
        leaf.stroke(np.column_stack([q * np.sin(bend), -(HINGE - q * np.cos(bend))]), .05 * np.linspace(1, .05, 14) + .004, INK, .92)
    for _ in range(26):                       # small barnacles
        t, s = d.uniform(-2.2, 2.2), d.uniform(.35, .95)
        q = _reach(t) * s
        _barnacle(leaf, q * np.sin(t), -(HINGE - q * np.cos(t)), d.uniform(.022, .05))
    return leaf


def _barnacle(leaf, x, y, r):
    d = leaf.dice
    a = np.linspace(0, 2 * np.pi, 9, endpoint=False)
    rim = np.column_stack([x + r * np.cos(a) * d.uniform(.85, 1.15, 9), y + r * np.sin(a) * d.uniform(.85, 1.15, 9)])
    rim = masonry.ragged(rim, .012, .002, d)
    leaf.shape(rim + [r * .25, -r * .3], (.03, .026, .034), .8, soft=.004)
    leaf.shape(rim, (.60, .57, .50))
    leaf.shape((rim - [x, y]) * .62 + [x - r * .08, y + r * .10], (.78, .75, .66))
    leaf.shape((rim - [x, y]) * .30 + [x - r * .04, y + r * .06], INK)
    leaf.stroke(np.r_[rim, rim[:2]], .009, INK)


@functools.lru_cache(None)
def shell_inside():
    """The hollow of a half: mother of pearl in bands, dark toward the hinge, a brown margin at the lip."""
    leaf = Leaf(-1.62, -1.35, 1.62, 1.35, seed=11, ground=(.6, .6, .62))
    d = leaf.dice
    x, z = leaf.x, -leaf.y
    a = np.arctan2(x, HINGE - z)
    far = np.hypot(x, HINGE - z) / _reach(a)
    fold = _fold(a)
    band = far * 5.2 + .55 * (leaf.noise(2.2) - .5) + .10 * fold * far
    wave = .5 + .5 * np.sin(band * 2 * np.pi * .5)
    rose, sea, milk = np.array((.74, .60, .64)), np.array((.52, .62, .68)), np.array((.80, .80, .76))
    colour = mix(mix(sea, rose, masonry.washes(wave, 4, .35)), milk, .55 * masonry.washes(np.clip(leaf.noise(3.1, 5) * 1.7 - .5, 0, 1), 4, .3))
    light = .34 + .72 * cel(np.clip(far * 1.22 - .12 + .10 * fold + .14 * (leaf.noise(5) - .5), 0, 1), 6, .4)
    colour = colour * light[..., None]
    margin = np.clip((far - .865 - .012 * fold - .03 * (leaf.noise(9) - .5)) / .02, 0, 1)
    colour = mix(colour, mix((.20, .13, .17), (.36, .25, .27), masonry.washes(leaf.noise(14, 6), 4, .3)), margin)
    leaf.dots[:] = colour
    lip = np.linspace(-np.pi, np.pi, 900)

    def ring(s, wide, colour=INK, much=1., wander=.006):
        r = _reach(lip) * (s + np.interp(lip, np.linspace(-np.pi, np.pi, 70), d.normal(0, wander, 70)) + .012 * _fold(lip) * s)
        leaf.stroke(np.column_stack([r * np.sin(lip), -(HINGE - r * np.cos(lip))]),
                    wide * np.interp(lip, np.linspace(-np.pi, np.pi, 50), d.uniform(.25, 1.25, 50)), colour, much)
    for s in (.30, .44, .57, .69):
        ring(s, .011, INK, .55)
        ring(s - .018, .012, (.92, .92, .88), .45)
    ring(.862, .024)
    ring(.975, .028)
    for _ in range(520):                      # the pen follows the folds
        t = d.uniform(-2.8, 2.8)
        s = d.choice([d.uniform(.25, .82), d.uniform(.87, .97)], p=[.45, .55])
        q = _reach(t) * s
        out = np.array([np.sin(t), np.cos(t)])
        start = np.array([q * np.sin(t), -(HINGE - q * np.cos(t))])
        long = d.uniform(.05, .20) if s < .85 else d.uniform(.03, .09)
        if s < .85 and _fold(np.array([t]))[0] > .2 and d.random() < .55:
            leaf.wedge(start, out, long * 1.2, d.uniform(.010, .022), colour=(.95, .95, .92), much=.5)
        else:
            leaf.wedge(start, out, long, d.uniform(.006, .014), much=.85)
    return leaf


@functools.lru_cache(None)
def flesh():
    """What lives in it, from above: wet folds that run to where the pearl lies."""
    leaf = Leaf(-1.5, -1.2, 1.5, 1.2, seed=5, ground=(.55, .28, .30))
    d = leaf.dice
    x, y = leaf.x, leaf.y
    cx, cy = 0., .16                           # the pearl's bed
    a, r = np.arctan2(y - cy, x - cx), np.hypot((x - cx) / 1.25, y - cy)
    waves = .5 + .5 * np.sin(a * 13 + 2.2 * np.sin(r * 5) + 2.6 * (leaf.noise(2.4) - .5))
    tone = cel(.18 + .50 * waves + .30 * np.clip(r - .2, 0, 1) + .28 * (leaf.noise(6) - .5), 6, .28)
    leaf.dots[:] = mix((.115, .040, .070), (.56, .285, .27), tone)
    leaf.wash(.75 * masonry.washes(np.clip(1.15 - 3.4 * r, 0, 1), 4, .3), (.10, .035, .07))
    for k in range(64):
        t = k / 64 * 2 * np.pi + d.normal(0, .05)
        q = np.linspace(d.uniform(.18, .5), d.uniform(.75, 1.25), 6)
        bend = t + d.normal(0, .035, 6).cumsum()
        leaf.line(np.column_stack([cx + 1.25 * q * np.cos(bend), cy + q * np.sin(bend)]), d.uniform(.012, .030), INK, .95, taper=(.5, .35))
        if d.random() < .75:
            leaf.line(np.column_stack([cx + 1.25 * (q + .02) * np.cos(bend + .055), cy + (q + .02) * np.sin(bend + .055)]), d.uniform(.008, .018), (.80, .54, .48), .8, taper=(.5, .5))
    for _ in range(120):
        px, py = d.uniform(-1.3, 1.3), d.uniform(-1.0, 1.0)
        leaf.wedge((px, py), d.normal(0, 1, 2) * .7, d.uniform(.015, .04), d.uniform(.006, .014), colour=(1., .92, .88), much=.8)
    return leaf


@functools.lru_cache(None)
def frill():
    """The edge of that flesh along the lip: x along it, y from the inside to the outside."""
    leaf = Leaf(0, 0, 3.2, .5, seed=9, ground=(.4, .2, .3))
    d = leaf.dice
    up = leaf.y / .5
    tone = cel(.25 + .75 * up + .35 * (leaf.noise(9, 4) - .5), 5, .3)
    leaf.dots[:] = mix((.135, .050, .105), (.42, .215, .30), tone)
    leaf.wash(np.clip((up - .72 - .10 * (leaf.noise(8, 1) - .5)) / .03, 0, 1), mix((.40, .27, .31), (.60, .46, .45), masonry.washes(leaf.noise(11, 3), 3, .3)))
    for x in np.arange(0, 3.2, .055):
        leaf.line([(x + d.normal(0, .01), d.uniform(-.02, .12)), (x + d.normal(0, .02), .26), (x + d.normal(0, .02), d.uniform(.34, .47))], d.uniform(.008, .020), INK, .95, taper=(.1, .6))
    for _ in range(130):
        x, y, r = d.uniform(0, 3.2), d.uniform(.10, .33), d.uniform(.008, .02)
        t = np.linspace(0, 2 * np.pi, 10)
        leaf.shape(np.column_stack([x + r * np.cos(t), y + r * np.sin(t)]), (.70, .56, .48), .85)
    leaf.stroke(np.column_stack([np.linspace(0, 3.2, 200), .355 + d.normal(0, .006, 200)]), .012, INK, .8)
    leaf.stroke(np.column_stack([np.linspace(0, 3.2, 200), np.full(200, .485)]), .03, INK)
    return leaf


@functools.lru_cache(None)
def pearl_paint():
    """A ball as a painter sees it: light from the upper left, a cool shadow with a warm edge, one hard glint."""
    leaf = Leaf(-1.05, -1.05, 1.05, 1.05, per=230, seed=3, ground=(.7, .68, .70))
    d = leaf.dice
    x, y = leaf.x, leaf.y
    z = np.sqrt(np.clip(1 - x * x - y * y, 0, 1))
    light = np.clip(x * -.50 + y * .58 + z * .64, 0, 1)
    swirl = .10 * np.sin(5 * y + 3 * x + 3.5 * (leaf.noise(1.6) - .5)) + .10 * (leaf.noise(3) - .5)
    tone = cel(light * .95 + swirl, 6, .35)
    colour = mix((.17, .145, .24), (.74, .71, .66), tone)
    colour = mix(colour, (.80, .60, .66), .42 * masonry.washes(np.clip(np.sin(3.4 * y - 2 * x + 2.5 * leaf.noise(1.4)) * .7, 0, 1), 3, .4))
    colour = mix(colour, (.56, .72, .74), .34 * masonry.washes(np.clip(np.sin(3.1 * x + 2.4 * y + 3 * leaf.noise(1.2)) * .7, 0, 1), 3, .4))
    low = np.clip(1 - np.abs(np.hypot(x - .06, y + .05) - .86) / .07, 0, 1) * np.clip(-(y * .8 - x * .5) * 1.6 - .35, 0, 1)
    colour = mix(colour, (.78, .52, .46), .85 * low)                        # what the flesh throws back
    leaf.dots[:] = colour
    for k in range(13):                                                     # hatching in the shadow
        t = -1.15 + k * .10
        c, s = np.cos(t), np.sin(t)
        leaf.line([(.95 * c, .95 * s), (.80 * c + .02, .80 * s - .02), (.60 * c + .05, .60 * s - .03)], .024, INK, .8, taper=(.05, .8))
    t = np.linspace(2.0, 3.0, 12)
    leaf.line(np.column_stack([.74 * np.cos(t), .74 * np.sin(t)]), .055, (1, 1, .98), .95, taper=(.4, .5))
    t = np.linspace(0, 2 * np.pi, 24)
    leaf.shape(np.column_stack([-.36 + .13 * np.cos(t), .42 + .10 * np.sin(t)]), (1, 1, 1), 1., soft=.006)
    ring = np.linspace(0, 2 * np.pi, 200)
    heavy = np.clip(.5 + .5 * np.cos(ring + .9), 0, 1)
    leaf.stroke(np.column_stack([.985 * np.cos(ring), .985 * np.sin(ring)]), .045 + .075 * heavy, INK)
    return leaf


def pearl(radius=.25):
    a, b = np.linspace(0, np.pi, 13), np.linspace(0, 2 * np.pi, 25)
    A, B = np.meshgrid(a, b, indexing='ij')
    n = np.stack([np.sin(A) * np.cos(B), np.cos(A), np.sin(A) * np.sin(B)], -1)
    leaf = pearl_paint()
    uv = leaf.uv(np.clip(n[..., 0], -1, 1), np.clip(n[..., 1] * .98 - n[..., 2] * .19, -1, 1))     # as the viewer, a little above it, sees it
    return grid(n * radius, uv, leaf.paint('pearl'), 'pearl', flip=False, normals=n.reshape(-1, 3))


def _outer_rows():
    """Two rows for each year's growth: it swells to its edge and falls back under it."""
    rows = [(.03, 0.)]
    edges = [.20, .43, .62, .78, .925]
    for j, s in enumerate(edges):
        rows += [(s, .030), (min(.99, s + .012), -.012)]
    return rows + [(1.0, .012)]


def half(upper=False, columns=112):
    """One half of the shell with its thickness, hollow side up."""
    a = np.linspace(-np.pi, np.pi, columns + 1)
    wave = -.055 if upper else .055
    deep = LID if upper else 1.
    outside, inside = shell_outside(), shell_inside()
    back, _ = _valve(_outer_rows(), a, True, wave, deep)
    front, _ = _valve([(s, 0) for s in (.03, .2, .38, .54, .68, .79, .88, .95, .985)], a, False, wave, deep)
    s_back = np.array([r[0] for r in _outer_rows()])[:, None]
    s_front = np.array([.03, .2, .38, .54, .68, .79, .88, .95, .985])[:, None]
    flat = lambda leaf, s: leaf.uv(_reach(a) * s * np.sin(a), -(HINGE - _reach(a) * s * np.cos(a)))  # noqa: E731
    middle = np.array([0, LIP + .5, 0])
    shell = _side(grid(back, flat(outside, s_back), outside.paint('oyster outside'), 'outside'), away=middle)
    hollow = _side(grid(front, flat(inside, s_front), inside.paint('oyster inside'), 'inside'), toward=middle)
    lip = np.stack([front[-1], back[-1]])
    edge = _side(grid(lip, np.stack([flat(inside, np.array([[.93]]))[0], flat(inside, np.array([[.985]]))[0]]), inside.paint('oyster inside'), 'edge'), (0, 1, 0))
    return shell + hollow + edge


def _side(thing, want=None, away=None, toward=None):
    """Turns a sheet's triangles so that they look the way of `want`, away from a point or toward it."""
    for m in thing.meshes:
        c = m.points[m.faces]
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        way = np.asarray(want, float) if want is not None else c.mean(1) - away if away is not None else np.asarray(toward) - c.mean(1)
        if (n * way).sum() < 0:
            m.faces = m.faces[:, ::-1]
        m.normals = flat_normals(m.points, m.faces)
    return thing


def body(columns=112):
    """The flesh in the lower half and its frilled edge over the lip."""
    a = np.linspace(-np.pi, np.pi, columns + 1)
    s = np.array([.02, .22, .42, .6, .76, .88, .95])[:, None]
    r = _reach(a) * s
    x, z = r * np.sin(a), HINGE - r * np.cos(a)
    rho = np.sqrt((x / LONG) ** 2 + (z / DEEP) ** 2)
    bed = np.exp(-(((x) / .34) ** 2 + ((z + .28) / .26) ** 2))
    y = LIP - .11 + .13 * np.sin(np.clip(rho, 0, 1) * np.pi) ** .8 - .10 * bed + .05 * rho ** 3 * _fold(a) + .02 * np.sin(9 * x) * np.cos(7 * z)
    leaf = flesh()
    meat = _side(grid(np.stack([x, y, z], -1), leaf.uv(x, -z), leaf.paint('oyster flesh'), 'flesh'), (0, 1, 0))
    return meat + frills(columns * 2)


def frills(columns=224, high=0., wave=.055, out=1.):
    """The ruffled edge along a lip."""
    a = np.linspace(-2.55, 2.55, columns + 1)
    turns, run = _turns()
    t = np.interp(a, turns, run)
    ripple = np.sin(t * FOLDS * 2 * np.pi * 3.0)
    second = np.cos(t * FOLDS * 2 * np.pi * 5.0 + 1)
    fold = _fold(a)
    ends = np.clip((2.55 - np.abs(a)) / .5, 0, 1) ** .5
    lines = []
    for v, rho, up in ((0., .80, -.02), (.35, .885, .075), (.62, .955, .115), (.82, 1.03, .075), (1., 1.085, .000)):
        r = _reach(a) * (1 - (1 - rho * (1 + .055 * fold + .022 * ripple * v)))
        lift = (up + .036 * ripple * v + .012 * second * v) * ends + high
        lines.append(np.stack([r * np.sin(a), LIP + wave * fold + lift, HINGE - r * np.cos(a)], -1))
    leaf = frill()
    p = np.stack(lines)
    along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p[2], axis=0), axis=1))])
    uv = np.stack([leaf.uv((along * .78) % 1e9, np.full(len(a), v * .5)) for v in (0.01, .35, .62, .82, .99)])
    return _side(grid(p, uv, leaf.paint('oyster frill'), 'frill'), (0, 1, 0))


def raised(thing, opened):
    """What belongs to the upper half, turned with it about the hinge by so many degrees."""
    return thing.at(0, -LIP, -HINGE).lean(front=-opened).at(0, LIP, HINGE)


def upper(opened):
    return raised(half(upper=True).size(1, -1, 1).at(0, LIP * (1 + LID), 0), opened)


@functools.lru_cache(None)
def kelp_paint():
    """Three blades side by side, foot at the bottom."""
    leaf = Leaf(0, 0, .9, 2.0, seed=21, ground=(.10, .12, .07))
    d = leaf.dice
    for k in range(3):
        x0 = .15 + .30 * k
        u = (leaf.x - x0) / .15
        here = np.abs(u) <= 1.02
        tone = cel(.55 - .35 * np.abs(u) + .30 * (leaf.y / 2 - .4) + .45 * (leaf.noise(14, 7) - .5), 5, .3)
        leaf.wash(here, mix((.060, .072, .045), [(.30, .31, .14), (.24, .30, .19), (.34, .27, .13)][k], tone))
        y = np.linspace(0, 2, 60)
        leaf.stroke(np.column_stack([x0 + d.normal(0, .003, 60), y]), .020 + .012 * np.sin(y * 9) ** 2, INK)
        leaf.stroke(np.column_stack([x0 - .016 + d.normal(0, .002, 60), y]), .007, (.55, .54, .30), .8)
        for side in (-1, 1):
            leaf.stroke(np.column_stack([x0 + side * .146 + d.normal(0, .003, 60), y]), .020, INK)
            for _ in range(9):                # long folds that run with the blade
                h, off, long = d.uniform(-.1, 1.7), d.uniform(.035, .115), d.uniform(.18, .50)
                t = np.linspace(0, 1, 6)
                leaf.line(np.column_stack([x0 + side * (off + .016 * np.sin(t * 5 + h * 7)), h + long * t]), d.uniform(.008, .020), INK, .9, taper=(.4, .5))
                leaf.line(np.column_stack([x0 + side * (off + .014 + .016 * np.sin(t * 5 + h * 7)), h + long * t]), d.uniform(.005, .012), (.50, .50, .27), .7, taper=(.4, .5))
    return leaf


def blade(path, wide=.12, kind=0, curl=.5, seed=0):
    """A blade of kelp along a line of points, waved at its edges."""
    p = masonry.curve(np.asarray(path, float)[:, :2], .05)
    z = np.interp(np.linspace(0, 1, len(p)), np.linspace(0, 1, len(path)), np.asarray(path, float)[:, 2])
    p = np.column_stack([p, z])[::max(1, len(p) // 16)]
    n = len(p)
    d = np.random.default_rng(seed)
    way = np.gradient(p, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    side = np.cross(way, [0, .25, -1.])
    side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
    t = np.linspace(0, 1, n)
    half_ = wide * np.minimum(1, 3.2 * t + .35) * np.minimum(1, 3.0 * (1 - t) + .02)
    phase = d.uniform(0, 6)
    lines = []
    for v in (-1, 0, 1):
        wave = curl * wide * .5 * np.sin(t * n * .75 + phase + 1.4 * v) * abs(v)
        lines.append(p + side * (half_ * v)[:, None] + np.array([0, .35, -1.]) * wave[:, None])
    leaf = kelp_paint()
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    uv = np.stack([leaf.uv(np.full(n, .15 + .30 * kind + .135 * v), np.clip(run * 1.05, 0, 1.98)) for v in (-1, 0, 1)])
    sheet = _side(grid(np.stack(lines), uv, leaf.paint('kelp'), 'kelp'), (0, .2, -1))
    back = Thing([Mesh(m.points + [0, 0, .004], m.uv, None, m.faces[:, ::-1], m.paint, m.name) for m in sheet.meshes])
    return sheet + back


def oyster(opened, pearl_in_it=True):
    """The whole animal, its foot a little in the sand."""
    below, above = half(), upper(opened)
    out = below + above + inked(below.named('outside'), .020) + inked(above.named('outside'), .020)
    if opened > 20:
        out = out + body()
        if pearl_in_it:
            ball = pearl().at(0, LIP + .12, -.32)
            out = out + ball + inked(ball, .018)
    else:                                      # hardly any light finds its way in
        for m in out.meshes:
            if m.name in ('inside', 'edge'):
                m.paint = m.paint.tinted(.30, .28, .34)
    return out.turn(-7).at(0, -.10, 0)


# --- carved things: drawn from the front and given a body --------------------------------------------------------------

def relief(leaf, name, outline, thick, round_=.18, lift=None, step=.045, back=.5, holes=()):
    """A body for a drawing: its outline swells to `thick` within `round_` of the edge. lift(x, y) raises parts of the front
    (a nose, a fold). Drawn as the viewer sees it, so the paint lies on it from the front."""
    edge = masonry.ragged(np.asarray(outline, float), step, .0, np.random.default_rng(1))
    path = [edge] + [masonry.ragged(np.asarray(h, float), step, .0, np.random.default_rng(1)) for h in holes]
    low, high = edge.min(0), edge.max(0)
    per = 120
    size = np.ceil((high - low) * per).astype(int) + 8
    flat = np.zeros((size[1], size[0]), np.uint8)
    for k, p in enumerate(path):
        cv2.fillPoly(flat, [np.round((p - low) * per + 4).astype(np.int32)], 0 if k else 255)
    far = cv2.distanceTransform(flat, cv2.DIST_L2, 5) / per

    def swell(p):
        at = np.round((p - low) * per + 4).astype(int)
        d = far[np.clip(at[:, 1], 0, size[1] - 1), np.clip(at[:, 0], 0, size[0] - 1)]
        t = np.clip(1 - d / round_, 0, 1)
        return np.sqrt(1 - t * t)
    # points inside, in a slightly staggered raster, and those of the edge
    gx, gy = np.meshgrid(np.arange(low[0], high[0], step), np.arange(low[1], high[1], step * .87))
    gx = gx + (np.arange(gx.shape[0]) % 2)[:, None] * step / 2
    inner = np.column_stack([gx.ravel(), gy.ravel()])
    at = np.round((inner - low) * per + 4).astype(int)
    ok = far[np.clip(at[:, 1], 0, size[1] - 1), np.clip(at[:, 0], 0, size[0] - 1)] > step * .45
    p = np.concatenate([*path, inner[ok]])
    from scipy.spatial import Delaunay
    faces = Delaunay(p).simplices
    middle = p[faces].mean(1)
    at = np.round((middle - low) * per + 4).astype(int)
    faces = faces[flat[at[:, 1], at[:, 0]] > 0]
    n = sum(len(q) for q in path)
    h = swell(p)
    h[:n] = 0
    z = -thick * h
    if lift is not None:
        z = z - lift(p[:, 0], p[:, 1]) * h
    front = np.column_stack([p, z])
    behind = np.column_stack([p, thick * back * h])
    uv, paint = leaf.uv(p[:, 0], p[:, 1]), leaf.paint(name)
    return (_side(Thing([Mesh(front, uv, None, faces, paint, name)]), (0, 0, -1))
            + _side(Thing([Mesh(behind, uv, None, faces, paint.tinted(.5, .5, .5), name + ' back')]), (0, 0, 1)))


def ball(x, y, rx, ry, high):
    """A swelling for `lift`."""
    return lambda X, Y: high * np.sqrt(np.clip(1 - ((X - x) / rx) ** 2 - ((Y - y) / ry) ** 2, 0, 1))


def mirrored(points):
    p = np.asarray(points, float)
    return np.concatenate([p, (p * [-1, 1])[::-1]])


@functools.lru_cache(None)
def bone_paint():
    leaf = Leaf(0, 0, .6, .6, per=360, seed=31, ground=(.5, .47, .38))
    d = leaf.dice
    up = leaf.y / .6
    tone = cel(.15 + .9 * up + .25 * (leaf.noise(8, 3) - .5), 5, .3)
    leaf.dots[:] = mix((.16, .10, .09), (.80, .76, .62), tone)
    for _ in range(9):
        x = d.uniform(0, .6)
        leaf.line([(x, -.02), (x + d.normal(0, .02), d.uniform(.14, .40))], d.uniform(.016, .034), INK, .9, taper=(.02, .9))
    return leaf


def _along(thing):
    """Lays the paint of a tube with its length upward: drawings grow from their foot."""
    for m in thing.meshes:
        m.uv = m.uv[:, ::-1].copy()
    return thing


def fang(at, way, long, thick=.05, bend=0.):
    """A tooth, its foot at `at`."""
    way = np.asarray(way, float) / np.linalg.norm(way)
    t = np.linspace(0, 1, 6)[:, None]
    inward = np.array([-way[0], 0, -way[2]]) if abs(way[0]) + abs(way[2]) > 1e-6 else np.array([0, 0, 0.])
    path = np.asarray(at) + way * long * t + inward * bend * long * t ** 2
    leaf = bone_paint()
    return _along(tube(path, thick * (1 - t[:, 0] ** 1.3) + .004, leaf.paint('fang'), 7))


def snapper(opened, seed=6):
    """The oyster's hungry cousin: it lies open in the way like a trap for bears."""
    d = np.random.default_rng(seed)

    def jaw(upper_):
        a = np.linspace(-2.05, 2.05, 17)
        rows = Thing([])
        for k, t in enumerate(a):
            fold = _fold(np.array([t]))[0]
            r = _reach(np.array([t]))[0] * .97
            foot = [r * np.sin(t), LIP * (LID if upper_ else 1) + (-.055 if upper_ else .055) * fold - .02, HINGE - r * np.cos(t)]
            rows += fang(foot, (np.sin(t) * .22 + d.normal(0, .16), 1, -np.cos(t) * .22 + d.normal(0, .1)), d.uniform(.40, .60) * (1 if k % 2 else .62), .075, bend=.5)
        return rows
    low = half() + jaw(False)
    top = half(upper=True) + jaw(True)
    top = raised(top.size(1, -1, 1).at(0, LIP * (1 + LID), 0), opened)
    out = low + top + inked(low.named('outside'), .024) + inked(top.named('outside'), .024)
    for m in out.meshes:                       # no mother of pearl in this one
        if m.name in ('inside', 'edge'):
            m.paint = m.paint.tinted(*((.46, .20, .25) if opened > 20 else (.16, .08, .10)))
        elif m.name == 'outside':
            m.paint = m.paint.tinted(.72, .74, .80)
    if opened > 20:
        out = out + body().tint(.80, .55, .60)
    return out.turn(-6).at(0, -.22, 0)


# --- the figurehead ---------------------------------------------------------------------------------------------------

def _tube(a, b, wide, high):
    """A long swelling for `lift`, from a to b."""
    a, b = np.asarray(a, float), np.asarray(b, float)

    def up(X, Y):
        t = np.clip(((X - a[0]) * (b - a)[0] + (Y - a[1]) * (b - a)[1]) / ((b - a) ** 2).sum(), 0, 1)
        d = np.hypot(X - a[0] - t * (b - a)[0], Y - a[1] - t * (b - a)[1])
        return high * np.sqrt(np.clip(1 - (d / wide) ** 2, 0, 1))
    return up


MAIDEN = [(.02, 2.70), (.14, 2.67), (.25, 2.57), (.30, 2.41), (.29, 2.22), (.335, 2.06), (.42, 1.95), (.49, 1.81), (.525, 1.62), (.50, 1.44), (.42, 1.33),
          (.335, 1.24), (.30, 1.13), (.34, .98), (.41, .80), (.465, .62), (.50, .44), (.485, .26), (.40, .10), (.26, .015), (.10, .05), (0, .16)]


def _body_line():
    right = np.asarray(MAIDEN, float)
    left = right[::-1] * [-1, 1]
    return masonry.curve(np.concatenate([right, left[1:-1] + [.0, .01], right[:1]]), .02)


@functools.lru_cache(None)
def maiden_paint():
    """A carved maid, her arms crossed, her eyes shut; what the sea has left of her paint."""
    leaf = Leaf(-.75, -.08, .75, 2.80, per=360, seed=41, ground=(.30, .22, .16))
    d = leaf.dice
    x, y = leaf.x, leaf.y
    side = np.clip(.62 - .85 * x, 0, 1)                                   # light from the left
    grain = leaf.noise(26, 1.6)
    wood = cel(.18 + .46 * side + .40 * (grain - .5) + .20 * (leaf.noise(3) - .5), 6, .3)
    leaf.dots[:] = mix((.085, .058, .050), (.56, .43, .31), wood)

    def cloth(points, dark, light, worn=.5):
        """A piece of painted wood: colour where it has held, the bare grain where not."""
        box, cover = leaf.mask([masonry.ragged(points, .05, .006, d)])
        x0, y0, x1, y1 = box
        part = slice(y0, y1), slice(x0, x1)
        tone = cel(.16 + .55 * side[part] + .34 * (grain[part] - .5) + .15 * (y[part] % .5), 5, .3)
        held = np.clip((masonry.smooth(cover.shape, (cover.shape[1] / leaf.per * 5, cover.shape[0] / leaf.per * 3.4), d) - worn + .22) / .05, 0, 1)
        leaf.lay(box, cover * held, mix(dark, light, tone))
        return box, cover
    teal, gold, pale = ((.040, .072, .083), (.27, .39, .385)), ((.19, .12, .055), (.72, .56, .29)), ((.25, .16, .14), (.84, .75, .62))
    # her hair behind everything, parted in the middle
    cloth([(0, 2.72), (.20, 2.68), (.32, 2.52), (.32, 2.20), (.40, 1.98), (.52, 1.82), (.30, 1.80), (-.30, 1.80), (-.52, 1.82), (-.40, 1.98), (-.32, 2.20), (-.32, 2.52), (-.20, 2.68)],
          (.095, .050, .030), (.47, .31, .16), worn=.12)
    for s in (-1, 1):
        for u in np.linspace(.12, 1, 7):
            leaf.line([(s * .012, 2.705 - .05 * u), (s * (.10 + .12 * u), 2.66 - .10 * u), (s * (.18 + .13 * u), 2.50 - .10 * u), (s * (.20 + .11 * u), 2.24)], d.uniform(.014, .024), taper=(.15, .6))
    leaf.shape([(-.115, 2.14), (.115, 2.14), (.13, 1.98), (.20, 1.86), (-.20, 1.86), (-.13, 1.98)], (.33, .22, .19))
    leaf.shape([(-.10, 2.12), (.115, 2.14), (.10, 2.02), (0, 1.985), (-.07, 2.04)], (.12, .075, .085), .8, soft=.012)     # under her chin
    for s in (-1, 1):
        leaf.line([(s * .105, 2.13), (s * .108, 2.02), (s * .17, 1.92)], .018, taper=(.1, .5))
    # the skirt, its folds running down to the scrolls
    cloth([(-.32, 1.14), (.32, 1.14), (.40, .82), (.50, .45), (.45, .10), (-.45, .10), (-.50, .45), (-.40, .82)], *teal, worn=.38)
    for k, u in enumerate(np.linspace(-.92, .92, 11)):
        p = [(u * .27, 1.10), (u * .33, .88), (u * .43 + d.normal(0, .008), .62), (u * .47 + .02 * np.sin(k), .34)]
        leaf.line(p, .036 if k % 2 else .024, INK, .95, taper=(.45, .5), rough=.004)
        leaf.line(np.asarray(p) + [-.022, 0], .016, (.50, .66, .62), .75, taper=(.5, .5))
        leaf.line(np.asarray(p) + [.024, 0], .034, (.03, .05, .06), .45, taper=(.4, .5), soft=.006)
    # the bodice
    cloth([(-.40, 1.86), (.40, 1.86), (.42, 1.46), (.31, 1.18), (-.31, 1.18), (-.42, 1.46)], *teal, worn=.42)
    cloth([(-.17, 1.90), (0, 1.60), (.17, 1.90), (.08, 1.97), (-.08, 1.97)], *pale, worn=.20)
    leaf.line([(-.125, 1.925), (-.05, 1.90), (-.012, 1.875)], .013, taper=(.2, .6))                             # her collarbones
    leaf.line([(.125, 1.925), (.05, 1.90), (.012, 1.875)], .013, taper=(.2, .6))
    leaf.line([(-.19, 1.90), (-.09, 1.72), (0, 1.59), (.09, 1.72), (.19, 1.90)], .045, gold[1], 1., taper=(.05, .05))
    leaf.line([(-.21, 1.90), (-.10, 1.70), (0, 1.565), (.10, 1.70), (.21, 1.90)], .018)
    leaf.line([(-.165, 1.91), (-.07, 1.74), (0, 1.625), (.07, 1.74), (.165, 1.91)], .014)
    # the belt
    cloth([(-.33, 1.225), (.33, 1.225), (.32, 1.115), (-.32, 1.115)], *gold, worn=.2)
    for e in (1.232, 1.108):
        leaf.line([(-.34, e), (0, e - .02), (.34, e)], .022, taper=(.02, .02))
    for k in range(7):
        a = np.linspace(0, 2 * np.pi, 9)
        leaf.shape(np.column_stack([-.26 + k * .087 + .020 * np.cos(a), 1.158 + .024 * np.sin(a)]), INK)
    # hair: long locks over the shoulders
    for s in (-1, 1):
        lock = [(0, 2.62), (s * .14, 2.60), (s * .245, 2.50), (s * .285, 2.32), (s * .275, 2.14), (s * .34, 1.98), (s * .40, 1.84), (s * .36, 1.66), (s * .41, 1.52),
                (s * .33, 1.42), (s * .27, 1.55), (s * .28, 1.70), (s * .22, 1.86), (s * .165, 2.02), (s * .17, 2.22), (s * .15, 2.38), (s * .06, 2.50)]
        box, cover = cloth(masonry.curve(lock + lock[:1], .04), (.115, .060, .035), (.60, .40, .20), worn=.25)
        for k in range(7):
            u = k / 6
            p = [(s * (.02 + .05 * u), 2.60 - .03 * u), (s * (.15 + .10 * u), 2.46), (s * (.18 + .095 * u), 2.24), (s * (.18 + .11 * u), 2.06), (s * (.24 + .12 * u), 1.86),
                 (s * (.29 + .06 * u), 1.68), (s * (.30 + .08 * u), 1.50)]
            leaf.line(p, d.uniform(.014, .028), INK, .95, taper=(.3, .5), within=(box, cover))
            leaf.line(np.asarray(p) + [-.012, 0], .011, (.78, .56, .30), .7, taper=(.4, .5), within=(box, cover))
        leaf.stroke(np.r_[(q := masonry.curve(lock + lock[:1], .03)), q[:2]], .020)
    # her face
    a = np.linspace(0, 2 * np.pi, 40)
    face = np.column_stack([.150 * np.sin(a) * (1 - .10 * np.cos(a + np.pi) ** 2), 2.275 + .205 * np.cos(a)])
    face[:, 0] *= 1 - .28 * np.clip((2.22 - face[:, 1]) / .16, 0, 1)
    box, cover = cloth(face, (.36, .24, .20), (.90, .80, .66), worn=.12)
    leaf.shape([(.045, 2.46), (.16, 2.40), (.16, 2.16), (.06, 2.07), (.035, 2.18), (.075, 2.30)], (.30, .18, .16), .55, soft=.010, within=(box, cover))
    leaf.stroke(np.r_[face, face[:2]], .018)
    for s in (-1, 1):
        leaf.line([(s * .110, 2.300), (s * .066, 2.276), (s * .026, 2.298)], .020, taper=(.15, .3))                # shut eyes
        leaf.line([(s * .115, 2.362), (s * .066, 2.382), (s * .022, 2.352)], .017, taper=(.4, .2))
        leaf.wedge((s * .100, 2.286), (s * .5, -.6), .028, .010)
        leaf.wedge((s * .070, 2.274), (0, -1), .024, .009)
    leaf.line([(.018, 2.345), (.012, 2.262), (.034, 2.216), (.004, 2.206)], .015, taper=(.5, .2))
    leaf.line([(-.042, 2.156), (0, 2.148), (.044, 2.158)], .020, taper=(.3, .3))
    leaf.line([(-.024, 2.120), (.002, 2.114), (.026, 2.121)], .011, taper=(.4, .4))
    leaf.line([(-.06, 2.42), (-.035, 2.36), (-.055, 2.30), (-.075, 2.20), (-.055, 2.13)], .013, rough=.006)     # split by the weather
    # a shell on her brow
    for k in range(7):
        t = -1.15 + k * 2.3 / 6
        leaf.shape([(0, 2.455), (.105 * np.sin(t - .2), 2.455 + .125 * np.cos(t - .2)), (.112 * np.sin(t), 2.455 + .135 * np.cos(t)), (.105 * np.sin(t + .2), 2.455 + .125 * np.cos(t + .2))],
                   mix(gold[0], gold[1], .45 + .55 * (k % 2)))
        leaf.line([(0, 2.455), (.108 * np.sin(t + .19), 2.455 + .13 * np.cos(t + .19))], .010, taper=(.05, .1))
    leaf.line([(.13 * np.sin(t), 2.45 + .145 * np.cos(t)) for t in np.linspace(-1.35, 1.35, 9)], .016, taper=(.05, .05))
    # her arms, the right one over the left
    for s in (-1, 1):
        arm = [(s * .505, 1.62), (s * .47, 1.45), (s * .37, 1.355), (s * .20, 1.40), (s * -.04, 1.52), (s * -.15, 1.60), (s * -.13, 1.70), (s * -.03, 1.69), (s * .16, 1.60),
               (s * .33, 1.60), (s * .42, 1.72), (s * .50, 1.74)]
        q = masonry.curve(arm + arm[:1], .03)
        leaf.shape(q + [.02, -.035], (.02, .02, .03), .6, soft=.012)
        box, cover = cloth(q, (.055, .105, .120), (.36, .53, .50), worn=.30)
        hand = [(s * -.02, 1.535), (s * -.12, 1.585), (s * -.225, 1.655), (s * -.235, 1.715), (s * -.15, 1.722), (s * -.03, 1.700), (s * .02, 1.62)]
        h = masonry.curve(hand + hand[:1], .02)
        cloth(h, *pale, worn=.1)
        leaf.stroke(np.r_[h, h[:2]], .015)
        for k in range(3):
            leaf.line([(s * (-.10 - .012 * k), 1.615 + .026 * k), (s * (-.165 - .006 * k), 1.648 + .024 * k), (s * (-.225), 1.672 + .017 * k)], .010, taper=(.4, .1))
        for k in range(6):
            u = k / 5
            leaf.line([(s * (.46 - .40 * u), 1.40 + .10 * u), (s * (.44 - .40 * u), 1.47 + .11 * u), (s * (.455 - .40 * u), 1.55 + .09 * u)], d.uniform(.013, .024), taper=(.3, .6), within=(box, cover))
        leaf.line([(s * .05, 1.50), (s * .015, 1.585), (s * .03, 1.67)], .036, gold[1], taper=(.02, .02))
        leaf.line([(s * .072, 1.49), (s * .038, 1.585), (s * .052, 1.68)], .012, taper=(.05, .05))
        leaf.stroke(np.r_[q, q[:2]], .020)
    # the scrolls she grows out of
    for s in (-1, 1):
        t = np.linspace(0, 1, 60)
        turn, r = 4.4 * np.pi * t, .215 * (1 - t) ** .8 + .012
        spiral = np.column_stack([s * (.265 + r * np.cos(turn - 1.0)), .235 + r * np.sin(turn - 1.0)])
        a = np.linspace(0, 2 * np.pi, 40)
        disc = np.column_stack([s * .265 + .215 * np.cos(a), .235 + .215 * np.sin(a)])
        cloth(disc, (.14, .085, .045), (.70, .52, .26), worn=.42)
        leaf.stroke(spiral + [.012, -.012], .040 * (1 - t) + .008, (.86, .68, .36), .7)
        leaf.stroke(spiral, .030 * (1 - .6 * t) + .004)
    for k in range(5):                                                     # a leaf between them
        u = (k - 2) / 2
        leaf.line([(u * .02, .42), (u * .06, .28), (u * .085, .12)], .026, taper=(.5, .15))
    line = _body_line()
    leaf.stroke(np.r_[line, line[:2]], .036)
    # what years at sea do: cracks along the grain, barnacles, weed
    for _ in range(22):
        px, py = d.uniform(-.42, .42), d.uniform(.15, 1.9)
        leaf.line([(px, py), (px + d.normal(0, .012), py - d.uniform(.05, .1)), (px + d.normal(0, .02), py - d.uniform(.12, .3))], d.uniform(.008, .018), taper=(.4, .7))
    weed = np.clip((.62 - y + .5 * (leaf.noise(5, 3) - .5)) / .25, 0, 1) * np.clip((leaf.noise(9, 5) - .42) / .08, 0, 1)
    leaf.wash(.62 * weed, (.11, .155, .085))
    for px, py, r in ((-.40, .52, .040), (-.35, .455, .030), (-.42, .43, .026), (-.30, .52, .024), (.40, .74, .034), (.445, .69, .024), (.36, .69, .022), (.10, .84, .024),
                      (.13, .80, .018), (-.45, 1.53, .026), (-.42, 1.49, .018), (.18, 2.50, .020), (.215, 2.47, .016)):
        _barnacle(leaf, px, py, r)
    return leaf


def maiden():
    lifts = [ball(0, 2.27, .17, .23, .11), ball(0, 2.235, .035, .06, .035), ball(0, 1.75, .30, .22, .06), _tube((-.44, 1.47), (.16, 1.66), .11, .10), _tube((.44, 1.47), (-.16, 1.66), .11, .13),
             ball(-.265, .235, .21, .21, .10), ball(.265, .235, .21, .21, .10), ball(0, .75, .36, .5, .08)]
    body_ = relief(maiden_paint(), 'maiden', _body_line(), .20, .17, lambda X, Y: np.maximum.reduce([f(X, Y) for f in lifts]), step=.045)
    return body_ + inked(body_.named('maiden'), .012)


# --- earth and bones --------------------------------------------------------------------------------------------------

@functools.lru_cache(None)
def earth_paint(seed=51, moss=.35):
    """Turned earth as it is seen from in front of the heap: clods with a lit back and a black foot, roots, pebbles."""
    leaf = Leaf(-1.7, -1.1, 1.7, 1.0, per=300, seed=seed, ground=(.12, .09, .07))
    d = leaf.dice
    tone = cel(.30 + .55 * (leaf.noise(5, 8) - .5) + .35 * (leaf.noise(17, 26) - .5) + .22 * leaf.y, 5, .3)
    leaf.dots[:] = mix((.030, .023, .024), (.255, .190, .135), tone)
    green = masonry.washes(np.clip(leaf.noise(3.2, 6) * 2 - 1.62 + moss, 0, 1), 3, .25)
    leaf.wash(.8 * green, mix((.045, .055, .032), (.20, .22, .105), tone))
    spots = [(d.uniform(-1.65, 1.65), d.uniform(-1.05, .95), d.uniform(.035, .12) ** 1.0) for _ in range(330)]
    for x, y, r in sorted(spots, key=lambda s: -s[1]):
        a = np.linspace(0, 2 * np.pi, d.integers(6, 9), endpoint=False) + d.uniform(0, 1)
        clod = np.column_stack([x + 1.35 * r * np.cos(a) * d.uniform(.75, 1.2, len(a)), y + .62 * r * np.sin(a) * d.uniform(.75, 1.2, len(a))])
        clod = masonry.ragged(clod, .03, .004, d)
        t = d.uniform(.25, .75)
        stone = d.random() < .13
        colour = mix((.05, .038, .034), (.33, .245, .175), t) if not stone else mix((.09, .09, .10), (.42, .41, .40), t)
        leaf.shape(clod + [r * .25, -r * .38], (.012, .010, .012), .85, soft=.004)
        leaf.shape(clod, colour)
        light = clod.copy()
        light[:, 1] = np.maximum(light[:, 1], y + .10 * r)
        leaf.shape(light + [-.05 * r, .08 * r], np.clip(colour * 1.55, 0, 1), .75, soft=.002)
        leaf.stroke(np.r_[clod, clod[:2]], .006 + .012 * d.random(), INK, .95)
    for _ in range(26):                      # roots and straws
        x, y, long = d.uniform(-1.6, 1.6), d.uniform(-1., .9), d.uniform(.10, .34)
        p = [(x, y), (x + long * .4, y + d.normal(0, .04)), (x + long, y + d.normal(0, .07))]
        leaf.line(np.asarray(p) - [0, .012], .020, INK, .9)
        leaf.line(p, .011, (.42, .33, .21), .9)
    return leaf


def heap(wide, high, deep, seed=1, hollow=0., columns=72, rows=13, moss=.35):
    """A heap of earth on the ground; hollow: dug out in the middle."""
    d = np.random.default_rng(seed)
    a = np.linspace(0, 2 * np.pi, columns + 1)
    k = np.arange(columns + 1) % columns
    rim = (1 + np.interp(k, np.linspace(0, columns, 12), np.r_[(w := d.normal(0, .09, 11)), w[:1]]) + d.normal(0, .025, columns)[k])
    s = np.linspace(0, 1, rows)[:, None]
    x, z = wide / 2 * s * rim * np.cos(a), deep / 2 * s * rim * np.sin(a)
    y = high * np.clip(1 - s ** 2, 0, 1) ** .85
    rough = d.normal(0, 1, (rows, columns))[:, k]
    rough[0] = rough[0, 0]
    y = y + high * .075 * rough * np.sin(np.pi * np.clip(s * .9 + .08, 0, 1))
    if hollow:
        y = y - hollow * np.exp(-((x / (wide * .24)) ** 2 + ((z + deep * .02) / (deep * .20)) ** 2))
    y = np.where(s >= 1, -.05, y)
    leaf = earth_paint(51, moss)
    p = np.stack([x, y, z], -1)
    uv = leaf.uv(np.clip(x, -1.68, 1.68), np.clip(y + .85 * z, -1.08, .98))
    return _side(grid(p, uv, leaf.paint('earth'), 'earth'), (0, 1, 0))


def _bone(a, b, wide, ends=1.7):
    """One bone from a to b, thick at its ends."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.linspace(0, 1, 7)[:, None]
    r = wide * (1 + (ends - 1) * np.abs(2 * t[:, 0] - 1) ** 3.5) * np.minimum(1, 14 * np.minimum(t[:, 0], 1 - t[:, 0]) + .35)
    return _along(tube(a * (1 - t) + b * t, r, bone_paint().paint('bone'), 7))


def dead_hand(reach=.55, seed=3):
    """A bony hand that has worked its way out: its wrist on the ground at (0, 0, 0)."""
    d = np.random.default_rng(seed)
    out = _bone((-.045, -.12, 0), (-.035, reach, -.02), .028) + _bone((.045, -.12, .02), (.030, reach, 0), .023)
    palm = np.array([0, reach + .03, -.01])
    for dx, dy, r in ((-.045, .012, .034), (.0, .004, .036), (.045, .014, .032), (-.022, .048, .034), (.024, .050, .034)):     # the wrist
        out += _bone(palm + [dx, dy - .030, .006], palm + [dx * 1.05, dy + .022, -.006], r * .72, ends=1.)
    for k, (dx, long) in enumerate(((-.115, .15), (-.055, .20), (.005, .215), (.062, .195), (.115, .15))):
        root = palm + [dx * .45, .02, 0]
        knuckle = palm + [dx, .15 - .25 * abs(dx), -.02]
        out += _bone(root, knuckle, .016)
        way = np.array([dx * 1.6 + d.normal(0, .12), 1, -.25 + d.normal(0, .1)])
        at = knuckle
        for j, part_ in enumerate((.46, .32, .22)):
            way = way / np.linalg.norm(way)
            to = at + way * long * part_
            out += _bone(at, to, .0145 - .002 * j)
            at = to
            way = way + [d.normal(0, .08), -.32, -.62 - .15 * j]            # the fingers claw
    return out + inked(out, .009)


# --- parchment --------------------------------------------------------------------------------------------------------

@functools.lru_cache(None)
def parchment():
    """Left the outside of rolled sheets, beside it two ends of a roll, right a written page, below ribbon and wax."""
    leaf = Leaf(0, 0, 3.0, 1.6, per=300, seed=61, ground=(.5, .42, .30))
    d = leaf.dice
    tone = cel(.55 + .5 * (leaf.noise(4, 5) - .5) + .28 * (leaf.noise(18, 14) - .5), 6, .35)
    leaf.dots[:] = mix((.20, .135, .085), (.78, .67, .47), tone)
    stain = masonry.washes(np.clip(leaf.noise(3.4, 3) * 2 - 1.15, 0, 1), 4, .3)
    leaf.wash(.5 * stain, (.20, .11, .06))
    # the outside: a shadow below, a light above, the loose edge
    v = leaf.y / .8
    left = leaf.x < 1.2
    low = np.where(left & (leaf.y < .8), np.clip(np.abs(v - .45) * 1.9 - .30, 0, 1), 0)
    leaf.wash(.72 * cel(low, 4, .4), (.055, .035, .035))
    leaf.line([(0, .47), (.4, .455), (.8, .475), (1.2, .46)], .020, INK, 1., taper=(.01, .01), rough=.007)
    leaf.line([(0, .49), (.4, .475), (.8, .495), (1.2, .48)], .014, (.93, .84, .63), .9, taper=(.01, .01))
    for _ in range(24):
        x, y = d.uniform(0, 1.1), d.uniform(.05, .75)
        leaf.line([(x, y), (x + d.uniform(.05, .25), y + d.normal(0, .008))], d.uniform(.005, .013), INK, .75)
    # the two ends of a roll
    for cx in (1.42, 1.86):
        a = np.linspace(0, 2 * np.pi, 40)
        leaf.shape(np.column_stack([cx + .2 * np.cos(a), .4 + .2 * np.sin(a)]), (.40, .31, .20))
        t = np.linspace(0, 1, 110)
        r = .195 * (1 - t * .92)
        turn = t * 2 * np.pi * d.uniform(3.4, 4.2) + d.uniform(0, 6)
        spiral = np.column_stack([cx + r * np.cos(turn), .4 + r * np.sin(turn)])
        leaf.stroke(spiral * [1, 1] + [-.004, .006], .020, (.84, .73, .52), .95)
        leaf.stroke(spiral, .013, INK)
        leaf.shape(np.column_stack([cx + .022 * np.cos(a), .4 + .022 * np.sin(a)]), INK)
        leaf.stroke(np.column_stack([cx + .192 * np.cos(a), .4 + .192 * np.sin(a)]), .022, INK)
    # a page: lines nobody can read, a sigil, a burnt edge
    x0, x1 = 2.12, 2.96
    for k, y in enumerate(np.arange(1.44, .10, -.072)):
        if .72 < y < 1.12:
            continue
        x = x0 + .08
        while x < x1 - .10:
            long = d.uniform(.03, .12)
            n = max(3, int(long / .014))
            leaf.stroke(np.column_stack([np.linspace(x, x + long, n), y + d.normal(0, .009, n)]), .009, (.10, .05, .045), .92)
            x += long + .024
    a = np.linspace(0, 2 * np.pi, 60)
    for r in (.17, .145):
        leaf.stroke(np.column_stack([2.54 + r * np.cos(a), .92 + r * np.sin(a)]), .012, (.36, .045, .035))
    star = [2.54, .92] + .143 * np.column_stack([np.sin(np.arange(6) * 4 * np.pi / 5), np.cos(np.arange(6) * 4 * np.pi / 5)])
    leaf.stroke(star, .012, (.36, .045, .035))
    edge = np.concatenate([np.clip(1 - np.minimum(leaf.x - 2.06, 3.0 - leaf.x) / .05, 0, 1)[..., None], np.clip(1 - np.minimum(leaf.y - .02, 1.58 - leaf.y) / .05, 0, 1)[..., None]], -1).max(-1)
    leaf.wash(np.where(leaf.x > 2.05, .8 * edge, 0), (.07, .04, .03))
    # ribbon and wax
    red = cel(.5 + .6 * (leaf.noise(8, 3) - .5) + .5 * np.sin(leaf.y * 26), 4, .3)
    box = (leaf.y > .84) & (leaf.x < 1.1)
    leaf.wash(box * 1., mix((.16, .020, .022), (.62, .10, .08), red))
    for y in (.87, 1.22, 1.55):
        leaf.stroke(np.column_stack([np.linspace(0, 1.1, 60), y + d.normal(0, .004, 60)]), .022, INK)
    a = np.linspace(0, 2 * np.pi, 26)
    wax = np.column_stack([1.5 + .20 * np.cos(a) * d.uniform(.9, 1.08, 26), 1.22 + .20 * np.sin(a) * d.uniform(.9, 1.08, 26)])
    leaf.shape(wax, (.55, .06, .05))
    leaf.shape((wax - [1.5, 1.22]) * .70 + [1.49, 1.235], (.72, .13, .09))
    leaf.stroke(np.column_stack([1.5 + .115 * np.cos(a), 1.22 + .115 * np.sin(a)]), .014, (.25, .02, .02))
    leaf.line([(1.44, 1.17), (1.50, 1.30), (1.56, 1.17), (1.42, 1.25), (1.58, 1.25)], .016, (.22, .015, .02))
    leaf.stroke(np.r_[wax, wax[:2]], .022)
    return leaf


def scroll(long=1.0, radius=.12, seed=0, ribbon=True):
    """A rolled sheet along x, its middle at (0, 0, 0)."""
    d = np.random.default_rng(seed)
    leaf = parchment()
    paint = leaf.paint('parchment')
    a = np.linspace(0, 2 * np.pi, 19) + np.pi * 1.0
    x = np.linspace(-long / 2, long / 2, 9)
    bend = radius * (1 + .05 * np.cos(np.linspace(0, 6, 9) + d.uniform(0, 6)))[:, None]
    p = np.stack([np.repeat(x[:, None], 19, 1), bend * np.sin(a)[None], bend * np.cos(a)[None]], -1)
    v = np.linspace(.02, .78, 19)
    x0 = d.uniform(0, .15)
    uv = np.stack([np.repeat((x0 + (x + long / 2) / max(long, 1.) * 1.02)[:, None], 19, 1), np.repeat(v[None], 9, 0)], -1)
    out = _side(grid(p, uv / [leaf.width, leaf.height], paint, 'scroll'), away=np.zeros(3)) if long < radius * 4 else _round(grid(p, uv / [leaf.width, leaf.height], paint, 'scroll'))
    for s in (-1, 1):
        n = 18
        t = np.linspace(0, 2 * np.pi, n, endpoint=False)
        r = bend[0 if s < 0 else -1, 0]
        ring = np.column_stack([np.full(n, s * long / 2), r * np.sin(t), r * np.cos(t)])
        points = np.concatenate([ring, [[s * long / 2, 0, 0]]])
        cx = 1.42 if (seed + (s > 0)) % 2 else 1.86
        ends = np.concatenate([np.column_stack([cx + .19 * np.cos(t), .4 + .19 * np.sin(t)]), [[cx, .4]]])
        cap = Thing([Mesh(points, ends / [leaf.width, leaf.height], None, [[k, (k + 1) % n, n] for k in range(n)], paint, 'scroll end')])
        out += _side(cap, (s, 0, 0))
    if ribbon:
        at = d.uniform(-.12, .12) * long
        w = .035
        band = np.stack([np.repeat(np.array([at - w, at + w])[:, None], 19, 1), np.repeat(1.05 * radius * np.sin(a)[None], 2, 0), np.repeat(1.05 * radius * np.cos(a)[None], 2, 0)], -1)
        uv = np.stack([np.repeat(np.linspace(.05, 1.0, 19)[None], 2, 0), np.repeat(np.array([.90, 1.18])[:, None], 19, 1)], -1)
        out += _round(grid(band, uv / [leaf.width, leaf.height], paint, 'ribbon'))
    return out


def _round(thing):
    """Turns the skin of a roll along x outward."""
    for m in thing.meshes:
        c = m.points[m.faces]
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        if (n * (c.mean(1) * [0, 1, 1])).sum() < 0:
            m.faces = m.faces[:, ::-1]
        m.normals = flat_normals(m.points, m.faces)
    return thing


def seal(radius=.09):
    """A drop of wax, its face to the viewer."""
    leaf = parchment()
    n = 16
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)
    face = np.concatenate([np.column_stack([radius * np.cos(t), radius * np.sin(t), np.zeros(n)]), [[0, 0, -.35 * radius]]])
    uv = np.concatenate([np.column_stack([1.5 + .2 * np.cos(t), 1.22 + .2 * np.sin(t)]), [[1.5, 1.22]]])
    return _side(Thing([Mesh(face, uv / [leaf.width, leaf.height], None, [[k, (k + 1) % n, n] for k in range(n)], leaf.paint('parchment'), 'wax')]), (0, 0, -1))


def written_page(wide=.62, drop=1.0, curl=.12):
    """An unrolled sheet that hangs or lies, its upper end still rolled. Its upper edge at (0, 0, 0), it falls toward -y."""
    leaf = parchment()
    paint = leaf.paint('parchment')
    t = np.linspace(0, 1, 12)
    x = np.linspace(-wide / 2, wide / 2, 7)
    y = -drop * t
    z = curl * np.sin(t * 2.6) * -1 + .05 * np.sin(t * 7)
    p = np.stack([np.repeat(x[None], 12, 0), np.repeat(y[:, None], 7, 1), np.repeat(z[:, None], 7, 1) + .05 * (np.abs(x) / wide * 2) ** 2], -1)
    uv = np.stack([np.repeat(np.linspace(2.06, 2.99, 7)[None], 12, 0), np.repeat((1.57 - 1.54 * t)[:, None], 7, 1)], -1)
    front = _side(grid(p, uv / [leaf.width, leaf.height], paint, 'page'), (0, 0, -1))
    back = Thing([Mesh(m.points + [0, 0, .004], m.uv, None, m.faces[:, ::-1], m.paint.tinted(.6, .55, .5), 'page') for m in front.meshes])
    roll = scroll(wide * 1.03, .06, 7, ribbon=False).at(0, -drop, -.06 + curl * np.sin(2.6) * -1)
    return front + back + roll


# --- the scrawlings ---------------------------------------------------------------------------------------------------

SLAB = [(-.92, -.10), (-.98, .60), (-.90, 1.32), (-.80, 1.86), (-.52, 2.14), (-.30, 2.05), (-.16, 2.22), (.10, 2.30), (.36, 2.12), (.46, 1.92), (.74, 1.84), (.84, 1.40), (.93, .72), (.96, -.10)]


@functools.lru_cache(None)
def scrawled_paint():
    """An old standing stone, and on it, in what was at hand, somebody's idea of what watches."""
    leaf = Leaf(-1.1, -.15, 1.1, 2.45, per=330, seed=71, ground=(.2, .19, .18))
    d = leaf.dice
    x, y = leaf.x, leaf.y
    tone = cel(.44 - .22 * x + .14 * (y - 1.1) + .42 * (leaf.noise(3.4) - .5) + .30 * (leaf.noise(13, 9) - .5), 6, .3)
    leaf.dots[:] = mix((.055, .050, .060), (.46, .425, .385), tone)
    leaf.wash(.55 * masonry.washes(np.clip(leaf.noise(2.6) * 2 - 1.05 + .30 * (.7 - y), 0, 1), 4, .3), mix((.06, .055, .035), (.27, .235, .13), tone))
    line = masonry.ragged(masonry.curve(SLAB + SLAB[:1], .03), .05, .008, d)
    # broken faces along the edge, cracks, pits
    for _ in range(46):
        k = d.integers(0, len(line))
        p = line[k]
        into = np.array([0, 1.05]) - p
        into /= np.linalg.norm(into)
        a = p + into * d.uniform(.02, .06)
        side = np.array([-into[1], into[0]])
        w, long = d.uniform(.06, .16), d.uniform(.06, .20)
        chip = masonry.ragged([a - side * w, a + side * w, a + into * long + side * w * .3, a + into * long * .8 - side * w * .5], .03, .005, d)
        leaf.shape(chip, mix((.09, .085, .095), (.60, .56, .49), d.uniform(.25, .95)), .85)
        leaf.stroke(np.r_[chip, chip[:2]], .010, INK, .9)
    for _ in range(15):
        leaf.crack((d.uniform(-.85, .85), d.uniform(.2, 2.1)), d.uniform(.2, .7), wide=d.uniform(.010, .024))
    for _ in range(170):
        px, py, a = d.uniform(-.9, .9), d.uniform(0, 2.2), d.uniform(-.9, .5)
        leaf.wedge((px, py), (np.cos(a), np.sin(a)), d.uniform(.02, .07), d.uniform(.006, .015), colour=INK if d.random() < .65 else (.66, .62, .54), much=.8)

    blood, wet = (.26, .022, .026), (.43, .050, .043)

    def smear(points, wide, taper=(.12, .2)):
        """Drawn with a finger: thick, dry at its edges, running down."""
        p = masonry.curve(points, .02)
        leaf.line(p + [.010, -.014], wide * 1.12, (.03, .010, .014), .75, taper=taper, rough=.005)
        leaf.line(p, wide, blood, .96, taper=taper, rough=.006)
        leaf.line(p + [-.006, .006], wide * .34, wet, .9, taper=(.3, .4), rough=.006)
        for _ in range(max(1, int(len(p) * wide * .55))):
            q = p[d.integers(0, len(p))]
            long = d.uniform(.05, .34) * (.5 + wide * 9)
            leaf.line([q, q + [d.normal(0, .004), -long * .5], q + [d.normal(0, .008), -long]], d.uniform(.010, .022), blood, .95, taper=(.02, .35), rough=.002)
            leaf.shape(np.column_stack([q[0] + .011 * np.cos(t := np.linspace(0, 6.28, 9)), q[1] - long + .015 * np.sin(t)]), wet)
    ring = np.linspace(.25, 2 * np.pi + .35, 50)
    middle = np.array([-.02, 1.30])
    smear(middle + .60 * np.column_stack([np.cos(ring) * 1.02, np.sin(ring)]) + d.normal(0, .006, (50, 2)), .070)
    eye = np.linspace(np.pi, 0, 14)
    smear(middle + np.column_stack([.43 * np.cos(eye), .21 * np.sin(eye)]), .052)
    smear(middle + np.column_stack([.43 * np.cos(eye), -.19 * np.sin(eye)]), .048)
    a = np.linspace(0, 2 * np.pi, 24)
    leaf.shape(middle + np.column_stack([.135 * np.cos(a), .15 * np.sin(a)]) + d.normal(0, .004, (24, 2)), blood)
    leaf.shape(middle + np.column_stack([.045 * np.cos(a), .115 * np.sin(a)]), INK)
    leaf.shape(middle + [-.055, .06] + np.column_stack([.020 * np.cos(a), .026 * np.sin(a)]), (.86, .60, .50))
    for t in np.linspace(.35, np.pi - .35, 6):                               # rays above it
        smear([middle + .67 * np.array([np.cos(t), np.sin(t)]), middle + d.uniform(.82, .92) * np.array([np.cos(t), np.sin(t)])], .042, taper=(.05, .4))
    for k, sx in enumerate((-.62, -.36, -.08, .20, .48)):                    # and words below
        sy = .46 + d.normal(0, .02)
        for _ in range(3):
            p = np.array([sx, sy]) + d.uniform(-.10, .10, (3, 2)) * [1, 1.25]
            smear(p, .030, taper=(.1, .3))
    print_ = np.array([.60, .98])                                            # the hand that wrote them
    leaf.shape(print_ + np.column_stack([.070 * np.cos(a), .085 * np.sin(a)]), blood, .9)
    for dx, dy, long in ((-.075, .05, .10), (-.038, .10, .15), (.0, .115, .16), (.040, .10, .14), (.095, .02, .09)):
        leaf.line([print_ + [dx * .7, dy * .6], print_ + [dx * 1.25, dy + long]], .036, blood, .92, taper=(.02, .12))
    leaf.stroke(np.r_[line, line[:2]], .045)
    return leaf


def scrawled_stone():
    line = masonry.ragged(masonry.curve(SLAB + SLAB[:1], .03), .05, .008, np.random.default_rng(71))[:-1]
    stone = relief(scrawled_paint(), 'scrawled stone', line, .16, .10, step=.07, back=1.4)
    return stone + inked(stone.named('scrawled stone'), .014)


# --- a way that leads elsewhere ---------------------------------------------------------------------------------------

@functools.lru_cache(None)
def vortex_paint():
    """What hangs in the arch: a slow whirl, black at its rim, with stars that belong to no sky."""
    leaf = Leaf(-1.0, -.1, 1.0, 3.3, per=300, seed=81, ground=(.01, .01, .03))
    d = leaf.dice
    x, y = leaf.x / .82, (leaf.y - 1.55) / 1.55
    r, a = np.hypot(x, y), np.arctan2(y, x)
    turn = a + 5.2 * np.log(r + .16) + .9 * (leaf.noise(2.2) - .5)
    arms = .5 + .5 * np.sin(2 * turn)
    fine = .5 + .5 * np.sin(5 * turn + 3 * leaf.noise(3))
    light = np.clip(1.15 - r, 0, 1) ** 1.25
    tone = cel(light * (.35 + .80 * arms) + .20 * light * fine, 7, .25)
    leaf.dots[:] = np.where(tone[..., None] < .5, mix((.010, .008, .030), (.115, .060, .30), tone * 2), mix((.115, .060, .30), (.26, .74, .86), tone * 2 - 1))
    core = cel(np.clip(1 - r / .30, 0, 1), 4, .3)
    leaf.wash(core, (.86, 1., .98))
    for k in range(34):                                      # the pen follows the whirl
        a0, r0, long = d.uniform(0, 2 * np.pi), d.uniform(.22, .95), d.uniform(.5, 1.3)
        t = np.linspace(0, 1, 12)
        rr = r0 * np.exp(-t * long * .19)
        aa = a0 + t * long
        p = np.column_stack([rr * np.cos(aa) * .82, 1.55 + rr * np.sin(aa) * 1.55])
        leaf.line(p, d.uniform(.012, .034), INK if d.random() < .6 else (.45, .90, .95), .85, taper=(.4, .5), rough=.002)
    for _ in range(80):
        px, py, s = d.uniform(-.95, .95), d.uniform(0, 3.2), d.uniform(.006, .020)
        leaf.shape([(px, py + 2 * s), (px + .35 * s, py + .35 * s), (px + 1.6 * s, py), (px + .35 * s, py - .35 * s), (px, py - 2 * s), (px - .35 * s, py - .35 * s), (px - 1.6 * s, py), (px - .35 * s, py + .35 * s)],
                   (.85, .97, 1.), .95)
    return leaf


@functools.lru_cache(None)
def night_paint(spent=False):
    """What stands open between the ribs of the Locus Beacon: a night that is not over any land, turning about a pale light, blood in its
    arms. spent: once it has let somebody through."""
    leaf = Leaf(-1.25, -.1, 1.25, 3.3, per=420, seed=83, ground=(.012, .006, .014))
    d = leaf.dice
    x, y = leaf.x / .80, (leaf.y - 1.52) / 1.38
    r, a = np.hypot(x, y), np.arctan2(y, x)
    turn = a + 4.4 * np.log(r + .20) + 1.1 * (leaf.noise(1.7) - .5)
    arms = .5 + .5 * np.sin(2 * turn)
    fine = .5 + .5 * np.sin(7 * turn + 4 * leaf.noise(2.6))
    cloud = leaf.noise(1.1, 5)
    light = np.clip(1.10 - r, 0, 1) ** 1.35
    tone = cel(np.clip(light * (.10 + .95 * arms ** 1.6) * (.55 + .9 * cloud) + .16 * light * fine, 0, 1), 9, .30)
    if spent:
        tone = tone * .34
    steps = np.array([0, .22, .48, .74, 1.])
    colours = np.array([(.012, .006, .016), (.105, .016, .040), (.40, .052, .050), (.86, .34, .10), (1., .84, .52)])
    leaf.dots[:] = np.stack([np.interp(tone, steps, colours[:, k]) for k in range(3)], -1)
    if not spent:
        leaf.wash(cel(np.clip(1 - r / .21, 0, 1), 4, .35), (1., .95, .80))
    for k in range(46):                                      # the pen follows the whirl
        a0, r0, long = d.uniform(0, 2 * np.pi), d.uniform(.18, 1.0), d.uniform(.5, 1.4)
        t = np.linspace(0, 1, 14)
        rr = r0 * np.exp(-t * long * .22)
        aa = a0 + t * long
        p = np.column_stack([rr * np.cos(aa) * .80, 1.52 + rr * np.sin(aa) * 1.38])
        leaf.line(p, d.uniform(.010, .030), INK if spent or d.random() < .66 else (.98, .62, .28), .88, taper=(.4, .5), rough=.002)
    for _ in range(40 if spent else 150):                    # stars, few of them large
        px, py, s = d.uniform(-1.05, 1.05), d.uniform(0, 3.2), .0035 + .015 * d.random() ** 3
        if np.hypot(px / .80, (py - 1.52) / 1.38) < .24:
            continue
        leaf.shape([(px, py + 2.2 * s), (px + .32 * s, py + .32 * s), (px + 1.7 * s, py), (px + .32 * s, py - .32 * s), (px, py - 2.2 * s), (px - .32 * s, py - .32 * s), (px - 1.7 * s, py), (px - .32 * s, py + .32 * s)],
                   (.70, .52, .42) if spent else (1., .93, .80), .95)
    return leaf


def night(outline, spent=False):
    """A way into that night, in this outline."""
    leaf = night_paint(spent)
    p = np.asarray(outline, float)
    middle = p.mean(0)
    points = np.concatenate([np.column_stack([p, np.full(len(p), .10)]), [[*middle, .22]]])
    uv = leaf.uv(points[:, 0], points[:, 1])
    n = len(p)
    return _side(Thing([Mesh(points, uv, None, [[k, (k + 1) % n, n] for k in range(n)], leaf.paint('night spent' if spent else 'night').glowing(.25 if spent else 1.), 'night')]), (0, 0, -1))


def vortex(outline):
    leaf = vortex_paint()
    p = np.asarray(outline, float)
    middle = p.mean(0)
    points = np.concatenate([np.column_stack([p, np.full(len(p), .12)]), [[*middle, .16]]])
    uv = leaf.uv(points[:, 0], points[:, 1])
    n = len(p)
    return _side(Thing([Mesh(points, uv, None, [[k, (k + 1) % n, n] for k in range(n)], leaf.paint('vortex').glowing(1.), 'vortex')]), (0, 0, -1))
