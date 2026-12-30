"""Pieces sculpted in Sculta (https://github.com/wrong-nebula/sculta) and painted here in DD2's manner, for places that need something DD2 has not got.

    python sculpt.py out.png [columns] name…          how they look, a grey hero beside each

sculpted/<name>.sculta holds one piece: z up, y away from the viewer, 100 for one unit of a place (a hero is 280 high). The first word of a part's name says what it is made of
(STUFF), the words after it may add something (FLAGS): oak_frame, iron_hoops_rust, stone_foot_moss. A part called flame… is not drawn: a small flame burns at the middle of each
of its pieces (Den.own). Colour, shadow and ink are found from the shapes: how much of the sky a place sees, which way it looks, where edges run.

SCULTA: the tool's bin/sculta.mjs; NODE: what runs it. What has been made is kept in KIT_CACHE/sculpted, so both are needed only for pieces that have changed.
A line "# dots 110" in a script says how finely it is painted, for what stands far away.
"""
import functools
import hashlib
import os
import pickle
import re
import subprocess
import sys

import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree

import crafted
import soft
from things import Mesh, Paint, Thing

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'sculpted')
EDITION = 6                             # of the way they are painted
DOTS = 190                              # of paint for one unit of a place
PAPER = 20.                             # the painter's own measure: so many to a unit. A stroke is about 1 wide
FLAGS = ('rust', 'moss', 'blood', 'soot', 'barnacle', 'verdigris', 'plain', 'glow', 'fine')

# colour (what the screen shows, 0..1) in the light and in the shade; how much shadow it takes until ink stands there and how far its wedges reach; edge: how bright worn edges are;
# shine: how much it reflects; sharp: from which angle on an edge is an edge
STUFF = {
    'oak': dict(kind='wood', colour=(.355, .245, .165), dark=(.115, .075, .055), thr=.66, rag=.20, edge=.22, sharp=34),
    'ash': dict(kind='wood', colour=(.420, .365, .300), dark=(.140, .118, .105), thr=.66, rag=.20, edge=.24, sharp=34),
    'pine': dict(kind='wood', colour=(.500, .365, .215), dark=(.175, .110, .070), thr=.64, rag=.20, edge=.22, sharp=34),
    'ebony': dict(kind='wood', colour=(.190, .145, .135), dark=(.060, .045, .048), thr=.68, rag=.20, edge=.34, sharp=34),
    'lacquer': dict(kind='wood', colour=(.330, .085, .075), dark=(.105, .028, .035), thr=.66, rag=.18, edge=.30, sharp=34),
    'iron': dict(kind='metal', colour=(.200, .208, .225), dark=(.062, .062, .076), thr=.70, rag=.22, edge=.46, shine=.40, sharp=30),
    'steel': dict(kind='metal', colour=(.340, .375, .400), dark=(.105, .115, .140), thr=.67, rag=.20, edge=.50, shine=.52, sharp=28),
    'brass': dict(kind='metal', colour=(.500, .355, .135), dark=(.170, .100, .055), thr=.67, rag=.20, edge=.48, shine=.46, glint=(.98, .84, .55), sharp=28),
    'gold': dict(kind='metal', colour=(.640, .465, .165), dark=(.230, .130, .060), thr=.64, rag=.18, edge=.50, shine=.55, glint=(1., .90, .62), sharp=28),
    'bronze': dict(kind='metal', colour=(.345, .270, .160), dark=(.110, .082, .062), thr=.68, rag=.21, edge=.44, shine=.36, glint=(.84, .74, .52), sharp=30),
    'stone': dict(kind='stone', colour=(.405, .390, .375), dark=(.130, .122, .130), thr=.66, rag=.20, edge=.26, sharp=30),
    'slate': dict(kind='stone', colour=(.270, .285, .310), dark=(.080, .085, .105), thr=.67, rag=.21, edge=.30, sharp=26),
    'marble': dict(kind='stone', colour=(.590, .575, .550), dark=(.215, .205, .220), thr=.63, rag=.18, edge=.26, sharp=30),
    'brick': dict(kind='brick', colour=(.420, .215, .155), dark=(.140, .068, .062), thr=.66, rag=.20, edge=.22, sharp=30),
    'clay': dict(kind='stone', colour=(.500, .300, .190), dark=(.170, .090, .068), thr=.64, rag=.17, edge=.20, sharp=40),
    'bone': dict(kind='bone', colour=(.660, .600, .475), dark=(.250, .200, .165), thr=.62, rag=.18, edge=.18, sharp=46),
    'horn': dict(kind='bone', colour=(.420, .340, .250), dark=(.120, .090, .078), thr=.65, rag=.19, edge=.24, sharp=46),
    'shell': dict(kind='shell', colour=(.560, .530, .540), dark=(.190, .170, .215), thr=.63, rag=.18, edge=.26, sharp=44),
    'pearl': dict(kind='metal', colour=(.800, .780, .780), dark=(.330, .310, .390), thr=.40, rag=.10, edge=.10, shine=.60, sharp=60),
    'wax': dict(kind='wax', colour=(.760, .660, .470), dark=(.350, .250, .165), thr=.52, rag=.12, edge=.10, sharp=50),
    'cloth': dict(kind='cloth', colour=(.420, .105, .095), dark=(.130, .032, .045), thr=.65, rag=.20, edge=.12, sharp=60),
    'velvet': dict(kind='cloth', colour=(.265, .110, .215), dark=(.078, .032, .076), thr=.66, rag=.20, edge=.14, sharp=60),
    'linen': dict(kind='cloth', colour=(.580, .525, .425), dark=(.210, .175, .150), thr=.62, rag=.18, edge=.12, sharp=60),
    'canvas': dict(kind='cloth', colour=(.420, .370, .270), dark=(.140, .115, .092), thr=.64, rag=.19, edge=.12, sharp=60),
    'leather': dict(kind='hide', colour=(.330, .195, .130), dark=(.100, .058, .050), thr=.67, rag=.20, edge=.30, sharp=40),
    'hide': dict(kind='hide', colour=(.420, .270, .185), dark=(.130, .078, .066), thr=.66, rag=.20, edge=.20, sharp=44),
    'meat': dict(kind='meat', colour=(.560, .185, .160), dark=(.190, .045, .062), thr=.62, rag=.19, edge=.16, sharp=60),
    'fat': dict(kind='meat', colour=(.720, .540, .410), dark=(.300, .165, .140), thr=.58, rag=.16, edge=.14, sharp=60),
    'crust': dict(kind='hide', colour=(.560, .345, .155), dark=(.200, .100, .055), thr=.62, rag=.18, edge=.20, sharp=50),
    'rope': dict(kind='rope', colour=(.480, .395, .270), dark=(.160, .118, .085), thr=.62, rag=.14, edge=.12, sharp=70),
    'thread': dict(kind='rope', colour=(.660, .680, .680), dark=(.250, .270, .300), thr=.52, rag=.10, edge=.10, sharp=70),
    'wicker': dict(kind='wicker', colour=(.500, .385, .215), dark=(.165, .108, .068), thr=.64, rag=.17, edge=.20, sharp=50),
    'straw': dict(kind='wood', colour=(.600, .480, .235), dark=(.220, .150, .075), thr=.62, rag=.18, edge=.16, sharp=50),
    'paper': dict(kind='paper', colour=(.690, .605, .440), dark=(.290, .225, .155), thr=.58, rag=.15, edge=.16, sharp=40),
    'bark': dict(kind='bark', colour=(.300, .245, .195), dark=(.090, .072, .070), thr=.68, rag=.24, edge=.22, sharp=50),
    'rock': dict(kind='stone', colour=(.300, .315, .335), dark=(.075, .082, .100), thr=.69, rag=.26, edge=.30, sharp=22),
    'earth': dict(kind='stone', colour=(.255, .200, .155), dark=(.080, .060, .054), thr=.70, rag=.24, edge=.10, sharp=60),
    'glass': dict(kind='metal', colour=(.300, .400, .400), dark=(.080, .120, .140), thr=.50, rag=.14, edge=.40, shine=.70, sharp=40),
    'water': dict(kind='water', colour=(.165, .235, .215), dark=(.045, .080, .082), thr=.42, rag=.20, edge=.0, sharp=70),
    'dusk': dict(kind='plain', colour=(.640, .435, .095), dark=(.560, .370, .080), thr=.0, rag=.0, edge=.0, sharp=60),
    'ember': dict(kind='ember', colour=(1., .46, .12), dark=(.50, .10, .03), thr=.30, rag=.16, edge=.0, sharp=60),
    'void': dict(kind='plain', colour=(.030, .024, .030), dark=(.016, .014, .018), thr=.0, rag=.0, edge=.0, sharp=60),
}


# ---- what Sculta has made ----

def cache(name):
    folder = os.path.join(os.environ.get('KIT_CACHE', '/tmp'), 'sculpted')
    os.makedirs(folder, exist_ok=True)
    return os.path.join(folder, name)


def compiled(name):
    """The parts of a piece: name -> (points, triangles that look outward), in the measures of a place."""
    script = open(os.path.join(HERE, name + '.sculta'), 'rb').read()
    file = cache(f'{name}-{hashlib.sha256(script).hexdigest()[:16]}.obj')
    if not os.path.exists(file):
        if 'SCULTA' not in os.environ:
            raise SystemExit(f'{name}.sculta has changed: set SCULTA to bin/sculta.mjs of sculta-3d')
        made = subprocess.run([os.environ.get('NODE', 'node'), os.environ['SCULTA'], 'eval', '--strict', '--scene', '--out', file, os.path.join(HERE, name + '.sculta')], capture_output=True, text=True)
        if made.returncode or not os.path.exists(file):
            raise SystemExit(f'{name}.sculta:\n' + '\n'.join((made.stdout + made.stderr).splitlines()[-12:]))
    points, faces, part = [], {}, None
    for line in open(file):
        w = line.split()
        if not w:
            continue
        if w[0] in 'og' and len(w) > 1:
            part = w[1].split('/')[-1]
        elif w[0] == 'v':
            points.append([float(v) for v in w[1:4]])
        elif w[0] == 'f':
            c = [int(v.split('/')[0]) - 1 for v in w[1:]]
            faces.setdefault(part, []).extend((c[0], c[k + 1], c[k]) for k in range(1, len(c) - 1))        # y and z change places, which mirrors
    points = np.array(points)[:, [0, 2, 1]] * .01
    out = {}
    for part, f in faces.items():
        used, back = np.unique(np.array(f), return_inverse=True)
        out[part] = (points[used], back.reshape(-1, 3))
    return out


def unit(a):
    a = np.asarray(a, float)
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)


def ramp(x, low, high):
    t = np.clip((np.asarray(x, np.float32) - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


class Part:
    """Triangles of one stuff, each side of them on a paper of its own."""

    def __init__(self, name, points, faces):
        words = name.lower().split('_')
        self.name, self.flags = name, {w.rstrip('0123456789') for w in words[1:]} & set(FLAGS)
        if words[0] not in STUFF:
            raise SystemExit(f'{name}: no stuff is called {words[0]}')
        self.stuff = STUFF[words[0]]
        n = np.cross(points[faces[:, 1]] - points[faces[:, 0]], points[faces[:, 2]] - points[faces[:, 0]])
        size = np.linalg.norm(n, axis=1)
        keep = size > 1e-9
        self.P, self.F = points, faces[keep]
        self.flat, self.area = n[keep] / size[keep][:, None], size[keep] / 2
        _, spot = np.unique(np.round(points, 5), axis=0, return_inverse=True)
        self.spot = spot.reshape(-1)[self.F]
        self._sides()
        self._charts()
        self._normals()

    def _sides(self):
        """Which triangles lie at every edge."""
        e = np.sort(np.concatenate([self.spot[:, [0, 1]], self.spot[:, [1, 2]], self.spot[:, [2, 0]]]), 1)
        f = np.tile(np.arange(len(self.F)), 3)
        key = e[:, 0].astype(np.int64) * (self.spot.max() + 1) + e[:, 1]
        order = np.argsort(key, kind='stable')
        same = np.flatnonzero(key[order][1:] == key[order][:-1])
        self.beside = np.column_stack([f[order][same], f[order][same + 1]])
        corner = np.concatenate([self.F[:, [0, 1]], self.F[:, [1, 2]], self.F[:, [2, 0]]])
        self.line = corner[order][same]

    def _charts(self, apart=54):
        near = [[] for _ in self.F]
        for a, b in self.beside:
            near[a].append(b)
            near[b].append(a)
        self.chart, least = np.full(len(self.F), -1), np.cos(np.radians(apart))
        count = 0
        for seed in np.argsort(-self.area):
            if self.chart[seed] >= 0:
                continue
            way, todo = self.flat[seed] * self.area[seed], [seed]
            self.chart[seed] = count
            while todo:
                f = todo.pop(0)
                ahead = way / np.linalg.norm(way)
                for g in near[f]:
                    if self.chart[g] < 0 and self.flat[g] @ ahead > least:
                        self.chart[g] = count
                        way = way + self.flat[g] * self.area[g]
                        todo.append(g)
            count += 1
        # small ones join the neighbour they share most with
        self.st = np.zeros((len(self.F), 3, 2))
        self.size = np.zeros((count, 2))
        for c in range(count):
            mine = self.chart == c
            way = unit((self.flat[mine] * self.area[mine][:, None]).sum(0))
            p = self.P[self.F[mine]]
            if self.stuff['kind'] in ('wood', 'rope', 'bone', 'bark'):                 # the grain runs along the longest way
                q = p.reshape(-1, 3) - p.reshape(-1, 3).mean(0)
                q = q - (q @ way)[:, None] * way
                _, _, axes = np.linalg.svd(q[:4000], full_matrices=False)
                up = axes[0] if abs(axes[0] @ way) < .9 else axes[1]
                up = up if up[1] > -1e-6 else -up
            else:
                up = np.array([0, 1., 0]) if abs(way[1]) < .85 else np.array([0, 0, 1.])
            x = unit(np.cross(way, up))                                               # places are left-handed: seen from outside, x runs to the right
            y = np.cross(x, way)
            flat = np.stack([p @ x, p @ y], -1)
            low, high = flat.reshape(-1, 2).min(0), flat.reshape(-1, 2).max(0)
            self.st[mine], self.size[c] = flat - low, high - low

    def _normals(self):
        """Smooth but for the sharp edges, and the smooth ones all round for the outline."""
        least = np.cos(np.radians(self.stuff['sharp']))
        c = self.P[self.F]
        wide = np.stack([np.arccos(np.clip((unit(c[:, (k + 1) % 3] - c[:, k]) * unit(c[:, (k + 2) % 3] - c[:, k])).sum(1), -1, 1)) for k in range(3)], 1)
        corner, face = self.spot.reshape(-1), np.repeat(np.arange(len(self.F)), 3)
        order = np.argsort(corner, kind='stable')
        ends = np.searchsorted(corner[order], np.arange(corner.max() + 2))
        self.N = np.zeros((len(self.F) * 3, 3))
        w = wide.reshape(-1)
        for a, b in zip(ends, ends[1:]):
            if a == b:
                continue
            mine = order[a:b]
            n = self.flat[face[mine]]
            much = (n @ n.T >= least) * w[mine][None]
            self.N[mine] = much @ n
        self.N = unit(self.N).reshape(-1, 3, 3)

    def edges(self):
        """Places along the edges that stand out, and along those that go in."""
        a, b = self.beside.T
        sharp = (self.flat[a] * self.flat[b]).sum(1) < np.cos(np.radians(self.stuff['sharp']))
        middle = self.P[self.F].mean(1)
        out = ((middle[b] - middle[a]) * self.flat[a]).sum(1) < 0
        found = []
        for kind in (out, ~out):
            lines = [self.P[p] + (self.P[q] - self.P[p]) * np.linspace(0, 1, max(2, int(np.linalg.norm(self.P[q] - self.P[p]) / .006)))[:, None] for p, q in self.line[sharp & kind]]
            found.append(np.concatenate(lines) if lines else np.zeros((0, 3)))
        return found


# ---- patterns ----

_table = np.random.default_rng(77).random((512, 512)).astype(np.float32)


def noise(x, y, seed=0):
    """Smooth, from 0 to 1, one hill for every unit."""
    x, y = x + seed * 37.13, y + seed * 91.7
    i, j = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    u, v = (x - i).astype(np.float32), (y - j).astype(np.float32)
    u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
    get = lambda a, b: _table[a % 512, b % 512]  # noqa: E731
    return (get(i, j) * (1 - u) + get(i + 1, j) * u) * (1 - v) + (get(i, j + 1) * (1 - u) + get(i + 1, j + 1) * u) * v


def cut(s, t, angle, wide=1., seed=0):
    """The edge of a shadow as a knife leaves it: wedges side by side, each with a length of its own. From -1 to 1."""
    a = np.radians(angle)
    along, beside = s * np.cos(a) + t * np.sin(a), -s * np.sin(a) + t * np.cos(a)
    b = beside / wide + 1.3 * noise(beside / wide / 2.7, along / 16., seed + 6) + .9 * noise(along / 11., beside / 11., seed + 5)
    i = np.floor(b)
    tip = 1 - np.abs(2 * (b - i) - 1)
    k = (i.astype(np.int64) * 17 + seed * 31) % 512
    own = _table[k, (k * 7 + 3) % 512]
    return np.clip((tip * (.35 + 1.1 * own) - .42) * 1.5 + .35 * (noise(along / 3.5, beside / .5, seed + 9) - .5), -1, 1)


def cells(x, y, seed=0):
    """Of a floor broken into pieces: how far it is to the nearest crack, and a number for the piece."""
    i, j = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    first, second, own = np.full(x.shape, 9., np.float32), np.full(x.shape, 9., np.float32), np.zeros(x.shape, np.float32)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            p, q = i + a, j + b
            dx = p + .15 + .7 * _table[(p + seed * 13) % 512, (q + seed * 7) % 512] - x
            dy = q + .15 + .7 * _table[(p + 211 + seed * 5) % 512, (q + 97 + seed * 3) % 512] - y
            d = np.sqrt(dx * dx + dy * dy).astype(np.float32)
            nearer = d < first
            second = np.where(nearer, first, np.minimum(second, d))
            own = np.where(nearer, _table[(p * 3 + 31) % 512, (q * 5 + 17) % 512], own)
            first = np.where(nearer, d, first)
    return second - first, own


def firm(x, soft_=.10):
    return np.clip(x / soft_ + .5, 0, 1)


def grain(s, t, seed):
    """Ink along the grain of wood: lines that swell, thin out and part."""
    b = s / 1.7 + 1.5 * noise(s / 6.5, t / 24., seed) + .5 * noise(s / 2.1, t / 9., seed + 1)
    i = np.floor(b)
    k = (i.astype(np.int64) * 29 + seed * 11) % 512
    much = noise(i * 3.7 + 11, t / 9. + 5 * _table[k, 3], seed + 2) * .75 + .25 * noise(i * 1.3, t / 2.6, seed + 3)
    wide = np.clip(much - .47, 0, 1) * 1.7
    return firm(np.abs(b - i - .5) - wide * .5, .10), firm(wide * .5 + .16 - np.abs(b - i - .30), .16) * (wide > .02)


def openness(rays, points, normals, reach=1.0, count=36):
    """How much of the sky over each place is free, seen from its surface (1 is all of it)."""
    k = np.arange(count) + .5
    r, a = np.sqrt(k / count), np.pi * (1 + 5 ** .5) * k
    way = np.column_stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - r * r)])
    up = np.where(np.abs(normals[:, 1:2]) < .9, np.array([[0, 1., 0]]), np.array([[1., 0, 0]]))
    x = unit(np.cross(up, normals))
    y = np.cross(normals, x)
    free, start = np.zeros(len(points), np.float32), points + normals * .005
    for w in way:
        d = x * w[0] + y * w[1] + normals * w[2]
        free += np.clip(rays.reach(start.astype(np.float32), d.astype(np.float32), reach) / reach, 0, 1) ** .55
    return free / count


LIGHT = unit([-.30, .74, -.60])          # from above, on the viewer's side, a little from the left


def painted(part, P, N, S, sky, step, seed, height, edge):
    """Colour (0..1) and ink (0..1: none) for places on a part. S: on its paper, in PAPER; step: how far two dots lie apart there."""
    k, flags = part.stuff, part.flags
    s, t = S[:, 0], S[:, 1]
    kind = k['kind']
    facing = .5 + .5 * (N @ LIGHT)
    form = (.56 * np.clip(sky / .92, 0, 1) + .44 * facing).astype(np.float32)
    broad = noise(s / 6.5, t / 6.5, seed + 11) * .6 + noise(s / 2.2, t / 2.2, seed + 12) * .4
    dust = noise(s / .4, t / .4, seed + 13)
    colour, dark = np.array(k['colour'], np.float32), np.array(k['dark'], np.float32)
    lit = np.clip(.10 + 1.05 * (form - .42) / .50 + .46 * (broad - .5), 0, 1.15)
    angle = {'wood': 90, 'rope': 90, 'bark': 90, 'water': 90, 'bone': 80, 'cloth': 88, 'wax': 90, 'metal': 58, 'stone': 48, 'brick': 48, 'shell': 70}.get(kind, 62)
    wide = {'cloth': 1.9, 'stone': 1.4, 'bark': 1.6, 'metal': 1.0, 'wood': 1.3, 'wax': 1.2}.get(kind, 1.2) * (.6 if 'fine' in flags else 1)
    corners = [(s + a * step, t + b * step) for a, b in ((-.25, -.25), (.25, -.25), (-.25, .25), (.25, .25))]
    ink = sum(firm(form + k['rag'] * cut(a, b, angle, wide, seed) - k['thr'], .035) for a, b in corners) / 4
    tone = np.zeros(len(s), np.float32)                                                # lighter or darker than the light alone makes it
    tint = None
    if kind == 'wood':
        lines, beside = zip(*(grain(a, b, seed) for a, b in corners))
        ink = ink * sum(lines) / 4
        tone += .30 * sum(beside) / 4 + .42 * (noise(s / 1.5, t / 34., seed + 21) - .5)
    elif kind == 'bark':
        b = s / 2.6 + 2.2 * noise(s / 5., t / 7., seed + 31)
        gap = np.abs(b - np.floor(b) - .5)
        ink = ink * firm(gap - .34 * np.clip(noise(np.floor(b) * 2.7, t / 5.5, seed + 32) * 1.7 - .35, 0, 1), .10)
        tone += .8 * (gap - .25)
    elif kind == 'stone':
        size = 17. if 'fine' not in flags else 9.
        warp = 5. * noise(s / 7., t / 7., seed + 41), 5. * noise(s / 7., t / 7., seed + 42)
        far, own = cells((s + warp[0]) / size, (t + warp[1]) / size, seed)
        some = ramp(noise(s / 13., t / 13., seed + 43), .46, .66)
        ink = ink * firm(far * size - .62 * some * (some > .05), .28)
        tone += .30 * (own - .5) + .30 * some * firm(1.1 - far * size, .4) * firm(far * size - .5, .3)
        chips = noise(s / 1.15, t / .8, seed + 44)
        ink = ink * firm(.955 - .17 * ramp(noise(s / 9., t / 9., seed + 45), .5, .75) - chips, .05)
        tone += .45 * ramp(noise(s / 1.3, t / 1.0, seed + 46), .80, .90)
    elif kind == 'brick':
        row = np.floor(t / 2.3 + .10 * (noise(s / 4., t / 4., seed + 41) - .5))
        along = s / 5.4 + .5 * (row % 2) + .20 * (_table[(row.astype(np.int64) * 7 + seed) % 512, 5] - .5)
        up, across = np.abs(t / 2.3 - row - .5) * 2.3, np.abs(along - np.floor(along) - .5) * 5.4
        own = _table[(row.astype(np.int64) * 13 + seed) % 512, (np.floor(along).astype(np.int64) * 11 + 5) % 512]
        gap = np.minimum(1.15 - up, 2.7 - across) - .12 - .20 * noise(s / 1.6, t / 1.6, seed + 42)
        ink = ink * firm(gap, .12) * firm(.94 - .20 * (own > .86) - noise(s / 1.1, t / .8, seed + 44), .05)
        tone += .75 * (own - .5) + .22 * firm(.34 - gap, .2) * (gap > .1)
    elif kind == 'metal':
        worn = ramp(noise(s / 8., t / 8., seed + 51), .50, .72)
        ink = ink * firm(.93 - .20 * worn - noise(s / .9, t / .9, seed + 52), .05)                    # pits
        ink = ink * firm(.62 - worn * cut(s, t, 32, .8, seed + 53), .06)                              # what has scraped along it
        tone += .5 * worn * ramp(cut(s, t, 32, .8, seed + 54), .45, .7)
    elif kind == 'bone':
        lines, beside = grain(s * .55, t * .8, seed)
        ink = ink * np.maximum(lines, ramp(noise(s / 7., t / 15., seed + 61), .38, .30))
        ink = ink * firm(.93 - noise(s / .8, t / .8, seed + 62), .05)
        tone += .20 * beside + .25 * (noise(s / 3.4, t / 9., seed + 63) - .5)
    elif kind == 'shell':
        ring = t / 4.6 + 1.6 * noise(s / 13., t / 13., seed + 65)
        gap = np.abs(ring - np.floor(ring) - .5)
        ink = ink * firm(gap - .15 * np.clip(noise(s / 9., np.floor(ring) * 1.9, seed + 66) * 1.6 - .45, 0, 1), .06)
        tone += .6 * (gap - .25) + .3 * (noise(s / 1.9, t / 14., seed + 67) - .5)
    elif kind == 'cloth':
        fold = cut(s + 1.6 * noise(t / 11., 3.1, seed + 74), t / 2.2, 90, 2.1, seed + 71)
        ink = ink * firm(1.12 - .62 * ramp(noise(s / 5., t / 15., seed + 72), .46, .70) - fold, .07)
        tone += .55 * (noise(s / 2.3, t / 24., seed + 73) - .5) + .30 * ramp(-fold, .1, .5) * ramp(noise(s / 5., t / 19., seed + 78), .45, .7) + .10 * (dust - .5)
    elif kind == 'wax':
        tone += .30 * (noise(s / 1.4, t / 9., seed + 75) - .45)
        ink = ink * firm(.80 - noise(s / 1.2, t / 8., seed + 76), .05)
    elif kind == 'rope':
        turn_ = (s * .8 + t) / 1.55
        gap = np.abs(turn_ - np.floor(turn_) - .5)
        ink = ink * firm(gap - .15, .16)
        tone += .9 * (gap - .3)
    elif kind == 'wicker':
        row = np.floor(t / 1.25)
        over = np.sin((s / 3.1 + (row % 2) * .5) * 2 * np.pi)
        gap = np.abs(t / 1.25 - row - .5) * 2
        ink = ink * firm(.86 - gap - .14 * (over < -.3), .16) * firm(over + 1.06, .14)
        tone += .34 * over
    elif kind == 'hide':
        ink = ink * firm(.90 - .18 * ramp(broad, .5, .8) - noise(s / 1.3, t / 1.0, seed + 81), .06)
        far, _ = cells(s / 6., t / 6., seed + 82)
        tone += .22 * ramp(far, .02, .16) - .11
    elif kind == 'meat':
        strand = cut(s, t, 70, 1.6, seed + 85)
        ink = ink * firm(.74 - strand * ramp(noise(s / 7., t / 7., seed + 86), .30, .62), .08)
        fat = ramp(noise(s / 2.6 + 1.2 * noise(s / 5, t / 5, seed + 88), t / 9., seed + 87), .60, .70)
        tint = (np.array((.74, .56, .45), np.float32), .62 * fat)
    elif kind == 'paper':
        row = t / 1.5
        written = (np.abs(row - np.floor(row) - .5) < .17) * (noise(s / .55, np.floor(row) * 3.1, seed + 91) > .36) * (noise(s / 14., np.floor(row) * 1.7, seed + 92) > .24)
        tone -= .55 * written
        tone -= .5 * ramp(noise(s / 7., t / 7., seed + 93), .62, .74)
    elif kind == 'water':
        run = cut(s, t / 3., 90, 1.1, seed + 97)
        tone += 1.5 * ramp(run, .18, .62) * ramp(noise(s / 3., t / 8., seed + 98), .35, .6)
        ink = ink * firm(run + .72, .10)
    elif kind == 'ember':
        far, own = cells(s / 3.2, t / 3.2, seed + 95)
        lit = np.clip(.25 + .95 * own - .9 * ramp(far, .10, .45) + .5, 0, 1.1)
        ink = firm(far + .55 * own - .16, .08)
    whole = np.clip(lit + tone * (.35 + .65 * np.clip(lit, 0, 1)), 0, 1.35)[:, None]
    out = dark * (1 - whole) + colour * whole
    if tint is not None:
        out = out * (1 - tint[1][:, None]) + tint[0] * (tint[1] * np.clip(lit, .2, 1))[:, None]
    out *= (1 + .10 * (dust - .5))[:, None]
    if k.get('shine') and 'plain' not in flags:
        glow = ramp(facing, .80, .97) * ramp(sky, .45, .75) * (.35 + .65 * ramp(noise(s / 5. + t / 13., t / 9., seed + 17), .34, .62))
        out = out + (np.array(k.get('glint', (.78, .87, .90)), np.float32) - out) * (glow * k['shine'])[:, None]
    # what lies on it
    if 'rust' in flags:
        spots = firm(.44 * noise(s / 5., t / 7., seed + 101) + .30 * noise(s / 1.6, t / 2.6, seed + 102) + .30 * (1 - sky) - .45, .04)
        rust = np.array((.340, .165, .080), np.float32) * (.55 + .9 * noise(s / 1.1, t / 2.4, seed + 103))[:, None]
        out = out * (1 - .82 * spots[:, None]) + rust * (.82 * spots * np.clip(lit, .3, 1.1))[:, None]
    if 'verdigris' in flags:
        spots = firm(.42 * noise(s / 2.2, t / 13., seed + 106) + .22 * noise(s / .9, t / 3.0, seed + 107) + .62 * (1 - sky) - .50, .05)
        out = out * (1 - .75 * spots[:, None]) + np.array((.235, .420, .350), np.float32) * (.75 * spots * np.clip(lit, .3, 1.1))[:, None]
    if 'soot' in flags:
        up = ramp(P[:, 1] / max(height, 1e-3) + .5 * (noise(s / 7., t / 11., seed + 111) - .5), .30, .95)
        out *= (1 - .62 * up)[:, None]
        ink = ink * firm(1.02 - .55 * up - .35 * noise(s / 2.4, t / 5., seed + 112), .08)
    # edges: worn bright, with ink beside them that is broken off here and there
    broken = noise(s / 2.8, t / 2.8, seed + 121)
    raised, inner = edge
    if raised is not None:
        d = raised * PAPER
        much = k['edge'] * ramp(-d, -.62 - .4 * (broad - .5), -.12)
        out = out + (out * 1.35 + np.array(k.get('glint', (.70, .72, .72)), np.float32) * .30 - out) * much[:, None]
        beside = np.clip(1 - np.abs(d - .82) / (.10 + .46 * ramp(broken, .32, .80)), 0, 1) * (broken > .34)
        ink = ink * (1 - np.clip(beside * 3, 0, 1) * {'metal': .95, 'stone': .85, 'wood': .85, 'brick': .8}.get(kind, .55))
        if kind in ('stone', 'wood', 'brick'):                                                              # and knocked off
            nick = firm(noise(P[:, 0] * 9 + P[:, 2] * 7, P[:, 1] * 9, seed + 122) - .74, .05) * (d < 1.15)
            ink = ink * (1 - nick * (d > .30))
    if inner is not None:
        d = inner * PAPER
        ink = ink * firm(d - .16 - .50 * broken, .14)
    if 'moss' in flags:
        there = np.clip(N[:, 1], 0, 1) * .62 + .62 * ramp(-P[:, 1], -.95, -.05) + .34 * (1 - sky)
        there = there + .60 * (noise(s / 4., t / 4., seed + 131) - .5) + .34 * (noise(s / 1.1, t / 1.1, seed + 132) - .5)
        green = firm(there - .70, .05)
        leaf = np.array((.150, .172, .078), np.float32) * (.55 + .8 * noise(s / .9, t / .9, seed + 133))[:, None] * np.clip(.35 + lit, .3, 1.2)[:, None]
        out = out * (1 - green[:, None]) + leaf * green[:, None]
        rim = np.clip(1 - np.abs(there - .70) / .055, 0, 1)
        ink = np.minimum(np.maximum(ink, .75 * green), 1 - .95 * firm(rim - .3, .3)) * firm(1.12 - .35 * green - noise(s / .8, t / 1.1, seed + 134), .08)
    if 'blood' in flags:
        column = ramp(noise(s / 1.7, 3.7, seed + 141), .50, .80)
        long = (.05 + .75 * column * noise(s / 4.1, 1.3, seed + 142)) * column                       # it has run down from the upper edge
        run = firm((long - (part.P[:, 1].max() - P[:, 1])) * 6 + .22 * (noise(s / 1.3, t / 2.1, seed + 143) - .5), .10)
        pool = firm(noise(s / 5.5, t / 5.5, seed + 144) + .22 * noise(s / 1.4, t / 1.4, seed + 145) - .93, .04)
        red = np.maximum(run, pool)
        out = out * (1 - .88 * red[:, None]) + np.array((.360, .030, .035), np.float32) * (.88 * red * np.clip(.35 + .8 * lit, 0, 1.1))[:, None]
    if 'barnacle' in flags:
        far, own = cells(s / 2.0, t / 2.0, seed + 151)
        there = ramp(noise(s / 8., t / 8., seed + 152) + .35 * ramp(-P[:, 1], -1.2, 0.) + .25 * (1 - sky), .60, .72) * (own > .30)
        body = there * firm(far - .22, .08)
        out = out * (1 - body[:, None]) + np.array((.560, .560, .510), np.float32) * (body * np.clip(.35 + .85 * lit, .3, 1.1))[:, None]
        ink = np.where(there > .5, np.minimum(np.maximum(ink, .6 * body), firm(np.abs(far - .22) - .05, .06)) * firm(np.abs(far - .72) - .06 * (far > .5), .06), ink)
    ink = np.clip(ink, 0, 1)[:, None]
    black = np.array(crafted.INK, np.float32)
    return np.clip(out, 0, 1) * ink + black * (1 - ink)


# ---- one page for a piece ----

def packed(boxes, width, height, gap=5):
    """Places for boxes (w, h) on a page, the highest first, or None: a skyline."""
    order = np.argsort(-boxes[:, 1] * 1e4 - boxes[:, 0])
    line = [(0, 0, width)]
    out = np.zeros((len(boxes), 2), int)
    for i in order:
        w, h = boxes[i] + gap
        best = None
        for k in range(len(line)):
            x, y, left, j = line[k][0], 0, w, k
            if x + w > width:
                break
            while left > 0:
                y = max(y, line[j][1])
                left -= line[j][2]
                j += 1
            if y + h <= height and (best is None or (y + h, x) < best[:2]):
                best = (y + h, x, y)
        if best is None:
            return None
        _, x, y = best
        out[i] = x + gap // 2, y + gap // 2
        end, new = x + w, []
        for a, b, c in line:
            if a + c <= x or a >= end:
                new.append((a, b, c))
                continue
            if a < x:
                new.append((a, b, x - a))
            if a + c > end:
                new.append((end, b, a + c - end))
        line = sorted(new + [(x, y + h, w)])
    return out


def make(name):
    """(points, uv, normals, triangles, picture) of a piece, its glowing parts apart, and the middles of its flames."""
    shapes = compiled(name)
    said = re.search(r'^# dots (\d+)', open(os.path.join(HERE, name + '.sculta')).read(), re.M)
    dots = int(said[1]) if said else DOTS
    flames = [p[np.unique(f)].mean(0) for part, (p, f) in shapes.items() if part.startswith('flame') for p, f in _pieces(p, f)]
    parts = [Part(part, p, f) for part, (p, f) in shapes.items() if not part.startswith('flame')]
    height = max(p.P[:, 1].max() for p in parts)
    low = min(p.P[:, 1].min() for p in parts)
    boxes = np.concatenate([np.ceil(p.size * dots).astype(int) + 2 for p in parts])
    side = 256
    while True:
        for w, h in ((side, side), (side * 2, side)):
            places = packed(boxes, w, h) if boxes[:, 0].max() < w - 6 and boxes[:, 1].max() < h - 6 else None
            if places is not None:
                break
        if places is not None:
            break
        side *= 2
        if side > 8192:
            raise SystemExit(f'{name}: too large for a page')
    corners = np.concatenate([p.P[p.F].reshape(-1, 9) for p in parts])
    wide = 40.
    if low > -.35:                                                  # it stands on the ground, which keeps the sky from its foot
        corners = np.concatenate([corners, np.array([[-wide, low, -wide, wide, low, -wide, wide, low, wide], [-wide, low, -wide, wide, low, wide, -wide, low, wide]])])
    rays = soft.Rays(corners.astype(np.float32))
    picture = np.zeros((h * w, 3), np.float32)
    there_ = np.zeros(h * w, bool)
    made, first = [], 0
    for number, p in enumerate(parts):
        seed = (sum(map(ord, p.name)) * 7 + number * 13) % 89
        at = places[first:first + len(p.size)]
        first += len(p.size)
        page = p.st * dots + at[p.chart][:, None] + 1
        sheet = soft.Picture(w, h)
        flat = page.reshape(-1, 2)
        sheet.draw(np.column_stack([flat, np.zeros(len(flat)), np.ones(len(flat))]).astype(np.float32), np.arange(len(flat), dtype=np.int32).reshape(-1, 3))
        seen = np.flatnonzero(sheet.face.reshape(-1) >= 0)
        f, b = sheet.face.reshape(-1)[seen], sheet.bary.reshape(-1, 3)[seen][:, :, None]
        P, N, S = (p.P[p.F[f]] * b).sum(1), unit((p.N[f] * b).sum(1)), (p.st[f] * b).sum(1) * PAPER + (p.chart[f] * 7.31)[:, None]
        # the sky: for one dot in nine, and spread from there
        x, y = seen % w, seen // w
        some = np.flatnonzero((x % 3 == 0) & (y % 3 == 0))
        if len(some) < 8:
            some = np.arange(len(seen))
        value = openness(rays, P[some], N[some])
        d, i = cKDTree(np.column_stack([P[some], N[some] * .05])).query(np.column_stack([P, N * .05]), k=4, workers=2)
        share = 1 / (d + .004) ** 2
        sky = ((value[i] * share).sum(1) / share.sum(1)).astype(np.float32)
        lines = p.edges()
        edge = [cKDTree(q).query(P, distance_upper_bound=.09, workers=2)[0] if len(q) else None for q in lines]
        edge = [None if e is None else np.where(np.isfinite(e), e, 9.) for e in edge]
        picture[seen] = painted(p, P, N, S.astype(np.float32), sky, PAPER / dots, seed, height, edge)
        there_[seen] = True
        uv = np.stack([page[..., 0] / w, 1 - page[..., 1] / h], -1)
        made.append((p.P[p.F].reshape(-1, 3), uv.reshape(-1, 2), p.N.reshape(-1, 3), p.name, p.stuff['kind'] == 'ember' or 'glow' in p.flags))
    near = ndimage.distance_transform_edt(~there_.reshape(h, w), return_distances=False, return_indices=True)
    picture = (picture.reshape(h, w, 3)[near[0], near[1]].clip(0, 1) * 255 + .5).astype(np.uint8)
    return made, picture, flames


def _pieces(points, faces):
    """The loose pieces of a part."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _, label = connected_components(coo_matrix((np.ones(len(faces) * 2), (np.r_[faces[:, 0], faces[:, 1]], np.r_[faces[:, 1], faces[:, 2]])), (len(points),) * 2), directed=False)
    return [(points, faces[label[faces[:, 0]] == k]) for k in np.unique(label[faces[:, 0]])]


FLAME = 'flame'


def fresh_size(thing):
    return 'x'.join(str(v) for v in thing.meshes[0].paint.reader.image.size)


@functools.lru_cache(None)
def piece(name, line=.021):
    """A piece as a Thing: its shapes with their paint, the ink round it, and a speck called `flame` wherever one burns."""
    script = open(os.path.join(HERE, name + '.sculta'), 'rb').read()
    key = hashlib.sha256(script + repr((EDITION, DOTS, PAPER, sorted((k, sorted(v.items(), key=str)) for k, v in STUFF.items()))).encode()).hexdigest()[:16]
    file = cache(f'{name}-{key}.pickle')
    if os.path.exists(file):
        made, picture, flames = pickle.load(open(file, 'rb'))
    else:
        made, picture, flames = make(name)
        pickle.dump((made, picture, flames), open(file, 'wb'), protocol=4)
    own = crafted.Own(f'{name}-{key}', picture)
    solid, burning = Paint(own), Paint(own, glow=1.)
    meshes, body = [], []
    for points, uv, normals, part, glows in made:
        n = len(points)
        both, back = np.unique(np.round(np.column_stack([points, uv * 4, normals]), 5), axis=0, return_inverse=True)
        _, one = np.unique(back.reshape(-1), return_index=True)
        mesh = Mesh(points[one], uv[one], normals[one], back.reshape(-1, 3), burning if glows else solid, f'{name}.{part}')
        meshes.append(mesh)
        if not glows:
            body.append(mesh)
    out = Thing(meshes)
    if line:
        out = out + crafted.inked(Thing(body), line)
    speck = crafted.Own('speck', np.zeros((4, 4, 3), np.uint8))
    for x, y, z in flames:
        out.meshes.append(Mesh(np.array([[x - .01, y, z], [x + .01, y, z], [x, y + .01, z]]), np.zeros((3, 2)), None, np.array([[0, 2, 1]]), Paint(speck), FLAME))
    return out


def kindled(thing):
    """A thing without its specks, and where they were."""
    return Thing([m for m in thing.meshes if m.name != FLAME]), [m.points.mean(0) for m in thing.meshes if m.name == FLAME]


if __name__ == '__main__':
    import view
    from PIL import Image
    out, names = sys.argv[1], sys.argv[2:]
    columns = int(names.pop(0)) if names[0].isdigit() else min(4, len(names))
    pictures = []
    for name in names:                      # name@30: turned by 30 degrees
        name, _, turned = name.partition('@')
        t = kindled(piece(name))[0].grounded().turn(float(turned or 0))
        low, high = t.box
        wide, tall = int((high[0] - low[0]) * 100 + 60), int((high[1] - low[1]) * 100 + 70)
        pictures.append(view.shot(t, wide, tall, floor=30, strict=True, ruler=False, full=True))
        print(name, ' x '.join(f'{v:.2f}' for v in high - low), sum(len(m.faces) for m in t.meshes), 'triangles', fresh_size(t))
    w, h = max(p.width for p in pictures), max(p.height for p in pictures)
    sheet = Image.new('RGB', (columns * (w + 6), -(-len(pictures) // columns) * (h + 6)), (92, 96, 104))
    for i, p in enumerate(pictures):
        sheet.paste(p, (i % columns * (w + 6) + (w - p.width) // 2, i // columns * (h + 6) + h - p.height))
    sheet.save(out)
    print(sheet.size)
