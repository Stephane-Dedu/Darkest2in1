"""DD1's own drawing of a monster as paint to paint with: each part's colour without its ink, its ink, and where it is.

    islands(family, state, folder, wanted=None, dots=...) -> {part: dict(rgb, ink, mask)}   at PER dots a centimetre"""
import os

import paths  # noqa: F401
import cv2
import numpy as np
from PIL import Image
import spine

PER = 16.                                    # sources.py wants so many dots a centimetre: the number is only a measure


def islands(family, state, folder, cm, wanted=None, per=PER, black=.13):
    """cm: how many centimetres one dot of the drawing is on the figure."""
    stem = os.path.join(folder, f'{family}.sprite.{state}')
    regions = spine.atlas(open(stem + '.atlas').read())
    regions = regions[0] if isinstance(regions, tuple) else regions
    sheet = Image.open(stem + '.png').convert('RGBA')
    out = {}
    for name, r in regions.items():
        if name == 'shadow' or wanted and name not in wanted:
            continue
        a = np.asarray(spine.region_picture(sheet, r)).astype(np.float32)
        rgb, on = a[..., :3], a[..., 3] > 140
        L = (rgb @ [.30, .59, .11]) / 255.
        ink = np.clip((L - black * .55) / (black * .75), 0, 1)
        lines = ((ink < .85) & on).astype(np.uint8)
        full = cv2.inpaint(rgb.astype(np.uint8), cv2.dilate(lines, np.ones((3, 3), np.uint8)) | (~on).astype(np.uint8), 3, cv2.INPAINT_TELEA)
        k = cm * per
        size = (max(4, int(round(a.shape[1] * k))), max(4, int(round(a.shape[0] * k))))
        way = cv2.INTER_AREA if k < 1 else cv2.INTER_CUBIC
        big = cv2.resize(ink, size, interpolation=way)
        if k > 1.3:                                        # edges as sharp as they were drawn, not as blurred as they were enlarged
            big = np.clip((cv2.GaussianBlur(big, (0, 0), k * .30) - .5) * 2.6 + .5, 0, 1)
        out[name] = dict(rgb=np.clip(cv2.resize(full, size, interpolation=way), 0, 255).astype(np.uint8), ink=(big * 255).clip(0, 255).astype(np.uint8), mask=cv2.resize(on.astype(np.uint8), size, interpolation=cv2.INTER_NEAREST))
    return out


def sheet(parts, high=420):
    ims = []
    for n, d in parts.items():
        c = d['rgb'].copy(); c[d['mask'] == 0] = 90
        full = (d['rgb'] * (d['ink'] / 255.)[..., None]).astype(np.uint8); full[d['mask'] == 0] = 90
        for x in (c, np.repeat(d['ink'][..., None], 3, 2), full):
            im = Image.fromarray(x); im.thumbnail((high * 2, high)); ims.append(im)
    w = max(sum(i.width for i in ims[k:k + 3]) for k in range(0, len(ims), 3)); p = Image.new('RGB', (w, sum(max(i.height for i in ims[k:k + 3]) for k in range(0, len(ims), 3))), (60, 60, 60)); y = 0
    for k in range(0, len(ims), 3):
        x = 0
        for i in ims[k:k + 3]: p.paste(i, (x, y)); x += i.width
        y += max(i.height for i in ims[k:k + 3])
    return p


def split(a, size, black=.13, sharp=1.):
    """An RGBA picture (0..255, float) as paint without ink, ink and mask, at another size."""
    rgb, on = a[..., :3], a[..., 3] > 140
    L = (rgb @ [.30, .59, .11]) / 255.
    ink = np.clip((L - black * .55) / (black * .75), 0, 1)
    lines = ((ink < .85) & on).astype(np.uint8)
    full = cv2.inpaint(np.clip(rgb, 0, 255).astype(np.uint8), cv2.dilate(lines, np.ones((3, 3), np.uint8)) | (~on).astype(np.uint8), 3, cv2.INPAINT_TELEA)
    k = size[0] / a.shape[1]
    way = cv2.INTER_AREA if k < 1 else cv2.INTER_CUBIC
    big = cv2.resize(ink, size, interpolation=way)
    if k > 1.3:
        big = np.clip((cv2.GaussianBlur(big, (0, 0), k * .30) - .5) * 2.6 * sharp + .5, 0, 1)
    return dict(rgb=np.clip(cv2.resize(full, size, interpolation=way), 0, 255).astype(np.uint8), ink=(big * 255).clip(0, 255).astype(np.uint8), mask=cv2.resize(on.astype(np.uint8), size, interpolation=cv2.INTER_NEAREST))
