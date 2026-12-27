"""The five pictures DD2 shows of a hero, cut from photographs of his model: the head in colour and in black and white,
the sign in the turn order, the bust, and the strip beside the skills.

  python portraits.py head.png front.png bust.png folder

The photographs are square, on a see-through ground (the stand-in's order `portrait=` takes them): the head turned to
the right without the sword arm, the head from the front, and the bust with all of him.
What comes out shows a private model: it belongs into that hero's pack, never into this repository. Every picture keeps
the empty margins DD2's own have, so that it comes out as large as theirs wherever it is drawn.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

# Where the head and the bust are cut off below, in parts of the photograph: DD2 ends its portraits in a few hard points.
HEAD = [(0, 0), (1, 0), (1, .42), (.735, .575), (.715, .65), (.625, .69), (.595, .745), (.512, .82), (.435, .75), (.385, .695),
        (.30, .66), (.27, .575), (0, .42)]
FRONT = [(0, 0), (1, 0), (1, .45), (.74, .62), (.70, .70), (.60, .735), (.50, .82), (.40, .735), (.30, .70), (.26, .62), (0, .45)]
BUST = [(0, 0), (1, 0), (1, .50), (.93, .60), (.86, .60), (.80, .685), (.73, .665), (.66, .75), (.585, .72), (.505, .80),
        (.44, .73), (.37, .76), (.30, .69), (.21, .715), (.15, .62), (.07, .63), (0, .52)]


def cut(photo, shape):
    """The photograph inside the shape, as colours and coverage from 0 to 1."""
    mask = Image.new('L', photo.size)
    ImageDraw.Draw(mask).polygon([(x * photo.width, y * photo.height) for x, y in shape], fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(photo.width / 1000))
    pixels = np.asarray(photo.convert('RGBA'), np.float32) / 255
    cover = pixels[..., 3] * np.asarray(mask, np.float32) / 255
    # The photograph was laid on black: take that out of the half-covered edge again.
    return pixels[..., :3] / np.maximum(pixels[..., 3:], .02), cover


def swollen(cover, by):
    """The coverage with its edge moved outwards, corners cut the way DD2's ink does."""
    picture = Image.fromarray((np.clip(cover, 0, 1) * 255).astype(np.uint8))
    for _ in range(max(1, round(by / 4))):
        picture = picture.filter(ImageFilter.MaxFilter(9))
    return np.asarray(picture.filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255


def inked(colours, cover, by):
    """The cut-out with a black outline behind it."""
    outside = np.maximum(swollen(cover, by), cover)
    shown = np.clip(colours, 0, 1) * (cover / np.maximum(outside, 1e-3))[..., None]
    return np.dstack([shown, outside])


def trimmed(picture, height):
    """Cut to what is there and brought to a height."""
    rows, columns = np.nonzero(picture[..., 3] > .02)
    picture = picture[rows.min():rows.max() + 1, columns.min():columns.max() + 1]
    image = Image.fromarray((np.clip(picture, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')
    return image.resize((round(image.width * height / image.height), height), Image.LANCZOS)


def light(colours):
    return colours @ np.array([.299, .587, .114], np.float32)


def drawn(colours, low, high):
    """In black and white with hard shadows."""
    grey = np.clip((light(colours) - low) / (high - low), 0, 1)
    return np.repeat((grey * grey * (3 - 2 * grey))[..., None], 3, 2)


def strip(head):
    """DD2's bar behind a hero's name: black, its right end slanted, his face faint at its left."""
    wide, high = 1186, 114
    face = head.resize((round(head.width * 310 / head.height), 310), Image.LANCZOS)
    ground = Image.new('RGBA', (wide, high), (0, 0, 0, 255))
    dim = np.asarray(face, np.float32)
    dim[..., :3] *= .38
    ground.alpha_composite(Image.fromarray(dim.astype(np.uint8), 'RGBA').crop((0, 52, face.width, 52 + high)), (30, 0))
    mask = Image.new('L', (wide * 2, high * 2))
    ImageDraw.Draw(mask).polygon([(0, 0), (wide * 2, 0), ((wide - high) * 2, high * 2), (0, high * 2)], fill=255)
    ground.putalpha(mask.resize((wide, high), Image.LANCZOS))
    return on(ground, 1200, high, 0)


def on(art, wide, high, left=None):
    """The picture in the middle of an empty sheet."""
    sheet = Image.new('RGBA', (wide, high))
    sheet.paste(art, ((wide - art.width) // 2 if left is None else left, (high - art.height) // 2))
    return sheet


def turn_sign(photo):
    """The small square in the order of turns: he looks to the left out of the black, a little dimmer than elsewhere."""
    pixels = np.asarray(ImageOps.mirror(photo).convert('RGBA'), np.float32)
    picture = Image.fromarray((pixels[..., :3] * .78).astype(np.uint8))
    side = photo.width
    return picture.crop((round(side * .10), 0, round(side * .92), round(side * .82))).resize((256, 256), Image.LANCZOS)


def main(head, front, bust, folder):
    os.makedirs(folder, exist_ok=True)

    def save(picture, name):
        picture.save(os.path.join(folder, f'portrait.{name}.png'))
    tone = np.array([.90, .88, .86], np.float32)
    colours, cover = cut(Image.open(head), HEAD)
    save(on(trimmed(inked(colours * tone, cover, 20), 435), 600, 600), 'color')
    grey = inked(drawn(colours, .10, .72), cover, 20)
    save(on(trimmed(grey, 435), 600, 600), 'bw')
    save(strip(trimmed(grey, 560)), 'bar')
    colours, cover = cut(Image.open(front), FRONT)
    save(on(trimmed(inked(drawn(colours, .30, .46), cover, 28), 275), 291, 331), 'map')
    save(turn_sign(Image.open(head)), 'turn')
    colours, cover = cut(Image.open(bust), BUST)
    save(on(trimmed(inked(colours * tone, cover, 12), 880), 1200, 1200), 'story')


if __name__ == '__main__':
    main(*sys.argv[1:])
