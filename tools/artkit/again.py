"""Paints a baked place again, sharp: DD2's own paint under the light that was baked, without the grain of the old bake.

    python again.py <packs> <traces> <out> <pack> [file.gltf …]

Shapes, names and the order of triangles stay as they are (the pack "floors" counts on them); paint coordinates and pictures
are new. What origins.py traced back to DD2's models gets DD2's paint times the old light, fitted from many texels at once.
What it could not trace keeps the old paint, freed of grain and doubled by a small network (finer.py), with its edges inked.
"""
import hashlib
import json
import os
import pickle
import sys
import time

import cv2
import numpy as np
import xatlas
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

import fresh
import masonry
import origins
import soft
from fresh import linear, shown
from place import Place

FOCAL, EYE, WIDE, ROWS, HORIZON = 2300., (0., 4.5, -23.), 1920, 720, 230.
REST, PASSING = 1.75, 1.15              # texels to a pixel of a 1920 wide picture, where the party stops and where it only walks by


def on_screen(p, x=0.):
    """World points to pixels of the 1920 x 720 picture, and how far away they are."""
    z = p[..., 2] - EYE[2]
    f = FOCAL / np.maximum(z, .05)
    return np.stack([(p[..., 0] - x) * f + WIDE / 2, (EYE[1] - p[..., 1]) * f + HORIZON], -1), z


def eyes(file, pack=''):
    """Where the camera stands: (x, texels to a pixel)."""
    if pack == 'gates':         # 9.7 or 12.4 before the gate, 10.2 or 7 behind it, and all the way through
        return [(side * x, REST if x in (9.7, 12.4, 10.2, 7.) else PASSING) for side in (-1, 1)
                for x in (13.6, 12.4, 11., 10.2, 9.7, 9., 8., 7., 6., 5.2, 4.4, 3.6, 2.8, 2., 1.2, .4)]
    if file.startswith('hall'):
        return [(x, REST) for x in np.arange(-14.5, 14.6, .5)]
    if file.startswith('room'):
        return [(x, REST) for x in np.arange(-1.25, 1.3, .25)] + [(x, PASSING) for x in np.arange(-11, 11.1, .5) if abs(x) > 1.3]
    return [(x, REST) for x in np.arange(-2, 2.1, .25)]


def groups(faces, *also):
    """Islands of triangles with common corners (by number), further apart where `also` differs."""
    n = faces.max() + 1
    edges = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]]])
    _, label = connected_components(coo_matrix((np.ones(len(edges)), (edges[:, 0], edges[:, 1])), (n, n)), False)
    key = label[faces[:, 0]].astype(np.int64)
    for a in also:
        key = key * (int(a.max()) + 2) + a + 1
    return np.unique(key, return_inverse=True)[1].reshape(-1)


def roots(m):
    """The square roots of symmetric 2 x 2 matrices."""
    value, axis = np.linalg.eigh(m)
    return np.einsum('nij,nj,nkj->nik', axis, np.sqrt(np.maximum(value, 0)), axis)


class Tiles:
    """A paint in twice its size, of which only the pieces in use are kept."""

    def __init__(self, index, dots, shape, tile):
        self.index, self.dots, self.shape, self.tile = index, dots, shape, tile
        self.nbytes = dots.nbytes

    def sample(self, u, v):
        h, w = self.shape[:2]
        x, y = np.clip((u % 1.) * w, 0, w - 1e-3), np.clip(((1 - v) % 1.) * h, 0, h - 1e-3)
        i, j = (x // self.tile).astype(int), (y // self.tile).astype(int)
        n = np.maximum(self.index[j, i], 0)
        x, y = (x - i * self.tile) * 2 + .5, (y - j * self.tile) * 2 + .5       # dots of the piece, its rim included
        a, b = np.clip(np.floor(x).astype(int), 0, 2 * self.tile), np.clip(np.floor(y).astype(int), 0, 2 * self.tile)
        fx, fy = (x - a)[:, None].astype(np.float32), (y - b)[:, None].astype(np.float32)
        d = self.dots
        return (d[n, b, a] * (1 - fx) + d[n, b, a + 1] * fx) * (1 - fy) + (d[n, b + 1, a] * (1 - fx) + d[n, b + 1, a + 1] * fx) * fy


class Again:
    def __init__(self, packs, traces, pack, file, models, finest=None, say=print):
        self.pack, self.file, self.say, self.models, self.larger = pack, file, say, models, finest or {}
        self.place = Place(packs, pack, file)
        self.points, self.faces, self.uv, self.part = origins.solids(self.place)
        with open(f'{traces}/{pack}-{file[:-5]}.pkl', 'rb') as f:
            self.trace = pickle.load(f)
        self.corner = self.points[self.faces]
        parts = self.place.parts
        self.cut = np.array(['cut' in p.name.split('.') for p in parts])[self.part]
        w, h = self.place.paint(parts[self.part[0]].image).shape[1::-1]
        self.old = self.uv[self.faces] * [w, h]             # corners in texels of the old picture, rows from the top
        self.replaced, self.calmed, self.finer = self._floors(packs), {}, False
        self._fronts()

    def _fronts(self):
        """The plain house fronts that get a wall of our own (masonry.py): DD2 paints them for a road far away."""
        self.front, self.walls, self.painting = np.full(len(self.faces), -1), masonry.FRONTS.get((self.pack, self.file), ()), False
        way = np.cross(self.corner[:, 1] - self.corner[:, 0], self.corner[:, 2] - self.corner[:, 0])
        flat = np.abs(way[:, 2]) > .985 * np.linalg.norm(way, axis=1)       # some stand a little askew
        for k, one in enumerate(self.walls):
            of = np.array([m.prefab == one.prefab for m in self.models])[self.trace['model']] & (self.trace['model'] >= 0)
            x, z = self.corner[:, :, 0], self.corner[:, :, 2].mean(1)
            self.front[of & flat & (np.abs(z - one.z) < .04) & (x.min(1) > one.left - .3) & (x.max(1) < one.right + .3)] = k
        self.wall_steps, self.wall_light = {}, {}

    def _wall_lit(self, f, bary):
        """The old light on our own walls, and the haze before them. It is smooth: what was drawn on the old front must not show
        through, and where the front was all ink nothing is known, so the light goes on from what lies beside."""
        out = np.zeros((len(f), 9), np.float32)
        for k in np.unique(self.front[f]):
            one, mine, cells = self.walls[k], np.flatnonzero(self.front[f] == k), 4
            if k not in self.wall_light:
                c = self.cells
                c = c[(np.abs(c[:, 3] - one.z) < one.askew) & (np.abs(c[:, 6]) > .9) & (c[:, 1] > one.left) & (c[:, 1] < one.right) & (c[:, 2] < one.top)]
                haze = np.minimum(self.haze(np.array([[(one.left + one.right) / 2, 3., one.z]]))[0], np.quantile(c[:, 10:13] / c[:, :1], .02, axis=0))
                c = c[c[:, 7:10].mean(1) > .02 * c[:, 0]]
                size = int(one.top * cells) + 1, int((one.right - one.left) * cells) + 1
                sums = np.zeros((*size, 6), np.float32)
                np.add.at(sums, ((c[:, 2] * cells).astype(int), ((c[:, 1] - one.left) * cells).astype(int)),
                          np.column_stack([c[:, 7:10], np.maximum(c[:, 10:13] - c[:, :1] * haze, 0)]))
                near, far = (cv2.GaussianBlur(sums, (0, 0), wide * cells, borderType=cv2.BORDER_REPLICATE) for wide in (.75, 3.5))
                both = near + far * .02
                self.wall_light[k] = both[..., 3:] / np.maximum(both[..., :3], 1e-9), haze
            light, haze = self.wall_light[k]
            q = (self.corner[f[mine]] * bary[mine][:, :, None]).sum(1)
            x, y = ((q[:, 0] - one.left) * cells - .5).astype(np.float32), (q[:, 1] * cells - .5).astype(np.float32)
            for top in range(0, len(mine), 32000):          # cv2 takes no longer rows
                part = slice(top, top + 32000)
                out[mine[part], :3] = cv2.remap(light, x[None, part], y[None, part], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)[0]
            out[mine, 3:6], out[mine, 6:] = haze, 9.
        return out

    def _wall(self, f, bary, out):
        """Our own walls, where one of these triangles is part of such a front."""
        for k in np.unique(self.front[f]):
            if k < 0:
                continue
            one, mine = self.walls[k], np.flatnonzero(self.front[f] == k)
            if k not in self.wall_steps:
                steps = [one.picture()]
                while min(steps[-1].shape[:2]) > 64:
                    steps.append(cv2.resize(steps[-1], (steps[-1].shape[1] // 2, steps[-1].shape[0] // 2), interpolation=cv2.INTER_AREA))
                self.wall_steps[k] = steps
            steps = self.wall_steps[k]
            q = (self.corner[f[mine]] * bary[mine][:, :, None]).sum(1)
            u, v = (q[:, 0] - one.left) / (one.right - one.left), np.clip(q[:, 1] / one.top, 0, .9995)
            level = np.clip(np.floor(np.log2(np.maximum(256 * self.reach[f[mine]] / 1.25, 1))), 0, len(steps) - 1).astype(int)
            for n in np.unique(level):
                here = level == n
                out[mine[here], :3] = linear(soft.sample(steps[n], np.clip(u[here], 0, .9995), v[here])[:, :3] / 255)
                out[mine[here], 3] = 1

    def _floors(self, packs):
        """The triangles a floor drawn anew takes the place of: they need no paint."""
        out = np.zeros(len(self.faces), bool)
        try:
            from pack import Pack
            floors = json.loads(Pack(f'{packs}/floors').read('floors.json'))['floors']
        except Exception:  # noqa: BLE001  no pack of floors
            return out
        one = floors.get(f'{self.pack}-{self.file[:-5]}')
        if one:
            first = np.cumsum([0] + [int((self.part == i).sum()) for i in range(len(self.place.parts))])
            names = [p.name for p in self.place.parts]
            for name, runs in one['without'].items():
                at = first[names.index(name)]
                for start, count in runs:
                    out[at + start:at + start + count] = True
        return out

    # ---- what the camera sees ----

    def look(self):
        """For every triangle: how many pixels show it, and how its paint is stretched over the screen where it is largest."""
        n = len(self.faces)
        self.pixels = np.zeros(n)
        self.metric = np.zeros((n, 2, 2))
        most = np.zeros(n)
        whole = np.flatnonzero(~self.cut & ~self.replaced)
        clear = np.flatnonzero(self.cut)
        d = np.stack([self.old[:, 1] - self.old[:, 0], self.old[:, 2] - self.old[:, 0]], 2)
        det = np.linalg.det(d)
        good = np.abs(det) > 1e-9
        inverse = np.zeros_like(d)
        inverse[good] = np.linalg.inv(d[good])
        flat = self.corner.reshape(-1, 3)
        index = np.arange(len(flat)).reshape(-1, 3)
        for x, fine in eyes(self.file, self.pack):
            s, z = on_screen(flat, x)
            v = np.column_stack([s, z, 1 / np.where(z > .3, z, -1.)])
            picture = soft.Picture(WIDE, ROWS)
            picture.draw(v, index[whole])
            count = np.bincount(picture.face.reshape(-1) + 1, minlength=len(whole) + 1)[1:]
            now = np.zeros(n)
            now[whole] = count
            if len(clear):
                picture.draw(v, index[clear])
                f = picture.face[picture.face >= len(whole)] - len(whole)
                now[clear] = np.bincount(f, minlength=len(clear))
            here = np.flatnonzero((now > 0) & good & (z.reshape(-1, 3).min(1) > .3))
            q = s.reshape(-1, 3, 2)[here]
            j = np.stack([q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]], 2) @ inverse[here]
            g = np.einsum('nki,nkj->nij', j, j) * fine ** 2
            # what passes right before the lens is a dark blur: it needs no more than what stands ten steps away
            g *= np.minimum(1, z.reshape(-1, 3)[here].min(1) / 12.)[:, None, None] ** 2
            size = np.trace(g, axis1=1, axis2=2)
            more = size > most[here]
            self.metric[here[more]], most[here[more]] = g[more], size[more]
            self.pixels += now
        # small neighbours of what is seen, so that no pinhole opens where one was missed
        seen = self.pixels > 0
        _, same = np.unique(np.round(self.points / 1e-3), axis=0, return_inverse=True)
        f = same.reshape(-1)[self.faces]
        touched = np.isin(f, np.unique(f[seen])).sum(1) >= 2
        rim = touched & ~seen & ~self.replaced & good
        self.metric[rim] = 0
        self.seen = seen | rim
        return self

    # ---- islands ----

    def doubted(self, sure=24, least=.45):
        """Placements whose paint does not look like what was baked there: they fit by chance. Far away the haze hides the paint,
        so there only those of a few triangles are asked."""
        count = np.bincount(self.known[self.known >= 0], minlength=len(self.trace['placed']))
        out, dice = [], np.random.default_rng(1)
        _, same = np.unique(np.round(self.points / 1e-3), axis=0, return_inverse=True)
        shape = groups(same.reshape(-1)[self.faces])
        whole = np.bincount(shape)
        away = np.bincount(self.known[self.known >= 0], self.corner[self.known >= 0].mean(1)[:, 2], len(count)) / np.maximum(count, 1)
        for k in np.flatnonzero((count < sure) | (away < 16)):
            mine = np.flatnonzero(self.known == k)
            if not len(mine):
                continue
            if len(mine) < sure and len(mine) < .6 * whole[np.unique(shape[mine])].sum():     # a few triangles of something larger
                out.append(k)
                continue
            size = np.linalg.norm(np.cross(self.corner[mine, 1] - self.corner[mine, 0], self.corner[mine, 2] - self.corner[mine, 0]), axis=1) + 1e-9
            f, w = dice.choice(mine, 1200, p=size / size.sum()), dice.dirichlet((1, 1, 1), 1200).astype(np.float32)
            m = self.models[self.trace['model'][mine[0]]]
            sx, sy, ox, oy = m.paint[3]
            uv = (self.trace['uv'][f] * w[:, :, None]).sum(1)
            theirs = linear(soft.sample(np.asarray(_small(m)), uv[:, 0] * sx + ox, uv[:, 1] * sy + oy)[:, :3] / 255).mean(1)
            ours = self.before(f, w).mean(1)
            if theirs.std() < 1e-3 or ours.std() < 1e-5:
                alike = 0.
            else:
                alike = max(np.corrcoef(theirs, ours)[0, 1], np.corrcoef(np.log(theirs + .003), np.log(ours + .003))[0, 1])
            if alike < (least if len(mine) < sure else .35):
                out.append(k)
                if self.say and len(mine) >= sure:
                    self.say(f'  {m.prefab} / {m.name} fits {len(mine)} triangles near {self.corner[mine].mean((0, 1)).round(1)} by chance ({alike:.2f})')
        return out

    def split(self, trust=20):
        """Islands of the old paint, one for every model they came from, and how large each should be painted now."""
        self.known = self.trace['placement'].copy()
        self.known[self.trace['model'] < 0] = -1
        self.known[np.isin(self.known, self.doubted()) & (self.front < 0)] = -1
        self.known[self.replaced] = -1
        self.island = groups(self.faces, self.part, self.known, np.where(self.seen, 0, 1))
        count = self.island.max() + 1
        e, g = self.old[:, 1] - self.old[:, 0], self.old[:, 2] - self.old[:, 0]
        self.area = np.abs(e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]) / 2

        def mean(m, weight, power=2):
            total = np.bincount(self.island, weight, count)
            m = m if power == 1 else m @ m
            out = np.stack([np.bincount(self.island, weight * m[:, i, j], count) for i in (0, 1) for j in (0, 1)], 1)
            out = (out / np.maximum(total, 1e-12)[:, None]).reshape(-1, 2, 2)
            out = (out + out.transpose(0, 2, 1)) / 2
            return out if power == 1 else roots(out)
        weight = self.area * (np.trace(self.metric, axis1=1, axis2=2) > 0) + 1e-9
        want = mean(self.metric, weight)
        # never finer than DD2's paint is, nor than three texels for one of the old bake where nothing better is known
        model, paint = self.trace['model'], np.zeros((len(self.faces), 2, 2))
        k = np.flatnonzero(self.known >= 0)
        d = np.stack([e[k], g[k]], 2)
        ok = np.abs(np.linalg.det(d)) > 1e-9
        k, d = k[ok], np.linalg.inv(d[ok])
        size = np.array([self.paint_size(m, finer=True) for m in range(len(self.models))])[model[k]]
        q = self.trace['uv'][k] * size[:, None]
        own = self.front[k] >= 0
        q[own] = self.corner[k[own]][:, :, :2] * 128        # may be laid on in twice that
        j = np.stack([q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]], 2) @ d
        paint[k] = np.einsum('nki,nkj->nij', j, j)
        native = mean(paint, self.area + 1e-9, 1)
        traced = np.bincount(self.island, self.known >= 0, count) > 0
        native[~traced] = np.eye(2) * 9.
        self.finest = np.where(traced, 2., 1.)
        self.scale = np.zeros((count, 2, 2))
        n = native + np.eye(2) * 1e-6
        back = np.linalg.inv(roots(n))
        value, axis = np.linalg.eigh(back @ want @ back)
        self.stretched = np.sqrt(np.maximum(value[:, 1], 0))        # over one: the paint itself is too coarse for the screen
        value = np.minimum(value, self.finest[:, None] ** 2)
        half = roots(n) @ axis
        self.scale = roots(np.einsum('nij,nj,nkj->nik', half, value, half))
        # what DD2 colours from one point of its paint shows only light: a quarter of the size will do
        flat = traced & (self.stretched > 8)
        self.scale[flat] = roots(want[flat]) * .25
        self.traced = traced
        self.count = count
        return self

    # ---- new pages ----

    def layout(self, page=4096, padding=3, most=3):
        """Gives every island its place on the new pages. A part of the place keeps to one page."""
        need = np.abs(np.linalg.det(self.scale))[self.island] * self.area
        see_through = np.array(['cut' in p.name.split('.') for p in self.place.parts])
        middle = np.stack([np.bincount(self.island, self.old.mean(1)[:, k], self.count) for k in (0, 1)], 1)
        middle /= np.maximum(np.bincount(self.island, minlength=self.count), 1)[:, None]
        flat = np.einsum('nij,nkj->nki', self.scale[self.island], self.old - middle[self.island][:, None])
        # an island lies along its longest side: that packs best
        self.flat = flat
        shown_ = self.seen
        parts = [i for i in np.unique(self.part) if shown_[self.part == i].any()]
        weight = {i: need[(self.part == i) & shown_].sum() for i in parts}
        cuts, parts = [i for i in parts if see_through[i]], [i for i in parts if not see_through[i]]
        for count in range(1, most + 1):
            pages = [[] for _ in range(count)]
            for i in sorted(parts, key=lambda i: -weight[i]):
                min(pages, key=lambda p: sum(weight[k] for k in p)).append(i)
            sizes = [sum(weight[k] for k in p) for p in pages]
            factor = min(1., np.sqrt(.76 * page * page / max(sizes)))
            if factor > .97 or count == most:
                break
        # what has holes goes on a page of its own, as small as it can be
        self.clear = [False] * len(pages) + [True] * bool(cuts)
        self.width = [page] * len(pages)
        if cuts:
            pages.append(cuts)
            self.width.append(next(w for w in (512, 1024, 2048, 4096) if w == 4096 or sum(weight[i] for i in cuts) < .6 * w * w))
        self.pages, self.page_of, self.new = pages, {i: k for k, p in enumerate(pages) for i in p}, np.zeros_like(self.old)
        self.height = []
        for k, p in enumerate(pages):
            mine = np.flatnonzero(np.isin(self.part, p) & shown_)
            size, page = 1. if self.clear[k] else factor, self.width[k]
            for attempt in range(30):
                atlas = xatlas.Atlas()
                corners = (flat[mine] * size).astype(np.float32)
                number = np.unique(self.island[mine], return_inverse=True)[1]
                atlas.add_uv_mesh(corners.reshape(-1, 2), np.arange(len(mine) * 3, dtype=np.uint32).reshape(-1, 3),
                                  number.astype(np.uint32).reshape(-1, 1))
                how = xatlas.PackOptions()
                how.padding, how.bilinear, how.texels_per_unit, how.resolution = padding, True, 1., page
                how.rotate_charts, how.blockAlign, how.bruteForce = True, False, False
                chart = xatlas.ChartOptions()
                chart.use_input_mesh_uvs = True
                atlas.generate(chart, how)
                if atlas.atlas_count <= 1 and max(atlas.width, atlas.height) <= page:
                    break
                size *= .97 if atlas.atlas_count <= 2 else .9
            back, index, uv = atlas[0]
            out = np.zeros((len(mine) * 3, 2))
            out[back] = uv * [atlas.width, atlas.height]
            # a corner two triangles share may have been kept once: every corner finds its own
            place = np.asarray(uv * [atlas.width, atlas.height])[index.reshape(-1)]
            out[np.arange(len(mine) * 3)] = place
            self.new[mine] = out.reshape(-1, 3, 2)
            self.height.append(min(4096, int(np.ceil(self.new[mine][..., 1].max() / 64 + .1) * 64)))
            if self.say:
                self.say(f'  page {k}: {len(mine)} triangles, {number.max() + 1} islands, size x{size:.2f}, {page} x {self.height[-1]}, '
                         f'{atlas.get_utilization(0):.0%} used')
        return self

    # ---- the old light ----

    def sources(self):
        """Reads DD2's paints this place needs, each no larger than it will be looked at, and only the piece that is used."""
        sheets = {}
        self.sheet = np.array([sheets.setdefault((t.name, t.path_id), len(sheets)) for t in map(self.reader, self.models)])
        f = np.flatnonzero((self.known >= 0) & self.seen)
        model = self.trace['model'][f]
        ratio = np.sqrt(self.area / np.maximum(self.new_area(), 1e-6))       # old texels to a new one
        native = self.native_density()
        self.fine = np.minimum(native, native * ratio)
        self.native, self.ratio = native, ratio
        level = self._level(self.fine[f])
        coarse = native[f] * ratio[f] < .85         # fewer dots of paint than of the page: doubled first
        self.sheets = {}
        for k in np.unique(self.sheet[model]):
            mine = self.sheet[model] == k
            m = self.models[model[mine][0]]
            t = np.asarray(self.reader(m).read().image.convert('RGBA'))
            sx, sy, ox, oy = m.paint[3]
            uv = self.trace['uv'][f[mine]].reshape(-1, 2) * [sx, sy] + [ox, oy]
            first = int(level[mine].min())
            steps, h, w = {}, t.shape[0], t.shape[1]
            x0, x1, y0, y1 = 0, w, 0, h
            if uv.min() >= 0 and uv.max() <= 1:         # a piece of it: with a rim, on a grid the halvings share
                x0, x1 = int(uv[:, 0].min() * w) // 128 * 128, min(w, -(-int(uv[:, 0].max() * w + 2) // 128) * 128)
                y0, y1 = int((1 - uv[:, 1].max()) * h) // 128 * 128, min(h, -(-int((1 - uv[:, 1].min()) * h + 2) // 128) * 128)
            t = t[y0:y1, x0:x1].copy()              # not a view, or the whole paint stays in memory
            for n in range(0, 8):
                if n >= first:
                    steps[n] = t
                if min(t.shape[:2]) < 8:
                    break
                t = cv2.resize(t, (t.shape[1] // 2, t.shape[0] // 2), interpolation=cv2.INTER_AREA)
            few = mine & coarse
            if few.any():
                flat = (self.trace['uv'][f[few]] * [sx, sy] + [ox, oy]) % 1.
                steps[-1] = self._doubled(m, steps[0], (x0, y0), flat, (w, h))
            self.sheets[k] = steps, (x0 / w, (h - y1) / h, w / (x1 - x0), h / (y1 - y0))
        global _finer
        _finer = None                               # the network holds more than a gigabyte
        return self

    @staticmethod
    def _level(density):
        return np.clip(np.floor(np.log2(np.maximum(density / 1.25, 1))), 0, 7).astype(int) - (density < .85)

    def _doubled(self, m, t, corner, uv, size, tile=256):
        """A paint in twice its size where these triangles use it, by finer.py; done tiles are kept in $KIT_CACHE."""
        global _finer
        reader = self.reader(m)
        folder = os.path.join(os.environ.get('KIT_CACHE', '/tmp'), 'finer')
        os.makedirs(folder, exist_ok=True)
        x = np.clip(np.stack([uv[..., 0].min(1) * size[0], uv[..., 0].max(1) * size[0]], 1) - corner[0], 0, t.shape[1] - 1).astype(int) // tile
        y = np.clip(np.stack([(1 - uv[..., 1].max(1)) * size[1], (1 - uv[..., 1].min(1)) * size[1]], 1) - corner[1], 0, t.shape[0] - 1).astype(int) // tile
        wanted = sorted({(i, j) for a, b in zip(x, y) for i in range(a[0], a[1] + 1) for j in range(b[0], b[1] + 1)})
        edge = 16
        size = 2 * tile + 2                                         # with a rim of one, to sample between its dots
        out = Tiles(np.full((t.shape[0] // tile + 1, t.shape[1] // tile + 1), -1), np.zeros((len(wanted), size, size, 4), np.uint8), t.shape, tile)
        for number, (i, j) in enumerate(wanted):
            left, top = i * tile + corner[0], j * tile + corner[1]
            name = f'{folder}/{reader.name}-{reader.path_id & 0xffffffffffff:x}-{left}-{top}.png'
            wide, tall = min(tile, t.shape[1] - i * tile), min(tile, t.shape[0] - j * tile)
            here = slice(max(0, j * tile - edge), j * tile + tall + edge), slice(max(0, i * tile - edge), i * tile + wide + edge)
            rim = (max(0, edge - j * tile), max(0, j * tile + tall + edge - t.shape[0])), (max(0, edge - i * tile), max(0, i * tile + wide + edge - t.shape[1]))
            big = np.pad(t[here], (*rim, (0, 0)), 'edge')
            done = cv2.imread(name) if os.path.exists(name) else None
            if done is None or done.shape[:2] != (2 * tall + 2, 2 * wide + 2):
                if _finer is None:
                    import finer
                    _finer = finer.Finer('cugan', threads=2)
                done = _finer.double(np.ascontiguousarray(big[..., :3]), tile=512)[2 * edge - 1:2 * (edge + tall) + 1, 2 * edge - 1:2 * (edge + wide) + 1, ::-1]
                cv2.imwrite(name, done)
            alpha = cv2.resize(big[..., 3], None, fx=2, fy=2, interpolation=cv2.INTER_CUBIC)
            out.dots[number, :2 * tall + 2, :2 * wide + 2, :3] = done[..., ::-1]
            out.dots[number, :2 * tall + 2, :2 * wide + 2, 3] = alpha[2 * edge - 1:2 * (edge + tall) + 1, 2 * edge - 1:2 * (edge + wide) + 1]
            out.index[j, i] = number
        self.doubled = getattr(self, 'doubled', 0) + len(wanted)
        return out

    def dd2(self, f, bary, density):
        """DD2's paint (linear, with its alpha) at points of traced triangles; density: its texels to one of ours."""
        out = np.zeros((len(f), 4), np.float32)
        model = self.trace['model'][f]
        key = self.sheet[model] * 16 + self._level(density) + 1
        order = np.argsort(key, kind='stable')
        for mine in np.split(order, np.flatnonzero(np.diff(key[order])) + 1) if len(order) else []:
            k = key[mine[0]]
            steps, (x0, y0, wide, tall) = self.sheets[k // 16]
            t = steps[min(max(k % 16 - 1, min(steps)), max(steps))]
            sx, sy, ox, oy = self.models[model[mine[0]]].paint[3]
            uv = (self.trace['uv'][f[mine]] * bary[mine][:, :, None]).sum(1)
            u, v = (uv[:, 0] * sx + ox - x0) * wide, (uv[:, 1] * sy + oy - y0) * tall
            c = (t.sample(u, v) if isinstance(t, Tiles) else soft.sample(t, u, v)) / 255
            out[mine, :3], out[mine, 3] = linear(c[:, :3]), c[:, 3]
        if self.painting:
            self._wall(f, bary, out)
        return out

    def light(self, cell=3):
        """Looks at every old texel of what could be traced: what DD2's paint is there, and what the bake made of it."""
        native = self.native
        e = np.cross(self.corner[:, 1] - self.corner[:, 0], self.corner[:, 2] - self.corner[:, 0])
        self.normal = e / np.maximum(np.linalg.norm(e, axis=1, keepdims=True), 1e-12)
        traced = np.flatnonzero((self.known >= 0) & self.seen)
        cells, ink, picture = [], [], None
        for image in {self.place.parts[i].image for i in np.unique(self.part[traced])}:
            old = self.place.paint(image)
            h, w = old.shape[:2]
            ours = np.array([p.image == image for p in self.place.parts])[self.part[traced]]
            mine = traced[ours]
            v = self.old[mine].reshape(-1, 2)
            picture = picture.clear() if picture is not None and picture.width == w and picture.height == h else soft.Picture(w, h)
            picture.draw(np.column_stack([v, np.zeros(len(v)), np.ones(len(v))]), np.arange(len(v)).reshape(-1, 3))
            for top in range(0, h, cell * 64):
                rows = slice(top, min(h, top + cell * 64))
                y, x = np.nonzero(picture.face[rows] >= 0)
                if not len(y):
                    continue
                y += top
                f, bary = mine[picture.face[y, x]], picture.bary[y, x]
                p = self.dd2(f, bary, native[f])
                full = ~self.cut[f] | ((p[:, 3] > .9) & (old[y, x, 3] > 230))
                y, x, f, bary, p = y[full], x[full], f[full], bary[full], p[full, :3]
                if not len(y):
                    continue
                b = linear(old[y, x, :3] / 255.)
                q = (self.corner[f] * bary[:, :, None]).sum(1).astype(np.float32)
                key = (self.island[f].astype(np.int64) << 26) | ((y // cell) << 13) | (x // cell)
                _, at, count = np.unique(key, return_inverse=True, return_counts=True)
                n = len(count)
                total = lambda a: np.bincount(at, a, n)  # noqa: E731
                cells.append(np.column_stack([count, *(total(q[:, k]) / count for k in range(3)),
                                              *(total(self.normal[f, k]) / count for k in range(3)),
                                              *(total(a[:, k]) for a in (p, b) for k in range(3)),
                                              total(p.mean(1) ** 2), total(p.mean(1) * b.mean(1)), total(b.mean(1) ** 2),
                                              *_most(at, n, b).T]).astype(np.float32))
                dark = np.flatnonzero(p.max(1) < .0015)
                if len(dark):
                    dark = dark[::max(1, len(dark) // 20000)]
                    ink.append(np.column_stack([q[dark, 2], q[dark, 1], b[dark]]))
        self.cells = np.concatenate(cells)
        self.ink = np.concatenate(ink) if ink else np.zeros((0, 5))
        self._haze()
        return self.fit()

    def native_density(self):
        """For every traced triangle how many texels of DD2's paint lie on one of the old bake."""
        out = np.ones(len(self.faces))
        k = np.flatnonzero(self.known >= 0)
        size = np.array([self.paint_size(m) for m in range(len(self.models))])[self.trace['model'][k]]
        q = self.trace['uv'][k] * size[:, None]
        e, g = q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]
        out[k] = np.sqrt(np.abs(e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]) / 2 / np.maximum(self.area[k], 1e-6))
        return out

    def _haze(self, dz=3., dy=1.5):
        """What the bake added everywhere: its haze, seen where DD2's paint is black."""
        z, y = np.arange(-9, 90, dz), np.arange(-12, 24, dy)
        value, weight = np.zeros((len(z), len(y), 3)), np.zeros((len(z), len(y)))
        i = np.clip(np.round((self.ink[:, 0] - z[0]) / dz).astype(int), 0, len(z) - 1)
        j = np.clip(np.round((self.ink[:, 1] - y[0]) / dy).astype(int), 0, len(y) - 1)
        key = i * len(y) + j
        order = np.argsort(key, kind='stable')
        for part in np.split(order, np.flatnonzero(np.diff(key[order])) + 1) if len(order) else []:
            if len(part) >= 40:
                a, b = i[part[0]], j[part[0]]
                value[a, b] = np.percentile(self.ink[part, 2:], 30, axis=0)
                weight[a, b] = min(len(part), 2000)
        out, whole = np.zeros_like(value), np.zeros_like(weight)
        for wide, share in ((.7, 1.), (2., 1e-3), (8., 1e-6)):
            g = ndimage.gaussian_filter(weight, wide) * share
            whole += g
            out += np.stack([ndimage.gaussian_filter(value[..., k] * weight, wide) for k in range(3)], -1) * share
        self.haze_map = (z[0], dz, y[0], dy, out / np.maximum(whole, 1e-20)[..., None])

    def haze(self, q):
        z0, dz, y0, dy, value = self.haze_map
        at = [np.clip((q[:, 2] - z0) / dz, 0, value.shape[0] - 1), np.clip((q[:, 1] - y0) / dy, 0, value.shape[1] - 1)]
        return np.stack([ndimage.map_coordinates(value[..., k], at, order=1) for k in range(3)], 1).astype(np.float32)

    def _warp(self, q, n, facing=9.):
        """Points and normals so that one step is about one pixel of the screen, whatever the distance."""
        z = q[:, 2] - EYE[2]
        f = FOCAL / np.maximum(z, .3)
        n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        return np.column_stack([q[:, 0] * f, q[:, 1] * f, np.log(np.maximum(z, .3)) * FOCAL, n * facing]).astype(np.float32)

    def fit(self):
        """The light on every cell of old texels, and what light on DD2's paint does not explain there."""
        c = self.cells
        self.tree = cKDTree(self._warp(c[:, 1:4], c[:, 4:7]))
        self.rest = None
        light = self.gather(c[:, 1:4], c[:, 4:7])
        n = c[:, :1]
        self.rest = c[:, 10:13] / n - light[:, :3] * c[:, 7:10] / n - light[:, 3:6]
        # how much single texels stray from it: the grain of the old bake
        a, b = light[:, :3].mean(1), light[:, 3:6].mean(1)
        pp, po, oo, p, o, n = c[:, 13], c[:, 14], c[:, 15], c[:, 7:10].mean(1), c[:, 10:13].mean(1), c[:, 0]
        stray = np.maximum(oo - 2 * a * po - 2 * b * o + a * a * pp + 2 * a * b * p + n * b * b, 0) / n
        self.grain = (stray / n).astype(np.float32)
        return self

    def gather(self, q, n, near=3., many=24):
        """At points q with normals n: how many times brighter than its paint the old bake was around them, and what else it added
        (haze, glow; in the second round also the sharper things the light alone does not explain)."""
        c, here = self.cells, self._warp(q, n)
        out = np.zeros((len(q), 9), np.float32)
        haze = self.haze(q)
        for i in range(0, len(q), 60000):
            part = slice(i, i + 60000)
            far, at = self.tree.query(here[part], k=many, workers=2)
            wide = np.maximum(near, far[:, 9] * .8)[:, None]        # as wide as it must be to hold a dozen cells
            w = np.exp(-.5 * (far / wide) ** 2).astype(np.float32)
            s = np.einsum('ij,ijk->ik', w, c[at][:, :, [0, *range(7, 13)]])
            # the haze is never brighter than the darkest spot around
            near_ = c[at]
            h = np.minimum(haze[part], (near_[:, :, 10:13] / near_[:, :, :1]).min(1))
            out[part, :3] = np.maximum(s[:, 4:7] - s[:, :1] * h, 0) / (s[:, 1:4] + 1e-3 * s[:, :1])
            out[part, 3:6] = h
            out[part, 6:] = near_[:, :9, 16:19].max(1)
            if self.rest is not None:
                w = np.exp(-.5 * (far / np.maximum(1.5, far[:, 2] * .8)[:, None]) ** 2) * c[at][:, :, 0]
                w /= w.sum(1, keepdims=True)
                r = np.einsum('ij,ijk->ik', w, self.rest[at])
                doubt = (w * w * self.grain[at]).sum(1)
                sure = np.maximum(0, 1 - 4 * doubt / np.maximum((r.mean(1) ** 2 + (r * r).mean(1)) / 2, 1e-12))
                out[part, 3:6] += r * sure[:, None]
        return out

    # ---- ink for what no paint of DD2's was found for ----

    def edges(self, sharp=24., seed=7):
        """Where the ink goes on stones, planks and other shapes of the first baker's own: along their edges, with cracks from there."""
        mine = np.flatnonzero((self.known < 0) & self.seen & ~self.cut)
        self.region = np.full(len(self.faces), -1)
        if not len(mine):
            self.inks = None
            return self
        t = self.corner[mine]
        _, same = np.unique(np.round(t.reshape(-1, 3) / 1e-3), axis=0, return_inverse=True)
        f = same.reshape(-1, 3)
        whole = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1) / 2
        n = f.max() + 1
        a, b = f.reshape(-1), f[:, [1, 2, 0]].reshape(-1)
        of = np.repeat(np.arange(len(f)), 3)
        key = np.minimum(a, b).astype(np.int64) * n + np.maximum(a, b)
        order = np.argsort(key, kind='stable')
        k = key[order]
        first = np.flatnonzero(np.r_[True, k[1:] != k[:-1]])
        count = np.diff(np.r_[first, len(k)])
        two = first[count == 2]
        f1, f2 = of[order[two]], of[order[two + 1]]
        turn = np.einsum('ij,ij->i', self.normal[mine[f1]], self.normal[mine[f2]])
        flat = turn > np.cos(np.radians(sharp))
        _, region = connected_components(coo_matrix((np.ones(flat.sum()), (f1[flat], f2[flat])), (len(f), len(f))), False)
        rim = np.ones(len(key), bool)
        rim[order[two[flat]]] = rim[order[two[flat] + 1]] = False
        p, q = t.reshape(-1, 3), t[:, [1, 2, 0]].reshape(-1, 3)
        # where a cut-out part or a traced one goes on, the shape does not end
        other = self.corner[(self.cut | (self.known >= 0)) & self.seen].reshape(-1, 3)
        if len(other):
            tree = cKDTree(other)
            near = [tree.query(a, distance_upper_bound=4e-3)[0] < 4e-3 for a in (p, q)]
            rim &= ~(near[0] & near[1])
        look = np.stack([self.before(mine, np.tile(np.float32(w), (len(mine), 1))).max(1) for w in
                         ((.6, .2, .2), (.2, .6, .2), (.2, .2, .6), (.34, .33, .33), (.8, .1, .1), (.1, .8, .1), (.1, .1, .8))], 1)
        bright = look.max(1)
        long = np.linalg.norm(q - p, axis=1)
        count = region.max() + 1
        area, round_ = np.bincount(region, whole, count), np.bincount(region[of[rim]], long[rim], count)
        thick = 2 * area / np.maximum(round_, 1e-6)
        glows = np.bincount(region, whole * bright, count) / np.maximum(area, 1e-9) > .42
        thick[glows] = 0                    # nothing is inked that glows
        mean = np.bincount(region, whole * look.mean(1), count) / np.maximum(area, 1e-9)
        stray = np.bincount(region, whole * (look ** 2).mean(1), count) / np.maximum(area, 1e-9) - mean ** 2
        self.busy = np.sqrt(np.maximum(stray, 0)) / np.maximum(mean, 1e-4) > .5         # has ink of its own already
        thick = np.where(self.busy, np.minimum(thick, .06), thick)      # only a thin line there, or flesh and corn get a net
        self.region[mine] = region
        self.thick = thick
        self._grain(t, region, whole, count)
        line = np.clip(.085 * thick, .003, .034)
        dice = np.random.default_rng(seed)
        e = np.flatnonzero(rim & (long > 1e-4) & (thick[region[of]] > .02))
        away = np.maximum(p[e][:, 2] - EYE[2], 1.) / 23         # farther away the eye tells fewer steps apart
        steps = np.maximum(1, np.ceil(long[e] / (.014 * away))).astype(int)
        which = np.repeat(np.arange(len(e)), steps)
        along = (np.arange(len(which)) - np.repeat(np.cumsum(steps) - steps, steps) + .5) / steps[which]
        at = p[e[which]] + (q[e[which]] - p[e[which]]) * along[:, None]
        r = region[of[e[which]]]
        wood = self.longer[r] > 2.3
        wide = line[r] * np.where(wood, .72, 1.) * np.clip(.25 + 1.5 * _noise(at * 1.9, seed) + .8 * (_noise(at * 9., seed + 1) - .5), .12, 2.)
        along_ = (q[e] - p[e]) / long[e][:, None]
        half = long[e] / steps / 2
        # cracks: they start at an edge, run inwards and end in a point
        many = np.minimum(round_ * .9, 14) * (thick > .1) * ~self.busy
        starts = np.flatnonzero(dice.random(len(e)) < long[e] / np.maximum(round_[region[of[e]]], 1e-6) * many[region[of[e]]])
        ink = [(at, r, wide, along_[which], half[which])]
        if len(starts):
            c = e[starts]
            here, own = p[c] + (q[c] - p[c]) * dice.random((len(c), 1)), region[of[c]]
            way = (q[c] - p[c]) / long[c][:, None]
            up = self.normal[mine[of[c]]]
            into = np.cross(up, way)
            into *= np.sign(np.einsum('ij,ij->i', t[of[c]].mean(1) - p[c], into))[:, None]
            angle = dice.normal(0, .55, len(c))
            go = into * np.cos(angle)[:, None] + way * np.sin(angle)[:, None]
            side = np.cross(up, go)
            length = np.minimum(thick[own], .42) * dice.uniform(.25, 1.1, len(c)) * np.where(dice.random(len(c)) < .3, 1.5, 1.)
            bend = dice.normal(0, .22, len(c))
            s = np.linspace(0, 1, 26)
            zig = np.cumsum(dice.normal(0, .035, (len(c), 26)), 1)
            path = here[:, None] + (go[:, None] * s[None, :, None] + side[:, None] * ((bend[:, None] * s ** 2 + zig * s)[..., None])) * length[:, None, None]
            taper = (1 - s) ** .7 * line[own][:, None] * dice.uniform(.5, 1.15, len(c))[:, None]
            step = np.gradient(path, axis=1)
            far = np.maximum(np.linalg.norm(step, axis=2), 1e-6)
            ink.append((path.reshape(-1, 3), np.repeat(own, 26), taper.reshape(-1), (step / far[..., None]).reshape(-1, 3), far.reshape(-1) / 2))
        self.inks = [(cKDTree(np.column_stack([a, r * 100.]).astype(np.float32)), w.astype(np.float32), np.column_stack([a, d, h]).astype(np.float32))
                     for a, r, w, d, h in ink]
        return self

    def _grain(self, t, region, whole, count):
        """Along which way the brush went on every face of a shape: its longer side."""
        middle = np.stack([np.bincount(region, whole * t.mean(1)[:, k], count) for k in range(3)], 1) / np.maximum(np.bincount(region, whole, count), 1e-9)[:, None]
        d = (t - middle[region][:, None]).reshape(-1, 3)
        weight, of = np.repeat(whole, 3), np.repeat(region, 3)
        spread = np.stack([np.bincount(of, weight * d[:, i] * d[:, j], count) for i in range(3) for j in range(3)], 1).reshape(-1, 3, 3)
        value, axis = np.linalg.eigh(spread + np.eye(3) * 1e-12)
        self.way, self.side = axis[:, :, 2], axis[:, :, 1]
        self.longer = np.sqrt(value[:, 2] / np.maximum(value[:, 1], 1e-12))

    def brushed(self, f, q, size):
        """Strokes of a brush on shapes without a paint of DD2's: how light the colour is there, and thin ink along the grain."""
        r = self.region[f]
        r = np.where(r < 0, 0, r)
        u, v = np.einsum('ij,ij->i', q, self.way[r]), np.einsum('ij,ij->i', q, self.side[r])
        far = np.maximum(q[:, 2] - EYE[2], 1) / 23
        layer = r * 7.31
        wood = self.longer[r] > 2.3
        n = _noise(np.column_stack([u * 2.2 / far, v * np.where(wood, 13., 7.) / far, layer]), 11) * .65 \
            + _noise(np.column_stack([u * 6. / far, v * np.where(wood, 30., 17.) / far, layer]), 12) * .35
        soft_ = np.clip(size * 5, .02, .3)                      # the strokes' edges are as sharp as a texel
        step = lambda at: np.clip((n - at) / soft_ + .5, 0, 1)  # noqa: E731
        tone = .87 + .13 * step(.40) + .11 * step(.60)
        # scratches and grain: where a second noise crosses its middle, here and there
        m = _noise(np.column_stack([u * 1.3 / far, v * np.where(wood, 16., 9.) / far, layer + 3.7]), 13)
        where = _noise(np.column_stack([u * 1.7 / far, v * 4. / far, layer + 9.1]), 14)
        line = np.clip(1 - np.abs(m - .5) * np.where(wood, 1 / 16., 1 / 9.) * far / np.maximum(np.where(wood, .0045, .004) * far, size * .5), 0, 1)
        line = line * np.clip((where - np.where(wood, .5, .66)) * 9, 0, 1) * .8
        big = np.clip((self.thick[r] / far - .05) / .05, 0, 1) * np.where(self.busy[r], .3, 1)
        return 1 + (tone - 1) * big, line * big * (~wood & (self.thick[r] < .8))

    def inked(self, f, q, size):
        """How much ink lies on points of untraced triangles, from 0 to 1; size: how wide one new texel is there."""
        out = np.zeros(len(f), np.float32)
        r = self.region[f]
        here = np.column_stack([q, r * 100.]).astype(np.float32)
        for tree, wide, piece in self.inks or ():
            far, at = tree.query(here, distance_upper_bound=.09, workers=2)
            ok = np.isfinite(far)
            at = at[ok]
            # from the short stroke each point stands for, not from the point: or thin lines fall apart into dots
            r = here[ok, :3] - piece[at, :3]
            on = np.clip(np.einsum('ij,ij->i', r, piece[at, 3:6]), -piece[at, 6], piece[at, 6])
            far = np.linalg.norm(r - on[:, None] * piece[at, 3:6], axis=1)
            out[ok] = np.maximum(out[ok], np.clip((wide[at] - far) / size[ok] + .5, 0, 1))
        return out

    # ---- the new picture ----

    def paint(self):
        """The new pages, 8 bit, rows from the top."""
        out = []
        for i in np.unique(self.part[self.seen & (self.known < 0)]):
            self.calm(self.place.parts[i].image)
        self.place._pictures.clear()                    # the old pages take 64 MB each
        k = np.flatnonzero((self.known >= 0) & self.seen)
        self.own = np.zeros((len(self.faces), 9), np.float32)       # light and haze in the middle of every triangle
        self.own[k] = self.gather(self.corner[k].mean(1), self.normal[k])
        whole = np.linalg.norm(np.cross(self.corner[:, 1] - self.corner[:, 0], self.corner[:, 2] - self.corner[:, 0]), axis=1) / 2
        self.reach = np.sqrt(whole / np.maximum(self.new_area(), 1e-6))         # how wide a new texel is in the place
        self.painting = True
        for k, parts in enumerate(self.pages):
            w, h = self.width[k], self.height[k]
            mine = np.flatnonzero(np.isin(self.part, parts) & self.seen)
            v = self.new[mine].reshape(-1, 2)
            index = np.arange(len(v)).reshape(-1, 3)
            low = 4
            picture = soft.Picture(w // low, h // low)
            picture.draw(np.column_stack([v / low, np.zeros(len(v)), np.ones(len(v))]), index)
            y, x = np.nonzero(picture.face >= 0)
            f, bary = mine[picture.face[y, x]], picture.bary[y, x]
            t = self.known[f] >= 0
            y, x, f, bary = y[t], x[t], f[t], bary[t]
            light = np.zeros((h // low + 1, w // low + 1, 9), np.float32)
            island = np.full((h // low + 1, w // low + 1), -1)
            light[y, x] = self.gather((self.corner[f] * bary[:, :, None]).sum(1), self.normal[f])
            island[y, x] = self.island[f]
            colour, count = np.zeros((h, w, 3), np.float32), np.zeros((h, w), np.uint8)
            cover = np.zeros((h, w), np.float32) if self.clear[k] else None
            picture = soft.Picture(w, h)
            drawn = self._drawn(picture, v, index, mine)
            for i in range(2):
                for j in range(2):
                    move = np.array([.25 - i * .5, .25 - j * .5])
                    picture.clear().draw(np.column_stack([v + move, np.zeros(len(v)), np.ones(len(v))]), index)
                    for top in range(0, h, 256):
                        y, x = np.nonzero(picture.face[top:top + 256] >= 0)
                        if not len(y):
                            continue
                        y += top
                        f, bary = mine[picture.face[y, x]], picture.bary[y, x]
                        t = self.known[f] >= 0
                        u = f[~t]
                        c = np.empty((len(f), 3), np.float32)
                        lit = _within(light, island, self.island[f[t]], (y[t] + .5) / low - .5, (x[t] + .5) / low - .5, self.own[f[t]])
                        own = np.flatnonzero(self.front[f[t]] >= 0)
                        if len(own):
                            lit[own] = self._wall_lit(f[t][own], bary[t][own])
                        paint = self.dd2(f[t], bary[t], self.native[f[t]] * self.ratio[f[t]])
                        c[t] = np.clip(paint[:, :3] * lit[:, :3] + lit[:, 3:6], 0, lit[:, 6:] * 1.1)
                        c[~t] = self.before(u, bary[~t])
                        if cover is None:
                            colour[y, x] += c
                        else:
                            alpha = np.empty(len(f), np.float32)
                            alpha[t] = np.clip((paint[:, 3] - .5) * 1.7 + .5, 0, 1)
                            alpha[~t] = self.before(u, bary[~t], True)
                            colour[y, x] += c * alpha[:, None]
                            cover[y, x] += alpha
                        count[y, x] += 1
            del picture, light, island
            whole = np.maximum(count, 1) if cover is None else np.maximum(cover, 1e-4)
            held = count > 0 if cover is None else cover > .3
            colour /= whole[..., None]
            if drawn is not None:
                tone, ink, haze = drawn
                for top in range(0, h, 512):
                    rows = slice(top, top + 512)
                    c, i = colour[rows], (ink[rows] / 255.).astype(np.float32)[..., None]
                    c *= (tone[rows] / 200.).astype(np.float32)[..., None]
                    colour[rows] = c * (1 - i) + np.minimum(haze[rows], c) * i
                del drawn, tone, ink, haze
            for top in range(0, h, 512):
                colour[top:top + 512] = shown(colour[top:top + 512]) * 255 + .5
            page = filled(np.clip(colour, 0, 255).astype(np.uint8), held)
            del colour
            if cover is not None:
                page = np.dstack([page, (np.clip(cover / np.maximum(count, 1), 0, 1) * 255 + .5).astype(np.uint8)])
            out.append(page)
        self.pictures = out
        return self

    def _drawn(self, picture, v, index, mine):
        """Brush and ink of what has no paint of DD2's, once for every texel of a page: (tone x 200, ink x 255, haze)."""
        if not self.inks or not (self.known[mine] < 0).any():
            return None
        h, w = picture.height, picture.width
        tone, ink = np.full((h, w), 200, np.uint8), np.zeros((h, w), np.uint8)
        haze, bare = np.zeros((h, w, 3), np.float16), np.zeros((h, w), bool)
        picture.clear().draw(np.column_stack([v, np.zeros(len(v)), np.ones(len(v))]), index)
        ours = self.known[mine] < 0
        for top in range(0, h, 256):
            face = picture.face[top:top + 256]
            y, x = np.nonzero(face >= 0)
            keep = ours[face[y, x]]
            bare[top:top + 256] = face < 0
            y, x = y[keep] + top, x[keep]
            if not len(y):
                continue
            f, bary = mine[picture.face[y, x]], picture.bary[y, x]
            q, size = (self.corner[f] * bary[:, :, None]).sum(1), self.reach[f]
            light, line = self.brushed(f, q, size)
            line = np.maximum(line, self.inked(f, q, size))
            tone[y, x], ink[y, x] = np.clip(light * 200 + .5, 0, 255), line * 255 + .5
            haze[y, x] = self.haze(q)
        # texels an island only touches carry on what lies beside them
        beside = cv2.dilate(ink, np.ones((3, 3), np.uint8))
        ink[bare] = beside[bare]
        return tone, ink, haze

    def calm(self, image):
        """A page of the old bake without its grain."""
        if image not in self.calmed:
            page = self.place.paint(image).copy()
            rgb = np.ascontiguousarray(page[..., :3])
            for wide, step in ((9, 34), (7, 22)):
                rgb = cv2.bilateralFilter(rgb, wide, step, wide / 3.)
            page[..., :3] = rgb
            self.calmed[image] = page
        return self.calmed[image]

    def before(self, f, bary, cover=False):
        """The old bake at points of triangles, linear; cover: how much it covers there instead."""
        out = np.zeros((len(f),) if cover else (len(f), 3), np.float32)
        for i in np.unique(self.part[f]):
            mine = self.part[f] == i
            t = self.calm(self.place.parts[i].image)
            uv = (self.uv[self.faces[f[mine]]] * bary[mine][:, :, None]).sum(1)
            c = soft.sample(t, uv[:, 0], 1 - uv[:, 1]) / 255
            out[mine] = c[:, 3] if cover else linear(c[:, :3])
        return out

    # ---- files ----

    def write(self, folder):
        """The place's new files: the same parts in the same order, with new paint."""
        os.makedirs(folder, exist_ok=True)
        old, data = self.place.gltf, bytearray()
        doc = json.loads(json.dumps({k: v for k, v in old.items() if k not in ('accessors', 'bufferViews', 'images', 'textures', 'buffers')}))
        doc.update(accessors=[], bufferViews=[], images=[], textures=[])
        doc.pop('samplers', None)
        textures = {}

        def texture(file):
            if file not in textures:
                doc['images'].append({'uri': file})
                doc['textures'].append({'source': len(doc['images']) - 1})
                textures[file] = len(doc['textures']) - 1
            return textures[file]

        def array(raw, like=None, **what):
            view = dict(buffer=0, byteOffset=len(data), byteLength=len(raw), target=what.pop('target'))
            data.extend(raw)
            data.extend(b'\0' * (-len(data) % 4))
            doc['bufferViews'].append(view)
            doc['accessors'].append(dict(bufferView=len(doc['bufferViews']) - 1, **what))
            return len(doc['accessors']) - 1

        def copied(index, target):
            a = old['accessors'][index]
            v = self.place.array(index) if not a.get('normalized') else None
            if v is None:
                raise ValueError('a normalized array')
            keep = {k: a[k] for k in ('componentType', 'count', 'type', 'min', 'max') if k in a}
            return array(v.tobytes(), target=target, **keep)
        files = []
        for k, page in enumerate(self.pictures):
            raw = fresh.paint_file(page)
            name = 'paint-' + hashlib.sha256(raw).hexdigest()[:16] + '.dd3t'
            with open(os.path.join(folder, name), 'wb') as f:
                f.write(raw)
            files.append(name)
        palette = None
        number = {id(p.source): i for i, p in enumerate(self.place.parts)}
        for mesh, mesh_old in zip(doc['meshes'], old['meshes']):
            for prim, prim_old in zip(mesh['primitives'], mesh_old['primitives']):
                i = number.get(id(prim_old))
                material = doc['materials'][prim['material']]
                if i in self.page_of:
                    k = self.page_of[i]
                    mine = np.flatnonzero(self.part == i)
                    uv = self.new[mine] / [self.width[k], self.height[k]]
                    # nobody sees these: any dark spot of the page will do
                    uv[~self.seen[mine]] = self._spot(k)
                    points = (self.corner[mine] * [-1, 1, 1]).reshape(-1, 3).astype('<f4')
                    both = np.column_stack([points, uv.reshape(-1, 2).astype('<f4')])
                    both, index = np.unique(both, axis=0, return_inverse=True)
                    index = index.reshape(-1)
                    small = len(both) <= 65535
                    prim['attributes'] = {
                        'POSITION': array(both[:, :3].astype('<f4').tobytes(), target=34962, componentType=5126, count=len(both), type='VEC3',
                                          min=both[:, :3].min(0).tolist(), max=both[:, :3].max(0).tolist()),
                        'TEXCOORD_0': array(both[:, 3:].astype('<f4').tobytes(), target=34962, componentType=5126, count=len(both), type='VEC2')}
                    prim['indices'] = array(index.astype('<u2' if small else '<u4').tobytes(), target=34963,
                                            componentType=5123 if small else 5125, count=len(index), type='SCALAR')
                    material['pbrMetallicRoughness']['baseColorTexture'] = {'index': texture(files[k])}
                else:
                    prim['attributes'] = {n: copied(a, 34962) for n, a in prim_old['attributes'].items()}
                    prim['indices'] = copied(prim_old['indices'], 34963)
                    had = old['materials'][prim_old['material']]['pbrMetallicRoughness'].get('baseColorTexture')
                    if had:
                        file = old['images'][old['textures'][had['index']]['source']]['uri']
                        material['pbrMetallicRoughness']['baseColorTexture'] = {'index': texture(file)}
        stem = self.file[:-5]
        doc['buffers'] = [{'uri': stem + '.bin', 'byteLength': len(data)}]
        with open(f'{folder}/{stem}.bin', 'wb') as f:
            f.write(data)
        with open(f'{folder}/{self.file}', 'w') as f:
            json.dump(doc, f, separators=(',', ':'))
        return files

    def _spot(self, k):
        """The darkest corner of a page, as a place on it."""
        small = cv2.resize(self.pictures[k][..., :3], None, fx=1 / 16, fy=1 / 16, interpolation=cv2.INTER_AREA).max(2)
        y, x = np.unravel_index(small[1:-1, 1:-1].argmin(), small[1:-1, 1:-1].shape)
        return (x + 1.5) / small.shape[1], (y + 1.5) / small.shape[0]

    def new_area(self):
        e, g = self.new[:, 1] - self.new[:, 0], self.new[:, 2] - self.new[:, 0]
        return np.abs(e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]) / 2

    def reader(self, m, finer=None):
        """The picture a model wears. The old bake used the one its material names; it is painted anew from the finest one there is."""
        return self.larger.get(m.paint[1], m.paint[1]) if (self.finer if finer is None else finer) else m.paint[1]

    def from_the_finest(self):
        """After the light has been measured on the old paint: is there finer paint for something here? Then it is read now."""
        used = np.unique(self.trace['model'][(self.known >= 0) & self.seen])
        better = {m.paint[0] for m in (self.models[k] for k in used) if m.paint[1] in self.larger}
        if better:
            self.finer = True
            self.sources()
        return sorted(better)

    def paint_size(self, m, finer=None):
        paint = self.models[m].paint
        t = self.reader(self.models[m], finer)
        key = (t.name, t.path_id)
        if key not in _sizes:
            tree = t.read()
            _sizes[key] = tree.m_Width, tree.m_Height
        return np.array(_sizes[key]) * np.abs(paint[3][:2])


_sizes, _smalls, _finer = {}, {}, None


def _small(m):
    """A model's paint in a quarter of its size."""
    t = m.paint[1]
    key = (t.name, t.path_id)
    if key not in _smalls:
        p = np.asarray(t.read().image.convert('RGBA'))
        _smalls[key] = cv2.resize(p, (max(8, p.shape[1] // 4), max(8, p.shape[0] // 4)), interpolation=cv2.INTER_AREA)
    return _smalls[key]


def filled(picture, held):
    """The picture with the colours of its islands carried on into the gaps between them."""
    steps = [(picture, held)]
    while min(steps[-1][1].shape) > 8:
        p, m = steps[-1]
        size = (p.shape[1] // 2, p.shape[0] // 2)
        share = cv2.resize(m.astype(np.float32), size, interpolation=cv2.INTER_AREA)
        total = cv2.resize(np.where(m[..., None], p, 0).astype(np.uint8), size, interpolation=cv2.INTER_AREA).astype(np.float32)
        steps.append((np.clip(total / np.maximum(share, 1e-3)[..., None], 0, 255).astype(np.uint8), share > 0))
    for (p, m), (q, _) in zip(steps[-2::-1], steps[:0:-1]):
        big = cv2.resize(q, (p.shape[1], p.shape[0]), interpolation=cv2.INTER_NEAREST)
        p[~m] = big[~m]
    return steps[0][0]


def _noise(p, seed):
    """Smooth noise from 0 to 1 in space, one spot to a unit."""
    i = np.floor(p).astype(np.int64)
    f = (p - i).astype(np.float32)
    f = f * f * (3 - 2 * f)
    out = 0
    for c in range(8):
        d = np.array([c & 1, c >> 1 & 1, c >> 2])
        h = ((i + d) * [73856093, 19349663, 83492791]).sum(1) ^ (seed * 2654435761)
        h = (h ^ (h >> 13)) * 1274126177 & 0xffffffff
        h = (h ^ (h >> 16)) & 0xffff
        out = out + h / 65535. * np.prod(np.where(d, f, 1 - f), 1)
    return out


def _most(at, n, value):
    """The largest value of every group."""
    order = np.argsort(at, kind='stable')
    first = np.flatnonzero(np.r_[True, np.diff(at[order]) > 0])
    out = np.zeros((n, value.shape[1]), np.float32)
    out[at[order[first]]] = np.maximum.reduceat(value[order], first, axis=0)
    return out


def _within(picture, island, mine, y, x, otherwise):
    """Values between the dots of a coarse picture, taken only from the same island; without any, `otherwise`."""
    i, j = np.floor(y).astype(int), np.floor(x).astype(int)
    fy, fx = (y - i).astype(np.float32), (x - j).astype(np.float32)
    out, whole = np.zeros((len(y), picture.shape[2]), np.float32), np.zeros(len(y), np.float32)
    for di, wy in ((0, 1 - fy), (1, fy)):
        for dj, wx in ((0, 1 - fx), (1, fx)):
            a, b = np.clip(i + di, 0, picture.shape[0] - 1), np.clip(j + dj, 0, picture.shape[1] - 1)
            w = wy * wx * (island[a, b] == mine)
            out += picture[a, b] * w[:, None]
            whole += w
    weak = np.clip(.15 - whole, 0, .15)                 # hardly any: mostly the triangle's own
    return (out + otherwise * weak[:, None]) / (whole + weak)[:, None]


def _memory():
    """How much memory is in use, after giving back what is not."""
    import ctypes
    import gc
    import resource
    gc.collect()
    ctypes.CDLL('libc.so.6').malloc_trim(0)
    with open('/proc/self/statm') as f:
        now = int(f.read().split()[1]) * 4096 >> 20
    return f'[{now} MB, at most {resource.getrusage(resource.RUSAGE_SELF).ru_maxrss >> 10}]'


if __name__ == '__main__':
    packs, traces, out, pack, *files = sys.argv[1:]
    for file in files:
        began = time.time()
        names = origins.bundles_of(pack, file)
        a = Again(packs, traces, pack, file, origins.library(*names), origins.finest(*names))
        print(_memory(), 'read')
        a.look()
        print(_memory(), 'looked')
        a.split()
        print(_memory(), 'split')
        a.layout()
        print(_memory(), 'laid out')
        t = time.time()
        a.sources()
        print(_memory(), 'sources', round(time.time() - t), 's', getattr(a, 'doubled', 0), 'tiles doubled', sum(p.nbytes for s, _ in a.sheets.values() for p in s.values()) >> 20, 'MB')
        t = time.time()
        a.light()
        print(_memory(), 'light', round(time.time() - t), 's', len(a.cells), 'cells', len(a.ink), 'ink')
        t = time.time()
        a.edges()
        print(_memory(), 'edges', round(time.time() - t), 's', [len(i[1]) for i in a.inks or ()])
        t = time.time()
        print(_memory(), 'finer paint for', a.from_the_finest())
        a.paint()
        print(_memory(), 'paint', round(time.time() - t), 's')
        t = time.time()
        print(_memory(), 'files', a.write(f'{out}/{pack}'), round(time.time() - t), 's')
        need = np.abs(np.linalg.det(a.scale))[a.island] * a.area
        print(file, len(a.faces), 'triangles', a.seen.mean().round(3), 'seen', a.count, 'islands', f'{time.time() - began:.0f} s')
        for name, mine in (('traced', a.traced[a.island]), ('others', ~a.traced[a.island])):
            mine = mine & a.seen
            print(f'{name}: old {a.area[mine].sum() / 1e6:.1f} M texels, wanted {need[mine].sum() / 1e6:.1f} M;',
                  'paint too coarse by', np.round(np.percentile(np.repeat(a.stretched[a.island][mine], np.minimum(a.pixels[mine] / 50, 60).astype(int)), (50, 75, 90, 97)), 2))
