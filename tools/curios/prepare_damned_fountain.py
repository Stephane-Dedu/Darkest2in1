"""Prepare the generated Damned Fountain and its removable upper blood flow.

The whole fountain and flow are generated raster art, not native geometry.
Used keeps the same slab, bloody middle basin, lower outlet and ground. Closed
adds only the upper flow. This adapted visual state never runs canonical effects.
The source sheet remains untouched and retains its original component alpha.
"""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def _require(condition, message):
    if not condition:
        raise ValueError(message)


def prepare(sheet, output):
    SRC, OUT = (Path(p).resolve() for p in (sheet, output))
    repo = Path(__file__).resolve().parents[2]
    if any(p.is_relative_to(repo) for p in (SRC, OUT)) or OUT.exists():
        raise ValueError("Use the retained private original and a new private output")
    if sha(SRC) != "e83d012b23a55febb384778bf9249883ab099edd874b20bacc55e5882015e22e":
        raise ValueError("Generated original changed")
    with Image.open(SRC) as original:
        if original.mode != "RGBA" or original.size != (1774, 887):
            raise ValueError("Retain the complete original RGBA component sheet")
        im = original.copy()
    raw = np.array(im)
    a = raw[:, :, 3]
    _require(int(a[:, 1100:1350].max()) <= 8, 'Retained component/state invariant failed')
    bodybox = [151, 0, 1010, 887]
    flowbox = [1407, 290, 1595, 580]
    body = im.crop(bodybox)
    flow = im.crop(flowbox)
    recon = np.zeros_like(raw)
    for image, box in [(body, bodybox), (flow, flowbox)]:
        x0, y0, x1, y1 = box
        arr = np.array(image)
        mask = arr[:, :, 3] > 8
        recon[y0:y1, x0:x1][mask] = arr[mask]
    _require(np.array_equal(recon[a > 8], raw[a > 8]), 'Retained component/state invariant failed')
    scale = 0.65
    resized = flow.resize((round(flow.width * scale), round(flow.height * scale)), Image.Resampling.LANCZOS)
    offset = (404, 302)
    rect = (offset[0], offset[1], offset[0] + resized.width, offset[1] + resized.height)
    layer = Image.new('RGBA', body.size)
    layer.alpha_composite(resized, offset)
    closed = body.copy()
    used = body.copy()
    closed.paste(Image.alpha_composite(body.crop(rect), layer.crop(rect)), offset)
    c = np.array(closed)
    u = np.array(used)
    changed = np.any(c != u, axis=2)
    y, x = np.where(changed)
    delta = [int(x.min()), int(y.min()), int(x.max() + 1), int(y.max() + 1)]
    _require(delta[0] >= rect[0] and delta[1] >= rect[1] and (delta[2] <= rect[2]) and (delta[3] <= rect[3]), 'Retained component/state invariant failed')
    _require(np.array_equal(c[500:], u[500:]), 'Retained component/state invariant failed')
    _require(body.getchannel('A').getextrema()[1] > 8, 'Retained component/state invariant failed')
    OUT.mkdir(parents=True)
    for state,image in [('closed',closed),('used',used)]:image.save(OUT/('cc_damned_fountain_design-'+state+'.png'))
    record = {
        'recipe_version': 1,
        'provenance_source_round': 449,
        'canonical_id': 'cc_damned_fountain',
        'art_id': 'cc_damned_fountain_design',
        'source': str(SRC),
        'source_sha256': sha(SRC),
        'recipe_sha256': sha(Path(__file__)),
        'whole_fountain_and_upper_flow_generated_raster_not_native_geometry': True,
        'size': list(body.size),
        'body_source_box': bodybox,
        'flow_source_box': flowbox,
        'all_original_alpha_gt8_preserved_exactly_once': True,
        'separation_gap_max_alpha': int(a[:, 1100:1350].max()),
        'no_alpha_normalization_or_thresholding_inside_components': True,
        'upper_flow_uniform_scale': scale,
        'upper_flow_size': list(resized.size),
        'upper_flow_offset': list(offset),
        'closed_adds_only_upper_flow': True,
        'used_preserves_bloody_basin_and_lower_outlet': True,
        'all_lower_outlet_and_ground_rows_y500_plus_exact': True,
        'changed_bbox': delta,
        'changed_pixels': int(changed.sum()),
        'same_body_used_adaptation_not_exact_original_animation': True,
        'foot': [430, 878],
        'body_landmark_y': 12,
        'accepted': False,
        'installed': False,
        'native_QA': False,
        'canonical_mechanics_executed': False,
        'hashes': {p.name: sha(p) for p in OUT.glob('*.png')},
    }
    (OUT/'provenance.json').write_text(json.dumps(record,indent=2)+'\n')


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sheet", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    prepare(args.sheet, args.out)
