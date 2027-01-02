"""What is worn and carried: gowns, wide sleeves, strips of paper, chains, plates along a line, things turned on a lathe. All of them know which
joints move them, and their paper says where they are, so that DD1's drawing can be laid on by place (wrap.rowed, wrap.folded, wrap.banded).

    g = Gown([(height, middle z, half width, ahead, behind), …]); g.sheet('robe', heights, 129); g.strands(12, levels)
    s = Sleeve('r', shoulder, up, fore, drop, radii, deep); s.sheet('sleeve_r', shares); s.strands(); s.joints()
    chain('belt', line, 24, 7., 2.6, 1.1);  plate('ring', line, half, thick, normal);  spun('jar', [(height, radius), …])"""
import paths  # noqa: F401
import numpy as np
from forms import Piece, join, lined, path, ramp, sheet, unit
from volumes import rows

DOWN = np.array([0, -1., 0])


def shared(name, u, v, K, L, closed, base, wide=.30):
    """Shares of a net of joints name{strand}_{level}: u: which strand (0..K), v: which level (0..L; below 0 it is all `base`, a dict of shares)."""
    u, v = np.asarray(u, float), np.asarray(v, float)
    u = np.mod(u, K) if closed else np.clip(u, 0, K - 1 - 1e-6)
    k = np.floor(u).astype(int)
    f = u - k
    f = f * f * (3 - 2 * f)
    top = ramp(v, -wide * .8, wide * .8)
    out = {n: w * (1 - top) for n, w in base.items()}
    left, level = top, []
    for n in range(1, L):
        low = ramp(v, n - wide, n + wide)
        level.append(left * (1 - low))
        left = left * low
    level.append(left)
    for q in range(K):
        w = np.where(k == q, 1 - f, 0) + np.where(((k + 1) % K if closed else k + 1) == q, f, 0)
        if w.max() > 0:
            for n, l in enumerate(level):
                out[f'{name}{q}_{n}'] = w * l
    return out


def teeth(count, seed, least=.35):
    """A torn hem: how long the cloth is at each share of the way round (0..1), no two teeth alike."""
    d = np.random.default_rng(seed)
    at = np.cumsum(d.uniform(.55, 1.45, count))
    at = np.concatenate([[0], at / at[-1]])
    mid = (at[:-1] + at[1:]) / 2 + d.uniform(-.18, .18, count) * np.diff(at)
    x = np.concatenate([at, mid])
    h = d.uniform(0, least, count)
    y = np.concatenate([np.r_[h, h[0]], d.uniform(.62, 1., count)])
    o = np.argsort(x)
    return lambda q: np.interp(np.mod(q, 1.), x[o], y[o])


class Gown:
    """Cloth all round a body. a: the way round, 0 ahead, 90 degrees to its left."""

    def __init__(self, rows_):
        r = np.array(sorted(rows_), float)
        self.y, self.r = r[:, 0], r[:, 1:]

    def at(self, a, y, more=0.):
        a, y = np.broadcast_arrays(np.asarray(a, float), np.asarray(y, float))
        z, w, f, b = (np.interp(y, self.y, self.r[:, k]) for k in range(4))
        c = np.cos(a)
        return np.stack([(w + more) * np.sin(a), y, z + (np.where(c > 0, f, b) + more) * c], -1)

    def points(self, K, levels, out=0.):
        """For moves.Hanging: K strands, the first ahead; levels: heights; out: how far the last ones lie on the ground beyond them."""
        a = np.arange(K) * 2 * np.pi / K
        X = np.stack([self.at(a, np.full(K, y)) for y in levels], 1)
        if out:
            end = X[:, -1] + unit(X[:, -1] * [1, 0, 1] - [0, 0, np.interp(levels[-1], self.y, self.r[:, 0])]) * out
            end[:, 1] = 1.2
            X = np.concatenate([X, end[:, None]], 1)
        return X


def tongues(count, seed, long_, thin=2.2):
    """How far a hem runs out over the ground at each share of the way round: roots of cloth, wide where they begin."""
    d = np.random.default_rng(seed)
    at = (np.arange(count) + d.uniform(-.3, .3, count)) / count
    far, wide = d.uniform(.45, 1., count) * long_, d.uniform(.7, 1.2, count) / count / thin

    def f(q):
        q = np.mod(np.asarray(q, float), 1.)[..., None]
        e = np.abs((q - at + .5) % 1. - .5) / wide
        return (far * np.clip(1 - e, 0, 1) ** 1.6).max(-1) + long_ * .05
    return f


class Sleeve:
    """A wide sleeve on an arm that is modelled straight and let down by `drop` degrees: a tube round the arm, and what hangs from the forearm.
    radii: (place along the arm, radius); deep(t): how far it hangs below the arm there (cm). Paper: across -HALF..HALF (0 on top, more: ahead), along t."""
    HALF, SPLIT = 100., .42

    def __init__(self, side, shoulder, up, fore, drop, radii, deep, K=5, L=3, start=-14., end=0.):
        self.s, self.S, self.up, self.fore, self.K, self.L = side, np.asarray(shoulder, float), up, fore, K, L
        k, a = (1 if side == 'l' else -1), np.radians(drop)
        self.d, self.o = np.array([k * np.cos(a), -np.sin(a), 0]), np.array([k * np.sin(a), np.cos(a), 0])
        self.rt, self.rr = np.array(radii, float).T
        self.deep, self.t0, self.t1 = deep, start, up + fore + end
        self.name = 'sleeve_' + side

    def base(self, S, T):
        h = np.clip(np.abs(S) / self.HALF, 0, 1)
        g = np.clip((h - self.SPLIT) / (1 - self.SPLIT), 0, 1)
        r, H = np.interp(T, self.rt, self.rr), self.deep(T)
        f = h * np.pi
        side = r * np.sin(f) * np.sign(S)
        thin = H / (H + 2.2 * r)
        side = np.where(g > 0, r * np.sign(S) * (np.sin(f) * (1 - thin) + thin * np.sin(self.SPLIT * np.pi) * (1 - g ** 1.7)), side)
        return self.S + T[..., None] * self.d + (r * np.cos(f))[..., None] * self.o + side[..., None] * np.array([0, 0, 1.]) + (H * g)[..., None] * DOWN

    def points(self):
        t = self.up + np.linspace(0, self.fore, self.K)
        low = self.base(np.full(self.K, self.HALF), t)
        top = self.S + t[:, None] * self.d
        return top[:, None] + (low - top)[:, None] * np.linspace(0, 1, self.L + 1)[None, :, None]

    def shares(self, S, T, more=None):
        s = self.s
        h = np.abs(S) / self.HALF
        g = (h - self.SPLIT) / (1 - self.SPLIT)
        top, bend = ramp(T, -16, 14), ramp(T, self.up - 14, self.up + 10)
        base = {'clavicle_' + s: (1 - top) * .55, 'upperarm_' + s: top * (1 - bend) + (1 - top) * .45, 'lowerarm_' + s: bend}
        m = ramp(T, self.up - 26, self.up - 4)
        v = np.where(g < 0, -1., g * self.L * m - (1 - m))
        return shared(self.name + '_', (T - self.up) / self.fore * (self.K - 1), v, self.K, self.L, False, base)

    def sheet(self, across=45, along=2.6, inside=.6, lining=40.):
        s = np.linspace(-1, 1, across)
        s = np.sign(s) * np.abs(s) ** .95 * self.HALF
        t = np.linspace(self.t0, self.t1, int((self.t1 - self.t0) / along))
        p = sheet(self.name, self.base, s, t, None)
        mid = p.P[p.F].mean(1)
        x = self.S + ((mid - self.S) @ self.d)[:, None] * self.d
        near = np.linalg.norm(mid - x, axis=1) < 26
        if (((mid - x) * p.normals)[near]).sum() < 0:
            p.F = p.F[:, ::-1]
        if inside:                                                                         # a lining only as far in as one can look
            m = len(p.F)
            p = lined(p, inside)
            f = np.arange(len(p.F))
            p.F = p.F[(f < m) | (f >= 2 * m) | (p.st[p.F][:, :, 1].mean(1) > self.t1 - lining)]
        p.bones = rows(self.shares(*p.st.T), len(p.P))
        return p


def strip(name, left, right, there, count, across=7, thick=.5):
    """Paper: left(t), right(t): its edges (cm across), there(s, t) -> a place; count: rows. Two sides, each with a paper of its own (charts)."""
    n = across
    t = np.linspace(0, 1, count)
    s = np.linspace(0, 1, n)
    S, T = np.meshgrid(s, t)
    X = left(T) + (right(T) - left(T)) * S
    P, N = there(X, T)
    k = np.arange((count - 1) * n).reshape(count - 1, n)[:, :-1].reshape(-1)
    F = np.concatenate([np.stack([k, k + n, k + 1], 1), np.stack([k + 1, k + n, k + n + 1], 1)])
    P, N = P.reshape(-1, 3), N.reshape(-1, 3)
    a, b, c = (P[F[:, i]] for i in range(3))
    if (np.cross(b - a, c - a) * N[F[:, 0]]).sum() < 0:
        F = F[:, ::-1]
    m = len(P)
    rim = np.concatenate([np.arange(n), np.arange(1, count) * n + n - 1, (count - 1) * n + np.arange(n - 1)[::-1], np.arange(1, count - 1)[::-1] * n])
    q = np.roll(rim, -1)
    e = {(f[i], f[(i + 1) % 3]) for f in F for i in range(3)}
    q0, q1 = (rim, q) if (rim[0], q[0]) in e else (q, rim)
    walls = np.concatenate([np.column_stack([q1, q0, q0 + m]), np.column_stack([q1, q0 + m, q1 + m])])
    return P, N, F, m, walls, X.reshape(-1), T.reshape(-1), thick


def two_sided(name, made, long_, wide):
    """A Piece out of what `strip` gives; st: across, and down from 0; its back lies `wide` + 2 farther to the right."""
    P, N, F, m, walls, X, T, thick = made
    V = np.concatenate([P + N * thick, P - N * thick])
    st = np.column_stack([X, -T * long_])
    p = Piece(name, V, np.concatenate([F, F[:, ::-1] + m, walls]), np.concatenate([st, st + [wide + 2., 0]]), None, 30, line=1.2)
    p.extra['charts'] = np.concatenate([np.zeros(len(F), int), np.ones(len(F), int), np.zeros(len(walls), int)])
    return p


def link(long_, wide, wire, n=14, m=6, flat=1.):
    """One link of a chain round 0, lying in x (its length) and y: points, triangles, paper."""
    a = np.linspace(0, 2 * np.pi, n + 1)
    c = np.stack([np.sign(np.cos(a)) * np.abs(np.cos(a)) ** .75 * long_ / 2, np.sign(np.sin(a)) * np.abs(np.sin(a)) ** .75 * wide / 2, 0 * a], 1)
    w = unit(np.gradient(c, axis=0))
    w[0] = w[-1] = unit(w[0] + w[-1])
    out = np.cross(w, [0, 0, 1.])
    b = np.linspace(0, 2 * np.pi, m + 1)
    P = c[:, None] + wire * (np.cos(b)[None, :, None] * out[:, None] + flat * np.sin(b)[None, :, None] * np.array([0, 0, 1.]))
    k = np.arange(n * (m + 1)).reshape(n, m + 1)[:, :-1].reshape(-1)
    F = np.concatenate([np.stack([k, k + 1, k + m + 1], 1), np.stack([k + 1, k + m + 2, k + m + 1], 1)])
    far = np.linspace(0, np.pi * (long_ + wide) / 2, n + 1)
    st = np.stack(np.broadcast_arrays(b[None] * wire, far[:, None]), -1)
    P, st = P.reshape(-1, 3), st.reshape(-1, 2)
    q0, q1, q2 = (P[F[:, i]] for i in range(3))
    mid = np.repeat(c, m + 1, 0)[F[:, 0]]
    if (np.cross(q1 - q0, q2 - q0) * (q0 - mid)).sum() < 0:
        F = F[:, ::-1]
    return P, F, st


def chain(name, line, count, long_, wide, wire, normal=None, closed=False, seed=1, loose=6., flat=1.):
    """Links along a line, every other one on edge. normal(p): away from what it lies on. -> piece, and the place of each point's link (for its shares)."""
    d = np.random.default_rng(seed)
    p, _ = path(np.asarray(line, float), count + (1 if closed else 0))
    way = unit(np.gradient(p, axis=0))
    if closed:
        way[0] = way[-1] = unit(way[0] + way[-1])
        p, way = p[:-1], way[:-1]
    Ps, Fs, Ss, Cs, Ms, at = [], [], [], [], [], 0
    for k, (c, w) in enumerate(zip(p, way)):
        up = unit(np.asarray(normal(c), float)) if normal else np.array([0, 0, 1.])
        z = unit(up - w * (up @ w))
        y = np.cross(z, w)
        a = np.radians((82 if k % 2 else 10) + d.uniform(-loose, loose))
        y, z = y * np.cos(a) + z * np.sin(a), z * np.cos(a) - y * np.sin(a)
        P, F, st = link(long_ * d.uniform(.95, 1.06), wide * d.uniform(.93, 1.07), wire * d.uniform(.9, 1.1), flat=flat)
        Ps.append(P @ np.stack([w, y, z]) + c); Fs.append(F + at); Ss.append(st + [k * (2 * np.pi * wire + 1.), 0]); Cs.append(np.full(len(F), k)); Ms.append(np.repeat(c[None], len(P), 0))
        at += len(P)
    out = Piece(name, np.concatenate(Ps), np.concatenate(Fs), np.concatenate(Ss), None, None, line=.9)
    out.extra['charts'] = np.concatenate(Cs)
    return out, np.concatenate(Ms)


def plate(name, line, half, thick, normal, count=24, sharp=24, line_=1.2):
    """A forged strip along a line: half, thick: half its width and thickness (numbers, or pairs of lists along it); its cross-section has two edges.
    st: across (0 in the middle of its face; its back beside it), along."""
    c, at = path(line, count) if len(line) > 2 else (np.linspace(line[0], line[1], count), np.linspace(0, np.linalg.norm(np.subtract(line[1], line[0])), count))
    w = unit(np.gradient(c, axis=0))
    n = np.asarray(normal, float)
    n = np.repeat(n[None], count, 0) if n.ndim == 1 else np.stack([np.interp(np.linspace(0, 1, count), np.linspace(0, 1, len(n)), n[:, k]) for k in range(3)], 1)
    n = unit(n - w * (n * w).sum(1, keepdims=True))
    x = np.cross(w, n)
    e = np.linspace(0, 1, count)
    H = np.interp(e, np.linspace(0, 1, np.size(half)), np.atleast_1d(half)); D = np.interp(e, np.linspace(0, 1, np.size(thick)), np.atleast_1d(thick))
    a, b = np.array([-1, -.62, 0, .62, 1, .62, 0, -.62, -1.]), np.array([0, .8, 1., .8, 0, -.8, -1., -.8, 0])
    P = c[:, None] + (H[:, None] * a)[..., None] * x[:, None] + (D[:, None] * b)[..., None] * n[:, None]
    m = len(a)
    k = np.arange((count - 1) * m).reshape(count - 1, m)[:, :-1].reshape(-1)
    F = np.concatenate([np.stack([k, k + m, k + 1], 1), np.stack([k + 1, k + m, k + m + 1], 1)])
    P = P.reshape(-1, 3)
    q0, q1, q2 = (P[F[:, i]] for i in range(3))
    if (np.cross(q1 - q0, q2 - q0) * (q0 - np.repeat(c, m, 0)[F[:, 0]])).sum() < 0:
        F = F[:, ::-1]
    big = H.max()
    across = np.where(np.arange(m) <= 4, a, 2.2 - a)                                         # its back lies beside its face, turned over
    st = np.stack(np.broadcast_arrays(across[None] * H[:, None] * 0 + np.where(np.arange(m) <= 4, a[None] * H[:, None], 2.2 * big - a[None] * H[:, None]), at[:, None]), -1).reshape(-1, 2)
    p = Piece(name, P, F, st, None, sharp, line=line_)
    col = np.arange(m)[None].repeat(count, 0).reshape(-1)[F]
    p.extra['charts'] = (col.min(1) >= 4).astype(int)
    return _split(p).cleaned()


def _split(p):
    """A point on two papers becomes two."""
    c = p.extra['charts']
    key = np.column_stack([p.F.reshape(-1), np.repeat(c, 3)])
    u, back = np.unique(key, axis=0, return_inverse=True)
    m = p.P[u[:, 0]]
    st = p.st[u[:, 0]].copy()
    out = Piece(p.name, m, back.reshape(-1, 3), st, None, p.sharp, p.line)
    out.extra = dict(p.extra)
    # the edge between face and back (its fifth column) is told for the face; on the back it lies where the back begins
    return out


def spun(name, profile, around=28, sharp=36, axis=(0, 1., 0), seam=(0, 0, -1.), line=1.1):
    """Turned on a lathe: (height, radius) from its foot to its top. st: round it (0 opposite the seam), height."""
    r = np.array(profile, float)
    R = r[:, 1].max()
    y = unit(np.asarray(axis, float))
    z = -unit(np.asarray(seam, float) - y * (np.asarray(seam, float) @ y))
    x = np.cross(y, z)
    a = np.linspace(-np.pi, np.pi, around + 1)
    far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(r, axis=0), axis=1))])
    P = (r[:, 0, None, None] * y + r[:, 1, None, None] * (np.sin(a)[None, :, None] * x + np.cos(a)[None, :, None] * z)).reshape(-1, 3)
    m = around + 1
    k = np.arange((len(r) - 1) * m).reshape(len(r) - 1, m)[:, :-1].reshape(-1)
    F = np.concatenate([np.stack([k, k + 1, k + m], 1), np.stack([k + 1, k + m + 1, k + m], 1)])
    q0, q1, q2 = (P[F[:, i]] for i in range(3))
    mid = q0 @ y
    if (np.cross(q1 - q0, q2 - q0) * (q0 - mid[:, None] * y)).sum() < 0:
        F = F[:, ::-1]
    st = np.stack(np.broadcast_arrays(a[None] * R, far[:, None]), -1).reshape(-1, 2)
    p = Piece(name, P, F, st, None, sharp, line=line)
    p.extra['heights'] = far, r[:, 0], R
    return p.cleaned()


def many(name, pieces):
    """Several pieces that share a name and a paint, each part of them on its own paper."""
    c, n = [], 0
    for p in pieces:
        q = p.extra.get('charts', np.zeros(len(p.F), int))
        c.append(q + n)
        n += q.max() + 1
    out = join(name, pieces)
    out.extra['charts'] = np.concatenate(c)
    return out


class Mantle:
    """What lies over the shoulders, all round the neck: path(a) -> a line of places from the neck outwards and down for each way round
    (0 ahead); long_(a): how much of it is cloth (cm). at(a, d): the place so far along it, for what lies on top."""

    def __init__(self, line, long_, n=121, m=26, wide=34., most=None):
        self.n, self.m, self.R = n, m, wide
        self.a = np.linspace(-np.pi, np.pi, n)
        self.long = np.array([float(long_(q)) for q in self.a])
        self.long[-1] = self.long[0]
        self.most = most or self.long.max() + 6
        self.lines = []
        for q in self.a:
            p, at = path(line(q), 90)
            at = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
            t = np.linspace(0, max(at[-1], self.most), 90)
            end = unit(p[-1] - p[-6])
            q_ = np.stack([np.interp(t, at, p[:, k]) for k in range(3)], 1) + np.clip(t - at[-1], 0, None)[:, None] * end
            self.lines.append(q_)
        self.lines = np.array(self.lines)
        self.reach = np.array([np.linalg.norm(np.diff(q, axis=0), axis=1).sum() for q in self.lines])

    def at(self, a, d, up=0.):
        a = (np.asarray(a, float) + np.pi) % (2 * np.pi) - np.pi
        i = (a + np.pi) / (2 * np.pi) * (self.n - 1)
        j = np.asarray(d, float) / np.interp(a, self.a, self.reach) * 89
        i, j = np.broadcast_arrays(i, j)
        one = i.ndim == 0
        i, j = np.atleast_1d(i), np.atleast_1d(j)
        from scipy import ndimage
        g = lambda i, j: np.stack([ndimage.map_coordinates(self.lines[..., k], [np.clip(i, 0, self.n - 1), np.clip(j, 0, 89)], order=1, mode='nearest') for k in range(3)], -1)  # noqa: E731
        p = g(i, j)[0] if one else g(i, j)
        if np.any(up):
            p = p + self.normal(a, d)[...] * np.asarray(up, float)[..., None]
        return p

    def normal(self, a, d):
        e = .04
        x = self.at(np.asarray(a) + e, d) - self.at(np.asarray(a) - e, d)
        y = self.at(a, np.asarray(d) + 1.5) - self.at(a, np.maximum(np.asarray(d) - 1.5, 0))
        n = unit(np.cross(y, x))
        return n

    def sheet(self, name, wave=(1.5, 1.), folds=9., depth=1.2, inside=.7, seed=6, press=2.2):
        from weave import cloth
        top = 60.
        S = self.a * self.R

        def base(X, T):
            q = X / self.R
            d = T / top * np.interp(q, self.a, self.long)
            p = self.at(q, d)
            return p + self.normal(q, np.maximum(d, 2.)) * ((T / top) * (wave[0] * np.sin(q * 12 + .5) + wave[1] * np.sin(q * 21 + 2)) + .3)[..., None]

        def lines(c):
            d = c.dice
            for x in np.arange(-np.pi * self.R + 4, np.pi * self.R - 3, folds):
                c.stroke([(x + d.uniform(-1, 1), 4), (x + d.uniform(-3, 3), 28), (x + d.uniform(-4, 4), 56)], (0, 1.4, 1.0, 0), .08)
        return cloth(name, base, S, np.linspace(0, top, self.m), None, lines if depth else None, depth=depth, wide=press, loop=2 * np.pi * self.R, seed=seed, inside=inside)


def pillow(name, sheet_, thick, dot, soft_=.42, at=None, least=14., grid=3.2):
    """A thing cut out of its drawing and stuffed: thick: half its depth in the middle; at: which dot of the drawing is 0. It looks along z."""
    import cv2
    import wrap
    m = sheet_.d['mask'] > 0
    per = sheet_.big / dot
    d = cv2.distanceTransform(np.pad(m.astype(np.uint8), 1), cv2.DIST_L2, 5)[1:-1, 1:-1] / per
    D = np.quantile(d[m], .985)
    hgt = np.sqrt(np.clip(1 - (1 - np.clip(d / D, 0, 1)) ** 2, 0, 1)) ** (2 * soft_)
    from scipy import ndimage
    f = lambda x, y: .35 + (thick - .35) * ndimage.map_coordinates(hgt, [np.clip(y * per, 0, m.shape[0] - 1), np.clip(x * per, 0, m.shape[1] - 1)], order=1)  # noqa: E731
    p = wrap.cutout(name, m, per, f, least, grid)
    o = np.asarray(at if at is not None else (m.shape[1] / sheet_.big / 2, 0), float) * dot
    p.P = np.column_stack([p.P[:, 0] - o[0], o[1] - p.P[:, 1], p.P[:, 2]])
    c = p.extra['charts'] == 0
    n = np.cross(p.P[p.F[:, 1]] - p.P[p.F[:, 0]], p.P[p.F[:, 2]] - p.P[p.F[:, 0]])
    if n[c][:, 2].sum() < 0:
        p.F = p.F[:, ::-1]
    p.sharp = 60
    p.extra['pillow'] = sheet_.d['ink'].shape[1] / sheet_.big * dot + 2.
    return p


def slab(name, mask, per, near, far, origin=(0., 0.), least=14., grid=7., eps=.3, faces=True, sharp=30, line=1.2, long_=150.):
    """A board cut out of a drawing, or out of `filled` corners. mask: True inside, its rows go down; per: its dots for one unit; origin: the unit at which its first
    dot lies (x, y; y up). near, far: where its two faces lie across, numbers or functions of (x, y). Holes stay holes. Each face has a paper of its own,
    and so have its edges, along the cut, so that wood and iron run on over them. faces: False leaves only the edges."""
    import cv2
    from scipy.spatial import Delaunay
    m = np.pad(np.asarray(mask).astype(np.uint8), 1)
    per_ = float(per)
    rims = []
    for c in cv2.findContours(m, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)[0]:
        c = c[:, 0].astype(np.float32)
        if len(c) < 3 or np.linalg.norm(np.diff(np.r_[c, c[:1]], axis=0), axis=1).sum() / per_ < least:
            continue
        k = cv2.approxPolyDP(c[:, None], eps * per_, True)[:, 0] / per_
        out = []
        for a, b in zip(k, np.roll(k, -1, 0)):                                               # long straight ones get points on the way
            n = max(1, int(np.linalg.norm(b - a) / (grid * .86)))
            out += [a + (b - a) * j / n for j in range(n)]
        rims.append(np.array(out))
    rim = np.concatenate(rims)
    h, w = m.shape
    deep = cv2.distanceTransform(m, cv2.DIST_L2, 5) / per_
    look = lambda q: deep[(q[..., 1] * per_).astype(int).clip(0, h - 1), (q[..., 0] * per_).astype(int).clip(0, w - 1)]  # noqa: E731
    gx, gy = np.meshgrid(np.arange(grid * .43, w / per_, grid), np.arange(grid * .43, h / per_, grid))
    g = np.column_stack([gx.reshape(-1), gy.reshape(-1)])
    P = np.concatenate([rim, g[look(g) > grid * .36]])
    F = Delaunay(P).simplices
    F = F[(look(np.einsum('kj,njd->nkd', np.array([[.34, .33, .33], [.6, .2, .2], [.2, .6, .2], [.2, .2, .6]]), P[F])) > .05).mean(1) > .7]
    a, b, c = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]
    turn = (b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0] > 0                  # rows go down: seen from the near side they run the other way round
    F[turn] = F[turn][:, ::-1]
    X, Y = P[:, 0] - 1 / per_ + origin[0], origin[1] - (P[:, 1] - 1 / per_)
    get = lambda f: np.asarray(f(X, Y) if callable(f) else np.full(len(X), float(f)), float)  # noqa: E731
    Zn, Zf = get(near), get(far)
    n = len(P)
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    there = set(map(tuple, e))
    after = {}
    for x, y in e:
        if (y, x) not in there:
            after.setdefault(x, []).append(y)
    Ps, Fs, Ss, Cs, at, chart, beside = [], [], [], [], 0, 0, 0.
    if faces:
        wide = X.max() - X.min() + 2.
        beside = X.max() + wide + 2.
        Ps += [np.column_stack([X, Y, Zn]), np.column_stack([X, Y, Zf])]
        Ss += [np.column_stack([X, Y]), np.column_stack([X + wide, Y])]
        Fs += [F, F[:, ::-1] + n]
        Cs += [np.zeros(len(F), int), np.ones(len(F), int)]
        at, chart = 2 * n, 2
    while after:                                                                             # its edges, loop by loop, in lengths that find room on the page
        k = next(iter(after))
        loop = [k]
        while loop[-1] in after:
            q = after[loop[-1]].pop()
            if not after[loop[-1]]:
                del after[loop[-1]]
            loop.append(q)
        far_ = np.r_[0, np.cumsum(np.hypot(np.diff(X[loop]), np.diff(Y[loop])))]
        i = 0
        while i < len(loop) - 1:
            j = i + 1
            while j < len(loop) - 1 and far_[j + 1] - far_[i] < long_:
                j += 1
            v, t, r = np.array(loop[i:j + 1]), far_[i:j + 1], j - i + 1
            Ps.append(np.concatenate([np.column_stack([X[v], Y[v], Zn[v]]), np.column_stack([X[v], Y[v], Zf[v]])]))
            q = np.concatenate([np.column_stack([Zn[v], t]), np.column_stack([Zf[v], t])])
            Ss.append(q - q.min(0) + [beside, Y.min() if faces else 0.])                     # each beside the one before it: the page of a part is no larger than it has to be
            beside += np.ptp(q[:, 0]) + 1.5
            o = np.arange(r - 1)
            f = np.concatenate([np.column_stack([o + 1, o, o + r]), np.column_stack([o + 1, o + r, o + 1 + r])]) + at
            Fs.append(f)
            Cs.append(np.full(len(f), chart))
            at, chart, i = at + 2 * r, chart + 1, j
    p = Piece(name, np.concatenate(Ps), np.concatenate(Fs), np.concatenate(Ss), None, sharp, line=line)
    p.extra['charts'] = np.concatenate(Cs)
    return p


def filled(corners, per=8., holes=()):
    """Corners (y up) as the mask of a slab: mask, per, origin."""
    import cv2
    q = np.asarray(corners, float)
    low, high = q.min(0) - 1, q.max(0) + 1
    m = np.zeros(np.ceil((high - low)[::-1] * per).astype(int) + 1, np.uint8)
    dots = lambda c: np.round((np.asarray(c, float) * [1, -1] + [-low[0], high[1]]) * per * 16).astype(np.int32)  # noqa: E731
    cv2.fillPoly(m, [dots(q)], 1, cv2.LINE_8, 4)
    for c in holes:
        cv2.fillPoly(m, [dots(c)], 0, cv2.LINE_8, 4)
    return dict(mask=m > 0, per=per, origin=(low[0], high[1]))


def facing(out, up=(0, 1., 0)):
    """Columns: to the right of who looks at it, up, towards who looks: for a pillow or a plate that looks along `out`."""
    z = unit(np.asarray(out, float))
    x = unit(np.cross(np.asarray(up, float), z))
    return np.stack([x, np.cross(z, x), z], 1)


def boxes(name, parts, sharp=20, apart=50, line=1.2):
    """Boxes and pyramids as one hard thing. parts: ('box', low, high) or ('spike', middle of its foot, half width x, half width y, axis, height)."""
    from forms import unwrapped
    P, F = [], []
    for k, *v in parts:
        n = sum(len(p) for p in P)
        if k == 'box':
            a, b = np.array(v[0], float), np.array(v[1], float)
            p = np.array([[(a, b)[i][0], (a, b)[j][1], (a, b)[l][2]] for i in (0, 1) for j in (0, 1) for l in (0, 1)])
            f = np.array([(0, 1, 3), (0, 3, 2), (4, 6, 7), (4, 7, 5), (0, 4, 5), (0, 5, 1), (2, 3, 7), (2, 7, 6), (0, 2, 6), (0, 6, 4), (1, 5, 7), (1, 7, 3)])
        else:
            c, hx, hy, ax, h = np.array(v[0], float), v[1], v[2], v[3], v[4]
            e = np.eye(3)
            x, y, z = e[(ax + 1) % 3] * hx, e[(ax + 2) % 3] * hy, e[ax] * h
            p = np.stack([c - x - y, c + x - y, c + x + y, c - x + y, c + z])
            f = np.array([(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)])
            if h < 0:
                f = f[:, ::-1]
        q = p[f]
        out = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        wrong = (out * (q.mean(1) - p.mean(0))).sum(1) < 0
        f = np.where(wrong[:, None], f[:, ::-1], f)
        P.append(p); F.append(f + n)
    p = unwrapped(name, np.concatenate(P), np.concatenate(F), None, sharp=sharp, apart=apart, line=line)
    return p


def ball(name, r, centre, spikes=(), around=22, seed=1, long_=.32, wide=.17):
    """A ball of iron with spikes; spikes: directions. st: round it, from its foot to its top."""
    t = np.linspace(-np.pi / 2, np.pi / 2, around // 2 + 1)
    d = np.random.default_rng(seed)
    p = spun(name, np.column_stack([np.sin(t) * r, np.maximum(np.cos(t) * r, .02)]), around, sharp=70)
    p.P = p.P * (1 + .02 * np.sin(p.P @ [1.1, .7, .9] / r * 6)[:, None])
    p.extra['charts'] = np.zeros(len(p.F), int)
    out = [p]
    from volumes import horn
    for i, v in enumerate(spikes):
        v = unit(np.asarray(v, float))
        s = r * long_ * d.uniform(.8, 1.2)
        out.append(horn('s', [v * r * .92, v * (r + s * .5), v * (r + s)], [r * wide, r * wide * .62, .15], around=5, count=4, seed=seed + i, flat=.9, rough=.12))
    m = many(name, out)
    return m.moved(np.eye(3), centre)


def round_about(n, seed=1, flat=1.):
    """n directions, evenly and yet not quite."""
    d = np.random.default_rng(seed)
    k = np.arange(n) + .5
    a, h = k * 2.39996 + d.uniform(-.25, .25, n), 1 - 2 * k / n
    r = np.sqrt(1 - h * h)
    return np.stack([r * np.cos(a), h * flat, r * np.sin(a)], 1)
