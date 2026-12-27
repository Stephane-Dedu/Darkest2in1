"""Takes the haze out of the painted valley (pack `estate`), whose paint was baked with it.

    python valley.py <packs> <folder> [half]     writes the pack's files into the folder, the regions' paint cleared

The owner wants the quest map without mist. The haze lies in the pictures, stronger with the distance and towards the
ground, in another colour over every region. DD2's art has black ink everywhere, so the darkest paint round a place shows
how much haze lies there: that much is taken off, and what is left gets back the light the haze had taken. The low banks
of mist drawn over the regions go as well; the smoke of the burning city stays. Behind the city the plain had a hole that
the haze had hidden: it is closed.
"""
import json
import multiprocessing
import os
import struct
import sys
import zlib

import etcpak
import numpy as np
from PIL import Image
from scipy import interpolate, ndimage

import soft
from place import Place, picture as opened

STEP = np.array([22., 5., 22.])     # one cell of the haze's grid: wide, high, deep
LOW = .02                           # the share of a cell's paint that counts as its ink
GOES = .9                           # how much of the haze goes
FAR, FAR_GOES = (520., 900.), .6    # beyond the regions the plain and the Mountain keep more of it, or their edges turn hard
HIDES = .075                        # how light the haze is where it hides everything
MIPS = 5
WEST, SOUTH, WIDE, DEEP = 4, 472, 144, 272   # the hole in the plain behind the Sprawl


def light(colour):
    colour = colour.astype(np.float32) / 255
    return np.where(colour <= .04045, colour / 12.92, ((colour + .055) / 1.055) ** 2.4)


def paint(colour):
    colour = np.clip(colour, 0, 1)
    return np.where(colour <= .0031308, colour * 12.92, 1.055 * colour ** (1 / 2.4) - .055) * 255


def hazy(part):
    """The Mountain, the regions and the ground between them; not the sky, the ridges, fires, halos and smoke."""
    words = part.name.split('.')
    return part.image is not None and (words[0] == 'Town' or words[1].isdigit())


def texels(part, width, height):
    """Which pixels of its picture a part uses, and where in the valley they are."""
    sheet = soft.Picture(width, height)
    ones = np.ones(len(part.uv))
    sheet.draw(np.column_stack([part.uv[:, 0] * width, part.uv[:, 1] * height, ones, ones]), part.faces)
    used = sheet.face >= 0
    corners = part.points.astype(np.float32)[part.faces[sheet.face[used]]]
    return used, (corners * sheet.bary[used][:, :, None]).sum(1)


class Haze:
    """How much light the haze adds at any place of the valley."""

    def __init__(self, places, colours, eye):
        self.eye, self.low = eye, places.min(0) - STEP
        size = np.ceil((places.max(0) - self.low) / STEP).astype(int) + 2
        cell = np.ravel_multi_index(np.round((places - self.low) / STEP).astype(int).T, size)
        order = np.argsort(cell, kind='stable')
        cells, start, count = np.unique(cell[order], return_index=True, return_counts=True)
        enough = count >= 60
        ink = np.full((np.prod(size), 3), np.nan, np.float32)
        for c, s, n in zip(cells[enough], start[enough], count[enough]):
            ink[c] = np.quantile(colours[order[s:s + n]], LOW, axis=0)
        ink = ink.reshape(*size, 3)
        known = ~np.isnan(ink[..., 0])
        self.grid = np.stack([self._spread(ink[..., c], known) for c in range(3)])

    @staticmethod
    def _spread(ink, known):
        """The lower envelope beside a cell, smooth, and carried on into cells without paint."""
        least = ndimage.minimum_filter(np.where(known, ink, np.inf), (3, 1, 3))
        most = ndimage.maximum_filter(np.where(np.isfinite(least), least, -np.inf), (3, 1, 3))
        value, weight = np.where(known, np.minimum(most, ink), 0.), known.astype(np.float32)
        out, held = np.zeros_like(value), np.zeros_like(value)
        for wide in (.7, 1.4, 3., 8., 30.):
            around = ndimage.gaussian_filter(weight, wide)
            here = ndimage.gaussian_filter(value, wide) / np.maximum(around, 1e-12)
            share = np.clip(around * 8, 0, 1) * (1 - held)
            out += here * share
            held += share
        return out / np.maximum(held, 1e-6)

    def at(self, places):
        """What is taken off at these places."""
        where = ((places - self.low) / STEP).T
        light = np.stack([ndimage.map_coordinates(g, where, order=1, mode='nearest') for g in self.grid], 1)
        away = np.clip((np.linalg.norm(places - self.eye, axis=1) - FAR[0]) / (FAR[1] - FAR[0]), 0, 1)
        return light * (GOES + (FAR_GOES - GOES) * away * away * (3 - 2 * away))[:, None]


def picture(page):
    """A page as the mod's packed picture: BC7 with its smaller sizes, lowest row first."""
    high, wide = page.shape[:2]
    image, blocks = Image.fromarray(page[::-1].copy(), 'RGBA'), []
    for k in range(MIPS):
        small = image if k == 0 else image.resize((wide >> k, high >> k), Image.BOX)
        blocks.append(etcpak.compress_bc7(small.tobytes(), *small.size))
    raw = b''.join(blocks)
    packer = zlib.compressobj(6, zlib.DEFLATED, -15)
    return struct.pack('<4s6i', b'DD3T', 1, wide, high, MIPS, 1, len(raw)) + packer.compress(raw) + packer.flush()


def measure(place):
    places, colours = [], []
    for part in filter(hazy, place.parts):
        page = place.paint(part.image)[2::4, 2::4]
        used, at = texels(part, page.shape[1], page.shape[0])
        solid = page[used][:, 3] > 128
        places.append(at[solid])
        colours.append(light(page[used][solid, :3]))
    eye = json.loads(place.pack.read('estate.json'))['view']['eye']
    return Haze(np.concatenate(places), np.concatenate(colours), np.array(eye, np.float32))


def clear(place, image, haze, step=1):
    """One page without its haze: how near the haze comes to hiding all tells how much light the paint gets back."""
    page = place.paint(image)[step // 2::step, step // 2::step]
    veil, held = np.zeros((*page.shape[:2], 3), np.float32), np.zeros(page.shape[:2], bool)
    for part in place.parts:
        if part.image != image:
            continue
        used, at = texels(part, page.shape[1], page.shape[0])
        veil[used] = haze.at(at)
        held |= used
    near = ndimage.distance_transform_edt(~held, return_distances=False, return_indices=True)
    veil = veil[near[0], near[1]]
    hidden = np.clip(veil.mean(2) / HIDES, 0, .6)[:, :, None]
    out = page.copy()
    out[..., :3] = np.round(paint(np.maximum(light(page[..., :3]) - veil, 0) / (1 - hidden)))
    return out


def main(packs, folder, half=None):
    place = Place(packs, 'estate', 'estate.gltf')
    os.makedirs(folder, exist_ok=True)
    haze = measure(place)
    pages = sorted({p.image for p in place.parts if hazy(p)})
    place._pictures.clear()
    # A page takes about 1.5 GB while it is worked on; each has a process of its own, which gives that back.
    with multiprocessing.get_context('spawn').Pool(3, maxtasksperchild=1) as workers:
        workers.starmap(_page, [(packs, folder, file, haze, 2 if half else 1) for file in pages], chunksize=1)
    plain = behind_the_city(place)
    with open(f'{folder}/{plain.image}', 'rb') as cleared:
        place._pictures[plain.image] = opened(cleared.read())
    *shape, ground = field(place, plain)
    _write(folder, 'field.dd3t', picture(ground))
    gltf, numbers = with_part(without_mist(place.gltf), place.bin, 'Painted.Field', 'field.dd3t', *shape)
    for file in place.pack.files:
        if file == place.file:
            _write(folder, file, json.dumps(gltf, separators=(',', ':')).encode())
        elif file == gltf['buffers'][0]['uri']:
            _write(folder, file, numbers)
        elif file not in pages:
            _write(folder, file, place.pack.read(file))


def _page(packs, folder, file, haze, step):
    _write(folder, file, picture(clear(Place(packs, 'estate', 'estate.gltf'), file, haze, step)))


def _write(folder, file, data):
    with open(f'{folder}/{file}', 'wb') as out:
        out.write(data)
    print(file, len(data), flush=True)


def behind_the_city(place):
    """The part that is the plain on both sides of the hole."""
    def share(part):
        x, _, z = part.points[part.faces].mean(1).T
        return ((abs(x - WEST) < WIDE) & (z > SOUTH) & (z < SOUTH + DEEP)).sum()
    return max((p for p in place.parts if hazy(p) and not p.name.endswith('.cut')), key=share)


def field(place, plain, cell=8, fine=4):
    """The plain behind the Sprawl, which only the Mountain's view crosses and the bake left out: a sheet across the hole
    at the heights of its rim. Its paint runs from rim to rim, with the strokes of the field to the west."""
    west, south, wide, deep = WEST, SOUTH, WIDE, DEEP
    page = place.paint(plain.image)
    ground, there = _from_above(plain, page, west, south, wide, deep, fine)
    strokes, whole = _from_above(plain, page, west - wide, south, wide, deep, fine)
    broad = _across(ground, there, 16)
    even = _across(strokes, whole, 16)
    sketch = np.where(whole[..., None], broad * strokes / np.maximum(even, 1e-4), broad)
    rim = np.clip(ndimage.distance_transform_edt(there) / (6 * fine), 0, 1)[..., None]
    sketch = np.where(there[..., None], ground * rim + sketch * (1 - rim), sketch)
    sheet = np.concatenate([np.round(paint(sketch)), np.full((*there.shape, 1), 255)], 2).astype(np.uint8)

    xs, zs = np.meshgrid(np.arange(0, wide + 1, cell), np.arange(0, deep + 1, cell))
    number = np.arange(xs.size).reshape(xs.shape)
    a, b, c, d = (q.ravel() for q in (number[:-1, :-1], number[:-1, 1:], number[1:, :-1], number[1:, 1:]))
    faces = np.concatenate([np.column_stack([a, c, b]), np.column_stack([b, c, d])])
    whole_cell = there.reshape(deep // cell, cell * fine, wide // cell, cell * fine).all((1, 3)).ravel()
    faces = faces[~np.tile(whole_cell, 2)]
    here = np.column_stack([xs.ravel() + west, zs.ravel() + south]).astype(float)
    rim_points = plain.points[(np.abs(plain.points[:, [0, 2]] - [west + wide / 2, south + deep / 2]) < [wide, deep]).all(1)]
    high = interpolate.griddata(rim_points[:, [0, 2]], rim_points[:, 1], here, 'linear')
    covered = there[np.clip(zs.ravel() * fine, 0, deep * fine - 1), np.clip(xs.ravel() * fine, 0, wide * fine - 1)]
    points = np.column_stack([here[:, 0], high - .4 * covered, here[:, 1]])   # where the plain goes on, a little under it
    if _facing(plain.points, plain.faces) != _facing(points, faces):
        faces = faces[:, ::-1]
    uv = np.column_stack([xs.ravel() / wide, 1 - zs.ravel() / deep])
    print('the plain behind the city:', len(faces), 'triangles')
    return points, uv, faces, sheet[::-1]


def _from_above(part, page, west, south, wide, deep, fine):
    """A piece of a ground's paint as light, seen from straight above, nearest row first; and where there is any."""
    sheet = soft.Picture(wide * fine, deep * fine)
    ones = np.ones(len(part.points))
    sheet.draw(np.column_stack([(part.points[:, 0] - west) * fine, (part.points[:, 2] - south) * fine, ones, ones]), part.faces)
    there = sheet.face >= 0
    uv = (part.uv[part.faces[sheet.face[there]]] * sheet.bary[there][:, :, None]).sum(1)
    high, broad = page.shape[:2]
    at = [np.clip(uv[:, 1] * high - .5, 0, high - 1), np.clip(uv[:, 0] * broad - .5, 0, broad - 1)]
    out = np.zeros((*there.shape, 3), np.float32)
    y0, y1, x0, x1 = (int(f(q)) for f, q in ((np.floor, at[0].min()), (np.ceil, at[0].max()), (np.floor, at[1].min()), (np.ceil, at[1].max())))
    piece = light(page[y0:y1 + 2, x0:x1 + 2, :3])
    for k in range(3):
        out[there, k] = ndimage.map_coordinates(piece[..., k], [at[0] - y0, at[1] - x0], order=1, mode='nearest')
    return out, there


def _across(colour, known, coarse):
    """The broad colours of a ground, carried evenly over what is missing (Laplace's equation on a coarse grid)."""
    rows, columns = known.shape[0] // coarse, known.shape[1] // coarse
    blocks = known.reshape(rows, coarse, columns, coarse).sum((1, 3)).astype(np.float32)
    held = blocks > coarse * coarse * .3
    small = (colour * known[..., None]).reshape(rows, coarse, columns, coarse, 3).sum((1, 3)) / np.maximum(blocks, 1)[..., None]
    near = ndimage.distance_transform_edt(~held, return_distances=False, return_indices=True)
    out = small[near[0], near[1]]
    for _ in range(4000):
        out = np.where(held[..., None], small, ndimage.uniform_filter(out, (3, 3, 1), mode='nearest'))
    out = ndimage.gaussian_filter(out, (.8, .8, 0), mode='nearest')
    big = np.stack([ndimage.zoom(out[..., k], coarse, order=1, mode='nearest', grid_mode=True) for k in range(3)], 2)
    return np.maximum(big, 1e-4)


def _facing(points, faces):
    """Which way round the triangles of a ground turn, seen from above."""
    a, b, c = (points[faces[:, k]][:, [0, 2]] for k in range(3))
    return np.sign(((b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0]).sum())


def with_part(gltf, data, name, picture_file, points, uv, faces):
    """The model and its numbers with one more shape, which wears a picture of its own."""
    points = points * [-1, 1, 1]   # the file's x runs the other way
    views, accessors = list(gltf['bufferViews']), list(gltf['accessors'])
    first = len(accessors)
    for values, kind, component in ((points.astype('<f4'), 'VEC3', 5126), (uv.astype('<f4'), 'VEC2', 5126),
                                    (faces.astype('<u2').ravel(), 'SCALAR', 5123)):
        data += bytes(-len(data) % 4)
        accessors.append({'bufferView': len(views), 'componentType': component, 'count': len(values), 'type': kind})
        views.append({'buffer': 0, 'byteOffset': len(data), 'byteLength': values.nbytes})
        data += values.tobytes()
    accessors[first].update(min=points.min(0).tolist(), max=points.max(0).tolist())
    mesh = {'name': name, 'primitives': [{'attributes': {'POSITION': first, 'TEXCOORD_0': first + 1}, 'indices': first + 2,
                                          'material': len(gltf['materials']), 'mode': 4}]}
    material = {'name': name, 'pbrMetallicRoughness': {'baseColorFactor': [1., 1., 1., 1.], 'metallicFactor': 0,
                                                       'baseColorTexture': {'index': len(gltf['textures'])}},
                'doubleSided': False, 'extensions': {'KHR_materials_unlit': {}}}
    scenes = [dict(s) for s in gltf['scenes']]
    shown = scenes[gltf.get('scene', 0)]
    shown['nodes'] = [*shown['nodes'], len(gltf['nodes'])]
    return {**gltf, 'scenes': scenes, 'nodes': [*gltf['nodes'], {'name': name, 'mesh': len(gltf['meshes'])}],
            'meshes': [*gltf['meshes'], mesh], 'accessors': accessors, 'bufferViews': views,
            'materials': [*gltf['materials'], material],
            'textures': [*gltf['textures'], {'source': len(gltf['images'])}],
            'images': [*gltf['images'], {'uri': picture_file}],
            'buffers': [{**gltf['buffers'][0], 'byteLength': len(data)}]}, data


def without_mist(gltf):
    """The same model without its banks of mist: those of white paint tinted by their material."""
    def bank(node):
        material = gltf['materials'][gltf['meshes'][node['mesh']]['primitives'][0]['material']]
        tint = material['pbrMetallicRoughness'].get('baseColorFactor', [1, 1, 1, 1])
        return material['name'].startswith('Painted.Mist') and tint[3] < 1
    scene = gltf['scenes'][gltf.get('scene', 0)]
    kept = [n for n in scene['nodes'] if not bank(gltf['nodes'][n])]
    return {**gltf, 'scenes': [{**scene, 'nodes': kept}], 'scene': 0}


if __name__ == '__main__':
    main(*sys.argv[1:])
