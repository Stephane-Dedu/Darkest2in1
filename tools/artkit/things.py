"""Objects put together from DD2's models: taken from a prefab, cut, turned, scaled, added up.

Measures are the places' own: x to the right, y up, z away from the viewer, a hero is about 2.8 high."""
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

import bundles

_sets = {}
SETS = {'common': ('biome_common_assets',), 'city': ('biome_common_assets', 'biome_city_assets'),
        'farm': ('biome_common_assets', 'biome_farm_assets'), 'forest': ('biome_common_assets', 'biome_forest_assets'),
        'coast': ('biome_common_assets', 'biome_coast_assets'), 'camp': ('biome_common_assets', 'biome_camp_assets'),
        'cave': ('biome_common_assets', 'biome_cave_assets'), 'mountain': ('biome_common_assets', 'biome_mountain_assets'), 'valley': ('biome_common_assets', 'biome_valley_assets'),
        'coach': ('biome_common_assets', 'stagecoach_assets', 'stagecoach_skin_base_wagon_assets')}


def library(name):
    if name not in _sets:
        _sets[name] = bundles.Bundles(*SETS[name])
    return _sets[name]


class Mesh:
    """One material's triangles."""

    def __init__(self, points, uv, normals, faces, paint, name=''):
        used, back = np.unique(faces, return_inverse=True)
        self.points = np.asarray(points, np.float32)[used]
        self.uv = np.asarray(uv, np.float32)[used] if uv is not None else np.zeros((len(used), 2), np.float32)
        self.faces = back.reshape(-1, 3).astype(np.int32)
        if normals is None:
            normals = flat_normals(self.points, self.faces)
            self.normals = normals
        else:
            n = np.asarray(normals, np.float32)[used]
            self.normals = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        self.paint, self.name = paint, name


def flat_normals(points, faces):
    """Smooth normals of a mesh that has none, by area, over points that lie on each other."""
    _, same = np.unique(np.round(points, 4), axis=0, return_inverse=True)
    same = same.reshape(-1)
    a, b, c = (points[faces[:, k]] for k in range(3))
    n = np.cross(b - a, c - a)
    total = np.zeros((same.max() + 1, 3))
    for k in range(3):
        np.add.at(total, same[faces[:, k]], n)
    n = total[same]
    return (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)).astype(np.float32)


class Paint:
    """A texture of DD2's, how it is laid, and a tint of ours."""

    def __init__(self, reader, tint=(1, 1, 1), tiling=(1, 1, 0, 0), cut=False, glow=0., ink=False, lamps=0.):
        self.reader, self.tint, self.tiling, self.cut, self.glow = reader, tuple(tint), tuple(tiling), cut, glow
        self.lamps = lamps                    # with it the paint has a light of its own (what was drawn with its light), and so much of the lamps' on top
        self.ink = ink      # the black line round a form (crafted.inked): it takes no light and keeps none away

    def tinted(self, r, g, b):
        return Paint(self.reader, (self.tint[0] * r, self.tint[1] * g, self.tint[2] * b), self.tiling, self.cut, self.glow, self.ink, self.lamps)

    def glowing(self, strength):
        return Paint(self.reader, self.tint, self.tiling, self.cut, strength, self.ink)


class Thing:
    def __init__(self, meshes):
        self.meshes = [m for m in meshes if len(m.faces)]

    def __add__(self, other):
        return Thing(self.meshes + other.meshes)

    @property
    def box(self):
        p = np.concatenate([m.points for m in self.meshes])
        return p.min(0), p.max(0)

    def _each(self, points, normals=None):
        out = []
        for m in self.meshes:
            q = points(m.points)
            n = m.normals if normals is None else normals(m.normals)
            new = Mesh.__new__(Mesh)
            new.points, new.uv, new.faces = q.astype(np.float32), m.uv, m.faces
            new.normals = (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)).astype(np.float32)
            new.paint, new.name = m.paint, m.name
            out.append(new)
        return Thing(out)

    def by(self, matrix):
        """Through a 3x3 matrix (one that mirrors turns its triangles round)."""
        m = np.asarray(matrix, float)
        turn = np.linalg.inv(m).T
        out = self._each(lambda p: p @ m.T, lambda n: n @ turn.T)
        if np.linalg.det(m) < 0:
            for x in out.meshes:
                x.faces = x.faces[:, ::-1]
        return out

    def at(self, x=0., y=0., z=0.):
        return self._each(lambda p: p + np.array([x, y, z]))

    def turn(self, degrees):
        """About the upright axis; positive shows more of its right side... of what stood on its left."""
        a = np.radians(degrees)
        return self.by([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])

    def lean(self, side=0., front=0.):
        """side: to the right (degrees); front: its top toward the viewer."""
        a, b = np.radians(-side), np.radians(-front)
        return self.by(np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]]) @
                       np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]]))

    def size(self, x, y=None, z=None):
        return self.by(np.diag([x, x if y is None else y, x if z is None else z]))

    def grounded(self, sunk=0.):
        """Its middle over the middle, its lowest point on the ground (or sunk into it)."""
        low, high = self.box
        return self.at(-(low[0] + high[0]) / 2, -low[1] - sunk, -(low[2] + high[2]) / 2)

    def tall(self, height):
        low, high = self.box
        return self.size(height / (high[1] - low[1]))

    def wide(self, width):
        low, high = self.box
        return self.size(width / (high[0] - low[0]))

    def _keep(self, test):
        out = []
        for m in self.meshes:
            keep = test(m)
            if keep.any():
                out.append(Mesh(m.points, m.uv, m.normals, m.faces[keep], m.paint, m.name))
        return Thing(out)

    def only(self, low, high, whole=False):
        """The triangles whose middle lies in a box (None: no limit)."""
        low = np.array([-1e9 if v is None else v for v in low])
        high = np.array([1e9 if v is None else v for v in high])

        def test(m):
            c = m.points[m.faces]
            inside = (c >= low) & (c <= high) if whole else None
            if whole:
                return inside.all((1, 2))
            c = c.mean(1)
            return ((c >= low) & (c <= high)).all(1)
        return self._keep(test)

    def without(self, low, high):
        low = np.array([-1e9 if v is None else v for v in low])
        high = np.array([1e9 if v is None else v for v in high])

        def test(m):
            c = m.points[m.faces].mean(1)
            return ~((c >= low) & (c <= high)).all(1)
        return self._keep(test)

    def cut(self, normal, at):
        """Cut in two by a plane (points where normal·p = at), as (what lies below, what lies above)."""
        n = np.asarray(normal, float)
        n = n / np.linalg.norm(n)
        below, above = [], []
        for m in self.meshes:
            far = m.points @ n - at
            low, high = _clip(m, -far), _clip(m, far)
            below += [low] if low else []
            above += [high] if high else []
        return Thing(below), Thing(above)

    def faceted(self):
        """Every face lit by the way it really looks: some of DD2's flat walls carry normals bent for its own shader."""
        meshes = []
        for m in self.meshes:
            points, uv = m.points[m.faces].reshape(-1, 3), m.uv[m.faces].reshape(-1, 2)
            faces = np.arange(len(points)).reshape(-1, 3)
            meshes.append(Mesh(points, uv, flat_normals(points, faces), faces, m.paint, m.name))
        return Thing(meshes)

    def named(self, *names):
        return Thing([m for m in self.meshes if any(n in m.name for n in names)])

    def not_named(self, *names):
        return Thing([m for m in self.meshes if not any(n in m.name for n in names)])

    def tint(self, r, g=None, b=None):
        g, b = r if g is None else g, r if b is None else b
        out = Thing([])
        for m in self.meshes:
            new = Mesh.__new__(Mesh)
            new.__dict__.update(m.__dict__)
            new.paint = m.paint.tinted(r, g, b)
            out.meshes.append(new)
        return out

    def glowing(self, strength):
        out = Thing([])
        for m in self.meshes:
            new = Mesh.__new__(Mesh)
            new.__dict__.update(m.__dict__)
            new.paint = m.paint.glowing(strength)
            out.meshes.append(new)
        return out

    def islands(self, least=1):
        """Its loose pieces, each a Thing, from left to right."""
        points = np.concatenate([m.points for m in self.meshes])
        _, same = np.unique(np.round(points, 3), axis=0, return_inverse=True)
        same = same.reshape(-1)
        start, rows, columns = 0, [], []
        for m in self.meshes:
            f = same[m.faces + start]
            rows += [f[:, 0], f[:, 1]]
            columns += [f[:, 1], f[:, 2]]
            start += len(m.points)
        r, c = np.concatenate(rows), np.concatenate(columns)
        n = same.max() + 1
        count, label = connected_components(coo_matrix((np.ones(len(r)), (r, c)), (n, n)), directed=False)
        out, start = [[] for _ in range(count)], 0
        for m in self.meshes:
            mine = label[same[m.faces[:, 0] + start]]
            for k in np.unique(mine):
                out[k].append(Mesh(m.points, m.uv, m.normals, m.faces[mine == k], m.paint, m.name))
            start += len(m.points)
        out = [Thing(o) for o in out if o and sum(len(x.faces) for x in o) >= least]
        return sorted(out, key=lambda t: t.box[0][0])


def _clip(m, side):
    """The part of a mesh where side >= 0, its cut triangles divided along the edge."""
    s = side[m.faces]
    count = (s >= 0).sum(1)
    faces, extra = [m.faces[count == 3]], []
    points, uv, normals = [m.points], [m.uv], [m.normals]
    start = len(m.points)
    for f, v in zip(m.faces[(count > 0) & (count < 3)], s[(count > 0) & (count < 3)]):
        ring = []
        for k in range(3):
            a, b = k, (k + 1) % 3
            if v[a] >= 0:
                ring.append(f[a])
            if (v[a] >= 0) != (v[b] >= 0):
                t = v[a] / (v[a] - v[b])
                points.append((m.points[f[a]] * (1 - t) + m.points[f[b]] * t)[None])
                uv.append((m.uv[f[a]] * (1 - t) + m.uv[f[b]] * t)[None])
                normals.append((m.normals[f[a]] * (1 - t) + m.normals[f[b]] * t)[None])
                ring.append(start)
                start += 1
        extra += [[ring[0], ring[k], ring[k + 1]] for k in range(1, len(ring) - 1)]
    if extra:
        faces.append(np.array(extra, np.int32))
    faces = np.concatenate(faces)
    if not len(faces):
        return None
    return Mesh(np.concatenate(points), np.concatenate(uv), np.concatenate(normals), faces, m.paint, m.name)


SKIP = ('vfx', 'smoke', 'glow', 'collider', 'collision', 'shadow', 'fog')


def take(where, name, *parts):
    """A prefab of a region's (or of its named parts)."""
    out = []
    for part, points, uv, normals, faces, paint, active in library(where).parts(name):
        material, reader, tint, tiling, floats, _ = paint
        if any(w in (part + material).lower() for w in SKIP) or uv is None or reader is None:
            continue
        if parts and not any(p in part for p in parts):
            continue
        cut = floats.get('_AlphaClip', 0) > 0 or floats.get('_Surface', 0) > 0 or floats.get('_AlphaCutoffEnable', 0) > 0
        out.append(Mesh(points, uv, normals, faces, Paint(reader, tint[:3], tiling, cut), part))
    if not out:
        raise KeyError(f'{where}/{name} {parts}')
    return Thing(out)


def shape(points, faces, uv, paint, normals=None, name='made'):
    return Thing([Mesh(np.asarray(points, np.float32), np.asarray(uv, np.float32), normals, np.asarray(faces, np.int32), paint, name)])


def lathe(profile, paint, around=24, u=(0, 1), v=(0, 1)):
    """A turned body from (radius, height) pairs, seam at the back."""
    profile = np.asarray(profile, float)
    a = np.linspace(0, 2 * np.pi, around + 1) + np.pi / 2
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(profile, axis=0), axis=1))])
    points = np.array([[r * np.cos(t), y, r * np.sin(t)] for r, y in profile for t in a])
    uv = np.array([[u[0] + (u[1] - u[0]) * k / around, v[0] + (v[1] - v[0]) * s / run[-1]] for s in run for k in range(around + 1)])
    faces = []
    for i in range(len(profile) - 1):
        for k in range(around):
            p = i * (around + 1) + k
            q = p + around + 1
            faces += [[p, q, p + 1], [p + 1, q, q + 1]]
    thing = shape(points, faces, uv, paint)
    return _outward(thing)


def tube(path, radius, paint, around=8, u=(0, 1), v=(0, 1)):
    """A rope or a branch along a line of points; radius: one number or one for each point."""
    path = np.asarray(path, float)
    radius = np.broadcast_to(np.asarray(radius, float), len(path))
    way = np.gradient(path, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    side = np.cross(way, [0.0, 1.0, .01])
    side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
    up = np.cross(side, way)
    a = np.linspace(0, 2 * np.pi, around + 1)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
    points = np.array([path[i] + radius[i] * (np.cos(t) * side[i] + np.sin(t) * up[i]) for i in range(len(path)) for t in a])
    uv = np.array([[u[0] + (u[1] - u[0]) * s / run[-1], v[0] + (v[1] - v[0]) * k / around] for s in run for k in range(around + 1)])
    faces = []
    for i in range(len(path) - 1):
        for k in range(around):
            p = i * (around + 1) + k
            q = p + around + 1
            faces += [[p, q, p + 1], [p + 1, q, q + 1]]
    return _outward(shape(points, faces, uv, paint), path)


def block(width, height, depth, paint, u=(0, 1), v=(0, 1)):
    """A box standing on the ground: its front shows the whole patch of paint."""
    w, d = width / 2, depth / 2
    corners = {'front': [(-w, 0, -d), (w, 0, -d), (w, height, -d), (-w, height, -d)],
               'back': [(w, 0, d), (-w, 0, d), (-w, height, d), (w, height, d)],
               'left': [(-w, 0, d), (-w, 0, -d), (-w, height, -d), (-w, height, d)],
               'right': [(w, 0, -d), (w, 0, d), (w, height, d), (w, height, -d)],
               'top': [(-w, height, -d), (w, height, -d), (w, height, d), (-w, height, d)],
               'under': [(-w, 0, d), (w, 0, d), (w, 0, -d), (-w, 0, -d)]}
    points, faces, uv = [], [], []
    for side, c in corners.items():
        i = len(points)
        points += c
        faces += [[i, i + 2, i + 1], [i, i + 3, i + 2]]
        reach = 1 if side in ('front', 'back') else depth / width if side in ('left', 'right') else 1
        low, high = v if side in ('front', 'back', 'left', 'right') else (v[1] - (v[1] - v[0]) * min(1, depth / height), v[1])
        far = u[0] + (u[1] - u[0]) * min(1, reach)
        uv += [(u[0], low), (far, low), (far, high), (u[0], high)]
    thing = shape(points, faces, uv, paint, normals=np.repeat([[0, 0, -1], [0, 0, 1], [-1, 0, 0], [1, 0, 0], [0, 1, 0], [0, -1, 0]], 4, 0))
    return thing


def _outward(thing, path=None):
    """Turns triangles so that they look away from the middle (or from the line they were wound about)."""
    m = thing.meshes[0]
    c = m.points[m.faces]
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    middle = c.mean(1)
    if path is None:
        away = middle * [1, 0, 1]
    else:
        near = np.linalg.norm(middle[:, None] - path[None], axis=2).argmin(1)
        away = middle - path[near]
    if (n * away).sum() < 0:
        m.faces = m.faces[:, ::-1]
    m.normals = flat_normals(m.points, m.faces)
    return thing
