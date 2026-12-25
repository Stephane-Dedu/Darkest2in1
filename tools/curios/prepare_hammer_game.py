"""Reproduce the generated Amusing Game cage and its two visual states.

The complete body and pieces are generated raster art, not native geometry.
Two guarded imagegen originals rebuild the bounded correction master: remove an
unwanted front handle and replace the mistaken bone-heap with skull fragments.
Both states share that same cage, hands, left mallet and ground. Closed adds an
intact skull and front mallet; used adds fragments and repositions the same tool.
This adapted visual state never executes canonical shovel loot or other effects.
"""
import argparse
import hashlib
import io
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def _require(condition, message):
    if not condition:
        raise ValueError(message)


def _original(path, digest):
    if sha(path) != digest:
        raise ValueError("Generated original changed")
    with Image.open(path) as image:
        if image.mode != "RGBA" or image.size != (1774, 887):
            raise ValueError("Retain the complete original RGBA component sheet")
        return image.copy()


def prepare(sheet, correction, output):
    sheet, correction, OUT = (Path(p).resolve() for p in (sheet, correction, output))
    repo = Path(__file__).resolve().parents[2]
    if any(p.is_relative_to(repo) for p in (sheet, correction, OUT)) or OUT.exists():
        raise ValueError("Use the retained private originals and a new private output")
    im = _original(sheet, "f69747f2a1f9fdfa335038b078ef007ec4e572c65929c4922a411000a9c0a42d")
    edited = _original(correction, "51a3cbaecfdcb83b26ba9f823d4ed37a78dc14d31a8410bff0715545e94a42ad")
    before = np.array(im)
    repair_boxes = ((450, 415, 585, 715), (965, 565, 1465, 870))
    repair_mask = np.zeros(before.shape[:2], bool)
    for box in repair_boxes:
        im.paste(edited.crop(box), box[:2])
        x0, y0, x1, y1 = box
        repair_mask[y0:y1, x0:x1] = True
    _require(np.array_equal(before[~repair_mask], np.array(im)[~repair_mask]),
             "Master changed outside the local repair windows")
    encoded = io.BytesIO()
    im.save(encoded, format="PNG")
    master_hash = hashlib.sha256(encoded.getvalue()).hexdigest()
    _require(master_hash == "55f91f1dff41bf5e241ff1baeeae905b85abedef7152ef449db6a9a219969365",
             "Corrected master differs from the reviewed private master")
    boxes = {'body': (0, 80, 950, 887), 'intact': (1000, 180, 1405, 550), 'broken': (960, 565, 1465, 870), 'mallet': (1490, 220, 1755, 840)}
    parts = {name: im.crop(box) for name, box in boxes.items()}
    raw = np.array(im)
    recon = np.zeros_like(raw)
    for name, box in boxes.items():
        x0, y0, x1, y1 = box
        arr = np.array(parts[name])
        visible = arr[:, :, 3] > 8
        region = recon[y0:y1, x0:x1]
        _require(not np.any((region[:, :, 3] > 8) & visible), 'Retained component/state invariant failed')
        region[visible] = arr[visible]
    _require(np.array_equal(recon[raw[:, :, 3] > 8], raw[raw[:, :, 3] > 8]), 'Retained component/state invariant failed')
    canvas_size = (1120, 1184)
    body_offset = (80, 360)
    base = Image.new('RGBA', canvas_size)
    base.paste(parts['body'], body_offset)
    closed = base.copy()
    used = base.copy()

    def resize(image, scale):
        return image.resize((round(image.width * scale), round(image.height * scale)), Image.Resampling.LANCZOS)
    intact = resize(parts['intact'], 0.72)
    broken = resize(parts['broken'], 0.63)
    mallet = resize(parts['mallet'], 0.65)
    intact_offset = (462, 194)
    broken_offset = (452, 262)
    closed_mallet_offset = (519, 672)
    angle = 60.0
    rotated = mallet.rotate(angle, resample=Image.Resampling.BICUBIC, expand=True)
    p = (131 * 0.65, 526 * 0.65)
    dx = p[0] - mallet.width / 2
    dy = p[1] - mallet.height / 2
    r = math.radians(angle)
    rotated_head = (rotated.width / 2 + math.cos(r) * dx + math.sin(r) * dy, rotated.height / 2 - math.sin(r) * dx + math.cos(r) * dy)
    used_head_target = (625, 385)
    used_mallet_offset = tuple((round(used_head_target[i] - rotated_head[i]) for i in (0, 1)))
    placements = {'closed': [('intact', intact, intact_offset), ('mallet', mallet, closed_mallet_offset)], 'used': [('broken', broken, broken_offset), ('mallet_rotated', rotated, used_mallet_offset)]}
    for state, canvas in [('closed', closed), ('used', used)]:
        for name, image, offset in placements[state]:
            _require(0 <= offset[0] and 0 <= offset[1] and (offset[0] + image.width <= canvas.width) and (offset[1] + image.height <= canvas.height), 'Retained component/state invariant failed')
            canvas.alpha_composite(image, offset)
    c = np.array(closed)
    u = np.array(used)
    changed = np.any(c != u, axis=2)
    ys, xs = np.where(changed)
    delta = [int(xs.min()), int(ys.min()), int(xs.max() + 1), int(ys.max() + 1)]
    allowed = np.zeros(c.shape[:2], bool)
    for records in placements.values():
        for name, image, (x, y) in records:
            allowed[y:y + image.height, x:x + image.width] = True
    _require(not np.any(changed & ~allowed), 'Retained component/state invariant failed')
    _require(np.array_equal(c[1100:], u[1100:]), 'Retained component/state invariant failed')
    _require(np.array_equal(c[~allowed], np.array(base)[~allowed]), 'Retained component/state invariant failed')
    OUT.mkdir(parents=True)
    for state,image in [('closed',closed),('used',used)]:image.save(OUT/('cc_hammer_game_design-'+state+'.png'))
    record = {
        'recipe_version': 1,
        'provenance_source_round': 452,
        'canonical_id': 'cc_hammer_game',
        'art_id': 'cc_hammer_game_design',
        'master_rebuilt_in_memory_from_guarded_originals': True,
        'master_sha256': master_hash,
        'recipe_sha256': sha(Path(__file__)),
        'whole_body_and_state_components_generated_raster_not_native_geometry': True,
        'source_component_boxes': boxes,
        'all_master_alpha_gt8_preserved_in_components_exactly_once': True,
        'no_alpha_normalization_or_thresholding_inside_components': True,
        'canvas_size': canvas_size,
        'body_offset': body_offset,
        'intact_scale': 0.72,
        'broken_scale': 0.63,
        'same_front_mallet_scale': 0.65,
        'used_mallet_rotation_degrees': angle,
        'used_mallet_head_target': used_head_target,
        'placements': {state: [{'component': name, 'size': list(image.size), 'offset': list(offset)} for name, image, offset in records] for state, records in placements.items()},
        'changed_bbox': delta,
        'changed_pixels': int(changed.sum()),
        'outside_component_rectangles_RGBA_exact_body': True,
        'all_footer_rows_y1100_plus_RGBA_exact': True,
        'closed_intact_skull_and_front_mallet_used_broken_skull_and_repositioned_same_mallet': True,
        'body_and_fixed_left_mallet_hands_roots_unchanged': True,
        'adapted_stable_state_not_exact_original_animation': True,
        'foot': [544, 1152],
        'body_landmark_y': 394,
        'accepted': False,
        'installed': False,
        'native_QA': False,
        'canonical_shovel_loot_and_ordinary_mechanics_executed': False,
        'hashes': {p.name: sha(p) for p in OUT.glob('*.png')},
        'source_sheet': str(sheet),
        'source_sheet_sha256': sha(sheet),
        'correction_original': str(correction),
        'correction_original_sha256': sha(correction),
        'repair_boxes': repair_boxes,
        'outside_repair_RGBA_exact_first_original': True,
        'both_raw_originals_preserved_unchanged': True,
        'all_first_original_visible_pixels_preserved': False,
    }
    (OUT / "provenance.json").write_text(json.dumps(record, indent=2) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sheet", type=Path, required=True)
    parser.add_argument("--correction", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    prepare(args.sheet, args.correction, args.out)
