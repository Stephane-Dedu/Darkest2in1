"""Prepare a generated Shambler thorn frame with local orb and spent-ring states.

All components are generated raster, not native geometry. The original sheet
retains its alpha. The same visible body and foot persist in both states.
This visual preparation does not execute the canonical torch/Summon outcome.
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
    if sha(SRC) != '5419f55bbb07b002b96a77690e9f9378832d1c4f4883f4b09d2bf471f21d76b6':
        raise ValueError('Generated original changed')
    with Image.open(SRC) as original:
        if original.mode != 'RGBA' or original.size != (1774, 887):
            raise ValueError('Retain the complete original RGBA component sheet')
        im = original.copy()
    boxes = {'body': (0, 0, 970, 887), 'orb': (970, 0, 1774, 615), 'ember': (970, 615, 1774, 887)}
    parts = {k: im.crop(b) for k, b in boxes.items()}
    raw = np.array(im)
    coverage = np.zeros(raw.shape[:2], np.uint8)
    for k, (x0, y0, x1, y1) in boxes.items():
        coverage[y0:y1, x0:x1] += 1
    _require(np.all(coverage[raw[:, :, 3] > 8] == 1), 'Retained component/state invariant failed')
    _require(im.getchannel('A').crop((940, 0, 1000, 887)).getextrema()[1] <= 1, 'Retained component/state invariant failed')
    _require(im.getchannel('A').crop((970, 600, 1774, 635)).getextrema()[1] <= 1, 'Retained component/state invariant failed')
    base = Image.new('RGBA', (970, 887))
    base.alpha_composite(parts['body'])
    placements = {'closed': ('orb', 0.65, (377, 122)), 'used': ('ember', 0.45, (439, 308))}
    states = {}
    allowed = np.zeros((887, 970), bool)
    for state, (part, scale, (x, y)) in placements.items():
        component = parts[part].resize((round(parts[part].width * scale), round(parts[part].height * scale)), Image.Resampling.LANCZOS)
        _require(x >= 0 and y >= 0 and (x + component.width <= 970) and (y + component.height <= 887), 'Retained component/state invariant failed')
        canvas = Image.new('RGBA', (970, 887))
        canvas.alpha_composite(component, (x, y))
        canvas.alpha_composite(parts['body'])
        states[state] = canvas
        allowed[y:y + component.height, x:x + component.width] = True
    c = np.array(states['closed'])
    u = np.array(states['used'])
    b = np.array(base)
    changed = np.any(c != u, axis=2)
    ys, xs = np.where(changed)
    _require(not np.any(changed & ~allowed), 'Retained component/state invariant failed')
    _require(np.array_equal(c[600:], u[600:]) and np.array_equal(c[600:], b[600:]), 'Retained component/state invariant failed')
    _require(np.array_equal(c[~allowed], b[~allowed]) and np.array_equal(u[~allowed], b[~allowed]), 'Retained component/state invariant failed')
    opaque = np.array(parts['body'])[:, :, 3] == 255
    _require(np.array_equal(c[opaque], b[opaque]) and np.array_equal(u[opaque], b[opaque]), 'Retained component/state invariant failed')
    _require(states['used'].getchannel('A').getextrema() == (0, 255), 'Retained component/state invariant failed')
    OUT.mkdir()
    for state, image in states.items():
        image.save(OUT / ('shamblers_altar_thorn-' + state + '.png'))
    record = {'round': 455, 'canonical_id': 'shamblers_altar', 'art_id': 'shamblers_altar_thorn', 'source': str(SRC), 'source_sha256': sha(SRC), 'recipe_sha256': sha(Path(__file__)), 'entire_frame_orb_ember_generated_raster_not_native_geometry': True, 'source_component_boxes': boxes, 'all_source_alpha_gt8_preserved_in_components_exactly_once': True, 'separator_gap_max_alpha': 1, 'no_alpha_normalization_or_body_repaint': True, 'canvas_size': [970, 887], 'state_components_behind_same_body': True, 'placements': {s: {'component': v[0], 'uniform_scale': v[1], 'offset': list(v[2])} for s, v in placements.items()}, 'changed_bbox': [int(xs.min()), int(ys.min()), int(xs.max() + 1), int(ys.max() + 1)], 'changed_pixels': int(changed.sum()), 'outside_state_rectangles_RGBA_exact_body': True, 'all_opaque_body_pixels_RGBA_exact': True, 'footer_y600_plus_RGBA_exact': True, 'foot': [604, 871], 'body_landmark_y': 11, 'ordinary_visible_used_not_departed': True, 'used_keeps_visible_frame_and_small_ember': True, 'adapted_stable_state_not_exact_original_animation': True, 'accepted': False, 'installed': False, 'native_QA': False, 'canonical_torch_Summon_executed': False, 'hashes': {p.name: sha(p) for p in OUT.glob('*.png')}}
    record.update(recipe_version=1, provenance_source_round=455, public_reproduction_round=456)
    (OUT / 'provenance.json').write_text(json.dumps(record, indent=2) + '\n')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sheet', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    prepare(args.sheet, args.out)
