"""Movements: keys, hands told where to be, springs for what hangs, cloth in strands.

    p = moves.modelled(rig)                                    the pose the figure is modelled in; change it, or mix clips into it
    moves.bent(p, lean, twist, roll, head)                     trunk and head
    moves.hand(p, 'l', dict(at=, along=, thumb=, pole=))       a wrist to a place; where the fingers point, where the thumb is, where the elbow goes
    moves.springs(poses, rig, dict(belly=(70, 7.5, .85)))      helper joints that come later than what they hang from
    moves.Hanging(rig, 'robe', points, tops, closed=True, limbs=…).over(poses)     cloth: strands of joints that fall, hold on to each other and keep out of limbs"""
import paths  # noqa: F401
import numpy as np
import skel
from rigkit import N0, Pose, about, axis, between, quat, unit

FPS = 30
ease = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))  # noqa: E731
long_ = lambda clip: skel.D['clips'][clip]['duration']  # noqa: E731
mix = lambda a, b, f: {k: np.asarray(a[k], float) * (1 - f) + np.asarray(b[k], float) * f for k in a}  # noqa: E731


def keyed(t, *keys):
    """Straight from key to key: keyed(t, (0, 0), (.3, 1), …); values may be rows."""
    x, y = [k[0] for k in keys], np.array([k[1] for k in keys], float)
    return float(np.interp(t, x, y)) if y.ndim == 1 else np.array([np.interp(t, x, y[:, k]) for k in range(y.shape[1])])


def soft(t, *keys):
    """It starts and stops gently at every key. Values: numbers, rows, or the dicts of `hand`."""
    x = [k[0] for k in keys]
    i = int(np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(x) - 2))
    f = ease((t - x[i]) / (x[i + 1] - x[i]))
    a, b = keys[i][1], keys[i + 1][1]
    if isinstance(a, dict):
        return mix(a, b, f)
    a, b = np.asarray(a, float), np.asarray(b, float)
    out = a + (b - a) * f
    return float(out) if out.ndim == 0 else out


def modelled(rig):
    p = Pose(rig, 'Idle_Subtle', 0.)
    for i in range(N0):
        q = rig.parent[i]
        p.lr[i] = rig.bind[q].T @ rig.bind[i] if q >= 0 else rig.bind[i]
    p.hip = rig.bind[0].T @ rig.J('pelvis')
    return p.solve()


def shifted(p, v):
    """Moves its hips, and all of it, by so much in the room."""
    p.hip = p.hip + p.R[0].T @ np.asarray(v, float)
    return p.solve()


def arm_frame(s, drop):
    """Rows: along an arm as it is modelled, let down by so many degrees; its outer side; ahead."""
    k = 1 if s == 'l' else -1
    a = np.radians(drop)
    return np.stack([[k * np.cos(a), -np.sin(a), 0], [k * np.sin(a), np.cos(a), 0], [0, 0, 1.]])


def aim(frame, s, along, thumb):
    """How a hand is turned from the pose it is modelled in: where its fingers point, and its thumb. frame: arm_frame of that arm."""
    t = unit(np.asarray(thumb, float))
    d = np.asarray(along, float)
    d = unit(d - t * (d @ t))
    o = np.cross(t, d) if s == 'l' else -np.cross(t, d)
    return np.stack([d, o, t], 1) @ frame


def hand(p, s, h):
    return p.reach(s, np.asarray(h['at'], float), aim(p.rig.frame[s], s, h['along'], h['thumb']), pole=np.asarray(h['pole'], float))


def curl(p, s, deg, thumb=0., names=('index', 'middle', 'ring', 'pinky'), spread=0.):
    """Closes a hand (more degrees) or opens it."""
    f = p.delta('hand_' + s)
    A = p.rig.frame[s]
    x, k = f @ A[2], 1 if s == 'l' else -1
    for m, n in enumerate(names):
        d = deg if np.isscalar(deg) else deg[m]
        p.turn(f'{n}_01_{s}', axis(f @ A[1], spread * (m - 1.5) * k) @ axis(x, -k * d * .6))
        p.turn(f'{n}_02_{s}', axis(x, -k * d))
    if thumb:
        p.turn('thumb_01_' + s, axis(f @ A[0], k * thumb))
    return p


def bent(p, lean, twist=0., roll=0., head=0., shares=(.30, .36, .34)):
    """Leans ahead (degrees, over the whole spine), turns (more: its left side goes back), and keeps its face up by `head`."""
    for n, f in zip(('spine_01', 'spine_02', 'spine_03'), shares):
        p.turn(n, axis([0, 1., 0], twist * f) @ axis([1., 0, 0], lean * f) @ axis([0, 0, 1.], roll * f))
    p.turn('neck_01', axis([1., 0, 0], -head * .5))
    return p.turn('head', axis([1., 0, 0], -head * .5) @ axis([0, 1., 0], -twist * .55))


def borrowed(p, clip, t, share, bones=('spine_01', 'spine_02', 'spine_03', 'neck_01', 'head', 'clavicle_l', 'clavicle_r'), start=0.):
    """What a clip of Mesh2Motion's does with these bones since `start`, so much of it, on top of a pose of our own."""
    z0, z = Pose(p.rig, clip, start), Pose(p.rig, clip, t)
    for n in bones:
        i = p.rig.I[n]
        d = z.R[i] @ z0.R[i].T
        v = np.array([d[2, 1] - d[1, 2], d[0, 2] - d[2, 0], d[1, 0] - d[0, 1]]) / 2
        far = np.degrees(np.arctan2(np.linalg.norm(v), (np.trace(d) - 1) / 2))
        p.turn(n, axis(v + [1e-9, 0, 0], far * share))
    return p


def springs(poses, rig, what, loop=False, arm=26., most=11.):
    """what: joint -> (stiff, damp, how much of it); 'swing' as a fourth entry turns the joint instead of moving it."""
    state, dt = {}, 1 / FPS
    for _ in range(2 if loop else 1):
        for p in poses:
            for n, (stiff, damp, gain, *how) in what.items():
                i = rig.I[n]
                q = rig.parent[i]
                D = p.R[q] @ rig.bind[q].T
                goal = p.P[q] + p.R[q] @ rig.local[i]
                swing = 'swing' in how
                lever = goal + (D @ np.array([0, -arm, 0]) if swing else D @ np.array([0, -10., arm]))
                x, v = state.get(n, (lever.copy(), np.zeros(3)))
                for _ in range(4):
                    v = v + ((lever - x) * stiff - v * damp) * dt / 4
                    x = x + v * dt / 4
                state[n] = x, v
                off = np.clip((x - lever) * gain, -most, most)
                if swing:
                    a = lever - goal
                    p.put(n, about(a, a + off) @ D, at=goal)
                else:
                    p.put(n, D, at=goal + off * .8)
    return poses


class Hanging:
    """Strands of joints that hang: a robe, a sleeve, a sash, a scroll. Joints are called name{strand}_{level}, the first hangs from a bone.

    points: strands x levels + 1 x 3, as modelled; tops: a bone for each strand (or one for all); lean: how far it leans with that bone
    (1: as if stiff); limbs: (bone, bone, radius, radius) that it keeps out of; stiff: how much it wants its shape back; weight: how it falls."""

    def __init__(self, rig, name, points, tops, closed=True, limbs=(), lean=.55, stiff=.05, drag=.90, floor=1., weight=1., wide=(.62, 1.32), centre='pelvis', held=()):
        self.rig, self.name, self.X = rig, name, np.asarray(points, float)
        self.K, self.L = self.X.shape[0], self.X.shape[1] - 1
        self.tops = [tops] * self.K if isinstance(tops, str) else list(tops)
        self.closed, self.limbs, self.lean, self.stiff, self.drag, self.floor, self.weight, self.wide, self.centre, self.held = closed, limbs, lean, stiff, drag, floor, weight, wide, centre, held
        self.long = np.linalg.norm(np.diff(self.X, axis=1), axis=2)
        self.round = np.linalg.norm(self._next(self.X) - self.X, axis=2)
        self.p = self.last = None

    @staticmethod
    def joints(name, points, tops):
        """For Rig's helpers."""
        X = np.asarray(points, float)
        tops = [tops] * len(X) if isinstance(tops, str) else tops
        return {f'{name}{k}_{n}': (tops[k] if n == 0 else f'{name}{k}_{n - 1}', X[k, n]) for k in range(len(X)) for n in range(X.shape[1] - 1)}

    def _next(self, x):
        return np.roll(x, -1, 0) if self.closed else np.concatenate([x[1:], x[-1:]])

    def step(self, pose, dt, stiff=None):
        g, stiff = self.rig, self.stiff if stiff is None else stiff
        top, rest = np.zeros((self.K, 3)), np.zeros_like(self.X)
        for k, b in enumerate(self.tops):
            d = pose.delta(b)
            f = d @ np.array([0, 0, 1.])
            flat = about([0, 0, 1.], unit([f[0], 0, f[2]])) if abs(f[1]) < .9 else np.eye(3)
            top[k] = pose.at(b) + d @ (self.X[k, 0] - g.J(b))
            rest[k] = top[k] + (self.X[k] - self.X[k, 0]) @ between(flat, d, self.lean).T
        if self.p is None:
            self.p, self.last = rest.copy(), rest.copy()
        v = (self.p - self.last) * self.drag
        self.last = self.p.copy()
        self.p = self.p + v
        self.p[..., 1] -= 980 * self.weight * dt * dt
        self.p += (rest - self.p) * stiff
        limbs = [(pose.at(a), pose.at(b), ra, rb) for a, b, ra, rb in self.limbs]
        mid = pose.at(self.centre) * [1, 0, 1]
        for _ in range(8):
            self.p[:, 0] = top
            for k, n, b, off in self.held:                                          # a place on the strand that somebody holds
                self.p[k, n] = pose.at(b) + pose.delta(b) @ off
            for n in range(self.L):
                e = self.p[:, n + 1] - self.p[:, n]
                far = np.maximum(np.linalg.norm(e, axis=1), 1e-6)
                push = e * (1 - self.long[:, n] / far)[:, None]
                if n:
                    self.p[:, n] += push * .5
                    self.p[:, n + 1] -= push * .5
                else:
                    self.p[:, 1] -= push
            if self.K > 1:                                                          # neighbours: not much farther apart than the cloth is wide, not much nearer
                e = self._next(self.p) - self.p
                far = np.maximum(np.linalg.norm(e, axis=2), 1e-6)
                want = np.clip(far, self.round * self.wide[0], self.round * self.wide[1])
                push = e * ((1 - want / far) * .35)[..., None]
                push[:, 0] = 0
                self.p += push
                back = np.roll(push, 1, 0)
                if not self.closed:
                    back[0] = 0
                self.p -= back
            nxt = self._next(self.p)
            for a, b, ra, rb in limbs:
                for f in (0., .33, .67) if self.K > 1 else (0.,):                   # on the strands, and on the cloth between them
                    low = self.p[:, 1:]
                    x = (low * (1 - f) + nxt[:, 1:] * f).reshape(-1, 3)
                    t = np.clip(((x - a) @ (b - a)) / ((b - a) @ (b - a) + 1e-9), 0, 1)
                    e = x - a - t[:, None] * (b - a)
                    far = np.maximum(np.linalg.norm(e, axis=1), 1e-6)
                    away = unit((x - mid) * [1, 0, 1])
                    push = (unit(e / far[:, None] + away * .4) * np.clip(ra + (rb - ra) * t - far, 0, 6)[:, None]).reshape(low.shape)
                    self.p[:, 1:] += push * (1 - f)
                    if f:
                        s = np.roll(push * f, 1, 0)
                        if not self.closed:
                            s[0] = 0
                        self.p[:, 1:] += s
            self.p[..., 1] = np.maximum(self.p[..., 1], self.floor)

    def write(self, pose):
        """Its joints into the pose."""
        side = lambda x: np.roll(x, -1, 0) - np.roll(x, 1, 0) if self.closed else np.gradient(x, axis=0) if self.K > 1 else np.zeros_like(x)  # noqa: E731
        was_, now_ = side(self.X), side(self.p)
        for k in range(self.K):
            for n in range(self.L):
                was, now = unit(self.X[k, n + 1] - self.X[k, n]), unit(self.p[k, n + 1] - self.p[k, n])
                u, w = was_[k, n] + was_[k, n + 1], now_[k, n] + now_[k, n + 1]
                u, w = u - was * (u @ was), w - now * (w @ now)
                if self.K == 1 or np.linalg.norm(u) < .05 * self.long[k, n] or np.linalg.norm(w) < .05 * self.long[k, n]:
                    d = pose.delta(self.tops[k])
                    m = about(d @ was, now) @ d
                else:
                    A = np.stack([was, unit(u), np.cross(was, unit(u))], 1)
                    m = np.stack([now, unit(w), np.cross(now, unit(w))], 1) @ A.T
                pose.put(f'{self.name}{k}_{n}', m, self.p[k, n])

    def over(self, poses, loop=False, warm=40, parts=4):
        self.p = None
        for p in (poses * 3 if loop else [poses[0]] * warm):
            for _ in range(parts):
                self.step(p, 1 / FPS / parts)
        for p in poses:
            for _ in range(parts):
                self.step(p, 1 / FPS / parts)
            self.write(p)
        return poses
