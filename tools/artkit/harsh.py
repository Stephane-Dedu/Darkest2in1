"""DD1's hard light for a place that stands: one pool of light, brush strokes of plain black wherever little of it falls, DD1's own drawn ground under the party's feet.

The owner, 30 December 2026: "original design was darker, more harsh", then "can you apply the same logic for the new backgrounds you made?" (improve them, not
make new ones). DD1's room paintings are the measure: 58 to 72 of a hundred dots are plain black, half of the rest is darker than 60 of 255, and there is one light.

  DD1_ROOMS=<DD1>/dungeons, for the ground alone; without it a place keeps its own.
"""
import functools
import os

import cv2
import numpy as np
from scipy import ndimage

import fresh
import ground
import soft

LUM = np.array([.2126, .7152, .0722], np.float32)
FLOORS = {'slabs': ('crypts/crypts.room_wall.entrance', 604), 'pools': ('warrens/warrens.room_wall.ghetto', 600), 'blood': ('warrens/warrens.room_wall.sluice', 598), 'water': ('cove/cove.room_wall.coral', 606)}

TINGE = {'water': (.62, 1.12, 1.30)}


@functools.lru_cache(None)
def _grid(seed):
    return np.random.default_rng(seed).random((256, 256)).astype(np.float32)


def strokes(u, v, long, wide, seed=11):
    """Noise from 0 to 1, evenly spread, in strokes `long` dots along v and `wide` across."""
    out = whole = 0.
    for k, (a, b) in enumerate(((1., 1.), (.62, .5), (2.6, 2.2))):
        n = ndimage.map_coordinates(_grid(seed + k), [np.asarray(v) / (long * b) + 31.7 * k + 64, np.asarray(u) / (wide * a) + 11.3 * k + 64], order=1, mode='grid-wrap')
        out, whole = out + n * (1., .7, .5)[k], whole + (1., .7, .5)[k]
    return np.clip((out / whole - .5) * 1.75 + .5, 0, 1)


class Harsh:
    """pool: (column, row, how wide, how high) of the light in the picture, dots of 1920 x 720; low: what is left of the light outside it; expose: how bright;
    ink: how little light a place has where the black begins; sky: the same as expose for what stands behind everything; floor: whose drawing the ground has."""

    def __init__(self, pool=(960, 380, 590, 320), low=.05, expose=.78, ink=.33, sky=.62, floor=None, cold=0.):
        self.pool, self.low, self.expose, self.ink, self.sky, self.floor, self.cold = pool, low, expose, ink, sky, floor, cold
        self.card = None

    def fall(self, u, v):
        x, y, w, h = self.pool
        d = ((u - x) / w) ** 2 + ((v - y) / np.where(v < y, h, h * 1.35)) ** 2
        return self.low + (1 - self.low) * np.exp(-d ** 1.25)

    def at(self, p):
        """What is left of the light at places of the room."""
        return self.fall(*self.dots(p))

    def away(self, p):
        """How far a place stands in the fog (0..1): there it keeps the light it was painted in, and no black."""
        return np.zeros(len(p), np.float32)

    @staticmethod
    def dots(p):
        far = p[:, 2] + 23.
        return 960 + p[:, 0] / far * 2300, 230 + (4.5 - p[:, 1]) / far * 2300

    def keeps(self, x, z):
        """Whether what lies on the ground there is seen."""
        u, v = self.dots(np.array([[x, 0., z]], np.float32))
        return self.fall(u, v)[0] * self.expose > .34 and not (self.floor and v[0] > FLOORS[self.floor][1] - 6)

    def behind(self, u, v):
        """The colour (linear) that stands behind everything at a dot of the picture."""
        c, (x0, y0, k) = self.card
        at = [(np.asarray(v) - y0) * k - .5, (np.asarray(u) - x0) * k - .5]
        return np.stack([ndimage.map_coordinates(c[..., i], at, order=1, mode='nearest') for i in range(3)], -1).astype(np.float32)

    def over(self, body, lit, p, n, haze=None):
        """What one sees of a paint (linear) in a light, where it is and which way it looks."""
        u, v = self.dots(p)
        f, away = self.at(p), self.away(p)
        lit = np.broadcast_to(lit, body.shape) * (1 - away)[:, None] + away[:, None]
        lit = lit * (f * self.expose)[:, None]
        much = lit @ LUM
        lit = lit / np.sqrt(1 + (much / 1.15) ** 2)[:, None]                        # no lamp burns the drawing away
        flat = np.clip((np.abs(n[:, 1]) - .6) * 5, 0, 1)
        lean = .42
        hatch = strokes(u + v * lean, v - u * lean, 58., 5.2) * (1 - flat) + strokes(v * 2.2 + u * .06, u, 70., 6.) * flat
        near = np.clip(1.25 - (p[:, 2] - 4.) / 26., .55, 1.2)                      # less of it on what is far away
        edge = self.ink * near * (.35 + 1.3 * hatch) * (1 - away) + 1e-4
        ink = np.clip((edge - much) / np.maximum(edge * .16, 1e-3) + .5, 0, 1)
        out = body * lit * (1 - ink)[:, None]
        return self.veiled(out, p, haze) if haze is not None else out

    def veiled(self, body, p, haze):
        """The air between: far things take the colour of what stands behind them, and the ground's end lies in the dark."""
        u, v = self.dots(p)
        veil = haze.share(p).reshape(-1, 1)
        v = np.minimum(v, 330. + (v - 330.) * .4)                                  # below the horizon there is no sky to take it from
        return body * (1 - veil) + self.behind(u, v) * veil

    def backdrop(self, stage, k=1.5, box=(-420, -60, 2340, 700)):
        """The sky and the region's far drawings as one picture under this light (linear)."""
        x0, y0, x1, y1 = box
        w, h = int((x1 - x0) * k), int((y1 - y0) * k)
        v, u = np.meshgrid(y0 + (np.arange(h) + .5) / k, x0 + (np.arange(w) + .5) / k, indexing='ij')
        plain = np.repeat(stage.sky_at(v[:, 0] / 230)[:, None], w, 1).astype(np.float32)
        whole = plain.copy()
        for b in sorted(stage.behind, key=lambda b: -b.points[:, 2].mean()):
            q = fresh.placed(b.points, 0., k)
            q[:, 0] -= x0 * k
            q[:, 1] -= y0 * k
            sheet = soft.Picture(w, h)
            sheet.draw(q, b.faces)
            mine = sheet.face >= 0
            if mine.any():
                uv = (b.uv[b.faces[sheet.face[mine]]] * sheet.bary[mine][:, :, None]).sum(1)
                c = soft.sample(b.whole.paint(b.file), uv[:, 0], 1 - uv[:, 1]).astype(np.float32) / 255 * np.array(b.colour, np.float32)
                whole[mine] = whole[mine] * (1 - c[:, 3:]) + c[:, :3] * c[:, 3:]
        whole = whole * .82 + (whole @ LUM)[..., None] * .18                       # DD1's skies are washed thin
        base = cv2.GaussianBlur(whole, (0, 0), 90 * k / 1.5)
        ratio = np.clip((whole @ LUM) / np.maximum(base @ LUM, .02), .05, 1.6)
        body = fresh.linear(base) * (ratio ** 2.6)[..., None]                       # its far things are drawn, not hinted at
        blot = strokes(u, v, 150., 190., 41)
        wash = strokes(u + v * .5, v, 26., 90., 47)
        f = self.fall(u, v)
        light = f * self.sky * (.62 + .62 * blot) * (.9 + .2 * wash)
        body = body * light[..., None]
        much = body @ LUM
        side = np.where(u < self.pool[0], .42, -.42)                               # its dark comes in from both sides
        hatch = strokes(u + v * side, v - u * side, 96., 7.)
        edge = .015 * (.3 + 1.5 * hatch)
        self.card = (body * np.clip((much - edge) / (edge * .3) + .5, 0, 1)[..., None], (x0, y0, k))
        return self.card

    # ---- the ground ----

    def ground_(self, sheet, body, rough, light):
        """The ground (linear), with DD1's drawing of it as far as it reaches, and this light on it."""
        x, z = np.meshgrid(sheet.x, sheet.z)
        p = np.stack([x.ravel(), np.zeros(x.size), z.ravel()], 1).astype(np.float32)
        u, v = self.dots(p)
        lit = ground.enlarge(rough, light, sheet).reshape(-1, 3)
        body = body.reshape(-1, 3)
        if self.floor and os.environ.get('DD1_ROOMS'):
            drawn, top = _floor(self.floor)
            clear = np.clip((v - top) / 16 + (strokes(v * 1.6, u, 80., 9., 23) - .5) * 3.4, 0, 1)[:, None]
            c = np.stack([ndimage.map_coordinates(drawn[..., i], [_there(v, top, 719) * 2, _there(u, 60, 1860) * 2], order=1, mode='nearest') for i in range(3)], -1)
            wide = cv2.GaussianBlur(body.reshape(*x.shape, 3), (0, 0), sheet.fine * 60, borderType=cv2.BORDER_REFLECT).reshape(-1, 3)      # the light and the colour this ground has there
            body = body * (1 - clear) + c * wide * np.array(TINGE.get(self.floor, (1, 1, 1)), np.float32) * clear
        f = self.fall(u, v) * self.expose
        much = (lit @ LUM) * f
        hatch = strokes(v * 2.4 + u * .05, u, 90., 7.)
        edge = self.ink * 1.05 * (.25 + 1.4 * hatch)
        ink = np.clip((edge - much) / np.maximum(edge * .18, 1e-3) + .5, 0, 1)
        return (body * f[:, None] * (1 - ink)[:, None]).reshape(*x.shape, 3).astype(np.float32)


def _there(a, low, high):
    """A row or column of the painting for one beyond its ends: it goes back the way it came."""
    span = high - low
    t = np.mod(np.asarray(a) - low, 2 * span)
    return low + np.where(t > span, 2 * span - t, t)


@functools.lru_cache(None)
def _floor(kind):
    """DD1's ground without the colour of its light (linear, 1 where it is as bright as most of it), twice as fine; the row where it begins."""
    from drawn import Painting
    name, top = FLOORS[kind]
    c = fresh.linear(Painting(name).paint / 255)
    low = cv2.GaussianBlur(c, (0, 0), 1.)
    much = low @ LUM
    rows = slice(top * 2, None)
    ink = np.clip((much - .0035) / .006, 0, 1)
    weight = cv2.GaussianBlur(ink, (0, 0), 90)
    mean = cv2.GaussianBlur(c * ink[..., None], (0, 0), 90) / np.maximum(weight, .02)[..., None]
    out = c / np.maximum(mean, 1e-3)
    grey = (out @ LUM)[..., None]
    out = np.clip(grey * .65 + out * .35, 0, 2.2) * ink[..., None]
    assert out[rows].size
    return out.astype(np.float32), top


def measured(picture):
    """(share of black, light of the rest at 50, 90 and 98 of a hundred, its middle colour), as DD1's paintings were measured."""
    a = np.asarray(picture.convert('RGB'), np.float32)[:708]
    much = a @ np.array([.299, .587, .114], np.float32)
    lit = much > 28
    return float((~lit).mean()), [int(v) for v in np.percentile(much[lit], (50, 90, 98))], tuple(int(v) for v in np.median(a[lit], 0))
