"""DD2's own paint, by stuff: which islands of which heroes, and what of them is left out."""
import os
import pickle

import cv2
import numpy as np

import byhand
import paths

PER = 16.
FOLDER = paths.ISLANDS
_all = {}


def island(hero, number):
    if hero not in _all:
        _all[hero] = pickle.load(open(os.path.join(FOLDER, hero + '.pickle'), 'rb'))
    return _all[hero][number]


def luminance(rgb):
    return (rgb[..., 0] * .30 + rgb[..., 1] * .59 + rgb[..., 2] * .11) / 255.


def clean(ink, mask, per, least=.16):
    """Without specks: a dot of ink says nothing, and a hundred of them side by side look like a disease."""
    black = ((ink < 128) & (mask > 0)).astype(np.uint8)
    out = ink.copy()
    for what, to in ((black, 255), (((ink >= 128) & (mask > 0)).astype(np.uint8), 0)):
        n, lab, stats, _ = cv2.connectedComponentsWithStats(what, connectivity=8)
        small = stats[:, cv2.CC_STAT_AREA] < least * per * per
        small[0] = False
        spot = cv2.dilate(small[lab].astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        out[spot & (cv2.dilate((~small[lab] & (what > 0)).astype(np.uint8), np.ones((3, 3), np.uint8)) == 0)] = to
    return out


def one(hero, number, box=None, out=(), turn=0, mirror=False, per=PER, trim=0.):
    """An island at so many dots a centimetre. box: only this part of it (x0, y0, x1, y1 in shares); out: parts that are not to be used."""
    d = island(hero, number)
    rgb, ink, mask = d['rgb'], d['ink'], d['mask'].astype(np.uint8)
    h, w = ink.shape
    mask = mask.copy()
    for x0, y0, x1, y1 in out:
        mask[int(y0 * h):int(y1 * h), int(x0 * w):int(x1 * w)] = 0
    if box:
        a, b, c, e = int(box[1] * h), int(box[3] * h), int(box[0] * w), int(box[2] * w)
        rgb, ink, mask = rgb[a:b, c:e], ink[a:b, c:e], mask[a:b, c:e]
    if trim:
        n = int(trim * PER) * 2 + 1
        mask = cv2.erode(np.pad(mask, 1), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (n, n)))[1:-1, 1:-1]
    if turn:
        h, w = ink.shape
        a = np.radians(turn)
        W, H = int(abs(w * np.cos(a)) + abs(h * np.sin(a))) + 1, int(abs(w * np.sin(a)) + abs(h * np.cos(a))) + 1
        M = cv2.getRotationMatrix2D((w / 2, h / 2), turn, 1.)
        M[:, 2] += [(W - w) / 2, (H - h) / 2]
        rgb, ink = (cv2.warpAffine(x, M, (W, H), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE) for x in (rgb, ink))
        mask = cv2.warpAffine(mask, M, (W, H), flags=cv2.INTER_NEAREST)
    if mirror:
        rgb, ink, mask = (x[:, ::-1] for x in (rgb, ink, mask))
    if per != PER:
        size = (max(1, round(ink.shape[1] * per / PER)), max(1, round(ink.shape[0] * per / PER)))
        way = cv2.INTER_AREA if per < PER else cv2.INTER_CUBIC
        rgb, ink = cv2.resize(rgb, size, interpolation=way), cv2.resize(ink, size, interpolation=way)
        mask = cv2.resize(mask, size, interpolation=cv2.INTER_NEAREST)
    ink = clean(ink, mask, per)
    y, x = np.nonzero(mask)
    box = slice(max(0, y.min() - 2), y.max() + 3), slice(max(0, x.min() - 2), x.max() + 3)
    return np.ascontiguousarray(rgb[box]), np.ascontiguousarray(ink[box]), np.ascontiguousarray(mask[box])


def packed(parts, per, places=None):
    """Several islands on one sheet, each made equally light: what counts is where they are lighter and darker, not whose they are.
    places: for each island where it lies on the piece that is to be painted, as (x0, y0, x1, y1) in the numbers of that piece's place."""
    gap = int(per * .7) + 8
    width = max(int(np.sqrt(sum((p[1].shape[0] + gap) * (p[1].shape[1] + gap) for p in parts)) * 1.15), max(p[1].shape[1] for p in parts) + 2 * gap)
    order = sorted(range(len(parts)), key=lambda i: -parts[i][1].shape[0])
    x, y, row, at = gap, gap, 0, {}
    for i in order:
        h, w = parts[i][1].shape
        if x + w + gap > width:
            x, y, row = gap, y + row + gap, 0
        at[i] = x, y
        x, row = x + w + gap, max(row, h)
    high = y + row + gap
    zero = lambda *more: np.zeros((high, width) + more, np.float32)  # noqa: E731
    rgb = np.zeros((high, width, 3), np.uint8)
    value, hue, ink, mask, light, cover, near, edge, place = zero(), zero(2), zero(), np.zeros((high, width), np.uint8), zero(), zero(), zero(), zero(), zero(2)
    for i, (c, k, m) in enumerate(parts):
        h, w = k.shape
        x, y = at[i]
        s = slice(y, y + h), slice(x, x + w)
        L, on = luminance(c.astype(np.float32)), m > 0
        kk = np.clip((k.astype(np.float32) / 255 - .12) / .76, 0, 1)
        seen = on & (kk > .5)
        ref = np.percentile(L[seen], 97) if seen.sum() > 50 else np.percentile(L[on], 97)
        v = np.clip(L / max(ref, .02), 0, 1.25)
        f = c.astype(np.float32) / 255
        tint = np.dstack([f[..., 0] - L, f[..., 2] - L]) / np.maximum(L, .03)[..., None]
        mean = np.median(tint[seen], 0) if seen.sum() > 50 else np.median(tint[on], 0)
        rgb[s], value[s], hue[s], ink[s], mask[s] = c, v, np.clip(tint - mean, -1, 1), kk, m
        t = byhand.tone_of(v, kk)
        light[s] = byhand.blurred(v, on, 1.7 * per) * on
        cover[s] = byhand.blurred(kk, on, 1.7 * per) * on
        near[s] = byhand.blurred(t, on, .55 * per) * on
        edge[s] = byhand.edge_of(m, per)
        x0, y0, x1, y1 = (places or {}).get(i, (0, 0, 1, 1)) if isinstance(places, dict) else places[i] if places else (0, 0, 1, 1)
        yy, xx = np.mgrid[0:h, 0:w]
        place[s] = np.dstack([x0 + (x1 - x0) * xx / w, y0 + (y1 - y0) * yy / h])
    sheet = byhand.Sheet(value, hue, ink, mask, light, cover, edge, near, place)
    sheet.rgb = rgb
    return sheet
