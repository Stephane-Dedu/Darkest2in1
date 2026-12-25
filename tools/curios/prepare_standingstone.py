"""Prepare the generated Standing Stone frame and its removable closing plug.

The entire slab and plug are generated raster art. Used keeps the same visible
frame with a genuinely transparent aperture. Closed adds only the detached plug
under it. This is an adapted visual state; canonical start_endless is not run.
The original sheet remains untouched, with its original alpha inside components.
"""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw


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
    if sha(SRC) != "03b554765b0c10fb6840630cdeca182a277d8d6bf8b0f2c05707f73f025b582c":
        raise ValueError("Generated original changed")
    with Image.open(SRC) as original:
        if original.mode != "RGBA" or original.size != (1774, 887):
            raise ValueError("Retain the complete original RGBA component sheet")
        im = original.copy()
    # Use a binary analysis mask only; retained component alpha is never hardened.
    a = np.array(im)[:, :, 3]
    labim = im.getchannel('A').point(lambda x: 255 if x > 8 else 0)
    ImageDraw.floodfill(labim, (600, 200), 1, thresh=0)
    ImageDraw.floodfill(labim, (1550, 600), 2, thresh=0)
    lab = np.array(labim)
    seam = []
    for y in range(im.height):
        b = np.where(lab[y] == 1)[0]
        p = np.where(lab[y] == 2)[0]
        x = (int(b.max()) + int(p.min())) // 2 if len(b) and len(p) else max(1200, int(b.max()) + 40) if len(b) else 1300
        seam.append(x)
    gap_max = max((int(a[y, x - 10:x + 10].max()) for y, x in enumerate(seam)))
    _require(gap_max <= 8, 'Retained component/state invariant failed')
    xx = np.indices(a.shape)[1]
    left = xx < np.array(seam)[:, None]
    raw = np.array(im)
    bodyraw = raw.copy()
    plugraw = raw.copy()
    bodyraw[~left] = 0
    plugraw[left] = 0
    bodybox = [8, 0, 1358, 887]
    plugbox = [1296, 379, 1774, 871]
    body = Image.fromarray(bodyraw).crop(bodybox)
    plug = Image.fromarray(plugraw).crop(plugbox)
    recon = np.zeros_like(raw)
    for part, box in [(body, bodybox), (plug, plugbox)]:
        x0, y0, x1, y1 = box
        ar = np.array(part)
        visible = ar[:, :, 3] > 8
        region = recon[y0:y1, x0:x1]
        _require(not np.any((region[:, :, 3] > 8) & visible), 'Retained component/state invariant failed')
        region[visible] = ar[visible]
    _require(np.array_equal(recon[a > 8], raw[a > 8]), 'Retained component/state invariant failed')
    _require(body.getpixel((600 - bodybox[0], 600))[3] == 0, 'Retained component/state invariant failed')
    scale = 0.94
    resized = plug.resize((round(plug.width * scale), round(plug.height * scale)), Image.Resampling.LANCZOS)
    source_center = [1540 - plugbox[0], 624 - plugbox[1]]
    target_center = [642 - bodybox[0], 604]
    offset = [round(target_center[i] - source_center[i] * scale) for i in (0, 1)]
    under = Image.new('RGBA', body.size)
    under.alpha_composite(resized, offset)
    closed = body.copy()
    used = body.copy()
    # Local composition preserves even transparent RGB outside the plug rectangle.
    rect = (offset[0], offset[1], offset[0] + resized.width, offset[1] + resized.height)
    closed.paste(Image.alpha_composite(under.crop(rect), body.crop(rect)), tuple(offset))
    ca = np.array(closed)
    ua = np.array(used)
    changed = np.any(ca != ua, axis=2)
    ys, xs = np.where(changed)
    delta = [int(xs.min()), int(ys.min()), int(xs.max() + 1), int(ys.max() + 1)]
    x0, y0 = offset
    x1 = x0 + resized.width
    y1 = y0 + resized.height
    _require(delta[0] >= x0 and delta[1] >= y0 and (delta[2] <= x1) and (delta[3] <= y1), 'Retained component/state invariant failed')
    _require(np.array_equal(ca[850:], ua[850:]), 'Retained component/state invariant failed')
    _require(np.array_equal(ca[ua[:, :, 3] == 255], ua[ua[:, :, 3] == 255]), 'Retained component/state invariant failed')
    m = body.getchannel('A').point(lambda x: 255 if x <= 8 else 0)
    ImageDraw.floodfill(m, (600 - bodybox[0], 600), 1, thresh=0)
    hole = np.array(m) == 1
    coverage = float(np.mean(ca[:, :, 3][hole] > 128))
    _require(coverage > 0.98, 'Retained component/state invariant failed')
    OUT.mkdir(parents=True)
    body.save(OUT/'standingstone-frame-component.png'); plug.save(OUT/'standingstone-plug-component.png')
    closed.save(OUT/'com_standingstone_design-closed.png'); used.save(OUT/'com_standingstone_design-used.png')
    record = {
        'recipe_version': 1,
        'provenance_source_round': 446,
        'canonical_id': 'com_standingstone',
        'art_id': 'com_standingstone_design',
        'source': str(SRC),
        'source_sha256': sha(SRC),
        'recipe_sha256': sha(Path(__file__)),
        'generated_whole_frame_and_plug_not_native_geometry': True,
        'component_window_semantics': 'Two row-separated masks; rectangular bounding boxes overlap in x but never retain the same alpha>8 source pixel. Separation removes only alpha<=8 padding; all visible source samples remain exact.',
        'row_seam': seam,
        'twenty_pixel_gap_max_alpha': gap_max,
        'body_source_box': bodybox,
        'plug_source_box': plugbox,
        'all_original_alpha_gt8_preserved_exactly_once': True,
        'no_alpha_threshold_or_normalization': True,
        'plug_uniform_scale': scale,
        'plug_resampled_size': list(resized.size),
        'plug_offset': offset,
        'size': list(body.size),
        'used_state_semantics': 'visible fixed frame with genuinely transparent open aperture',
        'closed_state_semantics': 'same frame over complete uniformly resampled generated plug',
        'aperture_covered_alpha_gt128_fraction': coverage,
        'changed_bbox': delta,
        'changed_pixels': int(changed.sum()),
        'all_original_opaque_body_samples_exact': True,
        'all_ground_rows_y850_plus_exact': True,
        'state_is_adapted_not_original_runtime_animation': True,
        'foot': [675, 870],
        'body_landmark_y': 8,
        'native_verified': False,
        'accepted': False,
        'installed': False,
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
