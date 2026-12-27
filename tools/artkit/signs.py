"""Draws the mod's own building sign for the Academy in the manner of DD1's town buttons: one hue, black ink, a worn frame.

    python signs.py <out.png>
"""
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

SIZE, UP = 112, 8      # twice DD1's 56 pixels, drawn eight times larger
N = SIZE * UP
INK = (6, 6, 8, 255)


def at(*points):
    """Points on a 56-pixel sign."""
    return [(x * N / 56, y * N / 56) for x, y in points]


def strokes(draw, rng, box, count, colour, slant, length, wide):
    """Dry brush strokes across a box: tapered, all with the same slant."""
    x0, y0, x1, y1 = box
    for _ in range(count):
        x, y = rng.uniform(x0, x1), rng.uniform(y0, y1)
        l, w = rng.uniform(*length), rng.uniform(*wide)
        dx, dy = slant[0] * l, slant[1] * l
        nx, ny = -slant[1] * w, slant[0] * w
        draw.polygon(at((x, y), (x + dx * .5 + nx, y + dy * .5 + ny), (x + dx, y + dy), (x + dx * .5 - nx, y + dy * .5 - ny)), fill=colour)


def sign():
    rng = np.random.default_rng(7)
    picture = Image.new("RGBA", (N, N), (4, 5, 8, 255))
    draw = ImageDraw.Draw(picture)

    # Candlelight from the upper left, a cold study around it.
    draw.polygon(at((3, 3), (34, 3), (53, 30), (53, 53), (24, 53), (3, 26)), fill=(26, 45, 71, 255))
    draw.polygon(at((3, 3), (20, 3), (47, 44), (40, 53), (30, 53), (3, 14)), fill=(44, 71, 102, 255))
    strokes(draw, rng, (0, 0, 56, 56), 70, INK, (.8, 1), (4, 13), (.2, .8))
    strokes(draw, rng, (0, 0, 40, 30), 14, (78, 110, 142, 255), (.8, 1), (3, 9), (.15, .45))

    # An open book: ink first, then the boards, then the pages with their lines.
    draw.polygon(at((5, 30), (27, 34), (51, 26), (52, 43), (28, 52), (5, 46)), fill=INK)
    draw.polygon(at((7, 41), (28, 47.5), (50, 39.5), (50, 42), (28, 50), (7, 44)), fill=(92, 40, 26, 255))
    draw.polygon(at((7, 29), (17, 27), (27.4, 32), (27.4, 46), (17, 41), (7, 41.5)), fill=(206, 190, 150, 255))
    draw.polygon(at((28.6, 32), (38, 25), (49.5, 25.5), (49.5, 38.5), (38, 39), (28.6, 46)), fill=(240, 228, 190, 255))
    draw.polygon(at((22, 29.5), (27.4, 32), (27.4, 46), (22, 43.2)), fill=(142, 126, 96, 255))
    draw.polygon(at((28.6, 32), (31.5, 29.9), (31.5, 43.9), (28.6, 46)), fill=(176, 160, 122, 255))
    for i in range(4):
        y = 30.6 + i * 2.7
        draw.line(at((9.5, y), (16.6, y - .8), (20.5, y + 1.2)), fill=(60, 46, 36, 255), width=int(.55 * N / 56))
        draw.line(at((33.5, y + .6), (39, y - 3.2), (47, y - 3)), fill=(60, 46, 36, 255), width=int(.55 * N / 56))

    # The quill standing in it.
    draw.polygon(at((24.4, 36.6), (28.5, 25), (32, 14), (39, 5), (45.5, 3.6), (45, 10), (41, 18.5), (34, 26), (30, 29), (26, 37)), fill=INK)
    draw.polygon(at((29.6, 26.4), (33, 15.4), (39.6, 6.6), (44, 5.2), (43.4, 9.6), (39.6, 17.4), (33.4, 24.2)), fill=(214, 220, 224, 255))
    draw.polygon(at((31.4, 25.2), (36.6, 15), (43.8, 5.6), (43.4, 9.6), (39.6, 17.4), (33.4, 24.2)), fill=(134, 152, 170, 255))
    draw.line(at((25.4, 36.2), (30.4, 25.6), (37, 14), (43.4, 5.8)), fill=INK, width=int(.7 * N / 56))
    for x, y in ((41.6, 13.6), (38.4, 18.6), (34, 13.8)):
        draw.polygon(at((x, y), (x + 3, y - 1), (x + 1, y + 1.6)), fill=INK)

    # The seal of a path hangs from the page.
    draw.polygon(at((38.4, 40), (43.4, 38.6), (45.2, 50.5), (42, 48.6), (39.4, 51.4)), fill=INK)
    draw.polygon(at((39.4, 40), (42.8, 39), (44, 48.4), (41.8, 47.2), (40, 49.4)), fill=(196, 178, 140, 255))
    draw.ellipse(at((35, 32.4), (47.6, 44.6)), fill=INK)
    draw.ellipse(at((36.2, 33.4), (46.4, 43.4)), fill=(150, 26, 20, 255))
    draw.ellipse(at((37.2, 34.2), (43.4, 40)), fill=(202, 52, 36, 255))
    draw.ellipse(at((38.6, 35.6), (44.2, 41.4)), fill=(120, 18, 16, 255))
    draw.polygon(at((41.4, 36.2), (43, 39.2), (41.4, 41), (39.8, 39.2)), fill=(214, 84, 56, 255))

    # Paper grain over the colours, then DD1's dark border with its thin grey line, worn at the corners.
    grain = Image.fromarray(np.clip(rng.normal(232, 22, (N // 4, N // 4)), 0, 255).astype(np.uint8)).resize((N, N), Image.BICUBIC)
    picture = Image.merge("RGBA", [ImageChops.multiply(c, grain) for c in picture.split()[:3]] + [picture.split()[3]])
    inside = Image.new("L", (N, N), 0)
    ImageDraw.Draw(inside).rectangle(at((5, 5), (51, 51)), fill=255)
    inside = inside.filter(ImageFilter.GaussianBlur(1.1 * N / 56))
    framed = Image.new("RGBA", (N, N), (3, 3, 3, 255))
    border = ImageDraw.Draw(framed)
    border.rectangle(at((2.6, 2.6), (53.4, 53.4)), outline=(40, 41, 40, 255), width=int(1.6 * N / 56))
    framed.paste(picture, (0, 0), inside)
    mask = Image.new("L", (N, N), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, N - 1, N - 1], radius=4 * N / 56, fill=255)
    framed.putalpha(mask)
    return framed.resize((SIZE, SIZE), Image.LANCZOS)


if __name__ == "__main__":
    sign().save(sys.argv[1])
