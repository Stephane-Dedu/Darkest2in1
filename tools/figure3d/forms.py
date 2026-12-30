"""Shapes for the Shieldbreaker: sheets of cloth laid over a body, and what Sculta has sculpted.

Everything stands in the Hellion's bind pose: centimetres, y up, z ahead, x to her right hand. A piece has points, faces that
look outward by (b - a) x (c - a), a place on its own paper (st, in centimetres) and the bones that move each point.
"""
import numpy as np


def unit(a):
    a = np.asarray(a, float)
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)


def ramp(x, low, high):
    """0 below low, 1 above high, smooth between."""
    t = np.clip((np.asarray(x, float) - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


class Piece:
    def __init__(self, name, points, faces, st, paint, sharp=None, line=1.):
        self.name, self.P, self.F, self.st, self.paint = name, np.asarray(points, float), np.asarray(faces, int), np.asarray(st, float), paint
        self.sharp, self.line = sharp, line     # the angle over which an edge stays an edge; how thick its outline is
        self.bones = None                       # name -> share, for every point
        self.canvas = None                      # drawing.Canvas over st
        self.extra = {}

    def moved(self, matrix, offset=(0, 0, 0)):
        m = np.asarray(matrix, float)
        out = Piece(self.name, self.P @ m.T + np.asarray(offset, float), self.F if np.linalg.det(m) > 0 else self.F[:, ::-1], self.st, self.paint, self.sharp, self.line)
        out.canvas, out.extra, out.bones = self.canvas, self.extra, self.bones
        return out

    def named(self, name, paint=None):
        self.name, self.paint = name, paint or self.paint
        return self

    def rigid(self, **bones):
        total = sum(bones.values())
        self.bones = [{b: w / total for b, w in bones.items()}] * len(self.P)
        return self

    def by(self, function):
        """bones for every point from function(x, y, z) -> {bone: share array}"""
        shares = function(*self.P.T)
        names = list(shares)
        w = np.stack([np.broadcast_to(np.clip(np.asarray(shares[n], float), 0, None), (len(self.P),)) for n in names], 1)
        w = w / w.sum(1, keepdims=True)
        self.bones = [{n: v for n, v in zip(names, row) if v > 1e-4} for row in w]
        return self

    @property
    def normals(self):
        a, b, c = (self.P[self.F[:, k]] for k in range(3))
        return np.cross(b - a, c - a)


def join(name, pieces, paint=None):
    """Several pieces as one; they share neither points nor paper."""
    count, shift, points, faces, st, bones = 0, 0., [], [], [], []
    for p in pieces:
        points.append(p.P)
        faces.append(p.F + count)
        low, high = p.st.min(0), p.st.max(0)
        st.append(p.st - low + [shift, 0])
        shift += high[0] - low[0] + 1.
        count += len(p.P)
        bones += p.bones or []
    out = Piece(name, np.concatenate(points), np.concatenate(faces), np.concatenate(st), paint or pieces[0].paint, pieces[0].sharp, pieces[0].line)
    out.bones = bones if len(bones) == count else None
    return out


# ---- sheets ----

def sheet(name, where, s, t, paint, around=False, flip=False, canvas=None):
    """A sheet of cloth: where(s, t) gives its points for the lines s (across) and t (down), both in the units of its own paper."""
    S, T = np.meshgrid(np.asarray(s, float), np.asarray(t, float))
    points = where(S, T).reshape(-1, 3)
    n, m = len(s), len(t)
    k = np.arange((m - 1) * n).reshape(m - 1, n)[:, :-1].reshape(-1)
    # every square is parted along its shorter diagonal
    a, b, c, d = points[k], points[k + 1], points[k + n], points[k + n + 1]
    first = np.linalg.norm(a - d, axis=1) <= np.linalg.norm(b - c, axis=1)
    faces = np.where(first[:, None, None], np.stack([np.stack([k, k + n + 1, k + 1], 1), np.stack([k, k + n, k + n + 1], 1)], 1),
                     np.stack([np.stack([k, k + n, k + 1], 1), np.stack([k + 1, k + n, k + n + 1], 1)], 1)).reshape(-1, 3)
    out = Piece(name, points, faces, np.column_stack([S.reshape(-1), T.reshape(-1)]), paint)
    if around:                          # a loop always looks away from its own middle
        middle = np.repeat(points.reshape(m, n, 3)[:, :-1].mean(1), n, axis=0)
        away = (points - middle)[faces].mean(1)
        flip = (away * out.normals).sum() < 0
    if flip:
        out.F = faces[:, ::-1]
    out.canvas, out.extra['round'] = canvas, around
    return out.cleaned()


def _cleaned(self, least=1e-5):
    keep = np.linalg.norm(self.normals, axis=1) > least
    self.F = self.F[keep]
    return self


Piece.cleaned = _cleaned


def outward(piece, axis):
    """Turns every face away from axis(points) -> the nearest point inside."""
    middle = piece.P[piece.F].mean(1)
    if ((middle - axis(middle)) * piece.normals).sum(1).mean() < 0:
        piece.F = piece.F[:, ::-1]
    return piece


def lined(piece, thick=.45):
    """Cloth that is seen from both sides: a second sheet inside, turned about, and the hem between them."""
    n = len(piece.P)
    normal = np.zeros_like(piece.P)
    for k in range(3):
        np.add.at(normal, piece.F[:, k], piece.normals)
    normal = unit(_welded(piece.P, normal))
    edge = {}
    for f in piece.F:
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            edge[(a, b)] = edge.get((a, b), 0) + 1
    rim = [(a, b) for a, b in edge if (b, a) not in edge]
    # a seam where the paper only is cut is no hem
    key = [tuple(k) for k in np.round(piece.P, 3)]
    there = {(key[a], key[b]) for a, b in rim}
    rim = [(a, b) for a, b in rim if (key[b], key[a]) not in there]
    hem = np.array([[(a, b + n, b), (a, a + n, b + n)] for a, b in rim], int).reshape(-1, 3)[:, ::-1] if rim else np.zeros((0, 3), int)
    out = Piece(piece.name, np.concatenate([piece.P, piece.P - normal * thick]), np.concatenate([piece.F, piece.F[:, ::-1] + n, hem]),
                np.concatenate([piece.st, piece.st]), piece.paint, piece.sharp, piece.line)
    out.canvas, out.extra = piece.canvas, {**piece.extra, 'inside': n}
    out.bones = piece.bones + piece.bones if piece.bones else None
    # the paper of a hem would be a line: it lies beside its edge
    return out


def _welded(points, values):
    """The sum of the values of all points that lie at the same place."""
    _, back = np.unique(np.round(points, 3), axis=0, return_inverse=True)
    back = back.reshape(-1)
    total = np.zeros((back.max() + 1, values.shape[1]))
    np.add.at(total, back, values)
    return total[back]


def smooth(piece):
    """Points split where an edge is sharp; returns points, st, faces, normals, outline normals and which point each one was."""
    angle = piece.sharp
    n = piece.normals
    size = np.linalg.norm(n, axis=1)
    flat = unit(n)
    _, spot = np.unique(np.round(piece.P, 3), axis=0, return_inverse=True)
    spot = spot.reshape(-1)
    corner = spot[piece.F]
    total = np.zeros((spot.max() + 1, 3))
    a, b, c = (piece.P[piece.F[:, k]] for k in range(3))
    wide = [np.arccos(np.clip((unit(q - p) * unit(r - p)).sum(1), -1, 1)) for p, q, r in ((a, b, c), (b, c, a), (c, a, b))]
    for k in range(3):
        np.add.at(total, corner[:, k], flat * wide[k][:, None])
    around = unit(total)
    normal = np.zeros((len(piece.F), 3, 3))
    if angle is None:
        normal[:] = around[corner]
    else:
        near = [[] for _ in range(spot.max() + 1)]
        for f, row in enumerate(corner):
            for k in range(3):
                near[row[k]].append((f, wide[k][f]))
        least = np.cos(np.radians(angle))
        for f, row in enumerate(corner):
            for k in range(3):
                normal[f, k] = sum(flat[g] * w for g, w in near[row[k]] if flat[g] @ flat[f] >= least)
        normal = unit(normal)
    flatten = np.column_stack([piece.F.reshape(-1), np.round(normal.reshape(-1, 3) * 512).astype(int)])
    _, first, back = np.unique(flatten, axis=0, return_index=True, return_inverse=True)
    source = piece.F.reshape(-1)[first]
    return piece.P[source], piece.st[source], back.reshape(-1, 3), unit(normal.reshape(-1, 3)[first]), around[spot[source]], source


# ---- strips along a path ----

def path(points, count, pull=.5):
    """A smooth line through these points: places evenly apart, and how far along each lies."""
    p = np.asarray(points, float)
    q = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    out = []
    for i in range(1, len(q) - 2):
        a, b, c, d = q[i - 1:i + 3]
        m, n = (c - a) * pull, (d - b) * pull
        t = np.linspace(0, 1, 24, endpoint=False)[:, None]
        out.append((2 * t ** 3 - 3 * t ** 2 + 1) * b + (t ** 3 - 2 * t ** 2 + t) * m + (-2 * t ** 3 + 3 * t ** 2) * c + (t ** 3 - t ** 2) * n)
    line = np.concatenate(out + [p[-1:]])
    far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    at = np.linspace(0, far[-1], count)
    return np.stack([np.interp(at, far, line[:, k]) for k in range(3)], 1), at


def ribbon(name, line, wide, across, paint, columns=3, belly=.0, count=40):
    """A strip along a path. wide(u) and across(u, tangent) for u from 0 to 1."""
    p, far = path(line, count)
    way = unit(np.gradient(p, axis=0))
    u = np.linspace(0, 1, count)
    w = np.array([wide(k) for k in u])
    side = np.array([across(k, t) for k, t in zip(u, way)], float)
    side = unit(side - way * (side * way).sum(1, keepdims=True))
    up = np.cross(way, side)
    v = np.linspace(-1, 1, columns)
    points = p[:, None] + side[:, None] * (w[:, None, None] * v[None, :, None] / 2) + up[:, None] * (belly * w[:, None, None] * (1 - v[None, :, None] ** 2))
    n = columns
    k = np.arange((count - 1) * n).reshape(count - 1, n)[:, :-1].reshape(-1)
    faces = np.stack([np.stack([k, k + n, k + 1], 1), np.stack([k + 1, k + n, k + n + 1], 1)], 1).reshape(-1, 3)
    st = np.stack(np.broadcast_arrays(w[:, None] * v[None] / 2, far[:, None]), 2)
    return Piece(name, points.reshape(-1, 3), faces, st.reshape(-1, 2), paint).cleaned()


# ---- what Sculta has made ----

def sculpted(file):
    """The named parts of a scene Sculta wrote as .obj (z up)."""
    points, faces, parts, name = [], [], {}, None
    for line in open(file):
        w = line.split()
        if not w:
            continue
        if w[0] in 'og' and len(w) > 1:
            name = w[1].split('/')[-1]
            parts.setdefault(name, [])
        elif w[0] == 'v':
            points.append([float(v) for v in w[1:4]])
        elif w[0] == 'f':
            c = [int(v.split('/')[0]) - 1 for v in w[1:]]
            parts[name] += [(c[0], c[k], c[k + 1]) for k in range(1, len(c) - 1)]
    points = np.array(points)
    out = {}
    for name, f in parts.items():
        f = np.array(f)
        used, back = np.unique(f, return_inverse=True)
        out[name] = (points[used], back.reshape(-1, 3))
    return out


def unwrapped(name, points, faces, paint, sharp=38, apart=58, line=1.):
    """A hard piece: faces that look about the same way lie side by side on its paper, seen from the front."""
    n = np.cross(points[faces[:, 1]] - points[faces[:, 0]], points[faces[:, 2]] - points[faces[:, 0]])
    size = np.linalg.norm(n, axis=1)
    faces, n, size = faces[size > 1e-7], n[size > 1e-7], size[size > 1e-7]
    flat = n / size[:, None]
    _, spot = np.unique(np.round(points, 4), axis=0, return_inverse=True)
    spot = spot.reshape(-1)
    beside = {}
    for f, row in enumerate(spot[faces]):
        for a, b in ((0, 1), (1, 2), (2, 0)):
            beside.setdefault(frozenset((row[a], row[b])), []).append(f)
    near = [[] for _ in faces]
    for g in beside.values():
        for a in g:
            near[a] += [b for b in g if b != a]
    chart, count, least = np.full(len(faces), -1), 0, np.cos(np.radians(apart))
    for seed in np.argsort(-size):
        if chart[seed] >= 0:
            continue
        way, area, todo = flat[seed] * size[seed], size[seed], [seed]
        chart[seed] = count
        while todo:
            f = todo.pop(0)
            for g in near[f]:
                if chart[g] < 0 and flat[g] @ unit(way) > least:
                    chart[g] = count
                    way = way + flat[g] * size[g]
                    todo.append(g)
        count += 1
    P, F, ST, shift, source = [], [], [], 0., []
    start = 0
    for c in range(count):
        mine = faces[chart == c]
        used, back = np.unique(mine, return_inverse=True)
        way = unit(n[chart == c].sum(0))
        up = np.array([0, 0, 1.]) if abs(way[2]) < .8 else np.array([0, 1., 0])
        x = unit(np.cross(up, way))
        y = np.cross(way, x)
        flatten = np.column_stack([points[used] @ x, points[used] @ y])
        low, high = flatten.min(0), flatten.max(0)
        P.append(points[used])
        F.append(back.reshape(-1, 3) + start)
        ST.append(flatten - low + [shift, 0])
        shift += high[0] - low[0] + .6
        start += len(used)
    out = Piece(name, np.concatenate(P), np.concatenate(F), np.concatenate(ST), paint, sharp, line)
    out.extra['charts'] = np.concatenate([np.full(len(f), c) for c, f in enumerate(F)])
    return out


def turn(yaw=0., pitch=0., roll=0.):
    """About y, then x, then z (degrees)."""
    a, b, c = np.radians([yaw, pitch, roll])
    return (np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
            @ np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]])
            @ np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]))
