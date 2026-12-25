"""Prepare a generated ancestral leather backpack and its local flap states.

The complete bag, map and flap components are generated raster, not native
geometry. Used keeps the original map and bag, with a folded-back flap.
This visual preparation never executes canonical no-item T_ANCESTOR loot.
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
    if sha(SRC) != '9abe59bd756e03b693b074ebe9fa3b718be48dbacbd3c9d231d3a3c549a6b11d':
        raise ValueError('Generated original changed')
    with Image.open(SRC) as original:
        if original.mode != 'RGBA' or original.size != (1774, 887):
            raise ValueError('Retain the complete original RGBA component sheet')
        im = original.copy()
    boxes = {'body': (0, 0, 1010, 887), 'closed_flap': (1010, 0, 1774, 640), 'folded_flap': (1010, 640, 1774, 887)}
    parts = {k: im.crop(v) for k, v in boxes.items()}
    raw = np.array(im)
    coverage = np.zeros(raw.shape[:2], np.uint8)
    for x0, y0, x1, y1 in boxes.values():
        coverage[y0:y1, x0:x1] += 1
    _require(np.all(coverage[raw[:, :, 3] > 8] == 1), 'Retained component/state invariant failed')
    _require(im.getchannel('A').crop((980, 0, 1030, 887)).getextrema()[1] <= 1, 'Retained component/state invariant failed')
    _require(im.getchannel('A').crop((1010, 630, 1774, 645)).getextrema()[1] <= 1, 'Retained component/state invariant failed')
    base = Image.new('RGBA', (1010, 887))
    base.alpha_composite(parts['body'])
    placements = {'closed': ('closed_flap', 0.79, (326, 145), 'above_body'), 'used': ('folded_flap', 0.79, (326, 275), 'behind_body')}
    states = {}
    allowed = np.zeros((887, 1010), bool)
    for state, (part, scale, (x, y), order) in placements.items():
        card = parts[part].resize((round(parts[part].width * scale), round(parts[part].height * scale)), Image.Resampling.LANCZOS)
        _require(0 <= x and 0 <= y and (x + card.width <= 1010) and (y + card.height <= 887), 'Retained component/state invariant failed')
        if order == 'above_body':
            canvas = base.copy()
            canvas.alpha_composite(card, (x, y))
        else:
            canvas = Image.new('RGBA', (1010, 887))
            canvas.alpha_composite(card, (x, y))
            canvas.alpha_composite(parts['body'])
        states[state] = canvas
        allowed[y:y + card.height, x:x + card.width] = True
    c = np.array(states['closed'])
    u = np.array(states['used'])
    b = np.array(base)
    changed = np.any(c != u, axis=2)
    ys, xs = np.where(changed)
    _require(not np.any(changed & ~allowed), 'Retained component/state invariant failed')
    _require(np.array_equal(c[660:], u[660:]) and np.array_equal(c[660:], b[660:]), 'Retained component/state invariant failed')
    _require(np.array_equal(c[~allowed], b[~allowed]) and np.array_equal(u[~allowed], b[~allowed]), 'Retained component/state invariant failed')
    map_mask = np.zeros((887, 1010), bool)
    map_mask[:333, 550:810] = True
    map_mask &= b[:, :, 3] == 255
    _require(int(map_mask.sum()) == 151, 'Retained component/state invariant failed')
    _require(np.array_equal(c[map_mask], b[map_mask]) and np.array_equal(u[map_mask], b[map_mask]), 'Retained component/state invariant failed')
    _require(states['used'].getchannel('A').getextrema() == (0, 255), 'Retained component/state invariant failed')
    OUT.mkdir()
    for state, image in states.items():
        image.save(OUT / ('ancestors_knapsack_leather-' + state + '.png'))
    record = {'round': 457, 'canonical_id': 'ancestors_knapsack', 'art_id': 'ancestors_knapsack_leather', 'source': str(SRC), 'source_sha256': sha(SRC), 'recipe_sha256': sha(Path(__file__)), 'entire_backpack_map_flaps_generated_raster_not_native_geometry': True, 'source_component_boxes': boxes, 'all_original_alpha_gt8_preserved_in_components_exactly_once': True, 'separator_gap_max_alpha': 1, 'no_alpha_normalization_body_repaint_or_full_used_redraw': True, 'canvas_size': [1010, 887], 'placements': {s: {'component': v[0], 'uniform_scale': v[1], 'offset': list(v[2]), 'order': v[3]} for s, v in placements.items()}, 'changed_bbox': [int(xs.min()), int(ys.min()), int(xs.max() + 1), int(ys.max() + 1)], 'changed_pixels': int(changed.sum()), 'outside_flap_rectangles_RGBA_exact_body': True, 'footer_rows_y660_plus_RGBA_exact': True, 'fixed_opaque_map_ROI': [550, 0, 810, 333], 'fixed_opaque_map_pixels_RGBA_exact': int(map_mask.sum()), 'foot': [548, 834], 'body_landmark_y': 25, 'used_retains_same_map_body_and_base': True, 'ordinary_nonempty_used_not_departed': True, 'adapted_stable_state_not_exact_original_animation': True, 'accepted': False, 'installed': False, 'native_QA': False, 'canonical_no_item_T_ANCESTOR_loot_executed': False, 'accepted_incursion_knapsack388_unmodified': True, 'hashes': {q.name: sha(q) for q in OUT.glob('*.png')}}
    record.update(recipe_version=1, provenance_source_round=457, public_reproduction_round=458)
    (OUT / 'provenance.json').write_text(json.dumps(record, indent=2) + '\n')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sheet', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    prepare(args.sheet, args.out)
