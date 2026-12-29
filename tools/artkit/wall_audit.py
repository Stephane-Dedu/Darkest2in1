"""Rank exposed upright paint in the art kit's 1920 x 720 framing.

    python wall_audit.py <packs> [dd2_city/room-gatehouse gates/dd2_city ...] --csv <report.csv>

Each row covers one opaque part at one camera position. A stretch of 2 means
one source texel spans two screen pixels in its most magnified direction.
Counts include only depth winners within 30 degrees of vertical. The deficit
adds max(0, 1 - 1/stretch) per pixel. The priority face is the zero-based
triangle contributing the most. Transparent cards, actors, the runtime gate
shade and floor overlays are absent. Review the artwork separately since a
dense atlas can also hold soft paint.
"""
import argparse
import csv
import json
import struct
from pathlib import Path

import numpy as np

import soft
from pack import Pack
from place import Place, _place


def views(packs, loose=None):
    """Camera x in the original model and the pixel column of its anchor."""
    def open_pack(region):
        return Pack(Path(packs) / region, Path(loose) / region if loose else None)

    roots = [Path(packs)] + ([Path(loose)] if loose else [])
    names = {p.stem for p in Path(packs).glob('*.000')}
    for root in roots:
        names.update(p.parent.name for p in root.glob('*/view.json'))
    for region in sorted(n for n in names if n.startswith(('dd2_', 'darkestdungeon_'))):
        pack = open_pack(region)
        manifest = json.loads(pack.read('view.json'))
        for room in manifest['rooms']:
            yield region, room['file'], [(room['start'], 960)]
        for hall in manifest['corridors']:
            # The anchor moves to x=1320 in model space when the corridor is mirrored.
            track = np.linspace(hall['start'], hall['end'], 5)
            yield region, hall['file'], [(x, col) for x in track for col in (600, 1320)]
        # Older exits still stand in when a gate pack is absent.
        for name, positions in [('entry.gltf', [0]), ('travel.gltf', [-6, 3, 12])]:
            if name in pack.files or (loose and (Path(loose) / region / name).is_file()):
                yield region, name, [(x, 960) for x in positions]
    # Several Mountain quests can share a single camp and gate.
    for region, key, field, positions in [('camp', 'camps', 'file', [0]), ('gates', 'gates', 'gate', [-9.7, -5, 5, 10.2])]:
        manifest = key + '.json'
        if region in names or any((root / region / manifest).is_file() for root in roots):
            entries = json.loads(open_pack(region).read(manifest))[key]
            for file in dict.fromkeys(entry[field] for entry in entries):
                yield region, file, [(x, 960) for x in positions]


def dimensions(pack, image):
    data = pack.read(image)
    if len(data) < 28 or data[:8] != b'DD3T\x01\x00\x00\x00':
        raise ValueError(f'Bad painted picture header: {image}')
    size = struct.unpack_from('<ii', data, 8)
    if any(n < 4 or n > 4096 or n % 4 for n in size):
        raise ValueError(f'Bad painted picture size: {image}')
    return size


def gradients(vertices, texels):
    """Derivatives of (screen_x * depth, screen_y * depth, depth) by texel."""
    xyz = vertices[:, :, :3].copy()
    xyz[:, :, :2] *= xyz[:, :, 2:]
    a, b = xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]
    u, v = (texels[:, 1] - texels[:, 0]).T
    r, s = (texels[:, 2] - texels[:, 0]).T
    det = u * s - v * r
    # A collapsed chart can represent flat paint. Report those pixels separately.
    valid = np.isfinite(det) & (np.abs(det) > 1e-10)
    det = np.where(valid, det, 1)
    du = (a * s[:, None] - b * v[:, None]) / det[:, None]
    dv = (b * u[:, None] - a * r[:, None]) / det[:, None]
    return du, dv, valid


def stretch(du, dv, x, y, depth):
    """Largest singular value of the local texel-to-pixel Jacobian after projection."""
    a, b = du[:, 0] - x * du[:, 2], dv[:, 0] - x * dv[:, 2]
    c, d = du[:, 1] - y * du[:, 2], dv[:, 1] - y * dv[:, 2]
    return (np.hypot(a + d, b - c) + np.hypot(a - d, b + c)) / (2 * depth)


def measure(seen, first, part, projection, size):
    """Measure exposed pixels only. Flat ground and other solids still occlude walls."""
    a, b, c = part.points[part.faces].transpose(1, 0, 2)
    normal = np.cross(b - a, c - a)
    length = np.linalg.norm(normal, axis=1)
    upright = (length > 0) & (np.abs(normal[:, 1]) <= .5 * length)
    select = np.zeros(seen.count + 1, bool)  # -1 is the empty background
    select[first:first + len(upright)] = upright
    yy, xx = np.nonzero(select[seen.face])
    if not len(xx):
        return None
    ids = seen.face[yy, xx] - first
    vertices = projection[part.faces]
    du, dv, valid = gradients(vertices, part.uv[part.faces] * size)
    known = valid[ids]
    unknown = len(ids) - np.count_nonzero(known)
    ids, yy, xx = ids[known], yy[known], xx[known]
    ratios = np.empty(len(ids))
    for start in range(0, len(ids), 65536):
        batch = slice(start, start + 65536)
        i, x, y = ids[batch], xx[batch], yy[batch]
        z = np.einsum('ij,ij->i', seen.bary[y, x], vertices[i, :, 2])
        ratios[batch] = stretch(du[i], dv[i], x + .5, y + .5, z)
    # A broad, moderately stretched face deserves attention before a tiny sliver.
    loss = np.bincount(ids, weights=1 - 1 / np.maximum(1, ratios))
    median, p90 = np.percentile(ratios, [50, 90]).round(3) if len(ids) else ('', '')
    return dict(wall_px=len(xx) + unknown, collapsed_uv_px=unknown, median=median, p90=p90,
                over_1px=int(np.sum(ratios > 1)), over_2px=int(np.sum(ratios > 2)),
                deficit=round(float(loss.sum())), priority_face=int(loss.argmax()) if loss.any() else '')


def audit(place, cameras):
    parts = [p for p in place.parts if p.solid or p.name.startswith('Painted.Firmament')]
    sizes = {name: dimensions(place.pack, name) for name in {p.image for p in parts if p.solid}}
    for x, anchor in cameras:
        seen = soft.Picture(1920, 720)
        solids = []
        for p in parts:
            projected = _place(p.points, x, 1.)
            projected[:, 0] += anchor - 960
            first = seen.draw(projected, p.faces)
            if p.solid:
                solids.append((first, p, projected))
        for first, p, projected in solids:
            result = measure(seen, first, p, projected, sizes[p.image])
            if result:
                yield dict(camera_x=x, anchor=anchor, material=p.name, image=p.image, **result)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('packs', type=Path)
    parser.add_argument('places', nargs='*')
    parser.add_argument('--csv', type=Path, required=True)
    parser.add_argument('--loose', type=Path, help='Root of loose scene overrides to read ahead of packed data')
    args = parser.parse_args()
    rows, found = [], set()
    for region, file, cameras in views(args.packs, args.loose):
        name = f'{region}/{Path(file).stem}'
        if args.places and name not in args.places:
            continue
        found.add(name)
        for result in audit(Place(args.packs, region, file, args.loose), cameras):
            rows.append(dict(place=name, **result))
    missing = set(args.places) - found
    if missing:
        parser.error(f'Unknown places: {sorted(missing)}')
    if not rows:
        parser.error('No exposed upright paint')
    rows.sort(key=lambda row: -row['deficit'])
    with args.csv.open('w', encoding='utf-8', newline='') as out:
        writer = csv.DictWriter(out, fieldnames=rows[0])
        writer.writeheader()
        writer.writerows(rows)
    print(f'{len(found)} places, {len(rows)} visible part/views in {args.csv}')


if __name__ == '__main__':
    main()
