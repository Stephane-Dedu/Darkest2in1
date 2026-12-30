"""Paints a figure by example: the strokes and hues of drawings that exist, laid on shapes of our own.

    painter.lend('pig', dd1art.islands(...))                      drawings to take strokes from (DD2's heroes are there already)
    painter.colour('p_skin', dots, 150)                           a table of colour, dark to light; how light its lightest places are at the height of the head
    painter.WARDROBES['p_arm'] = [W('pig', 'right_arm', box=...)] what a stuff takes its strokes from
    Painter('prince', RIG, pose, DRESS, FINE, high=316, plan=plan, over=over).run(pieces, 'out', only)

plan(piece, brush): lines drawn on it by hand (in space, see Brush); the examples follow them.
over(piece, look): what lies over the paint: eye holes, sores, signs. look.Q: each dot's place on the figure (cm), look.N: which way it faces.
What it writes (base.png, ink.png, <name>.pickle) holds paint of both games: it stays on the owner's machine."""
import gc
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

import papers
import dress
import paint
import palettes
import soft
import sources
from dress import W, WARDROBES  # noqa: F401
from forms import ramp, unit

Image.MAX_IMAGE_PIXELS = None
HEAD = 190.                                              # everything is painted at the size of a hero: strokes, shadows and the fall of the light are made for that
light_of = lambda f: f @ np.array([.30, .59, .11])  # noqa: E731


def lend(name, islands):
    sources._all[name] = {k: dict(d) for k, d in islands.items()}


def dots(island, box=None, test=None, ink=128):
    """The colours of an island's paint (0..1)."""
    d = island
    h, w = d['ink'].shape
    x0, y0, x1, y1 = box or (0, 0, 1, 1)
    s = slice(int(y0 * h), int(y1 * h), 2), slice(int(x0 * w), int(x1 * w), 2)
    f = d['rgb'][s][(d['mask'][s] > 0) & (d['ink'][s] > ink)].astype(np.float32) / 255.
    return f if test is None else f[test(f)]


def colour(name, f, top):
    t = palettes.from_dots(f)
    dress._luts[name] = t * (top / 255. / max(light_of(t[50]), 1e-3))


class Brush:
    """Lines on a piece, in space: a point is given flat, as seen from a side, and falls on the surface there."""

    def __init__(self, piece):
        self.P, self.N = piece.P, None
        F = piece.F
        n = np.zeros_like(self.P)
        c = np.cross(self.P[F[:, 1]] - self.P[F[:, 0]], self.P[F[:, 2]] - self.P[F[:, 0]])
        for k in range(3):
            np.add.at(n, F[:, k], c)
        self.N = unit(n)
        self.points, self.wide = [], []

    def on(self, at, look, up=(0, 1., 0), origin=(0, 0, 0)):
        """Places seen from the side `look` (towards who looks): across and up in centimetres -> places on the surface."""
        look = unit(np.asarray(look, float))
        x = unit(np.cross(up, look))
        y = np.cross(look, x)
        at = np.atleast_2d(np.asarray(at, float)) + [np.dot(origin, x), np.dot(origin, y)]
        faces = (self.N @ look) > .05
        q, d = np.column_stack([self.P[faces] @ x, self.P[faces] @ y]), self.P[faces] @ look
        P, N = self.P[faces], self.N[faces]
        far, i = cKDTree(q).query(at, k=min(28, len(q)))
        ok = np.where(far < np.maximum(far[:, :1] + 2.5, 3.5), d[i], -1e9)                  # what is near there, and lies foremost
        i = i[np.arange(len(i)), ok.argmax(1)]
        off = (at - q[i]) @ np.stack([x, y])                                                 # and from there along the surface to the very place
        off = off * np.minimum(1, 5 / np.maximum(np.linalg.norm(off, axis=1, keepdims=True), 1e-6))
        slope = np.clip(-(off * N[i]).sum(1) / np.maximum(N[i] @ look, .25), -4, 4)
        return P[i] + off + slope[:, None] * look

    def stroke(self, at, widths, look, up=(0, 1., 0), step=.5, origin=(0, 0, 0)):
        """widths: along the line; it runs smoothly through the points."""
        at = np.asarray(at, float)
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(at, axis=0), axis=1))])
        n = max(3, int(far[-1] / step))
        t = np.linspace(0, far[-1], n)
        if len(at) > 2:
            from scipy.interpolate import PchipInterpolator
            line = np.stack([PchipInterpolator(far, at[:, k])(t) for k in range(2)], 1)
        else:
            line = np.stack([np.interp(t, far, at[:, k]) for k in range(2)], 1)
        p = self.on(line, look, up, origin)
        p = ndimage.uniform_filter1d(ndimage.median_filter(p, (5, 1), mode='nearest'), 5, axis=0, mode='nearest')
        self.points.append(p)
        self.wide.append(np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(widths)), widths))
        return self

    def ink(self, Q, soft_=.35):
        """1 bare, 0 ink, for places on the figure."""
        if not self.points:
            return np.ones(len(Q), np.float32)
        p, w = np.concatenate(self.points), np.concatenate(self.wide)
        d, i = cKDTree(p).query(Q, k=min(4, len(p)), distance_upper_bound=w.max() + 2, workers=2)
        i = np.minimum(i, len(p) - 1)
        return np.clip((d - w[i] / 2) / soft_ + .5, 0, 1).min(1).astype(np.float32)


class Look(dress.Canvas):
    """A piece's paper, dot for dot; Q, M: where each dot lies on the figure as it is modelled (cm), and which way it faces there."""

    def __init__(self, p, corners, per, scale):
        super().__init__(p, corners, per)
        self.wrap = self.wrap and self.w > 90
        inside = p['piece'].extra.get('inside')
        keep = np.ones(len(p['F']), bool) if inside is None else p['chart'][p['F'][:, 0]] == 0
        pic = soft.Picture(self.w, self.h)
        q = self.dots(p['st'])
        pic.draw(np.column_stack([q, np.zeros(len(q)), np.ones(len(q))]).astype(np.float32), p['F'][keep])
        f = pic.face.reshape(-1)
        b, t = pic.bary.reshape(-1, 3)[f >= 0][:, :, None], p['F'][keep][f[f >= 0]]
        self.Q, self.M = (p['P0'][t] * b).sum(1) / scale, unit((p['N0'][t] * b).sum(1))

    def seen(self, look, up=(0, 1., 0)):
        """Across and up of every dot from a side, and how squarely it faces it."""
        look = unit(np.asarray(look, float))
        x = unit(np.cross(up, look))
        return self.Q @ x, self.Q @ np.cross(look, x), self.M @ look


def decal(look, rgb, ink, island, box, at, side, wide, up=(0, 1., 0), feather=.14, turn=0., near=40., tone=1.):
    """Part of a drawing put on the figure like a transfer: island[box] on the place `at`, seen from `side`, so many cm wide. Changes rgb, ink."""
    h, w = island['ink'].shape
    x0, y0, x1, y1 = int(box[0] * w), int(box[1] * h), int(box[2] * w), int(box[3] * h)
    c, k, m = island['rgb'][y0:y1, x0:x1], island['ink'][y0:y1, x0:x1], island['mask'][y0:y1, x0:x1]
    tall = wide * (y1 - y0) / (x1 - x0)
    s = unit(np.asarray(side, float))
    x = unit(np.cross(up, s))
    y = np.cross(s, x)
    d = look.Q - np.asarray(at, float)
    a, b = d @ x, d @ y
    if turn:
        r = np.radians(turn)
        a, b = a * np.cos(r) + b * np.sin(r), -a * np.sin(r) + b * np.cos(r)
    u, v = a / wide + .5, .5 - b / tall
    ok = (u > 0) & (u < 1) & (v > 0) & (v < 1) & (np.abs(d @ s) < near) & (look.M @ s > .08)
    if not ok.any():
        return rgb, ink
    size = max(1., (x1 - x0) / (wide / dress_step(look)))                                    # not finer than the page
    if size > 1.3:
        c, k = (cv2.GaussianBlur(np.ascontiguousarray(z), (0, 0), size * .35) for z in (c, k))
    X, Y = u[ok] * (x1 - x0) - .5, v[ok] * (y1 - y0) - .5
    get = lambda z: ndimage.map_coordinates(z.astype(np.float32), [Y, X], order=1, mode='nearest')  # noqa: E731
    r = np.hypot(u[ok] - .5, v[ok] - .5) * 2
    n = np.arctan2(v[ok] - .5, u[ok] - .5)
    edge = 1 - .10 * np.sin(n * 3 + at[0]) - .07 * np.sin(n * 7 + at[1])
    alpha = np.clip((edge - r) / feather, 0, 1) * (get(m) > .5) * np.clip((look.M[ok] @ s - .08) / .25, 0, 1)
    A = np.zeros(len(look.Q), np.float32)
    A[ok] = alpha
    fall = dress.fall(look.P[ok, 1])[:, None]
    C = np.zeros((len(look.Q), 3), np.float32)
    C[ok] = np.stack([get(c[..., n_]) for n_ in range(3)], 1) / 255. * tone * fall
    K = np.ones(len(look.Q), np.float32)
    K[ok] = get(k) / 255.
    A = look.full(A)
    rgb = rgb * (1 - A[..., None]) + look.full(C) * A[..., None]
    return rgb, ink * (1 - A) + look.full(K, 1.) * A


def night(look, share, long=11., light=(-.34, .66, .67)):
    """DD1's blacks: what turns away from the light or lies deep is no colour at all, and ends in strokes. share: how much of the piece.
    Multiply the ink by look.full(night(look, .3), 1.)."""
    x, y, z = look.P.T
    across = x * look.N[:, 2] - z * look.N[:, 0]
    lash = paint.noise(across / 1.5, y / long, 9) * .8 + paint.noise(across / 4., y / (long * 1.8), 2) * .5 - .65
    d = .62 * (look.N @ unit(np.array(light))) + 1.15 * look.sky + .34 * lash
    return np.clip((d - np.quantile(d, share)) / .05 + .5, 0, 1)


def ellipse(x, y, c, r, turn=0.):
    """1 on the line of an ellipse, less inside."""
    a = np.radians(turn)
    dx, dy = x - c[0], y - c[1]
    return np.hypot((dx * np.cos(a) + dy * np.sin(a)) / r[0], (-dx * np.sin(a) + dy * np.cos(a)) / r[1])


def dress_step(look):
    """How wide a dot of the page is on the figure, cm."""
    return 1 / look.per * look.back


class Painter:
    def __init__(self, name, rig, pose, dressed, fine, high, plan=None, over=None, group=None, scars=(), size=4096, sun=.24, light=(.10, .86, .50), low=.80):
        """dressed: (how a piece's name starts, wardrobe, colour, how); fine: (start, how finely, against the others); high: how tall the
        figure is, cm; group: name -> pieces that shade each other; scars: pieces on which planned lines are always seen; low: how much
        darker its feet are than its head (1 as beside a hero)"""
        self.__dict__.update(name=name, rig=rig, pose=pose, dressed=dressed, fine=fine, scale=HEAD / high, plan=plan, over=over, group=group or (lambda n: 'body'), scars=scars, size=size, sun=sun, light=light, low=low)

    def run(self, pieces, out, only=()):
        began, k, SIZE = time.time(), self.scale, self.size
        say = lambda *a: print(f'{time.time() - began:6.1f} s', *a, flush=True)  # noqa: E731
        os.makedirs(out, exist_ok=True)
        papers.FINE, papers.LIMITS = self.fine, (3., 17., 9)
        dress.SUN, dress.LIGHT = self.sun, unit(np.array(self.light, float))
        if not hasattr(dress, '_fall0'):
            dress._fall0 = dress.FALL
        dress.FALL = 1 - (1 - dress._fall0) * self.low
        brushes = {}
        for p in pieces:
            if self.plan is not None and (not only or p.name.startswith(tuple(only))):
                b = Brush(p)
                self.plan(p, b)
                if b.points:
                    brushes[p.name] = b
        for p in pieces:                                                        # at the size of a hero
            p.P, p.st = p.P * k, p.st * k
        parts = [papers.ready(p) for p in pieces]
        say(len(pieces), 'pieces,', sum(len(p['F']) for p in parts), 'triangles,', sum(len(p['P']) for p in parts), 'points')
        M, I = self.rig.skins(self.pose), self.rig.I
        for p in parts:
            p['P0'], p['N0'], p['T0'] = p['P'], p['N'], p['T']
            m = np.zeros((len(p['P']), 3, 4))
            for i, b in enumerate(p['bones']):
                for n, w in b.items():
                    m[i] += M[I[n]] * w
            p['P'] = np.einsum('nij,nj->ni', m[:, :, :3], p['P0']) + m[:, :, 3] * k
            p['N'] = unit(np.einsum('nij,nj->ni', m[:, :, :3], p['N0']))
        kinds = np.array([self.group(p['piece'].name) for p in parts])
        corners = {g: np.concatenate([p['P'][p['F']].reshape(-1, 9) for p, q in zip(parts, kinds) if q == g]).astype(np.float32) for g in set(kinds)}
        key = hashlib.md5(b''.join([np.round(p['st'], 3).tobytes() for p in parts]) + repr((self.fine, SIZE)).encode()).hexdigest()
        try:
            was = pickle.load(open(out + '/layout.pickle', 'rb'))
        except OSError:
            was = {}
        if was.get('key') == key:
            per = was['dots']
            for p, page, step in zip(parts, was['page'], was['step']):
                p['page'], p['step'] = page, step
        else:
            papers.worth(parts, corners, kinds)
            per = papers.laid_out(parts, SIZE, SIZE)
            pickle.dump(dict(key=key, dots=per, page=[p['page'] for p in parts], step=[p['step'] for p in parts]), open(out + '/layout.pickle', 'wb'))
            for f in ('base_raw.npy', 'ink_raw.npy'):                            # what was painted lies elsewhere now
                if os.path.exists(f'{out}/{f}'):
                    os.remove(f'{out}/{f}')
        say(f'page laid out: {per:.1f} dots a centimetre at the size of a hero')
        points = np.concatenate([p['page'] for p in parts])
        count = np.cumsum([0] + [len(p['P']) for p in parts])
        faces = np.concatenate([p['F'] + n for p, n in zip(parts, count)])
        owner = np.concatenate([np.full(len(p['F']), i) for i, p in enumerate(parts)])
        sheet = soft.Picture(SIZE, SIZE)
        sheet.draw(np.column_stack([points, np.zeros(len(points)), np.ones(len(points))]).astype(np.float32), faces)
        seen = np.flatnonzero(sheet.face.reshape(-1) >= 0)
        f, bary = sheet.face.reshape(-1)[seen], sheet.bary.reshape(-1, 3)[seen][:, :, None]
        st = (np.concatenate([p['st'] for p in parts])[faces[f]] * bary).sum(1).astype(np.float32)
        mine, of = owner[f], f.astype(np.int32)
        del sheet, bary
        say(f'{len(seen) / SIZE ** 2:.0%} of the page used')
        base, ink = np.zeros((SIZE * SIZE, 3), np.float32), np.ones(SIZE * SIZE, np.float32)
        if os.path.exists(out + '/base_raw.npy'):
            base, ink = np.load(out + '/base_raw.npy').astype(np.float32), np.load(out + '/ink_raw.npy').astype(np.float32)
        for i, p in enumerate(parts):
            there, piece = np.flatnonzero(mine == i), p['piece']
            if not len(there) or only and not piece.name.startswith(tuple(only)):
                continue
            wardrobe, colour_, more = next((w, c, dict(m)) for s, w, c, m in self.dressed if piece.name.startswith(s))
            c = Look(p, corners[kinds[i]], 1 / p['step'], k)
            c.back = 1 / k
            drawn = brushes[piece.name].ink(c.Q) if piece.name in brushes else None
            if drawn is not None:
                more['plan'] = c.full(drawn, 1.)
                more.setdefault('hint', 1.)
            tone = more.pop('tone', 1.)
            rgb, kk = dress.worn(c, wardrobe, colour_, seed=i, **more)
            if drawn is not None and piece.name.startswith(self.scars):
                kk = np.minimum(kk, .06 + .94 * more['plan'])
            rgb = rgb * tone
            if self.over is not None:
                rgb, kk = self.over(piece, c, rgb, kk)
            off = ~c.on                                                          # paint goes on past the edge of the paper: a seam must not show
            if off.any() and not off.all():
                near = ndimage.distance_transform_edt(off, return_distances=False, return_indices=True)
                rgb, kk = rgb[near[0], near[1]], kk[near[0], near[1]]
                del near
            on_page, black = c.read(np.clip(rgb, 0, 1).astype(np.float32), st[there]) * 255, c.read(np.clip(kk, 0, 1).astype(np.float32), st[there])
            if piece.extra.get('inside') is not None:
                deep = p['chart'][faces[of[there], 0] - count[i]] == 1
                on_page[deep] *= .40
                black[deep] *= ramp(paint.cut(st[there][deep], 80, 1.4, 3), .10, .16)
            base[seen[there]], ink[seen[there]] = on_page, black
            say(piece.name, (c.w, c.h))
            dress._sheets.clear()
            del c, rgb, kk
            gc.collect()
        np.save(out + '/base_raw.npy', base.astype(np.float16)); np.save(out + '/ink_raw.npy', ink.astype(np.float16))
        empty = np.ones(SIZE * SIZE, bool)
        empty[seen] = False
        near = ndimage.distance_transform_edt(empty.reshape(SIZE, SIZE), return_distances=False, return_indices=True)
        base, ink = base.reshape(SIZE, SIZE, 3)[near[0], near[1]], ink.reshape(SIZE, SIZE)[near[0], near[1]]
        Image.fromarray((np.clip(base, 0, 255) + .5).astype(np.uint8)).save(out + '/base.png')
        Image.fromarray((np.clip(ink, 0, 1) * 255 + .5).astype(np.uint8)).save(out + '/ink.png')
        keep = dict(names=[p['piece'].name for p in parts], count=count, P=np.concatenate([p['P0'] for p in parts]) / k, N=np.concatenate([p['N0'] for p in parts]), T=np.concatenate([p['T0'] for p in parts]), F=faces,
                    uv=np.column_stack([points[:, 0] / SIZE, 1 - points[:, 1] / SIZE]), bones=[b for p in parts for b in p['bones']])
        pickle.dump(keep, open(f'{out}/{self.name}.pickle', 'wb'))
        say('done')
