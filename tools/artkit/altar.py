"""The altar of the past: what stands in the last room of a quest for one of DD1's old bosses. A block of black stone has come up
out of the ground, and through it what lies under everything: two great arms that bend over it, smaller ones that hold on to the
slab, and on top, in a crown of them, an eye whose pupil is an hourglass. Its sand is running as long as whoever it holds is still
to come; when he has fallen the eye is an empty socket, and the arms lie about it, grey."""
import functools

import numpy as np

import flesh
import masonry
from crafted import INK, Leaf, Own, _side, cel, grid, heap, inked, mix, relief
from things import Paint, Thing

SHINE, SHINE_DEEP = (1., .30, .10), (.20, .004, .004)      # its light, and the rim of its eyes
STONE = (.142, .122, .116)

STEPS = [(-1.52, 0), (1.55, 0), (1.50, .25), (-1.47, .25)], [(-1.22, .22), (1.20, .22), (1.17, .47), (-1.20, .47)]
BLOCK = [(-.90, .44), (.90, .44), (.84, 1.40), (-.85, 1.40)]
SLAB = [(-1.10, 1.36), (1.12, 1.36), (1.09, 1.58), (-1.08, 1.58)]
DIAL, DIAL_WIDE = np.array([0, .915]), .375


def _slanted(corners, d, much=.012):
    return np.asarray(corners, float) + d.normal(0, much, (len(corners), 2))


@functools.lru_cache(None)
def _signs():
    """What is cut into it, as strokes of a chisel: the dial, and signs along the slab."""
    d = np.random.default_rng(17)
    out = []
    a = np.linspace(0, 2 * np.pi, 72)
    for r, gap in ((1., (3.7, 4.1)), (.70, (.4, .75))):                      # two rings, each broken somewhere
        keep = (a < gap[0]) | (a > gap[1])
        ring = DIAL + DIAL_WIDE * r * np.column_stack([np.cos(a), np.sin(a)])
        run = np.split(np.arange(72), np.where(np.diff(keep.astype(int)) != 0)[0] + 1)
        out += [(ring[k], .026) for k in run if keep[k[0]] and len(k) > 2]
    for hour in range(12):                                                    # the hours, and what is left of them
        t = hour * np.pi / 6 + d.normal(0, .02)
        way = np.array([np.cos(t), np.sin(t)])
        out.append((DIAL + DIAL_WIDE * np.array([[.77], [.93]]) * way, .030))
        if hour in (1, 2, 4, 7, 8, 10, 11):
            across = np.array([-way[1], way[0]])
            out.append((np.array([DIAL + DIAL_WIDE * .85 * way - across * .055 - way * .03, DIAL + DIAL_WIDE * .85 * way + across * .055 + way * .03]), .020))
    for x in np.linspace(-.98, .98, 13):                                      # signs along the slab
        if abs(x) < .12:
            continue
        at = np.array([x + d.normal(0, .012), 1.472])
        knots = [np.array(p, float) for p in ((-1, -1), (0, -1.1), (1, -1), (-1, 0), (0, 0), (1, 0), (-1, 1), (0, 1.1), (1, 1))]
        order = d.permutation(9)
        for j in range(int(d.integers(2, 4))):
            out.append((at + np.array([knots[order[2 * j]], knots[order[2 * j + 1]]]) * [.046, .060], .015))
    return out


# The stone is torn from the slab down through the dial to the ground, and what has grown in there shows.
TEAR = [[(.40, 1.40), (.31, 1.31), (.35, 1.24), (.24, 1.17), (.20, 1.08)], [(-.17, .72), (-.25, .66), (-.22, .59), (-.34, .52), (-.33, .45), (-.42, .36), (-.40, .24)]]


def _torn(leaf, broken):
    d = np.random.default_rng(23)
    meat = ((.075, .070, .080), (.30, .29, .30)) if broken else ((.250, .040, .085), (.800, .270, .290))
    for k, way in enumerate(TEAR):
        p = masonry.curve(way, .02)
        t = np.linspace(0, 1, len(p))
        wide = .115 * np.minimum(1, np.minimum(t * 5 + .5, (1 - t) * 4 + .25)) * (1 + d.normal(0, .06, len(p)))
        leaf.stroke(p + [.012, -.010], wide + .034, (.42, .37, .34), .85)       # the lit broken edge
        leaf.stroke(p, wide + .022, INK)
        leaf.stroke(p, wide * .72, meat[0])
        leaf.stroke(p + [-.014, .006], wide * .30, meat[1], .95)
        for j in range(3, len(p) - 3, 3):                                       # fibres across it
            leaf.stroke([p[j] + [-wide[j] * .36, d.normal(0, .01)], p[j] + [0, .012], p[j] + [wide[j] * .36, d.normal(0, .01)]], .009, INK, .9)
    roots = [(.36, 1.27, -.2), (.22, 1.10, -.9), (-.24, .64, 2.6), (-.36, .50, 3.3), (-.40, .30, 2.9), (-.18, .70, -2.2), (.27, 1.18, .25), (.40, .93, .1), (-.40, .95, 3.0), (.10, .52, -1.2), (-.30, 1.24, 2.2)]
    for x, y, way in roots:                                                     # veins that creep over the stone
        todo = [(np.array([x, y]), way, d.uniform(.45, .80), .034)]
        while todo:
            at, way, long, wide = todo.pop()
            p = [at]
            while long > 0 and abs(p[-1][0]) < .84 and .05 < p[-1][1] < 1.36:
                way += d.normal(0, .34)
                step = d.uniform(.04, .08)
                p.append(p[-1] + step * np.array([np.cos(way), np.sin(way)]))
                long -= step
                if len(p) > 3 and d.random() < .16 and wide > .016:
                    todo.append((p[-1], way + d.choice([-1, 1]) * d.uniform(.6, 1.1), long * .7, wide * .62))
            if len(p) > 2:
                p = np.array(p)
                leaf.line(p + [.004, -.008], wide * 1.9, INK, .95, taper=(.05, .7))
                leaf.line(p, wide, meat[0] if wide < .02 else mix(meat[0], meat[1], .45), 1., taper=(.05, .7))
                leaf.line(p + [-.004, .006], wide * .32, meat[1], .9, taper=(.1, .75))


@functools.lru_cache(None)
def stone_paint(broken=False):
    leaf = Leaf(-1.75, -.12, 1.75, 1.75, per=300, seed=91, ground=STONE)
    d = leaf.dice
    x, y = leaf.x, leaf.y
    tone = cel(.36 - .12 * np.abs(x + .3) + .10 * (y - 1.2) + .46 * (leaf.noise(4, 5) - .5) + .30 * (leaf.noise(17, 13) - .5), 6, .3)
    leaf.dots[:] = mix((.042, .031, .030), (.345, .305, .285), tone)

    def piece(corners, tone_):
        """One stone laid over the ground: `Wall.stone` counts from its own corner."""
        c = _slanted(corners, d)
        leaf.stone(c, np.asarray(tone_), chipped=.8)
    for low, high, y0, y1, joints, t in ((-1.52, 1.55, .0, .25, (-.55, .62), 1.05), (-1.22, 1.20, .22, .47, (.18,), 1.25)):
        edges = [low, *joints, high]
        for a, b in zip(edges, edges[1:]):
            piece([(a + .01, y0), (b - .01, y0), (b - .012, y1), (a + .012, y1)], np.asarray(STONE) * t * d.uniform(.92, 1.10))
    piece(BLOCK, np.asarray(STONE) * 1.18)
    face = leaf.mask([np.asarray(BLOCK, float)])
    leaf.wash(.55 * np.clip(1.25 - 1.5 * np.hypot((x + .55) / 1.1, (y - 1.30) / .75), 0, 1) * (np.abs(x) < .86) * (y > .47) * (y < 1.38), (.315, .275, .255))
    leaf.wash(.60 * np.clip(1.5 * np.hypot((x + .55) / 1.5, (y - 1.30) / .95) - .75, 0, 1) * (np.abs(x) < .86) * (y > .47) * (y < 1.38), (.056, .042, .040))
    for _ in range(70):                                                      # the chisel went over it in rows
        px, py, long = d.uniform(-.82, .78), d.uniform(.50, 1.34), d.uniform(.03, .10)
        if np.hypot(px, py - DIAL[1]) > .44:
            leaf.line([(px, py), (px + long, py + long * .42)], d.uniform(.006, .012), INK if d.random() < .55 else (.48, .43, .40), .8, taper=(.2, .5), within=face)
    frame = [(-.795, .52), (.795, .52), (.755, 1.315), (-.765, 1.315)]        # a sunk border, and the damp under it
    for k in range(4):
        a, b = np.asarray(frame[k], float), np.asarray(frame[(k + 1) % 4], float)
        for u, v in ((.0, d.uniform(.38, .56)), (d.uniform(.60, .66), 1.)):
            leaf.line([a + (b - a) * u + [.004, -.011], a + (b - a) * (u + v) / 2 + [.004, -.011], a + (b - a) * v + [.004, -.011]], .022, (.45, .41, .38), .7, taper=(.04, .08))
            leaf.line([a + (b - a) * u, a + (b - a) * (u + v) / 2, a + (b - a) * v], .021, INK, .95, taper=(.04, .08))
    piece(SLAB, np.asarray(STONE) * 1.75)
    # what has run down over the slab: old wax below the candles, and older blood
    def run_down(sx, long, wide, colour, lit):
        n = max(3, int(long / .05))
        t = np.linspace(0, 1, n)
        p = np.column_stack([sx + np.cumsum(d.normal(0, .006, n)), 1.592 - long * t])
        w = wide * (1 - .45 * t) * (1 + d.normal(0, .10, n))
        leaf.stroke(p + [.007, -.012], w + .022, INK, .95)
        leaf.stroke(p, w, colour, .98)
        end = np.linspace(0, 2 * np.pi, 11)
        leaf.shape(p[-1] + np.column_stack([.62 * w[-1] * np.cos(end), .85 * w[-1] * np.sin(end)]) + [.005, -.010], INK, .95)
        leaf.shape(p[-1] + np.column_stack([.50 * w[-1] * np.cos(end), .72 * w[-1] * np.sin(end)]), colour)
        leaf.stroke(p[:-1] + [-w[:-1, None] * [.24, 0]][0], w[:-1] * .26, lit, .85)
    for sx in (-1.0, -.93, -.80, -.66, -.52, .60, .73, .81, .97):
        run_down(sx + d.normal(0, .015), d.uniform(.07, .34), d.uniform(.030, .062), (.43, .425, .365), (.66, .655, .57))
    for sx in (-.24, .05, .33):
        run_down(sx + d.normal(0, .03), d.uniform(.14, .40), d.uniform(.018, .030), (.150, .018, .026), (.33, .05, .055))
    _torn(leaf, broken)
    for p, wide in _signs():                                                    # the cuts: black, with a lit lower lip
        leaf.line(np.asarray(p) + [.004, -.012], wide * 1.55, (.44, .39, .36), .8, taper=(.06, .06), rough=.002)
        leaf.line(p, wide * 1.45, INK, 1., taper=(.06, .06), rough=.002)
    if broken:
        for start, long in (((-.30, 1.40), .95), ((.42, 1.38), .80), ((-.62, .47), .3), ((.05, 1.30), .55), ((.9, .47), .35)):
            leaf.crack(start, long, wide=.040)
    return leaf


def _glow(points, wide, z, strength=1.):
    """A stroke of light a little before a face: what shines out of the cuts. So thin it looks paler than the eyes: it is
    painted a shade deeper."""
    p = masonry.curve(points, .03)
    n = len(p)
    t = np.linspace(0, 1, n)
    ribbon = masonry.Wall.ribbon(None, p, wide * np.minimum(1, np.minimum(t, 1 - t) * 6 + .35))
    left, right = ribbon[:n], ribbon[n:][::-1]
    z = np.broadcast_to(z, n)
    points = np.stack([np.column_stack([left, z]), np.column_stack([right, z])])
    shine = Paint(Own('the altar shines', np.full((16, 16, 3), np.asarray(SHINE) * (255, 200, 190), np.uint8))).glowing(strength)
    return _side(grid(points, np.full((2, n, 2), .5), shine, 'light'), (0, 0, -1))


def _solid(name, corners, thick, round_, z, broken, holes=()):
    leaf = stone_paint(broken)
    body = relief(leaf, name, corners, thick, round_, step=.06, back=.35, holes=holes)
    return (body + inked(body.named(name), .013)).at(0, 0, z)


def _spilled(d):
    """The sand, grey now, over the slab and down its face."""
    leaf = Leaf(-.7, -.6, .7, .3, per=300, seed=97, ground=(.22, .21, .20))
    leaf.dots[:] = mix((.085, .078, .075), (.43, .41, .38), cel(.45 + .8 * (leaf.noise(16, 12) - .5), 5, .3))
    for _ in range(150):
        leaf.wedge((leaf.dice.uniform(-.7, .7), leaf.dice.uniform(-.6, .3)), (1, leaf.dice.normal(0, .4)), leaf.dice.uniform(.01, .03), .006, colour=INK, much=.6)
    n = 33
    x = np.linspace(-.66, .58, n)
    top = .13 * np.exp(-((x + .05) / .26) ** 2)
    long = np.interp(x, np.linspace(-.66, .58, 11), [0, .06, .30, .12, .52, .30, .62, .22, .40, .10, 0]) + np.abs(d.normal(0, .025, n))
    rows = np.stack([np.column_stack([x, 1.575 + top * .5, np.full(n, .10)]), np.column_stack([x, 1.58 + top, np.full(n, -.22)]),
                     np.column_stack([x, 1.592 + .25 * top, np.full(n, -.60)]), np.column_stack([x, 1.575 - .02 * long, np.full(n, -.690)]),
                     np.column_stack([x, 1.56 - np.minimum(long, .20), np.full(n, -.698)]), np.column_stack([x * .98, 1.55 - np.maximum(long * .72, .20), np.full(n, -.585)]),
                     np.column_stack([x * .97, 1.55 - np.maximum(long, .21), np.full(n, -.575)])])
    uv = leaf.uv(rows[..., 0], np.clip(rows[..., 1] - 1.6 + rows[..., 2] * .25 + .1, -.58, .28))
    keep = grid(rows, uv, leaf.paint('dead sand'), 'sand')
    m = keep.meshes[0]                                                       # where little came down, the slab's edge shows
    short = np.tile(long < .20, len(rows)) & (np.repeat(np.arange(len(rows)), n) >= 5)
    m.faces = m.faces[~short[m.faces].any(1)]
    return _side(keep, (0, .3, -1))


# ---- what has come up through it ----

EYE, EYE_WIDE = (.0, 2.36, -.20), .60                        # the great eye over the slab, and the one in the dial
SMALL, SMALL_WIDE = (.0, .915, -.60), .205


def _arms():
    """The living arms: (points, thickness at each, where the suckers look, more)."""
    c = flesh.curl
    return [
        # the two great ones, from behind the stone, bent over it: first one sees their backs, further up they turn their suckers to the front
        ([(1.02, -.22, .50), (1.56, .18, .46), (1.92, .86, .32), (1.80, 1.62, .18), (1.44, 2.22, .06), (1.60, 2.86, -.04), *c((1.52, 3.34, -.10), (-.28, 1, -.05), (-1, -.1, 0), .30, 1.05)],
         [.38, .37, .315, .25, .200, .158, .122, .106, .092, .078, .064, .050, .036, .022, .009],
         [(-1, .2, .5), (-1, .2, .45), (-1, .1, .2), (-.9, .1, -.35), (-.6, 0, -.8), (-.5, 0, -.85)] + [(-.4, .1, -.9)] * 9, dict(seed=1, roll=6)),
        ([(-1.05, -.22, .52), (-1.66, .16, .46), (-2.05, .86, .30), (-1.78, 1.62, .16), (-1.40, 2.26, .06), (-1.60, 2.94, -.02), (-1.46, 3.54, -.08), *c((-1.08, 3.92, -.12), (1, .55, 0), (.45, -1, 0), .28, 1.0)],
         [.40, .39, .33, .27, .215, .165, .125, .100, .088, .076, .064, .052, .040, .029, .018, .008],
         [(1, .2, .1), (1, .1, -.1), (.95, .1, -.35), (.95, .1, -.25), (.95, .2, .0), (.95, .2, .25), (.95, -.1, .1)] + [(.55, -.45, -.65)] * 9, dict(seed=2, roll=7)),
        # one that holds the slab from the right, one that lies before the steps
        ([(1.42, -.16, -.40), (1.40, .30, -.84), (1.20, .78, -.90), (1.25, 1.24, -.86), (1.08, 1.63, -.72), (.82, 1.72, -.62), (.60, 1.63, -.80), (.56, 1.43, -.84), (.64, 1.28, -.80)],
         [.20, .185, .165, .145, .122, .098, .072, .044, .012], [(-.2, 0, 1)] * 2 + [(-1, 0, .5)] * 2 + [(-.5, -1, .2)] * 5, dict(seed=3)),
        ([(-1.78, -.14, .10), (-1.86, .12, -.52), (-1.48, .20, -1.02), (-.94, .14, -1.20), (-.44, .16, -1.12), (-.08, .30, -1.10), *c((.10, .44, -1.12), (.9, .8, 0), (-.8, .9, 0), .16, 1.1, points=7)],
         [.21, .20, .175, .150, .124, .100, .080, .066, .054, .043, .032, .021, .009], [(1, .2, 0)] * 2 + [(.2, .5, .9)] * 2 + [(0, .9, -.5)] * 9, dict(seed=4, roll=6)),
        # and a thin one over the slab's left end
        ([(-.50, .70, .70), (-1.16, 1.36, .52), (-1.24, 1.74, -.08), (-1.02, 1.75, -.54), (-.88, 1.48, -.82), (-.93, 1.20, -.82), (-.80, 1.01, -.82), (-.66, 1.05, -.82)],
         [.12, .115, .105, .092, .076, .056, .034, .010], [(1, 0, 0)] * 2 + [(.3, -1, .2)] * 2 + [(0, 0, 1)] * 4, dict(seed=5, around=12)),
    ]


def _crown():
    """Those round the great eye: out of the slab, up behind the eye and outward from its rim."""
    x, y, z = EYE
    d = np.random.default_rng(41)
    out = []
    for k, (a, long, thick) in enumerate(((-32, .80, .135), (12, .95, .125), (46, .72, .115), (74, 1.02, .110), (108, .86, .115), (136, 1.05, .120), (168, .78, .125), (212, .92, .135))):
        t = np.radians(a)
        way = np.array([np.cos(t), np.sin(t), 0])
        foot = np.array([.40 * np.cos(t), 1.50, .12 + .10 * abs(np.sin(t))])
        rim = np.array([x, y, z + .16]) + way * EYE_WIDE * 1.06
        behind = (foot + rim) / 2 + [.10 * way[0], -.02, .20]
        over = rim + way * long * .42 + [0, 0, -.16]
        bend = np.array([-way[1], way[0], 0]) * d.choice([-1, 1])
        far = over + way * long * .34 + bend * long * .10 + [0, 0, -.12]
        tip = flesh.curl(far, way * .8 + bend * .6 + [0, 0, -.2], bend - way * .3, long * .15, 1.0, points=6)
        points = [tuple(foot), tuple(behind), tuple(rim), tuple(over), tuple(far), *tip]
        r = np.interp(np.linspace(0, 1, len(points)), [0, .3, 1], [1.25, 1., .06]) * thick
        out.append((points, list(r), tuple(-bend * .5 + np.array([0, 0, -.85])) if k % 3 != 1 else tuple(bend * .8 + np.array([0, 0, .55])), dict(seed=10 + k, around=12, roll=5)))
    return out


def _fallen():
    """The same arms when nothing holds them up any more."""
    limp = [
        ([(1.02, -.22, .50), (1.42, .46, .42), (1.62, 1.12, .22), (1.86, 1.42, -.06), (2.12, 1.12, -.32), (2.20, .50, -.56), (2.06, .13, -.86), (1.66, .09, -1.10), (1.20, .07, -1.22), (.90, .06, -1.12)],
         [.38, .35, .29, .23, .185, .15, .118, .086, .052, .014], (-.4, -.9, -.3), dict(seed=1)),
        ([(-1.05, -.22, .52), (-1.56, .50, .42), (-1.66, 1.30, .22), (-1.28, 1.86, -.02), (-.78, 1.86, -.42), (-.52, 1.50, -.86), (-.50, 1.00, -.92), (-.60, .54, -.98), (-.52, .30, -1.16), (-.30, .24, -1.24)],
         [.40, .36, .30, .235, .185, .145, .112, .080, .046, .012], [(.8, -.6, 0)] * 4 + [(.3, -.5, .8)] * 2 + [(.6, 0, .8)] * 4, dict(seed=2)),
        ([(1.42, -.16, -.40), (1.44, .16, -.74), (1.60, .16, -1.02), (1.96, .11, -1.10), (2.30, .08, -1.02), (2.52, .05, -.86)], [.20, .18, .15, .11, .066, .012], (0, -.6, -.6), dict(seed=3)),
        ([(-1.78, -.14, .10), (-1.86, .12, -.52), (-1.56, .15, -1.02), (-1.06, .11, -1.24), (-.52, .08, -1.30), (-.02, .06, -1.36), (.36, .04, -1.30)], [.21, .20, .17, .135, .098, .056, .012], (0, .7, -.6), dict(seed=4)),
        ([(-.50, .70, .70), (-1.16, 1.36, .52), (-1.26, 1.72, -.06), (-1.12, 1.68, -.60), (-1.08, 1.32, -.82), (-1.12, .94, -.86), (-1.06, .60, -.88)], [.12, .115, .105, .09, .07, .042, .010], (.3, -.6, .7), dict(seed=5, around=12)),
    ]
    d = np.random.default_rng(43)
    for k, x in enumerate((-.62, -.30, .10, .44, .70)):                         # what is left of the crown hangs over the slab
        side = np.sign(x) or 1
        limp.append(([(x * .5, 1.52, .10), (x * .85, 1.86 + .06 * k % .1, -.10), (x * 1.02, 1.74, -.52), (x * 1.06 + .05 * side, 1.40, -.80), (x * 1.04 + d.normal(0, .05), 1.12 - .10 * (k % 2), -.80),
                      (x * 1.02 + d.normal(0, .08), .92 - .16 * (k % 2), -.76)], [.13, .12, .10, .075, .045, .010], (0, -.4, .9), dict(seed=20 + k, around=10)))
    return limp


# How much each of the first arms sways: the two great ones freely, those that hold on to the stone or lie on the ground hardly.
SWAY = (1., 1., .16, .22, .20)
LIMBS = []                                                   # of the altar that lives: what each moving part is (bake.py writes it down)


def altar(broken=False):
    """All of it but the candles and the bones, which are DD2's."""
    stone = (heap(4.0, .20, 1.9, seed=12, moss=.05).at(0, 0, -.05) + heap(1.5, .30, .9, seed=13, moss=.05).at(1.35, 0, .28) + heap(1.6, .32, .9, seed=14, moss=.05).at(-1.45, 0, .28) + _solid('step', STEPS[0], .86, .07, 0, broken) + _solid('step', STEPS[1], .74, .06, 0, broken)
             + _solid('block', BLOCK, .56, .07, 0, broken) + _solid('slab', SLAB, .68, .05, 0, broken))
    if broken:
        dead = Thing([])
        for k, (points, thick, belly, more) in enumerate(_fallen()):
            dead += flesh.arm(points, thick, belly=belly, name=f'arm{k}', dead=True, **more)[0]
        sunk = flesh.hollow((0, 0, 0), EYE_WIDE) + flesh.lids((0, 0, 0), EYE_WIDE, 'lid0', opened=26, low=17, lashes=(4, 3), dead=True, sink=.10)
        dead += sunk.size(1.04, .80, .86).lean(side=-13, front=14).at(-.10, 2.00, -.20)
        dead += flesh.hollow(SMALL, SMALL_WIDE) + flesh.lids(SMALL, SMALL_WIDE, 'lid1', opened=15, low=9, lashes=(0, 0), seed=1, dead=True, thick=.13, sink=.35)
        return stone + dead + _spilled(np.random.default_rng(3))
    LIMBS.clear()
    for p, wide in _signs():
        stone += _glow(p, wide, (-.68 if np.asarray(p)[:, 1].min() > 1.38 else -.56) - .008)
    grown = Thing([])
    for k, (points, thick, belly, more) in enumerate(_arms() + _crown()):
        limb, (name, path) = flesh.arm(points, thick, belly=belly, name=f'arm{k}', **more)
        grown += limb
        long = np.linalg.norm(np.diff(path[:, :3], axis=0), axis=1).sum()
        LIMBS.append(dict(name=name, kind=1, at=path[0, :3], path=path, size=long, sway=SWAY[k] if k < len(SWAY) else .8, phase=k * 2.399963))
    for k, (at, wide, (high, low), more) in enumerate((
            (EYE, EYE_WIDE, (34, 26), {}), (SMALL, SMALL_WIDE, (30, 24), dict(lashes=(0, 0), seed=1, thick=.13, sink=.35)))):
        grown += flesh.ball(at, wide, f'eye{k}', seed=k, glass=k == 0, light=SHINE, deep=SHINE_DEEP) + flesh.lids(at, wide, f'lid{k}', opened=high, low=low, **more)
        at = np.array(at)
        LIMBS.extend((dict(name=f'eye{k}', kind=2, at=at, size=wide, eye=k), dict(name=f'lid{k} up', kind=3, at=at, size=high, eye=k),
                      dict(name=f'lid{k} down', kind=4, at=at, size=low, eye=k)))
    out = stone + grown
    out.limbs = list(LIMBS)
    return out
