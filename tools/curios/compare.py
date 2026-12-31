"""DD1's own drawing of every curio beside the object the mod shows for it, before and after use: what still has to be remade, at a glance.

  DD1=/path/to/DarkestDungeon DD3_PACKS=/path/to/painted/packs python compare.py out-folder [id…]

Reads the player's own DD1 (props/shared/curios) and the mod's own pack `props` (props.000…, or loose .prop files in props/). The pictures it
writes show DD1's art: they stay on the machine and never go into the repository. Needs gcc for the art kit's small renderer.
"""
import os
import struct
import sys
import zlib

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, '..', d) for d in ('figure3d', 'artkit')]
import pack  # noqa: E402
import paths  # noqa: E402,F401
import soft  # noqa: E402
import spine  # noqa: E402
import dd1ref  # noqa: E402
from view import EYE, project  # noqa: E402

CURIOS = os.path.join(os.environ['DD1'], 'props', 'shared', 'curios')
PACK = os.path.join(os.environ['DD3_PACKS'], 'props')
BACK, SIDE = (92, 88, 84), 230
SKY, LEFT, RIGHT = (.56, .54, .54), (1., .78, .55), (.35, .38, .45)     # a hall with a fire on the left


def seen(skeleton, move, time):
    """The parts a curio's movement shows: DD1 keeps its closed, lit and used states in one skeleton and hides them by their alpha."""
    alpha = {i: slot.get('color', 0xffffffff) & 255 for i, slot in enumerate(skeleton.slots)}
    for kind, i, times, values, _ in skeleton.anims[move]['lines']:
        at = int(np.searchsorted(times, time, side='right')) - 1
        if kind == 'color' and at >= 0:
            alpha[i] = values[at] & 255
    return [slot['name'] for i, slot in enumerate(skeleton.slots) if alpha[i] > 40]


def drawn(curio, used):
    folder = os.path.join(CURIOS, curio)
    name = next(f[:-5] for f in os.listdir(folder) if f.endswith('.skel'))
    skeleton = spine.Skeleton(open(os.path.join(folder, name + '.skel'), 'rb').read())
    move, time = ('investigate', 10.) if used else ('idle', 0.)
    move = move if move in skeleton.anims else next(iter(skeleton.anims))
    dd1ref.D = folder + '/'
    whole = dd1ref.drawn(name, time, K=1.6, box=(-260, -40, 260, 400), anim=move, back=BACK, only=seen(skeleton, move, time))[0]
    there = np.argwhere(np.abs(np.asarray(whole).astype(int) - BACK).sum(2) > 12)
    out = Image.new('RGB', (SIDE, SIDE), BACK)
    if len(there):
        (top, left), (low, right) = there.min(0), there.max(0) + 1
        part = whole.crop((left, top, right, low))
        k = min((SIDE - 14) / part.width, (SIDE - 40) / part.height)
        part = part.resize((max(1, int(part.width * k)), max(1, int(part.height * k))), Image.LANCZOS)
        out.paste(part, ((SIDE - part.width) // 2, SIDE - 24 - part.height))
    return out


def prop(files, name):
    """Points, uv, solid and cut-out triangles, paint, lamps and holes of a baked object (Core `SceneProp`)."""
    loose = os.path.join(PACK, name)
    data = open(loose, 'rb').read() if os.path.exists(loose) else files.read(name)
    assert data[:4] == b'DD3P', name
    _, points, solid, cut, width, height, lamp_w, lamp_h, *_ = struct.unpack('<11i', data[4:48])
    body, at = zlib.decompress(data[88:], -15), 0

    def take(count, kind):
        nonlocal at
        part = np.frombuffer(body, kind, count, at)
        at += part.nbytes
        return part
    xyz, uv = take(points * 3, '<f4').reshape(-1, 3), take(points * 2, '<u2').reshape(-1, 2) / 65535.
    faces, holed = take(solid, '<i4').reshape(-1, 3), take(cut, '<i4').reshape(-1, 3)
    paint = np.cumsum(take(3 * width * height, 'u1').reshape(3, height, width), axis=1, dtype=np.uint8)
    lamps = np.cumsum(take(4 * lamp_w * lamp_h, 'u1').reshape(4, lamp_h, lamp_w), axis=1, dtype=np.uint8)
    return xyz, uv, faces, holed, paint, lamps, take(width * height, 'u1').reshape(height, width) if cut else None


def lit(paint, lamps):
    """As `SceneProp.Light` does it: the paint is half its brightness, light adds up in linear terms and closes in on white."""
    s = np.arange(256) / 127.5
    linear = np.where(s <= .04045, s / 12.92, ((s + .055) / 1.055) ** 2.4).astype(np.float32)
    part = lamps.astype(np.float32) / 255
    fall = np.stack([SKY[c] * part[0] + LEFT[c] * part[1] + RIGHT[c] * part[2] + part[3] for c in range(3)], -1)
    x = linear[paint].transpose(1, 2, 0) * cv2.resize(fall, paint.shape[:0:-1], interpolation=cv2.INTER_LINEAR)
    x = np.where(x > .75, .75 + .25 * (1 - np.exp(-(x - .75) / .25)), x)
    return (255 * np.where(x <= .0031308, 12.92 * x, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)).clip(0, 255).astype(np.uint8)


def ours(files, name, big=2):
    """The object as the expedition's camera sees it, as large as the picture allows; and how many triangles it has."""
    xyz, uv, faces, holed, paint, lamps, holes = prop(files, name)
    low, high, side = xyz.min(0), xyz.max(0), SIDE * big
    size = max((high[0] - low[0]) / (SIDE / 100 * .92), (high[1] - low[1]) / ((SIDE - 50) / 100), 1e-3)
    points = project(xyz, scale=big / size)
    points[:, 0] += side / 2 - (low[0] + high[0]) / 2 * 100 * big / size
    points[:, 1] += side - 34 * big - 450 * big / size
    corner = xyz[faces]
    flat = np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0])
    towards = ((EYE - corner.mean(1)) * flat).sum(1) > 0
    picture = soft.Picture(side, side)
    picture.draw(points, np.where(towards[:, None], faces, 0))
    if len(holed):
        picture.cut(points, holed, uv, holes)
    out, there, every = np.zeros((side, side, 3), np.uint8) + np.array(BACK, np.uint8), picture.face >= 0, np.vstack([faces, holed])
    at = (uv[every[picture.face[there]]] * picture.bary[there][:, :, None]).sum(1)
    page = lit(paint, lamps)
    h, w = page.shape[:2]
    out[there] = page[np.clip((at[:, 1] * h).astype(int), 0, h - 1), np.clip((at[:, 0] * w).astype(int), 0, w - 1)]
    return Image.fromarray(out).resize((SIDE, SIDE), Image.BOX), len(every)


def main(folder, ids):
    os.makedirs(folder, exist_ok=True)
    files, rows = pack.Pack(PACK), []
    for curio in ids or sorted(os.listdir(CURIOS)):
        row = Image.new('RGB', (SIDE * 4 + 6, SIDE), (60, 20, 20))
        words = 'nothing of ours'
        for i, state in enumerate(('new', 'used')):
            row.paste(drawn(curio, state == 'used'), (i * 2 * (SIDE + 2), 0))
            name = f'{curio}.{state}.prop'
            if name in files.files or os.path.exists(os.path.join(PACK, name)):
                picture, triangles = ours(files, name)
                row.paste(picture, ((i * 2 + 1) * (SIDE + 2), 0))
                words = f'{triangles} triangles' if state == 'new' else words
        ImageDraw.Draw(row).text((6, 4), f'{curio}: {words}', fill=(255, 235, 190))
        rows.append(row)
        print(curio, words)
    for page in range(0, len(rows), 12):
        part = rows[page:page + 12]
        sheet = Image.new('RGB', ((SIDE * 4 + 6) * 2 + 10, (SIDE + 4) * ((len(part) + 1) // 2)))
        for i, row in enumerate(part):
            sheet.paste(row, (i % 2 * (SIDE * 4 + 16), i // 2 * (SIDE + 4)))
        sheet.save(os.path.join(folder, f'curios-{page // 12 + 1}.jpg'), quality=86)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
