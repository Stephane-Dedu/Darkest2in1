"""Prepare a generated floor teleporter with removable mist and inner pool.

The floor and mist are generated raster, not native geometry. The complete
visible floor and front contact persist after the closed-state mist departs.
Original alpha0..254 remains intact. This never runs no-item goals or transport.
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
    if sha(SRC) != 'd83d605663ba1a40f8762ac92806af7b718dc6254025119ca192fd2aef134211':
        raise ValueError('Generated original changed')
    with Image.open(SRC) as original:
        if original.mode != 'RGBA' or original.size != (1774, 887) or original.getchannel('A').getextrema() != (0, 254):
            raise ValueError('Retain the complete original RGBA component sheet and alpha')
        im = original.copy()
    boxes = {'floor': (0, 0, 1170, 887), 'mist_pool': (1170, 100, 1774, 820)}
    parts = {k: im.crop(v) for k, v in boxes.items()}
    raw = np.array(im)
    coverage = np.zeros(raw.shape[:2], np.uint8)
    recon = np.zeros_like(raw)
    for x0, y0, x1, y1 in boxes.values():
        coverage[y0:y1, x0:x1] += 1
        recon[y0:y1, x0:x1] = raw[y0:y1, x0:x1]
    _require(np.all(coverage[raw[:, :, 3] > 8] == 1) and np.array_equal(recon[raw[:, :, 3] > 8], raw[raw[:, :, 3] > 8]), 'Retained component/state invariant failed')
    _require(int(raw[:, :, 3][coverage == 0].max()) <= 8, 'Retained component/state invariant failed')
    _require(im.getchannel('A').crop((1150, 0, 1175, 887)).getextrema()[1] <= 4, 'Retained component/state invariant failed')
    _require(im.getchannel('A').crop((0, 0, 1, 887)).getextrema()[1] <= 2, 'Retained component/state invariant failed')
    size = (1350, 1300)
    floor_offset = (60, 380)
    mist_scale = 0.95
    mist_offset = (371, 454)
    card = parts['mist_pool'].resize((round(parts['mist_pool'].width * mist_scale), round(parts['mist_pool'].height * mist_scale)), Image.Resampling.LANCZOS)
    x, y = mist_offset
    _require(x >= 0 and y >= 0 and (x + card.width <= size[0]) and (y + card.height <= size[1]), 'Retained component/state invariant failed')
    base = Image.new('RGBA', size)
    base.alpha_composite(parts['floor'], floor_offset)
    closed = Image.new('RGBA', size)
    closed.alpha_composite(card, mist_offset)
    closed.alpha_composite(parts['floor'], floor_offset)
    used = base.copy()
    c = np.array(closed)
    u = np.array(used)
    b = np.array(base)
    changed = np.any(c != u, axis=2)
    ys, xs = np.where(changed)
    allowed = np.zeros((size[1], size[0]), bool)
    allowed[y:y + card.height, x:x + card.width] = True
    _require(not np.any(changed & ~allowed) and np.array_equal(c[~allowed], b[~allowed]), 'Retained component/state invariant failed')
    _require(np.array_equal(c[1140:], u[1140:]) and np.array_equal(c[1140:], b[1140:]), 'Retained component/state invariant failed')
    _require(used.getchannel('A').getextrema() == (0, 254) and closed.getchannel('A').getextrema()[1] > 8, 'Retained component/state invariant failed')
    _require(parts['floor'].getchannel('A').point(lambda a: 255 if a > 128 else 0).getbbox() == (19, 549, 1139, 806), 'Retained component/state invariant failed')
    OUT.mkdir()
    for state, image in [('closed', closed), ('used', used)]:
        image.save(OUT / ('teleporter_floor-' + state + '.png'))
    record = {'round': 461, 'canonical_id': 'teleporter', 'art_id': 'teleporter_floor', 'source': str(SRC), 'source_sha256': sha(SRC), 'recipe_sha256': sha(Path(__file__)), 'whole_floor_and_mist_pool_generated_raster_not_native_geometry': True, 'source_component_boxes': boxes, 'all_original_alpha_gt8_preserved_exactly_once_in_components': True, 'excluded_source_pixels_max_alpha': int(raw[:, :, 3][coverage == 0].max()), 'separator_gap_max_alpha': 4, 'original_first_column_max_alpha': 2, 'original_alpha_extrema': [0, 254], 'no_alpha_normalization_repaint_or_used_redraw': True, 'canvas_size': list(size), 'same_floor_offset': list(floor_offset), 'mist_pool_uniform_scale': mist_scale, 'mist_pool_offset': list(mist_offset), 'mist_pool_size': list(card.size), 'closed_adds_only_mist_pool_behind_same_floor': True, 'used_is_exact_composited_floor_base': True, 'changed_bbox': [int(xs.min()), int(ys.min()), int(xs.max() + 1), int(ys.max() + 1)], 'changed_pixels': int(changed.sum()), 'outside_mist_rectangle_RGBA_exact_floor_base': True, 'footer_rows_y1140_plus_and_front_contact_RGBA_exact': True, 'foot': [638, 1185], 'scale_landmarks': [[81, 1040], [1195, 1040]], 'front_contact_plane_not_DD1_sprite_origin': 'Shared frontmost opaque floor-tip y, native actor/floor placement QA remains pending. Same horizontal physical diameter in both states. No fitter/pixel/display/foot policy changes.', 'ordinary_visible_nonempty_used_not_departed': True, 'adapted_stable_state_not_exact_original_animation': True, 'accepted': False, 'installed': False, 'native_QA': False, 'canonical_no_item_goal_activation_teleport_or_natural_route_executed': False, 'hashes': {q.name: sha(q) for q in OUT.glob('*.png')}}
    record.update(recipe_version=1, provenance_source_round=461, public_reproduction_round=462)
    (OUT / 'provenance.json').write_text(json.dumps(record, indent=2) + '\n')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sheet', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    prepare(args.sheet, args.out)
