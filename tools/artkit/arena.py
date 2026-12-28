"""One of DD2's scenes (the arena of a battle) as it stands: every drawn part in its place, the lamps, and where fires burn.

    python arena.py <scene> [out.png]      what it holds, and how the expedition's camera would see it

A scene names the files it takes its models and paints from; `Shelf` knows which bundle has which file.
"""
import glob
import json
import os
import struct
import sys

import lz4.block
import numpy as np

import bundles
import things


class Shelf:
    """Which bundle holds which serialized file, read from the bundles' own lists once and kept beside the kit's cache."""

    def __init__(self):
        self.note = os.path.join(os.environ.get('KIT_CACHE', '/tmp'), 'shelf.json')
        files = sorted(glob.glob(f'{bundles.BUNDLES}/*.bundle'))
        if os.path.exists(self.note):
            known = json.load(open(self.note))
            if known['count'] == len(files):
                self.of = known['of']
                return
        self.of = {}
        for f in files:
            for name in _listed(f):
                self.of[name.lower()] = os.path.basename(f)
        json.dump(dict(count=len(files), of=self.of), open(self.note, 'w'))


def _listed(file):
    with open(file, 'rb') as h:
        head = h.read(256)
        if head[:7] != b'UnityFS':
            return []
        version, o = struct.unpack('>I', head[8:12])[0], 12
        for _ in range(2):
            o = head.index(b'\0', o) + 1
        size, packed, plain, flags = struct.unpack('>QIII', head[o:o + 20])
        o += 20
        h.seek(size - packed if flags & 0x80 else (o + 15) // 16 * 16 if version >= 7 else o)
        data = h.read(packed)
    if flags & 0x3f in (2, 3):
        data = lz4.block.decompress(data, uncompressed_size=plain)
    p, names = 16, []
    p += 4 + struct.unpack('>I', data[p:p + 4])[0] * 10
    count = struct.unpack('>I', data[p:p + 4])[0]
    p += 4
    for _ in range(count):
        p += 20
        end = data.index(b'\0', p)
        names.append(data[p:end].decode())
        p = end + 1
    return names


class Arena(bundles.Bundles):
    """parts: (name with those above it, points, uv, normals, triangles, paint) in DD2's own measures and directions;
    lamps: (kind, where, way, colour, strength, range); fires: (name, where)."""

    def __init__(self, scene):
        self.shelf, self.used = Shelf(), []
        own = f'scenes_scenes_{scene}.bundle'
        self.env = bundles.UnityPy.load(f'{bundles.BUNDLES}/{own}')
        self.roots, self._trees, self._meshes, self._paints = {}, {}, {}, {}
        self.parts_, self.lamps, self.fires = [], [], []
        files = {n.lower() for n in _listed(f'{bundles.BUNDLES}/{own}')}
        for reader in [r for n, f in list(self.env.cabs.items()) if n.lower() in files for r in getattr(f, 'objects', {}).values()]:
            if reader.type.name in ('Transform', 'RectTransform') and self._tree(reader)['m_Father']['m_PathID'] == 0:
                self._gather(reader, np.eye(4), '')

    def _follow(self, reader, pointer):
        """As in Bundles, but a bundle is only opened when something in it is asked for: all of them together are too much."""
        if pointer['m_FileID'] and pointer['m_PathID']:
            name = reader.assets_file.externals[pointer['m_FileID'] - 1].path.split('/')[-1].lower()
            if not any(n.lower() == name for n in self.env.cabs) and name in self.shelf.of and self.shelf.of[name] not in self.used:
                self.used.append(self.shelf.of[name])
                self.env.load_file(f'{bundles.BUNDLES}/{self.shelf.of[name]}')
        return super()._follow(reader, pointer)

    def _gather(self, transform, above, words):
        place = self._tree(transform)
        thing = self._follow(transform, place['m_GameObject'])
        tree = self._tree(thing)
        if not tree['m_IsActive']:
            return
        here = above @ bundles._matrix(place)
        words = f"{words}/{tree['m_Name']}"
        parts = [self._follow(thing, c['component']) for c in tree['m_Component']]
        kinds = {c.type.name: c for c in parts if c is not None}
        at = here[:3, 3].astype(np.float32)
        if 'Light' in kinds:
            lamp = self._tree(kinds['Light'])
            if lamp['m_Enabled']:
                c = lamp['m_Color']
                self.lamps.append((('spot', 'far', 'point', 'area')[min(lamp['m_Type'], 3)], at, here[:3, 2], (c['r'], c['g'], c['b']), lamp['m_Intensity'], lamp['m_Range']))
        if 'ParticleSystem' in kinds:
            self.fires.append((words, at))
        if 'MeshFilter' in kinds and 'MeshRenderer' in kinds:
            drawn = self._tree(kinds['MeshRenderer'])
            shape = self._follow(kinds['MeshFilter'], self._tree(kinds['MeshFilter'])['m_Mesh'])
            if drawn['m_Enabled'] and shape is not None:
                points, uv, normals, faces = self.mesh(shape)
                batch = drawn.get('m_StaticBatchInfo') or {}
                paints = [self._follow(kinds['MeshRenderer'], m) for m in drawn['m_Materials']]
                if batch.get('subMeshCount'):         # joined with others when the scene was built: already in its place
                    faces, move = faces[batch['firstSubMesh']:batch['firstSubMesh'] + batch['subMeshCount']], np.eye(4)
                else:
                    move = here
                world = points @ move[:3, :3].T.astype(np.float32) + move[:3, 3].astype(np.float32)
                turn = np.linalg.inv(move[:3, :3] + np.eye(3) * 1e-12).T.astype(np.float32)
                bent = normals @ turn.T if normals is not None else None
                for i, f in enumerate(faces):
                    m = paints[min(i, len(paints) - 1)] if paints else None
                    if m is not None and len(f):
                        self.parts_.append((words, world, uv, bent, f[:, ::-1] if np.linalg.det(move[:3, :3]) < 0 else f, self.paint(m)))
        for child in place['m_Children']:
            self._gather(self._follow(transform, child), here, words)

    def thing(self, *without, only=()):
        """Everything solid, as the kit's own Thing (without the parts whose names hold one of these words)."""
        out = []
        for words, points, uv, normals, faces, (material, reader, tint, tiling, floats, _) in self.parts_:
            name = (words + '|' + material).lower()
            if any(w in name for w in things.SKIP + without) or only and not any(w in name for w in only) or uv is None or reader is None:
                continue
            cut = floats.get('_AlphaClip', 0) > 0 or floats.get('_Surface', 0) > 0 or floats.get('_AlphaCutoffEnable', 0) > 0
            out.append(things.Mesh(points, uv, normals, faces, things.Paint(reader, tint[:3], tiling, cut), words))
        return things.Thing(out)


if __name__ == '__main__':
    a = Arena(sys.argv[1])
    print(sys.argv[1], 'takes from', ', '.join(a.used))
    for words, points, uv, normals, faces, paint in a.parts_:
        used = points[np.unique(faces)]
        low, high = used.min(0), used.max(0)
        print(f"  {words[-70:]:70} {len(faces):6} x {low[0]:7.1f}..{high[0]:6.1f} y {low[1]:6.1f}..{high[1]:5.1f} z {low[2]:7.1f}..{high[2]:6.1f}  {paint[0]}{'' if paint[1] is not None else ' (no picture)'}")
    for lamp in a.lamps:
        print('  lamp', lamp)
    for fire in a.fires:
        print('  fire', fire)
