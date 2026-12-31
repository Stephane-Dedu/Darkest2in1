"""An exported figure as a fight in DD2 shows it, for judging its pages: a light side and a shade side, two lamps of the place, dark feet, ink over
all of it. Near enough to tell a good page from a bad one; the stand-in runs the game's own shader (tools/standin).

    python do.py <figure> compare"""
import os

import paths  # noqa: F401
import numpy as np
from PIL import Image

import soft
from check import Model

Image.MAX_IMAGE_PIXELS = None
unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)  # noqa: E731
smooth = lambda t: (lambda x: x * x * (3 - 2 * x))(np.clip(t, 0, 1))  # noqa: E731
lin = lambda c: (c / 255.) ** 2.2  # noqa: E731
KEY = unit(np.array([-.45, .62, .64]))                       # across, up, towards who looks
LAMPS = (((-3., 1.6, 2.4), (.9, .65, .45)), ((3., 1.4, -1.2), (.45, .27, .18)))


class Lit(Model):
    def pages(s, colour, ink):
        s.c, s.i = (np.asarray(Image.open(f).convert('RGB')) for f in (colour, ink))
        return s

    def draw(s, clip, t, middle, high, size=(720, 720), ss=2, yaw=-55., strength=.56, line=.0085, back=(70, 40, 27)):
        """The picture and which of its dots he covers. middle (up, metres; across), high: what fits into it."""
        V, N = s.skin(clip, t)
        a = np.radians(yaw)
        r, d = np.array([np.cos(a), 0, -np.sin(a)]), np.array([np.sin(a), 0, np.cos(a)])
        turned = lambda p: np.column_stack([-(p @ r), p[:, 1], p @ d])  # noqa: E731           mirrored, as DD1 shows its monsters
        V, N = turned(V), turned(N)
        (w, h), k = size, size[1] / high * ss
        S = lambda p, push=0.: np.column_stack([w * ss / 2 + (p[:, 0] - middle[1]) * k, h * ss / 2 - (p[:, 1] - middle[0]) * k, 1500 - p[:, 2] * 100 + push, np.ones(len(p))]).astype(np.float32)  # noqa: E731
        P, F = S(V), s.F
        e1, e2 = P[F[:, 1], :2] - P[F[:, 0], :2], P[F[:, 2], :2] - P[F[:, 0], :2]
        front = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0] > 0
        _, one = np.unique(np.round(s.P, 4), axis=0, return_inverse=True)
        total = np.zeros((one.max() + 1, 3))
        np.add.at(total, one.reshape(-1), N)
        out = unit(total)[one.reshape(-1)]
        pic = soft.Picture(w * ss, h * ss)
        pic.draw(P, F[front])
        n = int(front.sum())
        if line:
            pic.draw(S(V + out * line, .35), F[~front])
        f = pic.face.reshape(-1)
        there = np.flatnonzero((f >= 0) & (f < n))
        c, b = F[front][f[there]], pic.bary.reshape(-1, 3)[there][:, :, None]
        q, m, uv = (V[c] * b).sum(1), unit((N[c] * b).sum(1)), (s.uv[c] * b).sum(1)
        base, ink = lin(soft.sample(s.c, uv[:, 0], 1 - uv[:, 1])), lin(soft.sample(s.i, uv[:, 0], 1 - uv[:, 1]))[:, :1]
        lit = smooth((np.sqrt(np.clip(.5 + .5 * (m @ KEY), 0, 1)) - .28) / .5)[:, None]
        light = .12 + np.array([.36, .40, .47]) * (1 - lit) + lit
        lamps = sum(np.maximum((unit(np.array(p) - q) * m).sum(1), 0)[:, None] * np.array(g) * .55 for p, g in LAMPS)
        feet = (1 - .6 * (1 - smooth((q[:, 1] - .3) / .8)))[:, None]
        rgb = np.zeros((len(f), 3), np.float32)
        rgb[:] = lin(np.array(back, float))
        rgb[f >= n] = 0
        rgb[there] = base * (light * feet + lamps) * ink * 2 * strength
        im = (np.clip(rgb, 0, 1) ** (1 / 2.2) * 255 + .5).astype(np.uint8).reshape(h * ss, w * ss, 3)
        return Image.fromarray(im).resize(size, Image.LANCZOS), im.reshape(-1, 3)[there]


def compare(out, name, face, to):
    m = Lit(f'{out}/{name}.gltf')
    idle = next((c for c in m.clips if c.endswith('idle')), None) or next((c for c in m.clips if c.endswith('full')), next(iter(m.clips)))
    V = m.skin(idle, .3)[0]
    a = np.radians(-55.)
    across, tall = -(V[:, [0, 2]] @ [np.cos(a), -np.sin(a)]), V[:, 1]
    whole = max(np.ptp(across), np.ptp(tall)) * 1.08
    x, y = (across.min() + across.max()) / 2, (tall.min() + tall.max()) / 2
    fx, fz = face['middle'][0] / 100, face['middle'][2] / 100
    views = [((y, x), whole), ((face['middle'][1] / 100, -(fx * np.cos(a) - fz * np.sin(a))), face['high'] / 100 * 1.25), ((tall.max() * .30, x), whole * .48)]
    sheet = []
    for what in ('drawn', name):
        pages = [f'{out}/{what}_{p}.png' for p in ('colour', 'ink')]
        if not all(map(os.path.exists, pages)):
            continue
        m.pages(*pages)
        sheet.append([m.draw(idle, .3, c, h) for c, h in views])
        p = sheet[-1][0][1].astype(float) @ [.2126, .7152, .0722]
        c, k = np.asarray(Image.fromarray(m.c).resize((1024, 1024))).astype(float) @ [.2126, .7152, .0722], m.i[::4, ::4, 0]
        print(f"{'as drawn' if what == 'drawn' or not os.path.exists(f'{out}/drawn_colour.png') else 'finished'}: {(p < 16).mean():.0%} black, lit 50/90/98 of a hundred {np.percentile(p[p >= 16], (50, 90, 98)).round().astype(int).tolist()};",
              f'colour page, middle {np.median(c[c > 3]):.0f}; ink page, neither black nor white {((k > 80) & (k < 200)).mean():.0%}')
    im = Image.new('RGB', (720 * 3, 720 * len(sheet)))
    for j, row in enumerate(sheet):
        for i, (q, _) in enumerate(row):
            im.paste(q, (720 * i, 720 * j))
    im.save(to, quality=92)
