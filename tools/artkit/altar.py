"""The altar of the past: what stands in the last room of a quest for one of DD1's old bosses. A block of black stone that has come
up out of the ground, a dial on its face whose hours are struck out, two horns of stone behind it, and on top a glass whose sand
does not run out. It shines by itself as long as whoever it holds is still to come; when he has fallen it is a broken stone."""
import functools

import numpy as np

import masonry
from crafted import (INK, Leaf, Own, _bone, _side, _tube, cel, grid, heap, inked, mix, relief)
from things import Mesh, Paint, Thing, lathe, tube

COLD = (.36, 1.0, .92)                         # its light
STONE = (.118, .124, .146)
GLASS = 1.56, 2.86                             # where the glass stands: from the slab to its upper ring

STEPS = [(-1.52, 0), (1.55, 0), (1.50, .25), (-1.47, .25)], [(-1.22, .22), (1.20, .22), (1.17, .47), (-1.20, .47)]
BLOCK = [(-.90, .44), (.90, .44), (.84, 1.40), (-.85, 1.40)]
SLAB = [(-1.10, 1.36), (1.12, 1.36), (1.09, 1.58), (-1.08, 1.58)]
DIAL, DIAL_WIDE = np.array([0, .915]), .375

# One horn, the right one: outward from behind the block, then in again to a point.
HORN = [(.98, .05), (1.46, .02), (1.62, .55), (1.78, 1.10), (1.83, 1.70), (1.74, 2.30), (1.52, 2.86), (1.16, 3.34), (.72, 3.62),
        (1.02, 3.22), (1.26, 2.74), (1.38, 2.22), (1.40, 1.66), (1.30, 1.12), (1.12, .58)]
HORN_LINE = [(1.42, .72), (1.53, 1.12), (1.60, 1.66), (1.555, 2.22), (1.40, 2.70), (1.14, 3.12)]


def _slanted(corners, d, much=.012):
    return np.asarray(corners, float) + d.normal(0, much, (len(corners), 2))


@functools.lru_cache(None)
def _signs():
    """What is cut into it, as strokes of a chisel: the dial and the row of signs on each horn."""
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
    lid = np.linspace(np.pi, 2 * np.pi, 12)                                   # in the middle a closed eye
    out.append((DIAL + np.column_stack([.165 * np.cos(lid), .02 + .085 * np.sin(lid)]), .030))
    for t in np.linspace(np.pi * 1.16, np.pi * 1.84, 5):
        out.append((DIAL + np.array([[.165 * np.cos(t), .02 + .085 * np.sin(t)], [.215 * np.cos(t), .01 + .150 * np.sin(t)]]), .020))
    line = masonry.curve(HORN_LINE, .02)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    for side in (1, -1):
        for k, s in enumerate(np.linspace(.03, .93, 7)):
            at = np.array([np.interp(s * run[-1], run, line[:, 0]), np.interp(s * run[-1], run, line[:, 1])])
            way = np.array([np.interp(s * run[-1] + .05, run, line[:, 0]), np.interp(s * run[-1] + .05, run, line[:, 1])]) - at
            way /= np.linalg.norm(way)
            across = np.array([way[1], -way[0]])
            big = .098 * (1 - .52 * s)
            knots = [np.array(p, float) for p in ((-1, -1), (0, -1.1), (1, -1), (-1, 0), (0, 0), (1, 0), (-1, 1), (0, 1.1), (1, 1))]
            order = d.permutation(9)
            for j in range(int(d.integers(2, 4))):
                p = np.array([knots[order[2 * j]], knots[order[2 * j + 1]] * [1, 1]])
                p = at + big * (p[:, :1] * across + p[:, 1:] * way * 1.15)
                out.append((p * [side, 1], .019 * (1 - .35 * s) + .003))
    return out


@functools.lru_cache(None)
def stone_paint(broken=False):
    leaf = Leaf(-2.05, -.12, 2.05, 3.78, per=300, seed=91, ground=STONE)
    d = leaf.dice
    x, y = leaf.x, leaf.y
    tone = cel(.36 - .12 * np.abs(x + .3) + .10 * (y - 1.2) + .46 * (leaf.noise(4, 5) - .5) + .30 * (leaf.noise(17, 13) - .5), 6, .3)
    leaf.dots[:] = mix((.030, .031, .042), (.285, .305, .345), tone)

    def piece(corners, tone_):
        """One stone laid over the ground: `Wall.stone` counts from its own corner."""
        c = _slanted(corners, d)
        leaf.stone(c, np.asarray(tone_), chipped=.8)
    for side in (1, -1):                                                     # the horns: long marks that run with them
        outline = masonry.ragged(masonry.curve(HORN + HORN[:1], .03), .05, .006, d) * [side, 1]
        inside = leaf.mask([outline])
        line = masonry.curve(HORN_LINE, .02) * [side, 1]
        for _ in range(54):
            k = d.integers(0, len(line) - 30)
            off = d.uniform(-.20, .20)
            part = line[k:k + d.integers(12, 30)] + [off, 0]
            light = .5 - 1.5 * off * side + d.normal(0, .25)
            leaf.line(part, d.uniform(.02, .06), np.clip(np.asarray(STONE) * (1.1 + 1.3 * light), .01, 1), d.uniform(.3, .7), taper=(.3, .4), within=inside)
        for _ in range(16):
            k = d.integers(4, len(line) - 4)
            off = d.uniform(-.20, .20)
            leaf.crack(line[k] + [off, 0], d.uniform(.08, .30), wide=d.uniform(.008, .016), within=inside)
        for _ in range(30):                                                  # chipped edges
            p = outline[d.integers(0, len(outline))]
            into = line[np.linalg.norm(line - p, axis=1).argmin()] - p
            into /= max(np.linalg.norm(into), 1e-6)
            along = np.array([-into[1], into[0]])
            w, long = d.uniform(.04, .11), d.uniform(.04, .10)
            chip = masonry.ragged([p - along * w, p + along * w, p + into * long + along * w * .3, p + into * long * .8 - along * w * .4], .03, .004, d)
            leaf.shape(chip, mix((.05, .05, .065), (.46, .49, .53), d.uniform(.2, 1.)), .85, within=inside)
            leaf.stroke(np.r_[chip, chip[:2]], .008, INK, .9, within=inside)
        leaf.stroke(np.r_[outline, outline[:2]], .040)
    for low, high, y0, y1, joints, t in ((-1.52, 1.55, .0, .25, (-.55, .62), 1.05), (-1.22, 1.20, .22, .47, (.18,), 1.25)):
        edges = [low, *joints, high]
        for a, b in zip(edges, edges[1:]):
            piece([(a + .01, y0), (b - .01, y0), (b - .012, y1), (a + .012, y1)], np.asarray(STONE) * t * d.uniform(.92, 1.10))
    piece(BLOCK, np.asarray(STONE) * 1.18)
    face = leaf.mask([np.asarray(BLOCK, float)])
    leaf.wash(.55 * np.clip(1.25 - 1.5 * np.hypot((x + .55) / 1.1, (y - 1.30) / .75), 0, 1) * (np.abs(x) < .86) * (y > .47) * (y < 1.38), (.255, .275, .315))
    leaf.wash(.60 * np.clip(1.5 * np.hypot((x + .55) / 1.5, (y - 1.30) / .95) - .75, 0, 1) * (np.abs(x) < .86) * (y > .47) * (y < 1.38), (.040, .042, .056))
    for _ in range(70):                                                      # the chisel went over it in rows
        px, py, long = d.uniform(-.82, .78), d.uniform(.50, 1.34), d.uniform(.03, .10)
        if np.hypot(px, py - DIAL[1]) > .44:
            leaf.line([(px, py), (px + long, py + long * .42)], d.uniform(.006, .012), INK if d.random() < .55 else (.40, .43, .48), .8, taper=(.2, .5), within=face)
    frame = [(-.795, .52), (.795, .52), (.755, 1.315), (-.765, 1.315)]        # a sunk border, and the damp under it
    for k in range(4):
        a, b = np.asarray(frame[k], float), np.asarray(frame[(k + 1) % 4], float)
        for u, v in ((.0, d.uniform(.38, .56)), (d.uniform(.60, .66), 1.)):
            leaf.line([a + (b - a) * u + [.004, -.011], a + (b - a) * (u + v) / 2 + [.004, -.011], a + (b - a) * v + [.004, -.011]], .022, (.38, .41, .45), .7, taper=(.04, .08))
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
    signs = _signs()
    for p, wide in signs:                                                    # the cuts: black, with a lit lower lip
        leaf.line(np.asarray(p) + [.004, -.012], wide * 1.55, (.36, .39, .42), .8, taper=(.06, .06), rough=.002)
        leaf.line(p, wide * 1.45, INK, 1., taper=(.06, .06), rough=.002)
    if broken:
        for start, long in (((-.30, 1.40), .95), ((.42, 1.38), .80), ((-.62, .47), .3), ((.05, 1.30), .55), ((.9, .47), .35)):
            leaf.crack(start, long, wide=.040)
        for side in (1, -1):
            for _ in range(5):
                k = np.asarray(HORN_LINE[d.integers(0, 5)]) * [side, 1]
                leaf.crack(k + d.normal(0, .06, 2), d.uniform(.25, .55), wide=.028)
    return leaf


def _glow(points, wide, z, colour=COLD, strength=1.):
    """A stroke of light a little before a face: what shines out of the cuts."""
    p = masonry.curve(points, .03)
    n = len(p)
    t = np.linspace(0, 1, n)
    ribbon = masonry.Wall.ribbon(None, p, wide * np.minimum(1, np.minimum(t, 1 - t) * 6 + .35))
    left, right = ribbon[:n], ribbon[n:][::-1]
    z = np.broadcast_to(z, n)
    points = np.stack([np.column_stack([left, z]), np.column_stack([right, z])])
    shine = Paint(Own('the altar shines', np.full((16, 16, 3), np.asarray(colour) * 255, np.uint8))).glowing(strength)
    return _side(grid(points, np.full((2, n, 2), .5), shine, 'light'), (0, 0, -1))


def _solid(name, corners, thick, round_, z, broken, holes=()):
    leaf = stone_paint(broken)
    body = relief(leaf, name, corners, thick, round_, step=.06, back=.35, holes=holes)
    return (body + inked(body.named(name), .013)).at(0, 0, z)


def horn(side, broken=False, at=.42):
    outline = masonry.ragged(masonry.curve(HORN + HORN[:1], .03), .06, .006, np.random.default_rng(91))
    if not broken:
        return _solid('horn', outline * [side, 1], .19, .09, at, False)
    # snapped off half way up; the rest lies before it
    where = 2.02 + .42 * (outline[:, 0] - 1.6)
    k = np.where(np.diff((outline[:, 1] < where).astype(int)) != 0)[0]
    first, last = k[0], k[1]
    tear = np.array([outline[first], [1.70, 2.17], [1.665, 2.02], [1.60, 2.13], [1.545, 1.96], [1.47, 2.06], outline[last + 1]])
    stump = np.concatenate([outline[:first], tear, outline[last + 1:]])
    tip = np.concatenate([tear[::-1] + [0, .02], outline[first + 1:last]])
    lying = _solid('horn', tip * [side, 1], .17, .08, 0, True).at(-1.45 * side, -2.6, 0).turn(10 * side).lean(side=112 * side)
    return _solid('horn', stump * [side, 1], .19, .09, at, True) + lying.grounded().at(1.30 * side, .02, -1.02)


@functools.lru_cache(None)
def glass_paint(broken=False):
    """The glass, unrolled: u once round it, its front in the middle; v from the lower ring to the upper one."""
    leaf = Leaf(0, 0, 1.7, 1.12, per=420, seed=93, ground=(.030, .046, .058))
    d = leaf.dice
    x, y = leaf.x, leaf.y
    leaf.dots[:] = mix((.016, .024, .034), (.075, .115, .135), cel(.35 + .5 * leaf.noise(5, 4), 4, .3))
    if not broken:
        # the sand: a heap below that glows, a thread, and what is still to come above
        heap_ = .30 + .07 * np.cos((x - .85) * 7.5) + .012 * np.sin(x * 31)
        below = np.clip((heap_ - y) * 90, 0, 1)
        above = np.clip((.80 + .03 * np.cos((x - .85) * 6) - y) * 90, 0, 1) * np.clip((y - .59) * 90, 0, 1)
        grain = cel(np.clip(.42 + .55 * (1 - np.abs(x - .80) * 1.5) + .34 * (leaf.noise(34, 24) - .5), 0, 1), 5, .3)
        sand = mix((.05, .30, .32), (.62, 1., .95), grain)
        leaf.wash(below, sand)
        leaf.wash(above, sand)
        leaf.line([(.85, .60), (.853, .45), (.85, .33)], .022, (.75, 1., .97), 1., taper=(.05, .05))
        t = np.linspace(.02, 1.68, 40)
        leaf.stroke(np.column_stack([t, .30 + .07 * np.cos((t - .85) * 7.5) + .012 * np.sin(t * 31)]), .012)
        leaf.stroke(np.column_stack([t, .80 + .03 * np.cos((t - .85) * 6)]), .012)
        for _ in range(26):                                                  # sparks that will not settle
            px, py, s = d.uniform(.45, 1.25), d.uniform(.36, .56), d.uniform(.004, .009)
            leaf.shape([(px - s, py), (px, py + s), (px + s, py), (px, py - s)], (.7, 1., .96), .9)
    for px, wide, much in ((.63, .040, .75), (.70, .012, .6), (1.10, .016, .45)):      # what the glass gives back
        for low, high in ((.12, .44), (.68, 1.0)):
            leaf.line([(px, low), (px - .012, (low + high) / 2), (px, high)], wide, (.72, .86, .88), much, taper=(.3, .3))
    return leaf


BULBS = [(.10, 0), (.205, .035), (.275, .12), (.295, .22), (.265, .33), (.185, .43), (.085, .50), (.036, .555), (.036, .575), (.085, .63),
         (.185, .70), (.265, .80), (.295, .91), (.275, 1.01), (.205, 1.085), (.10, 1.12)]


@functools.lru_cache(None)
def iron_paint():
    leaf = Leaf(0, 0, 1.2, .3, per=360, seed=95, ground=(.10, .085, .07))
    d = leaf.dice
    leaf.dots[:] = mix((.030, .026, .026), (.36, .30, .22), cel(.15 + 2.5 * leaf.y + .35 * (leaf.noise(14, 3) - .5), 5, .25))
    for _ in range(40):
        leaf.wedge((d.uniform(0, 1.2), d.uniform(0, .3)), (d.normal(0, .3), 1), d.uniform(.03, .10), d.uniform(.005, .012), colour=INK if d.random() < .7 else (.55, .47, .34), much=.8)
    for y in (.02, .15, .28):
        leaf.stroke([(0, y), (.4, y), (.8, y), (1.2, y)], .012)
    return leaf


def _ring(y, wide=.40, high=.10):
    paint = iron_paint().paint('iron')
    r = lathe([(0, 0), (wide * .93, 0), (wide, high * .25), (wide, high * .75), (wide * .90, high), (0, high)], paint, 28, u=(0, 1), v=(0, 1)).at(0, y, 0)
    return r


def glass(broken=False):
    low, high = GLASS
    out = _ring(low) + (_ring(high - .10) if not broken else Thing([]))
    body = glass_paint(broken)
    if not broken:
        bulb = lathe([(r, y) for r, y in BULBS], body.paint('the glass'), 32).at(0, low + .10, 0)
        for m in bulb.meshes:
            m.paint = m.paint.glowing(.62)
        out += bulb
    else:                                                                    # what is left of the lower half: a jagged cup
        d = np.random.default_rng(7)
        profile = np.array(BULBS[:5])
        a = np.linspace(0, 2 * np.pi, 33) + np.pi / 2
        edge = np.interp(np.arange(33) % 32, np.arange(0, 33, 2), np.r_[(e := d.uniform(.45, 1.0, 16)), e[:1]]) + .10 * (np.arange(33) % 2)
        rows = []
        for r, y in profile:
            rows.append(np.column_stack([r * np.cos(a), np.minimum(y, edge * .30), r * np.sin(a)]))
        p = np.stack(rows)
        uv = np.stack([np.repeat(np.linspace(0, 1, 33)[None], 5, 0), np.repeat(profile[:, 1:] / 1.12, 33, 1)], -1)
        cup = grid(p, uv, body.paint('broken glass'), 'glass').at(0, low + .10, 0)
        out += _side(cup, away=np.array([0, low + .25, 0])) + Thing([Mesh(m.points * [.97, 1, .97], m.uv, None, m.faces[:, ::-1], m.paint.tinted(.6, .6, .6), 'glass') for m in cup.meshes])
    # four bones hold the rings apart
    for k, t in enumerate(np.deg2rad([-128, -52, 38, 142])):
        foot, head = np.array([.345 * np.cos(t), low + .09, .345 * np.sin(t)]), np.array([.345 * np.cos(t + .42), high - .09, .345 * np.sin(t + .42)])
        if broken:
            if k in (1, 2):
                continue
            head = foot + (head - foot) * (.62 if k == 0 else .34) + [.05 * (1 if k else -1), 0, 0]
        out += _bone(foot, head, .036, ends=1.6)
    return out + inked(out, .011)


def _spilled(d):
    """The sand, grey now, over the slab and down its face."""
    leaf = Leaf(-.7, -.6, .7, .3, per=300, seed=97, ground=(.21, .22, .22))
    leaf.dots[:] = mix((.075, .080, .085), (.40, .42, .41), cel(.45 + .8 * (leaf.noise(16, 12) - .5), 5, .3))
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


def altar(broken=False):
    """All of it but the candles and the bones, which are DD2's."""
    a = (heap(4.0, .20, 1.9, seed=12, moss=.05).at(0, 0, -.05) + horn(1, broken) + horn(-1, False if broken else broken)
         + _solid('step', STEPS[0], .86, .07, 0, broken) + _solid('step', STEPS[1], .74, .06, 0, broken) + _solid('block', BLOCK, .56, .07, 0, broken)
         + _solid('slab', SLAB, .68, .05, 0, broken) + glass(broken).at(0, 0, -.12))
    if broken:
        return a + _spilled(np.random.default_rng(3))
    for p, wide in _signs():
        side = abs(np.asarray(p)[:, 0]).min() > 1.0
        a += _glow(p, wide, (.42 - .19 if side else -.56) - .008)
    return a
