"""Draws the icons of Sir Vilhelm's own skills in the manner of DD2's: a few flat colours, a thick black outline, a soft
black halo, no ground. Everything here is drawn from points; no picture of a game goes in.

    python skillicons.py <folder>      writes vilhelm.<skill>.png for all eight
"""
import math, os, random, sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

SIDE, WORK = 256, 1024          # pixels of a finished icon, and of the sheet it is drawn on
K = WORK / 450.0                # the drawings below are measured on DD2's 450 x 450 sheet

STEEL = ((190, 188, 184), (134, 132, 135), (84, 82, 91))
ONYX = ((104, 99, 122), (58, 53, 74), (30, 27, 41))
FLAME = ((172, 152, 209), (98, 74, 142), (55, 39, 86), (30, 21, 49))
GOLD = ((190, 156, 88), (145, 97, 48), (88, 52, 36))
LEATHER = (107, 66, 42)
BLACK = (0, 0, 0)


class Sheet:
    def __init__(self):
        self.colour = Image.new('RGB', (WORK, WORK), BLACK)
        self.mask = Image.new('L', (WORK, WORK), 0)

    def shape(self, points, colour, edge=0):
        """A flat shape; `edge` is the black line drawn round it, inside the drawing."""
        points = [(x * K, y * K) for x, y in points]
        if edge:
            for d in (ImageDraw.Draw(self.colour), ImageDraw.Draw(self.mask)):
                black = d.im.mode == 'RGB'
                d.line(points + points[:2], fill=BLACK if black else 255, width=int(edge * 2 * K), joint='curve')
        ImageDraw.Draw(self.colour).polygon(points, fill=colour)
        ImageDraw.Draw(self.mask).polygon(points, fill=255)

    def line(self, points, colour, width):
        points = [(x * K, y * K) for x, y in points]
        ImageDraw.Draw(self.colour).line(points, fill=colour, width=int(width * K), joint='curve')
        ImageDraw.Draw(self.mask).line(points, fill=255, width=int(width * K), joint='curve')

    def finish(self, outline=9.0, halo=11.0):
        """Brought to the middle of the sheet, the black outline round everything, the halo round that, light from above, a
        little grain, and down to size."""
        left, top, right, bottom = self.mask.getbbox()
        room = WORK * .86
        scale = min(room / (right - left), room / (bottom - top))
        size = (int((right - left) * scale), int((bottom - top) * scale))
        at = ((WORK - size[0]) // 2, (WORK - size[1]) // 2)
        for name, ground in (('colour', BLACK), ('mask', 0)):
            was = getattr(self, name)
            now = Image.new(was.mode, (WORK, WORK), ground)
            now.paste(was.crop((left, top, right, bottom)).resize(size, Image.LANCZOS), at)
            setattr(self, name, now)
        wide = self.mask
        for _ in range(int(round(outline * K / 4))):
            wide = wide.filter(ImageFilter.MaxFilter(9))
        wide = wide.filter(ImageFilter.GaussianBlur(1.6 * K / 2)).point(lambda v: max(0, min(255, (v - 96) * 4)))
        glow = wide.resize((WORK // 4, WORK // 4)).filter(ImageFilter.GaussianBlur(halo * K / 4)).resize((WORK, WORK))
        alpha = ImageChops.lighter(wide, glow.point(lambda v: int(v * .8)))
        inside = Image.composite(self.colour, Image.new('RGB', (WORK, WORK), BLACK), self.mask)
        small = np.asarray(inside.resize((SIDE, SIDE), Image.LANCZOS)).astype(np.int16)
        grain = np.random.default_rng(5).normal(0, 1, (SIDE, SIDE, 1))
        light = np.linspace(1.06, .66, SIDE).reshape(SIDE, 1, 1) * np.array([1, 1, 1]).reshape(1, 1, 3) + np.linspace(0, .10, SIDE).reshape(SIDE, 1, 1) * np.array([-.2, 0, 1]).reshape(1, 1, 3)
        small = np.clip(small * light * (1 + grain * .03), 0, 255).astype(np.uint8)
        out = Image.fromarray(small, 'RGB')
        out.putalpha(alpha.resize((SIDE, SIDE), Image.LANCZOS))
        return out


# ---- parts -----------------------------------------------------------------------------------------------------------

def turned(points, angle, at=(225, 225), size=1.0):
    c, s = math.cos(math.radians(angle)), math.sin(math.radians(angle))
    return [(at[0] + size * (x * c - y * s), at[1] + size * (x * s + y * c)) for x, y in points]


def tongue(x, y, wide, tall, lean):
    """One tongue of fire: a full belly and a tip that bends to one side."""
    left = [(-.5, 0), (-.62, -.18), (-.55, -.38), (-.36, -.58), (-.20, -.78), (0, -1)]
    right = [(.10, -.80), (.14, -.62), (.34, -.44), (.52, -.24), (.5, 0)]
    return [(x + px * wide + lean * tall * (py * py), y + py * tall) for px, py in left + right]


def blaze(sheet, along, tall, wide, seed, lean=.18, tones=FLAME, spread=1.0, up=None):
    """Tongues of fire along a line, darkest and tallest behind. `up`: which way they burn, in degrees from straight up."""
    dice = random.Random(seed)
    for depth, (tone, high, broad) in enumerate(((tones[2], 1.0, 1.0), (tones[1], .74, .74), (tones[0], .44, .42))):
        for i, (x, y) in enumerate(along):
            t = tall * high * dice.uniform(.72, 1.12)
            points = tongue(0, 0, wide * broad * dice.uniform(.85, 1.1), t, lean * dice.uniform(.3, 1.5))
            turn = (up(i) if callable(up) else up or 0) + dice.uniform(-7, 7) * spread
            sheet.shape(turned(points, turn, (x + dice.uniform(-3, 3) * depth, y)), tone)


def curve(points, count=24):
    """A smooth line through points."""
    points = [points[0]] + list(points) + [points[-1]]
    out = []
    for i in range(1, len(points) - 2):
        p0, p1, p2, p3 = points[i - 1:i + 3]
        for k in range(count):
            t = k / count
            out.append(tuple(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                             for a, b, c, d in zip(p0, p1, p2, p3)))
    return out + [points[-1]]


def ribbon(line, wide):
    """A band round a line; `wide(t)` is its half width at the share t of its length."""
    left, right = [], []
    for i, (x, y) in enumerate(line):
        a, b = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        n = math.hypot(dx, dy) or 1
        w = wide(i / (len(line) - 1))
        left.append((x - dy / n * w, y + dx / n * w)); right.append((x + dy / n * w, y - dx / n * w))
    return left + right[::-1]


def sword(sheet, at, angle, size=1.0, light=True):
    """The Onyx Blade, its point up when the angle is 0: a black blade with a pale notched edge, a hooked guard, a long grip."""
    def put(points, colour, edge=0): sheet.shape(turned(points, angle, at, size), colour, edge)
    notches = [(-15, 60), (-19, 30), (-13, 22), (-18, -10), (-12, -20), (-17, -56), (-11, -66), (-15, -104), (-9, -116), (-8, -150), (0, -190)]
    put(notches + [(9, -150), (12, -116), (12, 60)], ONYX[1], 5)
    put(notches + [(-2, -150), (-4, -60), (-5, 60)], STEEL[0] if light else FLAME[0])
    put([(4, -160), (9, -146), (12, -116), (12, 60), (3, 60)], ONYX[2])
    put([(-52, 50), (-34, 62), (0, 58), (34, 62), (52, 50), (46, 78), (14, 80), (-14, 80), (-46, 78)], STEEL[1], 4)
    put([(-46, 60), (-30, 67), (0, 64), (0, 74), (-40, 74)], STEEL[0])
    put([(-8, 80), (8, 80), (8, 146), (-8, 146)], LEATHER, 4)
    for y in (92, 108, 124): put([(-8, y), (8, y - 7), (8, y - 2), (-8, y + 5)], BLACK)
    put([(-13, 146), (13, 146), (10, 166), (-10, 166)], STEEL[2], 4)


def gauntlet(sheet, at, angle, size=1.0, tones=STEEL):
    """An open hand in plate, the palm to the viewer and the fingers spread upwards."""
    def put(points, colour, edge=0): sheet.shape(turned(points, angle, at, size), colour, edge)
    put([(-34, 96), (34, 96), (52, 176), (-52, 176)], tones[1], 5)
    put([(-34, 96), (-6, 96), (-12, 176), (-52, 176)], tones[0])
    put([(-46, 128), (48, 128), (50, 138), (-49, 138)], BLACK)
    put([(-46, 6), (-22, -8), (24, -8), (44, 8), (38, 74), (26, 100), (-26, 100), (-42, 70)], tones[1], 5)
    put([(-46, 6), (-22, -8), (0, -8), (-10, 40), (-14, 98), (-26, 100), (-42, 70)], tones[0])
    fingers = (((-36, 2), -24, 62), ((-12, -8), -8, 78), ((14, -8), 7, 74), ((36, 2), 22, 58))
    for (x, y), lean, long in fingers:
        def part(points): return [(x + p * math.cos(math.radians(lean)) - q * math.sin(math.radians(lean)), y + p * math.sin(math.radians(lean)) + q * math.cos(math.radians(lean))) for p, q in points]
        put(part([(-12, 4), (12, 4), (12, -long * .5), (-12, -long * .5)]), tones[1], 4.5)
        put(part([(-12, 4), (0, 4), (0, -long * .5), (-12, -long * .5)]), tones[0])
        put(part([(-11, -long * .55), (11, -long * .55), (8, -long * .92), (0, -long * 1.22), (-9, -long * .9)]), tones[1], 4.5)
        put(part([(-11, -long * .55), (0, -long * .55), (0, -long * 1.22), (-9, -long * .9)]), tones[0])
    put([(-42, 66), (-50, 34), (-78, 8), (-92, 14), (-86, 34), (-64, 58), (-40, 92)], tones[1], 5)
    put([(-78, 8), (-92, 14), (-86, 34), (-70, 50), (-66, 30)], tones[0])


# ---- the eight -------------------------------------------------------------------------------------------------------

def slash(s):
    trail = curve([(46, 250), (92, 120), (214, 48), (352, 62)])
    s.shape(ribbon(trail, lambda t: 4 + 54 * math.sin(math.pi * min(1, t * 1.05)) ** 1.3), FLAME[2])
    s.shape(ribbon([(x + 10, y + 14) for x, y in trail], lambda t: 2 + 32 * math.sin(math.pi * t) ** 1.4), FLAME[1])
    s.shape(ribbon([(x + 18, y + 26) for x, y in trail], lambda t: 1 + 12 * math.sin(math.pi * t) ** 1.6), FLAME[0])
    sword(s, (232, 236), 48, 1.12)


def sweep(s):
    base = curve([(44, 262), (120, 318), (236, 330), (352, 292), (408, 214)], 5)
    blaze(s, base[::2], 176, 74, 11, lean=.16, up=lambda i: -16 + 5 * i)
    arc = curve([(40, 268), (120, 330), (236, 344), (356, 304), (418, 214)])
    s.shape(ribbon(arc, lambda t: 3 + 17 * math.sin(math.pi * t) ** .8), BLACK)
    s.shape(ribbon([(x, y + 6) for x, y in arc], lambda t: 1 + 8 * math.sin(math.pi * t) ** .8), STEEL[0])
    s.shape(ribbon([(x * .86 + 40, y * .8 + 116) for x, y in arc], lambda t: 1 + 5 * math.sin(math.pi * t)), STEEL[1])


def heal(s):
    for i, turn in enumerate(range(-78, 79, 13)):
        long = 196 if i % 2 == 0 else 150
        s.shape(turned([(-9, -40), (9, -40), (15, -long), (0, -long - 26), (-15, -long)], turn, (225, 262)), GOLD[1 if i % 2 == 0 else 2])
        s.shape(turned([(-5, -60), (4, -60), (6, -long + 16), (0, -long), (-7, -long + 16)], turn, (225, 262)), GOLD[0 if i % 2 == 0 else 1])
    s.shape([(70, 392), (112, 352), (170, 340), (225, 334), (286, 342), (340, 356), (384, 392)], ONYX[2])
    s.shape([(84, 390), (118, 360), (172, 350), (206, 348), (190, 392)], ONYX[1])
    sword(s, (225, 196), 180, 1.0)


def blackflame(s):
    along = [(96 + 27 * i, 392 - 26 * i) for i in range(11)]
    blaze(s, along, 172, 78, 23, lean=.14, up=lambda i: -34 + 5 * i)
    blaze(s, [(x + 40, y + 6) for x, y in along[1:9]], 84, 58, 29, lean=.1, up=lambda i: 62 + 5 * i)
    sword(s, (226, 262), 46, 1.22)


def hand(s):
    blaze(s, [(118 + 27 * i, 300 - 14 * math.sin(math.pi * i / 8)) for i in range(9)], 232, 84, 41, lean=.1, up=lambda i: -26 + 6.5 * i)
    gauntlet(s, (226, 230), 0, 1.16)
    blaze(s, [(206, 288), (226, 294), (246, 288)], 78, 38, 47, lean=.12, up=0)


def advance(s):
    for i, (y, x0, x1, w) in enumerate(((132, 36, 236, 9), (174, 84, 262, 6), (306, 60, 246, 8), (346, 112, 226, 5), (264, 24, 150, 6))):
        s.shape([(x0, y), (x1, y - w), (x1 + 12, y), (x1, y + w)], FLAME[1 if i % 2 else 2])
    blaze(s, [(360 - 26 * i, 232 + (20 if i % 2 else -20)) for i in range(7)], 118, 62, 53, lean=.1, up=lambda i: -84 + (-22 if i % 2 == 0 else 22) * -1)
    sword(s, (204, 236), 90, 1.18)


def serpent(s):
    line = curve([(40, 330), (112, 356), (178, 318), (238, 292), (300, 326), (352, 300), (372, 232), (338, 176)], 8)
    body = line[2:-10]
    blaze(s, body[::4], 134, 58, 61, lean=.18, up=8)
    s.shape(ribbon(line, lambda t: 6 + 25 * math.sin(math.pi * min(1, .12 + t * .72))), FLAME[2], 5)
    s.shape(ribbon([(x - 2, y - 5) for x, y in line], lambda t: 3 + 13 * math.sin(math.pi * min(1, .12 + t * .72))), FLAME[1])
    s.shape(ribbon([(x - 3, y - 9) for x, y in line], lambda t: 1 + 4 * math.sin(math.pi * min(1, .1 + t * .75))), FLAME[0])
    head = [(-44, 30), (-52, -4), (-30, -40), (8, -56), (64, -40), (104, -10), (60, -4), (30, 4), (74, 18), (92, 34), (44, 44), (4, 48)]
    s.shape(turned(head, -14, (318, 158), 1.0), FLAME[2], 5)
    s.shape(turned([(-36, 6), (-24, -30), (8, -46), (58, -34), (84, -14), (40, -14), (10, -4), (-10, 20)], -14, (318, 158)), FLAME[1])
    s.shape(turned([(8, -34), (34, -30), (20, -18)], -14, (318, 158)), (245, 238, 255))
    for x, y, a in ((288, 120, -58), (262, 146, -78)): s.shape(turned(tongue(0, 0, 34, 74, .2), a, (x, y)), FLAME[2])


def ward(s):
    ring = [(225 + 128 * math.cos(math.radians(a)), 232 + 128 * math.sin(math.radians(a))) for a in range(0, 360, 20)]
    blaze(s, ring, 74, 62, 71, lean=.24, up=lambda i: 90 + 20 * i)
    disc = [(225 + r * math.cos(math.radians(a)), 232 + r * math.sin(math.radians(a))) for a in range(0, 360, 6) for r in (138,)]
    s.shape(disc, FLAME[3], 5)
    for turn in (0, 120, 240):
        swirl = curve([(225 + r * math.cos(math.radians(a + turn)), 232 + r * math.sin(math.radians(a + turn))) for r, a in ((132, 0), (112, 34), (84, 70), (52, 112), (20, 160))])
        s.shape(ribbon(swirl, lambda t: 15 * (1 - t) + 2), FLAME[2])
        s.shape(ribbon(swirl, lambda t: 6 * (1 - t) + 1), FLAME[1])
    gauntlet(s, (225, 232), 0, .74)


ICONS = dict(slash=slash, sweep=sweep, heal=heal, blackflame=blackflame, hand=hand, advance=advance, serpent=serpent, ward=ward)

if __name__ == '__main__':
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    for name, draw in ICONS.items():
        sheet = Sheet()
        draw(sheet)
        sheet.finish().save(os.path.join(folder, f'vilhelm.{name}.png'))
