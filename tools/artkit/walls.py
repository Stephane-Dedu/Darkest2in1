"""Light the Sprawl gate and recover the fine ink of DD2's city walls.

    python walls.py <painted packs> <new private candidate folder>

Only the affected BC7 blocks change. Core PackFiles reads the resulting loose
pictures ahead of their volumes, so no geometry or pack has to be replaced.
"""
import argparse
from pathlib import Path
import struct
import zlib

import etcpak
import numpy as np
import texture2ddecoder

import soft
from place import Place


# The gate has one clipped half of the same wall as the room. The first
# triangle of each is intact and establishes the prefab's translation.
GATE = ('gates', 'dd2_city.gltf', 'Painted.Baked.1', 'paint-b8baff61c8a347e9.dd3t',
        1.22, [81, *range(98, 105)])
ROOM = ('dd2_city', 'room-gatehouse.gltf', 'Painted.Baked.0', 'paint-c63d44ebe6ff786e.dd3t',
        1.36, list(range(1439, 1451)))
HEAD = struct.Struct('<4s6i')


def gate_light(y):
    # The overhang hides the paint at about 4.55 from the room and 4.86 at
    # the wall. Ease the sRGB response down early enough for both views.
    t = np.clip((y - 3.4) / (4.86 - 3.4), 0., 1.)
    return (1 - t * t * (3 - 2 * t)) ** 2.5


def source_uv(triangles, original, uv, scale):
    """Match clipped triangles to the prefab in its own XY plane, including new corners."""
    offset = triangles[0] - original[0] * scale
    if np.ptp(offset, axis=0).max() > 1e-4:
        raise ValueError('The wall no longer starts with the expected triangle')
    local = (triangles - offset.mean(0)) / scale
    if np.max(np.abs(local[..., 2] - original[0, 0, 2])) > 1e-4:
        raise ValueError('Unexpected depth on the wall')

    def xy(t):
        return np.concatenate([t[..., :2], np.ones_like(t[..., 2:])], axis=-1)

    weights = xy(local)[:, None] @ np.linalg.inv(xy(original))
    scores = weights.min(axis=(-1, -2))
    if (scores.max(axis=1) < -1e-4).any():
        raise ValueError('A wall triangle no longer lies in its original face')
    parents = scores.argmax(axis=1)
    return weights[np.arange(len(local)), parents] @ uv[parents]


def city_wall():
    import bundles

    city = bundles.Bundles('biome_city_assets')
    _, points, uv, _, faces, material, _ = next(
        part for part in city.parts('city_bigwall_main') if part[5][0] == 'city_big_wall_main')
    fine = next(obj for obj in city.env.objects
                if obj.type.name == 'Texture2D' and obj.path_id == -4484552093175104293)
    if fine.peek_name() != 'city_big_wall_main' or material[1].path_id != 8340998433810329569:
        raise ValueError('Different city wall textures in this bundle')

    def tone(reader, size):
        image = reader.read().image
        if image.size != (size, size):
            raise ValueError('Unexpected city wall resolution')
        return np.asarray(image.convert('L'), dtype=np.float32)

    old, new = tone(material[1], 1024), tone(fine, 2048)
    broad = new.reshape(1024, 2, 1024, 2).mean((1, 3))
    front = faces[1437:1449]
    return points[front], uv[front], (old, new, broad)


def ink_gain(old, fine, broad):
    """Transfer local contrast only where the two editions agree on the drawing."""
    agreement = np.clip((38 - np.abs(old - broad)) / 28, 0., 1.)
    return 1 + agreement * np.clip((fine - broad) / (broad + 10), -.85, .55)


def footprint(part, faces, width, height):
    """UV chart in block-aligned bounds. Exclude blocks shared with any other face."""
    at = part.uv * [width, height]
    triangles = part.faces[faces]
    lo = np.floor(at[triangles].min((0, 1)) / 4).astype(int) * 4
    hi = np.ceil(at[triangles].max((0, 1)) / 4).astype(int) * 4
    if (lo < 0).any() or (hi > [width, height]).any() or (hi <= lo).any():
        raise ValueError('Wall outside its atlas')
    sheet = soft.Picture(*map(int, hi - lo))
    vertices = np.column_stack([at - lo, np.ones((len(at), 2))])
    sheet.draw(vertices, triangles)
    vertices[:, 2] = .5
    sheet.draw(vertices, np.delete(part.faces, faces, axis=0))
    cells = sheet.face.reshape(sheet.height // 4, 4, sheet.width // 4, 4)
    use = (cells.max((1, 3)) < len(faces)) & (cells.min((1, 3)) >= 0)
    return lo, sheet, use


def relight(blocks, part, faces, source, paints, gate, mip):
    """Read each mip in its own layout. The file and the UV chart count rows in opposite directions."""
    height, width = np.array(blocks.shape[:2]) * 4
    (x, y), sheet, use = footprint(part, faces, width, height)
    target = blocks[::-1][y//4:y//4+use.shape[0], x//4:x//4+use.shape[1]]
    rows, cols = np.nonzero(use)
    changes = 0
    for start in range(0, len(rows), 4096):
        r, c = rows[start:start+4096], cols[start:start+4096]
        # Read the texels in file order within each 4 x 4 block.
        j = (r[:, None] * 4 + np.repeat([3, 2, 1, 0], 4)).ravel()
        i = (c[:, None] * 4 + np.tile(np.arange(4), 4)).ravel()
        face, b = sheet.face[j, i], sheet.bary[j, i]
        gain = np.ones(len(i), np.float32)
        if mip == 0:
            u, v = np.einsum('ij,ijk->ik', b, source[face]).T
            gain *= ink_gain(*(soft.sample(p[..., None], u, v)[:, 0] for p in paints))
        if gate:
            world_y = part.points[part.faces[faces], 1]
            gain *= gate_light(np.einsum('ij,ij->i', b, world_y[face]))
        data = texture2ddecoder.decode_bc7(target[r, c].tobytes(), 4, 4 * len(r))
        rgba = np.frombuffer(data, np.uint8).reshape(-1, 4)[:, [2, 1, 0, 3]].copy()
        rgb = np.clip(np.rint(rgba[:, :3] * gain[:, None]), 0, 255).astype(np.uint8)
        changed = (rgb != rgba[:, :3]).reshape(-1, 48).any(axis=1)
        if not changed.any():
            continue
        rgba[:, :3] = rgb
        tile = rgba.reshape(-1, 64)[changed]
        packed = etcpak.compress_bc7(tile.tobytes(), 4, 4 * len(tile))
        target[r[changed], c[changed]] = np.frombuffer(packed, np.uint8).reshape(-1, 16)
        changes += len(tile)
    return changes


def rebuild(place, recipe, native):
    folder, file, name, image, scale, faces = recipe
    parts = [p for p in place.parts if p.image == image]
    if len(parts) != 1 or parts[0].name != name or not parts[0].solid:
        raise ValueError(f'Unexpected wall material in {file}')
    if any(image.encode() in place.pack.read(f) for f in place.pack.files if f.endswith('.gltf') and f != file):
        raise ValueError('Another place also uses the wall atlas')
    part = parts[0]
    points, uv, paints = native
    source = source_uv(part.points[part.faces[faces]], points, uv, scale)
    data = place.pack.read(image)
    kind, version, w, h, levels, fmt, length = HEAD.unpack_from(data)
    if (kind, version, levels, fmt) != (b'DD3T', 1, 4, 1) or w != h or w not in (2048, 4096):
        raise ValueError('Unexpected wall atlas layout')
    body = bytearray(zlib.decompress(data[HEAD.size:], -15))
    if length != len(body) or length != sum((w >> k) * (h >> k) for k in range(levels)):
        raise ValueError('Wrong number of BC7 blocks')
    at, counts = 0, []
    for mip in range(levels if folder == 'gates' else 1):
        level = np.frombuffer(body, np.uint8, w*h, at).reshape(h//4, w//4, 16)
        counts.append(relight(level, part, faces, source, paints, folder == 'gates', mip))
        at += w*h
        w, h = w//2, h//2
    if not all(counts):
        raise ValueError('No wall lighting changed')
    print(f'{file}: {counts} changed blocks by mip')
    packer = zlib.compressobj(6, zlib.DEFLATED, -15)
    return data[:HEAD.size] + packer.compress(body) + packer.flush()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('packs', type=Path)
    parser.add_argument('destination', type=Path)
    args = parser.parse_args()
    if args.destination.resolve().is_relative_to(args.packs.resolve()):
        parser.error('Write the candidate outside the installed packs')
    args.destination.mkdir(parents=True, exist_ok=False)
    native = city_wall()
    for recipe in (GATE, ROOM):
        folder, file, _, image, _, _ = recipe
        result = rebuild(Place(args.packs, folder, file), recipe, native)
        out = args.destination / folder / image
        out.parent.mkdir()
        out.write_bytes(result)
        print(out, len(result))


if __name__ == '__main__':
    main()
