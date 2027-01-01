"""Bodies in the round from one flat drawing.

The drawing is looked at through the expedition's own camera, standing in the middle of its picture: a dot of it is a ray, and a shape only says how far
along the ray it lies. So the object looks there exactly as it was drawn, and from every other place it is a body with its own depth. Its paint is the drawing
itself, laid on by the same rays; what the drawing does not show is hatched in its own colours.

    d = Drawing(picture, x0, y0, per)        a picture with alpha; the dot (x0, y0) stands on the middle of the ground; `per` picture points to a dot
    d.at((x, y), z), d.ground((x, y))        a place: x to the right, y up in the drawing's dots, z away from the viewer in units (a hero is 2.8)
    d.puffed(outline, z, ...)                a rounded body: as deep as it is wide, everywhere (Poisson's equation over its outline)
    d.slab(outline, z or plane, thick)       something flat with an edge
    d.turned(rows, z) / d.rows(...)          something turned on a lathe, from its left and right edge
    d.sheet(rows of places)                  any surface: rows of places of equal length
    d.rope(places, radius)                   a pole, a chain, a branch
    d.dressed(thing, ...)                    lays the paint on and hatches the rest

Places are numpy rows (x, y, z) in the kit's units. 100 dots are one unit. Nothing of any game is in here."""
import os
import sys
import zlib

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.linalg import spsolve
from scipy.spatial import Delaunay, cKDTree

HERE = os.path.dirname(os.path.abspath(__file__))
if os.path.join(HERE, '..', 'artkit') not in sys.path:
    sys.path.insert(0, os.path.join(HERE, '..', 'artkit'))
import soft  # noqa: E402
import view  # noqa: E402
from crafted import Own, inked  # noqa: E402,F401
from things import Mesh, Paint, Thing, flat_normals  # noqa: E402

EYE, FAR = view.EYE, -view.EYE[2]
DOTS = 100.


def arr(p):
    return np.atleast_2d(np.asarray(p, float))


class Plane:
    def __init__(self, a, b=None, c=None, normal=None):
        """Through three places, or a place and a normal; it looks at the viewer."""
        self.p = np.asarray(a, float)
        n = np.asarray(normal, float) if normal is not None else np.cross(np.asarray(b, float) - self.p, np.asarray(c, float) - self.p)
        n = n / np.linalg.norm(n)
        self.n = n if (EYE - self.p) @ n > 0 else -n

    def out(self, far):
        return Plane(self.p + self.n * far, normal=self.n)


class Drawing:
    def __init__(self, picture, x0, y0, per, name='drawing', mid=None):
        """picture: RGBA rows from the top; (x0, y0): the picture point that stands on the ground in the middle."""
        self.picture = np.asarray(picture).astype(np.float32)
        self.x0, self.y0, self.per, self.name = float(x0), float(y0), float(per), name
        self.h, self.w = self.picture.shape[:2]
        self.alpha = self.picture[..., 3]
        self._paint, self._mid = None, mid
        self.under = None                                    # the colours that lie under the ink, when somebody has found them (varnish.py)

    # ---- places ----
    def at(self, xy, z=0.):
        """The places that stand over these dots, so far away."""
        xy = arr(xy)
        z = np.broadcast_to(np.asarray(z, float), len(xy))
        t = (z + FAR) / FAR
        return np.column_stack([xy[:, 0] / DOTS * t, EYE[1] + (xy[:, 1] / DOTS - EYE[1]) * t, z])

    def on(self, xy, plane):
        """Where the rays through these dots meet a plane."""
        xy = arr(xy)
        way = np.column_stack([xy / DOTS, np.zeros(len(xy))]) - EYE
        t = ((plane.p - EYE) @ plane.n) / (way @ plane.n)
        return EYE + way * t[:, None]

    def ground(self, xy, height=0.):
        return self.on(xy, Plane((0, height, 0), normal=(0, 1, 0)))

    def dots(self, points):
        """The dots under which places are drawn."""
        p = arr(points) - EYE
        t = FAR / p[:, 2]
        return np.column_stack([p[:, 0] * t, EYE[1] + p[:, 1] * t]) * DOTS

    def uv(self, points):
        q = self.dots(points)
        return np.column_stack([(q[:, 0] * self.per + self.x0) / self.w, 1 - (self.y0 - q[:, 1] * self.per) / self.h])

    def depth(self, thing, k=1.):
        """How far away the front of a thing lies over every dot: a function of x and y (dots), its nearest edge beyond it."""
        w, h = int(self.w / self.per * k), int(self.h / self.per * k)
        picture = soft.Picture(w, h)
        for m in thing.meshes:
            q = self.dots(m.points)
            z = m.points[:, 2] + FAR
            picture.draw(np.column_stack([(q[:, 0] + self.x0 / self.per) * k, (self.y0 / self.per - q[:, 1]) * k, z, 1 / z]), m.faces)
        there = picture.face >= 0
        i = ndimage.distance_transform_edt(~there, return_distances=False, return_indices=True)
        far = picture.depth[i[0], i[1]].astype(np.float64)
        far = (1 / far if far.max() < 1 else far) - FAR

        def under(x, y):
            x, y = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float))
            return ndimage.map_coordinates(far, [(self.y0 / self.per - y) * k - .5, (x + self.x0 / self.per) * k - .5], order=1, mode='nearest')
        return under

    def bright(self, high, blur=1.2, least=.12, most=.5):
        """A `lift` from the drawing itself: what it painted light stands out, its ink lies deep."""
        lum = cv2.GaussianBlur((self.picture[..., :3] @ [.3, .59, .11] / 255 * (self.alpha / 255)).astype(np.float32), (0, 0), blur * self.per)
        t = np.clip((lum - least) / (most - least), 0, 1)
        return lambda x, y: high * ndimage.map_coordinates(t, [self.y0 - np.asarray(y, float) * self.per, np.asarray(x, float) * self.per + self.x0], order=1, mode='nearest')

    def cells(self, high=.5, most=.07, least=.11):
        """A `lift` from the lines of the drawing: whatever its ink encloses, a skull, a stone, a plank, swells by itself."""
        lum = cv2.GaussianBlur((self.picture[..., :3] @ [.3, .59, .11] / 255 * (self.alpha / 255)).astype(np.float32), (0, 0), .5 * self.per)
        m = cv2.morphologyEx((lum > least).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        h = most * np.tanh(self.swelling(m) / DOTS * high / most)
        h = cv2.GaussianBlur(h.astype(np.float32), (0, 0), .8 * self.per)
        return lambda x, y: ndimage.map_coordinates(h, [self.y0 - np.asarray(y, float) * self.per, np.asarray(x, float) * self.per + self.x0], order=1, mode='nearest')

    # ---- outlines ----
    def region(self, outline=None, least=110, holes=(), grow=0.):
        """What is painted within an outline (dots), as a picture of one point to a dot and its corner."""
        m = (self.alpha > least).astype(np.uint8)
        if outline is not None:
            r = np.zeros_like(m)
            cv2.fillPoly(r, [self._picture(outline)], 1)
            m &= r
        for h in holes:
            cv2.fillPoly(m, [self._picture(h)], 0)
        return m

    def _picture(self, xy):
        xy = arr(xy)
        return np.round(np.column_stack([self.x0 + xy[:, 0] * self.per, self.y0 - xy[:, 1] * self.per])).astype(np.int32)

    def _dots(self, points):
        points = np.asarray(points, float)
        return np.column_stack([(points[:, 0] + .5 - self.x0) / self.per, (self.y0 - points[:, 1] - .5) / self.per])

    def net(self, mask, step=9., edge=5., rings=(1.5, 5.)):
        """Triangles over a mask: dots, faces, and how many of the dots lie on the rim. Also the mask's largest circle at every dot."""
        k = self.per
        n, label, stats, _ = cv2.connectedComponentsWithStats(mask, connectivity=4)
        for i in range(1, n):
            if stats[i, cv2.CC_STAT_AREA] < 30 * k * k / 4:
                mask[label == i] = 0
        m = cv2.GaussianBlur((mask * 255).astype(np.float32), (0, 0), .45 * k) > 127
        m = np.pad(m, 2).astype(np.uint8)
        far = cv2.distanceTransform(m, cv2.DIST_L2, 5)

        def lines(level, every):
            out = []
            for c in cv2.findContours((far > level).astype(np.uint8), cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)[0]:
                c = c[:, 0].astype(float)
                if len(c) < 8:
                    continue
                c = ndimage.uniform_filter1d(c, 5, axis=0, mode='wrap')
                keep = max(4, int(round(len(c) / (every * k))))
                # corners stay: a line with few points that runs close to all of them
                rough = cv2.approxPolyDP(c.astype(np.float32)[:, None], .55 * k / 2, True)[:, 0]
                more = c[np.linspace(0, len(c), keep, endpoint=False).astype(int)]
                pts = [rough]
                near = cKDTree(rough).query(more)[0] > every * k * .55
                pts.append(more[near])
                out.append(np.concatenate(pts))
            return out
        rim = np.concatenate(lines(.5, edge))
        groups = [rim]
        for r in rings:
            q = lines(r * k, edge * 1.6)
            if q:
                groups.append(np.concatenate(q))
        gy, gx = np.mgrid[0:m.shape[0]:step * k * .87, 0:m.shape[1]:step * k]
        gx = gx + (np.arange(gx.shape[0]) % 2)[:, None] * step * k / 2
        g = np.column_stack([gx.ravel(), gy.ravel()])
        i = np.clip(g.round().astype(int), 0, [m.shape[1] - 1, m.shape[0] - 1])
        groups.append(g[far[i[:, 1], i[:, 0]] > (rings[-1] if rings else 0) * k + step * k * .55])
        p = np.concatenate(groups)
        p = p[np.sort(np.unique(np.round(p, 1), axis=0, return_index=True)[1])]
        f = Delaunay(p).simplices
        c = p[f].mean(1).round().astype(int)
        inside = m[np.clip(c[:, 1], 0, m.shape[0] - 1), np.clip(c[:, 0], 0, m.shape[1] - 1)] > 0
        a, b, c3 = p[f[:, 0]], p[f[:, 1]], p[f[:, 2]]
        solid = np.abs((b - a)[:, 0] * (c3 - a)[:, 1] - (b - a)[:, 1] * (c3 - a)[:, 0]) > .3 * k
        f = f[inside & solid]
        return p - 2, f, far[2:-2, 2:-2] / k

    def swelling(self, mask):
        """How deep a rounded body is over every dot of its outline, in dots: as deep as it is wide where it is long."""
        k = max(1, int(round(self.per)))
        small = cv2.resize(mask.astype(np.float32), (max(3, mask.shape[1] // k), max(3, mask.shape[0] // k)), interpolation=cv2.INTER_AREA) > .5
        small = np.pad(small, 1)
        where = np.flatnonzero(small)
        number = np.full(small.size, -1)
        number[where] = np.arange(len(where))
        rows, columns, wide = [], [], small.shape[1]
        for s in (-1, 1, -wide, wide):
            other = number[where + s]
            ok = other >= 0
            rows.append(np.arange(len(where))[ok])
            columns.append(other[ok])
        r, c = np.concatenate(rows), np.concatenate(columns)
        a = coo_matrix((np.full(len(r), -1.), (r, c)), (len(where), len(where))).tocsc()
        a.setdiag(4.)
        h = np.zeros(small.size)
        h[where] = spsolve(a, np.full(len(where), 2.)) if len(where) else 0
        h = np.sqrt(np.maximum(h.reshape(small.shape)[1:-1, 1:-1], 0))
        return cv2.resize(h.astype(np.float32), (mask.shape[1], mask.shape[0]), interpolation=cv2.INTER_LINEAR)

    # ---- bodies ----
    def puffed(self, outline=None, z=0., deep=1., most=None, back=.7, lean=(0., 0.), bend=None, step=9., edge=5., holes=(), lift=None, name='puffed', mask=None, least=110):
        """A rounded body over an outline. deep: 1 is as deep as wide; most: no deeper than this (units), flat in its middle; back: its far half;
        lean: how much farther away it lies for each dot to the right, and up; bend(x, y): the same by hand; lift(x, y): what stands out of its front (units)."""
        m = self.region(outline, least, holes) if mask is None else mask.copy()
        p, f, far = self.net(m, step, edge)
        h = self.swelling(m)
        i = np.clip(p.round().astype(int), 0, [self.w - 1, self.h - 1])
        t = ndimage.map_coordinates(h, [p[:, 1].clip(0, self.h - 1), p[:, 0].clip(0, self.w - 1)], order=1) / DOTS * deep
        t[far[i[:, 1], i[:, 0]] < 1.01 / self.per * 1.2] = 0
        if most:
            t = most * np.tanh(t / most)
        q = self._dots(p)
        middle = z + lean[0] * q[:, 0] + lean[1] * q[:, 1] + (bend(q[:, 0], q[:, 1]) if bend else 0)
        up = lift(q[:, 0], q[:, 1]) * np.clip(t / max(t.max(), 1e-6) * 3, 0, 1) if lift else 0
        front, behind = self.at(q, middle - t - up), self.at(q, middle + t * back + .004)
        return self._looks(front, f, (0, 0, -1), name) + self._looks(behind, f, (0, 0, 1), name + ' back')

    def _looks(self, points, faces, way, name):
        a, b, c = (points[faces[:, k]] for k in range(3))
        n = np.cross(b - a, c - a)
        turned = (n * np.asarray(way, float)).sum(1) < 0
        faces = faces.copy()
        faces[turned] = faces[turned][:, ::-1]
        return Thing([Mesh(points, np.zeros((len(points), 2)), None, faces, None, name)])

    def slab(self, outline=None, z=0., thick=.1, plane=None, bevel=0., step=40., edge=12., holes=(), name='slab', mask=None, out=0., way=None, least=110):
        """Something flat: its outline on a plane (or at a depth), its edge running back along `way` (the plane's own normal)."""
        m = self.region(outline, least, holes) if mask is None else mask.copy()
        plane = plane or Plane(self.at((0, 0), z)[0], normal=(0, 0, -1))
        p, f, _ = self.net(m, step, edge, rings=())
        front = self.on(self._dots(p), plane.out(out))
        way = -plane.n * thick if way is None else np.asarray(way, float)
        return self._edged(front, f, way, bevel, name)

    def laid(self, outline=None, height=.02, step=14., edge=8., holes=(), name='laid', least=110):
        """Something that lies flat on the ground: a pool, a cloth, dust."""
        p, f, _ = self.net(self.region(outline, least, holes), step, edge, rings=())
        return self._looks(self.ground(self._dots(p), height), f, (0, 1, 0), name)

    def snapped(self, thing, most=14., inner=.6):
        """A thing of plain faces drawn in to the outline of the drawing: what stands over it by up to `most` dots lies on it then, so a moulding has its
        own edge and not that of the box it was made from. Its faces must be small there."""
        if not hasattr(self, '_in'):
            k = int(round(inner * self.per))
            m = cv2.erode((self.alpha > 128).astype(np.uint8), np.ones((2 * k + 1, 2 * k + 1), np.uint8))
            self._in = ndimage.distance_transform_edt(m == 0, return_indices=True)
        out = []
        for m in thing.meshes:
            q = self.dots(m.points)
            y = np.clip(np.round(self.y0 - q[:, 1] * self.per).astype(int), 0, self.h - 1)
            x = np.clip(np.round(q[:, 0] * self.per + self.x0).astype(int), 0, self.w - 1)
            far, near = self._in[0][y, x] / self.per, self._in[1][:, y, x]
            move = (far > .3) & (far < most)
            to = self._dots(np.column_stack([near[1], near[0]]))
            p = m.points.astype(float).copy()
            p[move] = self.at(to[move], p[move, 2])
            out.append(Mesh(p, m.uv, None, m.faces, m.paint, m.name))
        return Thing(out)

    def plate(self, corners, plane, out=.04, thick=None, name='plate'):
        """A flat piece by its corners (dots), lying on a plane and standing out of it."""
        xy = arr(corners)
        f = ears(xy)
        return self._edged(self.on(xy, plane.out(out)), f, -plane.n * (out + .01 if thick is None else thick), 0., name)

    def _edged(self, front, f, way, bevel, name):
        face = self._looks(front, f, -np.asarray(way) / np.linalg.norm(way), name)
        rim = borders(face.meshes[0].faces)
        a, b = rim[:, 0], rim[:, 1]
        points = np.concatenate([face.meshes[0].points, face.meshes[0].points + way])
        n = len(face.meshes[0].points)
        sides = np.concatenate([np.stack([a, b + n, b], 1), np.stack([a, a + n, b + n], 1)])
        sides = np.concatenate([sides[:, ::-1] if not _outside(points, sides, way) else sides])
        behind = face.meshes[0].faces[:, ::-1] + n
        edge = Thing([Mesh(points[sides].reshape(-1, 3), np.zeros((sides.size, 2)), None, np.arange(sides.size).reshape(-1, 3), None, name + ' edge')])
        return face + edge + Thing([Mesh(points, np.zeros((len(points), 2)), None, behind, None, name + ' back')])

    def rows(self, outline=None, low=None, high=None, step=6.):
        """(y, left, right) of what is painted within an outline, every so many dots."""
        m = self.region(outline)
        ys = np.flatnonzero(m.any(1))
        out = []
        top, foot = (self.y0 - ys[0]) / self.per, (self.y0 - ys[-1] - 1) / self.per
        low, high = foot if low is None else low, top if high is None else high
        for y in np.append(np.arange(low + .6, high - .6, step), high - .6):
            r = int(np.clip(self.y0 - y * self.per, 0, self.h - 1))
            x = np.flatnonzero(m[r])
            if len(x):
                out.append((y, (x[0] - self.x0) / self.per, (x[-1] + 1 - self.x0) / self.per))
        return np.array(out)

    def turned(self, rows, z=0., around=28, flat=1., name='turned', square=0., start=0., caps=(False, True)):
        """A body turned on a lathe: rows of (y, left, right) in dots, from the ground up. flat: its depth against its width; square: 0 round, 1 a box's plan;
        start: turned by so many degrees."""
        rows = np.asarray(rows, float)
        a = np.linspace(0, 2 * np.pi, around + 1) + np.radians(start)
        c, s = np.cos(a), np.sin(a)
        if square:
            k = (np.abs(c) ** (2 / (1 - square * .9)) + np.abs(s) ** (2 / (1 - square * .9))) ** (-(1 - square * .9) / 2)
            c, s = c * k, s * k
            c, s = c / np.abs(c).max(), s / np.abs(s).max()
        rings = []
        for y, l, r in rows:
            m = self.at(((l + r) / 2, y), z)[0]
            wide = (r - l) / 2 / DOTS * (z + FAR) / FAR
            rings.append(np.column_stack([m[0] + wide * c, np.full(len(a), m[1]), m[2] + wide * flat * s]))
        return self.sheet(rings, name=name, close=caps)

    def sheet(self, rows, name='sheet', close=(False, False), flip=False, thick=0.):
        """A surface from rows of places; it looks at the side its rows turn round, or at the viewer when it is open."""
        p = np.asarray(rows, float)
        r, c = p.shape[:2]
        k = np.arange(r * c).reshape(r, c)
        a, b, d, e = k[:-1, :-1].ravel(), k[:-1, 1:].ravel(), k[1:, :-1].ravel(), k[1:, 1:].ravel()
        faces = np.concatenate([np.stack([a, b, e], 1), np.stack([a, e, d], 1)])
        points = p.reshape(-1, 3)
        ring = np.allclose(p[:, 0], p[:, -1])
        q = points[faces]
        n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        if ring:
            middle = p[:, :-1].mean(1)
            row = np.minimum(faces.min(1) // c, r - 1)
            away = q.mean(1) - (middle[row] + middle[np.minimum(row + 1, r - 1)]) / 2
        else:
            away = EYE - q.mean(1)
        if ((n * away).sum() < 0) != flip:
            faces = faces[:, ::-1]
        out = Thing([Mesh(points, np.zeros((len(points), 2)), None, faces, None, name)])
        for which, i in ((0, 0), (1, r - 1)):
            if close[which]:
                middle = p[i, :-1].mean(0) if ring else p[i].mean(0)
                fan = np.concatenate([p[i], middle[None]])
                f = np.stack([np.arange(c - 1), np.arange(1, c), np.full(c - 1, c)], 1)
                out += self._looks(fan, f, (0, 1 if which else -1, 0), name + (' top' if which else ' foot'))
        return out

    def rope(self, places, radius, around=7, name='rope', ends=True):
        """A pole, a branch, a chain's line: places (x, y, z) in units, radius in units (one, or one for each)."""
        p = np.asarray(places, float)
        r = np.broadcast_to(np.asarray(radius, float), len(p))
        way = np.gradient(p, axis=0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        up = np.array([0, 0, 1.]) if abs(way[:, 2]).mean() < .8 else np.array([0, 1., 0])
        side = np.cross(way, up)
        side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
        other = np.cross(side, way)
        a = np.linspace(0, 2 * np.pi, around + 1)
        rings = p[:, None] + r[:, None, None] * (np.cos(a)[None, :, None] * side[:, None] + np.sin(a)[None, :, None] * other[:, None])
        out = self.sheet(rings, name=name)
        if ends:
            for i, w in ((0, -way[0]), (-1, way[-1])):
                fan = np.concatenate([rings[i], p[i][None] + w * r[i] * .5])
                f = np.stack([np.arange(around), np.arange(1, around + 1), np.full(around, around + 1)], 1)
                out += self._looks(fan, f, w, name + ' end')
        return out

    def line(self, dots, z, steps=8):
        """Places along a smooth line through a few dots, each with its depth (one number, or one for each)."""
        import masonry
        d = arr(dots)
        z = np.broadcast_to(np.asarray(z, float), len(d))
        q = np.column_stack([d / DOTS, z])
        if len(q) > 2:
            q = masonry.curve(q, steps / DOTS)
        else:
            q = np.linspace(q[0], q[-1], max(2, int(np.linalg.norm(d[-1] - d[0]) / steps) + 1))
        return self.at(q[:, :2] * DOTS, q[:, 2])

    # ---- paint ----
    @property
    def mid(self):
        """The colour it has most, where it is not ink."""
        if self._mid is None:
            c = self.picture[self.alpha > 200][:, :3] / 255
            l = c @ [.3, .59, .11]
            self._mid = np.median(c[l > np.percentile(l, 62)], 0)
        return self._mid

    def paint(self):
        """The drawing on ink: beyond its outline everything is black."""
        if self._paint is None:
            a = self.alpha[..., None] / 255
            rgb = self.picture[..., :3] * a + np.array([4, 3, 4.]) * (1 - a)
            self._paint = Paint(Own(f'{self.name} {zlib.crc32(self.picture.tobytes())}', rgb.clip(0, 255).astype(np.uint8)))
        return self._paint

    def without(self, *outlines, grow=1.5):
        """The same drawing with something taken away: what lies behind it is guessed from what stands beside it."""
        m = np.zeros((self.h, self.w), np.uint8)
        for o in outlines:
            cv2.fillPoly(m, [self._picture(o)], 255)
        k = int(grow * self.per) * 2 + 1
        m = cv2.dilate(m, np.ones((k, k), np.uint8))
        rgb = self.picture[..., :3].clip(0, 255).astype(np.uint8)
        new = cv2.inpaint(rgb, m, 3 * self.per, cv2.INPAINT_TELEA).astype(np.float32)
        out = Drawing(np.dstack([new, self.alpha]), self.x0, self.y0, self.per, self.name + ' without', self._mid)
        out.under = self.under
        return out

    def full(self, least=60):
        """The same drawing for what shines: its soft edge is as bright as the rest."""
        ok = self.alpha > least
        i = ndimage.distance_transform_edt(~ok, return_distances=False, return_indices=True)
        return Drawing(np.dstack([self.picture[..., :3][i[0], i[1]], np.full(self.alpha.shape, 255, np.float32)]), self.x0, self.y0, self.per, self.name + ' full', self._mid)

    def _beyond(self, points):
        """How many dots each place lies outside of what is painted, and the colour of the nearest painted dot."""
        if getattr(self, '_far', None) is None:
            self._far = ndimage.distance_transform_edt(self.alpha < 128, return_indices=True)
        q = self.dots(points)
        y = np.clip(np.round(self.y0 - q[:, 1] * self.per).astype(int), 0, self.h - 1)
        x = np.clip(np.round(q[:, 0] * self.per + self.x0).astype(int), 0, self.w - 1)
        near = self._far[1][:, y, x]
        colours = self.under if self.under is not None else self.picture[..., :3] / 255
        return self._far[0][y, x] / self.per, colours[near[0], near[1]]

    def dressed(self, thing, mirror=False, shade=.55, others=None, hatch=None, least=.18):
        """Lays the drawing on what it shows of a thing, and hatches the rest in the thing's own colours. mirror: what is hidden takes the paint of its
        other side (x turned round its middle). others: what else stands in front."""
        every = thing + others if others is not None else thing
        k = 1.5
        picture = soft.Picture(int(self.w / self.per * k), int(self.h / self.per * k))
        firsts = []
        for m in every.meshes:
            q = self.dots(m.points)
            z = m.points[:, 2] + FAR
            at = np.column_stack([(q[:, 0] + self.x0 / self.per) * k, (self.y0 / self.per - q[:, 1]) * k, z, 1 / z])
            firsts.append((picture.draw(at, m.faces), at))
        shown = np.bincount(picture.face[picture.face >= 0], minlength=picture.count)
        out = []
        for m, (first, at) in zip(thing.meshes, firsts):
            a, b, c = (at[m.faces[:, j], :2] for j in range(3))
            size = np.abs((b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0]) / 2
            corner = m.points[m.faces]
            n = np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0])
            away = EYE - corner.mean(1)
            facing = (n * away).sum(1) / np.maximum(np.linalg.norm(n, axis=1) * np.linalg.norm(away, axis=1), 1e-12)
            seen = (facing > .06) & (shown[first:first + len(m.faces)] > least * size)
            tiny = (facing > .06) & (size < 3)
            seen |= tiny
            uv = self.uv(m.points)
            # what the drawing looks at from above or from the side without having drawn it: its tops, which our camera does see
            gone, colours = self._beyond(corner.mean(1))
            bare = seen & (gone > 2.5)
            if bare.any():
                c = np.median(colours[bare], 0)
                out.append(hatched(m, m.faces[bare], np.maximum(c, .12) * (shade + .25), m.name))
            seen = seen & ~bare
            if seen.any():
                out.append(Mesh(m.points, uv, m.normals, m.faces[seen], self.paint(), m.name))
            hid = ~seen & ~bare
            if hid.any():
                if mirror or 'back' in m.name:
                    p = m.points.copy()
                    if mirror:
                        mid = (every.box[0][0] + every.box[1][0]) / 2 if mirror is True else float(mirror)
                        p[:, 0] = 2 * mid - p[:, 0]
                    out.append(Mesh(m.points, self.uv(p), m.normals, m.faces[hid], self.paint().tinted(shade, shade, shade), m.name))
                else:
                    c = np.maximum(np.median(colours[hid], 0), .08) if self.under is not None else self.mid
                    out.append(hatched(m, m.faces[hid], hatch if hatch is not None else c * shade, m.name))
        return Thing(out)


def _outside(points, faces, way):
    """Whether the sides of a slab look away from its middle."""
    c = points[faces]
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    return (n * (c.mean(1) - points.mean(0))).sum() > 0


def borders(faces):
    """The edges that only one triangle has, in its own order."""
    e = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
    key = np.sort(e, 1)
    _, first, count = np.unique(key, axis=0, return_index=True, return_counts=True)
    return e[first[count == 1]]


def ears(xy):
    """Triangles of a simple polygon."""
    xy = np.asarray(xy, float)
    ring = list(range(len(xy)))
    area = np.sum(xy[:, 0] * np.roll(xy[:, 1], -1) - np.roll(xy[:, 0], -1) * xy[:, 1])
    if area < 0:
        ring = ring[::-1]
    cross = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])  # noqa: E731
    out = []
    while len(ring) > 3:
        for i in range(len(ring)):
            a, b, c = ring[i - 1], ring[i], ring[(i + 1) % len(ring)]
            if cross(xy[a], xy[b], xy[c]) <= 1e-9:
                continue
            if any(cross(xy[a], xy[b], xy[j]) >= 0 and cross(xy[b], xy[c], xy[j]) >= 0 and cross(xy[c], xy[a], xy[j]) >= 0 for j in ring if j not in (a, b, c)):
                continue
            out.append((a, b, c))
            ring.pop(i)
            break
        else:
            break
    if len(ring) >= 3:
        out += [(ring[0], ring[i], ring[i + 1]) for i in range(1, len(ring) - 1)]
    return np.array(out, np.int32)


_hatches = {}


def hatch_paint(colour, seed=0, size=512, lines=46):
    """Black with strokes of a colour across it, as a pen leaves the side the light does not reach: one unit and a half of it."""
    key = (tuple(np.round(np.asarray(colour, float), 2)), seed)
    if key not in _hatches:
        r = np.random.default_rng(seed + 7)
        big = np.zeros((size, size), np.uint8)
        for _ in range(lines):
            y, x, long_, wide = r.uniform(0, size), r.uniform(0, size), r.uniform(.12, .42) * size, r.uniform(2., 7.)
            t = np.linspace(0, 1, 24)
            px = x + (t - .5) * long_
            py = y + np.interp(t, [0, .5, 1], r.normal(0, 2.2, 3)) + (t - .5) * r.normal(0, 7)
            half = wide * np.sin(np.pi * t ** r.uniform(.5, 1.2)) ** .8
            poly = np.concatenate([np.column_stack([px, py - half]), np.column_stack([px, py + half])[::-1]])
            for dx in (-size, 0, size):
                for dy in (-size, 0, size):
                    cv2.fillPoly(big, [np.round((poly + [dx, dy]) * 16).astype(np.int32)], 255, cv2.LINE_AA, 4)
        a = big[..., None] / 255.
        tone = .7 + .3 * r.random((1, 1, 1))
        rgb = np.array([.016, .013, .017]) * (1 - a) + np.asarray(colour, float) * .62 * tone * a
        _hatches[key] = Paint(Own(f'hatch {key}', (rgb.clip(0, 1) * 255).astype(np.uint8)))
    return _hatches[key]


def hatched(m, faces, colour, name, reach=1.5):
    """Triangles with pen strokes that run level (and, on what lies flat, across)."""
    p = m.points[faces].reshape(-1, 3)
    f = np.arange(len(p)).reshape(-1, 3)
    c = p[f]
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    way = np.abs(n).argmax(1).repeat(3)
    u = np.where(way == 0, p[:, 2], p[:, 0])
    v = np.where(way == 1, p[:, 2], p[:, 1])
    return Mesh(p, np.column_stack([u, v]) / reach, m.normals[faces].reshape(-1, 3), f, hatch_paint(colour), name)
