"""What lies under everything, where it comes up: arms with suckers on their inner side, feelers, eyes between lids of flesh. In the
red of DD2's Mountain, drawn close enough to stand beside a hero.

An arm follows a line of points and thins out to its tip. `belly` says which way its suckers look. The parts carry the number of
their limb in their names ("arm3", "arm3 cup", "arm3 ink"), so that the game can let every limb move by itself (altar.py, LIMBS)."""
import functools

import numpy as np

import masonry
from crafted import INK, Leaf, _side, cel, grid, inked, mix
from things import Mesh, Thing, flat_normals

NIGHT, DEEP, MID, LIT, PALE = (.026, .006, .024), (.080, .012, .046), (.275, .038, .098), (.700, .165, .205), (.900, .520, .455)
DEAD = (.20, .19, .21), (.62, .60, .60)                      # what the red becomes when it has died: dark and light
AROUND, LONG = 1.8, 7.2                                      # a skin, unrolled: once round the arm, and as long as the longest
BELLY = .37                                                  # how far the pale side with the suckers reaches from its middle


def _grey(leaf):
    """All life gone out of a painting."""
    tone = leaf.dots @ np.array([.40, .42, .18], np.float32)
    leaf.dots[:] = mix((.022, .021, .026), DEAD[1], np.clip(tone * 1.25, 0, 1)) * (.86 + .28 * leaf.noise(3, 4))[..., None]
    return leaf


@functools.lru_cache(None)
def skin(seed=0, dead=False):
    """The skin of an arm. x: once round it, the middle of the belly at .9; y: from its root to its tip."""
    leaf = Leaf(0, 0, AROUND, LONG, per=225, seed=201 + seed, ground=MID)
    d = leaf.dice
    x, y = leaf.x, leaf.y
    across = np.abs(x - .9)                                   # 0 in the middle of the belly, .9 along the back
    ridge = np.exp(-((across - .55) / .12) ** 2) + .55 * np.exp(-((across - .84) / .08) ** 2)       # where the light catches it
    tone = .30 + .42 * ridge + .50 * (leaf.noise(5, 1.3) - .5) + .28 * (leaf.noise(16, 6) - .5) - .22 * np.exp(-((across - .40) / .05) ** 2)
    step = cel(tone, 6, .3)
    leaf.dots[:] = mix(DEEP, MID, np.clip(step * 1.9, 0, 1))
    leaf.wash(np.clip(step * 2.1 - 1.1, 0, 1), LIT)
    # the belly: pale, wrinkled across
    edge = BELLY + .045 * (leaf.noise(1, 3.2) - .5) * 2
    pale = np.clip((edge - across) / .012, 0, 1)
    soft = cel(.30 + .55 * (1 - across / BELLY) + .45 * (leaf.noise(7, 9) - .5), 5, .3)
    leaf.wash(pale, mix((.120, .026, .066), (.520, .230, .245), soft))
    s = 0.
    while s < LONG:
        s += d.uniform(.035, .10)
        wide = d.uniform(.10, .30)
        at = .9 + d.normal(0, .07)
        leaf.line([(at - wide, s + d.normal(0, .012)), (at, s - d.uniform(.004, .03)), (at + wide, s + d.normal(0, .012))], d.uniform(.010, .024),
                  NIGHT if d.random() < .8 else PALE, d.uniform(.45, .85), taper=(.4, .4))
    for side in (-1, 1):                                      # the ink where back and belly meet, and the lit fold above it
        t = np.arange(0, LONG + .1, .12)
        run = .9 + side * (BELLY + .035 * np.sin(t * 2.3 + side) + d.normal(0, .010, len(t)))
        leaf.line(np.column_stack([run + side * .052, t]), .036, LIT, .80, taper=(.01, .01), rough=.006)
        leaf.line(np.column_stack([run, t]), .058, INK, .97, taper=(.01, .01), rough=.008)
    # the back: ink that runs along the arm in long torn strokes, as DD2 draws its flesh, each with its light beside it
    for track in (.03, .15, .27, .385, 1.415, 1.53, 1.65, 1.77):
        s = -d.uniform(0, 1.)
        while s < LONG:
            long = d.uniform(.7, 2.4)
            n = max(4, int(long / .11))
            t = np.linspace(s, s + long, n)
            walk = np.cumsum(d.normal(0, .010, n))
            run = track + walk - walk.mean() + .018 * np.sin(t * d.uniform(3, 6) + d.uniform(0, 6))
            wide = d.uniform(.036, .092)
            lit = d.random() < .8
            if lit:
                leaf.line(np.column_stack([run + wide * .72, t]), wide * d.uniform(.38, .62), LIT if d.random() < .7 else PALE, d.uniform(.55, .9), taper=(.2, .3), rough=.004)
            leaf.line(np.column_stack([run, t]), wide, INK, .96, taper=(.12, .22), rough=.006)
            for _ in range(int(long * 2.6)):                  # torn: spurs to both sides
                k = d.integers(1, n - 1)
                way = np.array([d.choice([-1, 1]) * d.uniform(.55, 1.), d.uniform(.5, 1.2)])
                leaf.wedge((run[k], t[k]), way / np.linalg.norm(way), d.uniform(.06, .17), wide * d.uniform(.45, .7))
            s += long + d.uniform(.03, .22)
    # warts, pits, and what shines wet on it
    for _ in range(150):
        px, py, r = d.uniform(0, AROUND), d.uniform(0, LONG), d.uniform(.010, .026)
        if abs(px - .9) < BELLY + .03:
            continue
        a = np.linspace(0, 2 * np.pi, 12)
        ring = np.column_stack([px + r * np.cos(a), py + r * 1.3 * np.sin(a)])
        if d.random() < .45:
            leaf.shape(ring, INK, .95)
            leaf.shape(ring * .5 + np.array([px, py]) * .5 + [-.2 * r, .25 * r], LIT, .95)
        else:
            leaf.shape(ring, NIGHT, .85)
            leaf.stroke(ring[6:] + [0, -.006], .006, LIT, .8)
    for _ in range(105):
        side = d.choice([-1, 1])
        px, py = .9 + side * (.55 + d.normal(0, .07)), d.uniform(0, LONG)
        leaf.line([(px, py), (px + d.normal(0, .008), py + d.uniform(.02, .06)), (px + d.normal(0, .012), py + d.uniform(.06, .19))], d.uniform(.007, .017), (.97, .80, .76), d.uniform(.5, .9), taper=(.3, .4))
    for _ in range(26):                                       # veins of another colour
        p = [np.array([d.uniform(0, AROUND), d.uniform(0, LONG)])]
        for _ in range(d.integers(4, 9)):
            p.append(p[-1] + [d.normal(0, .035), d.uniform(.05, .12)])
        if min(abs(q[0] - .9) for q in p) > BELLY:
            leaf.line(p, d.uniform(.006, .012), (.27, .09, .36), .8, taper=(.2, .6))
    leaf.shade(.42 + .58 * np.clip(y / 2.8, 0, 1) ** .8)                      # it comes out of the dark
    return _grey(leaf) if dead else leaf


@functools.lru_cache(None)
def cup_paint(dead=False):
    """One sucker. x: once round it; y: from its hole over the lip to its foot."""
    leaf = Leaf(0, 0, 1.2, .6, per=300, seed=231, ground=PALE)
    x, y = leaf.x, leaf.y
    light = .5 + .5 * np.cos((x / 1.2 - .62) * 2 * np.pi)
    tone = cel(.18 + .75 * light * np.exp(-((y - .34) / .13) ** 2) + .34 * np.exp(-((y - .34) / .09) ** 2) + .15 * (leaf.noise(8) - .5), 5, .3)
    leaf.dots[:] = mix((.190, .040, .085), (.860, .560, .510), tone)
    leaf.wash(np.clip((.155 - y) / .02, 0, 1), NIGHT)
    leaf.wash(np.clip((y - .47) / .05, 0, 1), DEEP)
    for _ in range(26):
        at = leaf.dice.uniform(0, 1.2)
        leaf.line([(at, .15), (at + leaf.dice.normal(0, .01), leaf.dice.uniform(.22, .34))], leaf.dice.uniform(.008, .018), (.34, .08, .12), .8, taper=(.05, .7))
    leaf.line([(0, .165), (.6, .160), (1.2, .165)], .018, INK, .95, taper=(.01, .01))
    leaf.line([(0, .455), (.6, .450), (1.2, .455)], .020, INK, .9, taper=(.01, .01))
    return _grey(leaf) if dead else leaf


CUP = np.array([(.02, .10), (.50, .16), (.76, .34), (1.00, .20), (.98, -.10)])       # its hole, the lip, its foot


def _frame(path, belly):
    """Along the line: its way, where the belly looks, and what is left of that."""
    way = np.gradient(path, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    look = belly - (belly * way).sum(1, keepdims=True) * way
    look /= np.maximum(np.linalg.norm(look, axis=1, keepdims=True), 1e-9)
    return way, look, np.cross(way, look)


def line(points, step=.05):
    """A smooth line in space."""
    p = np.asarray(points, float)
    q = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    out = []
    for k in range(1, len(q) - 2):
        a, b, c, e = q[k - 1:k + 3]
        t = np.linspace(0, 1, max(3, int(np.linalg.norm(c - b) / step)), endpoint=False)[:, None]
        out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - e) * t ** 2 + (3 * b - a - 3 * c + e) * t ** 3))
    return np.concatenate([*out, p[-1:]])


def curl(at, way, out, radius, turns=1.2, points=9, shrink=.35):
    """The points of a tip that rolls up: from `at` on along `way`, bending toward `out`."""
    way, out = np.asarray(way, float), np.asarray(out, float)
    way /= np.linalg.norm(way)
    out = out - out @ way * way
    out /= np.linalg.norm(out)
    middle = np.asarray(at, float) + out * radius
    a = np.linspace(0, turns * 2 * np.pi, points + 1)[1:]
    r = radius * (1 - (1 - shrink) * a / a[-1])
    return [tuple(middle + r_ * (-np.cos(t) * out + np.sin(t) * way)) for t, r_ in zip(a, r)]


def arm(points, thick, belly=(0, 0, -1), name='arm', seed=0, cups=True, dead=False, around=14, start=0., flat=.84, ink=.013, end=None, cup_size=.37, roll=None,
        coat=None, dark=.44):
    """An arm along these points. thick: one number (its root; it thins out by itself) or one for every point.
    belly: where its suckers look, one direction or one for every point. roll: the number of the point from where its tip is
    rolled up. coat: another painting for its skin; dark: what is left of it in its own shadow. Returns it and its line with how far along it is; a rolled tip counts little, so that it moves as one."""
    points = np.asarray(points, float)
    path = line(points, .045)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
    at_points = np.array([run[np.linalg.norm(path - p, axis=1).argmin()] for p in points])
    at_points[0], at_points[-1] = 0, run[-1]
    at_points = np.maximum.accumulate(at_points)
    if np.ndim(thick) == 0:
        t = run / run[-1]
        r = thick * (1 - t) ** .78 * (1 - .10 * np.sin(np.pi * t)) + .004
    else:
        r = np.interp(run, at_points, thick)
    if end:
        r = np.minimum(r, end + (run[-1] - run) * .8)
    b = np.asarray(belly, float)
    b = np.column_stack([np.interp(run, at_points, b[:, k]) for k in range(3)]) if b.ndim == 2 else np.broadcast_to(b, path.shape)
    # rings as close as the arm is thick there
    keep, last = [0], 0.
    for k in range(1, len(path)):
        if run[k] - last >= max(.045, r[k] * .42) or k == len(path) - 1:
            keep.append(k)
            last = run[k]
    path, run, r, b = path[keep], run[keep], r[keep], b[keep]
    way, look, side = _frame(path, b)
    d = np.random.default_rng(300 + seed)
    a = np.linspace(-np.pi, np.pi, around + 1)
    swell = 1 + .045 * np.sin(run * 3.1 + d.uniform(0, 6))[:, None] + .05 * np.cos(2 * a + run[:, None] * .9 + d.uniform(0, 6)) + .025 * np.sin(5 * a + run[:, None] * 4.)
    swell[:, -1] = swell[:, 0]
    front = np.where(np.cos(a) > 0, flat, 1.)
    p = path[:, None] + r[:, None, None] * swell[..., None] * (np.cos(a)[None, :, None] * front[None, :, None] * look[:, None] + np.sin(a)[None, :, None] * side[:, None])
    leaf = coat or skin(seed % 2, dead)
    uv = np.stack([np.broadcast_to((a / (2 * np.pi) + .5)[None], p.shape[:2]), np.broadcast_to(((run + start) / LONG)[:, None], p.shape[:2])], -1)
    body = grid(p, uv, leaf.paint(name), name)
    _outside(body, path)
    out = _shaded(body, dark=dark) + inked(body, ink, name + ' ink')
    if cups:
        leaf = cup_paint(dead)
        paint = leaf.paint(name + ' cup')
        s, k = .10, 0
        while s < run[-1] - .06:
            here = float(np.interp(s, run, r))
            if here < .030:
                break
            big = here * cup_size
            for hand in (-1, 1):
                t = s + (.5 * big if hand > 0 else -.5 * big)
                c, w, l, q = (np.array([np.interp(t, run, v[:, j]) for j in range(3)]) for v in (path, way, look, side))
                angle = hand * .46 + d.normal(0, .03)
                normal = np.cos(angle) * l * flat + np.sin(angle) * q
                foot = c + here * normal * .97
                normal /= np.linalg.norm(normal)
                u = np.cross(normal, w)
                u /= np.linalg.norm(u)
                v = np.cross(u, normal)
                size = big * d.uniform(.88, 1.10)
                turn = np.linspace(0, 2 * np.pi, 10 if size > .055 else 8 if size > .030 else 6)
                shape_ = CUP if size > .030 else CUP[[0, 2, 4]]
                ring = foot + size * (shape_[:, None, :1] * (np.cos(turn)[None, :, None] * u + np.sin(turn)[None, :, None] * v) + shape_[:, None, 1:] * normal)
                paint_at = np.stack([np.broadcast_to(turn / (2 * np.pi), ring.shape[:2]), np.broadcast_to(np.array([.02, .27, .56, .80, .98] if len(shape_) == 5 else [.10, .56, .90])[:, None], ring.shape[:2])], -1)
                one = _side(grid(ring, paint_at, paint, name + ' cup'), away=foot - normal * size * .6)
                out += one
                if size > .040:
                    lip = Thing([Mesh(m.points, m.uv, m.normals, m.faces[(m.faces >= len(turn) * 2).all(1)], m.paint, m.name) for m in one.meshes])
                    out += inked(lip, ink * .75, name + ' ink')
            s += big * 1.95
            k += 1
    far = run / run[-1]
    if roll is not None:
        from_ = at_points[roll] / run[-1]
        far = np.where(far < from_, far, from_ + (far - from_) * .15) / (from_ + (1 - from_) * .15)
    return out, (name, np.column_stack([path, far, r]))


def _shaded(thing, light=(-.52, .66, -.54), dark=.44, edge=-.02):
    """Two tones: what looks away from the light stands in shadow, with a firm edge between them."""
    out = Thing([])
    light = np.asarray(light) / np.linalg.norm(light)
    for m in thing.meshes:
        c = m.normals[m.faces].mean(1)
        far = (c / np.maximum(np.linalg.norm(c, axis=1, keepdims=True), 1e-9)) @ light < edge
        for part, paint in ((~far, m.paint), (far, m.paint.tinted(dark, dark * .92, dark * 1.12))):
            if part.any():
                out += Thing([Mesh(m.points, m.uv, m.normals, m.faces[part], paint, m.name)])
    return out


def _outside(thing, path):
    m = thing.meshes[0]
    c = m.points[m.faces]
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    middle = c.mean(1)
    near = np.linalg.norm(middle[:, None] - path[None], axis=2).argmin(1)
    if (n * (middle - path[near])).sum() < 0:
        m.faces = m.faces[:, ::-1]
    m.normals = flat_normals(m.points, m.faces)
    return thing


# --- eyes ------------------------------------------------------------------------------------------------------------

IRIS = .60                                                   # how much of the eye it takes, seen from the front


@functools.lru_cache(None)
def eye_paint(seed=0, glass=True, light=(1., .74, .16), deep=(.26, .045, .006)):
    """An eye, seen from the front, as wide as it is. light, deep: its iris, inside and at its rim. glass: its pupil is an
    hourglass, and in it the sand is running."""
    leaf = Leaf(-1, -1, 1, 1, per=360, seed=241 + seed, ground=(.60, .52, .40))
    d = leaf.dice
    x, y = leaf.x, leaf.y
    r = np.hypot(x, y)
    light, deep = np.asarray(light, float), np.asarray(deep, float)
    pale = light * .28 + .72                                 # sand, and what is brightest in it
    white = cel(.86 - .62 * r ** 2 + .16 * (y - x) + .30 * (leaf.noise(6) - .5), 6, .3)
    leaf.dots[:] = mix((.120, .035, .045), (.730, .640, .440), white)
    leaf.wash(.75 * np.clip((r - .66) / .30, 0, 1) * (.55 + .9 * leaf.noise(5)), (.36, .040, .055))
    for _ in range(74):                                      # veins that come in from the rim
        a = d.uniform(0, 2 * np.pi)
        p, long, t = [np.array([np.cos(a), np.sin(a)])], d.uniform(.10, .38), 0.
        while t < long:
            step = d.uniform(.03, .07)
            a += d.normal(0, .10)
            t += step
            p.append(np.array([np.cos(a), np.sin(a)]) * (1 - t))
        leaf.line(p, d.uniform(.010, .026), (.52, .060, .070), d.uniform(.6, .95), taper=(.02, .8))
        if len(p) > 3:
            k = d.integers(1, len(p) - 1)
            leaf.line([p[k], p[k] * .93 + d.normal(0, .03, 2), p[k] * .86 + d.normal(0, .05, 2)], .010, (.52, .060, .070), .8, taper=(.05, .8))
    a = np.linspace(0, 2 * np.pi, 80)
    leaf.shape(IRIS * 1.03 * np.column_stack([np.cos(a), np.sin(a)]), INK)
    inside = leaf.mask([IRIS * .96 * np.column_stack([np.cos(a), np.sin(a)])])
    ring = np.clip(r / IRIS, 0, 1)
    fire = cel(.92 - .70 * ring ** 1.6 + .30 * (leaf.noise(9) - .5), 6, .3)
    box, cover = inside
    x0, y0, x1, y1 = box
    leaf.lay(box, cover, np.where(fire[y0:y1, x0:x1, None] < .5, mix(deep, (deep + light) * .5, fire[y0:y1, x0:x1] * 2), mix((deep + light) * .5, light, fire[y0:y1, x0:x1] * 2 - 1)))
    for k in range(92):                                      # its rays
        t = k / 92 * 2 * np.pi + d.normal(0, .03)
        low, high = d.uniform(.22, .40), d.uniform(.62, .94)
        dark = d.random() < .55
        p = np.array([[np.cos(t) * IRIS * v, np.sin(t) * IRIS * v] for v in np.linspace(low, high, 4)]) + d.normal(0, .006, (4, 2))
        leaf.line(p, d.uniform(.010, .026), deep * .45 if dark else tuple(light * .55 + .45), d.uniform(.6, .95) if dark else d.uniform(.35, .8), taper=(.3, .3), within=inside)
    leaf.stroke(IRIS * 1.0 * np.column_stack([np.cos(a), np.sin(a)]), .050, INK)
    if glass:
        def bulb(way, wide=.215, high=.405, more=0.):
            t = np.linspace(-1, 1, 15)
            top = np.column_stack([wide * t, way * (high + .035 * (1 - t ** 2))])
            v = np.linspace(1, 0, 9)[1:-1]
            half = .020 + (wide - .020) * v ** .75
            edge = np.concatenate([top, np.column_stack([half, way * high * v]), np.column_stack([-half, way * high * v])[::-1]])
            return edge * (1 + more)
        for way in (1, -1):
            leaf.stroke(np.r_[bulb(way), bulb(way)[:2]], .050, tuple(pale), .95)
        for way in (1, -1):
            leaf.shape(bulb(way), INK)
        leaf.shape([(-.03, .05), (.03, .05), (.03, -.05), (-.03, -.05)], INK)
        # the sand: what is still to come above, what has been below
        sand = tuple(pale)
        leaf.shape([(-.105, .165), (-.04, .150), (.05, .172), (.112, .158), (.040, .052), (.008, .014), (-.008, .014), (-.044, .058)], sand)
        leaf.line([(0, .03), (.003, -.12), (0, -.27)], .014, sand, .95, taper=(.05, .05))
        leaf.shape([(-.185, -.402), (-.10, -.335), (-.02, -.262), (.03, -.285), (.10, -.345), (.186, -.400), (.10, -.430), (0, -.438), (-.10, -.430)], sand)
    else:
        leaf.shape([(0, .40), (.055, .22), (.075, 0), (.055, -.22), (0, -.40), (-.055, -.22), (-.075, 0), (-.055, .22)], INK)
    leaf.shape([(-.36, .30), (-.24, .44), (-.13, .46), (-.17, .36), (-.29, .22)], (1., 1., 1.), .92)
    leaf.shape([(.26, -.33), (.33, -.25), (.35, -.29), (.29, -.37)], tuple(pale), .7)
    return leaf


def ball(at, radius, name='eye', seed=0, glass=False, glow=.80, **iris):
    """An eyeball at a place, looking at the viewer; only its iris shines."""
    leaf = eye_paint(seed, glass, **iris)
    paint = leaf.paint(name)
    split = np.arcsin(IRIS * 1.0)
    out = Thing([])
    turn = np.linspace(0, 2 * np.pi, 33 if radius > .3 else 17)
    for part, angles, shine in (('iris', np.linspace(.002, split, 6), glow), ('white', np.linspace(split, np.pi * .72, 9 if radius > .3 else 6), .06)):
        p = np.stack([np.column_stack([np.sin(a) * np.cos(turn), np.sin(a) * np.sin(turn), np.full(len(turn), -np.cos(a))]) for a in angles])
        flat = np.stack([np.column_stack([np.cos(turn), np.sin(turn)]) * min(1., np.sin(min(a, np.pi / 2))) * .985 for a in angles])
        g = grid(p * radius + np.asarray(at, float), leaf.uv(flat[..., 0], flat[..., 1]), paint.glowing(shine), name)
        out += _side(g, away=np.asarray(at, float))
    return out


@functools.lru_cache(None)
def lid_paint(dead=False):
    """A lid. x: from one corner of the eye to the other; y: from its edge back over the eye."""
    leaf = Leaf(0, 0, 2.2, 1.6, per=260, seed=251, ground=MID)
    d = leaf.dice
    x, y = leaf.x, leaf.y
    tone = cel(.55 - .30 * y + .45 * (leaf.noise(3, 7) - .5) + .25 * (leaf.noise(14, 9) - .5) - .25 * np.abs(x - 1.1) ** 2, 6, .3)
    leaf.dots[:] = mix(DEEP, MID, np.clip(tone * 1.8, 0, 1))
    leaf.wash(np.clip(tone * 2. - 1., 0, 1), LIT)
    leaf.wash(np.clip((.10 - y) / .03, 0, 1), mix((.45, .16, .17), PALE, cel(.6 + .5 * (leaf.noise(10, 3) - .5), 4, .3)))
    for k, at in enumerate((.115, .21, .33, .47, .63, .82, 1.02, 1.25)):           # folds that follow the edge
        for a, b in ((0., d.uniform(.8, 1.2)), (d.uniform(1.25, 1.35), 2.2)) if k else ((0, 2.2),):
            t = np.linspace(a, b, 14)
            run = at + .028 * np.sin(t * 3 + k) + np.cumsum(d.normal(0, .005, 14))
            leaf.line(np.column_stack([t, run + .030]), d.uniform(.018, .034), LIT if k % 2 else PALE, .8, taper=(.12, .15))
            leaf.line(np.column_stack([t, run]), d.uniform(.022, .040), INK, .95, taper=(.05, .10), rough=.006)
    for _ in range(60):
        px, py = d.uniform(0, 2.2), d.uniform(.12, 1.5)
        leaf.wedge((px, py), (d.normal(0, .5), 1), d.uniform(.03, .11), d.uniform(.008, .018), colour=INK if d.random() < .65 else (1., .85, .80), much=.85)
    return _grey(leaf) if dead else leaf


def lids(at, radius, name, opened=34., low=26., lashes=(5, 4), seed=0, dead=False, thick=.085, wide=1.10, sink=0.,
         coat=None, skin_=None, ink=.011, dark=.50):
    """The two lids of an eye. They turn about the line through its corners, so that an angle opens and shuts them; `opened` and
    `low` say how far the upper and the lower one stand open here. coat, skin_: other paintings for them and for their lashes."""
    at = np.asarray(at, float)
    d = np.random.default_rng(400 + seed)
    out = Thing([])
    leaf = coat or lid_paint(dead)
    beta = np.linspace(-np.pi / 2 + .02, np.pi / 2 - .02, 27 if radius > .3 else 15)
    for upper in (True, False):
        way = 1 if upper else -1
        open_ = np.radians(opened if upper else low)
        gap = open_ * np.cos(beta) ** .55
        here = name + (' up' if upper else ' down')

        def on(alpha, r):
            """A point of the lid: alpha up from the front, over the top to the back."""
            return at + r * radius * np.stack([np.sin(beta), np.cos(beta) * np.sin(alpha) * way, -np.cos(beta) * np.cos(alpha)], -1)
        rows, v = [], []
        for t in np.linspace(0, 1, 9):
            alpha = gap + (np.radians(168) - gap) * t
            swell = wide + .030 * np.sin(t * 17 + 2 * beta) * (1 - t) - sink * t
            rows.append(on(alpha, swell[:, None] if np.ndim(swell) else swell))
            v.append(t)
        p = np.stack(rows)
        uv = leaf.uv(np.broadcast_to((beta / np.pi + .5) * 2.2, p.shape[:2]), np.broadcast_to(np.array(v)[:, None] * 1.5 + .04, p.shape[:2]))
        shell = _side(grid(p, uv, leaf.paint(here), here), away=at)
        inner = Thing([Mesh((m.points - at) * .955 + at, m.uv, None, m.faces[:, ::-1], m.paint.tinted(.30, .26, .30), here) for m in shell.meshes])
        rim_line = on(gap - .02, wide + .01)
        rim, _ = arm(rim_line, np.r_[.35, np.ones(len(beta) - 2), .35] * thick * radius, belly=(0, -way, -.4), name=here, seed=seed, cups=False, dead=dead, around=8, ink=ink * .73, coat=skin_)
        out += _shaded(shell, dark=dark) + inked(shell, ink, here + ' ink') + inner + rim
        for k in range(lashes[0 if upper else 1]):
            n = lashes[0 if upper else 1]
            b_ = ((k + .5) / n - .5) * 2.1 + d.normal(0, .06)
            g = np.interp(b_, beta, gap)
            root = at + (wide + .02) * radius * np.array([np.sin(b_), np.cos(b_) * np.sin(g + .10) * way, -np.cos(b_) * np.cos(g + .10)])
            out_ = np.array([np.sin(b_) * 1.1, way * (.75 + .35 * np.cos(b_)), -.55])
            out_ /= np.linalg.norm(out_)
            long = radius * d.uniform(.50, .85)
            bend = np.array([d.normal(0, .5), way * -.35, -.5])
            tip = [root - out_ * .06 * radius, root + out_ * long * .35, root + out_ * long * .72 + bend * long * .16, root + out_ * long * .95 + bend * long * .42]
            lash, _ = arm(tip, radius * .085, belly=(0, -way, -.5), name=here, seed=seed + k, cups=False, dead=dead, around=7, start=3.2, ink=ink * .64, coat=skin_)
            out += lash
    return out


@functools.lru_cache(None)
def hollow_paint():
    """What is behind the lids when the eye is gone."""
    leaf = Leaf(-1, -1, 1, 1, per=160, seed=261, ground=(.012, .010, .014))
    d = leaf.dice
    for _ in range(46):
        a = d.uniform(0, 2 * np.pi)
        far = np.array([np.cos(a), np.sin(a)])
        leaf.line([far, far * d.uniform(.72, .85) + d.normal(0, .04, 2), far * d.uniform(.45, .70) + d.normal(0, .06, 2)], d.uniform(.012, .045), (.30, .28, .30) if d.random() < .5 else (.12, .10, .13), .9, taper=(.02, .8))
    return leaf


def hollow(at, radius, name='hollow'):
    """An empty socket."""
    at = np.asarray(at, float)
    leaf = hollow_paint()
    turn = np.linspace(0, 2 * np.pi, 25)
    deep = np.array([(1., .55), (.92, .25), (.75, -.05), (.45, -.30), (.02, -.38)])
    p = np.stack([np.column_stack([r * np.cos(turn), r * np.sin(turn), np.full(25, -z)]) for r, z in deep]) * radius + at
    flat = np.stack([np.column_stack([np.cos(turn), np.sin(turn)]) * r * .98 for r, _ in deep])
    return _side(grid(p, leaf.uv(flat[..., 0], flat[..., 1]), leaf.paint(name), name), (0, 0, -1))
