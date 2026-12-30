"""A painted place of the mod's packs: its shapes and pictures as arrays, and how the expedition's camera sees it.

    python place.py <packs> <pack> <file.gltf> <out.png> [camera x] [scale] [loose root]
"""
import json
import struct
import sys
import zlib

import numpy as np
import texture2ddecoder
from PIL import Image

import soft
import view
from pack import Pack

_TYPES = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
_WIDTHS = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}


def picture(data):
    """A .dd3t file's largest picture: height x width x 4, top row first (the file starts with the lowest row, as Unity does)."""
    width, height = struct.unpack('<ii', data[8:16])
    raw = zlib.decompress(data[28:], -15)
    out = texture2ddecoder.decode_bc7(raw[:width * height], width, height)
    return np.frombuffer(out, np.uint8).reshape(height, width, 4)[::-1, :, [2, 1, 0, 3]]


class Part:
    """One primitive in the game's space (x right, y up, z away): points, uv (v from the top), triangles, its picture's name."""

    def __init__(self, name, points, uv, faces, colours, image, source, clear=False):
        self.name, self.points, self.uv, self.faces = name, points, uv, faces
        self.colours, self.image, self.source = colours, image, source
        self.clear = clear          # the game draws it after everything that hides what is behind it, in the file's order

    @property
    def solid(self):
        words = self.name.split('.')
        return words[1] in ('Baked', 'Hearth') and 'cut' not in words


class Place:
    def __init__(self, packs, pack, file, loose=None):
        self.pack = Pack(f'{packs}/{pack}', f'{loose}/{pack}' if loose else None)
        self.file = file
        self.gltf = json.loads(self.pack.read(file))
        self.bin = self.pack.read(self.gltf['buffers'][0]['uri'])
        self.parts = []
        self._pictures = {}
        for root in self.gltf['scenes'][self.gltf.get('scene', 0)]['nodes']:
            self._walk(root, np.eye(4))

    def array(self, index):
        a = self.gltf['accessors'][index]
        v = self.gltf['bufferViews'][a['bufferView']]
        kind, wide = np.dtype(_TYPES[a['componentType']]), _WIDTHS[a['type']]
        size = kind.itemsize * wide
        start = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        step = v.get('byteStride') or size
        raw = np.frombuffer(self.bin, np.uint8, step * (a['count'] - 1) + size, start)
        rows = np.lib.stride_tricks.as_strided(raw, (a['count'], size), (step, 1)).copy().view(kind)
        if a.get('normalized'):
            rows = rows.astype(np.float32) / np.iinfo(kind).max
        return rows.reshape(a['count'], wide)

    def _walk(self, index, above):
        node = self.gltf['nodes'][index]
        here = above @ _matrix(node)
        for prim in self.gltf['meshes'][node['mesh']]['primitives'] if 'mesh' in node else []:
            at = prim['attributes']
            points = self.array(at['POSITION']).astype(float)
            points = (np.column_stack([points, np.ones(len(points))]) @ here.T)[:, :3]
            points[:, 0] *= -1
            faces = self.array(prim['indices']).reshape(-1, 3).astype(np.int64)
            material = self.gltf['materials'][prim['material']]
            texture = material['pbrMetallicRoughness'].get('baseColorTexture')
            image = self.gltf['images'][self.gltf['textures'][texture['index']]['source']]['uri'] if texture else None
            self.parts.append(Part(material['name'], points,
                                   self.array(at['TEXCOORD_0']).astype(float) if 'TEXCOORD_0' in at else None, faces,
                                   self.array(at['COLOR_0']) if 'COLOR_0' in at else None, image, prim, material.get('alphaMode') == 'BLEND'))
        for child in node.get('children', []):
            self._walk(child, here)

    def paint(self, image):
        if image not in self._pictures:
            self._pictures[image] = picture(self.pack.read(image))
        return self._pictures[image]

    def shot(self, x=0., scale=1., rows=720, faces=None):
        """What the camera whose anchor stands at x sees; faces: also give (part, triangle) of every pixel."""
        w, h = int(1920 * scale), int(rows * scale)
        seen = soft.Picture(w, h)
        out = np.zeros((h, w, 3), np.float32)
        solids = [p for p in self.parts if not p.clear]
        firsts = [(seen.draw(_place(p.points, x, scale), p.faces), p) for p in solids]
        for first, p in firsts:
            mine = (seen.face >= first) & (seen.face < first + len(p.faces))
            if mine.any():
                out[mine] = _colour(self, p, seen, mine, first)[:, :3]
        behind = seen.depth.copy()
        for p in self.parts:
            if not p.clear or not p.image or 'Fire' in p.name:
                continue
            sheet = soft.Picture(w, h)
            sheet.draw(_place(p.points, x, scale), p.faces)
            mine = (sheet.face >= 0) & (sheet.depth < behind)
            if mine.any():
                c = _colour(self, p, sheet, mine, 0)
                out[mine] = out[mine] * (1 - c[:, 3:]) + c[:, :3] * c[:, 3:]
        return (out, seen, firsts) if faces else out


def _place(points, x, scale):
    v = view.project(points, x=x, scale=scale)
    v[:, 0] += 960 * scale
    v[:, 1] += 230 * scale
    return v


def _colour(place, part, seen, mine, first):
    t = part.faces[seen.face[mine] - first]
    b = seen.bary[mine][:, :, None]
    uv = (part.uv[t] * b).sum(1)
    c = soft.sample(place.paint(part.image), uv[:, 0], 1 - uv[:, 1]).astype(np.float32) / 255
    if part.colours is not None:
        c *= (part.colours[t] * b).sum(1)
    factor = place.gltf['materials'][part.source['material']]['pbrMetallicRoughness'].get('baseColorFactor')
    return c * np.array(factor, np.float32) if factor else c


def _matrix(node):
    if 'matrix' in node:
        return np.array(node['matrix'], float).reshape(4, 4).T
    m = np.diag([*node.get('scale', (1., 1., 1.)), 1.])
    if 'rotation' in node:
        x, y, z, w = node['rotation']
        r = np.eye(4)
        r[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
        m = r @ m
    m[:3, 3] += node.get('translation', (0., 0., 0.))
    return m


if __name__ == '__main__':
    packs, pack, file, out = sys.argv[1:5]
    x, scale = float(sys.argv[5]) if len(sys.argv) > 5 else 0., float(sys.argv[6]) if len(sys.argv) > 6 else 1.
    shown = Place(packs, pack, file, sys.argv[7] if len(sys.argv) > 7 else None).shot(x, scale)
    Image.fromarray((shown.clip(0, 1) * 255).astype(np.uint8)).save(out)
