"""Stone the way DD1's painters ink it: few flat tones, a black that eats into every form from the side that looks away from the
light, a hard light along the other, heavy outlines, and shadows that fall as black shapes. For what we build ourselves."""
import functools

import cv2
import numpy as np

import masonry
from crafted import INK

LIGHT = np.array([-.62, .78])                                # where the light comes from: above, on the left


@functools.lru_cache(None)
def _torn(side=2048):
    """Long streaks of noise: the edge of a black that a dry brush has laid."""
    d = np.random.default_rng(77)
    fine = cv2.resize(d.random((256, 40)).astype(np.float32), (side, side), interpolation=cv2.INTER_CUBIC)
    broad = cv2.resize(d.random((60, 14)).astype(np.float32), (side, side), interpolation=cv2.INTER_CUBIC)
    out = .55 * fine + .45 * broad
    return np.clip((out - .5) * 1.35 + .5, 0, 1)


def streaks(x, y, way, wide=.022, shift=0.):
    """From 0 to 1, in strokes that run along `way`, each about this wide."""
    tile = _torn()
    dot = wide / 8                                            # a streak is eight dots of the tile across
    c, s = way / np.linalg.norm(way)
    u, v = (x * c + y * s) / dot, (-x * s + y * c) / dot
    return cv2.remap(tile, (u + shift * 977).astype(np.float32), (v + shift * 613).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)


def reach(cover, way, most, per, steps=16):
    """For every dot of a form, how far it is to the form's edge, going `way`; `most` at the farthest."""
    h, w = cover.shape
    out, alive = np.zeros_like(cover), cover.copy()
    for k in range(1, steps + 1):
        s = most * k / steps * per
        move = np.float32([[1, 0, -way[0] * s], [0, 1, way[1] * s]])
        alive = np.minimum(alive, cv2.warpAffine(cover, move, (w, h), flags=cv2.INTER_NEAREST))
        out += alive
    return out * (most / steps)


def _here(leaf, box):
    x0, y0, x1, y1 = box
    return leaf.x[y0:y1, x0:x1], leaf.y[y0:y1, x0:x1]


def form(leaf, shape, tone, black=.085, light=.045, lit=2.0, line=.022, rough=.010, holes=(), worn=.5, within=None, way=None, step=.05):
    """One form in three tones. black, light: how far its shadow and its light reach into it; worn: how much its middle is
    spotted; line: its outline at its thinnest."""
    d = leaf.dice
    way = LIGHT / np.linalg.norm(LIGHT) if way is None else np.asarray(way, float) / np.linalg.norm(way)
    edge = masonry.ragged(np.asarray(shape, float), step, rough, d)
    cuts = [masonry.ragged(np.asarray(h, float), step, rough, d) for h in holes]
    box, cover = leaf.mask([edge])
    if box is None:
        return None
    for c in cuts:
        b2, c2 = leaf.mask([c])
        if b2 is not None:
            cover = cover * (1 - leaf._part((b2, c2), box))
    if within is not None:
        cover = cover * leaf._part(within, box)
    x, y = _here(leaf, box)
    tone = np.asarray(tone, float)
    shift = d.random()
    torn, other = streaks(x, y, way, .020, shift), streaks(x, y, way + [.5, .3], .034, shift + .37)
    broad = masonry.smooth(cover.shape, (max(2, (box[2] - box[0]) / leaf.per * 3.2), max(2, (box[3] - box[1]) / leaf.per * 3.2)), d)
    colour = np.empty((*cover.shape, 3), np.float32)
    colour[:] = tone
    firm = lambda v: np.clip(v / .012 + .5, 0, 1)[..., None]  # noqa: E731
    spots = firm((worn * (.55 * broad + .45 * other) - .27) * .12)            # where it is worn darker
    colour = colour * (1 - spots) + tone * .62 * spots
    near = reach(cover, way, light * 2.6, leaf.per)
    bright = firm(light * (.10 + 1.9 * torn) - near)
    colour = colour * (1 - bright) + np.clip(tone * lit + .02, 0, 1) * bright
    away = reach(cover, -way, black * 2.4, leaf.per)
    dark = firm(black * (.25 + 1.35 * torn + .5 * (broad - .5)) - away)
    colour = colour * (1 - dark) + np.asarray(INK) * dark
    leaf.lay(box, cover, colour)
    for e in (edge, *cuts):                                   # the outline, heavy where it looks away from the light
        go = np.roll(e, -1, 0) - np.roll(e, 1, 0)
        go /= np.maximum(np.linalg.norm(go, axis=1, keepdims=True), 1e-9)
        out = np.column_stack([go[:, 1], -go[:, 0]])
        area = np.sum(e[:, 0] * np.roll(e[:, 1], -1) - np.roll(e[:, 0], -1) * e[:, 1])
        out = out if (area > 0) == (e is edge) else -out
        heavy = np.clip(-(out @ way), 0, 1)
        wide = line * (.75 + 1.25 * heavy) + np.interp(np.arange(len(e)), np.linspace(0, len(e), 12), d.normal(0, line * .16, 12))
        leaf.stroke(np.r_[e, e[:2]], np.maximum(np.r_[wide, wide[:2]], .008), INK, 1., 0., within)
    return box, cover


def cast(leaf, shape, by, within=None, much=.96, rough=.012):
    """The shadow a form throws on what is painted already: its shape, black, moved away from the light."""
    p = masonry.ragged(np.asarray(shape, float) - LIGHT / np.linalg.norm(LIGHT) * by, .05, rough, leaf.dice)
    leaf.shape(p, INK, much, 0., within)


def crack(leaf, points, wide=.030, twigs=5, within=None):
    """A break in the stone, with the light on its lower lip."""
    d = leaf.dice
    p = masonry.ragged(np.asarray(points, float), .06, .022, d, closed=False)
    w = wide * np.linspace(1, .12, len(p)) * (1 + d.normal(0, .18, len(p)))
    leaf.stroke(p - LIGHT * wide * .62, w * .55, (.46, .42, .37), .85, 0., within)
    leaf.stroke(p, np.maximum(w, .004), INK, 1., 0., within)
    for _ in range(twigs):
        k = int(d.integers(1, max(2, len(p) - 1)))
        side = np.array([d.normal(0, 1), d.normal(0, 1)])
        leaf.wedge(p[k], side / np.linalg.norm(side), d.uniform(.06, .16), w[k] * .7 + .004, within=within)


def run_down(leaf, x, y, long, wide, colour=(.200, .014, .018), lit=(.46, .045, .040), within=None):
    """What has run down over an edge and dried there."""
    d = leaf.dice
    n = max(4, int(long / .05))
    t = np.linspace(0, 1, n)
    p = np.column_stack([x + np.cumsum(d.normal(0, .007, n)), y - long * t])
    w = wide * (1 - .55 * t) * (1 + d.normal(0, .12, n))
    end = np.linspace(0, 2 * np.pi, 12)
    drop = np.column_stack([.62 * w[-1] * np.cos(end), .95 * w[-1] * np.sin(end)])
    leaf.stroke(p, w + .018, INK, 1., 0., within)
    leaf.shape(p[-1] + drop * 1.45, INK, 1., 0., within)
    leaf.stroke(p, w, colour, 1., 0., within)
    leaf.shape(p[-1] + drop, colour, 1., 0., within)
    leaf.stroke(p[:-1] - np.column_stack([w[:-1] * .20, 0 * w[:-1]]), w[:-1] * .26, lit, .95, 0., within)


def lancet(x, y, wide, high, pointed=.62):
    """The outline of a pointed opening: its middle and its foot, its width, its height."""
    w = wide / 2
    rise = min(high * .8, wide * pointed * 1.35)
    foot = y + high - rise
    c = max((rise * rise - w * w) / (2 * w), 0.)
    r = w + c
    top = np.arccos(np.clip(c / r, -1, 1))
    a = np.linspace(0, top, 9)
    right = np.column_stack([x - c + r * np.cos(a), foot + r * np.sin(a)])
    left = np.column_stack([x + c - r * np.cos(a), foot + r * np.sin(a)])[::-1]
    return np.concatenate([[(x - w, y), (x + w, y)], right, left[1:]])


def band(line, wide, by=None):
    """A strip along a line, all of it on one side when `by` says so (1 left of its way, -1 right)."""
    p = np.asarray(line, float)
    go = np.gradient(p, axis=0)
    go /= np.maximum(np.linalg.norm(go, axis=1, keepdims=True), 1e-9)
    side = np.column_stack([-go[:, 1], go[:, 0]])
    low, high = (-wide / 2, wide / 2) if by is None else (0, wide * by)
    return np.concatenate([p + side * low, (p + side * high)[::-1]])

