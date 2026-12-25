"""Compose the 4096x2048 atlas: Hellion's repainted page on the left, the kitbash page on the right, and
DD1's shield paint in the right page's reserved bottom band (x 2048-2560, y 1536-2048).

usage: atlas.py <left base> <left ink> <work dir> [DD1 reference dir]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

left_base, left_ink, work = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
reference = Path(sys.argv[4]) if len(sys.argv) > 4 else None
SHIELD = (2048, 1536, 512)
for left, right, name, is_ink in ((left_base, work / 'kitbash_base.png', 'atlas_base.png', False),
                                  (left_ink, work / 'kitbash_ink.png', 'atlas_ink.png', True)):
    out = Image.new('RGB', (4096, 2048), (255, 255, 255) if is_ink else (0, 0, 0))
    out.paste(Image.open(left).convert('RGB').resize((2048, 2048), Image.Resampling.LANCZOS), (0, 0))
    page = Image.open(right).convert('RGB')
    out.paste(page.crop((0, 0, 2048, 1536)), (2048, 0))
    if reference:
        art = Image.open(reference / 'shield.png').convert('RGBA')
        art = art.crop(art.getbbox()).resize((SHIELD[2], SHIELD[2]), Image.Resampling.LANCZOS)
        a = np.asarray(art, dtype=np.float32) / 255
        rgb, alpha = a[..., :3], a[..., 3:]
        olive = np.array([.33, .33, .12])
        if is_ink:
            # DD1's black linework becomes ink; the paint itself stays in the base colour.
            v = np.clip((rgb.max(-1) - .06) / .12, 0, 1)[..., None]
            tile = v * alpha + (1 - alpha)
            tile = np.repeat(tile, 3, -1)
        else:
            # Fill the line pixels with nearby paint so the base carries no black of its own.
            lines = rgb.max(-1) < .12
            blurred = np.asarray(art.convert('RGB').filter(ImageFilter.MedianFilter(9)), dtype=np.float32) / 255
            rgb = np.where(lines[..., None], np.maximum(blurred, olive * .7), rgb)
            tile = rgb * alpha + olive * (1 - alpha)
        out.paste(Image.fromarray(np.uint8(np.clip(tile, 0, 1) * 255)), SHIELD[:2])
    out.save(work / name)
print('atlas written')
