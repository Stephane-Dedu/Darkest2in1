"""The floors of the painted places, drawn again: ink, tone and small things at the size the screen shows them.

The expedition's camera only slides sideways, so a floor can be painted as it is seen: across in world units, down in rows of
the picture. `Sheet` is that paper. The old floor's light (lamps, shadows, haze) stays; its blurred paint is replaced. What
lies flat is painted on the paper; what stands (stones, grass, shells) becomes a card, or it would lean with the camera.
"""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

HORIZON, NEAR = 230., 10350.        # row of a floor point at depth z: HORIZON + NEAR / (z + 23)
INK = np.array([.05, .045, .05])


def row(z):
    return HORIZON + NEAR / (np.asarray(z, float) + 23)


def depth(r):
    return NEAR / (np.asarray(r, float) - HORIZON) - 23


def ramp(value, low, high):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


class Sheet:
    """Paper for the floor between x0 and x1 and between the depths near and far, `fine` dots to a pixel of the picture."""

    def __init__(self, x0, x1, near, far, fine):
        self.x0, self.x1, self.fine = x0, x1, fine
        self.top, self.bottom = float(row(far)), float(row(near))
        self.width = int(round((x1 - x0) * 100 * fine))
        self.height = int(round((self.bottom - self.top) * fine))
        self.x = x0 + (np.arange(self.width) + .5) / (100 * fine)
        self.rows = self.top + (np.arange(self.height) + .5) / fine
        self.z = depth(self.rows)

    def dots(self, points):
        """World points to dots of the paper (column, line)."""
        return np.column_stack([(points[:, 0] - self.x0) * 100 * self.fine, (row(points[:, 2]) - self.top) * self.fine])

    def noise(self, seed, wide, deep, octaves=1, bent=0.):
        """Smooth noise from 0 to 1 with spots `wide` units across and `deep` units into the distance; `bent` moves it towards
        and away from the eye by so many units."""
        out, whole = 0, 0
        z = np.broadcast_to(self.z[:, None], (self.height, self.width))
        if bent:
            z = z + bent * (self.noise(seed + 7919, 2.3, 1.4, 2) - .5)
        for k in range(octaves):
            grid = np.random.default_rng((seed, k)).random((128, 256)).astype(np.float32)
            u = np.broadcast_to(self.x * 2 ** k / wide + 17.3 * k + 90, z.shape)
            v = z * 2 ** k / deep + 9.7 * k + 40
            out = out + ndimage.map_coordinates(grid, [v, u], order=2, mode='grid-wrap', prefilter=False) * .55 ** k
            whole += .55 ** k
        return (out / whole).astype(np.float32)

    def line(self, seed, wide, octaves=1):
        """Noise from 0 to 1 along x alone."""
        out, whole = 0, 0
        for k in range(octaves):
            grid = np.random.default_rng((seed, k)).random(512)
            out = out + ndimage.map_coordinates(grid, [self.x * 2 ** k / wide + 128], order=3, mode='grid-wrap') * .55 ** k
            whole += .55 ** k
        return np.clip(out / whole, 0, 1)

    def at(self, picture, x, z):
        """The picture's value at places of the floor."""
        i = np.clip(((np.asarray(x) - self.x0) * 100 * self.fine).astype(int), 0, self.width - 1)
        j = np.clip(((row(z) - self.top) * self.fine).astype(int), 0, self.height - 1)
        return picture[j, i]


def even(noise):
    """The same noise with every value from 0 to 1 equally frequent."""
    flat = np.sort(noise[::7, ::7].ravel())
    return np.interp(noise, flat, np.linspace(0, 1, len(flat))).astype(np.float32)


def over(value, limit, soft=1.):
    """1 where value is above limit, with an edge `soft` dots wide."""
    gy, gx = np.gradient(value - limit)
    slope = np.sqrt(gx * gx + gy * gy) + 1e-6
    return np.clip((value - limit) / (slope * soft) + .5, 0, 1).astype(np.float32)


def lifted(value, dots):
    """The picture moved up by so many dots."""
    return np.roll(value, -max(1, int(round(dots))), 0)


# Strokes and shapes: points in pixels, x right and y up, as large as they are at the heroes' feet

TAPER = np.array([.35, .8, 1., .9, .55, .12])


def stroke(points, widths):
    """A brush stroke along points: its outline, `widths` thick from the first point to the last."""
    p = np.asarray(points, float)
    way = np.gradient(p, axis=0)
    side = np.column_stack([-way[:, 1], way[:, 0]]) / np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-6)
    half = np.asarray(widths, float)[:, None] / 2
    return np.concatenate([p + side * half, (p - side * half)[::-1]])


def bow(start, end, bend, count=6):
    """Points from start to end, bent sideways by `bend` in the middle."""
    a, b = np.asarray(start, float), np.asarray(end, float)
    t = np.linspace(0, 1, count)[:, None]
    side = np.array([-(b - a)[1], (b - a)[0]]) / max(np.linalg.norm(b - a), 1e-6)
    return a + (b - a) * t + side * bend * 4 * t * (1 - t)


def ring(dice, wide, high, corners, rough, steps=4):
    """A closed, slightly worn outline of a lump `wide` and `high`, its middle at 0."""
    a = np.linspace(0, 2 * np.pi, corners, endpoint=False) + dice.uniform(-.25, .25, corners)
    r = 1 + dice.uniform(-rough, rough, corners)
    fine = np.linspace(0, 2 * np.pi, steps * corners, endpoint=False)
    r = ndimage.uniform_filter1d(np.interp(fine, a, r, period=2 * np.pi), 3, mode='wrap')
    return np.column_stack([np.cos(fine) * r * wide / 2, np.sin(fine) * r * high / 2])


class Card:
    """A small standing picture: its place on the floor, its lower left corner in pixels from there, colours and cover."""

    def __init__(self, x, z, left, low, colour, cover):
        self.x, self.z, self.left, self.low, self.colour, self.cover = x, z, left, low, colour, cover


class Things:
    """Small things in flat colours. A colour is a factor of the light on the floor. `flat` ones lie on the floor, painted
    on its paper and pressed together with the distance; the others stand and become cards."""

    FINER = 3

    def __init__(self, sheet, seed, earth):
        self.sheet, self.dice, self.earth = sheet, np.random.default_rng(seed), np.asarray(earth, float)
        self.flat, self.standing = [], []

    def paint(self, *colour):
        """A thing's own colour as a factor: the light on the floor already carries the earth's colour."""
        return np.array(colour) / self.earth

    def scatter(self, per_unit, where=None, near=None, far=None):
        """Places on the floor, equally many on every square unit; the picture `where` (0 to 1) thins them out."""
        s = self.sheet
        near = s.z.min() if near is None else max(near, s.z.min())
        far = s.z.max() if far is None else min(far, s.z.max())
        if far <= near:
            return []
        n = self.dice.poisson(per_unit * (s.x1 - s.x0) * (far - near))
        x, z = self.dice.uniform(s.x0, s.x1, n), self.dice.uniform(near, far, n)
        if where is not None:
            keep = self.dice.random(n) < s.at(where, x, z)
            x, z = x[keep], z[keep]
        return list(zip(x, z))

    def add(self, x, z, shapes, flat=False):
        (self.flat if flat else self.standing).append((z, x, shapes))

    def lying(self):
        """The colours of the flat things and where they cover the floor."""
        s, k = self.sheet, 2
        paper = Image.new('RGBA', (s.width * k, s.height * k), (0, 0, 0, 0))
        pen = ImageDraw.Draw(paper)
        dots = s.fine * k
        for z, x, shapes in sorted(self.flat, key=lambda item: -item[0]):
            size = float(23 / (z + 23))
            px, py = (x - s.x0) * 100 * dots, (row(z) - s.top) * dots
            for points, colour in shapes:
                p = np.asarray(points, float)
                q = np.column_stack([px + p[:, 0] * dots, py - p[:, 1] * size * size * dots])
                pen.polygon([tuple(v) for v in q], fill=_shade(colour))
        return _shrink(paper, k)

    def cards(self, fine):
        """The standing things, far ones first, `fine` dots to a pixel where they stand."""
        out, k = [], self.FINER
        for z, x, shapes in sorted(self.standing, key=lambda item: -item[0]):
            dots = fine * float(23 / (z + 23))
            points = np.concatenate([p for p, _ in shapes])
            left, low = points.min(0) - 1.5 / dots
            w, h = (np.ceil((np.ptp(points, axis=0) + 3 / dots) * dots)).astype(int)
            tile = Image.new('RGBA', (w * k, h * k), (0, 0, 0, 0))
            pen = ImageDraw.Draw(tile)
            for p, colour in shapes:
                q = (np.asarray(p, float) - [left, low]) * dots * k
                pen.polygon([(u, h * k - v) for u, v in q], fill=_shade(colour))
            colour, cover = _shrink(tile, k)
            out.append(Card(x, z, left, low, colour, cover))
        return out

    # What can lie or stand about

    def stone(self, x, z, wide, high, colour):
        """A stone: shadow and outline in ink, a dull body, a lit top, a stroke or two of ink on it."""
        d = self.dice
        body = ring(d, wide, high * 1.2, d.integers(6, 9), .24)
        body[:, 0] += body[:, 1] * d.uniform(-.55, .55)                     # none stands quite straight
        body[:, 1] = np.where(body[:, 1] < 0, body[:, 1] * .62, body[:, 1]) + high * .3
        line = .5 + min(wide, 44) * .042
        edge = body * [1 + 2 * line / wide, 1 + 1.5 * line / high] + [0, -line * .7]
        shade = np.column_stack([edge[:, 0] * 1.16 + wide * .07, np.minimum(edge[:, 1], high * .16) - line * .6])
        c = np.asarray(colour, float) * d.uniform(.88, 1.12)
        shapes = [(shade, INK), (edge, INK), (body, c * .66), (body * [.84, .58] + [-wide * .05, high * .34], c * 1.18),
                  (body * [.5, .22] + [-wide * .1, high * .56], c * 1.42)]
        if wide > 17:
            for _ in range(d.integers(1, 3)):
                at = np.array([d.uniform(-.25, .2) * wide, d.uniform(.25, .6) * high])
                shapes.append((stroke(bow(at, at + [d.uniform(.12, .26) * wide, -d.uniform(.05, .25) * high], 1),
                                      TAPER * line * .8), INK))
        self.add(x, z, shapes)

    def stalk(self, x, z, long, lean, thick, colour):
        """A straw or twig lying on the floor."""
        d = self.dice
        way = np.array([np.cos(lean), np.sin(lean)]) * long / 2
        line = bow(-way, way, d.uniform(-.07, .07) * long)
        self.add(x, z, [(stroke(line - [0, thick * .55], TAPER * (thick + 1.9)), INK), (stroke(line, TAPER * thick), colour)], True)

    def tuft(self, x, z, high, blades, colour):
        """A tuft of grass: blades fanning out from one foot."""
        d = self.dice
        under, upper = [], []
        for k in range(blades):
            side = (k + .5) / blades * 2 - 1 + d.uniform(-.15, .15)
            tall = high * d.uniform(.6, 1) * (1 - .35 * abs(side))
            line = bow([side * high * .14, 0], [side * high * .75, tall], -side * high * .16)
            thick = max(1.6, high * .11)
            under.append((stroke(line, np.linspace(1, .25, 6) * (thick + 2.2)), INK))
            upper.append((stroke(line + [0, .4], np.linspace(1, .1, 6) * thick), np.asarray(colour) * d.uniform(.75, 1.2)))
        foot = [(-high * .3, -2), (high * .3, -2), (high * .16, 2.4), (-high * .18, 2.2)]
        self.add(x, z, [(np.array(foot), INK), *under, *upper])

    def hatch(self, x, z, long, count, thick=2.2):
        """A few ink ticks side by side, as an engraver shades grass and earth."""
        d = self.dice
        shapes = []
        for k in range(count):
            at = (k - count / 2) * long * d.uniform(.42, .6)
            top = [at + long * d.uniform(.35, .6), long * d.uniform(.3, .55)]
            shapes.append((stroke(bow([at, 0], top, d.uniform(-.08, .08) * long), np.linspace(1, .15, 6) * thick), INK))
        self.add(x, z, shapes)

    def root(self, x, z, long, thick, colour, forks=2):
        """A root or tendril winding along the floor, thinner to its end, with a lit back."""
        d = self.dice
        under, body, back = [], [], []

        def grow(at, turn, long, thick, forks):
            steps = max(8, int(long / 7))
            bends = d.uniform(-1, 1, max(3, int(long / 45) + 2))
            way = turn + .95 * np.interp(np.linspace(0, len(bends) - 1, steps), np.arange(len(bends)), bends)
            way = ndimage.gaussian_filter1d(way, 1.6, mode='nearest')
            p = at + np.cumsum(np.column_stack([np.cos(way), .42 * np.sin(way)]), 0) * long / steps
            knots = ndimage.gaussian_filter1d(d.uniform(.72, 1.3, steps), 1.5, mode='nearest')
            wide = thick * np.linspace(1, .1, steps) * knots
            under.append((stroke(p - [0, thick * .16], wide + 1.6 + thick * .22), INK))
            body.append((stroke(p, wide), np.asarray(colour) * .8))
            back.append((stroke(p + [0, thick * .2], wide * .34), np.asarray(colour) * 1.45))
            for _ in range(forks):
                k = d.integers(steps // 4, max(steps // 4 + 1, steps - 3))
                grow(p[k], way[k] + d.choice([-1, 1]) * d.uniform(.4, .8), long * d.uniform(.25, .5), wide[k] * .7, forks - 1)
        grow(np.zeros(2), d.choice([0, np.pi]) + d.normal(0, .12), long, thick, forks)
        self.add(x, z, [*under, *body, *back], True)

    def leaf(self, x, z, long, colour):
        """A fallen leaf, flat, with its middle rib in ink."""
        d = self.dice
        turn, thin = d.uniform(0, 2 * np.pi), d.uniform(.38, .55)
        t = np.linspace(0, np.pi, 7)
        half = np.column_stack([-np.cos(t), np.sin(t) ** 1.3 * thin]) * long / 2
        shape = np.concatenate([half, half[::-1] * [1, -1]])
        spin = np.array([[np.cos(turn), np.sin(turn)], [-np.sin(turn), np.cos(turn)]])
        shape, rib = shape @ spin * [1, .42], np.array([[-.5, 0], [-.1, .03], [.55, 0]]) * long @ spin * [1, .42]
        c = np.asarray(colour) * d.uniform(.75, 1.25)
        self.add(x, z, [(shape * [1.22, 1.5] - [0, .9], INK), (shape, c), (stroke(rib, [.7, 1.1, .5]), INK)], True)

    def shell(self, x, z, wide, colour):
        """A scallop, half in the sand."""
        d = self.dice
        a = np.linspace(-.12, np.pi + .12, 9)
        fan = np.column_stack([np.cos(a) * wide / 2, np.sin(a) * wide * .62])
        fan[1::2] *= .93
        shape = np.concatenate([[[-wide * .1, -wide * .05]], fan, [[wide * .1, -wide * .05]]])
        c = np.asarray(colour) * d.uniform(.8, 1.15)
        ribs = [(stroke(bow([0, 0], fan[k] * .88, 0), np.linspace(.5, 1.1, 6) * wide * .06), INK) for k in (2, 4, 6)]
        self.add(x, z, [(shape * [1.24, 1.2] - [0, wide * .06], INK), (shape, c * .75), (shape * .8 + [-wide * .05, wide * .1], c * 1.2), *ribs])

    def ripple(self, x, z, long, sag, thick):
        """One small wave in the sand: a sickle of shade under a lit crest."""
        line = bow([-long / 2, 0], [long / 2, self.dice.uniform(-.05, .05) * long], -sag, 9)
        widths = np.interp(np.linspace(0, 1, 9), np.linspace(0, 1, 6), TAPER)
        self.add(x, z, [(stroke(line + [0, thick * .95], widths * thick * .8), np.array([1.24, 1.22, 1.18])),
                        (stroke(line, widths * thick), np.array([.42, .41, .44]))], True)

    def footprint(self, x, z, long):
        """A hollow with shade under its far edge and light on the near one, heel and ball."""
        for at, big in ((-.30, .34), (.16, .56)):
            sole = ring(self.dice, long * big, long * big * .46, 7, .08) + [at * long, 0]
            self.add(x, z, [(sole * [1.08, 1.] - [0, 1.5], np.array([1.28] * 3)), (sole * [1.05, 1.1] + [0, 1.], INK * 3),
                            (sole * [.95, .72] - [0, .7], np.array([.66] * 3))], True)


def _shade(colour):
    return tuple(int(min(max(c, 0), 2.5) * 102) for c in colour) + (255,)


def _shrink(picture, k):
    a = np.asarray(picture, np.float32)
    a = a.reshape(a.shape[0] // k, k, a.shape[1] // k, k, 4)
    cover = a[..., 3:].mean((1, 3)) / 255
    return (a[..., :3] * (a[..., 3:] / 255)).mean((1, 3)) / 102 / np.maximum(cover, 1e-3), cover


# Parts of a drawing

def patches(sheet, seed, wide=6., deep=2.4, step=.17):
    """Tone in three flat steps with brushed edges, as a painter lays gouache."""
    n = even(sheet.noise(seed, wide, deep, 3) + .10 * sheet.noise(seed + 1, .5, .10, 2))
    grain = sheet.noise(seed + 2, .22, .035, 2) - .5
    return 1 - step + step * over(n, .36, 2.5) + step * over(n, .72, 2.5) + .10 * grain


def islands(sheet, seed, share, wide=1.5, deep=.5, streak=.16):
    """Flat shapes of ink with drawn-out ends, covering `share` (a picture) of the floor, and the light on their far edge."""
    n = even(sheet.noise(seed, wide, deep, 4, bent=.5) + streak * sheet.noise(seed + 1, .55, .05, 2))
    ink = over(n, 1 - share)
    return ink, over(lifted(n, 1.8 * sheet.fine), 1 - share * 1.05) * (1 - ink)


def rut(sheet, seed, z0, wide=.13, wander=.24):
    """A wheel's track along the road: (dark bed, ink on its far edge, light on its near edge)."""
    middle = z0 + wander * (sheet.line(seed, 4.5, 2) * 2 - 1) + .03 * (sheet.line(seed + 1, .5) * 2 - 1)
    half = wide * (.65 + .7 * sheet.line(seed + 2, 1.7, 2))
    t = (sheet.z[:, None] - middle) / half
    pressed = ramp(sheet.line(seed + 3, 3.1, 2), .3, .55)          # the track comes and goes
    bed = over(1 - np.abs(t), 0) * pressed
    thick = np.clip(sheet.line(seed + 4, .8, 3) * 2.4 - .55, 0, 1.6) * pressed      # thin ends, as a brush leaves them
    ink = over(np.minimum(t - (1.1 - thick), 1.1 + .25 * thick - t), 0) * (thick > .02)
    bright = np.clip(sheet.line(seed + 5, .9, 2) * 2 - .75, 0, 1) * pressed
    lip = over(np.minimum(-1.05 - t, t + 1.05 + .8 * bright), 0) * (bright > .02)
    tread = np.abs(((sheet.x[None] + t * .035) / .17) % 1 - .5) * 2
    ticks = over(tread, .8) * over(.75 - np.abs(t), 0) * (sheet.line(seed + 6, 1.3, 2) > .5) * pressed
    return bed, np.maximum(ink, ticks * .85), lip


def pools(sheet, seed, share):
    """Puddles: (water, ink on the far bank, light on the near bank, streaks of light on the water)."""
    n = even(sheet.noise(seed, 2.6, 1.0, 2, bent=.3))
    water = over(n, 1 - share)
    k = 1.7 * sheet.fine
    bank = np.clip(over(np.roll(n, max(1, int(k)), 0), 1 - share, 1) * -1 + water, 0, 1)      # water here, none above
    near = np.clip(over(lifted(n, k), 1 - share, 1) - water, 0, 1)
    shine = over(even(sheet.noise(seed + 3, 1.2, .07, 2)), .84) * over(n, 1 - share * .8)
    return water, bank, near, shine


# Kinds of floor: each gives the tone (a factor of the light, about 1), the ink and its things

def dirt(sheet, seed, straw=1., ruts=(-.75, .72, 2.35, 3.75), veins=0., earth=(.46, .33, .22)):
    """Trodden earth: flat patches, ink in the hollows, wheel tracks, clods, pebbles, straw and dry grass."""
    tone = patches(sheet, seed)
    crowd = even(sheet.noise(seed + 10, 3.2, 1.6, 2))
    ink, lip = islands(sheet, seed + 12, .015 + .13 * even(sheet.noise(seed + 11, 6.5, 2.6, 2)) ** 1.8)
    for k, z0 in enumerate(ruts):
        bed, line, light = rut(sheet, seed + 20 + 10 * k, z0)
        tone = tone * (1 - .26 * bed)
        ink = np.maximum(ink, line)
        lip = np.maximum(lip * (1 - bed), light)
    tone = tone + .36 * lip
    t = Things(sheet, seed + 60, earth)
    d = t.dice
    for x, z in t.scatter(.05 * veins, crowd):
        t.root(x, z, d.uniform(90, 260), d.uniform(5, 11), t.paint(.66, .20, .17))
    for x, z in t.scatter(.035 + .035 * straw, crowd):
        turn = d.uniform(-.5, .5)
        for _ in range(d.integers(4, 13)):
            t.stalk(x + d.normal(0, .16), z + d.normal(0, .10), d.uniform(18, 50), turn + d.normal(0, .4), d.uniform(1.4, 2.3),
                    t.paint(.78, .61, .33) * d.uniform(.8, 1.15))
    for x, z in t.scatter(.55 * straw):
        t.stalk(x, z, d.uniform(13, 32), d.normal(0, .5), d.uniform(1.1, 1.8), t.paint(.70, .54, .30) * d.uniform(.7, 1.1))
    for x, z in t.scatter(1.7, crowd ** 2.2, far=14):
        w = 6.5 * np.exp(d.normal(.25, .55))
        grey = d.random() < .45
        t.stone(x, z, w, w * d.uniform(.4, .6), t.paint(.60, .52, .43) if grey else t.paint(.56, .41, .28))
    verge = np.clip(ramp(np.broadcast_to(sheet.z[:, None], ink.shape), 2.6, 5.5) * .9 + .12, 0, 1)
    for x, z in t.scatter(.16, verge * crowd, far=16):
        t.tuft(x, z, d.uniform(9, 24), d.integers(4, 9), t.paint(.62, .46, .22))
    for x, z in t.scatter(.22, 1 - crowd * .6, far=14):
        t.hatch(x, z, d.uniform(7, 13), d.integers(3, 8), d.uniform(1.7, 2.6))
    return tone, ink, t


def sand(sheet, seed, tide=9., earth=(.60, .56, .52)):
    """A strand: ripples, wet hollows, a tide line of weed and foam, shells, pebbles, driftwood and footprints."""
    tone = patches(sheet, seed, 7., 2.6, .13)
    crowd = even(sheet.noise(seed + 10, 3.4, 1.5, 2))
    z = np.broadcast_to(sheet.z[:, None], crowd.shape)
    line = tide + 1.1 * (sheet.line(seed + 40, 3.6, 3) * 2 - 1)
    wet = ramp(z - line, -.25, .5)
    tone = tone * (1 - .22 * wet)
    ink, lip = islands(sheet, seed + 12, .004 + .045 * even(sheet.noise(seed + 11, 5.5, 2.4, 2)) ** 2.2, 1.5, .45)
    tone = tone + .24 * lip
    scallop = line + .16 * np.abs(np.sin(sheet.x * 2.3 + 5 * sheet.line(seed + 41, 1.7))) ** .6
    foam = over(np.minimum(z - scallop, scallop + .05 + .16 * sheet.line(seed + 42, .9, 2) - z), 0)
    tone = tone + .55 * foam
    t = Things(sheet, seed + 60, earth)
    d = t.dice
    blown = even(sheet.noise(seed + 24, 4.2, 2.2, 2)) * (1 - wet)          # where wind and sea have left ripples
    for k, y in enumerate(np.arange(sheet.z.min(), sheet.z.max(), .36)):
        for x in np.arange(sheet.x0 + .42 * (k % 2), sheet.x1, .84):
            x, y_ = x + d.normal(0, .12), y + d.normal(0, .035)
            strong = float(sheet.at(blown, x, y_)) * 1.7 - .80
            if d.random() < strong:
                t.ripple(x, y_, d.uniform(46, 84) * (.6 + .5 * strong), d.uniform(3, 8.5), 1.2 + 2.2 * strong)
    along = np.exp(-((z - line) / .5) ** 2)
    for x, y in t.scatter(1.6, along * even(sheet.noise(seed + 43, 2.2, 3, 2)) ** 1.5):
        for _ in range(d.integers(1, 4)):
            t.root(x + d.normal(0, .12), y, d.uniform(16, 46), d.uniform(2, 3.6), t.paint(.17, .24, .20), 1)
    for _ in range(max(1, int((sheet.x1 - sheet.x0) / 16))):         # somebody walked here
        x, y, side = d.uniform(sheet.x0, sheet.x1 - 5), d.uniform(-.6, 3.6), 1
        for _ in range(d.integers(7, 15)):
            if sheet.z.min() < y < sheet.z.max():
                t.footprint(x, y + side * .17, d.uniform(21, 25))
            x, y, side = x + d.uniform(.42, .55), y + d.normal(0, .05), -side
    for x, y in t.scatter(.06, crowd):
        t.stalk(x, y, d.uniform(26, 80), d.normal(0, .35), d.uniform(2.6, 5.2), t.paint(.52, .45, .38) * d.uniform(.75, 1.1))
    for x, y in t.scatter(.8, crowd ** 2, far=13):
        w = 6 * np.exp(d.normal(.2, .5))
        t.stone(x, y, w, w * d.uniform(.42, .6), t.paint(*((.50, .52, .56) if d.random() < .6 else (.66, .58, .50))))
    for x, y in t.scatter(.2, crowd * .7 + along, far=12):
        t.shell(x, y, d.uniform(7, 15), t.paint(*((.86, .78, .70), (.80, .62, .58), (.70, .70, .74))[d.integers(3)]))
    for x, y in t.scatter(.07, crowd * (1 - wet), far=13):
        t.tuft(x, y, d.uniform(12, 30), d.integers(4, 8), t.paint(.40, .43, .34))
    for x, y in t.scatter(.10, 1 - crowd * .6, far=12):
        t.hatch(x, y, d.uniform(7, 12), d.integers(3, 6), d.uniform(1.5, 2.2))
    return tone, ink, t


def wood(sheet, seed, moss=.34, wet=.05, earth=(.40, .41, .38)):
    """The floor of a forest: moss, roots, fallen leaves, twigs, puddles, grass and small mushrooms."""
    tone = patches(sheet, seed, 5., 2.2, .15)[..., None] * np.ones(3, np.float32)
    crowd = even(sheet.noise(seed + 10, 2.8, 1.5, 2))
    ink, lip = islands(sheet, seed + 12, .012 + .11 * even(sheet.noise(seed + 11, 6., 2.4, 2)) ** 1.8, 1.3, .5)
    tone = tone + .30 * lip[..., None]
    curls = even(sheet.noise(seed + 30, 3.4, 1.5, 3) + .34 * sheet.noise(seed + 31, .26, .16, 1))
    green = over(curls, 1 - moss)
    under = np.clip(over(np.roll(curls, max(1, int(1.6 * sheet.fine)), 0), 1 - moss) - green, 0, 1)     # ink under its edge
    crown = np.clip(green - over(np.roll(curls, max(1, int(1.8 * sheet.fine)), 0), 1 - moss), 0, 1)
    tufts = over(even(sheet.noise(seed + 33, .17, .10, 2)), .80) * green                          # its pile
    tone = tone * (1 + green[..., None] * (np.array([.66, 1.02, .86]) - 1)) + (crown + .55 * tufts)[..., None] * np.array([.10, .30, .20])
    ink = np.maximum(ink * (1 - .8 * green), under * .9)
    water, bank, near, shine = pools(sheet, seed + 40, wet)
    tone = tone * (1 - water[..., None]) + water[..., None] * np.array([.42, .60, .66]) + shine[..., None] * water[..., None] * np.array([.5, .95, 1.])
    ink = np.maximum(ink * (1 - water), bank)
    tone = tone + .4 * near[..., None]
    t = Things(sheet, seed + 60, earth)
    d = t.dice
    dry = 1 - ndimage.maximum_filter(water, 5)
    for x, z in t.scatter(.050, dry):
        t.root(x, z, d.uniform(110, 330), d.uniform(5, 11), t.paint(.40, .31, .25))
    leaves = ((.24, .46, .40), (.62, .44, .18), (.50, .24, .17), (.34, .40, .24))
    for x, z in t.scatter(.85, crowd ** 1.6 * dry):
        kind = leaves[d.integers(4)]
        for _ in range(d.integers(1, 7)):
            t.leaf(x + d.normal(0, .26), z + d.normal(0, .20), d.uniform(12, 25), t.paint(*kind))
    for x, z in t.scatter(.28, dry):
        t.stalk(x, z, d.uniform(16, 50), d.normal(0, .5), d.uniform(1.5, 3.), t.paint(.42, .33, .27) * d.uniform(.75, 1.15))
    for x, z in t.scatter(.9, crowd ** 2.2 * dry, far=13):
        w = 6 * np.exp(d.normal(.2, .5))
        t.stone(x, z, w, w * d.uniform(.42, .6), t.paint(.47, .49, .48))
    for x, z in t.scatter(.26, green * .9 + .1, far=15):
        t.tuft(x, z, d.uniform(9, 25), d.integers(4, 9), t.paint(.24, .47, .38))
    for x, z in t.scatter(.20, 1 - crowd * .6, far=13):
        t.hatch(x, z, d.uniform(7, 13), d.integers(3, 8), d.uniform(1.7, 2.6))
    return tone, ink, t


def finish(sheet, light, tone, ink, things, haze=(6., 30., .6)):
    """The drawing in the light: its contrast fades into the haze between two depths."""
    colour, there = things.lying()
    paint = tone[..., None] if tone.ndim == 2 else tone
    paint = paint * (1 - ink[..., None]) + INK * ink[..., None]
    paint = paint * (1 - there) + colour * there
    return light * (1 + (paint - 1) * clear(sheet.z, haze)[:, None, None])


def clear(z, haze=(6., 30., .6)):
    return 1 - haze[2] * ramp(z, haze[0], haze[1])


class Floor:
    """The floor of a place: which triangles it is made of, the paper it is painted on, and the light that lies on it."""

    def __init__(self, place, bands, least=100.):
        """bands: (near, far, dots per pixel) of the papers, nearest first; least: how large a level surface must be."""
        self.place = place
        self.faces = _level(place, least)
        self.bands = []
        for near, far, fine in bands:
            mine = [(p, f[_between(p.points, f, near, far)]) for p, f in self.faces]
            mine = [(p, f) for p, f in mine if len(f)]
            x = np.concatenate([p.points[f.ravel(), 0] for p, f in mine])
            low = min(p.points[f.ravel(), 2].min() for p, f in mine)
            high = max(p.points[f.ravel(), 2].max() for p, f in mine)
            self.bands.append((Sheet(x.min(), x.max(), low, high, fine), mine))

    def light(self, band):
        """What lies on this paper: the light on the old floor, its colours without strokes and grain and with the holes under
        things filled in; and the floor's height. Both on a coarse paper of their own."""
        sheet, _ = self.bands[band]
        rough = Sheet(sheet.x0, sheet.x1, sheet.z.min(), sheet.z.max(), .5)
        old, there = _lay(self.place, rough, self.faces)
        known = ndimage.binary_erosion(there, iterations=1).astype(np.float32)
        weight = np.maximum(ndimage.gaussian_filter(known, (9, 40), mode='nearest'), 1e-4)
        out = []
        for c in range(4):
            wide = ndimage.gaussian_filter(old[..., c] * known, (9, 40), mode='nearest') / weight
            calm = np.where(known > 0, old[..., c], wide)
            if c < 3:
                calm = ndimage.percentile_filter(calm, 60, (5, 17), mode='nearest')
                calm = ndimage.gaussian_filter(calm, (2.5, 6), mode='nearest')
            out.append(calm)
        return rough, np.stack(out[:3], 2).astype(np.float32), out[3]


def enlarge(rough, picture, sheet):
    """A coarse paper's picture on a finer paper."""
    v = (sheet.rows - rough.top) * rough.fine - .5
    u = (sheet.x - rough.x0) * 100 * rough.fine - .5
    at = np.meshgrid(v, u, indexing='ij')
    return np.stack([ndimage.map_coordinates(picture[..., c], at, order=1, mode='nearest') for c in range(picture.shape[2])], 2)


def _between(points, faces, near, far):
    z = points[faces, 2].mean(1)
    return (z >= near) & (z < far)


def _joined(place):
    """All solid triangles of the place, and which of them hang together by their points."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    solid = [p for p in place.parts if p.solid]
    start = np.cumsum([0] + [len(p.points) for p in solid])
    points = np.concatenate([p.points for p in solid])
    same = np.unique(np.round(points, 3), axis=0, return_inverse=True)[1].ravel()
    faces = np.concatenate([p.faces + a for p, a in zip(solid, start)])
    joined = same[faces]
    edges = np.concatenate([joined[:, [0, 1]], joined[:, [1, 2]]])
    count, group = connected_components(coo_matrix((np.ones(len(edges)), edges.T), shape=(same.max() + 1,) * 2), directed=False)
    return points, faces, group[joined[:, 0]], count


def _level(place, least):
    """(part, triangles) of the wide, level surfaces close to the ground, joined by their points."""
    points, faces, group, count = _joined(place)
    a, b, c = (points[faces[:, k]] for k in range(3))
    across = np.cross(b - a, c - a)
    size = np.linalg.norm(across, axis=1) / 2
    level = np.abs(across[:, 1]) > 1.6 * size
    area = np.bincount(group, size * level, minlength=count)
    low, high = np.full(count, 1e9), np.full(count, -1e9)
    np.minimum.at(low, group, points[faces, 1].min(1))
    np.maximum.at(high, group, points[faces, 1].max(1))
    floor = ((area > least) & (low > -1) & (high < 1))[group]
    solid = [p for p in place.parts if p.solid]
    ends = np.cumsum([0] + [len(p.faces) for p in solid])
    return [(p, p.faces[floor[i:j]]) for p, i, j in zip(solid, ends, ends[1:]) if floor[i:j].any()]


def _lay(place, sheet, faces):
    """The old paint of these triangles and their height, laid flat on the paper, and where there is any."""
    import soft
    seen = soft.Picture(sheet.width, sheet.height)
    firsts = []
    for part, mine in faces:
        at = sheet.dots(part.points)
        firsts.append(seen.draw(np.column_stack([at, 50 - part.points[:, 1], np.ones(len(at))]), mine))
    out = np.zeros((sheet.height, sheet.width, 4), np.float32)
    for first, (part, mine) in zip(firsts, faces):
        here = (seen.face >= first) & (seen.face < first + len(mine))
        t = mine[seen.face[here] - first]
        b = seen.bary[here][:, :, None]
        uv = (part.uv[t] * b).sum(1)
        out[here, :3] = soft.sample(place.paint(part.image), uv[:, 0], 1 - uv[:, 1])[:, :3] / 255
        out[here, 3] = (part.points[t][:, :, 1] * b[:, :, 0]).sum(1)
    return out, seen.face >= 0


def contours(place, floor, far=14.):
    """Ink round the stones that lie on the floor: under each a dark shape a little larger than its foot, and behind its top
    edge another. Returns points and triangles, seen from above."""
    points, faces, group, count = _joined(place)
    corners = points[faces]
    low, high = np.full((count, 3), 1e9), np.full((count, 3), -1e9)
    for c in range(3):
        np.minimum.at(low, group, corners[:, c])
        np.maximum.at(high, group, corners[:, c])
    size = high - low
    stones = (size[:, 0] < 2.2) & (size[:, 0] > .10) & (size[:, 1] < .45) & (size[:, 1] < .55 * size[:, 0]) & (size[:, 2] < 2.2) \
        & (low[:, 1] > -.35) & (high[:, 1] < .7) & (high[:, 2] < far) & (size[:, 2] > .06)
    order = np.argsort(group, kind='stable')
    starts = np.searchsorted(group[order], np.arange(count + 1))
    out_points, out_faces, at = [], [], 0
    for g in np.where(stones)[0]:
        p = np.unique(corners[order[starts[g]:starts[g + 1]]].reshape(-1, 3), axis=0)
        line = .012 + .009 * min(size[g, 0], 1.)
        for back in (False, True):
            rim = p[p[:, 1] > high[g, 1] - .45 * size[g, 1]] if back else p[p[:, 1] < low[g, 1] + .45 * size[g, 1]]
            edge = _around(rim)
            if edge is None:
                continue
            middle = edge.mean(0)
            away = edge[:, [0, 2]] - middle[[0, 2]]
            away /= np.maximum(np.linalg.norm(away, axis=1, keepdims=True), 1e-6)
            near = float(middle[2] + 23) / 23
            grown = edge.copy()
            grown[:, [0, 2]] += away * [line * near, line * near * near * 4.4]          # as thick up as across, on the screen
            if back:
                far_side = edge[:, 2] > middle[2] - .1 * size[g, 2]
                edge[:, 1] -= .004
                grown[:, 1] = edge[:, 1]
            else:
                far_side = np.ones(len(edge), bool)
                edge[:, 1] = grown[:, 1] = low[g, 1] + .010
                edge[:, [0, 2]] = middle[[0, 2]] + (edge[:, [0, 2]] - middle[[0, 2]]) * .8
            n = len(edge)
            i = np.arange(n)
            j = (i + 1) % n
            i, j = i[far_side[i] & far_side[j]], j[far_side[i] & far_side[j]]
            out_points += [edge, grown]
            out_faces.append(np.concatenate([np.column_stack([i, i + n, j]), np.column_stack([j, i + n, j + n])]) + at)
            at += 2 * n
    if not out_faces:
        return np.zeros((0, 3)), np.zeros((0, 3), int)
    points, faces = np.concatenate(out_points), np.concatenate(out_faces)
    a, b, c = (points[faces[:, k]][:, [0, 2]] for k in range(3))
    turn = (b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0]
    faces[turn < 0] = faces[turn < 0][:, [0, 2, 1]]         # all look up
    return points, faces


def _around(points):
    """Those of the points that lie on the convex outline seen from above, in order."""
    from scipy.spatial import ConvexHull, QhullError
    try:
        return points[ConvexHull(points[:, [0, 2]]).vertices[::-1]].copy()
    except (QhullError, ValueError, IndexError):
        return None


def slabs(sheet, seed, wide=2.5, deep=1.75, worn=.35, glow=0., tone=(.175, .18, .225)):
    """The floor of a black church: great slabs in rows, joints of ink with a pale lip, cracks; and where light comes up
    through them. Gives paint, ink, small things, that light (0 to 1) and how much each spot mirrors."""
    dice = np.random.default_rng(seed)
    h, w = sheet.height, sheet.width
    far = (sheet.z + 23)[:, None]
    side, down = (2300 / far).astype(np.float32), (NEAR / far ** 2).astype(np.float32)          # pixels of the picture to a unit
    x = sheet.x[None].astype(np.float32) + .07 * (sheet.noise(seed + 1, 1.7, .9, 2) - .5)
    z = sheet.z[:, None].astype(np.float32) + .09 * (sheet.noise(seed + 2, 2.6, 1.2, 2) - .5)
    course = np.floor((z + 40) / deep).astype(np.int32)
    into = (z + 40) / deep - course
    row_gap = np.minimum(into, 1 - into) * deep * down
    shade, col_gap, near_edge = np.ones((h, w), np.float32), np.full((h, w), 99., np.float32), np.zeros((h, w), np.float32)
    lean, sheen = np.zeros((h, w), np.float32), np.ones((h, w), np.float32)
    for c in range(course.min(), course.max() + 1):
        lines = np.flatnonzero((course == c).any(1))
        if not len(lines):
            continue
        a, b = lines[0], lines[-1] + 1
        mine = course[a:b] == c
        d = np.random.default_rng((seed, c + 500))
        joints = sheet.x0 - 6 + np.cumsum(d.uniform(.62, 1.4, int((sheet.x1 - sheet.x0 + 14) / wide / .62)) * wide)
        k = np.clip(np.searchsorted(joints, x[a:b].ravel()).reshape(x[a:b].shape), 1, len(joints) - 1)
        left, right = joints[k - 1], joints[k]
        shade[a:b][mine] = (d.uniform(.74, 1.24, len(joints)) * np.where(d.random(len(joints)) < .12, .62, 1.))[k][mine]
        lean[a:b][mine] = ((x[a:b] - left) / (right - left) * d.uniform(-.24, .24, len(joints))[k])[mine]
        sheen[a:b][mine] = d.uniform(.45, 1.25, len(joints))[k][mine]
        col_gap[a:b][mine] = (np.minimum(x[a:b] - left, right - x[a:b]) * side[a:b])[mine]
        near_edge[a:b][mine] = (x[a:b] - left < right - x[a:b])[mine]
    gap = np.minimum(row_gap, col_gap)
    pen = 1.15 + 1.5 * sheet.noise(seed + 3, .8, .5, 2)                                         # how wide the ink runs
    ink = np.clip(pen + .5 - gap, 0, 1)
    lip = np.clip(1.1 - np.abs(gap - pen - 1.5), 0, 1) * ((into > .5) & (row_gap <= col_gap) | (near_edge > 0) & (col_gap < row_gap))
    lip = lip * over(sheet.noise(seed + 4, .5, .4, 2), .43, 6.)
    veins = np.abs(sheet.noise(seed + 5, 3.1, 1.9, 4, bent=.8) - .5)
    where = ramp(sheet.noise(seed + 6, 5.5, 3.2, 2), .60 - .35 * worn, .80 - .30 * worn)
    grain = np.sqrt(sum(g * g for g in np.gradient(veins))) + 1e-5
    crack = np.clip(1.35 * where - veins / grain / sheet.fine, 0, 1)
    paint = patches(sheet, seed + 7, 4.2, 1.9, .20) * shade * (1 + lean)
    paint = paint[..., None] * np.array(tone, np.float32)
    paint = paint + (lip * .30)[..., None] * np.array([.80, .92, 1.2], np.float32)
    scratch = over(sheet.noise(seed + 8, .9, .035, 1) * sheet.noise(seed + 9, 2.4, 1.5, 2), .50, 3.) * .5
    paint = paint * (1 - .35 * scratch[..., None])
    ink = np.maximum(ink, crack)
    t = Things(sheet, seed + 60, np.array(tone))
    d = t.dice
    for px, pz in t.scatter(.16, where, far=16):
        s = 5 * np.exp(d.normal(.2, .55))
        t.stone(px, pz, s, s * d.uniform(.45, .7), t.paint(*(v * 1.5 for v in tone)))
    for px, pz in t.scatter(.22, 1 - where * .5, far=13):
        t.hatch(px, pz, d.uniform(7, 15), d.integers(3, 7), d.uniform(1.4, 2.3))
    burn = np.zeros((h, w), np.float32)
    if glow:
        heat = ramp(sheet.noise(seed + 11, 7.5, 4., 2), .62 - .3 * glow, .78 - .2 * glow)
        core = np.maximum(np.clip(1.3 - row_gap, 0, 1), np.clip(1.3 - col_gap, 0, 1)) * over(sheet.noise(seed + 12, 1.1, .8, 2), .40, 8.)
        core = np.maximum(core, crack)
        halo = ndimage.gaussian_filter(core, (2.2 * sheet.fine, 5 * sheet.fine)) * 1.9 + ndimage.gaussian_filter(core, (7 * sheet.fine, 17 * sheet.fine)) * 1.6
        burn = np.clip(heat * (core * .95 + halo * .55), 0, 1.2)
        ink = ink * (1 - np.clip(heat * core, 0, 1) * .8)
    return paint, ink, t, burn, sheen * (1 - ink) * (1 - .55 * where)


def torn(sheet, body, warm, seed, gap=.085, reach=.34):
    """A floor (linear light) whose two ends have come apart from what lay there: a ragged gap, the light from below in it and on its lips. Two of them, end to end, meet in one crack."""
    dice = np.random.default_rng(seed + 501)
    z = sheet.z
    for end, away in ((sheet.x0, sheet.x[None] - sheet.x0), (sheet.x1, sheet.x1 - sheet.x[None])):
        # the lip goes in and out in short straight breaks, as stone does
        marks = np.cumsum(dice.uniform(.10, .55, 64)) - 5.
        deep = np.interp(z, marks, dice.random(64) ** 1.6 * gap * 2.4 + gap * .3)[:, None]
        inside = np.clip((deep - away) * 100 * sheet.fine / 2.2 + .5, 0, 1)[..., None]
        line = np.clip((deep + .028 - away) * 100 * sheet.fine / 2.2 + .5, 0, 1)[..., None]
        lit = np.exp(-np.clip(away - deep, 0, None) / reach)[..., None]
        body = body * (1 + 1.2 * lit * warm) + warm * lit ** 2 * .10
        body = body * (1 - line) + line * .004
        body = body * (1 - inside) + inside * warm * (.16 + .30 * np.clip(1 - away / np.maximum(deep, 1e-3), 0, 1))[..., None]
    return body


def hide(sheet, seed, ropes=3.4, wet=.45, glow=0., tone=(.275, .108, .112), fat=(.40, .235, .185), deep=(.150, .048, .082)):
    """The floor of a belly: sinews lying side by side under a skin, ink in the folds between them, pale fat here and dark
    blood there, blisters, and wet places. Gives what `slabs` gives."""
    h, w = sheet.height, sheet.width
    # The sinews follow the heights of a gentle country: between two of its contour lines lies one of them.
    land = sheet.noise(seed + 1, 4.6, 2.3, 3, bent=1.6) + .10 * sheet.noise(seed + 2, 1.1, .5, 2)
    bands = even(land) * ropes * (sheet.bottom - sheet.top) / 220
    gy, gx = np.gradient(bands)
    slope = np.sqrt(gx * gx + gy * gy) + 1e-6
    into = bands - np.floor(bands)
    rope = np.floor(bands).astype(np.int32) % 97
    gap = np.minimum(into, 1 - into) / slope / sheet.fine                                      # pixels of the picture to the next fold
    pen = .75 + 1.9 * sheet.noise(seed + 3, .9, .4, 2) ** 1.4
    ink = np.clip(pen + .5 - gap, 0, 1)
    up = np.where(gy > 0, into, 1 - into)                                                      # 0 at the fold away from the eye, 1 at the near one
    lip = np.clip(1.3 - np.abs((up / slope / sheet.fine) - pen - 2.1), 0, 1) * over(sheet.noise(seed + 4, .8, .4, 2), .47, 5.)
    dice = np.random.default_rng(seed)
    each = dice.uniform(.78, 1.20, 97).astype(np.float32)[rope]
    swell = .74 + .42 * np.sqrt(np.clip(1 - (2 * np.clip(up, 0, 1) - .72) ** 2, 0, 1))
    pale = over(even(sheet.noise(seed + 5, 3.4, 1.5, 3, bent=.5)), .80, 9.) * .8
    dark = over(even(sheet.noise(seed + 6, 4.6, 1.9, 3, bent=.6)), .64, 11.) * .9
    paint = np.array(tone, np.float32)[None, None] * (1 - pale - dark * (1 - pale))[..., None]
    paint = paint + np.array(fat, np.float32) * pale[..., None] + np.array(deep, np.float32) * (dark * (1 - pale))[..., None]
    paint = paint * (each * swell * patches(sheet, seed + 7, 3.1, 1.2, .13))[..., None]
    paint = paint + (lip * .26)[..., None] * np.array([1.25, .84, .80], np.float32)
    # strokes across the sinews, as an inker rounds them
    across = np.abs(((sheet.x[None] * 5.2 + 2.4 * sheet.noise(seed + 8, .9, .5, 2)) % 1) - .5) * 2
    hatch = over(across, .74, 1.6) * over(up, .60, 3.) * over(sheet.noise(seed + 9, 1.6, .7, 2), .55, 6.) * (1 - np.clip(sheet.z[:, None] / 16, 0, 1))
    ink = np.maximum(ink, hatch * .8)
    t = Things(sheet, seed + 60, np.array(tone))
    d = t.dice
    for px, pz in t.scatter(.15, np.clip(.25 + pale, 0, 1), far=14):                           # blisters
        s = 5 * np.exp(d.normal(.45, .5))
        t.stone(px, pz, s, s * d.uniform(.55, .8), t.paint(*(c * d.uniform(1.05, 1.4) for c in (fat if d.random() < .5 else tone))))
    water = over(even(sheet.noise(seed + 10, 3.3, 1.2, 2, bent=.4)), 1 - wet * .6, 4.)
    burn = np.zeros((h, w), np.float32)
    if glow:
        heat = ramp(sheet.noise(seed + 11, 6.5, 3.4, 2), .66 - .3 * glow, .84 - .2 * glow)
        core = np.clip(1.7 - gap, 0, 1) * over(sheet.noise(seed + 12, 1.4, .9, 2), .50, 8.) * clear(sheet.z, (9., 26., .92))[:, None]
        halo = ndimage.gaussian_filter(core, (1.8 * sheet.fine, 4 * sheet.fine)) * 1.2 + ndimage.gaussian_filter(core, (6 * sheet.fine, 14 * sheet.fine)) * .7
        burn = np.clip(heat * (core * .75 + halo * .5), 0, .9)
        ink = ink * (1 - np.clip(heat * core, 0, 1) * .75)
    sheen = (.35 + 1.25 * water) * (1 - ink * .8)
    return paint, ink, t, burn, sheen


def soil(sheet, seed, of='dirt', bright=1., gleam=.10, earth=None, **how):
    """Open ground (`dirt`, `sand` or `wood`) for a stage, which wants a floor's own paint and not a factor of its light."""
    tone, ink, t = globals()[of](sheet, seed, **how)
    paint = (tone[..., None] if tone.ndim == 2 else tone) * np.asarray(t.earth if earth is None else earth, np.float32) * bright
    if earth is not None:
        t.earth = np.asarray(earth, float)
    return paint.astype(np.float32), ink, t, np.zeros(ink.shape, np.float32), np.full(ink.shape, gleam, np.float32) * (1 - ink)


def _cells(sheet, seed, wide, deep, loose=.34, bent=.10):
    """Stones that lie side by side, none like another: for every dot the number of its stone, how far (in pixels of the picture) it is to
    the joint, and where in the stone it lies (-1 to 1: left to right, near to far)."""
    from scipy.spatial import cKDTree
    d = np.random.default_rng(seed)
    low, high = float(sheet.z.min()) - 2 * deep, float(sheet.z.max()) + 2 * deep
    rows, columns = int((high - low) / deep) + 1, int((sheet.x1 - sheet.x0) / wide) + 5
    j, i = np.mgrid[:rows, :columns]
    x = sheet.x0 - 2 * wide + (i + .5 * (j % 2) + d.uniform(-loose, loose, i.shape)) * wide
    z = low + (j + d.uniform(-loose, loose, i.shape)) * deep
    tree = cKDTree(np.column_stack([x.ravel() / wide, z.ravel() / deep]))
    px = sheet.x[None] + bent * wide * (sheet.noise(seed + 1, wide * 1.1, deep * 1.1, 2) - .5) * 2
    pz = sheet.z[:, None] + bent * deep * (sheet.noise(seed + 2, wide * 1.1, deep * 1.1, 2) - .5) * 2
    far, which = tree.query(np.column_stack([(px / wide).ravel(), (pz / deep).ravel()]).astype(np.float32), k=2, workers=-1)
    edge = (far[:, 1] - far[:, 0]).reshape(px.shape).astype(np.float32)
    gy, gx = np.gradient(edge)
    gap = edge / (np.sqrt(gx * gx + gy * gy) + 1e-5) / sheet.fine
    mine = which[:, 0].reshape(px.shape)
    return mine, gap, ((px - x.ravel()[mine]) / wide * 2).astype(np.float32), ((pz - z.ravel()[mine]) / deep * 2).astype(np.float32), len(x.ravel())


def cobbles(sheet, seed, wide=.74, deep=.62, tone=(.36, .305, .275), worn=.3, wet=.3, glow=0., litter=1.):
    """A street: rounded stones in the dirt, each with its own shade, ink between them, light on the edge away from us."""
    mine, gap, across, along, count = _cells(sheet, seed, wide, deep)
    d = np.random.default_rng(seed + 7)
    shade = (d.uniform(.72, 1.22, count) * np.where(d.random(count) < .10, .66, 1.))[mine].astype(np.float32)
    warm = d.normal(0, .045, count)[mine].astype(np.float32)
    pen = 1.5 + 2.6 * sheet.noise(seed + 3, .7, .4, 2)
    ink = np.clip(pen + .5 - gap, 0, 1)
    dome = np.clip(1.02 + .20 * along - .10 * across - .16 * np.clip(across ** 2 + along ** 2 - .5, 0, 1), .6, 1.3)
    paint = np.array(tone, np.float32) * (shade * dome * patches(sheet, seed + 5, 5.4, 2.1, .13))[..., None]
    paint = paint * (1 + warm[..., None] * np.array([1., .1, -1.], np.float32))
    lip = np.clip(1.5 - np.abs(gap - pen - 1.7), 0, 1) * over(along, .18, 6.) * over(sheet.noise(seed + 6, .5, .3, 2), .40, 6.)
    paint = paint + (lip * .16)[..., None] * np.array([1.1, 1.02, .96], np.float32)
    low = np.clip(1.6 - np.abs(gap - pen - 1.8), 0, 1) * over(-along, .25, 6.)
    paint = paint * (1 - .30 * low[..., None])
    scratch = over(sheet.noise(seed + 8, .34, .030, 1) * sheet.noise(seed + 9, 1.4, .8, 2), .47, 3.) * (gap > 5)
    ink = np.maximum(ink, scratch * .55)
    gone = over(even(sheet.noise(seed + 10, 3.6, 1.5, 3, bent=.5)), 1 - .28 * worn, 6.)              # where the stones lie under dirt
    paint = paint * (1 - .52 * gone[..., None])
    ink = ink * (1 - .55 * gone)
    t = Things(sheet, seed + 60, np.array(tone))
    d = t.dice
    for px, pz in t.scatter(.22 * litter, None, far=14):
        s = 5 * np.exp(d.normal(.25, .5))
        t.stone(px, pz, s, s * d.uniform(.45, .65), t.paint(*(v * d.uniform(1.05, 1.5) for v in tone)))
    for px, pz in t.scatter(.10 * litter, gone, far=13):
        t.hatch(px, pz, d.uniform(6, 12), d.integers(3, 6), d.uniform(1.4, 2.2))
    burn = np.zeros(ink.shape, np.float32)
    if glow:
        heat = ramp(sheet.noise(seed + 11, 6.5, 3.4, 2), .64 - .3 * glow, .80 - .2 * glow)
        core = np.clip(2.2 - gap, 0, 1) * over(sheet.noise(seed + 12, 1.1, .8, 2), .42, 8.)
        halo = ndimage.gaussian_filter(core, (2 * sheet.fine, 4 * sheet.fine)) * 1.3
        burn = np.clip(heat * (core * .9 + halo * .5), 0, 1.1)
        ink = ink * (1 - np.clip(heat * core, 0, 1) * .8)
    water = over(even(sheet.noise(seed + 13, 2.7, 1.1, 2, bent=.4)), 1 - wet * .5, 5.)
    return paint, ink, t, burn, (.30 + 1.1 * water) * (1 - ink) * (1 - .6 * gone)


def planks(sheet, seed, wide=.62, long=4.6, tone=(.345, .285, .235), along='z', gaps=.35, moss=0., litter=1.):
    """Boards, running away from us (along 'z') or from side to side ('x'): grain in ink, nails, gaps, worn ends."""
    d = np.random.default_rng(seed)
    x, z = np.broadcast_to(sheet.x[None], (sheet.height, sheet.width)), np.broadcast_to(sheet.z[:, None], (sheet.height, sheet.width))
    side, run = (x, z) if along == 'z' else (z, x)
    wide = wide if along == 'z' else wide * .85
    low, high = float(side.min()), float(side.max())
    side = side + .035 * (sheet.noise(seed + 1, 3. if along == 'x' else .8, 3., 2) - .5)
    seams = low - wide + np.concatenate([[0], np.cumsum(d.uniform(.72, 1.3, int((high - low) / wide / .72) + 6) * wide)])
    board = np.clip(np.searchsorted(seams, side.ravel()).reshape(side.shape) - 1, 0, len(seams) - 2)
    count = len(seams)
    start = d.uniform(0, long, count)[board]
    piece = np.floor((run + 60 + start) / long).astype(np.int64)
    into = (run + 60 + start) - piece * long
    end = np.minimum(into, long - into)
    mine = (board * 37 + piece * 101) % 4096
    each = d.uniform(.74, 1.22, 4096) * np.where(d.random(4096) < .08, .6, 1.)
    left, right = side - seams[board], seams[board + 1] - side
    far = (sheet.z + 23)[:, None]
    sx, sz = 2300 / far, NEAR / far ** 2                                                              # pixels of the picture to a unit
    cross, length = (sx, sz) if along == 'z' else (sz, sx)
    gap = np.minimum(np.minimum(left, right) * cross, end * length)
    pen = .9 + 2.4 * gaps * sheet.noise(seed + 2, *((.5, 2.4) if along == 'z' else (2.4, .5)), 2)
    ink = np.clip(pen + .5 - gap, 0, 1)
    grain = sheet.noise(seed + 3, *((.055, 2.2) if along == 'z' else (2.2, .06)), 2)
    knot = sheet.noise(seed + 4, *((.22, .9) if along == 'z' else (1.4, .16)), 2)
    veins = over(grain, .68, 2.2) * over(knot, .42, 5.)
    paint = np.array(tone, np.float32) * (each[mine] * patches(sheet, seed + 5, 3.8, 2.2, .10) * (.93 + .16 * grain))[..., None].astype(np.float32)
    ink = np.maximum(ink, veins * .62)
    lit = np.clip(1.4 - np.abs(left * cross - pen - 1.6), 0, 1) * over(sheet.noise(seed + 6, .8, 1.1, 2), .42, 6.)
    paint = paint + (lit * .17)[..., None] * np.array([1.05, 1., .92], np.float32)
    nails = np.zeros(ink.shape, np.float32)
    for off in (.12, .30):
        for a in (.22, .78):
            u = (left - (seams[board + 1] - seams[board]) * a) * cross
            v = (end - off * 1.2) * length
            nails = np.maximum(nails, np.clip(1.9 - np.hypot(u, v), 0, 1))
    ink = np.maximum(ink, nails * (sheet.z[:, None] < 12))
    if moss:
        curls = even(sheet.noise(seed + 30, 2.6, 1.3, 3) + .3 * sheet.noise(seed + 31, .24, .16, 1))
        green = over(curls, 1 - moss)
        paint = paint * (1 + green[..., None] * (np.array([.62, .98, .84], np.float32) - 1))
        ink = np.maximum(ink * (1 - .6 * green), np.clip(over(np.roll(curls, max(1, int(1.6 * sheet.fine)), 0), 1 - moss) - green, 0, 1) * .8)
    t = Things(sheet, seed + 60, np.array(tone))
    d = t.dice
    for px, pz in t.scatter(.30 * litter, None, far=13):
        t.stalk(px, pz, d.uniform(10, 30), d.normal(0, .6), d.uniform(1.1, 2.2), t.paint(*(v * d.uniform(1.0, 1.7) for v in tone)))
    for px, pz in t.scatter(.10 * litter, None, far=12):
        s = 4.5 * np.exp(d.normal(.2, .5))
        t.stone(px, pz, s, s * d.uniform(.45, .65), t.paint(*(v * 1.3 for v in tone)))
    return paint, ink, t, np.zeros(ink.shape, np.float32), (.30 + .5 * over(sheet.noise(seed + 9, 2.4, 1.3, 2), .55, 8.)) * (1 - ink)
