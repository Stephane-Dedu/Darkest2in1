"""DD1's own drawing of a monster, put round the shape that was made after it.

    d = wrap.Drawing(folder, 'swine_prince', 'combat', slots=['torso'])          several parts as they stand together; places in DD1's units, y up
    d = wrap.Part(folder, 'swine_prince', 'combat', 'right_arm')                  one part by itself; places in its own dots, y down
    C, K, A = wrap.seen(look, d, pairs, side, unit=.64)                           from the side DD1 drew it: pairs of (on the figure as seen from there, on the drawing)
    C, K, A = wrap.limb(look, part, axis, places, side)                           round a limb: axis: places along it in space, places: the same places on the drawing
    rgb, ink = wrap.on(look, rgb, ink, C, K, A, gain)                             over what is painted already
The half that DD1 did not draw gets the same drawing mirrored: the two meet where they are the same."""
import paths  # noqa: F401
import cv2
import numpy as np
from scipy import ndimage
from scipy.interpolate import RBFInterpolator

import dd1art
import dd1ref
import soft
import spine
from forms import unit
from PIL import Image


class _Sheet:
    def at(self, x, y):
        """Paint (0..1), ink (1 bare), and whether there is any, at places of the sheet."""
        q = [y - .5, x - .5]
        get = lambda z, o=1: ndimage.map_coordinates(z.astype(np.float32), q, order=o, mode='nearest')  # noqa: E731
        h, w = self.d['ink'].shape
        inside = (x > 0) & (x < w) & (y > 0) & (y < h)
        return np.stack([get(self.d['rgb'][..., k]) for k in range(3)], 1) / 255., get(self.d['ink']) / 255., np.where(inside, get(self.soft), 0)

    def _done(self, a, big, black):
        h, w = a.shape[:2]
        self.d = dd1art.split(a, (int(w * big), int(h * big)), black)
        self.d['ink'] = np.where(self.d['mask'] > 0, self.d['ink'], 255).astype(np.uint8)
        # the outline round the whole belongs to the drawing, not to the figure: it has one of its own
        m = np.pad(self.d['mask'], 1)
        self.soft = np.clip(cv2.distanceTransform(m, cv2.DIST_L2, 5)[1:-1, 1:-1] / (3. * big), 0, 1)


class Drawing(_Sheet):
    def __init__(self, folder, family, state, slots=None, box=(-340, -40, 420, 640), dots=1.5, big=2., black=.13):
        """dots: of the picture for one of DD1's units (its sheets have about 1.5 to 2)."""
        dd1ref.D = f'{folder}/{family}.sprite.'
        one, two = (np.asarray(dd1ref.drawn(state, 0., K=dots, box=box, only=slots, back=b)[0]).astype(np.float32) for b in ((0, 0, 0), (255, 255, 255)))
        alpha = 255 - (two - one).mean(2)
        a = np.dstack([one / np.maximum(alpha / 255., 1e-3)[..., None], alpha])
        self.box, self.k, self.big = box, dots * big, big
        self._done(a, big, black)

    def place(self, *uv):
        """Places in DD1's units as dots of the picture, for `limb`."""
        return [((u - self.box[0]) * self.k / self.big, (self.box[3] - v) * self.k / self.big) for u, v in uv]

    def dots(self, x, y):
        return self.at(x * self.big, y * self.big)

    def units(self, u, v):
        return self.at((u - self.box[0]) * self.k, (self.box[3] - v) * self.k)


class Part(_Sheet):
    def __init__(self, folder, family, state, name, big=3., black=.13):
        stem = f'{folder}/{family}.sprite.{state}'
        r = spine.atlas(open(stem + '.atlas').read())
        r = r[0] if isinstance(r, tuple) else r
        a = np.asarray(spine.region_picture(Image.open(stem + '.png').convert('RGBA'), r[name])).astype(np.float32)
        self.k = self.big = big
        self._done(a, big, black)

    def dots(self, x, y):
        return self.at(x * self.k, y * self.k)

    def without(self, *shapes):
        """Leaves out what hangs on the part and is a shape of its own on the figure: polygons, in its dots."""
        for p in shapes:
            cv2.fillPoly(self.soft, [np.round(np.array(p, float) * self.k).astype(np.int32)], 0.)
        return self


def hidden(Q, N, towards, corners, reach=400.):
    """What has something else between itself and who looks. corners: triangles as rows of nine, in the figure's own centimetres."""
    d = np.repeat(unit(np.asarray(towards, float))[None], len(Q), 0).astype(np.float32)
    hit = soft.Rays(corners.astype(np.float32)).reach((Q + N * 1.2).astype(np.float32), d, reach)
    return hit < reach - 1e-3


def seen(look, drawing, pairs, side, unit_, corners=None, mirror=True, least=.10, full=.34, up=(0, 1., 0)):
    side = unit(np.asarray(side, float))
    across = unit(np.cross(up, side))
    pairs = np.asarray(pairs, float)
    f = RBFInterpolator(pairs[:, 0], pairs[:, 1] - pairs[:, 0], kernel='thin_plate_spline', smoothing=1.)
    Q, M = look.Q.copy(), look.M.copy()
    flip = np.zeros(len(Q), bool)
    if mirror:                                                                       # each half looks at itself from its own side
        flip = Q[:, 0] * np.sign(side[0]) < 0
        Q[flip] *= [-1, 1, 1]
        M[flip] *= [-1, 1, 1]
    q = np.column_stack([Q @ across, Q @ np.cross(side, across)]) / unit_
    q = q + f(q)
    C, K, m = drawing.units(q[:, 0], q[:, 1])
    A = np.clip((M @ side - least) / (full - least), 0, 1) * np.clip(m * 1.5, 0, 1)
    if corners is not None:
        no = np.zeros(len(Q), bool)
        no[~flip] = hidden(look.Q[~flip], look.M[~flip], side, corners)
        if flip.any():
            no[flip] = hidden(look.Q[flip], look.M[flip], side * [-1, 1, 1], corners)
        A = np.where(no, 0, A)
    return C, K, A


def limb(look, part, axis, places, side, flat=0., turn=1, edge=.93, ends=(0., 0.), widest=400, smooth=14., gaps=False):
    """axis: n x 3, along the limb as it is modelled; places: n x 2, the same on the drawing (dots). side: whence DD1 saw it. flat: 0 for what
    is round, 1 for what is flat like a hand. turn: 1 or -1, which side of the drawing is which. ends: how far it fades at both ends (cm).
    gaps: the drawing may have holes on the way out (two bones side by side)."""
    axis, places = np.asarray(axis, float), np.asarray(places, float)
    far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(axis, axis=0), axis=1))])
    t = np.arange(0, far[-1] + .5, .5)
    A3 = np.stack([np.interp(t, far, axis[:, k]) for k in range(3)], 1)
    A2 = np.stack([np.interp(t, far, places[:, k]) for k in range(2)], 1)
    n = max(1, int(smooth / .5))
    A2s = ndimage.uniform_filter1d(ndimage.uniform_filter1d(A2, n, axis=0, mode='nearest'), n, axis=0, mode='nearest')
    d3, d2 = unit(np.gradient(A3, axis=0)), unit(np.gradient(A2s, axis=0))
    d3 = unit(ndimage.uniform_filter1d(d3, n, axis=0, mode='nearest'))
    n2 = np.stack([-d2[:, 1], d2[:, 0]], 1) * turn
    # how wide the drawing is there
    m = part.soft > .5
    e = np.zeros((len(t), 2))
    r = np.arange(0, widest, 1.)
    for j, s in enumerate((1, -1)):
        q = A2[:, None] + s * n2[:, None] * r[None, :, None]
        y, x = np.round(q[..., 1] * part.big).astype(int), np.round(q[..., 0] * part.big).astype(int)
        ok = (y >= 0) & (y < m.shape[0]) & (x >= 0) & (x < m.shape[1])
        in_ = np.where(ok, m[np.clip(y, 0, m.shape[0] - 1), np.clip(x, 0, m.shape[1] - 1)], False)
        gone = np.cumsum(~in_, 1) > 5                                                 # the first gap wider than a few dots
        e[:, j] = np.where(gone.any(1), gone.argmax(1) - 5, widest) if not gaps else np.where(in_.any(1), widest - 1 - in_[:, ::-1].argmax(1), 0)
    e = ndimage.uniform_filter1d(ndimage.median_filter(e, (max(3, n | 1), 1), mode='nearest'), n, axis=0, mode='nearest')
    from scipy.spatial import cKDTree
    i = cKDTree(A3).query(look.Q, workers=2)[1]
    way, off = d3[i], look.Q - A3[i]
    along = (off * way).sum(1)
    off = off - along[:, None] * way
    s0 = np.asarray(side, float)
    s0 = np.stack([np.interp(t, far, s0[:, k]) for k in range(3)], 1)[i] if s0.ndim == 2 else np.repeat(s0[None], len(way), 0)
    s0 = unit(s0 - way * (way * s0).sum(1)[:, None])
    w0 = np.cross(way, s0)
    a, b = (off * w0).sum(1), (off * s0).sum(1)
    round_ = np.arctan2(a, b) / (np.pi / 2)
    if flat:
        half = np.full(len(t), 1.)
        for k in range(0, len(t), 4):
            near = np.abs(i - k) < 6
            if near.sum() > 20:
                half[k:k + 4] = np.quantile(np.abs(a[near]), .985)
        half = ndimage.uniform_filter1d(half, 9, mode='nearest')[i]
        s = np.clip(a / half, -1, 1)
        round_ = np.where(b > 0, (1 - flat) * round_ + flat * s, np.sign(a + 1e-9) * 2 - ((1 - flat) * (np.sign(a + 1e-9) * 2 - round_) + flat * s))
    s = np.where(np.abs(round_) > 1, np.sign(round_) * 2 - round_, round_)
    wide = np.where(s > 0, e[i, 0], e[i, 1]) * edge
    q = A2[i] + along[:, None] / .5 * np.gradient(A2, axis=0)[i] + n2[i] * (s * wide)[:, None]
    C, K, m_ = part.dots(q[:, 0], q[:, 1])
    at = t[i] + along
    A = np.clip(m_ * 2, 0, 1)
    if ends[0]:
        A = A * np.clip(at / ends[0], 0, 1)
    if ends[1]:
        A = A * np.clip((far[-1] - at) / ends[1], 0, 1)
    return C, K, A


def on(look, rgb, ink, C, K, A, gain=1., fall=0.):
    """gain: DD1's colours are what one should see; the game puts its light on top."""
    C = np.clip(C, 0, 1) * gain
    if fall:
        import dress
        C = C * (dress.fall(look.P[:, 1])[:, None] ** fall)
    a = look.full(A.astype(np.float32))
    a = np.clip(a, 0, 1)
    return rgb * (1 - a[..., None]) + look.full(C.astype(np.float32)) * a[..., None], ink * (1 - a) + look.full(K.astype(np.float32), 1.) * a


def cutout(name, mask, per, thick, least=14.):
    """A plate cut out of a drawing: mask (True inside), per: its dots a centimetre, thick(x, y) -> half the thickness at places of the plate (cm).
    Its first two numbers lie in the drawing (x to the right, y down), the third across. Holes stay holes. Its paper is the drawing itself, both sides."""
    from forms import Piece
    from scipy.spatial import Delaunay
    m = mask.astype(np.uint8)
    lines, _ = cv2.findContours(m, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
    rims = []
    for c in lines:
        c = c[:, 0].astype(float) / per
        long_ = np.linalg.norm(np.diff(np.r_[c, c[:1]], axis=0), axis=1).sum()
        if long_ < least:
            continue
        k = cv2.approxPolyDP((c * per).astype(np.float32)[:, None], .28 * per, True)[:, 0] / per
        out = []
        for a, b in zip(k, np.roll(k, -1, 0)):                                       # long straight ones get points on the way
            n = max(1, int(np.linalg.norm(b - a) / 6.))
            out += [a + (b - a) * j / n for j in range(n)]
        rims.append(np.array(out))
    rim = np.concatenate(rims)
    h, w = m.shape
    gx, gy = np.meshgrid(np.arange(3, w / per, 7.), np.arange(3, h / per, 7.))
    g = np.column_stack([gx.reshape(-1), gy.reshape(-1)])
    deep = cv2.distanceTransform(np.pad(m, 1), cv2.DIST_L2, 5)[1:-1, 1:-1] / per
    g = g[deep[(g[:, 1] * per).astype(int).clip(0, h - 1), (g[:, 0] * per).astype(int).clip(0, w - 1)] > 2.5]
    P = np.concatenate([rim, g])
    F = Delaunay(P).simplices
    far = deep > .12
    test = np.array([[.34, .33, .33], [.6, .2, .2], [.2, .6, .2], [.2, .2, .6]])
    q = np.einsum('kj,njd->nkd', test, P[F])
    F = F[far[(q[..., 1] * per).astype(int).clip(0, h - 1), (q[..., 0] * per).astype(int).clip(0, w - 1)].mean(1) > .7]
    a, b, c = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]
    turn = (b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0] < 0
    F[turn] = F[turn][:, ::-1]
    t = thick(P[:, 0], P[:, 1])
    n = len(P)
    V = np.concatenate([np.column_stack([P, t]), np.column_stack([P, -t])])
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    seen_ = set(map(tuple, e))
    border = np.array([x for x in e if (x[1], x[0]) not in seen_])
    walls = np.concatenate([np.column_stack([border[:, 1], border[:, 0], border[:, 0] + n]), np.column_stack([border[:, 1], border[:, 0] + n, border[:, 1] + n])])
    faces = np.concatenate([F, F[:, ::-1] + n, walls])
    wide = w / per + 2.
    st = np.concatenate([P * [1, -1], P * [1, -1] + [wide, 0]])
    p = Piece(name, V, faces, st, None, 30, line=1.4)
    p.extra['charts'] = np.concatenate([np.zeros(len(F), int), np.ones(len(F), int), np.zeros(len(walls), int)])
    return p
