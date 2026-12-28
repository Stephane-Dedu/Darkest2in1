"""The altar of the past: what stands in the last room of a quest for one of DD1's old bosses, drawn in DD1's manner. A table of black
stone, and behind it a tall pointed wall as over the high altar of a church. Its middle was walled up. Something has burst it open
from behind: a red eye looks out of the hole, its pupil an hourglass, and thin black arms feel their way round the stones. The arch
carries the hours of a clock; the chains that were to hold it all hang torn from the buttresses."""
import functools

import numpy as np

import flesh
import hewn
import masonry
from crafted import INK, Leaf, Own, _side, cel, grid, heap, inked, mix, relief
from things import Mesh, Paint, Thing

SHINE, SHINE_DEEP = (1., .26, .09), (.20, .004, .004)        # its light
STONE = np.array((.234, .198, .172))
FAINT = (.33, .030, .024)                                    # its light on the stone round the hole

# ---- the plan: x to the right, y up ----
SLAB_TOP = 1.46
FOOT, SPRING, POINT, HALF = SLAB_TOP, 2.36, 3.42, .84        # of the opening: its foot, where its arch begins, its point, half its width
RING = .23                                                   # how wide the stones of its frame are
EYE, EYE_WIDE = (.0, 2.35, .16), .54


def _arc(more=0., steps=11):
    """The right half of the pointed arch, `more` outside the opening, from its spring to its point."""
    w, rise = HALF, POINT - SPRING
    c = (rise * rise - w * w) / (2 * w)
    r = w + c + more
    a = np.linspace(0, np.arccos(c / r), steps)
    return np.column_stack([-c + r * np.cos(a), SPRING + r * np.sin(a)])


def _half(more=0.):
    """The right half of the opening from its foot to its point."""
    return np.concatenate([[(HALF + more, FOOT)], _arc(more)])


def _whole(half):
    """Left foot, round over the point, right foot."""
    p = np.asarray(half, float)
    return np.concatenate([p * [-1, 1], p[::-1][1:]])


def _mirror(p):
    return np.asarray(p, float) * [-1, 1]


GABLE = np.array([(1.18, 2.70), (.93, 3.12), (.66, 3.58), (.40, 3.98), (.15, 4.26)])       # its right slope
# hooks of stone along the slope: (how far up it, how large)
HOOKS = (.16, .155), (.42, .150), (.67, .135), (.90, .110)


TREFOIL = ((0, 3.945), .082), ((-.076, 3.822), .070), ((.076, 3.822), .070)


def _slope(t):
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(GABLE, axis=0), axis=1))]
    at = np.array([np.interp(t * run[-1], run, GABLE[:, k]) for k in (0, 1)])
    near = np.array([np.interp(min(1, t + .05) * run[-1], run, GABLE[:, k]) for k in (0, 1)])
    far = np.array([np.interp(max(0, t - .05) * run[-1], run, GABLE[:, k]) for k in (0, 1)])
    way = (near - far) / np.linalg.norm(near - far)
    return at, way, np.array([way[1], -way[0]])               # its place, up along it, outward


def _hook(t, size):
    """A crocket: a leaf of stone that curls outward and up."""
    at, way, out = _slope(t)
    plan = [(-.55, -.10), (-.30, .42), (.05, .86), (.50, 1.12), (.98, 1.06), (.80, .84), (.62, .62), (.66, .34), (.70, -.10)]
    return np.array([at + (way * a + out * b) * size for a, b in plan])


BUTTRESS = np.array([(1.02, FOOT), (1.42, FOOT), (1.42, 1.62), (1.36, 1.68), (1.36, 2.42), (1.46, 2.50), (1.46, 2.64), (.98, 2.64), (.98, 2.50), (1.06, 2.42), (1.06, 1.68), (1.02, 1.62)])
SPIRE = np.array([(1.06, 2.62), (1.40, 2.62), (1.37, 2.86), (1.425, 2.93), (1.34, 3.02), (1.32, 3.18), (1.365, 3.25), (1.28, 3.33), (1.235, 3.68), (1.215, 3.68), (1.18, 3.33), (1.10, 3.25), (1.14, 3.18),
                  (1.12, 3.02), (1.035, 2.93), (1.09, 2.86)])
STUMP = np.array([(1.06, 2.62), (1.40, 2.62), (1.37, 2.80), (1.30, 2.90), (1.24, 2.83), (1.17, 2.96), (1.10, 2.88)])
LILY = np.array([(.17, 4.20), (.09, 4.31), (.10, 4.36), (.19, 4.37), (.28, 4.44), (.31, 4.56), (.23, 4.53), (.14, 4.51), (.075, 4.54), (.06, 4.63), (.11, 4.69), (.05, 4.75), (.015, 4.98)])
FINIAL = np.concatenate([LILY, LILY[::-1] * [-1, 1]])        # what stands on its point


def _hole():
    """The break: what is left of the slab that walled the opening up stands round it, here a long shard, there nothing."""
    return np.array([(-.70, FOOT - .03), (-.72, 1.58), (-.80, 1.66), (-.81, 1.82), (-.47, 1.93), (-.73, 2.06), (-.80, 2.28), (-.77, 2.44), (-.49, 2.62), (-.69, 2.75), (-.60, 2.92), (-.36, 2.80),
                     (-.45, 3.06), (-.29, 3.21), (-.10, 2.93), (-.06, 3.27), (.10, 3.33), (.15, 3.02), (.33, 3.16), (.36, 2.86), (.62, 2.96), (.50, 2.68), (.71, 2.71), (.80, 2.50), (.79, 2.24),
                     (.52, 2.06), (.76, 2.00), (.80, 1.82), (.69, 1.74), (.74, 1.60), (.70, FOOT - .03)])


def _plate():
    """The whole wall behind the table, hooks and all."""
    right = [(1.30, FOOT - .04), (1.30, 2.60), (1.18, 2.70)]
    slope = [GABLE[0]]
    for t, size in HOOKS:
        slope += list(_hook(t, size))
    slope.append(GABLE[-1])
    half = np.array([*right, *slope[1:]])
    return np.concatenate([half, _mirror(half)[::-1]])


def _voussoirs():
    """The stones of the frame: (outline, its middle, which way is out) from the left foot over the point to the right foot."""
    inner, outer = _half(0.), _half(RING)
    def along(p, t):
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
        t = np.atleast_1d(t) * run[-1]
        return np.column_stack([np.interp(t, run, p[:, j]) for j in (0, 1)])
    cuts = [0, .165, .33, .50, .67, .845]
    out = []
    for a, b in zip(cuts, cuts[1:]):
        t = np.linspace(a + .006, b - .006, 6)
        low, high = along(inner, t), along(outer, t)
        middle = (along(inner, (a + b) / 2) + along(outer, (a + b) / 2))[0] / 2
        away = (along(outer, (a + b) / 2) - along(inner, (a + b) / 2))[0]
        out.append((np.concatenate([low, high[::-1]]), middle, away / np.linalg.norm(away)))
    t = np.linspace(.851, 1, 5)
    low, high = along(inner, t), along(outer, t)
    key = np.concatenate([_mirror(low), low[::-1][1:], high, _mirror(high)[::-1][1:]])
    left = [(_mirror(s), m * [-1, 1], o * [-1, 1]) for s, m, o in out]
    return left + [(key, np.array([0, (POINT + high[-1, 1]) / 2 - .02]), np.array([0, 1.]))] + out[::-1]


HOURS = 'VII VIII IX X XI XII I II III IV V'.split()


def _numeral(word, high):
    """A Roman number as a chisel cuts it: (strokes of points, width), its middle at 0."""
    out, x = [], 0.
    for c in word:
        wide = {'I': .0, 'V': .52, 'X': .56}[c] * high
        if c == 'I':
            out.append([(x, -high / 2), (x, high / 2)])
        elif c == 'V':
            out += [[(x, high / 2), (x + wide / 2, -high / 2)], [(x + wide / 2, -high / 2), (x + wide, high / 2)]]
        else:
            out += [[(x, high / 2), (x + wide, -high / 2)], [(x, -high / 2), (x + wide, high / 2)]]
        x += wide + .27 * high
    return [np.asarray(s, float) - [(x - .27 * high) / 2, 0] for s in out]


@functools.lru_cache(None)
def _signs():
    """The arch is the upper half of a clock: an hour on every stone of the frame. (points, width) of the chisel's strokes."""
    out = []
    for hour, (_, middle, away) in zip(HOURS, _voussoirs()):
        up = away * .8 + np.array([0, .45])
        up /= np.linalg.norm(up)
        across = np.array([up[1], -up[0]])
        size = .150 if len(hour) < 4 else .120
        for k, s in enumerate(_numeral(hour, size)):
            out.append((middle + s[:, :1] * across + s[:, 1:] * up, .026 if len(hour) < 4 else .021))
    return out


# ---- the paint ----

def _skull(leaf, foot, wide, tone, lean=0., jaw=True):
    """A skull that looks out of the dark: its foot, its width."""
    c, s = np.cos(lean), np.sin(lean)
    down = .44 if jaw else .22
    put = lambda p: ((np.asarray(p, float) + [0, down]) @ np.array([[c, s], [-s, c]])) * wide + foot  # noqa: E731
    ring = lambda p: put(masonry.curve([*p, p[0]], .06)[:-1])  # noqa: E731
    F = functools.partial(hewn.form, leaf, rough=.002, step=.03)
    if jaw:
        F(ring([(-.27, -.05), (.27, -.05), (.25, -.27), (.13, -.42), (-.13, -.42), (-.25, -.27)]), tone * .72, black=.040, light=.016, line=.012)
    F(ring([(0, .97), (-.27, .90), (-.45, .70), (-.50, .44), (-.44, .20), (-.31, .10), (-.27, -.14), (0, -.18), (.27, -.14), (.31, .10), (.44, .20), (.50, .44), (.45, .70), (.27, .90)]),
      tone, black=.075, light=.034, lit=1.45, line=.016)
    for side in (-1, 1):
        leaf.shape(ring([(side * .09, .30), (side * .16, .42), (side * .31, .44), (side * .38, .32), (side * .31, .17), (side * .16, .16)]), INK)
    leaf.shape(put([(0, .20), (-.075, .03), (-.02, .05), (.02, .05), (.075, .03)]), INK)
    for x in np.linspace(-.19, .19, 6):
        leaf.stroke(put([(x, -.15), (x * 1.02, -.02)]), .011, INK)
    leaf.stroke(put([(-.29, -.155), (0, -.185), (.29, -.155)]), .020, INK)
    leaf.line(put([(.12, .94), (.17, .76), (.10, .64), (.19, .54)]), .012, INK, 1., taper=(.05, .6))


def _glass(leaf, foot, high, tone):
    """An hourglass of iron; its sand is light (`altar`)."""
    put = lambda p: np.asarray(p, float) * high + foot  # noqa: E731
    F = hewn.form
    for side in (1, -1):
        F(leaf, put([(side * .30, .08), (side * .36, .08), (side * .36, .94), (side * .30, .94)][::side]), tone(1.9), black=.012, light=.010, line=.010, rough=.002)
    F(leaf, put([(-.27, .10), (.27, .10), (.24, .28), (.04, .50), (.24, .74), (.27, .92), (-.27, .92), (-.24, .74), (-.04, .50), (-.24, .28)]), (.085, .050, .048), black=.02, light=.014, lit=3.4, line=.014, rough=.002)
    for y0, y1 in ((-.02, .10), (.92, 1.04)):
        F(leaf, put([(-.44, y0), (.44, y0), (.42, y1), (-.42, y1)]), tone(2.0), black=.020, light=.016, line=.014, rough=.003)


@functools.lru_cache(None)
def front(broken=False):
    """Everything of stone, seen from the front, on one sheet."""
    leaf = Leaf(-2.2, -.12, 2.2, 5.06, per=290, seed=301, ground=INK)
    d = leaf.dice
    F = hewn.form
    tone = lambda by=1., much=.10: STONE * by * d.uniform(1 - much, 1 + much) + np.array([.010, .002, -.006]) * abs(d.normal(0, .8))  # noqa: E731
    # the wall: rough courses, darker than what stands before it
    y = FOOT - .06
    while y < 4.35:
        tall = d.uniform(.17, .25)
        x = -1.7 + d.uniform(0, .3)
        while x < 1.7:
            wide = d.uniform(.26, .52)
            F(leaf, [(x + .008, y + .008), (x + wide - .008, y + .008), (x + wide - .008, y + tall - .008), (x + .008, y + tall - .008)], tone(.78, .16), black=.060, light=.028, lit=1.7, line=.016)
            x += wide
        y += tall
    ring_in, ring_out = _whole(_half(0.)), _whole(_half(RING))
    for by in (.10, .06):                                    # the shadow of the frame on the wall
        hewn.cast(leaf, np.concatenate([ring_out, [(HALF + RING, FOOT - .1), (-HALF - RING, FOOT - .1)]]), by)
    # carved in the gable: three round openings, and a leaf at each side
    for at, r in TREFOIL:
        a = np.linspace(0, 2 * np.pi, 20)[:-1]
        F(leaf, np.column_stack([at[0] + 1.60 * r * np.cos(a), at[1] + 1.60 * r * np.sin(a)]), tone(1.1), black=.05, light=.035, line=.014, rough=.003)
    for at, r in TREFOIL:
        a = np.linspace(0, 2 * np.pi, 18)[:-1]
        leaf.shape(np.column_stack([at[0] + r * np.cos(a), at[1] + r * np.sin(a)]), INK)
    # the coping along both slopes, and its hooks
    for side in (1, -1):
        line = np.concatenate([[GABLE[0] + [.05, -.09]], GABLE, [(0, 4.42)]])
        cuts = np.linspace(0, 1, 6)
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
        at = lambda t: np.column_stack([np.interp(np.atleast_1d(t) * run[-1], run, line[:, j]) for j in (0, 1)])  # noqa: E731,B023
        hewn.cast(leaf, hewn.band(line, .165, 1) * [side, 1], .06)
        for a, b in zip(cuts, cuts[1:]):
            F(leaf, hewn.band(at(np.linspace(a + .008, b - .008, 5)), .150, 1) * [side, 1], tone(1.18), black=.050 if side < 0 else .085, light=.045, line=.018, rough=.004)
        for t, size in HOOKS:
            F(leaf, _hook(t, size) * [side, 1], tone(1.15), black=.045, light=.030, line=.018, rough=.003)
    # the frame of the opening
    for k, (stone, _, _) in enumerate(_voussoirs()):
        F(leaf, stone, tone(1.30, .12), black=.070, light=.040, line=.018, rough=.005)
    lip = _whole(_half(0.))
    leaf.stroke(lip, .055, INK)                               # the edge into the dark, with a little of its light on it
    leaf.stroke(_whole(_half(-.006))[4:-1], .020, FAINT, .9)
    # what is left of the slab in the opening
    hole = _hole()
    rest = np.concatenate([_whole(_half(-.030)), [(HALF, FOOT - .1), (-HALF, FOOT - .1)]])
    inside = leaf.mask([rest])
    F(leaf, rest, tone(1.02), black=.05, light=.018, lit=1.6, line=.014, holes=[hole], within=inside)
    leaf.shape(hole, INK)
    run = masonry.ragged(hole[1:-1], .05, .008, d, closed=False)            # its edge, lit from inside, most where the eye is near
    near = np.exp(-(((run - EYE[:2]) / [.95, .75]) ** 2).sum(1))
    leaf.stroke(run, .030 * near * (1 + d.normal(0, .25, len(run))) + .003, (.56, .060, .036), .95)
    for a, b in (((-.86, 2.80), (-1.30, 3.02)), ((.80, 2.62), (1.12, 2.30)), ((-.40, 3.36), (-.62, 3.62)), ((.84, 1.86), (1.10, 1.70))):       # it went through the frame as well
        a, b = np.array(a), np.array(b)
        hewn.crack(leaf, [a - (b - a) * .25, a, (a + b) / 2 + d.normal(0, .05, 2), b], .040, 6)
    # the buttresses, each with a narrow niche, and what stands on them
    for side in (1, -1):
        hewn.cast(leaf, BUTTRESS * [side, 1], .075)
        F(leaf, BUTTRESS * [side, 1], tone(1.22, .04), black=.105, light=.050, line=.026, rough=.006)
        niche = hewn.lancet(1.21 * side, 1.78, .155, .58)
        F(leaf, hewn.lancet(1.21 * side, 1.74, .225, .67), tone(1.42), black=.030, light=.030, line=.012, rough=.003)
        leaf.shape(niche, INK)
        for y, high in ((2.44, .055), (1.62, .045)):          # mouldings
            leaf.line([(side * .99, y), (side * 1.21, y - .004), (side * 1.45, y)], high * .5, INK, 1., taper=(.02, .02))
            leaf.line([(side * .99, y + high * .55), (side * 1.21, y + high * .5), (side * 1.45, y + high * .55)], high * .32, tone(2.2), .9, taper=(.05, .3) if side > 0 else (.3, .05))
        top = STUMP if side < 0 else SPIRE
        F(leaf, top * [side, 1], tone(1.18), black=.080, light=.035, line=.022, rough=.004)
        if side > 0:                                          # a spire has an edge in its middle: light left of it, dark right
            leaf.shape([(1.225, 2.64), (1.40, 2.64), (1.35, 2.86), (1.41, 2.93), (1.33, 3.02), (1.31, 3.18), (1.35, 3.25), (1.275, 3.33), (1.228, 3.66)], INK, .93)
    F(leaf, FINIAL, tone(1.25), black=.050, light=.032, line=.020, rough=.003)
    # the table: its block with three blind arches, and the slab
    block = [(-1.14, .46), (1.14, .46), (1.10, 1.26), (-1.12, 1.26)]
    F(leaf, block, tone(1.05, .02), black=.15, light=.05, line=.030)
    for x, wide in ((-.74, .50), (0, .60), (.74, .50)):
        F(leaf, hewn.lancet(x, .51, wide + .13, .70, .46), tone(1.36, .06), black=.050, light=.040, line=.018, rough=.004)
        F(leaf, hewn.lancet(x, .53, wide, .615, .46), (.030, .024, .028), black=.02, light=.01, lit=1., line=.020, rough=.004)
    _skull(leaf, (-.72, .545), .40, tone(2.0, .02), .05)
    _skull(leaf, (.76, .545), .41, tone(1.9, .02), -.10, jaw=False)
    _glass(leaf, (0, .55), .40, tone)
    leaf.shape([(-1.2, 1.13), (1.2, 1.13), (1.2, 1.30), (-1.2, 1.30)], INK, 1.)                  # the slab's shadow
    for x in np.arange(-1.12, 1.14, .045):
        leaf.wedge((x, 1.15), (d.normal(.35, .10), -1), d.uniform(.04, .13), d.uniform(.016, .034))
    slab = [(-1.42, 1.24), (1.44, 1.24), (1.42, SLAB_TOP), (-1.40, SLAB_TOP)]
    F(leaf, slab, tone(1.55, .02), black=.060, light=.050, lit=1.75, line=.026)
    for x in (-.62, .38, .96):
        hewn.crack(leaf, [(x, SLAB_TOP), (x + d.normal(0, .03), 1.36), (x + d.normal(0, .06), 1.25)], .022, 2)
    # the steps
    for low, high, y0, y1, joints, by in ((-2.06, 2.08, .0, .25, (-.95, .16, 1.2), 1.05), (-1.70, 1.68, .235, .48, (-.42, .80), 1.22)):
        edges = [low, *joints, high]
        for a, b in zip(edges, edges[1:]):
            F(leaf, [(a + .008, y0), (b - .008, y0), (b - .012, y1), (a + .012, y1)], tone(by, .08), black=.080, light=.048, line=.022)
    # old blood, over the slab and down between the arches
    for x, long, wide in ((-.42, .66, .062), (-.34, .42, .040), (-.50, .27, .034), (.30, .36, .050), (.22, .24, .034), (-.96, .30, .040)):
        hewn.run_down(leaf, x, SLAB_TOP - .012, long, wide)
    if broken:                                               # more gave way when he fell
        for p, wide in (([(.30, 4.10), (.12, 3.86), (.26, 3.62), (.10, 3.44)], .046), ([(-1.16, 1.40), (-1.02, 1.32), (-1.08, 1.24)], .040), ([(1.22, 2.60), (1.10, 2.20), (1.28, 1.84), (1.16, 1.50)], .044),
                        ([(-.10, SLAB_TOP), (-.02, 1.36), (-.12, 1.25)], .050), ([(.16, .48), (.28, .36), (.20, .24)], .040)):
            hewn.crack(leaf, p, wide, 7)
        _grey(leaf)
    return leaf


def _grey(leaf):
    """The life gone out of a painting: stone stays stone, everything red turns to old ash."""
    tone = leaf.dots @ np.array([.42, .42, .16], np.float32)
    leaf.dots[:] = leaf.dots * .28 + tone[..., None] * .72 * np.array([1.04, .92, .82], np.float32)


# ---- what is not stone ----

def _shine(leaf_points, z, strength=1., deeper=1.):
    """A flat shape that shines by itself: a fan round its middle."""
    p = np.asarray(leaf_points, float)
    q = np.concatenate([p, p.mean(0)[None]])
    n = len(p)
    faces = np.array([[n, k, (k + 1) % n] for k in range(n)])
    paint = Paint(Own(f'the altar shines {deeper}', np.full((16, 16, 3), np.asarray(SHINE) * (255, 215 * deeper, 200 * deeper), np.uint8))).glowing(strength)
    return _side(Thing([Mesh(np.column_stack([q, np.full(n + 1, z)]), np.full((n + 1, 2), .5), None, faces, paint, 'light')]), (0, 0, -1))


def _glow(points, wide, z, strength=1.):
    p = masonry.curve(points, .03)
    t = np.linspace(0, 1, len(p))
    ribbon = masonry.Wall.ribbon(None, p, wide * np.minimum(1, np.minimum(t, 1 - t) * 6 + .35))
    n = len(p)
    rows = np.stack([np.column_stack([ribbon[:n], np.full(n, z)]), np.column_stack([ribbon[n:][::-1], np.full(n, z)])])
    paint = Paint(Own('the altar shines', np.full((16, 16, 3), np.asarray(SHINE) * (255, 215, 200), np.uint8))).glowing(strength)
    return _side(grid(rows, np.full((2, n, 2), .5), paint, 'light'), (0, 0, -1))


@functools.lru_cache(None)
def hide(seed=0, dead=False):
    """The skin of its arms: black, and where the light catches it a dull wine red with torn edges. Laid out as flesh.skin."""
    leaf = Leaf(0, 0, flesh.AROUND, flesh.LONG, per=225, seed=331 + seed, ground=(.024, .012, .018))
    d = leaf.dice
    across = np.abs(leaf.x - .9)
    torn = hewn.streaks(leaf.x, leaf.y, np.array([1., .16]), .034, .1 + seed)
    fine = hewn.streaks(leaf.x, leaf.y, np.array([1., -.10]), .020, .6 + seed)
    long = leaf.noise(2.2, 1.1) - .5
    firm = lambda v: np.clip(v / .035 + .5, 0, 1)  # noqa: E731
    ridge = 1 - np.abs(across - .60 - .05 * long) / .27                        # 1 where it catches the light
    leaf.wash(firm(ridge - .30 + .75 * (torn - .5) + .35 * long), (.115, .034, .043))
    leaf.wash(firm(ridge - .66 + .55 * (fine - .5) + .30 * long), (.310, .092, .082))
    leaf.wash(firm(ridge - 1.00 + .42 * (torn - .5) + .25 * long), (.560, .255, .190))
    edge = .24 + .03 * long                                                  # its belly: paler, in folds
    leaf.wash(np.clip((edge - across) / .012, 0, 1), mix((.080, .028, .034), (.430, .230, .185), cel(.30 + .8 * (fine - .3) + .5 * (1 - across / .24) - .25, 4, .2)))
    for side in (-1, 1):
        t = np.arange(0, flesh.LONG + .1, .1)
        leaf.line(np.column_stack([.9 + side * (.245 + d.normal(0, .010, len(t))), t]), .050, INK, 1., taper=(.01, .01), rough=.006)
    s = 0.
    while s < flesh.LONG:                                                    # wrinkles round it
        s += d.uniform(.05, .16)
        for side in (-1, 1):
            if d.random() < .75:
                a, b = .9 + side * d.uniform(.26, .42), .9 + side * d.uniform(.62, .90)
                leaf.line([(a, s), ((a + b) / 2, s + d.uniform(.015, .045)), (b, s + d.normal(0, .02))], d.uniform(.012, .034), INK, 1., taper=(.5, .5))
    leaf.shade(.55 + .45 * np.clip(leaf.y / 1.2, 0, 1))                       # it comes out of the dark
    if dead:
        _grey(leaf)
    return leaf


@functools.lru_cache(None)
def lid_hide(dead=False):
    """A lid of the same skin. Laid out as flesh.lid_paint: y from its edge back over the eye."""
    leaf = Leaf(0, 0, 2.2, 1.6, per=260, seed=341, ground=(.030, .014, .020))
    d = leaf.dice
    x, y = leaf.x, leaf.y
    torn = hewn.streaks(x, y, np.array([.12, 1.]), .045, .3)
    firm = lambda v: np.clip(v / .03 + .5, 0, 1)  # noqa: E731
    for k, (at, wide) in enumerate(((.075, .060), (.26, .055), (.47, .060), (.72, .070), (1.02, .080))):       # folds that follow its edge
        run = at + .030 * np.sin(x * 2.8 + k * 1.7) + .02 * np.sin(x * 6.1 + k)
        near = 1 - np.abs(y - run) / wide
        leaf.wash(firm(near - .10 + 1.0 * (torn - .5)), (.130, .036, .043))
        leaf.wash(firm(near - .52 + .9 * (torn - .5)), (.340, .108, .090) if k else (.480, .175, .130))
        t = np.linspace(0, 2.2, 23)
        leaf.line(np.column_stack([t, np.interp(t, np.linspace(0, 2.2, 40), at + .030 * np.sin(np.linspace(0, 2.2, 40) * 2.8 + k * 1.7)) - wide * .85]), .030, INK, 1., taper=(.05, .05), rough=.006)
    for _ in range(46):
        px, py = d.uniform(0, 2.2), d.uniform(.03, 1.5)
        leaf.wedge((px, py), (d.normal(0, .3), 1), d.uniform(.06, .20), d.uniform(.014, .034))
    if dead:
        _grey(leaf)
    return leaf


@functools.lru_cache(None)
def dark(dead=False):
    """What is behind the hole: black, and a red smoke in it round the eye."""
    leaf = Leaf(-1.2, 1.2, 1.2, 3.7, per=180, seed=351, ground=(.012, .008, .012))
    d = leaf.dice
    far = np.hypot(leaf.x / 1.0, (leaf.y - EYE[1]) / 1.05)
    leaf.wash(cel(np.clip(1.12 - far + .55 * (leaf.noise(4) - .5), 0, 1), 5, .2) * .55, (.034, .030, .032) if dead else (.200, .014, .014))
    for _ in range(40):
        a, r = d.uniform(0, 2 * np.pi), d.uniform(.55, .95)
        p = [(r * np.cos(a + t) * (1 + .1 * t), EYE[1] + r * np.sin(a + t) * (1 + .1 * t)) for t in np.linspace(0, d.uniform(.4, 1.0), 6)]
        leaf.line(p, d.uniform(.02, .06), INK, .9, taper=(.4, .4))
    return leaf


@functools.lru_cache(None)
def flat_stone(dead=False):
    """The tops of the table and the steps, seen from above: pale, for the light comes from there."""
    leaf = Leaf(-2.2, -1.1, 2.2, .4, per=200, seed=361, ground=INK)
    d = leaf.dice
    for a, b in ((-2.2, -.9), (-.88, .25), (.27, 1.3), (1.32, 2.2)):
        hewn.form(leaf, [(a, -1.1), (b, -1.1), (b, .4), (a, .4)], STONE * 1.55 * d.uniform(.92, 1.08), black=.05, light=.05, lit=1.5, line=.020)
    for _ in range(26):
        hewn.crack(leaf, [(x := d.uniform(-2, 2), z := d.uniform(-1.1, .3)), (x + d.normal(0, .15), z + d.normal(0, .15)), (x + d.normal(0, .3), z + d.normal(0, .3))], .016, 1)
    for x, wide in ((-.42, .20), (.27, .15), (-.96, .06)):                    # what ran over it from the hole
        p = [(x * .6, .12), (x * .8, -.15), (x, -.45), (x, -.75)]
        leaf.line(p, wide + .03, INK, 1., taper=(.1, .01), rough=.02)
        leaf.line(p, wide, (.130, .012, .015), 1., taper=(.1, .01), rough=.02)
        leaf.line(np.array(p) - [.03, 0], wide * .16, (.34, .034, .030), .9, taper=(.2, .2), rough=.02)
    if dead:
        _grey(leaf)
    return leaf


def _ledge(x0, x1, y, z0, z1, broken, sink=.012):
    """A level top between two depths, a little hollow from use."""
    leaf = flat_stone(broken)
    x, z = np.meshgrid(np.linspace(x0, x1, 24), np.linspace(z0, z1, 7))
    dip = sink * np.sin(np.pi * (x - x0) / (x1 - x0)) * np.sin(np.pi * (z - z0) / (z1 - z0))
    return _side(grid(np.stack([x, y - dip, z], -1), leaf.uv(x, z), leaf.paint('stone from above'), 'top'), (0, 1, 0))


@functools.lru_cache(None)
def _iron(dead=False):
    leaf = Leaf(0, 0, 1, .5, per=200, seed=371, ground=(.050, .044, .044))
    torn = hewn.streaks(leaf.x, leaf.y, np.array([1., 0.]), .03)
    up = leaf.y / .5
    leaf.wash(np.clip((.30 - np.abs(up - .28) + .5 * (torn - .5)) / .04, 0, 1), (.185, .165, .155))
    leaf.wash(np.clip((.13 - np.abs(up - .28) + .3 * (torn - .5)) / .04, 0, 1), (.470, .425, .380))
    if dead:
        _grey(leaf)
    return leaf


def chain(points, link=.17, wide=.105, thick=.021, dead=False, seed=0):
    """A chain along a line in space: every link a ring of iron, turned a quarter against the one before."""
    path = flesh.line(points, .02)
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    d = np.random.default_rng(500 + seed)
    paint = _iron(dead).paint('iron')
    out = Thing([])
    a = np.linspace(0, 2 * np.pi, 13)
    pitch = link - 2 * thick * 1.3
    for k in range(int(run[-1] / pitch)):
        s = (k + .5) * pitch
        at = np.array([np.interp(s, run, path[:, j]) for j in range(3)])
        way = np.array([np.interp(min(run[-1], s + .05), run, path[:, j]) - np.interp(max(0, s - .05), run, path[:, j]) for j in range(3)])
        way /= np.linalg.norm(way)
        side = np.cross(way, (0, 0, 1.))
        side = side / max(np.linalg.norm(side), 1e-6) if np.linalg.norm(side) > .2 else np.array([1., 0, 0])
        turn = np.radians((90 if k % 2 else 0) + d.normal(0, 14))
        across = np.cos(turn) * side + np.sin(turn) * np.cross(way, side)
        ring = at + (link / 2 - thick) * np.cos(a)[:, None] * way + (wide / 2 - thick) * np.sign(np.sin(a))[:, None] * np.abs(np.sin(a))[:, None] ** .7 * across
        around = 6
        t = np.linspace(0, 2 * np.pi, around + 1)
        go = np.roll(ring[:-1], -1, 0) - np.roll(ring[:-1], 1, 0)
        go = np.r_[go, go[:1]]
        go /= np.linalg.norm(go, axis=1, keepdims=True)
        up = np.cross(go, np.cross(way, across))
        up /= np.linalg.norm(up, axis=1, keepdims=True)
        other = np.cross(go, up)
        p = ring[:, None] + thick * (np.cos(t)[None, :, None] * up[:, None] + np.sin(t)[None, :, None] * other[:, None])
        # painted by where it looks: light from above on the left
        look = p - ring[:, None]
        up_ = np.clip(.5 - .5 * (look @ np.array([-.55, .72, -.42])) / thick, .02, .98)
        uv = np.stack([np.broadcast_to((a / (2 * np.pi))[:, None], p.shape[:2]), up_], -1)
        one = grid(p, uv, paint, 'chain')
        flesh._outside(one, ring)
        out += one + inked(one, .012)
    return out


@functools.lru_cache(None)
def _candles(dead=False):
    """Five candles side by side on one sheet, each a unit wide field."""
    leaf = Leaf(0, 0, 5, 1.2, per=420, seed=381, ground=INK)
    d = leaf.dice
    for k in range(5):
        x = k * 1. + .5
        high = (.86, .60, .74, .50, .36)[k]
        body = [(x - .20, .0), (x + .20, .0), (x + .17, high * .5), (x + .16, high), (x + .05, high - .035), (x - .06, high + .02), (x - .17, high - .02), (x - .18, high * .4)]
        hewn.form(leaf, body, (.46, .355, .245), black=.13, light=.07, lit=1.75, line=.030)
        for _ in range(3):                                    # wax that ran down
            at, long = x + d.uniform(-.15, .10), d.uniform(.15, .45) * high
            leaf.stroke([(at, high - .02), (at + d.normal(0, .01), high - long)], [.060, .085], INK)
            leaf.stroke([(at - .004, high - .02), (at - .004, high - long + .012)], [.034, .056], (.62, .49, .35))
        puddle = [(x - .30, 0), (x + .32, 0), (x + .26, .07), (x + .12, .045), (x - .02, .085), (x - .20, .06)]
        hewn.form(leaf, puddle, (.40, .30, .205), black=.030, light=.020, lit=1.7, line=.022, rough=.004)
        leaf.stroke([(x, high - .02), (x + .012, high + .085)], .030, INK)
    if dead:
        _grey(leaf)
    return leaf


def candle(k, at, size, dead=False):
    """One of the five, standing at a place. Returns it and the foot of its flame."""
    leaf = _candles(dead)
    x, high = k + .5, (.86, .60, .74, .50, .36)[k]
    plan = [(x - .33, 0), (x + .35, 0), (x + .28, .09), (x + .21, .10), (x + .185, high * .5), (x + .175, high + .01), (x + .04, high + .01), (x + .035, high + .11), (x - .02, high + .11), (x - .02, high + .03),
            (x - .185, high + .01), (x - .20, high * .4), (x - .215, .10), (x - .30, .08)]
    body = relief(leaf, f'candle{k}', plan, .16, .12, step=.07, back=.5)
    body = body.at(-x, 0, 0).size(size)
    return body.at(*at), np.array(at, float) + [0.004 * size, (high + .045) * size, -.05 * size]


def flame(at, high, name, seed=0):
    """A small flame of its light: three tongues, one in the other."""
    d = np.random.default_rng(seed)
    lean = d.normal(0, .10)
    plan = np.array([(0, 0), (.20, .10), (.27, .26), (.21, .45), (.12, .62), (.08, .82), (.02, 1.0), (-.03, .80), (-.13, .60), (-.24, .42), (-.27, .24), (-.18, .08)])
    plan[:, 0] += lean * plan[:, 1] ** 1.5
    out = Thing([])
    for k, (size, tint) in enumerate(((1., (.86, .055, .030)), (.68, (1., .34, .10)), (.38, (1., .80, .48)))):
        p = plan * [high * size, high * size] + [0, high * .03]
        q = np.concatenate([p, [[0, high * size * .3]]])
        n = len(p)
        paint = Paint(Own(f'flame {k}', np.full((16, 16, 3), np.asarray(tint) * 255, np.uint8))).glowing(1.)
        out += _side(Thing([Mesh(np.column_stack([q, np.full(n + 1, -.010 * k)]) + at, np.full((n + 1, 2), .5), None, np.array([[n, i, (i + 1) % n] for i in range(n)]), paint, name)]), (0, 0, -1))
    return out


# ---- all of it ----

def _arms():
    """(points, thickness at each, where the belly looks, more), from the dark behind the hole outward."""
    c = flesh.curl
    back = (0, 0, 1)
    return [
        # over the table's left end and down before it
        ([(-.36, 1.95, .42), (-.60, 1.72, .06), (-.92, 1.66, -.34), (-1.17, 1.58, -.70), (-1.26, 1.26, -.92), (-1.16, .90, -.88), (-1.26, .66, -.98), (-1.56, .58, -1.08), *c((-1.82, .66, -1.10), (-.8, .5, 0), (.5, .8, 0), .15, 1.0, points=10)],
         [.19, .185, .175, .160, .138, .118, .100, .082, .064, .052, .042, .032, .022, .010], [back] * 3 + [(0, -.6, .8)] + [back] * 4 + [(.4, .9, .2)] * 6, dict(seed=1, roll=8), .30),
        # out to the right, over the buttress, and into the air
        ([(.40, 2.20, .42), (.72, 2.06, .02), (1.02, 2.10, -.32), (1.36, 2.24, -.40), (1.68, 2.20, -.26), (1.92, 2.46, -.16), (1.88, 2.82, -.12), *c((1.70, 3.10, -.12), (-.35, 1, 0), (-1, -.2, 0), .17, 1.05, points=10)],
         [.19, .180, .165, .145, .122, .102, .086, .070, .058, .047, .038, .029, .020, .009], [back] * 4 + [(-.5, .7, .5)] * 2 + [(-1, .1, -.2)] * 8, dict(seed=2, roll=7), .75),
        # up on the left, where it broke the spire off
        ([(-.34, 2.72, .42), (-.60, 2.90, .04), (-.94, 3.05, -.24), (-1.28, 3.00, -.26), (-1.58, 3.12, -.18), (-1.74, 3.44, -.14), *c((-1.70, 3.70, -.14), (.2, 1, 0), (1, .1, 0), .15, 1.1, points=10)],
         [.17, .162, .148, .128, .106, .088, .072, .060, .049, .039, .030, .021, .009], [back] * 3 + [(.3, -.8, .4)] * 2 + [(1, 0, -.1)] * 8, dict(seed=3, roll=6), .80),
        # up the gable to the finial
        ([(.12, 2.80, .42), (.20, 3.14, .02), (.30, 3.44, -.20), (.20, 3.74, -.26), (.05, 4.02, -.24), (.16, 4.26, -.22), (.15, 4.47, -.10), (-.05, 4.60, .10), (-.14, 4.72, -.08), (.02, 4.80, -.16)],
         [.125, .118, .106, .092, .078, .064, .050, .036, .022, .008], back, dict(seed=4, around=12), .12),
        # over the table's edge on the right
        ([(.34, 1.92, .42), (.52, 1.70, .02), (.60, 1.60, -.44), (.56, 1.52, -.74), (.47, 1.22, -.90), (.39, .96, -.80), (.42, .76, -.80), *c((.52, .62, -.84), (.8, -.6, 0), (.6, .8, 0), .09, .95, points=9)],
         [.135, .130, .122, .110, .095, .078, .060, .046, .036, .026, .017, .008], [back] * 2 + [(0, -.6, .8)] * 2 + [back] * 8, dict(seed=5, around=12, roll=7), .30),
        # a thin one that holds the left buttress
        ([(-.44, 2.30, .42), (-.74, 2.36, .02), (-1.02, 2.22, -.30), (-1.30, 2.16, -.36), (-1.52, 1.98, -.16), (-1.46, 1.74, -.24), (-1.28, 1.70, -.34)],
         [.095, .092, .084, .072, .056, .036, .010], back, dict(seed=6, around=11), .12),
        # and two out of the ground
        ([(1.80, -.20, .40), (2.20, .16, .10), (2.42, .62, -.22), (2.22, .98, -.44), (1.96, .84, -.60), *c((1.86, .66, -.66), (-.2, -1, 0), (1, -.1, 0), .10, .9, points=9)],
         [.20, .185, .155, .118, .084, .062, .048, .035, .022, .009], [(-1, .2, 0)] * 3 + [(0, -1, 0)] * 7, dict(seed=7, roll=5), .55),
        ([(-1.70, -.20, .55), (-2.14, .24, .42), (-2.36, .84, .30), (-2.10, 1.34, .16), (-2.22, 1.74, .06), *c((-2.12, 2.02, .04), (.3, 1, 0), (1, 0, 0), .13, 1.05, points=10)],
         [.21, .20, .165, .128, .098, .078, .063, .050, .038, .026, .010], [(1, .2, 0)] * 3 + [(1, -.3, -.1)] * 8, dict(seed=8, roll=5), .75),
    ]


def _feelers():
    """Thin ones between the eye and the stones."""
    d = np.random.default_rng(57)
    out = []
    for k, a in enumerate((-28, 28, 64, 118, 156, 205)):
        t = np.radians(a)
        way = np.array([np.cos(t), np.sin(t) * 1.05, 0])
        at = np.array([EYE[0], EYE[1], 0]) + way * EYE_WIDE
        bend = np.array([-way[1], way[0], 0]) * d.choice([-1, 1])
        p = [at * 1. + [0, 0, .30], at + way * .12 + [0, 0, -.02], at + way * .30 + bend * .04 + [0, 0, -.16], at + way * .46 + bend * .13 + [0, 0, -.18]]
        p += flesh.curl(p[-1], way * .7 + bend * .7, bend - way * .3, .055, .9, points=4)
        r = np.interp(np.linspace(0, 1, len(p)), [0, .4, 1], [1.1, 1., .12]) * d.uniform(.040, .056)
        out.append((p, list(r), (0, 0, 1), dict(seed=30 + k, around=9, roll=3), .5))
    return out


@functools.lru_cache(None)
def _pieces(dead=False):
    """Six broken stones on one sheet."""
    leaf = Leaf(0, 0, 6, 1, per=300, seed=391, ground=INK)
    d = leaf.dice
    plans = []
    for k in range(6):                                       # blocks with a corner or an end knocked off
        w, h = d.uniform(.62, .86), d.uniform(.30, .46)
        cut = d.uniform(.18, .42)
        p = np.array([(-w / 2, -h / 2), (w / 2 - cut * .5, -h / 2), (w / 2 - cut * .2, -h * .14), (w / 2 - cut * .6, h * .06), (w / 2 - cut * .3, h * .26), (w / 2 - cut * 1.1, h / 2), (-w / 2 + .07, h / 2),
                      (-w / 2 + .03, h * .30), (-w / 2, h * .22)]) + d.normal(0, .014, (9, 2))
        p = p * [d.choice([-1, 1]), 1]
        area = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
        p = (p if area > 0 else p[::-1]) + [k + .5, .5]
        plans.append(p)
        hewn.form(leaf, p, STONE * d.uniform(.95, 1.25), black=.10, light=.065, lit=1.8, line=.040, rough=.008)
        hewn.crack(leaf, [(k + .5 + d.uniform(-.2, .2), .5 + h / 2), (k + .5 + d.uniform(-.2, .2), .5), (k + .5 + d.uniform(-.2, .2), .5 - h * .3)], .030, 2)
    if dead:
        _grey(leaf)
    return leaf, plans


def _rubble(broken):
    """What fell when it broke through: stones of the wall on the steps and before them."""
    leaf, plans = _pieces(broken)
    out = Thing([])
    for k, at, size, turn in ((0, (.86, .25, -.92), .50, 4), (1, (-.30, .02, -1.24), .62, -5), (2, (1.60, .02, -1.18), .58, 7), (3, (-.42, .48, -.72), .34, 0), (4, (.42, .02, -1.32), .36, -5), (5, (-1.52, .02, -1.16), .52, 5),
                              (2, (.66, .48, -.70), .30, -8), (0, (-2.28, .02, -.80), .46, 0), (3, (-1.12, .02, -1.32), .30, 9)):
        p = plans[k]
        one = relief(leaf, f'rubble{k}', p, .20, .22, step=.12, back=.8)
        one = (one + inked(one, .026)).at(-(k + .5), -p[:, 1].min(), 0).size(size).lean(side=turn * 1.2, front=16)
        out += one.at(*at)
    return out


def _limp():
    """Arms that nothing holds up any more."""
    return [
        ([(-.36, 1.95, .42), (-.52, 1.72, .06), (-.66, 1.60, -.34), (-.78, 1.55, -.70), (-.83, 1.26, -.86), (-.80, .92, -.82), (-.84, .62, -.86), (-.92, .53, -.98), (-1.14, .50, -1.04)],
         [.19, .180, .165, .148, .124, .100, .076, .052, .014], dict(seed=1)),
        ([(.40, 2.10, .42), (.62, 1.94, .02), (.92, 1.98, -.24), (1.20, 1.96, -.38), (1.33, 1.66, -.42), (1.38, 1.52, -.62), (1.50, 1.20, -.76), (1.49, .86, -.74), (1.52, .62, -.78)],
         [.16, .150, .136, .120, .104, .086, .066, .044, .012], dict(seed=2, around=12)),
        ([(.18, 1.84, .42), (.24, 1.66, .02), (.30, 1.58, -.40), (.31, 1.52, -.74), (.27, 1.26, -.86), (.33, 1.00, -.80), (.29, .80, -.78)],
         [.115, .108, .098, .084, .066, .044, .010], dict(seed=3, around=11)),
        # and one that was torn off, on the steps
        ([(-1.86, .36, -.90), (-1.56, .37, -1.00), (-1.22, .34, -1.10), (-.92, .18, -1.22), (-.66, .10, -1.30), (-.40, .14, -1.36), (-.30, .10, -1.26)],
         [.118, .125, .112, .092, .070, .044, .010], dict(seed=4, around=12)),
    ]


LIMBS = []                                                   # what each moving part is (bake.py writes it down)


def _stone(broken):
    leaf = front(broken)
    ink = lambda t, wide: t + inked(t, wide)  # noqa: E731
    R = lambda name, plan, thick, round_, z, wide=.020, step=.06, **more: ink(relief(leaf, name, plan, thick, round_, step=step, back=.35, **more), wide).at(0, 0, z)  # noqa: E731
    out = R('step', [(-2.06, 0), (2.08, 0), (2.05, .25), (-2.03, .25)], .98, .05, 0) + R('step', [(-1.70, .235), (1.68, .235), (1.65, .48), (-1.67, .48)], .84, .05, 0)
    out += R('block', [(-1.14, .46), (1.14, .46), (1.10, 1.27), (-1.12, 1.27)], .58, .05, 0) + R('slab', [(-1.42, 1.24), (1.44, 1.24), (1.42, SLAB_TOP), (-1.40, SLAB_TOP)], .74, .04, 0)
    out += _ledge(-2.02, 2.04, .252, -.965, -.80, broken) + _ledge(-1.66, 1.64, .482, -.825, -.55, broken) + _ledge(-1.39, 1.41, SLAB_TOP + .003, -.72, .10, broken)
    out += R('wall', _plate(), .22, .03, .25, .026, holes=[_hole()])
    out += R('frame', np.concatenate([_whole(_half(RING)), _whole(_half(0.))[::-1]]), .13, .035, .05, .012, step=.05)
    for side in (1, -1):
        out += R('buttress', (BUTTRESS * [side, 1])[::side], .22, .05, .05, .024) + R('spire', ((SPIRE if side > 0 else STUMP) * [side, 1])[::side], .17, .06, .05, .024, step=.05)
    out += R('finial', FINIAL, .10, .05, .16, .024, step=.045)
    behind = dark(broken)
    edge = np.concatenate([[(-HALF - .10, .9)], _whole(_half(.10)), [(HALF + .10, .9)]])
    edge = np.concatenate([edge, [[0, 2.3]]])
    n = len(edge) - 1
    out += _side(Thing([Mesh(np.column_stack([edge, np.full(n + 1, .10)]), behind.uv(edge[:, 0], edge[:, 1]), None, np.array([[n, k, (k + 1) % n] for k in range(n)]), behind.paint('the dark'), 'dark')]), (0, 0, -1))
    return out


def altar(broken=False):
    """All of it. Broken: what is left when the old boss has fallen."""
    LIMBS.clear()
    out = (heap(4.7, .14, 2.0, seed=12, moss=0.).at(0, 0, -.05).tint(.62, .54, .48) + _stone(broken) + _rubble(broken)
           + chain([(1.38, 2.56, -.24), (1.50, 2.30, -.42), (1.60, 1.80, -.56), (1.66, 1.20, -.70), (1.62, .74, -.86), (1.50, .53, -.98), (1.20, .51, -1.00), (.86, .51, -.96)], dead=broken)
           + chain([(-1.42, 2.56, -.24), (-1.50, 2.30, -.34), (-1.51, 1.98, -.36), (-1.50, 1.74, -.36)], dead=broken, seed=1))
    grown = Thing([])
    for k, (which, at, size) in enumerate(((0, (1.24, SLAB_TOP, -.50), .46), (4, (1.02, SLAB_TOP, -.62), .42), (2, (.86, SLAB_TOP, -.44), .42), (1, (-1.00, .25, -.905), .44), (4, (-.77, .25, -.93), .40))):
        body, tip = candle(which, at, size, broken)
        out += body
        if not broken:
            fire = flame(tip, .20 * (1.1 if k in (0, 2) else .9), f'flame{k}', k)
            grown += fire
            LIMBS.append(dict(name=f'flame{k}', kind=5, at=tip, size=.2, sway=(.16, .30, .0, .52, .70)[k], phase=k * 1.7))       # sway: when it catches
    if broken:                                               # it has drawn back into the dark; what it left behind hangs limp
        for k, (points, thick, more) in enumerate(_limp()):
            out += flesh.arm(points, np.asarray(thick) * .86, belly=(0, 0, 1), name=f'arm{k}', cups=False, coat=hide(k % 2, True), dark=.30, ink=.018, **more)[0]
        return out
    for p, wide in _signs():
        out += _glow(p, wide, -.088)
    for part in ([(-.215, .66), (-.10, .63), (.02, .665), (.13, .64), (.215, .665), (.035, .50), (-.035, .50)], [(-.235, .125), (.235, .125), (.13, .20), (.03, .27), (-.03, .27), (-.14, .19)]):
        out += _shine(np.array(part) * .40 + [0, .55], -.588, .9)
    out += _glow(np.array([(0, .52), (.004, .40), (0, .25)]) * .40 + [0, .55], .014, -.588)
    for k, (points, thick, belly, more, sway) in enumerate(_arms() + _feelers()):
        coat = hide(k % 2)
        thick, n = np.asarray(thick, float) * (.86 if max(thick) > .15 else .95), more.get('roll', len(thick) - 1)
        thick = np.r_[thick[:n], np.interp(np.linspace(0, 1, len(points) - n), np.linspace(0, 1, len(thick) - n), thick[n:])]
        if np.ndim(belly) == 2:                               # a rolled tip turns its belly inward all along
            belly = [*belly[:len(points)], *[belly[-1]] * (len(points) - len(belly))]
        limb, (name, path) = flesh.arm(points, thick, belly=belly, name=f'arm{k}', cups=False, coat=coat, dark=.26, ink=.020 if max(thick) > .08 else .013, **more)
        grown += limb
        long = np.linalg.norm(np.diff(path[:, :3], axis=0), axis=1).sum()
        LIMBS.append(dict(name=name, kind=1, at=path[0, :3], path=path, size=long, sway=sway, phase=k * 2.399963))
    grown += flesh.ball(EYE, EYE_WIDE, 'eye0', seed=0, glass=True, light=SHINE, deep=SHINE_DEEP)
    grown += flesh.lids(EYE, EYE_WIDE, 'lid0', opened=31, low=24, lashes=(3, 2), coat=lid_hide(), skin_=hide(0), ink=.018, dark=.30)
    LIMBS.extend((dict(name='eye0', kind=2, at=np.array(EYE), size=EYE_WIDE, eye=0), dict(name='lid0 up', kind=3, at=np.array(EYE), size=31, eye=0), dict(name='lid0 down', kind=4, at=np.array(EYE), size=24, eye=0)))
    out = out + grown
    out.limbs = list(LIMBS)
    return out


if __name__ == '__main__':
    import sys
    import view
    t = altar()
    print(sum(len(m.faces) for m in t.meshes), 'triangles', [np.round(b, 2).tolist() for b in t.box])
    print(view.page(sys.argv[1] if len(sys.argv) > 1 else '/tmp/altar.png', 1, [('the altar', t)], width=960, height=960, ruler=False, floor=150, big=2, strict=True))
