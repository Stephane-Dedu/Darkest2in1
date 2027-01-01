"""The DD2 finish (tools/figure3d/finish.py) for an object made from one drawing (solid.py): the drawing itself is finished, before it is laid on.

The object stands in front of the drawing's own camera, so every dot of the drawing knows which way its surface looks, where it lies and how much of the sky
it sees. `finished(drawing, thing, stuffs)` takes the drawing apart into ink and colour, cuts the ink anew, paints the colours as DD2 does and gives back a
new drawing. stuffs: [(what it is made of, (r, g, b) as drawn, or an outline in dots, {changes})]: a dot belongs to the colour it comes nearest to; outlines go first.
Without them the drawing's own colours are sorted into a few heaps: grey ones are painted as metal and stone, all others in the colours they have."""
import os
import sys

import cv2
import numpy as np
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (os.path.join(HERE, '..', 'figure3d'),):
    if p not in sys.path:
        sys.path.append(p)
import bake  # noqa: E402
import finish  # noqa: E402
import soft  # noqa: E402
import solid  # noqa: E402

LUM = np.array([.30, .59, .11], np.float32)
CM = .68                                                     # one dot of DD1's drawings: a hero of 2.8 units is 190 cm high
smooth = finish.smooth
# what a thing is painted as when nobody says what it is: its own colours, no slashes along every line (DD2's own objects have few), DD1's wide lights kept
OWN = dict(hues='own', edge='own', slash=(0., 0., 1.), folds=(0, 0), long=(3, 8), soft=.13, own=.55, broad=.7)
finish.STUFFS['drawn'] = OWN
finish.STUFFS['grey'] = dict(OWN, metal=.35, own=.6)


def apart(d, low=.045, high=.125):
    """What is ink in a drawing (0: black) and the colour that lies under it."""
    a = d.alpha / 255.
    rgb = d.picture[..., :3] / 255. * a[..., None]
    lum = cv2.GaussianBlur((rgb @ LUM).astype(np.float32), (0, 0), .35 * d.per)
    ink = smooth(lum, low, high).astype(np.float32)
    sure = (ink > .75) & (a > .9)
    sure = cv2.erode(sure.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(np.float32)
    out, held = np.zeros_like(rgb, np.float32), np.zeros(a.shape, np.float32)
    full = (rgb * sure[..., None]).astype(np.float32)
    for size in (.6, 1.5, 4., 10., 30., 90.):                # the nearest colours first, then ever farther ones
        k = max(1, int(size * d.per / 3))                    # a wide blur needs no small dots
        few = (max(2, d.w // k), max(2, d.h // k))
        less = lambda q: cv2.resize(q, few, interpolation=cv2.INTER_AREA) if k > 1 else q  # noqa: E731
        w = cv2.GaussianBlur(less(sure), (0, 0), size * d.per / k)
        c = cv2.GaussianBlur(less(full), (0, 0), size * d.per / k) / np.maximum(w, 1e-5)[..., None]
        if k > 1:
            w, c = (cv2.resize(q, (d.w, d.h), interpolation=cv2.INTER_LINEAR) for q in (w, c))
        t = np.clip(w / .12, 0, 1) * (1 - held)
        out += c * t[..., None]
        held += t
    out /= np.maximum(held, 1e-4)[..., None]
    keep = smooth(ink, .6, .95)[..., None] * (a > .9)[..., None]
    return (rgb * keep + out * (1 - keep)).astype(np.float32), ink * (a > .5)


def surface(d, thing, step=2):
    """For every dot of the drawing: which way the surface under it looks, where it lies (units) and how much sky it sees."""
    h, w = d.h // step, d.w // step
    picture, first = soft.Picture(w, h), []
    for m in thing.meshes:
        q = d.dots(m.points)
        z = m.points[:, 2] + solid.FAR
        first.append(picture.draw(np.column_stack([(q[:, 0] * d.per + d.x0) / step, (d.y0 - q[:, 1] * d.per) / step, z, 1 / z]), m.faces))
    N, P, there = np.zeros((h, w, 3), np.float32), np.zeros((h, w, 3), np.float32), picture.face >= 0
    for f, m in zip(first, thing.meshes):
        mine = (picture.face >= f) & (picture.face < f + len(m.faces))
        t, b = m.faces[picture.face[mine] - f], picture.bary[mine][:, :, None]
        N[mine], P[mine] = (m.normals[t] * b).sum(1), (m.points[t] * b).sum(1)
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    N[(N[..., 2] > 0) & there] *= -1
    k = 4
    rays = soft.Rays(np.concatenate([m.points[m.faces].reshape(-1, 9) for m in thing.meshes]))
    sky = np.ones((h // k + 1, w // k + 1), np.float32)
    small = np.zeros_like(sky, bool)
    small[:there[::k, ::k].shape[0], :there[::k, ::k].shape[1]] = there[::k, ::k]
    y, x = np.nonzero(small)
    if len(y):
        sky[y, x] = bake.light(rays, P[y * k, x * k], N[y * k, x * k], sky=32, lamp=1)[:, 0]
    i = ndimage.distance_transform_edt(~small, return_distances=False, return_indices=True) if small.any() else None
    sky = sky[i[0], i[1]] if i is not None else sky
    big = lambda a, how: cv2.resize(a, (d.w, d.h), interpolation=how)  # noqa: E731
    if there.any():
        i = ndimage.distance_transform_edt(~there, return_distances=False, return_indices=True)
        N, P = N[i[0], i[1]], P[i[0], i[1]]
    return big(N, cv2.INTER_LINEAR), big(P, cv2.INTER_LINEAR), big(cv2.GaussianBlur(sky, (0, 0), 1.), cv2.INTER_LINEAR), big(there.astype(np.uint8), cv2.INTER_NEAREST) > 0


def owners(d, rgb, ink, stuffs, calm=1.2):
    """Which of the stuffs every dot is."""
    shape = d.alpha.shape
    tone = cv2.GaussianBlur(rgb, (0, 0), calm * d.per)
    tone = np.sqrt(tone / np.maximum(tone.sum(-1, keepdims=True), 1e-4))
    best, who = np.full(shape, 9., np.float32), np.zeros(shape, np.int32)
    for i, (_, what, *_) in enumerate(stuffs):
        if what is None or np.ndim(what) > 1:
            continue
        for c in [what]:
            c = np.asarray(c, np.float32)
            c = np.sqrt(c / c.sum())
            far = np.linalg.norm(tone - c, axis=-1)
            near = far < best
            best[near], who[near] = far[near], i
    for i, (_, what, *_) in enumerate(stuffs):
        if what is not None and np.ndim(what) > 1:
            m = np.zeros(shape, np.uint8)
            cv2.fillPoly(m, [d._picture(what)], 1)
            who[m > 0] = i
    # no crumbs: what is small belongs to what stands round it
    sure = (ink > .5) & (d.alpha > 128)
    share = np.stack([cv2.GaussianBlur(((who == i) & sure).astype(np.float32), (0, 0), 1.6 * d.per) for i in range(len(stuffs))], -1)
    total = share.sum(-1)
    new = share.argmax(-1)
    for i, (_, what, *_) in enumerate(stuffs):
        if what is not None and np.ndim(what) > 1:
            new[who == i] = i
    near = total > .02
    j = ndimage.distance_transform_edt(~near, return_distances=False, return_indices=True)
    return new[j[0], j[1]]


def heaps(rgb, ink, alpha, most=5, apart_=.055):
    """The few colours a drawing is made of, as stuffs."""
    c = rgb[(ink > .85) & (alpha > 200)]
    if len(c) < 100:
        return [('drawn', (120, 110, 100))]
    c = c[np.random.default_rng(1).integers(0, len(c), 20000)]
    t = np.sqrt(c / np.maximum(c.sum(1, keepdims=True), 1e-4)).astype(np.float32)
    _, label, _ = cv2.kmeans(t, most, None, (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 40, 1e-4), 3, cv2.KMEANS_PP_CENTERS)
    groups = [(t[label[:, 0] == i], c[label[:, 0] == i]) for i in range(most) if (label == i).sum() > 200]
    groups.sort(key=lambda g: -len(g[0]))
    kept = []
    for a, b in groups:
        m = a.mean(0)
        near = next((k for k in kept if np.linalg.norm(k[0] - m) < apart_), None)
        if near:
            near[1].append(b)
        else:
            kept.append([m, [b]])
    out = []
    for m, b in kept:
        mean = np.concatenate(b).mean(0)
        grey = 1 - mean.min() / max(mean.max(), 1e-4) < .17
        out.append(('grey' if grey else 'drawn', tuple(float(v) for v in mean * 255)))
    return out


def finished(d, thing, stuffs=None, seed=0, dark=.16, strength=.8, keep=.7, lift=1.08, rich=1.22, low=.75):
    """The drawing with the DD2 finish. dark: how much of the colour lies in the black; strength: 1 the finish's own hues and brush alone, 0 the drawing's;
    keep: how much of the drawing's own light and shade stays; lift: all of it a little brighter, for a hall is dark; rich: its colours fuller, for DD2's
    colour table takes that much from them."""
    rgb, ink = apart(d)
    stuffs = stuffs or heaps(rgb, ink, d.alpha)
    N, P, sky, there = surface(d, thing)
    who = owners(d, rgb, ink, stuffs)
    # as the figures stand in a fight: the light of these drawings comes from the upper left, as theirs does
    F = -N[..., :1] * finish.SIDE.astype(np.float32) * -1 + N[..., 1:2] * np.array([0, 1, 0], np.float32) - N[..., 2:] * finish.SEEN.astype(np.float32)
    Q = (P[..., :1] * finish.SIDE.astype(np.float32) + P[..., 1:2] * np.array([0, 1, 0], np.float32) - P[..., 2:] * finish.SEEN.astype(np.float32)) * 100 * CM
    if finish.SIDE @ finish.KEY > 0:                         # its light side is the drawing's left
        F -= 2 * (F @ finish.SIDE.astype(np.float32))[..., None] * finish.SIDE.astype(np.float32)
        Q -= 2 * (Q @ finish.SIDE.astype(np.float32))[..., None] * finish.SIDE.astype(np.float32)
    on = d.alpha > 128
    base, black = rgb.copy(), ink.copy()
    top = max(1., float(Q[..., 1][on].max()))
    for i, (kind, _, *more) in enumerate(stuffs):
        mine = (who == i) & on
        if mine.sum() < 60:
            continue
        y, x = np.nonzero(mine)
        pad = int(8 * d.per)
        y0, y1, x0, x1 = max(0, y.min() - pad), min(d.h, y.max() + pad), max(0, x.min() - pad), min(d.w, x.max() + pad)
        cut = np.s_[y0:y1, x0:x1]
        o = mine[cut]
        m = dict(finish.STUFFS[kind], name=kind)
        m.update(more[0] if more else {})
        part = dict(step=CM / d.per, on=o, w=o.shape[1], h=o.shape[0], wrap=False, rgb=rgb[cut].copy(), ink=ink[cut].copy(),
                    N=F[cut][o], P=Q[cut][o], Q=Q[cut][o], sky=sky[cut][o])
        f = finish.Finish(part, m, None, None, seed=seed + i, low=low)
        f.top = top
        c, k = f.pages()
        base[cut][o], black[cut][o] = c[o], k[o]
    base = rgb * (1 - strength) + base * strength
    was, now = rgb @ LUM, base @ LUM
    base = base * ((was * keep + now * (1 - keep)) / np.maximum(now, .02))[..., None] * lift
    # DD2's colour tables turn what is brown to rose and grey: warm colours are laid on fuller and a little nearer to yellow, so that wood stays wood
    warm = np.clip((base[..., :1] - base[..., 2:]) / np.maximum(base.max(-1, keepdims=True), .02) * 2.4, 0, 1)
    grey = (base @ LUM)[..., None]
    full = (1 - base.min(-1) / np.maximum(base.max(-1), .02))[..., None]                 # a colour that is full already stays as it is
    base = grey + (base - grey) * (1 + (rich - 1) * warm * np.clip(1.5 - full * 1.5, 0, 1))
    base = np.maximum(base + warm * grey * np.array([0, .03, -.03], np.float32), 0)
    new = base * (black + (1 - black) * dark)[..., None]
    out = d.picture.copy()
    out[..., :3] = np.clip(new, 0, 1) * 255
    made = solid.Drawing(out, d.x0, d.y0, d.per, d.name + ' finished')
    made.parts, made.under = (who, black), np.clip(base, 0, 1).astype(np.float32)
    return made
