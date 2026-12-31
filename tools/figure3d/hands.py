"""Hands on Mesh2Motion's own finger joints: thin, thick, with claws, in rags.

    h = Hand(rig, 'l', thick=1., nails=9.)      after the rig is made (its finger joints lie where the T pose put them)
    pieces = h.pieces(step=1.1)                  hand_l, nail_l"""
import paths  # noqa: F401
import numpy as np
from forms import ramp, unit
from volumes import cap, ell, horn, join, meshed, paper, rows
import garments

FINGERS = ('index', 'middle', 'ring', 'pinky')


def spread(p, W0, IX, side, size, wide=1., long_=1.):
    """Mesh2Motion's hand in the T pose, larger: its joints round p[hand]."""
    i0 = IX['hand_' + side]
    for n, i in IX.items():
        if n.endswith('_' + side) and n.startswith(('thumb',) + FINGERS):
            d = W0[i] - W0[i0]
            k = 1 if side == 'l' else -1
            t = abs(d[0])
            knuckle = 10.3
            t = t if t < knuckle or n.startswith('thumb') else knuckle + (t - knuckle) * long_
            p[i] = p[i0] + np.array([k * t, d[1], d[2] * wide]) * size


class Hand:
    def __init__(self, rig, side, thick=1., size=1., nails=6., palm=1., wrist=12., bones=1., web=0.):
        self.rig, self.s, self.k, self.size, self.nails, self.palm, self.wrist, self.b, self.web = rig, side, thick * size, size, nails, palm, wrist, bones, web
        self.A = rig.frame[side]
        self.O = rig.J('hand_' + side)
        g = lambda n: (rig.J(f'{n}_{side}') - self.O) @ self.A.T  # noqa: E731
        self.lines = {n: np.array([g(f'{n}_01'), g(f'{n}_02'), g(f'{n}_03'), g(f'{n}_04_leaf')]) for n in FINGERS + ('thumb',)}
        self.fine = {n: k for n, k in zip(FINGERS + ('thumb',), (1., 1.04, .98, .84, 1.12))}

    def field(self, p):
        k, z = self.k, self.size
        f = cap(p, np.array([-self.wrist, 0., 0]), np.array([1. * z, 0, 0]), 3.0 * k * self.palm, 2.7 * k * self.palm)
        for n in FINGERS:                                                                  # the bones of the back of the hand
            a = self.lines[n][0]
            f = join(f, cap(p, np.array([1.0 * z, .2 * k, a[2] * .45]), a, 1.7 * k * self.palm, 1.35 * k), 1.6 * z)
        a = self.lines['thumb']
        f = join(f, cap(p, np.array([1. * z, -.4 * k, a[0][2] * .4]), a[1], 1.9 * k * self.palm, 1.5 * k), 1.4 * z)
        for n, L in self.lines.items():
            r = 1.22 * k * self.fine[n]
            e = L[3] - unit(L[3] - L[2]) * .3
            f = join(f, cap(p, L[0], L[1], r * 1.02, r * .90 * self.b), .7 * k)
            f = join(f, cap(p, L[1], L[2], r * .90 * self.b, r * .80 * self.b), .35 * k)
            f = join(f, cap(p, L[2], e, r * .80 * self.b, r * .60), .35 * k)
            for q, w in ((L[0], 1.16), (L[1], 1.10), (L[2], .98)):                             # knuckles
                f = join(f, np.linalg.norm(p - q - [0, .25 * k, 0], axis=-1) - r * w, .5 * k)
        if self.web:                                                                       # skin between the fingers, as far out as `web` (0..1)
            order = ('thumb',) + FINGERS
            for a, b in zip(order[:-1], order[1:]):
                A, B = self.lines[a], self.lines[b]
                at = lambda L, s: np.stack([np.interp(s * 3, np.arange(4), L[:, i]) for i in range(3)])  # noqa: E731
                for s in np.arange(0, self.web + .01, .16):
                    p0, p1 = at(A, s), at(B, s)
                    m = (p0 + p1) / 2 - np.array([2.2 * s * z, 0, 0])
                    f = join(join(f, cap(p, p0, m, .62 * k, .5 * k), 1.5 * z), cap(p, m, p1, .5 * k, .62 * k), 1.5 * z)
        return f

    def shares(self, P):
        """P: in the frame of the hand."""
        s = self.s
        names, far, along = [], [], []
        for n, L in self.lines.items():
            d = np.stack([cap(P, L[i], L[i + 1], 0, 0) for i in range(3)], 1).min(1)
            names.append(n); far.append(d)
            seg = np.linalg.norm(np.diff(L, axis=0), axis=1)
            w = unit(L[3] - L[0])
            along.append(((P - L[0]) @ w) / ((L[3] - L[0]) @ w) * seg.sum())
        far = np.stack(far, 1)
        w = np.exp(-(far - far.min(1, keepdims=True)) / (.45 * self.size))
        w /= w.sum(1, keepdims=True)
        out = {'hand_' + s: np.zeros(len(P))}
        for i, n in enumerate(names):
            L = self.lines[n]
            seg = np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))
            e = .9 * self.size
            on, b, c = ramp(along[i], -e, e), ramp(along[i], seg[0] - e, seg[0] + e), ramp(along[i], seg[1] - e, seg[1] + e)
            out['hand_' + s] += w[:, i] * (1 - on)
            out[f'{n}_01_{s}'] = w[:, i] * on * (1 - b)
            out[f'{n}_02_{s}'] = w[:, i] * on * b * (1 - c)
            out[f'{n}_03_{s}'] = w[:, i] * on * b * c
        arm = 1 - ramp(P[:, 0], -8, 1.)                                                     # what lies behind the wrist goes with the arm
        out = {n: v * (1 - arm) for n, v in out.items()}
        out['lowerarm_' + s] = arm
        return out

    def pieces(self, step=1.0, name='hand'):
        z = self.size
        reach = max(L[3][0] for L in self.lines.values()) + 3 * z
        q = np.concatenate(list(self.lines.values()))
        low, high = q.min(0) - 4.5 * self.k, q.max(0) + 4.5 * self.k
        P, F = meshed(self.field, (-self.wrist - 3 * self.k, low[1], min(low[2], -5 * self.k)), (reach, max(high[1], 5 * self.k), high[2]), step)
        keep = P[F].mean(1)[:, 0] > -self.wrist - .5
        F = F[keep]
        p = paper(f'{name}_{self.s}', P, F, [(0, 1, .15), (0, -1, -.15), (0, 0, 1), (0, 0, -1), (1, .3, 0)], [(-1, 0, 0)] * 4 + [(0, 1, 0)], bias=[.25, .2, 0, 0, -.6])
        p.line = .9
        p.bones = rows(self.shares(p.P), len(p.P))
        out = [p.moved(self.A.T, self.O)]
        if self.nails:
            nails = []
            for i, (n, L) in enumerate(self.lines.items()):
                w = unit(L[3] - L[2])
                r = 1.22 * self.k * self.fine[n] * .62
                a, c = L[3] - w * 1.6 * self.k, self.nails * (.8 if n == 'pinky' else 1.)
                h = horn('n', [a, a + w * c * .5 + [0, .05 * c, 0], a + w * c + [0, -.22 * c, 0]], [r * 1.02, r * .85, .12], around=7, count=7, seed=70 + i, flat=.8, rough=.05)
                h.bones = [{f'{n}_03_{self.s}': 1.}] * len(h.P)
                nails.append(h)
            m = garments.many(f'nail_{self.s}', nails)
            b = m.bones
            m = m.moved(self.A.T, self.O)
            m.bones, m.line = b, .7
            out.append(m)
        return out
