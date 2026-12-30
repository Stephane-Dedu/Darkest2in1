"""A room out of one of DD1's own room paintings: the painting goes back into depth, piece by piece.

DD1 paints its rooms for a picture of 1920 x 720, and the camera of the painted places (view.py) shows just that. So every dot of a
painting lies on one ray of the camera, and a piece of it can be put as far away as it is meant to be: seen from the middle the room is
DD1's own to the dot, and when the camera moves there is something behind everything.

    p = Painting('cove/cove.room_wall.whale', floor=588)              DD1_ROOMS: the folder with DD1's dungeons
    p.piece('sky', None, z=46)                                       far to near; what lies behind a nearer piece is drawn on
    p.piece('whale', [(280, 460), …], z=7.5, round_=2.2)             corners in dots of the painting; round_: how far its middle comes forward
    thing, ground = p.built()

The paintings and what comes of them stay on the owner's machine."""
import hashlib
import os

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import Delaunay

import view
from things import Mesh, Paint, Thing

ROOMS = os.environ.get('DD1_ROOMS', '')
FOCUS, EYE_Y, EYE_Z, MID, HORIZON = 2300., view.EYE[1], view.EYE[2], 960., 230.


def depth(row):
    """How far away the ground is at a row of the painting."""
    return EYE_Y * FOCUS / (np.asarray(row, float) - HORIZON) + EYE_Z


def spot(u, v, z):
    """The place in the room, z away, that lies behind a dot of the painting."""
    far = z - EYE_Z
    return np.stack([(u - MID) / FOCUS * far, EYE_Y - (v - HORIZON) / FOCUS * far, np.broadcast_to(z, np.shape(u))], -1)


def finer(rgb, k=2):
    """Twice as fine, with DD1's edges as hard as they were drawn."""
    h, w = rgb.shape[:2]
    a = rgb.astype(np.float32)
    big = cv2.resize(a, (w * k, h * k), interpolation=cv2.INTER_CUBIC)
    low, high = (cv2.resize(f(a, np.ones((3, 3), np.uint8)), (w * k, h * k), interpolation=cv2.INTER_LINEAR) for f in (cv2.erode, cv2.dilate))
    soft_ = cv2.GaussianBlur(big, (0, 0), 1.5 * k / 2)
    return np.clip(np.clip(big + 1.25 * (big - soft_), low, high), 0, 255)


class Shown:
    """A picture (0..255) that is a paint already."""

    def __init__(self, picture):
        self.image = Image.fromarray(np.clip(picture + .5, 0, 255).astype(np.uint8))
        self.assets_file, self.path_id = self, int(hashlib.md5(self.image.tobytes()).hexdigest()[:12], 16)       # the cache of finished places goes by it

    def read(self):
        return self


class Painting:
    K = 2                                                    # so many dots of ours for one of DD1's, each way

    def __init__(self, name, floor=590, bright=1., folder=None, lamps=.5):
        """floor: the row where the ground ends (a number, or corners (x, row)); lamps: how much our own lamps do to it (it has DD1's light already)."""
        a = np.asarray(Image.open(os.path.join(folder or ROOMS, name + '.png')).convert('RGB').resize((1920, 720), Image.LANCZOS))
        self.paint, self.lamps = finer(a, self.K) * bright, lamps
        self.h, self.w = self.paint.shape[:2]
        line = [(0, floor), (1920, floor)] if np.isscalar(floor) else list(floor)
        self.edge = np.interp(np.arange(self.w) / self.K, [p[0] for p in line], [p[1] for p in line])
        self.pieces = []
        yy = np.arange(self.h)[:, None] / self.K
        self.ground = yy >= self.edge[None]

    def mask(self, corners):
        m = np.zeros((self.h, self.w), np.uint8)
        for c in ([corners] if np.ndim(corners[0]) == 1 or not np.ndim(corners[0][0]) else corners):
            cv2.fillPoly(m, [np.round(np.array(c, float) * self.K).astype(np.int32)], 1)
        return m > 0

    def piece(self, name, corners, z=None, base=None, round_=0., cut=0., how='mirror', slant=None, matte=None):
        """corners: one outline or several; None is the whole painting. z: how far away, or base: the row where it stands on the ground.
        slant: (z at its left end, z at its right end). cut: its rim is see-through over so many dots. how: what is drawn on behind nearer
        pieces: 'mirror' goes on with what is beside, 'smooth' is for skies.
        matte: over so many dots of its rim a piece ends at DD1's black line, so its corners may lie roughly round it (999: everywhere, for what
        one can see through: chains, twigs, fences)."""
        m = np.ones((self.h, self.w), bool) if corners is None else self.mask(corners)
        z = float(depth(base)) if z is None else z
        self.pieces.append(dict(name=name, mask=m, z=z, round_=round_, cut=cut, how=how, slant=slant, whole=corners is None, matte=(10 if cut else 0) if matte is None else matte))
        return self

    def _drawn_on(self, wanted, known, how):
        """The painting where it is known, and drawn on where it is only wanted."""
        out, holes = self.paint.copy(), wanted & ~known
        if not holes.any():
            return out
        if how == 'smooth':
            k = 8
            small = cv2.resize(self.paint, (self.w // k, self.h // k), interpolation=cv2.INTER_AREA)
            m = cv2.resize(known.astype(np.float32), (self.w // k, self.h // k), interpolation=cv2.INTER_AREA) > .98
            total, weight, s = np.zeros_like(small), np.zeros(m.shape, np.float32), 3.
            while s < 400:                                                       # near ones count, far ones only where there is nothing nearer
                w = cv2.GaussianBlur(m.astype(np.float32), (0, 0), s)
                c = cv2.GaussianBlur(small * m[..., None], (0, 0), s)
                share = np.clip(w * 4, 0, 1) * (1 - np.clip(weight, 0, 1))
                total += c / np.maximum(w, 1e-4)[..., None] * share[..., None]
                weight += share
                s *= 2
            fill = cv2.resize(total / np.maximum(weight, 1e-4)[..., None], (self.w, self.h), interpolation=cv2.INTER_CUBIC)
            grain = self.paint - cv2.GaussianBlur(self.paint, (0, 0), 3)
            fill = fill + np.roll(grain * known[..., None], (37, 211), (0, 1)) * .5
            a = np.clip(cv2.GaussianBlur(holes.astype(np.float32), (0, 0), 3) * 2, 0, 1)[..., None]
            return np.where(holes[..., None], fill, out * (1 - a * .0))
        _, at = ndimage.distance_transform_edt(~known, return_indices=True)
        y, x = np.nonzero(holes)
        a, b = at[0][y, x], at[1][y, x]
        r, s = np.clip(2 * a - y, 0, self.h - 1), np.clip(2 * b - x, 0, self.w - 1)
        good = known[r, s]
        out[y, x] = np.where(good[:, None], self.paint[r, s], self.paint[a, b] * .55)
        return out

    def built(self, gap=78):
        """(Thing, a function that paints the ground: x, z -> 0..1)"""
        self.pieces.sort(key=lambda p: -(np.mean(p['slant']) if p['slant'] else p['z']))
        near, out = np.zeros_like(self.ground), []
        reach = np.ones((3, 3), np.uint8)
        masks = [p['mask'] for p in self.pieces]
        standing = np.zeros_like(self.ground)                                    # what stands on the ground before its end
        rows = np.arange(self.h)[:, None] / self.K
        self.back = None
        if self.pieces[0]['whole']:                                               # the sky alone, without anything before it
            free = ~self.ground
            for m in masks[1:]:
                free &= ~cv2.dilate(m.astype(np.uint8), np.ones((4 * self.K + 1,) * 2, np.uint8)).astype(bool)
            self.back = self._drawn_on(np.ones_like(free), free, self.pieces[0]['how']) if free.mean() > .02 else None
        for p in self.pieces:                                                    # the ground before it hides a piece's foot: that much of it stays drawn on the ground
            if not p['whole']:
                standing |= p['mask'] & (rows < HORIZON + EYE_Y * FOCUS / (p['z'] - EYE_Z))
        lines = [self._round(m, int(min(p['matte'], 400) * self.K), p['matte'] >= 400) if p['matte'] and not p['whole'] else None for p, m in zip(self.pieces, masks)]
        for i in range(len(self.pieces) - 1, -1, -1):
            p, m = self.pieces[i], masks[i] if lines[i] is None else masks[i] & ~lines[i]
            foot = HORIZON + EYE_Y * FOCUS / (p['z'] - EYE_Z) if not p['slant'] else HORIZON + EYE_Y * FOCUS / (max(p['slant']) - EYE_Z)
            front = near | self.ground & (rows > foot)
            known = m & ~near if not p['whole'] else m & ~near & ~self.ground
            if p['whole']:
                wanted = np.ones_like(m)
            else:
                k = int(gap * self.K) // 8                                        # it goes on behind what is nearer
                small = cv2.resize(m.astype(np.uint8), (self.w // 8, self.h // 8), interpolation=cv2.INTER_AREA)
                wide = cv2.resize(cv2.dilate(small, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * k + 1, 2 * k + 1))), (self.w, self.h), interpolation=cv2.INTER_NEAREST) > 0
                wanted = m | wide & front
            if not known.any():
                continue
            out.append(self._mesh(p, wanted, m, self._drawn_on(wanted, known, p['how']), lines[i]))
            near |= m
        self.floor_paint = self._drawn_on(np.ones_like(self.ground), self.ground & ~standing, 'mirror')
        return Thing(out), self.on_ground

    def on_ground(self, x, z):
        """The colour of the ground (0..1) at places of the room."""
        far = z - EYE_Z
        u, v = (MID + x / far * FOCUS) * self.K, (HORIZON + EYE_Y / far * FOCUS) * self.K
        fade = np.clip(1 - (np.abs(u - self.w / 2) - self.w / 2) / (90. * self.K), 0, 1)
        u = np.where(u < 0, -u, np.where(u > self.w - 1, 2 * (self.w - 1) - u, u))
        v = np.where(v > self.h - 1, 2 * (self.h - 1) - v, v)
        c = np.stack([ndimage.map_coordinates(self.floor_paint[..., k], [v - .5, u - .5], order=1, mode='nearest') for k in range(3)], -1) / 255.
        return (c * fade[..., None]).astype(np.float32)

    def _round(self, own, rim, open_):
        """What is not the piece itself although it lies within its corners: DD1 has a black line round everything, so all that hangs together
        with the outside without crossing one. open_: the holes in it too, where they have the sky's colour."""
        ink = self.paint.max(2) < 30
        inner = cv2.erode(np.pad(own.astype(np.uint8), 1, mode='edge'), np.ones((3, 3), np.uint8))[1:-1, 1:-1] > 0
        zone = own & ~ink
        if not open_:
            zone &= cv2.distanceTransform(np.pad(own.astype(np.uint8), 1, mode='edge'), cv2.DIST_L2, 5)[1:-1, 1:-1] <= rim
        n, mark = cv2.connectedComponents(zone.astype(np.uint8), connectivity=4)
        seed = own & ~inner & ~cv2.dilate(self.ground.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        out = np.zeros(n, bool)
        out[np.unique(mark[seed & zone])] = True
        if open_ and self.back is not None:
            far = np.abs(self.paint - self.back).mean(2)
            count = np.maximum(np.bincount(mark.ravel(), minlength=n), 1)
            out |= np.bincount(mark.ravel(), far.ravel(), n) / count < 12
        out[0] = False
        return out[mark]

    def _mesh(self, p, wanted, own, paint, sky=None):
        K = self.K
        over = int(p['cut'] * K)
        m = wanted.astype(np.uint8)
        if over:
            m = cv2.dilate(m, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * over + 1, 2 * over + 1)))
        if p['whole']:                                                            # past the painting's ends too
            x, y = np.meshgrid(np.linspace(-260, 2180, 40), np.linspace(-120, 760, 16))
            q = np.column_stack([x.ravel(), y.ravel()])
            f = Delaunay(q).simplices
        else:
            q, f = self._outline(m)
        u, v = q.T
        z = np.full(len(q), p['z'])
        if p['slant']:
            low, high = u.min(), u.max()
            z = p['slant'][0] + (p['slant'][1] - p['slant'][0]) * (u - low) / max(high - low, 1)
        if p['round_']:
            d = cv2.distanceTransform(np.pad(own.astype(np.uint8), 1), cv2.DIST_L2, 5)[1:-1, 1:-1] / K
            most = max(np.percentile(d[own], 97), 1)
            t = np.clip(ndimage.map_coordinates(d, [v * K, u * K], order=1, mode='nearest') / most, 0, 1)
            z = z - p['round_'] * np.sqrt(1 - (1 - t) ** 2)
        points = spot(u, v, z).astype(np.float32)
        a, b, c = (points[f[:, k]] for k in range(3))
        turned = np.cross(b - a, c - a)[:, 2] > 0                                  # its face to us
        f = f.copy()
        f[turned] = f[turned][:, ::-1]
        w, h = self.w / K, self.h / K
        uu, vv = u, v
        if p['whole']:
            uu, vv = np.clip(u, 1, w - 1), np.clip(v, 1, h - 1)
        uv = np.column_stack([uu / w, 1 - vv / h]).astype(np.float32)
        if over:
            alpha = cv2.GaussianBlur(wanted.astype(np.float32), (0, 0), .8)
            if sky is not None:                                                    # its rim is DD1's black line, not the sky's colour
                paint = paint * (1 - np.clip(cv2.GaussianBlur((sky & ~wanted).astype(np.float32), (0, 0), 1.6) * 2.4, 0, 1))[..., None]
            paint = np.dstack([paint, np.clip(alpha, 0, 1) * 255])
        flat = np.cross(points[f[:, 1]] - points[f[:, 0]], points[f[:, 2]] - points[f[:, 0]])
        normals = np.stack([np.bincount(f.ravel(), np.repeat(flat[:, k], 3), len(points)) for k in range(3)], 1)
        normals = (normals / np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-9)).astype(np.float32)
        return Mesh(points, uv, normals, f.astype(np.int32), Paint(Shown(paint), cut=bool(over), lamps=self.lamps), 'drawn_' + p['name'])

    def _outline(self, m, inner=46.):
        """Corners (in dots of the painting) and triangles of a mask."""
        K = self.K
        lines, _ = cv2.findContours(m, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
        rim = []
        for c in lines:
            if len(c) < 24:
                continue
            c = cv2.approxPolyDP(c, 1.1 * K, True)[:, 0].astype(float) / K
            for a, b in zip(c, np.roll(c, -1, 0)):
                n = max(1, int(np.linalg.norm(b - a) / inner))
                rim += [a + (b - a) * j / n for j in range(n)]
        d = cv2.distanceTransform(np.pad(m, 1), cv2.DIST_L2, 5)[1:-1, 1:-1] / K
        x, y = np.meshgrid(np.arange(8, 1920, inner), np.arange(8, 720, inner))
        g = np.column_stack([x.ravel(), y.ravel()]).astype(float)
        g = g[d[(g[:, 1] * K).astype(int), (g[:, 0] * K).astype(int)] > inner * .35]
        q = np.concatenate([np.array(rim), g])
        f = Delaunay(q).simplices
        s = np.array([[.34, .33, .33], [.7, .15, .15], [.15, .7, .15], [.15, .15, .7]])
        at = np.einsum('kj,njd->nkd', s, q[f])
        inside = m[(at[..., 1] * K).astype(int).clip(0, self.h - 1), (at[..., 0] * K).astype(int).clip(0, self.w - 1)].mean(1) > .6
        return q, f[inside]
