"""Prepare the generated skull beacon with its activated red gear halo.

The body, skull and halo are generated raster, not native geometry. Used
reuses the same skull alpha/geometry with RGB-only red tint and a local halo.
This visual preparation never consumes quest_item/beacon_light or runs goals.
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
        raise ValueError('Use the retained private original and a new private output')
    if sha(SRC) != '36ecfd401120e5bc38a1c2e3f2f71184d4bc8ef386d6831ece710d504f761b28':
        raise ValueError('Generated original changed')
    with Image.open(SRC) as original:
        if original.mode != 'RGBA' or original.size != (1774, 887):
            raise ValueError('Retain the complete original RGBA component sheet')
        im = original.copy()
    regions = {'body': [(0, 0, 780, 887), (780, 720, 850, 887)], 'skull': [(780, 170, 1010, 720)], 'halo': [(1010, 0, 1774, 887)]}
    raw = np.array(im)
    coverage = np.zeros(raw.shape[:2], np.uint8)
    recon = np.zeros_like(raw)
    for boxes in regions.values():
        for x0, y0, x1, y1 in boxes:
            coverage[y0:y1, x0:x1] += 1
            recon[y0:y1, x0:x1] = raw[y0:y1, x0:x1]
    _require(np.all(coverage[raw[:, :, 3] > 8] == 1), 'Retained component/state invariant failed')
    _require(np.array_equal(recon[raw[:, :, 3] > 8], raw[raw[:, :, 3] > 8]), 'Retained component/state invariant failed')
    _require(int(raw[:, :, 3][coverage == 0].max()) <= 8, 'Retained component/state invariant failed')
    body = Image.new('RGBA', (850, 887))
    for box in regions['body']:
        body.paste(im.crop(box), (box[0], box[1]))
    skull = im.crop(regions['skull'][0])
    halo = im.crop(regions['halo'][0])
    tinted = skull.copy()
    arr = np.array(tinted)
    rgb_factors = (1.8, 0.08, 0.05)
    for channel, factor in enumerate(rgb_factors):
        arr[:, :, channel] = np.minimum(255, np.rint(arr[:, :, channel].astype(float) * factor)).astype(np.uint8)
    tinted = Image.fromarray(arr)
    _require(np.array_equal(np.array(skull)[:, :, 3], np.array(tinted)[:, :, 3]), 'Retained component/state invariant failed')
    resize = lambda image, scale: image.resize((round(image.width * scale), round(image.height * scale)), Image.Resampling.LANCZOS)
    grey = resize(skull, 0.7)
    red = resize(tinted, 0.7)
    glow = resize(halo, 0.66)
    _require(np.array_equal(np.array(grey)[:, :, 3], np.array(red)[:, :, 3]), 'Retained component/state invariant failed')
    size = (1200, 1450)
    body_offset = (180, 550)
    skull_offset = (525, 276)
    halo_offset = (356, 105)
    base = Image.new('RGBA', size)
    base.alpha_composite(body, body_offset)
    states = {}
    placements = {'closed': [('grey_skull', grey, skull_offset)], 'used': [('red_halo', glow, halo_offset), ('same_red_tinted_skull', red, skull_offset)]}
    allowed = np.zeros((size[1], size[0]), bool)
    for state, records in placements.items():
        canvas = Image.new('RGBA', size)
        for name, card, (x, y) in records:
            _require(x >= 0 and y >= 0 and (x + card.width <= size[0]) and (y + card.height <= size[1]), 'Retained component/state invariant failed')
            canvas.alpha_composite(card, (x, y))
            allowed[y:y + card.height, x:x + card.width] = True
        canvas.alpha_composite(body, body_offset)
        states[state] = canvas
    c = np.array(states['closed'])
    u = np.array(states['used'])
    b = np.array(base)
    changed = np.any(c != u, axis=2)
    ys, xs = np.where(changed)
    _require(not np.any(changed & ~allowed), 'Retained component/state invariant failed')
    _require(np.array_equal(c[720:], u[720:]) and np.array_equal(c[720:], b[720:]), 'Retained component/state invariant failed')
    _require(np.array_equal(c[~allowed], b[~allowed]) and np.array_equal(u[~allowed], b[~allowed]), 'Retained component/state invariant failed')
    opaque_body = b[:, :, 3] == 255
    _require(np.array_equal(c[opaque_body], b[opaque_body]) and np.array_equal(u[opaque_body], b[opaque_body]), 'Retained component/state invariant failed')
    _require(states['closed'].getchannel('A').getextrema() == (0, 255) and states['used'].getchannel('A').getextrema() == (0, 255), 'Retained component/state invariant failed')
    OUT.mkdir()
    for state, image in states.items():
        image.save(OUT / ('beacon_skull-' + state + '.png'))
    record = {'round': 459, 'canonical_id': 'beacon', 'art_id': 'beacon_skull', 'source': str(SRC), 'source_sha256': sha(SRC), 'recipe_sha256': sha(Path(__file__)), 'whole_body_skull_halo_generated_raster_not_native_geometry': True, 'source_component_regions': regions, 'body_component_canvas': [850, 887], 'all_original_alpha_gt8_preserved_exactly_once_in_components': True, 'excluded_source_pixels_max_alpha': int(raw[:, :, 3][coverage == 0].max()), 'no_alpha_normalization_or_full_used_body_redraw': True, 'canvas_size': list(size), 'body_offset': list(body_offset), 'skull_scale': 0.7, 'halo_scale': 0.66, 'skull_RGB_only_used_factors': list(rgb_factors), 'same_skull_alpha_and_geometry_in_both_states': True, 'placements': {s: [{'component': n, 'size': list(card.size), 'offset': list(pos)} for n, card, pos in rows] for s, rows in placements.items()}, 'changed_bbox': [int(xs.min()), int(ys.min()), int(xs.max() + 1), int(ys.max() + 1)], 'changed_pixels': int(changed.sum()), 'outside_skull_halo_rectangles_RGBA_exact_body': True, 'all_opaque_body_RGBA_exact': True, 'footer_y720_plus_RGBA_exact': True, 'foot': [609, 1382], 'body_landmark_y': 296, 'ordinary_visible_used_not_departed': True, 'used_red_skull_and_original_role_red_gear_halo': True, 'adapted_stable_state_not_exact_original_animation': True, 'accepted': False, 'installed': False, 'native_QA': False, 'canonical_quest_item_beacon_light_activation_executed': False, 'hashes': {q.name: sha(q) for q in OUT.glob('*.png')}}
    record.update(recipe_version=1, provenance_source_round=459, public_reproduction_round=460)
    (OUT / 'provenance.json').write_text(json.dumps(record, indent=2) + '\n')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sheet', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    prepare(args.sheet, args.out)
