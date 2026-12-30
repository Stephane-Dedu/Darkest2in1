"""Mesh2Motion's human skeleton and clips on a figure of our own.

A Rig is told where the joints lie in the figure (cm; y up, z ahead, x to its left), how the bones are turned in the pose it is
modelled in, and which joints it has besides (helpers). A Pose is a clip at a moment; it can be mixed with another, a bone can be
turned, a hand can be told where to be. rig.skins(pose) gives what every bone does to a point of the figure as it is modelled."""
import paths  # noqa: F401
import numpy as np
import skel
from skel import qm, slerp
from forms import unit

IX = skel.IX
FREE = skel.world(skel.R0, skel.T0)
W0 = FREE[:, :3, 3] * 100                               # Mesh2Motion's own joints in its T pose, cm
N0 = len(skel.NAMES)


def quat(m):
    m = np.asarray(m, float)
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4]
    else:
        i = int(np.argmax(np.diag(m)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = np.sqrt(max(1e-12, m[i, i] - m[j, j] - m[k, k] + 1)) * 2
        q = [0, 0, 0, (m[k, j] - m[j, k]) / s]
        q[i], q[j], q[k] = s / 4, (m[j, i] + m[i, j]) / s, (m[k, i] + m[i, k]) / s
    q = np.array(q)
    return q / np.linalg.norm(q)


def about(a, b):
    a, b = unit(a), unit(b)
    v, c = np.cross(a, b), float(a @ b)
    if c < -.9999:
        x = unit(np.cross(a, [1., 0, 0] if abs(a[0]) < .9 else [0, 1., 0]))
        return 2 * np.outer(x, x) - np.eye(3)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k / (1 + c)


def axis(v, deg):
    v, a = unit(v), np.radians(deg)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + np.sin(a) * k + (1 - np.cos(a)) * k @ k


def between(a, b, f):
    return qm(slerp(quat(a), quat(b), f))

def about_z(deg):
    return axis([0, 0, 1.], deg)


class Rig:
    def __init__(self, tpose, turn, helpers=None, size=1.):
        """tpose: joints in the T pose; turn: name -> world rotation (bone and what hangs from it) from there to the modelled pose;
        helpers: name -> (parent, place in the modelled pose); size: how much farther than Mesh2Motion's his hips travel"""
        self.frame = {}                                      # moves.arm_frame for 'l' and 'r'
        self.size, helpers = size, helpers or {}
        self.names = skel.NAMES + list(helpers)
        self.parent = skel.PAR + [self.names.index(helpers[n][0]) for n in helpers]
        self.I = {n: i for i, n in enumerate(self.names)}
        n = len(self.names)
        self.free = np.repeat(np.eye(3)[None], n, 0)
        self.free[:N0] = FREE[:, :3, :3]
        self.turned = np.repeat(np.eye(3)[None], n, 0)
        self.at = np.zeros((n, 3))
        for i in range(N0):
            p = self.parent[i]
            before = self.turned[p] if p >= 0 else np.eye(3)
            self.turned[i] = before @ turn.get(self.names[i], np.eye(3))
            self.at[i] = self.at[p] + before @ (tpose[i] - tpose[p]) if p >= 0 else tpose[i]
        self.local = np.zeros((n, 3))
        for i in range(N0):
            p = self.parent[i]
            self.local[i] = self.free[p].T @ (tpose[i] - tpose[p]) if p >= 0 else tpose[i]
        self.bind = np.einsum('nij,njk->nik', self.turned, self.free)
        for i in range(N0, n):
            p, place = self.parent[i], np.asarray(helpers[self.names[i]][1], float)
            self.at[i] = place
            self.bind[i] = np.eye(3)
            self.local[i] = self.bind[p].T @ (place - self.at[p])

    def J(self, name):
        return self.at[self.I[name]]

    def pose(self, clip, t=0.):
        return Pose(self, clip, t)

    def skins(self, pose):
        D = np.einsum('nij,nkj->nik', pose.R, self.bind)
        return np.concatenate([D, (pose.P - np.einsum('nij,nj->ni', D, self.at))[:, :, None]], 2)


class Pose:
    """World rotations and places of all bones."""

    def __init__(self, rig, clip, t=0.):
        q, p = skel.local(clip, t) if isinstance(clip, str) else clip
        self.rig = rig
        self.lr = qm(q)
        self.hip = np.array(p[IX['pelvis']]) * 100 * rig.size
        self.R, self.P = np.zeros((len(rig.names), 3, 3)), np.zeros((len(rig.names), 3))
        self.solve()

    def copy(self):
        o = object.__new__(Pose)
        o.rig, o.lr, o.hip, o.R, o.P = self.rig, self.lr.copy(), self.hip.copy(), self.R.copy(), self.P.copy()
        return o

    def solve(self):
        g = self.rig
        for i in range(N0):
            p = g.parent[i]
            at = g.local[i] if i != IX['pelvis'] else self.hip
            self.R[i] = self.R[p] @ self.lr[i] if p >= 0 else self.lr[i]
            self.P[i] = self.P[p] + self.R[p] @ at if p >= 0 else at
        return self

    def still(self):
        """Where nothing says otherwise a helper goes with what it hangs from."""
        g = self.rig
        for i in range(N0, len(g.names)):
            p = g.parent[i]
            self.R[i] = self.R[p] @ g.bind[p].T
            self.P[i] = self.P[p] + self.R[p] @ g.local[i]
        return self

    def mixed(self, other, f):
        """Part of the way to another pose; f: a number, or one for each bone that starts with a name."""
        o = self.copy()
        names = self.rig.names
        for i in range(N0):
            g = f if np.isscalar(f) else next((v for k, v in f.items() if names[i].startswith(k)), 0.)
            if g:
                o.lr[i] = between(self.lr[i], other.lr[i], g)
        g = f if np.isscalar(f) else f.get('pelvis', 0.)
        o.hip = self.hip + (other.hip - self.hip) * g
        return o.solve()

    def mirrored(self):
        """Left for right, as Mesh2Motion mirrors its clips."""
        o = self.copy()
        names, F = self.rig.names, np.diag([-1., 1, 1])
        D = np.einsum('nij,nkj->nik', self.R[:N0], self.rig.free[:N0])          # turns from the T pose
        for i in range(N0):
            n = names[i]
            m = n[:-2] + ('_r' if n.endswith('_l') else '_l') if n.endswith(('_l', '_r')) else n
            R = F @ D[IX[m]] @ F @ self.rig.free[i]
            p = self.rig.parent[i]
            o.R[i] = R
            o.lr[i] = o.R[p].T @ R if p >= 0 else R
        o.hip = self.hip * [-1, 1, 1] if abs(self.rig.free[0][0, 0]) > .5 else self.hip
        return o.solve()

    def turn(self, name, matrix):
        """Turns a bone, and what hangs from it, by a rotation of the world."""
        i = self.rig.I[name]
        self.lr[i] = self.R[self.rig.parent[i]].T @ matrix @ self.R[i]
        return self.solve()

    def delta(self, name):
        i = self.rig.I[name]
        return self.R[i] @ self.rig.bind[i].T

    def at(self, name):
        return self.P[self.rig.I[name]]

    def reach(self, side, place, rotation=None, pole=None):
        """The wrist to a place; the hand keeps its turn or gets another (world, from the modelled pose)."""
        I, J = self.rig.I, self.rig.J
        upper, fore = (np.linalg.norm(J(b + side) - J(a + side)) for a, b in (('upperarm_', 'lowerarm_'), ('lowerarm_', 'hand_')))
        hand = self.R[I['hand_' + side]].copy() if rotation is None else rotation @ self.rig.bind[I['hand_' + side]]
        a, b, c = (self.P[I[n + side]].copy() for n in ('upperarm_', 'lowerarm_', 'hand_'))
        way = place - a
        far = np.clip(np.linalg.norm(way), abs(upper - fore) + 1, (upper + fore) * .992)
        place = a + unit(way) * far
        out = (b - a) if pole is None else np.asarray(pole, float)
        out = unit(out - unit(way) * (out @ unit(way)))
        x = (upper ** 2 - fore ** 2 + far ** 2) / (2 * far)
        elbow = a + unit(way) * x + out * np.sqrt(max(0, upper ** 2 - x ** 2))
        self.turn('upperarm_' + side, about(b - a, elbow - a))
        b2, c2 = self.P[I['lowerarm_' + side]], self.P[I['hand_' + side]]
        self.turn('lowerarm_' + side, about(c2 - b2, place - b2))
        return self.turn('hand_' + side, hand @ self.R[I['hand_' + side]].T)

    def put(self, name, delta, at=None):
        g = self.rig
        i = g.I[name]
        p = g.parent[i]
        self.R[i] = delta @ g.bind[i]
        self.P[i] = self.P[p] + self.R[p] @ g.local[i] if at is None else at
