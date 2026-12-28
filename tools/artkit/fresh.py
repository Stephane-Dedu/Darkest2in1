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

def charts(uv, faces):
    """The islands of a mesh in its paint: one number for every triangle."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _, same = np.unique(np.round(uv, 5), axis=0, return_inverse=True)
    f = same.reshape(-1)[faces]
    n = f.max() + 1
    edges = np.concatenate([f[:, [0, 1]], f[:, [1, 2]]])
    _, group = connected_components(coo_matrix((np.ones(len(edges)), (edges[:, 0], edges[:, 1])), (n, n)), False)
    return group[f[:, 0]]


def density(m, faces):
    """How many texels of its paint one unit of every triangle has."""
    t = texture(m.paint)
    size = np.array([t.shape[1] * abs(m.paint.tiling[0]), t.shape[0] * abs(m.paint.tiling[1])])
    a, b = m.points[faces], m.uv[faces] * size
    solid = np.linalg.norm(np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]), axis=1)
    e, g = b[:, 1] - b[:, 0], b[:, 2] - b[:, 0]
    return np.sqrt(np.abs(e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]) / np.maximum(solid, 1e-9))


def bake(thing, eyes, light, page=4096, detail=1.3, blocks=None, others=(), least=.12, say=print, haze=None):
    """One picture for everything of `thing` that `eyes` can see.

    detail: how many texels a pixel of a 1920 wide picture gets where a part comes nearest, up to 1.25 times what DD2's
    paint has. What does not fit is made smaller all together. blocks: what else throws shadows. haze: what the air between
    does to it (stage.Haze)."""
    keep, near = seen(thing, eyes, others)
    parts = [(m, m.faces[k], d[k]) for m, k, d in zip(thing.meshes, keep, near) if k.any()]
    number = [i for i, k in enumerate(keep) if k.any()]
    corners = [m.points[m.faces].reshape(-1, 9) for t in (thing, *(blocks or ())) for m in t.meshes if not m.paint.cut]
    rays = soft.Rays(np.concatenate(corners))
    factor = 1.
    for attempt in range(12):
        atlas = xatlas.Atlas()
        for m, faces, pixels in parts:
            t = texture(m.paint)
            size = np.array([t.shape[1] * m.paint.tiling[0], t.shape[0] * m.paint.tiling[1]], np.float32)
            has = density(m, faces)
            group = charts(m.uv, faces)
            grown = np.zeros(group.max() + 1)
            for g in np.unique(group):
                mine = group == g
                wanted = np.percentile(pixels[mine], 90) * detail
                own = max(np.median(has[mine]), 1.)
                grown[g] = np.clip(wanted / own, least, 1.25)
            # every island in its own size: its corners are not shared with another island's
            flat = m.uv[faces] * size * grown[group][:, None, None] * factor
            # DD2 colours many edges from a single point of its paint. Such an island gets a small patch of its own.
            width = np.array([np.ptp(flat[group == g].reshape(-1, 2), axis=0).min() if (group == g).any() else 9. for g in range(group.max() + 1)])
            point = width[group] < 1.6
            if point.any():
                t = texture(m.paint)
                middle = m.uv[faces[point]].mean(1)
                c = soft.sample(t, middle[:, 0] * m.paint.tiling[0] + m.paint.tiling[2],
                                middle[:, 1] * m.paint.tiling[1] + m.paint.tiling[3])[:, :3]
                shade = np.round(c / 24).astype(int) @ [1, 32, 1024]
                patch = np.array([(0, 0), (9, 0), (0, 9)], np.float32)
                kinds, which = np.unique(shade, return_inverse=True)
                flat[point] = patch + (which.reshape(-1)[:, None, None] * 40 + 1e5) * np.array([1, 0], np.float32)
                group = group.copy()
                group[point] = group.max() + 1 + which.reshape(-1)
            atlas.add_uv_mesh(flat.reshape(-1, 2).astype(np.float32), np.arange(flat.shape[0] * 3, dtype=np.uint32).reshape(-1, 3),
                              group.astype(np.uint32).reshape(-1, 1))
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
    if say:
        say(f'  {sum(len(f) for _, f, _ in parts)} of {sum(len(m.faces) for m in thing.meshes)} triangles seen, '
            f'size x{factor:.2f}, {used:.0%} of the page used')
    colour, held = np.zeros((h, w, 3), np.float32), np.zeros((h, w), bool)
    cover = np.full((h, w), 255, np.uint8)
    low = 4
    lit, lit_held = np.zeros((h // low, w // low, 3), np.float32), np.zeros((h // low, w // low), bool)
    veil = None if haze is None else np.zeros((h // low, w // low), np.float32)
    out = []
    for i, (m, faces, _) in enumerate(parts):
        back, index, uv = atlas[i]
        corner = faces.reshape(-1)[back]
        index = index.astype(np.int32)
        uv = uv * [atlas.width / w, atlas.height / h] if (atlas.width, atlas.height) != (w, h) else uv
        p, n, t = m.points[corner], m.normals[corner], m.uv[corner]
        paint = texture(m.paint)
        s, ty, ox, oy = m.paint.tiling
        tint, counts = linear(np.array(m.paint.tint, np.float32)), np.zeros((h, w), np.uint8)
        through = np.zeros((h, w), np.float32) if m.paint.cut else None
        for a in range(2):              # two samples a side, taken one after the other: a page of 8192 is too much at once
            for b in range(2):
                picture = soft.Picture(w, h)
                picture.draw(np.column_stack([uv[:, 0] * w + .25 - a * .5, uv[:, 1] * h + .25 - b * .5, np.zeros(len(uv)), np.ones(len(uv))]), index)
                mine = picture.face >= 0
                f, bary = index[picture.face[mine]], picture.bary[mine][:, :, None]
                at = (t[f] * bary).sum(1)
                c = soft.sample(paint, at[:, 0] * s + ox, at[:, 1] * ty + oy) / 255
                if through is None:
                    colour[mine] += linear(c[:, :3]) * tint
                else:
                    a_ = np.clip((c[:, 3] - .5) * 1.7 + .5, 0, 1)
                    colour[mine] += linear(c[:, :3]) * tint * a_[:, None]
                    through[mine] += a_
                counts[mine] += 1
        ours = counts > 0
        if through is None:
            colour[ours] /= counts[ours][:, None]
            held |= ours
        else:
            cover[ours] = through[ours] / counts[ours] * 255 + .5
            colour[ours] /= np.maximum(through[ours], 1e-3)[:, None]
            held |= through > .3
        picture = soft.Picture(w // low, h // low)
        picture.draw(np.column_stack([uv[:, 0] * w / low, uv[:, 1] * h / low, np.zeros(len(uv)), np.ones(len(uv))]), index)
        mine = picture.face >= 0
        f, bary = index[picture.face[mine]], picture.bary[mine][:, :, None]
        q, r = (p[f] * bary).sum(1), (n[f] * bary).sum(1)
        r /= np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-9)
        value = light.on(rays, q.astype(np.float32), r.astype(np.float32))
        if m.paint.glow:
            value = value * (1 - min(1, m.paint.glow)) + m.paint.glow
        lit[mine] = value
        lit_held |= mine
        if veil is not None:
            veil[mine] = haze.share(q)[:, 0]
        out.append((p, uv, index, m))
    where = ndimage.distance_transform_edt(~lit_held, return_distances=False, return_indices=True)
    lit = lit[where[0], where[1]]
    lit = np.stack([ndimage.gaussian_filter(lit[:, :, c], .7) for c in range(3)], 2)
    lit = np.stack([ndimage.zoom(lit[:, :, c], low, order=1, grid_mode=True, mode='nearest') for c in range(3)], 2)
    colour = colour * lit
    if veil is not None:
        veil = ndimage.zoom(ndimage.gaussian_filter(veil[where[0], where[1]], .7), low, order=1, grid_mode=True, mode='nearest')[..., None]
        colour = colour * (1 - veil) + linear(haze.colour) * veil
    colour = shown(colour)
    where = ndimage.distance_transform_edt(~held, return_distances=False, return_indices=True)
    colour = colour[where[0], where[1]]
    points = np.concatenate([p for p, _, _, _ in out])
    uvs = np.concatenate([u for _, u, _, _ in out])
    first = np.cumsum([0] + [len(p) for p, _, _, _ in out])
    index = np.concatenate([i + a for (_, _, i, _), a in zip(out, first)])
    mesh = np.concatenate([np.full(len(i), k) for (_, _, i, _), k in zip(out, number)])
    picture = (np.clip(colour, 0, 1) * 255 + .5).astype(np.uint8)
    if any(m.paint.cut for _, _, _, m in out):
        picture = np.dstack([picture, cover])
    return dict(points=points, uv=uvs, faces=index, mesh=mesh, picture=picture)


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
