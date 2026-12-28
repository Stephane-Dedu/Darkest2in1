"""Models two practice figures of our own for films of the mod's fights: a jointed wooden fighter with a blade and a
pistol, and a hooded brute with a round shield. The stand-in (run/Practice.cs) poses, lights and inks them.

    python practice.py <file>

A figure stands upright facing +z, its right side towards +x; units are metres. File: the bones (name, parent, place), then for
each part its name, how far its arms were held from the body when it was modelled (degrees), points, normals, paint, up to four
bones a point, triangles.
"""
import struct
import sys

import numpy as np

BONES = [('ROOTSHJnt', -1, (0, 0, 0)), ('Hips', 0, (0, .96, 0)), ('Spine', 1, (0, 1.08, 0)), ('Chest', 2, (0, 1.24, 0)), ('Neck', 3, (0, 1.50, 0)), ('Head', 4, (0, 1.60, .01)),
         ('R_Arm', 3, (.215, 1.43, 0)), ('R_Elbow', 6, (.235, 1.15, 0)), ('R_Hand', 7, (.24, .88, .01)), ('r_Prop', 8, (.24, .81, .02)),
         ('L_Arm', 3, (-.215, 1.43, 0)), ('L_Elbow', 10, (-.235, 1.15, 0)), ('L_Hand', 11, (-.24, .88, .01)), ('l_Prop', 12, (-.24, .81, .02)),
         ('R_Leg', 1, (.105, .92, 0)), ('R_Knee', 14, (.12, .50, .01)), ('R_Foot', 15, (.125, .09, 0)),
         ('L_Leg', 1, (-.105, .92, 0)), ('L_Knee', 17, (-.12, .50, .01)), ('L_Foot', 18, (-.125, .09, 0))]
AT = {b[0]: np.array(b[2], float) for b in BONES}
NUMBER = {b[0]: i for i, b in enumerate(BONES)}


# ---- noise ----

def lattice(seed, n=64):
    return np.random.default_rng(seed).random((n, n, n)).astype(np.float32)


GRID = lattice(7)


def noise(p):
    """Smooth noise in space, 0 to 1."""
    p = np.asarray(p, float)
    i = np.floor(p).astype(int)
    f = p - i
    f = f * f * (3 - 2 * f)
    n = len(GRID)
    out = 0.
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                out = out + w * GRID[(i[..., 0] + dx) % n, (i[..., 1] + dy) % n, (i[..., 2] + dz) % n]
    return out


def fbm(p, octaves=3):
    return sum(noise(np.asarray(p) * 2 ** o + 13.7 * o) / 2 ** o for o in range(octaves)) / sum(1 / 2 ** o for o in range(octaves))


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    t = np.asarray(t)[..., None]
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


INK = np.array([.055, .035, .030])


# ---- what a figure is put together from ----

class Mesh:
    def __init__(self, spread=0.):
        self.p, self.n, self.c, self.w, self.f = [], [], [], [], []
        self.count, self.spread = 0, spread

    def add(self, p, n, c, faces, bone=None, weights=None):
        p = np.asarray(p, float)
        self.p.append(p)
        self.n.append(n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9))
        self.c.append(np.clip(c, 0, 1))
        if weights is None:
            weights = (np.tile([NUMBER[bone], 0, 0, 0], (len(p), 1)), np.tile([1., 0, 0, 0], (len(p), 1)))
        self.w.append(weights)
        self.f.append(np.asarray(faces) + self.count)
        self.count += len(p)

    def write(self, out, name):
        p, n, c, f = (np.concatenate(x) for x in (self.p, self.n, self.c, self.f))
        bones, much = (np.concatenate([w[k] for w in self.w]) for k in (0, 1))
        text = name.encode()
        out.write(struct.pack('<i', len(text)) + text + struct.pack('<fii', self.spread, len(p), len(f)))
        for a, kind in ((p, '<f4'), (n, '<f4'), (c, '<f4'), (bones, '<i4'), (much, '<f4'), (f, '<i4')):
            out.write(np.asarray(a, kind).tobytes())
        print(f'{name}: {len(p)} points, {len(f)} triangles')


def turned(axis_from, axis_to):
    """A frame whose y goes from one point to the other, and the distance."""
    a, b = np.asarray(axis_from, float), np.asarray(axis_to, float)
    y = b - a
    length = np.linalg.norm(y)
    y /= length
    z = np.array([0, 0, 1.]) if abs(y[2]) < .9 else np.array([1., 0, 0])
    x = np.cross(y, z)
    x /= np.linalg.norm(x)
    return np.column_stack([x, y, np.cross(x, y)]), a, length


def lathe(mesh, profile, bone, paint, sides=64, flat=(1., 1.), frame=None, rows=4):
    """Turns a profile of (y, radius) round its axis. Between two given rings come "rows" more, or the paint has nothing to lie on."""
    pr = np.asarray(profile, float)
    t = np.linspace(0, len(pr) - 1, (len(pr) - 1) * rows + 1)
    y, r = np.interp(t, np.arange(len(pr)), pr[:, 0]), np.interp(t, np.arange(len(pr)), pr[:, 1])
    a = np.linspace(0, 2 * np.pi, sides + 1)
    Y, A = np.meshgrid(y, a, indexing='ij')
    R = np.repeat(r[:, None], sides + 1, 1)
    local = np.stack([R * np.cos(A) * flat[0], Y, R * np.sin(A) * flat[1]], -1)
    dy, dr = np.gradient(y), np.gradient(r)
    n = np.stack([np.cos(A) / flat[0] * dy[:, None], -np.repeat(dr[:, None], sides + 1, 1), np.sin(A) / flat[1] * dy[:, None]], -1)
    if np.sum(dy) < 0:
        n = -n
    basis, origin, _ = frame if frame is not None else (np.eye(3), np.zeros(3), 1.)
    p = local @ basis.T + origin
    normal = n @ basis.T
    u, v = A / (2 * np.pi), np.repeat(((y - y.min()) / max(1e-9, np.ptp(y)))[:, None], sides + 1, 1)
    c = paint(p.reshape(-1, 3), u.ravel(), v.ravel())
    i, j = np.meshgrid(np.arange(len(y) - 1), np.arange(sides), indexing='ij')
    q = (i * (sides + 1) + j).ravel()
    s = sides + 1
    faces = np.concatenate([np.column_stack([q, q + 1, q + s]), np.column_stack([q + 1, q + s + 1, q + s])])
    mesh.add(p.reshape(-1, 3), normal.reshape(-1, 3), c, faces, bone)


# ---- the wooden fighter ----

def wood(light=(.70, .47, .27), dark=(.40, .235, .125), seed=0., ends=True, long=3.2):
    def paint(p, u, v):
        ring = np.stack([np.cos(u * 6.2832) * 1.6, v * long, np.sin(u * 6.2832) * 1.6], -1) + seed * 5.3
        soft = fbm(ring * [1, .35, 1] * 1.4)
        grain = fbm(ring * [6.5, .75, 6.5], 2)
        c = mix(dark, light, step(.30, .72, .55 * soft + .45 * grain))
        lines = 1 - step(.0, .085, np.abs((grain * 5.) % 1 - .5))
        c = mix(c, INK, lines * .62)
        if ends:
            c = mix(c, INK, .9 * (1 - step(.0, .035, np.minimum(v, 1 - v))) + .75 * (1 - step(.006, .016, np.abs(np.minimum(v, 1 - v) - .085))))
        return c
    return paint


def iron(p, u, v):
    c = mix((.17, .18, .20), (.42, .43, .45), step(.35, .75, fbm(p * 34)))
    return mix(c, INK, .8 * (1 - step(0, .10, np.minimum(v, 1 - v))))


def leather(tone=(.33, .16, .10), stitch=0., seed=0.):
    def paint(p, u, v):
        c = mix(np.array(tone) * .55, np.array(tone) * 1.35, step(.3, .75, fbm(p * 17 + seed)))
        c = mix(c, INK, .8 * (1 - step(0, .05, np.minimum(v, 1 - v))))
        if stitch:
            at = (np.abs(np.minimum(v, 1 - v) - .11) < .018) & ((u * stitch) % 1 < .55)
            c = np.where(at[:, None], (.80, .66, .44), c)
        return c
    return paint


def ball(mesh, at, r, bone, paint=iron, sides=36):
    a = np.linspace(-np.pi / 2 * .985, np.pi / 2 * .985, 15)
    lathe(mesh, np.column_stack([np.sin(a) * r, np.cos(a) * r]), bone, paint, sides, frame=(np.eye(3), np.asarray(at, float), 1.), rows=1)


def limb(mesh, a, b, radii, bone, paint, cut=(.05, .05), flat=(1., 1.), sides=56):
    """A turned stick between two joints: radii along it, a gap at either end."""
    basis, origin, length = turned(a, b)
    y = np.linspace(cut[0], length - cut[1], len(radii))
    profile = np.column_stack([np.r_[y[0], y, y[-1]], np.r_[1e-4, radii, 1e-4]])
    lathe(mesh, profile, bone, paint, sides, flat, (basis, origin, length))


def fighter():
    m = Mesh()
    oak, pale, old = wood((.60, .40, .235), (.34, .20, .11), 1), wood((.68, .47, .285), (.41, .25, .14), 2), wood((.52, .335, .20), (.28, .165, .095), 3)
    # hips, belly and chest of three blocks, a leather coat's skirt and a harness over them
    limb(m, (0, .88, 0), (0, 1.05, 0), [.10, .145, .155, .14, .10], 'Hips', old, (0, 0), (1, .78))
    limb(m, (0, 1.05, 0), (0, 1.20, 0), [.085, .105, .11, .10], 'Spine', oak, (0, 0), (1, .82))
    limb(m, (0, 1.19, 0), (0, 1.50, 0), [.115, .150, .180, .190, .175, .135, .07], 'Chest', pale, (0, 0), (1, .72), 84)
    ring = np.linspace(0, 2 * np.pi, 3)
    lathe(m, [(.985, .165), (.99, .172), (1.045, .172), (1.05, .165)], 'Hips', leather((.36, .19, .11), 40), 72, (1, .80))
    lathe(m, [(1.02, .158), (.93, .185), (.80, .222), (.70, .248), (.695, .242)], 'Hips', cloth((.33, .10, .08)), 84, (1, .84))
    skirt = m.p[-1]                                                                                                          # goes with the legs under it
    side = step(-.10, .10, skirt[:, 0])
    legs = .97 * step(1.00, .80, skirt[:, 1])
    m.w[-1] = (np.tile([NUMBER['R_Leg'], NUMBER['L_Leg'], NUMBER['Hips'], 0], (len(skirt), 1)), np.column_stack([legs * side, legs * (1 - side), 1 - legs, 0 * legs]))
    for side in (1, -1):                                                                                                     # the harness
        a, b = np.array([.125 * side, 1.475, .03]), np.array([-.12 * side, 1.16, .10])
        strap(m, a, b, .026, 'Chest', leather((.27, .13, .08), 0, 3))
    ball(m, (0, 1.335, .137), .030, 'Chest')
    # the head: a carved egg with a felt hat
    limb(m, (0, 1.47, 0), (0, 1.60, .01), [.048, .044, .048], 'Neck', old, (0, 0))
    a = np.linspace(-np.pi / 2 * .99, np.pi / 2 * .99, 22)
    lathe(m, np.column_stack([1.715 + np.sin(a) * .128, np.cos(a) * (.092 + .012 * np.sin(a))]), 'Head', face(pale), 72, (1, 1.12), rows=2)
    lathe(m, [(1.755, .262), (1.768, .268), (1.782, .245), (1.788, .180), (1.785, .112), (1.86, .102), (1.925, .088), (1.945, .062), (1.940, .02), (1.94, 1e-4)], 'Head',
          cloth((.19, .145, .125), .12), 84, (1, 1.10), rows=4)
    lathe(m, [(1.788, .1135), (1.79, .117), (1.822, .1135), (1.824, .109)], 'Head', leather((.48, .13, .09)), 72, (1, 1.10))
    for s, S in ((1, 'R'), (-1, 'L')):
        shoulder, elbow, hand = AT[S + '_Arm'], AT[S + '_Elbow'], AT[S + '_Hand']
        ball(m, shoulder, .062, S + '_Arm')
        limb(m, shoulder, elbow, [.046, .058, .060, .053, .042], S + '_Arm', wood(seed=4 + s), (.045, .035))
        ball(m, elbow, .043, S + '_Elbow')
        limb(m, elbow, hand, [.040, .050, .049, .041, .033], S + '_Elbow', wood((.72, .50, .30), (.42, .25, .14), 6 + s), (.032, .012))
        limb(m, elbow, hand, [.052, .057, .054, .047], S + '_Elbow', leather((.30, .15, .10), 26, 5), (.085, .055))
        limb(m, hand, hand + [0, -.115, .012], [.030, .040, .043, .036, .020], S + '_Hand', wood((.66, .44, .26), (.38, .22, .12), 8 + s), (-.005, 0), (1, .72))
        hip, knee, foot = AT[S + '_Leg'], AT[S + '_Knee'], AT[S + '_Foot']
        ball(m, hip, .070, S + '_Leg')
        limb(m, hip, knee, [.062, .080, .082, .070, .055], S + '_Leg', wood(seed=10 + s), (.05, .045))
        ball(m, knee, .056, S + '_Knee')
        limb(m, knee, foot, [.050, .064, .062, .050, .040], S + '_Knee', wood((.66, .44, .26), (.38, .22, .12), 12 + s), (.045, .02))
        limb(m, knee, foot, [.066, .072, .068, .060, .058], S + '_Knee', leather((.21, .115, .085), 30, 7), (.17, .00))
        shoe(m, foot, S + '_Foot')
    return m


def cloth(tone, rough=.2):
    def paint(p, u, v):
        fold = fbm(np.stack([np.cos(u * 6.2832) * 3.4, v * .9, np.sin(u * 6.2832) * 3.4], -1) + 3)
        c = mix(np.array(tone) * .50, np.array(tone) * 1.30, step(.34, .66, fold))
        c = mix(c, INK, .85 * (1 - step(0, .055, np.abs((fold * 3.6) % 1 - .5))))
        c = c * (1 - rough * .5 + rough * fbm(p * 60)[:, None])
        return mix(c, INK, .85 * (1 - step(0, .045, np.minimum(v, 1 - v))))
    return paint


def face(paint):
    """A carved cross for a face, as on a painter's wooden figure."""
    def painted(p, u, v):
        c = paint(p, u, v)
        front = p[:, 2] > .02
        x, y = p[:, 0], p[:, 1]
        line = np.minimum(np.abs(x), np.abs(y - 1.722 + x * x * 3.))
        c = mix(c, INK, np.where(front, .9 * (1 - step(.003, .0065, line)), 0))
        return mix(c, INK, .85 * (1 - step(.002, .0055, np.minimum(np.hypot(np.abs(x) - .046, y - 1.752) - .0125, 9))) * front)
    return painted


def strap(mesh, a, b, half, bone, paint):
    """A band over the chest from one point to another, following the chest's curve."""
    t = np.linspace(0, 1, 36)[:, None]
    middle = np.asarray(a) * (1 - t) + np.asarray(b) * t
    middle[:, 2] = np.sqrt(np.maximum(0, 1 - (middle[:, 0] / .205) ** 2)) * .148 * (1 - .9 * np.clip((middle[:, 1] - 1.40) / .20, 0, 1) ** 2) * (1 - .35 * np.clip((1.22 - middle[:, 1]) / .1, 0, 1))
    way = np.gradient(middle, axis=0)
    out = np.column_stack([middle[:, 0] * .9, np.zeros(len(t)), middle[:, 2] + .06])
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    side = np.cross(way, out)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    s = np.array([-1, -.92, .92, 1])
    lift = np.array([0, .012, .012, 0])
    p = middle[:, None] + side[:, None] * (s * half)[None, :, None] + out[:, None] * lift[None, :, None]
    n = np.repeat(out[:, None], 4, 1) + side[:, None] * np.array([-.7, -.1, .1, .7])[None, :, None]
    u, v = np.meshgrid(t.ravel(), (s + 1) / 2, indexing='ij')
    i, j = np.meshgrid(np.arange(len(t) - 1), np.arange(3), indexing='ij')
    q = (i * 4 + j).ravel()
    mesh.add(p.reshape(-1, 3), n.reshape(-1, 3), paint(p.reshape(-1, 3), u.ravel(), v.ravel()), np.concatenate([np.column_stack([q, q + 1, q + 4]), np.column_stack([q + 1, q + 5, q + 4])]), bone)


def shoe(mesh, foot, bone):
    basis = np.column_stack([[1, 0, 0], [0, 0, 1], [0, -1, 0]]).astype(float)              # along the foot
    lathe(mesh, [(-.075, 1e-4), (-.075, .035), (-.05, .052), (.0, .057), (.07, .053), (.13, .047), (.175, .034), (.19, .012), (.19, 1e-4)], bone, leather((.20, .11, .08), 24, 9), 48, (1, .92),
          (basis, np.array([foot[0], .050, .012]), 1.), 3)


def blade():
    """Held in the right hand: it goes on where the arm ends, turned forward by the pose."""
    m = Mesh()
    basis = np.column_stack([[0, 1, 0], [0, 0, 1], [1, 0, 0]]).astype(float)                # length = z
    at = AT['r_Prop']

    def steel(p, u, v):
        c = mix((.50, .53, .57), (.82, .85, .88), step(.35, .7, fbm(p * [90, 90, 7])))
        c = mix(c, (.95, .97, 1.), 1 - step(.02, .055, np.abs((u * 2) % 1 - .5) - .40))
        return mix(c, INK, .75 * (1 - step(.004, .010, np.abs(p[:, 1] - at[1]))) * (v < .72))
    lathe(m, [(.075, 1e-4), (.075, .024), (.30, .025), (.52, .023), (.60, .015), (.655, .0008)], 'r_Prop', steel, 48, (1, .26), (basis, at, 1.), 10)
    lathe(m, [(-.055, .013), (-.03, .0155), (.0, .0145), (.03, .0155), (.058, .014)], 'r_Prop', leather((.25, .12, .08), 0, 2), 28, (1, .8), (basis, at, 1.), 3)
    lathe(m, [(-.078, 1e-4), (-.078, .013), (-.066, .021), (-.055, .013)], 'r_Prop', iron, 28, (1, 1), (basis, at, 1.), 3)
    lathe(m, [(.057, 1e-4), (.057, .060), (.072, .060), (.072, 1e-4)], 'r_Prop', iron, 40, (1, .26), (basis, at, 1.), 3)
    return m


def pistol():
    m = Mesh()
    basis = np.column_stack([[1, 0, 0], [0, 0, 1], [0, -1, 0]]).astype(float)
    at = AT['l_Prop'] + [0, .035, 0]
    lathe(m, [(-.02, 1e-4), (-.02, .017), (.10, .0165), (.25, .0145), (.295, .0148), (.30, .021), (.318, .022), (.318, .0095), (.29, .0085)], 'l_Prop', iron, 32, (1, 1), (basis, at, 1.), 3)
    lathe(m, [(-.045, 1e-4), (-.045, .018), (.0, .023), (.12, .019), (.215, .013), (.22, 1e-4)], 'l_Prop', wood((.52, .28, .15), (.27, .13, .075), 21, long=1.6), 32, (.72, 1), (basis, at + [0, -.017, 0], 1.), 4)
    limb(m, at + [0, -.012, -.02], at + [0, -.115, -.075], [.017, .0185, .020, .024, .026], 'l_Prop', wood((.52, .28, .15), (.27, .13, .075), 22, long=1.2), (0, 0), (.75, 1), 32)
    ball(m, at + [0, -.118, -.077], .0275, 'l_Prop', sides=28)
    limb(m, at + [.012, .015, -.005], at + [.020, .050, -.030], [.007, .008, .005], 'l_Prop', iron, (0, 0), sides=16)
    limb(m, at + [.0, -.025, .035], at + [0, -.058, .015], [.004, .004, .004], 'l_Prop', iron, (0, 0), sides=12)
    return m


# ---- the hooded brute: one skin over soft shapes ----

def capsule(p, a, b, ra, rb):
    a, b = np.asarray(a, float), np.asarray(b, float)
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - (a + t[..., None] * ab), axis=-1) - (ra + (rb - ra) * t)


def egg(p, c, r):
    q = (p - np.asarray(c, float)) / np.asarray(r, float)
    k = np.linalg.norm(q, axis=-1)
    return (k - 1) * np.min(r) * .5 + (k - 1) * k / np.maximum(np.linalg.norm(q / np.asarray(r, float), axis=-1), 1e-6) * .5


def join(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


SPREAD = 38.           # his arms are held away from him while his skin is drawn over them


def hanging(p, s):
    """Where a point of the arm on side s (1 right, -1 left) would be if the arm hung down."""
    a = np.radians(SPREAD) * s
    q = np.asarray(p) - AT['R_Arm'] * [s, 1, 1]
    return np.stack([q[..., 0] * np.cos(a) + q[..., 1] * np.sin(a), -q[..., 0] * np.sin(a) + q[..., 1] * np.cos(a), q[..., 2]], -1) + AT['R_Arm'] * [s, 1, 1]


def shapes(p):
    """(distance, bone, stuff) of everything the brute is made of."""
    out = [(egg(p, (0, .95, 0), (.185, .13, .145)), 'Hips', 'cloth'), (egg(p, (0, 1.10, .035), (.205, .155, .180)), 'Spine', 'skin'), (egg(p, (0, 1.30, .0), (.235, .20, .155)), 'Chest', 'skin'),
           (egg(p, (0, 1.45, -.075), (.19, .115, .115)), 'Chest', 'skin'), (capsule(p, (-.15, 1.455, -.01), (.15, 1.455, -.01), .070, .070), 'Chest', 'skin'),
           (capsule(p, (0, 1.46, .0), (0, 1.60, .035), .078, .070), 'Neck', 'skin')]
    for s, S in ((1, 'R'), (-1, 'L')):
        h = hanging(p, s)
        out += [(egg(p, (.098 * s, 1.355, .088), (.108, .078, .078)), 'Chest', 'skin'), (egg(p, (.115 * s, 1.19, .085), (.085, .10, .075)), 'Spine', 'skin'),
                (egg(h, (.235 * s, 1.425, -.005), (.090, .10, .095)), S + '_Arm', 'skin'), (capsule(h, (.245 * s, 1.40, 0), (.236 * s, 1.17, 0), .076, .060), S + '_Arm', 'skin'),
                (egg(h, (.240 * s, 1.285, .032), (.052, .088, .048)), S + '_Arm', 'skin'),
                (capsule(h, (.236 * s, 1.14, 0), (.24 * s, .905, .01), .067, .045), S + '_Elbow', 'wrap'), (egg(h, (.24 * s, .838, .015), (.036, .062, .050)), S + '_Hand', 'skin'),
                (capsule(p, (.10 * s, .90, 0), (.12 * s, .52, .01), .110, .082), S + '_Leg', 'cloth'), (capsule(p, (.12 * s, .50, .005), (.125 * s, .14, -.012), .080, .056), S + '_Knee', 'cloth'),
                (capsule(p, (.125 * s, .33, -.004), (.125 * s, .08, -.005), .072, .066), S + '_Knee', 'boot'), (capsule(p, (.125 * s, .055, -.03), (.13 * s, .050, .125), .060, .048), S + '_Foot', 'boot')]
        for k in range(4):                                                                                       # a fist: four fingers bent inwards, and the thumb over them
            z = .052 - .027 * k
            out += [(capsule(h, (.262 * s, .822, z), (.256 * s, .784 + .004 * abs(k - 1), z), .0165, .0165), S + '_Hand', 'finger'),
                    (capsule(h, (.254 * s, .780 + .004 * abs(k - 1), z), (.216 * s, .792, z), .0155, .0145), S + '_Hand', 'finger')]
        out += [(capsule(h, (.238 * s, .850, .060), (.214 * s, .806, .060), .0175, .0155), S + '_Hand', 'finger')]
    return out


def field(p, k=.045):
    d = None
    for s, _, stuff in shapes(p):
        d = s if d is None else join(d, s, {'boot': .012, 'finger': .007}.get(stuff, k))
    return d


def hood(p):
    d = join(egg(p, (0, 1.70, .035), (.122, .150, .142)), capsule(p, (0, 1.615, .02), (0, 1.52, .005), .108, .150), .05)
    d = join(d, egg(p, (0, 1.80, -.035), (.055, .085, .06)), .05)                                                # the sack's knotted corner
    return d + .006 * np.sin(p[..., 1] * 95 + 5 * noise(p * 9)) * step(1.63, 1.52, p[..., 1])


def surface(f, low, high, cell):
    from skimage.measure import marching_cubes
    n = [int(np.ceil((h - l) / cell)) + 1 for l, h in zip(low, high)]
    g = np.stack(np.meshgrid(*[l + np.arange(k) * cell for l, k in zip(low, n)], indexing='ij'), -1)
    v = np.concatenate([f(part) for part in np.array_split(g, 16)])
    p, faces, _, _ = marching_cubes(v, 0., spacing=(cell,) * 3)
    p = p + low
    e = .004
    normal = np.stack([f(p + e * np.eye(3)[a]) - f(p - e * np.eye(3)[a]) for a in range(3)], -1)
    return p, normal, faces


def line_to(p, line, wide):
    """How much a painted line covers the points (seen from the front)."""
    line = np.asarray(line, float)
    best = np.full(len(p), 9.)
    for a, b in zip(line[:-1], line[1:]):
        ab = b[:2] - a[:2]
        t = np.clip(((p[:, :2] - a[:2]) @ ab) / max(1e-9, ab @ ab), 0, 1)
        d = np.linalg.norm(p[:, :2] - (a[:2] + t[:, None] * ab), axis=1)
        w = (a[2] + (b[2] - a[2]) * t) * wide
        best = np.minimum(best, d - w)
    return 1 - step(-.0015, .0025, best)


def brute(cell=.0075):
    m = Mesh(SPREAD)
    p, n, faces = surface(field, (-.76, -.03, -.30), (.76, 1.72, .30), cell)
    all_ = shapes(p)
    d = np.stack([x[0] for x in all_], 1)
    near = np.argmin(d, 1)
    stuff = np.array([x[2] for x in all_])[near]
    w = np.exp(-np.clip(d - d.min(1, keepdims=True), 0, 1) / .018)
    per = np.zeros((len(p), len(BONES)))
    for k, (_, bone, _) in enumerate(all_):
        per[:, NUMBER[bone]] = np.maximum(per[:, NUMBER[bone]], w[:, k])
    order = np.argsort(-per, 1)[:, :4]
    much = np.take_along_axis(per, order, 1)
    much /= much.sum(1, keepdims=True)
    unit = n / np.linalg.norm(n, axis=1, keepdims=True)
    # Where the skin is hollow it is dark, and in the deepest folds there is ink.
    open_ = np.clip(sum(field(p + unit * h) / h for h in (.02, .045, .08)) / 3, 0, 1)
    x, y, z = p.T
    front = unit[:, 2] > -.15
    soft, fine = fbm(p * 9), fbm(p * 38, 2)
    skin = mix((.36, .215, .175), (.655, .485, .395), step(.28, .74, .6 * soft + .4 * fine))
    skin = mix(skin, (.50, .235, .20), .6 * step(.52, .74, fbm(p * 5 + 20)))                                                          # blotches
    ink = 1 - step(.50, .72, open_)
    for s in (1, -1):
        q = p * [s, 1, 1]
        ink = np.maximum(ink, front * line_to(q, [(.010, 1.305, .003), (.06, 1.283, .006), (.125, 1.292, .005), (.182, 1.335, .001)], 1))        # under the breast
        ink = np.maximum(ink, front * line_to(q, [(.022, 1.452, .001), (.09, 1.437, .005), (.17, 1.462, .001)], 1))                              # collar bone
        for k in range(3):
            ink = np.maximum(ink, front * line_to(q, [(.185, 1.27 - k * .042, .0055), (.145, 1.245 - k * .040, .004), (.115, 1.235 - k * .038, .0005)], 1))
        ink = np.maximum(ink, front * line_to(q, [(.055, 1.225, .001), (.062, 1.13, .0045), (.040, 1.04, .001)], 1))
        arm = hanging(p, s) * [s, 1, 1]
        ink = np.maximum(ink, front * (x * s > .2) * line_to(arm, [(.248, 1.36, .001), (.262, 1.27, .0045), (.252, 1.19, .001)], 1))             # the arm's muscle
        dark = np.hypot(q[:, 0] - .105, y - 1.342)
        skin = mix(skin, (.40, .19, .16), front * (1 - step(.011, .016, dark)))
    ink = np.maximum(ink, front * line_to(p, [(0, 1.42, .001), (.003, 1.33, .0045), (0, 1.26, .002), (0, 1.12, .0035), (0, 1.075, .001)], 1))
    ink = np.maximum(ink, front * (1 - step(.006, .012, np.hypot(x, (y - 1.085) * .8))))
    for line in ([(-.17, 1.395, .001), (-.12, 1.36, .004), (-.055, 1.35, .001)], [(.03, 1.18, .001), (.09, 1.155, .0035), (.13, 1.165, .001)]):                # old scars
        near_ = front * line_to(p, line, 2.2)
        skin = mix(skin, (.86, .66, .58), near_ * .8)
        ink = np.maximum(ink, front * line_to(p, line, .55) * .7)
    fold = fbm(np.stack([x * 11, y * 3.2, z * 11], -1) + 9)
    trousers = mix((.115, .10, .115), (.29, .255, .265), step(.34, .66, fold))
    trousers = mix(trousers, INK, .85 * (1 - step(0, .055, np.abs((fold * 4.5) % 1 - .5))))
    boots = mix((.10, .065, .05), (.27, .17, .12), step(.35, .72, fbm(p * 13)))
    boots = mix(boots, INK, np.maximum(1 - step(.004, .009, np.abs(y - .335)), 1 - step(.003, .007, np.abs(y - .028))))
    side = np.where(x > 0, 1, -1)
    arms = np.where((x > 0)[:, None], hanging(p, 1), hanging(p, -1))
    turn = (arms[:, 1] + .22 * arms[:, 0] * side + .10 * z) * 34
    wraps = mix((.40, .35, .29), (.68, .62, .52), step(.3, .7, fbm(p * 26)))
    wraps = mix(wraps, INK, .9 * (1 - step(.05, .13, np.abs(turn % 1 - .5) * 1.)) )
    c = np.where(((stuff == 'skin') | (stuff == 'finger'))[:, None], skin, np.where((stuff == 'wrap')[:, None], wraps, np.where((stuff == 'boot')[:, None], boots, trousers)))
    belt = (np.abs(y - 1.005 - .02 * np.abs(x)) < .030) & (np.hypot(x, z) < .27)
    buckle = front & (np.abs(x) < .042) & (np.abs(y - 1.007) < .034)
    c = np.where(belt[:, None], mix((.16, .085, .055), (.33, .18, .11), step(.3, .7, fbm(p * 20))), c)
    ink = np.where(belt, np.maximum(ink * .4, step(.021, .029, np.abs(y - 1.005 - .02 * np.abs(x)))), ink)
    c = np.where(buckle[:, None], (.46, .42, .33), c)
    ink = np.where(buckle, np.maximum(1 - step(.0, .006, .042 - np.abs(x)), np.maximum(1 - step(0, .006, .034 - np.abs(y - 1.007)), (np.abs(x) < .020) & (np.abs(y - 1.007) < .013))), ink)
    c = c * (.62 + .38 * step(.45, .95, open_))[:, None]
    m.add(p, n, mix(c, INK, np.clip(ink, 0, 1) * .94), faces[:, ::-1], weights=(order, much))
    # the sack over his head
    p, n, faces = surface(hood, (-.24, 1.40, -.24), (.24, 1.92, .24), cell)
    x, y, z = p.T
    unit = n / np.linalg.norm(n, axis=1, keepdims=True)
    fold = fbm(np.stack([x * 9, y * 4, z * 9], -1) + 4)
    c = mix((.30, .225, .15), (.66, .54, .385), step(.30, .70, .7 * fold + .3 * fbm(p * 45)))
    c = c * (.90 + .10 * np.sign(np.sin(x * 620) * np.sin(y * 620)))[:, None]                                                      # the weave
    ink = .85 * (1 - step(0, .05, np.abs((fold * 4.) % 1 - .5)))
    ink = np.maximum(ink, 1 - step(.50, .70, np.clip(hood(p + unit * .035) / .035, 0, 1)))
    front = unit[:, 2] > .1
    for s in (1, -1):
        ink = np.maximum(ink, front * (1 - step(.018, .025, np.hypot((x - .048 * s) * .85, (y - 1.725 - .06 * (x * s - .048)) * 1.25))))
    ink = np.maximum(ink, front * line_to(p, [(-.050, 1.648, .003), (0, 1.640, .0045), (.050, 1.648, .003)], 1))
    for k in np.linspace(-.042, .042, 7):
        ink = np.maximum(ink, front * line_to(p, [(k, 1.660, .002), (k + .002, 1.630, .002)], 1))
    rope = np.abs(y - 1.575 - .01 * np.sin(np.arctan2(z, x) * 3)) < .013
    c = np.where(rope[:, None], (.52, .41, .26), c)
    ink = np.where(rope, .9 * (np.abs((np.arctan2(z, x) * 9 + y * 60) % 1 - .5) < .14), ink)
    ink = np.maximum(ink, 1 - step(.0025, .0055, np.abs(np.abs(y - 1.575 - .01 * np.sin(np.arctan2(z, x) * 3)) - .0145)))
    head = step(1.50, 1.60, y)
    m.add(p, n, mix(c, INK, np.clip(ink, 0, 1) * .94), faces[:, ::-1], weights=(np.tile([NUMBER['Head'], NUMBER['Neck'], NUMBER['Chest'], 0], (len(p), 1)),
          np.column_stack([head, (1 - head) * .55, (1 - head) * .45, np.zeros(len(p))])))
    return m


def shield():
    """Round, of planks, on the left forearm, looking forward."""
    m = Mesh()
    basis = np.column_stack([[1, 0, 0], [0, 0, 1], [0, -1, 0]]).astype(float)
    at = AT['L_Elbow'] * .45 + AT['L_Hand'] * .55 + [0, 0, .075]

    def boards(p, u, v):
        q = p - at
        r = np.hypot(q[:, 0], q[:, 1])
        c = mix((.30, .17, .10), (.58, .37, .22), step(.3, .72, fbm(np.stack([q[:, 0] * 46, q[:, 1] * 5, q[:, 2]], -1) + 2)))
        seam = np.abs((q[:, 0] / .082) % 1 - .5)
        c = mix(c, INK, 1 - step(.0, .05, .5 - seam))
        rust = mix((.23, .20, .19), (.50, .46, .43), step(.3, .7, fbm(p * 30)))
        rim = r > .232
        c = np.where(rim[:, None], rust, c)
        c = mix(c, INK, 1 - step(.003, .007, np.abs(r - .232)))
        a = np.arctan2(q[:, 1], q[:, 0])
        nail = np.hypot((a * 12 / 6.2832 + .5) % 1 - .5, (r - .252) * 8)
        return mix(c, INK, 1 - step(.055, .09, np.abs(nail - .05)))
    lathe(m, [(-.018, 1e-4), (-.018, .262), (-.006, .272), (.010, .268), (.020, .236), (.030, .13), (.034, 1e-4)], 'L_Elbow', boards, 96, (1, 1), (basis, at, 1.), 9)
    a = np.linspace(0, np.pi / 2 * .98, 9)
    lathe(m, np.column_stack([.030 + np.sin(a) * .045, np.cos(a) * .062]), 'L_Elbow', iron, 48, (1, 1), (basis, at, 1.), 2)
    return m


if __name__ == '__main__':
    parts = {'msh_practice_fighter': fighter(), 'msh_practice_fighter_wpn_blade': blade(), 'msh_practice_fighter_wpn_pistol': pistol(), 'msh_practice_brute': brute(), 'msh_practice_brute_wpn_shield': shield()}
    with open(sys.argv[1], 'wb') as out:
        out.write(struct.pack('<i', len(BONES)))
        for name, parent, at in BONES:
            out.write(struct.pack('<i', len(name)) + name.encode() + struct.pack('<ifff', parent, *at))
        out.write(struct.pack('<i', len(parts)))
        for name, mesh in parts.items():
            mesh.write(out, name)
