"""Flesh, skulls, horns and guts: blended volumes and their mesh, papers for the painter, tubes along a line.

    f = join(ell(p, c, r), cap(p, a, b, ra, rb), k)     distances in centimetres; k: how softly two volumes run together; `less` cuts
    P, F = meshed(f, low, high, step)                    points and triangles, one body, no crumbs
    piece = paper(name, P, F, looks, ups)                several flat papers, each seen from without, none lying over itself
    piece = horn(name, line, radii); tube(name, line, r) horns, bones, teeth, guts"""
import paths  # noqa: F401
import numpy as np
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from forms import Piece, path
import soft
from weave import cloth

unit = lambda a: np.asarray(a, float) / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)  # noqa: E731


def ell(p, c, r, axes=None):
    q = p - np.asarray(c, float)
    if axes is not None:
        q = q @ np.asarray(axes).T
    r = np.asarray(r, float)
    k = np.linalg.norm(q / r, axis=-1)
    k2 = np.linalg.norm(q / r ** 2, axis=-1)
    return k * (k - 1) / np.maximum(k2, 1e-6)


def cap(p, a, b, ra, rb):
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * (b - a), axis=-1) - (ra + (rb - ra) * t)


def join(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


less = lambda a, b, k: -join(-a, b, k)  # noqa: E731


def nets(value, low, step):
    """A surface through a field of numbers: one point in every cell it passes, squares between them."""
    inside = value < 0
    c = np.stack([inside[i:inside.shape[0] - 1 + i, j:inside.shape[1] - 1 + j, k:inside.shape[2] - 1 + k] for i in (0, 1) for j in (0, 1) for k in (0, 1)])
    mixed = c.any(0) & ~c.all(0)
    cells = np.argwhere(mixed)
    number = np.full(mixed.shape, -1)
    number[tuple(cells.T)] = np.arange(len(cells))
    total, count = np.zeros((len(cells), 3)), np.zeros(len(cells))
    corners = np.array([(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)])
    for a in range(8):
        for ax in range(3):
            b = corners[a].copy()
            if b[ax]:
                continue
            b[ax] = 1
            va, vb = value[tuple((cells + corners[a]).T)], value[tuple((cells + b).T)]
            cross = (va < 0) != (vb < 0)
            t = np.where(cross, va / np.where(cross, va - vb, 1), 0)
            at = cells + corners[a] + t[:, None] * np.eye(3)[ax]
            total[cross] += at[cross]
            count[cross] += 1
    points = low + (total / count[:, None]) * step
    faces = []
    for ax in range(3):
        u, v = (ax + 1) % 3, (ax + 2) % 3
        a = inside
        s0 = [slice(None)] * 3
        s1 = [slice(None)] * 3
        s0[ax], s1[ax] = slice(0, -1), slice(1, None)
        flip = a[tuple(s0)] != a[tuple(s1)]
        e = np.argwhere(flip)
        e = e[(e[:, u] > 0) & (e[:, v] > 0) & (e[:, u] < a.shape[u] - 1) & (e[:, v] < a.shape[v] - 1)]
        du, dv = np.eye(3, dtype=int)[u], np.eye(3, dtype=int)[v]
        n = [number[tuple((e - i * du - j * dv).T)] for i, j in ((0, 0), (1, 0), (1, 1), (0, 1))]
        up = a[tuple(e.T)]                                   # inside first: the face looks along the axis
        q = np.stack(n, 1)
        q = np.where(up[:, None], q, q[:, ::-1])
        faces += [q[:, [0, 1, 2]], q[:, [0, 2, 3]]]
    return points, np.concatenate(faces)


def relaxed(P, F, field_, rounds=4):
    """Evens out the points and sets them back on the surface."""
    from scipy.sparse import coo_matrix
    n = len(P)
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    e = np.concatenate([e, e[:, ::-1]])
    A = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (n, n)).tocsr()
    A.data[:] = 1
    deg = np.asarray(A.sum(1)).ravel()
    for _ in range(rounds):
        P = P * .4 + (A @ P) / deg[:, None] * .6
        for _ in range(2):
            v = field_(P)
            g = np.stack([(field_(P + d) - field_(P - d)) / .4 for d in np.eye(3) * .2], 1)
            P = P - g * (v / np.maximum((g * g).sum(1), .2))[:, None]
    return P


def meshed(f, low, high, step, rounds=3, keep=None):
    low, high = np.asarray(low, float), np.asarray(high, float)
    n = np.ceil((high - low) / step).astype(int) + 1
    v = np.empty(n, np.float32)
    ys, zs = low[1] + np.arange(n[1]) * step, low[2] + np.arange(n[2]) * step
    for i in range(0, n[0], 24):                                                            # a slice at a time: memory
        xs = low[0] + np.arange(i, min(n[0], i + 24)) * step
        v[i:i + 24] = f(np.stack(np.meshgrid(xs, ys, zs, indexing='ij'), -1))
    P, F = nets(v, low, step)
    P = relaxed(P, F, f, rounds)
    a, b, c = (P[F[:, k]] for k in range(3))
    g = np.stack([f(P[F].mean(1) + d) - f(P[F].mean(1) - d) for d in np.eye(3) * .4], 1)
    if ((np.cross(b - a, c - a)) * g).sum() < 0:
        F = F[:, ::-1]
    _, of = connected_components(coo_matrix((np.ones(len(F) * 2), (np.r_[F[:, 0], F[:, 1]], np.r_[F[:, 1], F[:, 2]])), (len(P), len(P))), directed=False)
    F = F[np.bincount(of[F[:, 0]])[of[F[:, 0]]] > len(F) * .02]                              # no crumbs
    used, back = np.unique(F, return_inverse=True)
    return P[used], back.reshape(-1, 3)


def _behind(P, F, look, up, per=1.2, deep=1.5):
    """Which of these triangles have another of them before them, seen from that side."""
    u = unit(np.cross(np.array(up, float), look))
    v = np.cross(look, u)
    q = np.column_stack([P @ u, P @ v])
    low, high = q[F].min((0, 1)), q[F].max((0, 1))
    k = min(per, 1600 / max(high - low))
    size = np.ceil((high - low) * k).astype(int) + 2
    d = P @ look
    pic = soft.Picture(int(size[0]), int(size[1]))
    pic.draw(np.column_stack([(q - low) * k + 1, 3000 - d, np.ones(len(P))]).astype(np.float32), F)
    front = np.full(size[1] * size[0], -1e9)
    f = pic.face.reshape(-1)
    on = f >= 0
    front[on] = (d[F[f[on]]] * pic.bary.reshape(-1, 3)[on]).sum(1)
    c = P[F].mean(1)
    x = np.clip(((np.column_stack([c @ u, c @ v]) - low) * k + 1).astype(int), 0, size - 1)
    hidden = front[x[:, 1] * size[0] + x[:, 0]] > c @ look + deep
    if hidden.any():                                                                         # whole patches, not single triangles
        from scipy.sparse import coo_matrix as M
        e = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1)
        key = e[:, 0].astype(np.int64) * len(P) + e[:, 1]
        o = np.argsort(key, kind='stable')
        same = key[o][1:] == key[o][:-1]
        i, j = o[:-1][same] % len(F), o[1:][same] % len(F)
        A = M((np.ones(2 * len(i)), (np.r_[i, j], np.r_[j, i])), (len(F), len(F))).tocsr()
        h = hidden.astype(float)
        for _ in range(6):
            h = np.maximum(h * .8, (A @ h) / 3)
        hidden = hidden | (h > .55)
    return hidden


def paper(name, P, F, look, ups, bias=None, least=.10):
    """Several flat papers, each seen from without; look: directions, ups: what is up on each."""
    look = np.array([unit(np.array(v, float)) for v in look])
    n = unit(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]))
    turned = n @ look.T
    score = turned + (np.asarray(bias, float) if bias is not None else 0)
    # neighbours agree: a few rounds of asking those beside
    e = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1)
    key = e[:, 0].astype(np.int64) * len(P) + e[:, 1]
    o = np.argsort(key, kind='stable')
    same = key[o][1:] == key[o][:-1]
    i, j = o[:-1][same] % len(F), o[1:][same] % len(F)
    A = coo_matrix((np.ones(2 * len(i)), (np.r_[i, j], np.r_[j, i])), (len(F), len(F))).tocsr()
    many = np.maximum(np.asarray(A.sum(1)), 1)
    calm = score.copy()
    for _ in range(18):                                                                      # not each triangle for itself: a wish spreads to those beside
        calm = .35 * calm + .65 * (A @ calm) / many
    may = turned > least
    way = np.where(may, calm, turned - 9).argmax(1)
    dice = np.random.default_rng(1)
    for _ in range(40):                                                                      # and one between two others goes with them
        votes = np.stack([A @ (way == k).astype(float) for k in range(len(look))], 1)
        new = np.where(may, votes + .3 * np.clip(calm, -1, 1), turned - 9).argmax(1)
        go = dice.random(len(F)) < .5
        way = np.where(go, new, way)
    look, ups = np.concatenate([look] * 3), list(ups) * 3
    for c in range(len(look) - len(look) // 3):                                              # what lies behind something else on the same paper gets one of its own
        here = np.flatnonzero(way == c)
        if len(here):
            way[here[_behind(P, F[here], look[c], ups[c])]] = c + len(look) // 3
    pts, fs, st, chart, shift, start = [], [], [], [], 0., 0
    for c in range(len(look)):
        mine = F[way == c]
        if not len(mine):
            continue
        u = unit(np.cross(np.array(ups[c], float), look[c]))
        v = np.cross(look[c], u)
        used, back = np.unique(mine, return_inverse=True)
        q = np.column_stack([P[used] @ u, P[used] @ v])
        low, high = q.min(0), q.max(0)
        pts.append(P[used]); fs.append(back.reshape(-1, 3) + start); st.append(q - low + [shift, 0]); chart.append(np.full(len(mine), len(chart)))
        shift += high[0] - low[0] + 1.5
        start += len(used)
    p = Piece(name, np.concatenate(pts), np.concatenate(fs), np.concatenate(st), None, None, line=1.6)
    p.extra['charts'] = np.concatenate(chart)
    return p


def horn(name, line, radii, around=9, count=14, seed=1, flat=.8, twist=.5, rough=.10):
    line, radii = np.asarray(line, float), np.asarray(radii, float)
    c, at = path(line, count)
    r = np.interp(at, np.linspace(0, at[-1], len(radii)), radii)
    way = unit(np.gradient(c, axis=0))
    x = unit(np.cross([.3, .2, 1.], way))
    y = np.cross(way, x)
    Q = max(radii) * .8
    dice = np.random.default_rng(seed).uniform(1 - rough, 1 + rough, (count, around + 1))
    dice[:, -1] = dice[:, 0]

    def base(S, T):
        a = S / Q + twist * T / at[-1]
        i = np.interp(T, at, np.arange(count))
        get = lambda v: np.stack([np.interp(i, np.arange(count), v[:, k]) for k in range(3)], -1)  # noqa: E731
        k = np.interp(T, at, r) * dice
        return get(c) + (k * np.cos(a))[..., None] * get(x) + (k * np.sin(a) * flat)[..., None] * get(y)
    s = np.linspace(-np.pi, np.pi, around + 1) * Q
    return cloth(name, base, s, at, None, None, depth=.0, wide=1., loop=2 * np.pi * Q, seed=seed)


def rows(shares, n):
    names = list(shares)
    w = np.stack([np.broadcast_to(np.clip(shares[k], 0, None), (n,)) for k in names], 1)
    w = w / np.maximum(w.sum(1, keepdims=True), 1e-9)
    return [{k: v for k, v in zip(names, row) if v > 1e-3} for row in w]


def tube(name, line, r, seed=1, step=5., around=10, marks=True):
    """A gut, a rope of flesh: it swells and narrows, short lines run across it."""
    d = np.random.default_rng(seed)
    n = max(12, int(np.linalg.norm(np.diff(line, axis=0), axis=1).sum() / step))
    c, at = path(line, n)
    way = unit(np.gradient(c, axis=0))
    # the frame is carried along: no sudden twists
    x = np.zeros_like(way)
    x[0] = unit(np.cross([.2, 1, .1], way[0]))
    for k in range(1, n):
        x[k] = unit(x[k - 1] - way[k] * (x[k - 1] @ way[k]))
    y = np.cross(way, x)
    beat = 1 + .085 * np.sin(np.arange(n) * .95 + d.uniform(0, 6)) + .05 * np.sin(np.arange(n) * .37)
    Q = r

    def base(S, T):
        i = np.interp(T, at, np.arange(n))
        get = lambda v: np.stack([np.interp(i, np.arange(n), v[:, k]) for k in range(3)], -1)  # noqa: E731
        k = r * np.interp(i, np.arange(n), beat)
        return get(c) + (k * np.cos(S / Q))[..., None] * get(x) + (k * np.sin(S / Q))[..., None] * get(y)

    def rings(cv):
        for t in np.arange(3, at[-1], 6.6):
            s = d.uniform(-np.pi, np.pi) * Q
            cv.stroke([(s - 7, t - 1), (s, t + 1.4), (s + 7, t - .6)], (0, 1.4, 0), .1)
    p = cloth(name, base, np.linspace(-np.pi, np.pi, around + 1) * Q, at, None, rings if marks else None, depth=.7, wide=1.4, loop=2 * np.pi * Q, seed=seed)
    if at[-1] > 330:                                                                         # it lies on the page in lengths
        p.extra['charts'] = (p.st[p.F][:, :, 1].mean(1) / (at[-1] / np.ceil(at[-1] / 260) + 1e-6)).astype(int)
    return p
