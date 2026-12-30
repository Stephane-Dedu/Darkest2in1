"""Paints what stands in a place: only what the game's camera can see, as sharp as DD2's own paint allows, with the light in it.

`bake` takes a Thing (things.py), the places the camera looks from and the light, and gives shapes with one picture for each
page. `Glb` writes them as the mod reads them: glTF, one .bin, and .dd3t pictures.
"""
import hashlib
import json
import os
import struct
import zlib

import etcpak
import numpy as np
import xatlas
from scipy import ndimage

import soft
import view

ROWS = 720


def linear(c):
    c = np.asarray(c, np.float32)
    return np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)


def shown(c):
    c = np.clip(c, 0, None)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


_textures = {}


def texture(paint):
    """A paint of DD2's in its full size, 0 to 255, rows from the top."""
    key = (id(paint.reader.assets_file), paint.reader.path_id)
    if key not in _textures:
        _textures[key] = np.asarray(paint.reader.read().image.convert('RGBA'))
    return _textures[key]


# ---- what can be seen ----

def seen(thing, eyes, others=(), scale=1.5):
    """For every mesh: which triangles some eye sees, and how many pixels a unit of theirs has at its nearest."""
    keep = [np.zeros(len(m.faces), bool) for m in thing.meshes]
    near = [np.zeros(len(m.faces), np.float32) for m in thing.meshes]
    for x in eyes:
        for through in ((False, True) if any(m.paint.cut for m in thing.meshes) else (False,)):
            picture = soft.Picture(int(1920 * scale), int(ROWS * scale))
            firsts = []
            for m in thing.meshes:
                hidden = m.paint.cut and not through
                firsts.append(None if hidden else picture.draw(placed(m.points, x, scale), m.faces))
            for other in others:
                for m in other.meshes:
                    picture.draw(placed(m.points, x, scale), m.faces)
            found = np.unique(picture.face)
            for k, (first, m) in enumerate(zip(firsts, thing.meshes)):
                if first is None:
                    continue
                mine = found[(found >= first) & (found < first + len(m.faces))] - first
                keep[k][mine] = True
                depth = m.points[m.faces[mine]][:, :, 2].min(1) - view.EYE[2]
                near[k][mine] = np.maximum(near[k][mine], 2300 / np.maximum(depth, 1.))
    for k, m in enumerate(thing.meshes):
        # small neighbours of what is seen, so that no pinhole opens where one was missed
        touched = np.isin(m.faces, np.unique(m.faces[keep[k]])).all(1) & ~keep[k]
        keep[k] |= touched
        near[k][touched] = np.median(near[k][keep[k]]) if keep[k].any() else 0
    return keep, near


def placed(points, x, scale):
    v = view.project(points, x=x, scale=scale)
    v[:, 0] += 960 * scale
    v[:, 1] += 230 * scale
    return v


# ---- light ----

class Lamp:
    """A flame or a lantern: where, its colour (linear, how bright), how far it reaches, how large it is."""

    def __init__(self, at, colour, reach=3., size=.18, wrap=.2):
        self.at, self.colour, self.reach = np.asarray(at, np.float32), np.asarray(colour, np.float32), reach
        self.size, self.wrap = size, wrap


class Light:
    """sky(directions) -> colours: what comes from far away; lamps; how much of the ground's light comes back.
    lens: how much light what stands close to the lens gets, to frame the picture darkly."""

    def __init__(self, sky, lamps=(), ground=(.05, .045, .04), far=3.5, lens=1.):
        self.sky, self.lamps, self.ground, self.far, self.lens = sky, list(lamps), np.asarray(ground, np.float32), far, lens

    def lamplight(self, rays, p, n, many=10):
        """What comes from the lamps alone."""
        sky, ground, self.sky, self.ground = self.sky, self.ground, lambda way: np.zeros((len(way), 3), np.float32), np.zeros(3, np.float32)
        try:
            return self.on(rays, p, n, 1, many)
        finally:
            self.sky, self.ground = sky, ground

    def on(self, rays, p, n, count=48, many=10):
        n = np.where((np.abs(n).sum(1, keepdims=True) > .1) & np.isfinite(n).all(1, keepdims=True), n, [[0, 1, 0]]).astype(np.float32)
        start = (p + n * .015).astype(np.float32)
        out = np.zeros((len(p), 3), np.float32)
        step = 40000
        for a in range(0, len(p), step):
            q, m = start[a:a + step], n[a:a + step]
            way = around(m, count).reshape(-1, 3)
            reach = rays.reach(np.repeat(q, count, 0), way, far=self.far)
            free = np.clip(reach / self.far, 0, 1) ** .7
            colour = self.sky(way)
            low = way[:, 1] < -.02
            fall = np.where(low, np.repeat(q[:, 1], count) / np.maximum(-way[:, 1], .02), 1e9)
            colour = np.where((low & (fall < reach))[:, None], self.ground, colour * free[:, None])
            out[a:a + step] += colour.reshape(-1, count, 3).mean(1)
            r = np.random.default_rng(5)
            for lamp in self.lamps:
                to = lamp.at + r.normal(0, lamp.size, (len(q), many, 3)).astype(np.float32) - q[:, None]
                far = np.linalg.norm(to, axis=2)
                to /= np.maximum(far, 1e-4)[..., None]
                if not (far.min(1) < lamp.reach * 6).any():
                    continue
                turned = np.clip(np.einsum('ijk,ik->ij', to, m) * (1 - lamp.wrap) + lamp.wrap, 0, 1)
                clear = rays.reach(np.repeat(q, many, 0), to.reshape(-1, 3).astype(np.float32), far=40.).reshape(-1, many) >= far - .25
                strength = (turned * clear / (1 + (far / lamp.reach) ** 2)).mean(1)
                out[a:a + step] += strength[:, None] * lamp.colour
        return out * (1 - (1 - self.lens) * np.clip((-1.6 - p[:, 2:3]) / 2., 0, 1))


def around(n, count, seed=3):
    """Directions spread over the half sphere about each normal, more of them near it."""
    r = np.random.default_rng(seed)
    u, v = (np.arange(count) + .5) / count, (np.arange(count) * .61803399) % 1
    a = 2 * np.pi * (v[None] + r.random((len(n), 1)))
    s = np.sqrt(u)[None]
    side = np.where(np.abs(n[:, :1]) < .7, [[1., 0, 0]], [[0, 1., 0]])
    t = np.cross(n, side)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    b = np.cross(n, t)
    return (t[:, None] * (np.cos(a) * s)[..., None] + b[:, None] * (np.sin(a) * s)[..., None]
            + n[:, None] * np.sqrt(1 - u)[None, :, None]).astype(np.float32)


# ---- the picture ----

def charts(uv, faces, points=None):
    """The islands of a mesh in its paint: one number for every triangle. With its points, pieces that DD2 has painted with the same patch are islands of their own, and so are the two
    halves of what is mirrored: each of them stands in another light."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _, same = np.unique(np.round(uv, 5) if points is None else np.column_stack([np.round(uv, 5), np.round(points, 4)]), axis=0, return_inverse=True)
    f = same.reshape(-1)[faces]
    if points is not None:
        a, b = uv[faces[:, 1]] - uv[faces[:, 0]], uv[faces[:, 2]] - uv[faces[:, 0]]
        f = f + ((a[:, 0] * b[:, 1] < a[:, 1] * b[:, 0]) * (f.max() + 1))[:, None]
    n = f.max() + 1
    edges = np.concatenate([f[:, [0, 1]], f[:, [1, 2]]])
    _, group = connected_components(coo_matrix((np.ones(len(edges)), (edges[:, 0], edges[:, 1])), (n, n)), False)
    return np.unique(group[f[:, 0]], return_inverse=True)[1].reshape(-1)


def density(m, faces):
    """How many texels of its paint one unit of every triangle has."""
    t = texture(m.paint)
    size = np.array([t.shape[1] * abs(m.paint.tiling[0]), t.shape[0] * abs(m.paint.tiling[1])])
    a, b = m.points[faces], m.uv[faces] * size
    solid = np.linalg.norm(np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]), axis=1)
    e, g = b[:, 1] - b[:, 0], b[:, 2] - b[:, 0]
    return np.sqrt(np.abs(e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]) / np.maximum(solid, 1e-9))


def by_shape(m, faces, fine):
    """Where DD2 colours a face from a single point of its paint, or from the line at the edge of the next one, it is laid out by its shape, every side of a body by itself: light and
    air are not the same all over it. fine: how many dots a unit of each face gets. Returns their corners on the paper and the numbers of their islands."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    a = m.points[faces]
    n = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0])
    axis = np.abs(n).argmax(1)
    side = axis * 2 + (np.take_along_axis(n, axis[:, None], 1)[:, 0] > 0)
    _, same = np.unique(np.round(m.points, 4), axis=0, return_inverse=True)
    f = np.unique(same.reshape(-1)[faces] * 6 + side[:, None], return_inverse=True)[1].reshape(-1, 3)
    edges = np.concatenate([f[:, [0, 1]], f[:, [1, 2]]])
    _, own = connected_components(coo_matrix((np.ones(len(edges)), (edges[:, 0], edges[:, 1])), (f.max() + 1,) * 2), False)
    own = np.unique(own[f[:, 0]], return_inverse=True)[1].reshape(-1)
    most = np.zeros(own.max() + 1)
    np.maximum.at(most, own, fine)
    flat = np.take_along_axis(a, np.repeat(np.array([[1, 2], [0, 2], [0, 1]])[axis][:, None], 3, 1), 2) * most[own][:, None, None]
    low, high = np.full((len(most), 2), 1e9), np.full((len(most), 2), -1e9)
    for k in range(3):
        np.minimum.at(low, own, flat[:, k])
        np.maximum.at(high, own, flat[:, k])
    wide = np.maximum(high - low, 1e-6)
    return ((flat - low[own][:, None]) * np.maximum(6. / wide, 1.)[own][:, None]).astype(np.float32), own


def across(a):
    """Triangles' longest side, and how far their third corner is from it."""
    e, f, g = (a[:, 1] - a[:, 0], a[:, 2] - a[:, 0], a[:, 2] - a[:, 1])
    long = np.sqrt(np.maximum(np.maximum((e * e).sum(1), (f * f).sum(1)), (g * g).sum(1)))
    twice = np.sqrt(np.maximum((e * e).sum(1) * (f * f).sum(1) - (e * f).sum(1) ** 2, 0))
    return long, twice / np.maximum(long, 1e-9)


BLOCK = 4                       # light is reckoned once for so many dots a side
EDITION = 2                     # of the way it is done, for whoever keeps what was baked (stage.kept)


def bake(thing, eyes, light, page=4096, detail=1.3, blocks=None, others=(), least=.12, say=print, haze=None, harsh=None):
    """One picture for everything of `thing` that `eyes` can see.

    detail: how many texels a pixel of a 1920 wide picture gets where a part comes nearest, up to 1.25 times what DD2's
    paint has. What does not fit is made smaller all together. blocks: what else throws shadows. haze: what the air between
    does to it (stage.Haze)."""
    keep, near = seen(thing, eyes, others)
    parts = [(m, m.faces[k], d[k]) for m, k, d in zip(thing.meshes, keep, near) if k.any()]
    number = [i for i, k in enumerate(keep) if k.any()]
    corners = [m.points[m.faces].reshape(-1, 9) for t in (thing, *(blocks or ())) for m in t.meshes if not m.paint.cut and not m.paint.ink]
    rays = soft.Rays(np.concatenate(corners))
    laid = []                           # of every part: its corners on the paper, their islands, and how far each may shrink
    for m, faces, pixels in parts:
        t = texture(m.paint)
        size = np.array([t.shape[1] * m.paint.tiling[0], t.shape[0] * m.paint.tiling[1]], np.float32)
        has = density(m, faces)
        group = charts(m.uv, faces, m.points)
        n = group.max() + 1
        order = np.argsort(group, kind='stable')
        ends = np.searchsorted(group[order], np.arange(n + 1))
        grown = np.array([np.clip(np.percentile(pixels[order[a:b]], 90) * detail / max(np.median(has[order[a:b]]), 1.), least, 1.25) for a, b in zip(ends, ends[1:])])
        # every island in its own size: its corners are not shared with another island's
        flat = m.uv[faces] * size * grown[group][:, None, None]
        (long, high), (_, tall) = across(flat.astype(np.float64)), across(m.points[faces].astype(np.float64))
        spot = long < 1.6
        other = spot | (high < .8) & (tall * pixels > 1.)
        for kind, fine in ((spot, .3 * pixels), (other & ~spot, detail * pixels)):
            if kind.any():
                flat[kind], own = by_shape(m, faces[kind], fine[kind])
                group = group.copy()
                group[kind] = group.max() + 1 + own
        laid.append((flat.astype(np.float32), np.unique(group, return_inverse=True)[1].reshape(-1)))
    factor = 1.
    for attempt in range(12):
        atlas = xatlas.Atlas()
        for flat, group in laid:
            atlas.add_uv_mesh((flat * factor).reshape(-1, 2).astype(np.float32), np.arange(len(flat) * 3, dtype=np.uint32).reshape(-1, 3), group.astype(np.uint32).reshape(-1, 1))
        pack = xatlas.PackOptions()
        pack.padding, pack.bilinear, pack.texels_per_unit, pack.resolution = 3, True, 1., page
        pack.rotate_charts, pack.blockAlign, pack.bruteForce = True, False, False
        chart = xatlas.ChartOptions()
        chart.use_input_mesh_uvs = True
        atlas.generate(chart, pack)
        if atlas.atlas_count <= 1:
            break
        factor *= .94
    w, h = page, page
    used = atlas.get_utilization(0) if atlas.atlas_count else 0
    islands = np.cumsum([0] + [group.max() + 1 for _, group in laid])
    if say:
        say(f'  {sum(len(f) for _, f, _ in parts)} of {sum(len(m.faces) for m in thing.meshes)} triangles seen, {islands[-1]} islands, '
            f'size x{factor:.2f}, {used:.0%} of the page used')
    # everything on one table: islands do not lie over each other
    points, normals, paints, uvs, index, of = [], [], [], [], [], []
    count = 0
    for i, (m, faces, _) in enumerate(parts):
        back, f, uv = atlas[i]
        corner = faces.reshape(-1)[back]
        uvs.append(uv * [atlas.width / w, atlas.height / h] if (atlas.width, atlas.height) != (w, h) else uv)
        points.append(m.points[corner])
        normals.append(m.normals[corner])
        paints.append(m.uv[corner])
        index.append(f.astype(np.int32) + count)
        of.append(np.full(len(f), i, np.int32))
        count += len(corner)
    points, normals, paints, uvs, index, of = (np.concatenate(a) for a in (points, normals, paints, uvs, index, of))
    island = np.concatenate([group + first for (_, group), first in zip(laid, islands)]).astype(np.int64)
    colour, through, counts = np.zeros((h * w, 3), np.float32), np.zeros(h * w, np.float32), np.zeros(h * w, np.uint8)
    face, share = np.full(h * w, -1, np.int32), np.zeros((h * w, 3), np.float32)
    for a in range(2):                  # two samples a side, taken one after the other: a page of 8192 is too much at once
        for b in range(2):
            picture = soft.Picture(w, h)
            picture.draw(np.column_stack([uvs[:, 0] * w + .25 - a * .5, uvs[:, 1] * h + .25 - b * .5, np.zeros(len(uvs)), np.ones(len(uvs))]), index)
            there = np.flatnonzero(picture.face.reshape(-1) >= 0)
            there = there[np.argsort(of[picture.face.reshape(-1)[there]], kind='stable')]
            f, bary = picture.face.reshape(-1)[there], picture.bary.reshape(-1, 3)[there]
            face[there], share[there] = f, bary
            ends = np.searchsorted(of[f], np.arange(len(parts) + 1))
            for (m, _, _), c, d in zip(parts, ends, ends[1:]):
                if c == d:
                    continue
                s, ty, ox, oy = m.paint.tiling
                at = (paints[index[f[c:d]]] * bary[c:d, :, None]).sum(1)
                got = soft.sample(texture(m.paint), at[:, 0] * s + ox, at[:, 1] * ty + oy) / 255
                cover = np.clip((got[:, 3] - .5) * 1.7 + .5, 0, 1) if m.paint.cut else np.ones(d - c, np.float32)
                colour[there[c:d]] += linear(got[:, :3]) * linear(np.array(m.paint.tint, np.float32)) * cover[:, None]
                through[there[c:d]] += cover
            counts[there] += 1
            del picture
    there = np.flatnonzero(face >= 0)
    colour[there] /= np.maximum(through[there], 1e-3)[:, None]
    solid = through[there] / counts[there]
    through = np.full(h * w, 255, np.uint8)
    through[there] = solid * 255 + .5
    held = np.zeros(h * w, bool)
    held[there] = solid > .3
    f, bary = index[face[there]], share[there][:, :, None]
    p, n = (points[f] * bary).sum(1), (normals[f] * bary).sum(1)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    lit = _lit(light, rays, there, island[face[there]], of[face[there]], p, n, w, [m.paint.glow for m, _, _ in parts], [m.paint.lamps for m, _, _ in parts])
    if harsh is not None:
        colour[there] = harsh.over(colour[there], lit, p, n, haze)
    else:
        colour[there] *= lit
    if haze is not None and harsh is None:
        veil = haze.share(p)
        colour[there] = colour[there] * (1 - veil) + linear(haze.colour) * veil
    colour, held = shown(colour).reshape(h, w, 3), held.reshape(h, w)
    where = ndimage.distance_transform_edt(~held, return_distances=False, return_indices=True)
    picture = (np.clip(colour[where[0], where[1]], 0, 1) * 255 + .5).astype(np.uint8)
    if any(m.paint.cut for m, _, _ in parts):
        picture = np.dstack([picture, through.reshape(h, w)])
    return dict(points=points, uv=uvs, faces=index, mesh=np.array(number)[of], picture=picture)


def rimmed(baked):
    """Outside an island of cut-out paint the page is as see-through as the island's own rim: the page round it was solid, and cards got a hairline at their edges."""
    picture = baked['picture']
    if picture.shape[2] < 4:
        return baked
    h, w = picture.shape[:2]
    covered = np.zeros((h, w), bool)
    for a in range(2):                  # the same four samples as in bake()
        for b in range(2):
            sheet = soft.Picture(w, h)
            sheet.draw(np.column_stack([baked['uv'][:, 0] * w + .25 - a * .5, baked['uv'][:, 1] * h + .25 - b * .5, np.zeros(len(baked['uv'])), np.ones(len(baked['uv']))]), baked['faces'])
            covered |= sheet.face >= 0
    near = ndimage.distance_transform_edt(~covered, return_distances=False, return_indices=True)
    picture = picture.copy()
    picture[:, :, 3] = picture[near[0], near[1], 3]
    return {**baked, 'picture': picture}


def _lit(light, rays, dots, island, part, p, n, w, glow, lamps):
    """The light on every dot of the page: reckoned once for a block of dots of the same island, smoothed and drawn out within that island alone."""
    x, y = dots % w, dots // w
    many = w // BLOCK + 2
    key = lambda i, bx, by: (i * many + by + 1) * many + bx + 1
    own = key(island, x // BLOCK, y // BLOCK)
    aside = np.abs(x % BLOCK - (BLOCK - 1) / 2) + np.abs(y % BLOCK - (BLOCK - 1) / 2)
    order = np.lexsort((aside, own))
    first = order[np.concatenate([[True], own[order][1:] != own[order][:-1]])]      # the dot nearest a block's middle stands for it
    keys = own[first]
    q, m, glows, more = p[first].astype(np.float32), n[first].astype(np.float32), np.array(glow, np.float32)[part[first]][:, None], np.array(lamps, np.float32)[part[first]]
    value, own_light = np.zeros((len(q), 3), np.float32), more > 0
    if own_light.any():
        value[own_light] = 1 + light.lamplight(rays, q[own_light], m[own_light]) * more[own_light][:, None]
    if not own_light.all():
        value[~own_light] = (light.on(rays, q[~own_light], m[~own_light]) * (1 - np.minimum(1, glows[~own_light])) + glows[~own_light])

    def at(k):
        i = np.minimum(np.searchsorted(keys, k), len(keys) - 1)
        return i, keys[i] == k
    total, weight = value.copy(), np.ones((len(keys), 1), np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dx or dy:
                i, there = at(keys + dy * many + dx)
                k = np.float32(np.exp(-(dx * dx + dy * dy) / (2 * .7 ** 2)))
                total[there] += value[i[there]] * k
                weight[there] += k
    value = total / weight
    out = np.zeros((len(dots), 3), np.float32)
    for a in range(0, len(dots), 1 << 21):
        cut = slice(a, a + (1 << 21))
        u, v = (x[cut] + .5) / BLOCK - .5, (y[cut] + .5) / BLOCK - .5
        bx, by = np.floor(u).astype(np.int64), np.floor(v).astype(np.int64)
        u, v = (u - bx).astype(np.float32), (v - by).astype(np.float32)
        total, weight = np.zeros((len(u), 3), np.float32), np.zeros((len(u), 1), np.float32)
        for dx, dy, k in ((0, 0, (1 - u) * (1 - v)), (1, 0, u * (1 - v)), (0, 1, (1 - u) * v), (1, 1, u * v)):
            i, there = at(key(island[cut], bx + dx, by + dy))
            total[there] += value[i[there]] * k[there, None]
            weight[there, 0] += k[there]
        out[cut] = total / np.maximum(weight, 1e-6)
    return out


# ---- files ----

def paint_file(rgba, levels=4):
    """A .dd3t: BC7 in sRGB, the lowest row first, each smaller size after the larger."""
    h, w = rgba.shape[:2]
    if rgba.shape[2] == 3:
        rgba = np.dstack([rgba, np.full((h, w), 255, np.uint8)])
    levels = min(levels, max(1, int(np.log2(min(w, h))) - 1))
    raw, level = b'', rgba[::-1]
    for k in range(levels):
        raw += etcpak.compress_bc7(np.ascontiguousarray(level).tobytes(), level.shape[1], level.shape[0])
        if k + 1 < levels:
            a = level.astype(np.float32).reshape(level.shape[0] // 2, 2, level.shape[1] // 2, 2, 4)
            level = np.clip(a.mean((1, 3)) + .5, 0, 255).astype(np.uint8)
    packer = zlib.compressobj(9, zlib.DEFLATED, -15)
    return struct.pack('<4s6i', b'DD3T', 1, w, h, levels, 1, len(raw)) + packer.compress(raw) + packer.flush()


class Glb:
    """A place's or a gate's files. Points are given as the game has them (x right, y up, z away)."""

    def __init__(self, folder, name):
        self.folder, self.name = folder, name
        os.makedirs(folder, exist_ok=True)
        self.bin = bytearray()
        self.doc = dict(asset=dict(version='2.0', generator='dd3 painted scenery'), scene=0, scenes=[dict(nodes=[])], nodes=[],
                        meshes=[], materials=[], accessors=[], bufferViews=[], images=[], textures=[],
                        extensionsUsed=['KHR_materials_unlit'])
        self._pictures = {}

    def _array(self, a, kind, wide, target, bounds=False):
        a = np.ascontiguousarray(a)
        view_ = dict(buffer=0, byteOffset=len(self.bin), byteLength=a.nbytes, target=target)
        self.bin += a.tobytes()
        self.bin += b'\0' * (-len(self.bin) % 4)
        self.doc['bufferViews'].append(view_)
        accessor = dict(bufferView=len(self.doc['bufferViews']) - 1, componentType=kind, count=len(a) if wide != 'SCALAR' else a.size, type=wide)
        if bounds:
            accessor['min'], accessor['max'] = [float(v) for v in a.min(0)], [float(v) for v in a.max(0)]
        self.doc['accessors'].append(accessor)
        return len(self.doc['accessors']) - 1

    def picture(self, data):
        """data: a finished .dd3t file. The same picture is written once."""
        file = 'paint-' + hashlib.sha256(data).hexdigest()[:16] + '.dd3t'
        if file not in self._pictures:
            with open(os.path.join(self.folder, file), 'wb') as out:
                out.write(data)
            self.doc['images'].append(dict(uri=file))
            self.doc['textures'].append(dict(source=len(self.doc['images']) - 1))
            self._pictures[file] = len(self.doc['textures']) - 1
        return self._pictures[file]

    def known(self, file):
        """A picture that lies in the pack already."""
        if file not in self._pictures:
            self.doc['images'].append(dict(uri=file))
            self.doc['textures'].append(dict(source=len(self.doc['images']) - 1))
            self._pictures[file] = len(self.doc['textures']) - 1
        return self._pictures[file]

    def add(self, name, points, uv, faces, picture=None, factor=(1, 1, 1, 1), blend=False, both=False):
        # glTF's x runs the other way, so the corners of a triangle do too.
        points = np.asarray(points, np.float32) * np.array([-1, 1, 1], np.float32)
        faces = np.asarray(faces)[:, ::-1]
        small = len(points) <= 65535
        at = dict(POSITION=self._array(points, 5126, 'VEC3', 34962, True))
        if uv is not None:
            at['TEXCOORD_0'] = self._array(np.asarray(uv, np.float32), 5126, 'VEC2', 34962)
        index = self._array(faces.astype(np.uint16 if small else np.uint32).reshape(-1), 5123 if small else 5125, 'SCALAR', 34963)
        colour = dict(baseColorFactor=[float(v) for v in factor], metallicFactor=0)
        if picture is not None:
            colour['baseColorTexture'] = dict(index=picture)
        material = dict(name=name, pbrMetallicRoughness=colour, doubleSided=bool(both), extensions=dict(KHR_materials_unlit={}))
        if blend:
            material['alphaMode'] = 'BLEND'
        self.doc['materials'].append(material)
        self.doc['meshes'].append(dict(name=name, primitives=[dict(attributes=at, indices=index, material=len(self.doc['materials']) - 1, mode=4)]))
        self.doc['nodes'].append(dict(name=name, mesh=len(self.doc['meshes']) - 1))
        self.doc['scenes'][0]['nodes'].append(len(self.doc['nodes']) - 1)

    def write(self):
        self.doc['buffers'] = [dict(uri=self.name + '.bin', byteLength=len(self.bin))]
        with open(os.path.join(self.folder, self.name + '.bin'), 'wb') as out:
            out.write(self.bin)
        with open(os.path.join(self.folder, self.name + '.gltf'), 'w') as out:
            json.dump(self.doc, out, separators=(',', ':'))


def halo(at, radius, rings=(.0, .12, .27, .45, .68, 1.), strength=(1., .8, .42, .15, .04, 0.), around_=40, flat=False):
    """A glow: a disc whose first paint coordinate says how strong it is there."""
    a = np.linspace(0, 2 * np.pi, around_, endpoint=False)
    points, uv, faces = [np.asarray(at, float)], [(strength[0], 1.)], []
    for k in range(1, len(rings)):
        for t in a:
            c, s = np.cos(t) * rings[k] * radius, np.sin(t) * rings[k] * radius
            points.append(np.asarray(at, float) + ([c, 0, s * .65] if flat else [c, s, 0]))
            uv.append((strength[k], 1.))
    for i in range(around_):
        j = (i + 1) % around_
        faces.append((0, 1 + i, 1 + j))
        for k in range(len(rings) - 2):
            p, q = 1 + k * around_, 1 + (k + 1) * around_
            faces += [(p + i, q + i, q + j), (p + i, q + j, p + j)]
    return np.array(points, np.float32), np.array(uv, np.float32), np.array(faces, np.int32)
