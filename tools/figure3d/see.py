"""Pictures of a figure: `clay` of its bare pieces, `view` of the painted one (colour times ink, light in steps, an outline of ink).

    m = see.Bare(pieces, rig, {'trunk': (.7, .5, .4)});  see.clay(m, pose, yaw=-55).save('a.png')
    m = see.Painted('out', 'prince', rig);               see.view(m, pose, yaw=-55).save('b.png')
yaw: from which side it is seen (0 from ahead, -55 as an enemy stands); middle and high in centimetres."""
import pickle

import paths  # noqa: F401
import numpy as np
from PIL import Image, ImageOps
import soft

Image.MAX_IMAGE_PIXELS = None
unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)  # noqa: E731


def four(bones, I):
    """The four strongest bones of every point, as numbers and shares."""
    J, W = np.zeros((len(bones), 4), int), np.zeros((len(bones), 4))
    for k, b in enumerate(bones):
        top = sorted(b.items(), key=lambda kv: -kv[1])[:4]
        s = sum(v for _, v in top)
        for m, (n, v) in enumerate(top):
            J[k, m], W[k, m] = I[n], v / s
    return J, W


class _Moved:
    def posed(s, pose):
        if pose is None:
            return s.P, s.N, s.T
        M = (s.rig.skins(pose)[s.J] * s.W[..., None, None]).sum(1)
        t = lambda a: np.einsum('nij,nj->ni', M[:, :, :3], a)  # noqa: E731
        return t(s.P) + M[:, :, 3], unit(t(s.N)), unit(t(s.T))


class Bare(_Moved):
    def __init__(s, pieces, rig, tint=None):
        from papers import ready
        s.rig, parts = rig, [ready(p) for p in pieces]
        s.names = [p['piece'].name for p in parts]
        s.P, s.N, s.T = (np.concatenate([p[k] for p in parts]) for k in 'PNT')
        s.count = np.cumsum([0] + [len(p['P']) for p in parts])
        s.F = np.concatenate([p['F'] + n for p, n in zip(parts, s.count)])
        s.own = np.searchsorted(s.count, np.arange(len(s.P)), 'right') - 1
        s.J, s.W = four([b for p in parts for b in p['bones']], rig.I)
        s.tint = np.array([next((c for q, c in (tint or {}).items() if n.startswith(q)), (.55, .50, .46)) for n in s.names])[s.own]


class Painted(_Moved):
    def __init__(s, folder, name, rig):
        s.__dict__.update(pickle.load(open(f'{folder}/{name}.pickle', 'rb')))
        s.rig = rig
        s.base = np.asarray(Image.open(folder + '/base.png').convert('RGB'))
        s.ink = np.asarray(Image.open(folder + '/ink.png').convert('RGB'))
        s.J, s.W = four(s.bones, rig.I)
        s.own = np.searchsorted(s.count, np.arange(len(s.P)), 'right') - 1


def _drawn(m, pose, yaw, middle, high, size, ss, line, back, colour, tone, mirror):
    V, N, T = m.posed(pose)
    w, h = size
    a = np.radians(yaw)
    d, r = np.array([np.sin(a), 0, np.cos(a)]), np.array([np.cos(a), 0, -np.sin(a)])
    k, c = h / high * ss, np.asarray(middle, float)
    S = lambda p, push=0.: np.column_stack([w * ss / 2 + (p - c) @ r * k, h * ss / 2 - (p[:, 1] - c[1]) * k, 1500 - (p - c) @ d + push, np.ones(len(p))]).astype(np.float32)  # noqa: E731
    P, F = S(V), m.F
    e1, e2 = P[F[:, 1], :2] - P[F[:, 0], :2], P[F[:, 2], :2] - P[F[:, 0], :2]
    front = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0] < 0
    pic = soft.Picture(w * ss, h * ss)
    pic.draw(P, F[front])
    n1 = int(front.sum())
    pic.draw(S(V + T * line, .35), F[~front])
    f = pic.face.reshape(-1)
    there, dark = np.flatnonzero((f >= 0) & (f < n1)), f >= n1
    out = np.zeros((len(f), 3), np.float32) + np.array(back, np.float32) / 255.
    t, b = F[front][f[there]], pic.bary.reshape(-1, 3)[there][:, :, None]
    n = unit((N[t] * b).sum(1))
    L = lambda v: (v[0] * r + v[1] * np.array([0, 1., 0]) + v[2] * d) / np.linalg.norm(v)  # noqa: E731
    step = lambda x, p, q: np.clip((x - p) / (q - p), 0, 1)  # noqa: E731
    key, rim = n @ L((-.50 if not mirror else .50, .62, .60)), n @ L((.85 if not mirror else -.85, .25, -.45))
    lit = .34 + (.40 * step(key, -.12, .10) + .55 * step(key, .30, .62))[:, None] * np.array((1., .93, .84)) + (.42 * step(rim, .45, .62))[:, None] * np.array((.55, .62, .75))
    if colour == 'clay':
        out[there] = (m.tint[t[:, 0]] ** 2.2 * (lit * .55 + .45 * np.clip(key, 0, 1)[:, None]) * tone) ** (1 / 2.2)
    else:
        uv = (m.uv[t] * b).sum(1)
        col = (soft.sample(m.base, uv[:, 0], uv[:, 1]) / 255.) ** 2.2 * (soft.sample(m.ink, uv[:, 0], uv[:, 1]) / 255.) ** 2.2
        out[there] = (col * (1. if colour == 'flat' else lit) * tone) ** (1 / 2.2)
    out[dark] = (.012, .010, .012)
    im = Image.fromarray((out.clip(0, 1) * 255 + .5).astype(np.uint8).reshape(h * ss, w * ss, 3)).resize((w, h), Image.LANCZOS)
    return ImageOps.mirror(im) if mirror else im


def clay(m, pose, yaw=-55., middle=(0, 100, 0), high=235., size=(620, 760), ss=2, line=.7, back=(74, 66, 58), tone=1.5, mirror=False):
    return _drawn(m, pose, yaw, middle, high, size, ss, line, back, 'clay', tone, mirror)


def view(m, pose, yaw=-55., middle=(0, 100, 0), high=235., size=(620, 760), ss=2, line=.62, back=(74, 66, 58), tone=1.5, flat=False, mirror=False):
    return _drawn(m, pose, yaw, middle, high, size, ss, line, back, 'flat' if flat else 'lit', tone, mirror)


def row(ims, cols=4, back=(18, 18, 18)):
    w, h = max(i.width for i in ims), max(i.height for i in ims)
    p = Image.new('RGB', (w * min(cols, len(ims)), h * ((len(ims) + cols - 1) // cols)), back)
    for k, i in enumerate(ims):
        p.paste(i, (k % cols * w, k // cols * h))
    return p
