"""Repaint the Hellion's own page: leather vest -> gold chest wraps, forearm leather -> cream bandages.

usage: hellion_paint.py <parts dir> <remodeled base png> <work dir>
Writes <work>/hellion_base.png and <work>/hellion_ink.png (2048x2048).
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).parent))
import kitbash_pick as pick
from kitbash import recolour

REGIONS = {
    'top': ("(bone.startswith('Spine') or bone.startswith('Neck') or 'Clavicle' in bone or 'Breast' in bone) and 112 < y < 152 and val < .3 and abs(x) < 24",
            dict(hue=40, sat_abs=.78, gain=1.7, lift=.09), .25),
    # Before the export mirror, the left arm carries the shield (bandaged in DD1) and the right the spear
    # (bare, with green ties): left leather becomes cream bandage, right leather a green cloth wrap.
    'bandage': ("bone.startswith('l_') and ('Elbow' in bone or 'Lower' in bone or 'Wrist' in bone) and val < .3 and 85 < y < 121",
                dict(hue=36, sat_abs=.32, gain=2.1, lift=.16), .35),
    'green_wrap': ("bone.startswith('r_') and ('Elbow' in bone or 'Lower' in bone or 'Wrist' in bone or 'Twist' in bone) and val < .3 and 85 < y < 140",
                   dict(hue=80, sat_abs=.62, gain=1.5, lift=.05), .35),
}

parts, base_png, work = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
base = np.asarray(Image.open(base_png).convert('RGB').resize((2048, 2048), Image.Resampling.LANCZOS), dtype=np.float32) / 255
ink = np.asarray(Image.open(parts / 'tex_hellion_ink.png').convert('RGB').resize((2048, 2048), Image.Resampling.LANCZOS), dtype=np.float32) / 255
for name, (rule, spec, ink_soft) in REGIONS.items():
    d, tris = pick.select(parts, 'msh_hellion', rule)
    mask = Image.new('L', (2048, 2048)); draw = ImageDraw.Draw(mask)
    t = d['triangles']; uv = d['uv']
    for k in tris:
        draw.polygon([(uv[i][0] * 2047, (1 - uv[i][1]) * 2047) for i in t[k * 3:k * 3 + 3]], fill=255)
    # Grow two pixels so painted seams do not keep a leather rim, and feather the edge.
    m = np.asarray(mask.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.2)), dtype=np.float32)[..., None] / 255
    # Only leather-dark texels change: skin painted earlier (the midriff) keeps its colour.
    mx = base.max(-1); sat = (mx - base.min(-1)) / np.maximum(mx, 1e-6)
    dark = (np.clip((.34 - mx) / .08, 0, 1) * np.clip((.5 - sat) / .1, 0, 1))[..., None]
    k = m * dark
    base = base * (1 - k) + recolour(base, spec) * k
    ink = ink * (1 - k) + (1 - (1 - ink) * (1 - ink_soft)) * k
    print(name, len(tris), 'triangles repainted')
# The Hellion's turquoise warpaint: the earlier warm-skin pass left its bright strokes near white, which read
# as shards around her eyes. Paint them as skin in shadow, as DD1 darkens her eyes between veil and mask.
orig = np.asarray(Image.open(parts / 'tex_hellion_col.png').convert('RGB').resize((2048, 2048), Image.Resampling.LANCZOS), dtype=np.float32) / 255
mx = orig.max(-1); mn = orig.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-6)
teal = (orig[..., 2] > orig[..., 0] * 1.15) & (orig[..., 1] > orig[..., 0] * 1.1) & (sat > .2)
d, tris = pick.select(parts, 'msh_hellion', "bone.startswith(('Head', 'l_Eye', 'r_Eye', 'l_eyebrow', 'r_eyebrow')) and z > 5")
mask = Image.new('L', (2048, 2048)); draw = ImageDraw.Draw(mask)
for k in tris:
    draw.polygon([(d['uv'][i][0] * 2047, (1 - d['uv'][i][1]) * 2047) for i in d['triangles'][k * 3:k * 3 + 3]], fill=255)
face = np.asarray(mask, dtype=np.float32) / 255 > .5
paint = np.asarray(Image.fromarray(teal.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1)), dtype=np.float32)[..., None] / 255
paint = paint * face[..., None]
shadow = np.array([.27, .15, .09]) * (.65 + .5 * mx[..., None])
base = base * (1 - paint) + shadow * paint
print('warpaint', int((paint[..., 0] > .5).sum()), 'texels repainted')
Image.fromarray(np.uint8(np.clip(base, 0, 1) * 255)).save(work / 'hellion_base.png')
Image.fromarray(np.uint8(np.clip(ink, 0, 1) * 255)).save(work / 'hellion_ink.png')
