"""New floors for the painted places, as a small pack beside theirs.

    python floors.py <packs> <out folder> [region/place …]      paints them (all without a name)
    python floors.py <packs> <out folder> index                 writes floors.json from what the folder holds

Each place gets one page (all papers, cards and an ink spot), one shape file and a line in floors.json that says which old
triangles the new floor replaces and before which old part its standing things are drawn.
"""
import json
import os
import struct
import sys
import zlib

import etcpak
import numpy as np
from PIL import Image

import ground
from place import Place

WIDE, OVERLAP, GUTTER, MIPS = 4096, 96, 8, 4
FLOORS = {
    'dd2_farm/hall-lane': ('dirt', {}),
    'dd2_farm/hall-shambles': ('dirt', {'veins': 1., 'straw': .5}),
    'dd2_farm/room-barricade': ('dirt', {'straw': .8}),
    'dd2_farm/room-feast': ('dirt', {'veins': 1.6, 'straw': .3}),
    'dd2_farm/room-gate': ('dirt', {}),
    'dd2_farm/room-yard': ('dirt', {'straw': 1.5}),
    'dd2_coast/hall-shore': ('sand', {}),
    'dd2_coast/room-garden': ('sand', {}),
    'dd2_coast/room-stones': ('sand', {}),
    'dd2_coast/room-strand': ('sand', {}),
    'dd2_forest/hall-path': ('wood', {}),
    'dd2_forest/hall-rampart': ('wood', {}),
    'dd2_forest/room-aqueduct': ('wood', {}),
    'dd2_forest/room-checkpoint': ('wood', {}),
    'dd2_forest/room-coven': ('wood', {'moss': .42}),
    'dd2_forest/room-hollow': ('wood', {'moss': .40}),
    'dd2_forest/room-outpost': ('wood', {'moss': .28}),
    'camp/dd2_farm': ('dirt', {'ruts': (3.75, 5.2)}),
    'camp/dd2_forest': ('wood', {'wet': .02}),
    'camp/dd2_coast': ('sand', {}),
}
BANDS = {'sand': [(-9, 40, 1.8)]}           # one paper where the floor is one surface
TWO = [(-9, 4.65, 1.8), (4.65, 40, 1.4)]    # a road and the field behind it


class Page:
    """One picture that takes strips from top to bottom, each with a rim of its own colours against bleeding."""

    def __init__(self):
        self.strips, self.height = [], 0

    def put(self, colour, cover=None):
        """Lays a picture (at most WIDE across) down; returns its corner."""
        h, w = colour.shape[:2]
        cover = np.ones((h, w, 1), np.float32) if cover is None else cover
        g = GUTTER if h > 40 else 2
        whole = np.pad(np.concatenate([colour, cover], 2), ((g, g), (0, WIDE - w), (0, 0)), 'edge')
        self.strips.append(whole.astype(np.float32))
        corner = (0, self.height + g)
        self.height += h + 2 * g
        return corner

    def picture(self):
        tall = -self.height % 4
        whole = np.concatenate(self.strips + ([np.zeros((tall, WIDE, 4), np.float32)] if tall else []), 0)
        return (whole.clip(0, 1) * 255 + .5).astype(np.uint8)


def paint(packs, name):
    """The new floor of one place: (page, shapes, what it replaces)."""
    region, file = name.split('/')
    kind, how = FLOORS[name]
    place = Place(packs, region, file + '.gltf')
    floor = ground.Floor(place, BANDS.get(kind, TWO), 100. if file.startswith('hall') else 60.)
    seed = zlib.crc32(name.encode()) % 100000
    page, solid, standing = Page(), {'Painted.Floor': Shape()}, []
    for band, (sheet, mine) in enumerate(floor.bands):
        rough, light, height = floor.light(band)
        tone, ink, things = getattr(ground, kind)(sheet, seed + 1000 * band, **how)
        done = ground.finish(sheet, ground.enlarge(rough, light, sheet), tone, ink, things)
        for start in range(0, max(1, sheet.width - OVERLAP), WIDE - OVERLAP):
            strip = done[:, start:start + WIDE]
            corner = page.put(strip)
            for part, faces in mine:
                at = sheet.dots(part.points)
                x = at[faces, 0]
                last = start + WIDE >= sheet.width
                here = (x.mean(1) >= start + (OVERLAP / 2 if start else -1e9)) \
                    & (x.mean(1) < (1e9 if last else start + WIDE - OVERLAP / 2))
                if here.any():
                    solid.setdefault(called(part.name), Shape()).add(part.points, at - [start, 0] + corner, faces[here])
        for card in things.cards(1.8):
            lit = rough.at(light, card.x, card.z)
            card.colour = lit * (1 + (card.colour - 1) * ground.clear(card.z))
            card.y = float(rough.at(height, card.x, card.z))
            standing.append(card)
    corner = page.put(np.tile(ground.INK.astype(np.float32) * .8, (8, 8, 1)))
    points, faces = ground.contours(place, floor)
    if len(faces):
        solid['Painted.Floor'].add(points, np.tile(np.array(corner) + 4., (len(points), 1)), faces)
    standing.sort(key=lambda card: -card.z)
    cards = place_cards(page, standing, place)
    old = {part.name: runs(faces, part.faces) for part, faces in floor.faces}
    return page.picture(), solid, cards, old, place


def called(old):
    """The new part's name: what flickers with the camp's fire goes on doing so."""
    words = old.split('.')
    return f'Painted.Hearth.{words[2]}.floor' if words[1] == 'Hearth' else 'Painted.Floor'


def place_cards(page, standing, place):
    """The cards on shelves of the page, and their shapes in groups: each is drawn before the see-through parts nearer to us."""
    clear = [(k, p.points[:, 2].mean()) for k, p in enumerate(place.parts) if not p.solid and k > 0]
    groups = {}
    shelf, x, tall = [], 0, 0
    where = {}

    def close():
        nonlocal shelf, x, tall
        if not shelf:
            return
        colour, cover = np.zeros((tall, WIDE, 3), np.float32), np.zeros((tall, WIDE, 1), np.float32)
        for card, at in shelf:
            h, w = card.cover.shape[:2]
            colour[:h, at:at + w], cover[:h, at:at + w] = card.colour, card.cover
        corner = page.put(colour, cover)
        for card, at in shelf:
            where[id(card)] = (at, corner[1])
        shelf, x, tall = [], 0, 0
    for card in sorted(standing, key=lambda c: -c.cover.shape[0]):
        h, w = card.cover.shape[:2]
        if x + w + 4 > WIDE:
            close()
        shelf.append((card, x + 2))
        x, tall = x + w + 4, max(tall, h)
    close()
    for card in standing:
        before = next((k for k, z in clear if z < card.z), len(place.parts))
        shape = groups.setdefault(before, Shape())
        h, w = card.cover.shape[:2]
        dots = 1.8 * 23 / (card.z + 23) * 100               # of the card to a unit
        left, low = card.x + card.left / 100, card.y + card.low / 100
        u, v = where[id(card)]
        corners = np.array([[left, low, card.z], [left, low + h / dots, card.z], [left + w / dots, low + h / dots, card.z],
                            [left + w / dots, low, card.z]])
        shape.add(corners, np.array([[u, v + h], [u, v], [u + w, v], [u + w, v + h]], float), np.array([[0, 1, 2], [0, 2, 3]]))
    return groups


class Shape:
    """Points with their place on the page, and triangles in the game's space."""

    def __init__(self):
        self.points, self.uv, self.faces, self.count = [], [], [], 0

    def add(self, points, uv, faces):
        used, index = np.unique(faces, return_inverse=True)
        self.points.append(points[used])
        self.uv.append(uv[used])
        self.faces.append(index.reshape(-1, 3) + self.count)
        self.count += len(used)

    def arrays(self, height):
        points = np.concatenate(self.points) * [-1, 1, 1]                                   # glTF looks at x from the other side
        return (points.astype('<f4'), (np.concatenate(self.uv) / [WIDE, height]).astype('<f4'),
                np.concatenate(self.faces).astype('<u4'))


def runs(some, all_):
    """Where `some` triangles stand among `all_`, as [first, count] runs."""
    key = np.array([1, 1 << 20, 1 << 40])
    is_in = np.isin(all_ @ key, some @ key).astype(np.int8)
    turn = np.flatnonzero(np.diff(np.concatenate([[0], is_in, [0]])))
    return [[int(a), int(b - a)] for a, b in zip(turn[::2], turn[1::2])]


def write(folder, name, page, solid, cards, old, place):
    stem = name.replace('/', '-')
    height = page.shape[0]
    data, views, accessors, meshes, nodes, materials = bytearray(), [], [], [], [], []

    def array(a, kind, component, target):
        views.append({'buffer': 0, 'byteOffset': len(data), 'byteLength': a.nbytes, 'target': target})
        accessors.append({'bufferView': len(views) - 1, 'componentType': component, 'count': len(a) if kind != 'SCALAR' else a.size,
                          'type': kind})
        if kind == 'VEC3':
            accessors[-1].update(min=a.min(0).tolist(), max=a.max(0).tolist())
        data.extend(a.tobytes())
        return len(accessors) - 1

    def part(shape, called, blend):
        points, uv, faces = shape.arrays(height)
        attributes = {'POSITION': array(points, 'VEC3', 5126, 34962), 'TEXCOORD_0': array(uv, 'VEC2', 5126, 34962)}
        material = {'name': called, 'pbrMetallicRoughness': {'baseColorFactor': [1., 1., 1., 1.], 'metallicFactor': 0,
                    'baseColorTexture': {'index': 0}}, 'doubleSided': blend, 'extensions': {'KHR_materials_unlit': {}}}
        if blend:
            material['alphaMode'] = 'BLEND'
        meshes.append({'name': called, 'primitives': [{'attributes': attributes, 'indices': array(faces, 'SCALAR', 5125, 34963),
                                                       'material': len(materials), 'mode': 4}]})
        nodes.append({'name': called, 'mesh': len(meshes) - 1})
        materials.append(material)
    for name, shape in solid.items():
        if shape.count:
            part(shape, name, False)
    before = [0] * len(nodes)
    for k, at in enumerate(sorted(cards)):
        part(cards[at], f'Painted.Floor.cut.{k}', True)
        before.append(at)
    gltf = {'asset': {'version': '2.0', 'generator': 'dd3 floors'}, 'scene': 0, 'scenes': [{'nodes': list(range(len(nodes)))}],
            'nodes': nodes, 'meshes': meshes, 'materials': materials, 'accessors': accessors, 'bufferViews': views,
            'buffers': [{'uri': stem + '.bin', 'byteLength': len(data)}], 'images': [{'uri': stem + '.dd3t'}],
            'textures': [{'source': 0}], 'extensionsUsed': ['KHR_materials_unlit']}
    with open(f'{folder}/{stem}.gltf', 'w') as out:
        json.dump(gltf, out, separators=(',', ':'))
    with open(f'{folder}/{stem}.bin', 'wb') as out:
        out.write(data)
    with open(f'{folder}/{stem}.dd3t', 'wb') as out:
        out.write(picture(page))
    whole = {p.name: len(p.faces) for p in place.parts if p.solid}
    with open(f'{folder}/{stem}.floor', 'w') as out:
        json.dump({'of': {n: whole[n] for n in old}, 'without': old, 'before': before}, out, separators=(',', ':'))


def picture(page):
    """The page as the mod's packed picture: BC7 with its smaller sizes, lowest row first."""
    height, width = page.shape[:2]
    if page.shape != (height, width, 4) or page.dtype != np.uint8:
        raise ValueError('Expected an RGBA8 page')
    if any(n < 4 or n > 4096 or n % 4 for n in (width, height)):
        raise ValueError('BC7 page sides must be multiples of four between 4 and 4096')
    levels = min(MIPS, max(width, height).bit_length())  # End at 1x1 on the smallest pages.
    image, blocks = Image.fromarray(page[::-1].copy(), 'RGBA'), []
    for k in range(levels):
        small = image if k == 0 else image.resize((max(1, width >> k), max(1, height >> k)), Image.BOX)
        w, h = small.size
        if w % 4 or h % 4:
            small = Image.fromarray(np.pad(np.asarray(small), ((0, -h % 4), (0, -w % 4), (0, 0)), 'edge'), 'RGBA')
        blocks.append(etcpak.compress_bc7(small.tobytes(), *small.size))
    raw = b''.join(blocks)
    packer = zlib.compressobj(6, zlib.DEFLATED, -15)
    return struct.pack('<4s6i', b'DD3T', 1, width, height, levels, 1, len(raw)) + packer.compress(raw) + packer.flush()


def index(folder):
    floors = {}
    for name in sorted(os.listdir(folder)):
        if name.endswith('.floor'):
            with open(f'{folder}/{name}') as one:
                floors[name[:-6]] = json.load(one)
    with open(f'{folder}/floors.json', 'w') as out:
        json.dump({'version': 1, 'floors': floors}, out, separators=(',', ':'))
    return len(floors)


if __name__ == '__main__':
    packs, folder, *names = sys.argv[1:]
    os.makedirs(folder, exist_ok=True)
    if names != ['index']:
        for name in names or FLOORS:
            page, solid, cards, old, place = paint(packs, name)
            write(folder, name, page, solid, cards, old, place)
            print(name, page.shape[:2], sum(s.count for s in solid.values()), 'points,', sum(c.count for c in cards.values()) // 4, 'cards,',
                  sum(len(r) for r in old.values()), 'runs', flush=True)
    print(index(folder), 'floors')
