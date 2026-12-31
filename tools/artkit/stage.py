"""A place for the expedition put together from DD2's scenery: what stands in it, its light, its haze, its floor, what glows.

    python stage.py look <file.py> <region/place> <out.png> [camera x,…] [scale]     how it will be seen, in half a minute
    python stage.py bake <file.py> <packs> <out folder> <region> [place…]           the files the mod reads (all without a name)
    python stage.py camp <file.py> <packs> <out folder> <region>                    its camp, for the pack of that name

The file has REGIONS: region -> {name: a function that gives a `Stage`}. Measures are the places' own (things.py): the party stands on
z = 0, the camera at z = -23 sees y from -.4 to 6.8 there and more behind; a room is seen from x = 0, a hall from -14 to 14
with the party a third from the left.
"""
import importlib.util
import json
import os
import sys

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage

import fresh
import ground
import soft
from things import Mesh, Paint, Thing

HALL = (-14., 14.)
AHEAD = 3.6                             # in a hall the middle of the picture is so far to the right of the party


class Haze:
    """Air that takes on a colour with distance. near, far: where it begins and where nothing else is left; most: how much of
    it there; low, high: how thick it lies on the ground and up to where."""

    def __init__(self, colour, near=6., far=70., most=.95, low=0., high=3., power=1.):
        self.colour, self.near, self.far, self.most = np.array(colour, np.float32), near, far, most
        self.low, self.high, self.power = low, high, power

    def share(self, p):
        k = np.clip((p[:, 2] - self.near) / (self.far - self.near), 0, 1) ** self.power * self.most
        ground_ = self.low * np.clip(1 - p[:, 1] / self.high, 0, 1) * np.clip((p[:, 2] - 1) / 6, 0, 1)
        return np.clip(1 - (1 - k) * (1 - ground_), 0, 1)[:, None].astype(np.float32)

    def over(self, colour, p):
        """colour: linear."""
        k = self.share(p)
        return colour * (1 - k) + fresh.linear(self.colour) * k


class Glow:
    """A halo about a flame, facing us; a pool of light on the ground."""

    def __init__(self, at, radius, colour, flat=False):
        self.at, self.radius, self.colour, self.flat = at, radius, colour, flat

    def shape(self):
        return fresh.halo(self.at, self.radius, around_=36 if self.flat else 40, flat=self.flat)


class Fire:
    """A flame that burns: where its foot is, how tall."""

    def __init__(self, at, tall, bright=1.36):
        self.at, self.tall, self.bright = at, tall, bright


class Card:
    """A picture (RGBA) that stands across the view: x from, to; y from, to; z; what it is called; its colour."""

    def __init__(self, picture, x, y, z, name='Painted.Mist', colour=(1, 1, 1, 1)):
        self.picture, self.x, self.y, self.z, self.name, self.colour = picture, x, y, z, name, colour


class Shaft:
    """A beam of light between four corners (low left, low right, high right, high left), strongest along its middle."""

    def __init__(self, corners, colour):
        self.corners, self.colour = corners, colour

    def shape(self, n=12):
        a, b, c, d = (np.array(p, float) for p in self.corners)
        points, uv, faces = [], [], []
        for i in range(n + 1):
            t = i / n
            for p, q, fade in ((a, b, .0), (a * .7 + d * .3, b * .7 + c * .3, .7), (d * .7 + a * .3, c * .7 + b * .3, 1.), (d, c, .75)):
                points.append(p + (q - p) * t)
                uv.append((np.sin(np.pi * t) ** 1.6 * fade, 1.))
        for i in range(n):
            for k in range(3):
                q = i * 4 + k
                faces += [(q, q + 4, q + 5), (q, q + 5, q + 1)]
        return np.array(points, np.float32), np.array(uv, np.float32), np.array(faces, np.int32)


class Borrowed:
    """A part of a place that is finished, under its own light: its name, shape, picture's file, colour, and whether one sees
    through it."""

    def __init__(self, name, points, uv, faces, file, colour, blend):
        self.name, self.points, self.uv, self.faces, self.file, self.colour, self.blend = name, points, uv, faces, file, colour, blend


def borrow(packs, place, wanted, least=.1):
    """Of a finished place ("camp/dd2_city") every piece, solid or glow, for which wanted(low corner, high corner) holds. Not its
    ground: what does not rise above `least` stays where it is."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    from place import Place
    pack, file = place.split('/')
    whole, out = Place(packs, pack, file + '.gltf'), []
    for part in whole.parts:
        colour = whole.gltf['materials'][part.source['material']]['pbrMetallicRoughness'].get('baseColorFactor', [1, 1, 1, 1])
        if not part.solid:
            a, b = part.points.min(0), part.points.max(0)
            if part.name.split('.')[1] not in ('Firmament', 'Skyline', 'Smoke', 'Mist') and wanted(a, b):
                out.append(Borrowed(part.name, part.points, part.uv, part.faces, part.image, colour, True))
            continue
        weld = np.unique(np.round(part.points, 3), axis=0, return_inverse=True)[1].reshape(-1)
        f = weld[part.faces]
        graph = coo_matrix((np.ones(len(f) * 2), (np.r_[f[:, 0], f[:, 1]], np.r_[f[:, 1], f[:, 2]])), (weld.max() + 1,) * 2)
        piece = connected_components(graph, directed=False)[1][f[:, 0]]
        keep = np.zeros(len(f), bool)
        for i in np.unique(piece):
            mine = piece == i
            p = part.points[part.faces[mine]].reshape(-1, 3)
            a, b = p.min(0), p.max(0)
            keep[mine] = b[1] > least and wanted(a, b)
        if keep.any():
            used, back = np.unique(part.faces[keep], return_inverse=True)
            out.append(Borrowed(part.name, part.points[used], part.uv[used], back.reshape(-1, 3)[:, ::-1], part.image, colour, False))      # Place turns x round and leaves the corners' order
    return out


def behind(packs, place, kinds=('Firmament', 'Skyline', 'Smoke'), mist=99.):
    """What hangs behind a finished place (its sky, its far drawings, and its mist from the depth `mist` on), for another place of the same
    region: the same pictures, which the game then holds once."""
    from place import Place
    pack, file = place.split('/')
    whole, out = Place(packs, pack, file + '.gltf'), []
    for part in whole.parts:
        kind = part.name.split('.')[1]
        if kind in kinds or kind == 'Mist' and part.points[:, 2].min() >= mist:
            colour = whole.gltf['materials'][part.source['material']]['pbrMetallicRoughness'].get('baseColorFactor', [1, 1, 1, 1])
            out.append(Borrowed(part.name, part.points, part.uv, part.faces, part.image, colour, True))
            out[-1].whole = whole
    return out


class Ground:
    """A level floor from x0 to x1, painted by one of ground.py's functions on papers of its own."""

    def __init__(self, x0, x1, kind='slabs', seed=1, gloss=.32, height=0., bands=((-4.6, 5.2, 1.7), (5.2, 88., 1.35)), warm=(1., .22, .07), **how):
        self.x0, self.x1, self.kind, self.seed, self.gloss, self.height = x0, x1, kind, seed, gloss, height
        self.bands, self.how, self.warm = bands, how, np.array(warm, np.float32)


class Stage:
    """thing: all that stands; sky: rows of (height, colour), height 0 at the picture's top and 1 at the horizon; ends: the
    colour of what the camera sees beyond everything."""

    def __init__(self, thing, light, haze, sky, floor, hall=False, glows=(), fires=(), shafts=(), cards=(), role='any', width=19.2,
                 pages=1, clouds=None, party=1., rim=((0, 0, 0), (.95, .2, .3)), borrowed=(), hearth=0):
        """party: how bright the party stands there; rim: a light from behind on either side of them, and where from; borrowed: parts
        of finished places; hearth: how much of a hundred everything near flickers with the fire of a camp."""
        self.borrowed, self.hearth = list(borrowed), hearth
        self.thing, self.light, self.haze, self.sky, self.floor, self.hall = thing, light, haze, sky, floor, hall
        self.glows, self.fires, self.shafts, self.cards = list(glows), list(fires), list(shafts), list(cards)
        self.role, self.width, self.pages, self.clouds, self.party, self.rim = role, width, pages, clouds, party, rim
        self.stars, self.hung = 0, []       # how many stars stand in the sky; what else: (its middle x, y, how wide, turned by, its picture, its cover)
        self._rays = None
        self.loop = self.every = self.moves = None
        self.behind = []                    # sky and far drawings of a finished place (`behind`), in place of a sky of its own
        self.film = None                    # the file of a fire film that lies in the pack already (16 x 16 drawings, loops of 64)
        self.whole = None                   # a finished place that burns with it, for the preview
        self.harsh = None                   # DD1's hard light over all of it (harsh.Harsh)
        self.detail = 1.3                   # how many dots of its page a pixel of a 1920 wide picture gets, where DD2's paint has as many and the page has room

    def endless(self, far, every, squares, moves):
        """A hall that stands behind itself (ExpeditionViewStage.Endless): `thing` is one piece of it, 28 m long, and is put on both sides of itself for its light and its shadows. far: what
        stands once along the whole way, 18 m off and more. every: metres for a square of the map, squares: how many there are. moves: the middle (x, y) of what hangs in the sky, how far to
        the right of the view's middle it stands at first and at last, and how many times as large it is then."""
        long = HALL[1] - HALL[0]
        near, beside = self.thing, [Thing([]), Thing([])]
        for k, side in enumerate((-long, long)):
            beside[k] = near.at(x=side)
            self.light.lamps += [fresh.Lamp(l.at + np.array([side, 0, 0], np.float32), l.colour, l.reach, l.size, l.wrap) for l in self.light.lamps[:len(self.light.lamps) // (k + 1)]]
        self.loop, self.every, self.moves = (near, far, beside), every, moves
        self.along = np.arange(HALL[0], HALL[0] + max(1, round(every * squares / long)) * long + .01, 6.) + AHEAD
        self.thing = near + beside[0] + beside[1] + far
        return self

    @property
    def eyes(self):
        if self.loop:
            return tuple(np.arange(HALL[0] - 12., HALL[1] + 12.01, 2.))
        return tuple(np.arange(HALL[0], HALL[1] + 1.01, 2.) + AHEAD) if self.hall else (-1.2, -.5, 0., .5, 1.2)

    @property
    def solid(self):
        return [m for m in self.thing.meshes if not m.paint.cut]

    @property
    def rays(self):
        if self._rays is None:
            self._rays = soft.Rays(np.concatenate([m.points[m.faces].reshape(-1, 9) for m in self.solid if not m.paint.ink]))
        return self._rays

    def sky_at(self, row):
        """The sky's colour at a row of the picture, 0 its top and 1 the horizon."""
        at = np.array([s[0] for s in self.sky], np.float32)
        return np.stack([np.interp(row, at, np.array([s[1][c] for s in self.sky], np.float32)) for c in range(3)], -1).astype(np.float32)

    def mirrored(self, p):
        """What a mirror lying at p would show to the camera straight before it (sRGB)."""
        way = np.stack([np.zeros(len(p)), np.full(len(p), 4.5) - p[:, 1], p[:, 2] + 23], 1).astype(np.float32)
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        far, hit = self.rays.reach(p.astype(np.float32) + [0, .02, 0], way, far=200., which=True)
        rise = 230 - way[:, 1] / np.maximum(way[:, 2], 1e-3) * 2300
        out = self.sky_at(rise / 230)
        first = 0
        for m in self.solid:
            mine = np.flatnonzero((hit >= first) & (hit < first + len(m.faces)) & (far < 199))
            if len(mine):
                f = m.faces[hit[mine] - first]
                q = p[mine] + way[mine] * far[mine][:, None]
                a, b, c = (m.points[f[:, i]] for i in range(3))
                n = np.cross(b - a, c - a)
                whole = np.maximum((n * n).sum(1), 1e-12)
                v = (np.cross(q - a, c - a) * n).sum(1) / whole
                w = (np.cross(b - a, q - a) * n).sum(1) / whole
                uv = m.uv[f[:, 0]] * (1 - v - w)[:, None] + m.uv[f[:, 1]] * v[:, None] + m.uv[f[:, 2]] * w[:, None]
                s, ty, ox, oy = m.paint.tiling
                colour = fresh.linear(soft.sample(fresh.texture(m.paint), uv[:, 0] * s + ox, uv[:, 1] * ty + oy)[:, :3] / 255)
                out[mine] = fresh.shown(self.haze.over(colour * fresh.linear(np.array(m.paint.tint, np.float32)) * .9, q.astype(np.float32)))
            first += len(m.faces)
        return out

    def papers(self, fine=1., count=48, many=10):
        """The floor: [(sheet, its picture in sRGB without haze, cards that stand on it)]. fine: dots against the final ones."""
        g, out = self.floor, []
        for k, (near, far, dots) in enumerate(g.bands):
            sheet = ground.Sheet(g.x0, g.x1, near, far, dots * fine)
            if g.kind == 'drawn':                                                     # one of DD1's own paintings, light and all (drawn.py)
                rough = ground.Sheet(g.x0, g.x1, near, far, .22)
                x, z = np.meshgrid(rough.x, rough.z)
                p = np.stack([x.ravel(), np.full(x.size, g.height), z.ravel()], 1).astype(np.float32)
                light = self.light.lamplight(self.rays, p, np.tile(np.array([[0, 1, 0]], np.float32), (len(p), 1)), many).reshape(*x.shape, 3)
                body = fresh.linear(g.how['paint'](*np.meshgrid(sheet.x, sheet.z))) * (1 + ground.enlarge(rough, light, sheet) * g.how.get('lamps', .5))
                out.append((sheet, fresh.shown(body.astype(np.float32)), []))
                continue
            rough = ground.Sheet(g.x0, g.x1, near, far, .22)
            x, z = np.meshgrid(rough.x, rough.z)
            p = np.stack([x.ravel(), np.full(x.size, g.height), z.ravel()], 1).astype(np.float32)
            up = np.tile(np.array([[0, 1, 0]], np.float32), (len(p), 1))
            light = self.light.on(self.rays, p, up, count, many).reshape(*x.shape, 3)
            shine = fresh.linear(self.mirrored(p)).reshape(*x.shape, 3)
            shine = np.stack([ndimage.gaussian_filter(shine[..., c], (1.1, 1.5)) for c in range(3)], 2)
            paint, ink, things, burn, sheen = getattr(ground, g.kind)(sheet, g.seed + 1000 * k, **g.how)
            colour, there = things.lying()
            clear = ground.clear(sheet.z, (7., 45., .7))[:, None, None]
            paint = paint * (1 - ink[..., None]) + ground.INK * ink[..., None]
            paint = paint * (1 - there) + colour * things.earth * there
            mean = paint.reshape(-1, 3).mean(0)
            paint = mean + (paint - mean) * clear
            body = fresh.linear(np.clip(paint, 0, 1.6)) * ground.enlarge(rough, light, sheet)
            grazing = np.clip(.45 + sheet.z / 34, .4, 1.15)[:, None]                  # a floor mirrors more the flatter one looks at it
            body = body + ground.enlarge(rough, shine, sheet) * (g.gloss * grazing * sheen * (1 - there[..., 0]))[..., None]
            body = body + burn[..., None] * fresh.linear(g.warm)
            if self.harsh:
                body = self.harsh.ground_(sheet, body, rough, light)
            if self.loop:
                body = ground.torn(sheet, body, fresh.linear(g.warm), g.seed)
            cards = things.cards(1.8)
            if self.harsh:                                                                # no pebble shines in the dark, or on DD1's own ground
                cards = [c for c in cards if self.harsh.keeps(c.x, c.z)]
            for card in cards:
                card.colour = fresh.shown(fresh.linear(np.clip(card.colour * things.earth, 0, 1)) * rough.at(light, card.x, card.z))
                card.y = g.height
            out.append((sheet, fresh.shown(body.astype(np.float32)), cards))
        return out


def strips(sheet, height=0., every=7.):
    """A sheet's floor as a mesh: thin strips, for a paper is even in rows of the picture and not in depth."""
    n = max(2, int(np.ceil((sheet.bottom - sheet.top) / every)))
    rows = np.linspace(sheet.top, sheet.bottom, n + 1)
    z = ground.depth(rows)
    v = (rows - sheet.top) / (sheet.bottom - sheet.top)
    points = np.array([(x, height, d) for d in z for x in (sheet.x0, sheet.x1)], np.float32)
    uv = np.array([(u, 1 - t) for t in v for u in (0, 1)], np.float32)
    faces = np.array([t for i in range(n) for a in [2 * i] for t in ((a, a + 1, a + 3), (a, a + 3, a + 2))], np.int32)
    return points, uv, faces


class _Shown:
    """A picture that is a paint already."""

    def __init__(self, picture):
        self.assets_file, self.path_id = self, id(self)
        self.image = Image.fromarray((np.clip(picture, 0, 1) * 255 + .5).astype(np.uint8))

    def read(self):
        return self


def glimpse(stage, x=0., scale=.5, rows=720, floor=None, count=20, many=4):
    """What the camera at x sees. floor: papers made before."""
    w, h = int(1920 * scale), int(rows * scale)
    floor = stage.papers(scale * .8, 24, 6) if floor is None else floor
    laid = []
    for sheet, picture, cards in floor:
        points, uv, faces = strips(sheet, stage.floor.height)
        uv[:, 1] = uv[:, 1] * (1 - 2 / picture.shape[0]) + 1 / picture.shape[0]           # not the other end of the paper
        for side in (-28., 0., 28.) if stage.loop else (0.,):
            laid.append(Mesh(points + np.array([side, 0, 0], np.float32), uv, np.tile(np.array([[0, 1, 0]], np.float32), (len(points), 1)), faces, Paint(_Shown(picture), glow=1.), 'floor'))
    y = (np.arange(h) + .5) / scale
    out = np.repeat(stage.sky_at(y / 230)[:, None], w, 1).astype(np.float32)
    if stage.harsh:
        v, u = np.meshgrid(y, (np.arange(w) + .5) / scale + x * 2300 / 83., indexing='ij')
        out = fresh.shown(stage.harsh.behind(u, v))
    elif stage.stars or stage.clouds:
        card = firmament(stage).picture[..., :3]
        up, across = 4.5 + (230 - y) / 2300 * 120, x + ((np.arange(w) + .5) / scale - 960) / 2300 * 120
        v, u = np.meshgrid((43. - up) / 65. * card.shape[0] - .5, (across + 125.) / 260. * card.shape[1] - .5, indexing='ij')
        out = np.stack([ndimage.map_coordinates(card[..., k], [v, u], order=1, mode='nearest') for k in range(3)], -1).astype(np.float32)
    seen = soft.Picture(w, h)
    firsts = [(seen.draw(fresh.placed(m.points, x, scale), m.faces), m) for m in stage.solid + laid]

    def paint(m, picture, mine, first):
        f, b = m.faces[picture.face[mine] - first], picture.bary[mine][:, :, None]
        uv, n, p = (m.uv[f] * b).sum(1), (m.normals[f] * b).sum(1), (m.points[f] * b).sum(1).astype(np.float32)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        s, ty, ox, oy = m.paint.tiling
        c = soft.sample(fresh.texture(m.paint), uv[:, 0] * s + ox, uv[:, 1] * ty + oy) / 255
        lit = 1.
        if m.paint.lamps:
            lit = 1 + stage.light.lamplight(stage.rays, p, n.astype(np.float32), many) * m.paint.lamps
        elif m.paint.glow < 1:
            lit = stage.light.on(stage.rays, p, n.astype(np.float32), count, many)
            lit = lit * (1 - m.paint.glow) + m.paint.glow
        body = fresh.linear(c[:, :3]) * fresh.linear(np.array(m.paint.tint, np.float32))
        if stage.harsh:
            return fresh.shown(stage.harsh.veiled(body, p, stage.haze) if m.name == 'floor' else stage.harsh.over(body, lit, p, n, stage.haze)), c[:, 3]
        return fresh.shown(stage.haze.over(body * lit, p)), c[:, 3]
    for first, m in firsts:
        mine = (seen.face >= first) & (seen.face < first + len(m.faces))
        if mine.any():
            out[mine] = paint(m, seen, mine, first)[0]
    clear = [(m.points[m.faces][:, :, 2].mean(), m) for m in stage.thing.meshes if m.paint.cut]
    clear += [(float(b.points[:, 2].mean()), b) for b in ([] if stage.harsh else stage.behind)]
    clear += [(g.at[2], g) for g in stage.glows + stage.fires] + [(np.mean([c[2] for c in s.corners]), s) for s in stage.shafts]
    for _, m in sorted(clear, key=lambda pair: -pair[0]):
        if isinstance(m, Fire):
            if stage.film:
                _burn(stage, m, out, seen, x, scale, w, h)
            continue
        if isinstance(m, Borrowed):
            sheet = soft.Picture(w, h)
            sheet.draw(fresh.placed(m.points, x, scale), m.faces)
            mine = (sheet.face >= 0) & (sheet.depth < seen.depth)
            if mine.any():
                uv = (m.uv[m.faces[sheet.face[mine]]] * sheet.bary[mine][:, :, None]).sum(1)
                c = soft.sample(m.whole.paint(m.file), uv[:, 0], 1 - uv[:, 1]).astype(np.float32) / 255 * np.array(m.colour, np.float32)
                out[mine] = out[mine] * (1 - c[:, 3:]) + c[:, :3] * c[:, 3:]
            continue
        if isinstance(m, (Glow, Shaft)):
            points, uv, faces = m.shape()
            sheet = soft.Picture(w, h)
            sheet.draw(fresh.placed(points, x, scale), faces)
            mine = (sheet.face >= 0) & (sheet.depth < seen.depth)
            a = (uv[:, 0][faces[sheet.face[mine]]] * sheet.bary[mine]).sum(1)[:, None] * m.colour[3]
            out[mine] = out[mine] * (1 - a) + np.array(m.colour[:3], np.float32) * a
            continue
        sheet = soft.Picture(w, h)
        sheet.draw(fresh.placed(m.points, x, scale), m.faces)
        mine = (sheet.face >= 0) & (sheet.depth < seen.depth)
        if mine.any():
            c, a = paint(m, sheet, mine, 0)
            a = np.clip((a - .5) * 1.7 + .5, 0, 1)[:, None]
            out[mine] = out[mine] * (1 - a) + c * a
    return Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8))


def _burn(stage, fire, out, seen, x, scale, w, h):
    """One drawing of a flame into the preview."""
    whole = stage.whole or stage.behind[0].whole
    points, uv, faces = flames([fire])
    sheet = soft.Picture(w, h)
    sheet.draw(fresh.placed(points, x, scale), faces)
    mine = (sheet.face >= 0) & (sheet.depth < seen.depth)
    if stage.film and mine.any():
        at = (uv[faces[sheet.face[mine]]] * sheet.bary[mine][:, :, None]).sum(1)
        cell = np.floor(at[:, 0])
        u, v = (cell % 16 + at[:, 0] - cell) / 16, (np.floor(cell / 16) + at[:, 1]) / 16
        c = soft.sample(whole.paint(stage.film), u, 1 - v).astype(np.float32) / 255
        out[mine] = out[mine] * (1 - c[:, 3:]) + np.clip(c[:, :3] * fire.bright, 0, 1) * c[:, 3:]


def load(file):
    sys.path.insert(0, os.path.dirname(os.path.abspath(file)))
    spec = importlib.util.spec_from_file_location('places', file)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def look(module, stage, place, out, at=(0.,), scale=.5):
    floor = stage.papers(scale * .8, 24, 6)
    pictures = [glimpse(stage, x + (AHEAD if stage.hall else 0), scale, floor=floor) for x in at]
    w, h = pictures[0].size
    page = Image.new('RGB', (w, (h + 4) * len(pictures)))
    for i, p in enumerate(pictures):
        page.paste(p, (0, i * (h + 4)))
    page.save(out)
    if stage.harsh:
        import harsh
        print(place, *harsh.measured(pictures[0]))
    print(place, sum(len(m.faces) for m in stage.thing.meshes), 'triangles', page.size)


# ---- the files the mod reads ----

LEFT, RIGHT = -1, 1
OVER = 96                               # so many dots two strips of a long floor have in common


def flames(fires, bright=1.):
    """The flames of one cluster as one shape: two leaves each, none in step with another."""
    points, uv, faces = [], [], []
    for n, fire in enumerate(fires):
        x, y, z = fire.at
        for k, (wide, high, dx, dz, start, flip) in enumerate(((.80, 1., .02, 0., 7, False), (.95, .88, -.06, -.05, 38, True))):
            w, h = wide * fire.tall / 2, high * fire.tall
            dx, dz, start = dx * fire.tall, dz * fire.tall, (start + n * 11) % 64
            points += [(x + dx - w, y, z + dz), (x + dx + w, y, z + dz), (x + dx + w, y + h, z + dz), (x + dx - w, y + h, z + dz)]
            a, b = (start + .999, start + .001) if flip else (start + .001, start + .999)
            uv += [(a, .999), (b, .999), (b, .001), (a, .001)]
            q = len(points) - 4
            faces += [(q, q + 1, q + 2), (q, q + 2, q + 3)]
    return np.array(points, np.float32), np.array(uv, np.float32), np.array(faces, np.int32)


def clusters(fires, near=1.6):
    """Flames that stand together, for they are drawn together."""
    left, out = list(fires), []
    while left:
        mine = [left.pop(0)]
        for f in list(left):
            if any(np.linalg.norm(np.subtract(f.at, g.at)) < near for g in mine):
                mine.append(f)
                left.remove(f)
        out.append(mine)
    return out


def quad(card):
    (a, b), (c, d), z = card.x, card.y, card.z
    return [(a, c, z), (b, c, z), (b, d, z), (a, d, z)], [(0, .998), (1, .998), (1, .002), (0, .002)], [(0, 1, 2), (0, 2, 3)]


def firmament(stage, seed=5):
    """The sky as one card far away, its clouds drawn with a broad pen."""
    if stage.harsh:
        c, (x0, y0, k) = stage.harsh.card
        z, (h, w) = 60., c.shape[:2]
        x, y = (np.array([x0, x0 + w / k]) - 960) / 2300 * (z + 23), 4.5 - (np.array([y0 + h / k, y0]) - 230) / 2300 * (z + 23)
        c = cv2.resize(fresh.shown(c).astype(np.float32), (4096, 1024), interpolation=cv2.INTER_AREA)          # a paint has sides of 2 to the n
        return Card(np.dstack([c, np.ones((1024, 4096), np.float32)]), tuple(x), tuple(y), z, 'Painted.Firmament')
    w, h, z = 4096, 1024, 97.
    x, y = (-125., 135.), (-22., 43.)
    up = y[1] + (np.arange(h) + .5) / h * (y[0] - y[1])
    picture = np.repeat(stage.sky_at((230 - (up - 4.5) / (z + 23) * 2300) / 230)[:, None], w, 1)
    if stage.clouds:
        colour, much = stage.clouds
        r = np.random.default_rng(seed)

        def noise(wide, tall, octaves):
            out = 0
            for k in range(octaves):
                grid = r.random((64, 128)).astype(np.float32)
                v, u = np.meshgrid((np.arange(h) + .5) / h * 65 / tall * 2 ** k + 7 * k, (np.arange(w) + .5) / w * 260 / wide * 2 ** k + 3 * k, indexing='ij')
                out = out + ndimage.map_coordinates(grid, [v, u], order=2, mode='grid-wrap', prefilter=False) * .5 ** k
            return out / sum(.5 ** k for k in range(octaves))
        n = noise(46, 9, 5)
        low = ground.even(n)
        rim = np.clip(low - np.roll(low, 6, 0), 0, 1) * 9
        much = much * np.clip((1.04 - (230 - (up - 4.5) / (z + 23) * 2300) / 230) / .34, 0, 1)[:, None, None]     # none where the ground ends: it would show its edge
        body = ground.ramp(low, .46, .62)[..., None]
        picture = picture * (1 - body * much * .55) + np.array(colour, np.float32) * (np.clip(rim, 0, 1) * ground.ramp(low, .42, .55))[..., None] * much * .5
    if stage.stars:
        # few of them large, the large ones with four rays; fewer where the glow at the horizon is
        r = np.random.default_rng(seed + 77)
        for _ in range(stage.stars):
            cx, cy, big = r.uniform(4, w - 4), h * r.random() ** 1.35, r.random() ** 7
            colour = np.array([(1., .92, .80), (1., .74, .62), (.88, .80, 1.)][int(r.choice(3, p=(.55, .3, .15)))], np.float32) * (.35 + .65 * r.random())
            reach = int(3 + 15 * big)
            x0, y0 = int(cx) - reach, int(cy) - reach
            v, u = np.mgrid[max(0, y0):min(h, y0 + 2 * reach + 1), max(0, x0):min(w, x0 + 2 * reach + 1)].astype(np.float32)
            u, v = np.abs(u - cx), np.abs(v - cy)
            body = np.exp(-(u * u + v * v) / (2 * (.62 + 1.7 * big) ** 2))
            rays = (np.exp(-v / .8) * np.clip(1 - u / reach, 0, 1) ** 2 + np.exp(-u / .8) * np.clip(1 - v / reach, 0, 1) ** 2) * min(1., big * 6)
            part = picture[max(0, y0):min(h, y0 + 2 * reach + 1), max(0, x0):min(w, x0 + 2 * reach + 1)]
            part += np.clip(body + .8 * rays, 0, 1)[..., None] * (colour - part)
    for cx, cy, wide, turned, what, cover in stage.hung:
        rows, columns = what.shape[:2]
        k = wide / columns * w / 260
        to = cv2.getRotationMatrix2D((columns / 2, rows / 2), turned, k)
        to[:, 2] += [(cx - x[0]) / 260 * w - columns / 2, (y[1] - cy) / 65 * h - rows / 2]
        there = cv2.warpAffine(cover.astype(np.float32), to, (w, h), flags=cv2.INTER_AREA)[..., None]
        picture = picture * (1 - there) + cv2.warpAffine(what.astype(np.float32), to, (w, h), flags=cv2.INTER_AREA) * there
    return Card(np.dstack([picture, np.ones((h, w), np.float32)]), x, y, z, 'Painted.Firmament')


def party_light(stage, step=.5):
    """What falls on the party, for light.json: the air's colour, and a light from either side."""
    x = np.arange(*((-18., 18.01) if stage.hall else (-8., 8.01)), step)
    p = np.stack([x, np.full(len(x), 1.7), np.full(len(x), -.1)], 1).astype(np.float32)
    on = {k: stage.light.on(stage.rays, p, np.tile(np.array([n], np.float32), (len(p), 1)), 128, 24) for k, n in
          dict(front=(0, .25, -.97), right=(.95, .1, -.3), left=(-.95, .1, -.3)).items()}
    whole = (on['right'] + on['left']) / 2 * .5 + on['front'] * .5
    lum = whole @ np.array([.2126, .7152, .0722], np.float32)
    usual = np.median(lum)
    air = whole / lum[:, None]
    air = (air * .45 + .55) * (np.clip(lum / usual, .6, 1.6) ** .5)[:, None] * stage.party
    out = [float(x[0]), step]
    for i in range(len(x)):
        out += [round(float(v), 3) for v in np.clip(air[i], .3, 3.)]
        for side, key in ((RIGHT, 'right'), (LEFT, 'left')):
            more = np.clip(on[key][i] - on['front'][i] * .8, 0, None) / usual * .75
            rim, (rx, ry, rz) = stage.rim
            whole_ = more + np.array(rim, np.float32)
            share = whole_.max() and float(np.max(rim) / whole_.max())
            way = np.array([.95, .1, -.28]) * (1 - share) + np.array([rx, ry, rz]) * share
            way /= np.linalg.norm(way)
            out += [round(float(v), 3) for v in np.clip(whole_, 0, 6)] + [round(float(way[0] * side), 3), round(float(way[1]), 3), round(float(way[2]), 3)]
    return out


def bake(stage, packs, folder, name, page=4096, say=print):
    """Writes one place; returns its line for view.json and its light."""
    import floors
    import gates
    import grade
    out = fresh.Glb(folder, name)
    true = grade.known() if getattr(stage, 'true', False) else None                       # its colours are to be seen as they are painted
    assert true or not getattr(stage, 'true', False), 'DD2_TABLE names no colour table (grade.py)'
    print_ = lambda picture, *how: fresh.paint_file(true.page(picture) if true else picture, *how)
    shone = lambda colour: (*(float(c) for c in true.before(np.array(colour[:3], np.float32))), *colour[3:]) if true else colour
    paper = lambda picture: out.picture(print_((np.clip(picture, 0, 1) * 255 + .5).astype(np.uint8)))
    heaven = None
    if stage.behind and not stage.harsh:
        heaven = max(stage.behind, key=lambda b: b.points[:, 2].mean())
        out.add(heaven.name, heaven.points, heaven.uv, heaven.faces, out.known(heaven.file), heaven.colour, blend=True, both=True)
    else:
        sky = firmament(stage)
        out.add(sky.name, *quad(sky), paper(sky.picture), blend=True, both=True)
    # the floor: papers cut into strips on one page
    laid, standing = floors.Page(), []
    shapes = []
    for sheet, picture, cards in stage.papers():
        points, uv, faces = strips(sheet, stage.floor.height)
        rows = ground.row(points[:, 2])
        p = np.stack([np.zeros(sheet.height), np.full(sheet.height, stage.floor.height), sheet.z], 1).astype(np.float32)
        veil = stage.haze.share(p)[:, None]
        if stage.harsh:
            x, z = np.meshgrid(sheet.x, sheet.z)
            q = np.stack([x.ravel(), np.full(x.size, stage.floor.height), z.ravel()], 1).astype(np.float32)
            picture = fresh.shown(stage.harsh.veiled(fresh.linear(picture).reshape(-1, 3), q, stage.haze)).reshape(picture.shape)
        else:
            picture = fresh.shown(fresh.linear(picture) * (1 - veil) + fresh.linear(stage.haze.colour) * veil)
        for start in range(0, max(1, sheet.width - OVER), floors.WIDE - OVER):
            strip = picture[:, start:start + floors.WIDE]
            corner = laid.put(strip)
            a = sheet.x0 + (start + (OVER / 2 if start else 0)) / (100 * sheet.fine)
            last = start + floors.WIDE >= sheet.width
            b = sheet.x1 if last else sheet.x0 + (start + floors.WIDE - OVER / 2) / (100 * sheet.fine)
            q = points.copy()
            q[0::2, 0], q[1::2, 0] = a, b
            at = sheet.dots(q) - [start, 0] + corner
            shapes.append((q, at, faces))
        for card in cards:
            card.veil = float(stage.haze.share(np.array([[card.x, 0, card.z]], np.float32))[0, 0])
            card.colour = fresh.shown(fresh.linear(card.colour) * (1 - card.veil) + fresh.linear(stage.haze.colour) * card.veil)
            standing.append(card)
    standing.sort(key=lambda c: -c.z)
    shelf, x, tall, where = [], 0, 0, {}

    def close():
        nonlocal shelf, x, tall
        if shelf:
            colour, cover = np.zeros((tall, floors.WIDE, 3), np.float32), np.zeros((tall, floors.WIDE, 1), np.float32)
            for card, at in shelf:
                h, w = card.cover.shape[:2]
                colour[:h, at:at + w], cover[:h, at:at + w] = card.colour, card.cover
            corner = laid.put(colour, cover)
            for card, at in shelf:
                where[id(card)] = (at, corner[1])
            shelf, x, tall = [], 0, 0
    for card in sorted(standing, key=lambda c: -c.cover.shape[0]):
        h, w = card.cover.shape[:2]
        if x + w + 4 > floors.WIDE:
            close()
        shelf.append((card, x + 2))
        x, tall = x + w + 4, max(tall, h)
    close()
    whole = laid.picture()
    whole = np.pad(whole, ((0, -whole.shape[0] % 32), (0, 0), (0, 0)), 'edge')                # the smaller sizes want whole blocks too
    size = np.array([floors.WIDE, whole.shape[0]], np.float32)
    floor_page = out.picture(print_(whole, floors.MIPS))
    first = np.cumsum([0] + [len(q) for q, _, _ in shapes])
    flip = lambda uv: np.column_stack([uv[:, 0] / size[0], uv[:, 1] / size[1]])
    out.add(f'Painted.Hearth.{stage.hearth}.floor' if stage.hearth else 'Painted.Floor', np.concatenate([q for q, _, _ in shapes]), flip(np.concatenate([a for _, a, _ in shapes])),
            np.concatenate([f + k for (_, _, f), k in zip(shapes, first)]), floor_page)
    clear = []                          # what one sees through, drawn from the farthest to the nearest
    if standing:
        points, uv, faces = [], [], []
        for card in standing:
            h, w = card.cover.shape[:2]
            dots = 1.8 * 23 / (card.z + 23) * 100
            left, low = card.x + card.left / 100, card.y + card.low / 100
            u, v = where[id(card)]
            k = len(points)
            points += [(left, low, card.z), (left, low + h / dots, card.z), (left + w / dots, low + h / dots, card.z), (left + w / dots, low, card.z)]
            uv += [(u, v + h), (u, v), (u + w, v), (u + w, v + h)]
            faces += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
        clear.append((float(np.median([c.z for c in standing])) + 30, ('Painted.Floor.cards', points, flip(np.array(uv, np.float32)), faces, floor_page)))
    # what stands: one page for all of it, or one for what is near and one for what is far
    t = stage.thing
    parts = [t]
    if stage.pages > 1:
        z = np.array([m.points[m.faces][:, :, 2].min() for m in t.meshes])
        cut = 9.
        parts = [Thing([m for m, k in zip(t.meshes, z) if k < cut]), Thing([m for m, k in zip(t.meshes, z) if k >= cut])]
    if stage.loop:
        parts = [stage.loop[0], stage.loop[1]]
    for k, part in enumerate(parts):
        rest = [q for q in parts if q is not part] if not stage.loop else stage.loop[2] if k == 0 else []
        baked = kept(part, rest, stage, page, say, tuple(stage.along) if stage.loop and k else stage.eyes)
        sheet = out.picture(print_(baked['picture']))
        p, uv, f, mesh = baked['points'], baked['uv'], baked['faces'], baked['mesh']
        thin = np.array([m.paint.cut for m in part.meshes])[mesh]

        def add(name_, mine):
            used, back = np.unique(f[mine], return_inverse=True)
            return name_, p[used], uv[used], back.reshape(-1, 3), sheet
        if stage.hearth:
            deep = p[f][:, :, 2].mean(1)
            for name_, mine in ((f'Painted.Hearth.{stage.hearth}.{k}', ~thin & (deep < 9)), (f'Painted.Hearth.{stage.hearth // 3}.{k}', ~thin & (deep >= 9) & (deep < 20)),
                                (f'Painted.Baked.{k}', ~thin & (deep >= 20))):
                if mine.any():
                    out.add(*add(name_, mine))
        elif (~thin).any():
            out.add(*add(f'Painted.Baked.{k}', ~thin))
        for m in np.unique(mesh[thin]):
            mine = thin & (mesh == m)
            clear.append((float(p[f[mine]][:, :, 2].mean()), add(f'Painted.Baked.{k}.cut.{m}', mine)))
    fire = None
    for n, group in enumerate(clusters(stage.fires)):
        cells = 16 if stage.film else 8
        fire = fire if fire is not None else out.known(stage.film) if stage.film else out.picture(fresh.paint_file(gates.film(packs)))
        shape = flames(group)
        if stage.film:
            shape[1][:, 0] += n % 4 * 64    # the film has four loops
        clear.append((float(np.mean([g.at[2] for g in group])), (f'Painted.Fire.{n}.{cells}.{cells}.64.30', *shape, fire, (group[0].bright,) * 3 + (1.,))))
    for b in stage.borrowed + [b for b in ([] if stage.harsh else stage.behind) if b is not heaven]:
        sheet = out.known(b.file) if b.file else None
        if b.blend:
            clear.append((float(b.points[:, 2].mean()), (b.name, b.points, b.uv, b.faces, sheet, b.colour)))
        else:
            out.add(b.name, b.points, b.uv, b.faces, sheet, b.colour)
    for g in stage.glows:
        clear.append((g.at[2], ('Painted.Pool' if g.flat else 'Painted.Halo', *g.shape(), None, shone(g.colour))))
    for g in stage.shafts:
        clear.append((float(np.mean([c[2] for c in g.corners])), ('Painted.Shaft', *g.shape(), None, shone(g.colour))))
    for c in stage.cards:
        clear.append((c.z, (c.name, *quad(c), paper(c.picture), c.colour)))
    for one in joined([one for _, one in sorted(clear, key=lambda pair: -pair[0])]):
        out.add(*one, blend=True, both=True)
    out.write()
    bytes_ = sum(os.path.getsize(os.path.join(folder, f)) for f in [i['uri'] for i in out.doc['images']] + [name + '.bin'] if os.path.exists(os.path.join(folder, f)))
    say(f"  {name}: {len(out.doc['meshes'])} parts, {len(out.doc['images'])} pictures, {bytes_ / 1e6:.1f} MB")
    line = dict(file=name + '.gltf')
    if stage.hall:
        line.update(start=HALL[0], end=HALL[1], width=stage.width)
        if stage.loop:
            line.update(every=stage.every, sky=list(stage.moves))
    else:
        line.update(role=stage.role, start=0, width=stage.width)
    return line, party_light(stage)


def joined(parts):
    """Cut-out pieces that come one after the other are drawn as one, their farthest triangle first: the game keeps 300 parts in order."""
    out = []
    for one in parts:
        if out and one[0].startswith('Painted.Baked.') and out[-1][0].startswith('Painted.Baked.') and one[4] == out[-1][4]:
            name, points, uv, faces, sheet = out[-1]
            out[-1] = (name, np.concatenate([points, one[1]]), np.concatenate([uv, one[2]]), np.concatenate([faces, one[3] + len(points)]), sheet)
        else:
            out.append(tuple(one))
    for k, one in enumerate(out):
        if one[0].startswith('Painted.Baked.'):
            order = np.argsort(-one[1][one[3]][:, :, 2].mean(1), kind='stable')
            out[k] = (one[0], one[1], one[2], one[3][order], *one[4:])
    return out


def kept(part, rest, stage, page, say, eyes):
    """Bakes a part, or takes it from the cache when nothing about it has changed: the slow half of a place."""
    import hashlib
    import pickle
    mark = stage.harsh and sorted((k, v) for k, v in vars(stage.harsh).items() if k != 'card')
    key = hashlib.sha256((repr(mark) + repr(stage.harsh.card[0][::40, ::40].round(4).tolist()) if mark else '').encode() + repr((fresh.EDITION, eyes, page, stage.detail, sorted((k, str(v)) for k, v in vars(stage.haze).items()), stage.light.ground.tolist(),
                               [(l.at.tolist(), np.asarray(l.colour).tolist(), l.reach, l.size, l.wrap) for l in stage.light.lamps], stage.light.lens,
                               stage.light.sky(fresh.around(np.array([[0, 1, 0], [0, -1, 0]], np.float32), 12).reshape(-1, 3)).round(4).tolist())).encode())
    for t in [part, *rest]:
        for m in t.meshes:
            key.update(np.ascontiguousarray(m.points).tobytes() + np.ascontiguousarray(m.uv).tobytes() + np.ascontiguousarray(m.faces).tobytes()
                       + repr((m.name, m.paint.tint, m.paint.tiling, m.paint.cut, m.paint.glow, getattr(m.paint.reader, 'path_id', 0))).encode())
    file = os.path.join(os.environ.get('KIT_CACHE', '/tmp'), 'baked', key.hexdigest()[:24] + '.pickle')
    if os.path.exists(file):
        return fresh.rimmed(pickle.load(open(file, 'rb')))
    baked = fresh.bake(part, eyes, stage.light, page=page, detail=stage.detail, others=rest, blocks=rest, haze=stage.haze, say=say, harsh=stage.harsh)
    os.makedirs(os.path.dirname(file), exist_ok=True)
    pickle.dump(baked, open(file, 'wb'), protocol=4)
    return fresh.rimmed(baked)


def pack(module, packs, folder, region, names=()):
    """Bakes places of one region; view.json and light.json name all that are there. The region "past" is the pack of the old bosses' rooms."""
    folder = os.path.join(folder, region)
    os.makedirs(folder, exist_ok=True)
    notes = os.path.join(folder, '.places.json')
    known = json.load(open(notes)) if os.path.exists(notes) else {}
    places = module.REGIONS[region]
    for name in names or places:
        print(region, name, flush=True)
        line, light = bake(places[name](), packs, folder, name)
        known[name] = [line, light]
        json.dump(known, open(notes, 'w'))
    known = {k: v for k, v in known.items() if k in places}
    json.dump(dict(version=1, region=region, painted=1, corridors=[v[0] for k, v in sorted(known.items()) if 'end' in v[0]],
                   rooms=[v[0] for k, v in sorted(known.items()) if 'end' not in v[0]]), open(os.path.join(folder, 'view.json'), 'w'), indent=1)
    json.dump(dict(version=1, scenes={k + '.gltf': v[1] for k, v in sorted(known.items())}), open(os.path.join(folder, 'light.json'), 'w'), separators=(',', ':'))
    if region == 'past':                                                          # the rooms beyond the altars, by boss (Core PaintedPasts)
        json.dump(dict(version=1, pasts=[dict(boss=k, file=v[0]['file'], width=v[0]['width']) for k, v in sorted(known.items())]),
                  open(os.path.join(folder, 'pasts.json'), 'w'), indent=1)


def camp(module, packs, folder, region):
    """Bakes a region's camp into the folder "camp"; .light.json there holds the light of every camp made so."""
    folder = os.path.join(folder, 'camp')
    os.makedirs(folder, exist_ok=True)
    notes = os.path.join(folder, '.light.json')
    known = json.load(open(notes)) if os.path.exists(notes) else {}
    known[region + '.gltf'] = bake(module.CAMPS[region](packs), packs, folder, region)[1]
    json.dump(known, open(notes, 'w'), separators=(',', ':'))


def main(argv):
    if argv[0] == 'look':
        module = load(argv[1])
        region, place = argv[2].split('/')
        look(module, module.REGIONS[region][place](), argv[2], argv[3], [float(v) for v in argv[4].split(',')] if len(argv) > 4 else (0.,),
             float(argv[5]) if len(argv) > 5 else .5)
    elif argv[0] == 'bake':
        pack(load(argv[1]), argv[2], argv[3], argv[4], argv[5:])
    elif argv[0] == 'camp':
        camp(load(argv[1]), argv[2], argv[3], argv[4])


if __name__ == '__main__':
    import stage                        # the places know this module by its name
    stage.main(sys.argv[1:])
