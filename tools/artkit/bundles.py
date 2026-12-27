"""DD2's own models: every prefab of a bundle as plain arrays, with the paint each part wears."""
import glob
import os

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

UnityPy.config.FALLBACK_UNITY_VERSION = '2022.3.0f1'
BUNDLES = os.environ.get('DD2_BUNDLES', '/home/user/sim/art/bundles')
PAINTS = ('_BaseMap_texture', '_BaseMap', '_MainTex', '_Base_Map', '_Texture', '_Albedo')


def _matrix(transform):
    p, r, s = transform['m_LocalPosition'], transform['m_LocalRotation'], transform['m_LocalScale']
    x, y, z, w = r['x'], r['y'], r['z'], r['w']
    turn = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    m = np.eye(4)
    m[:3, :3] = turn * np.array([s['x'], s['y'], s['z']])
    m[:3, 3] = p['x'], p['y'], p['z']
    return m


class Bundles:
    """A set of bundles that refer to each other, opened together."""

    def __init__(self, *names):
        files = [f for n in names for f in sorted(glob.glob(f'{BUNDLES}/{n}*.bundle'))]
        self.env = UnityPy.load(*files)
        self.roots = {}
        for path, pointer in self.env.container.items():
            if pointer.type.name == 'GameObject':
                self.roots.setdefault(os.path.splitext(path.split('/')[-1])[0], []).append((path, pointer.deref()))
        self._trees, self._meshes, self._paints = {}, {}, {}

    def _tree(self, reader):
        key = (id(reader.assets_file), reader.path_id)
        if key not in self._trees:
            self._trees[key] = reader.read_typetree()
        return self._trees[key]

    def _follow(self, reader, pointer):
        file, path = pointer['m_FileID'], pointer['m_PathID']
        if path == 0:
            return None
        source = reader.assets_file
        if file:
            name = source.externals[file - 1].path.split('/')[-1].lower()
            source = next((f for n, f in self.env.cabs.items() if n.lower() == name), None)
        return None if source is None else source.objects.get(path)

    def mesh(self, reader):
        """(points, uv, normals, [triangles of each part])"""
        key = (id(reader.assets_file), reader.path_id)
        if key not in self._meshes:
            data = reader.read()
            handler = MeshHandler(data)
            handler.process()
            points = np.array(handler.m_Vertices, np.float32).reshape(-1, 3)
            uv = np.array(handler.m_UV0, np.float32).reshape(len(points), -1)[:, :2] if handler.m_UV0 else None
            normals = np.array(handler.m_Normals, np.float32).reshape(len(points), -1)[:, :3] if handler.m_Normals else None
            faces = [np.array(t, np.int32).reshape(-1, 3) for t in handler.get_triangles()]
            self._meshes[key] = points, uv, normals, faces
        return self._meshes[key]

    def paint(self, reader):
        """What a material is painted with: (name, texture reader, tint, tiling, floats)"""
        key = (id(reader.assets_file), reader.path_id)
        if key not in self._paints:
            tree = self._tree(reader)
            saved = tree['m_SavedProperties']
            pictures = {k: v for k, v in saved['m_TexEnvs']}
            colours = {k: v for k, v in saved['m_Colors']}
            floats = {k: v for k, v in saved['m_Floats']}
            picture = place = None
            for name in PAINTS:
                if name in pictures and pictures[name]['m_Texture']['m_PathID']:
                    picture = self._follow(reader, pictures[name]['m_Texture'])
                    place = pictures[name]
                    if picture is not None:
                        break
            tint = colours.get('_BaseMap_ColorTint') or colours.get('_BaseColor') or colours.get('_Color')
            tint = [tint[c] for c in 'rgba'] if tint else [1.0] * 4
            tiling = colours.get('_BaseMap_Tiling')
            tiling = ([tiling['r'], tiling['g'], tiling['b'], tiling['a']] if tiling else
                      [place['m_Scale']['x'], place['m_Scale']['y'], place['m_Offset']['x'], place['m_Offset']['y']]
                      if place else [1, 1, 0, 0])
            self._paints[key] = tree['m_Name'], picture, tint, tiling, floats, sorted(pictures)
        return self._paints[key]

    def parts(self, name, near=None):
        """Every drawn part of a prefab: (its name, points, uv, normals, triangles, paint)"""
        found = self.roots.get(name)
        if not found:
            raise KeyError(name)
        path, reader = max(found, key=lambda f: (near or '') in f[0])
        out = []

        def walk(obj, above, active):
            tree = self._tree(obj)
            components = [self._follow(obj, c['component']) for c in tree['m_Component']]
            transform = next(c for c in components if c is not None and c.type.name in ('Transform', 'RectTransform'))
            place = self._tree(transform)
            here = above @ _matrix(place)
            active = active and bool(tree['m_IsActive'])
            shape = paint = None
            for c in components:
                if c is None:
                    continue
                if c.type.name == 'MeshFilter':
                    shape = self._follow(c, self._tree(c)['m_Mesh'])
                elif c.type.name in ('MeshRenderer', 'SkinnedMeshRenderer'):
                    t = self._tree(c)
                    if t['m_Enabled']:
                        paint = [self._follow(c, m) for m in t['m_Materials']]
                    if c.type.name == 'SkinnedMeshRenderer':
                        shape = self._follow(c, t['m_Mesh'])
            if shape is not None and paint:
                points, uv, normals, faces = self.mesh(shape)
                world = points @ here[:3, :3].T.astype(np.float32) + here[:3, 3].astype(np.float32)
                turn = np.linalg.inv(here[:3, :3]).T.astype(np.float32)
                bent = normals @ turn.T if normals is not None else None
                for i, f in enumerate(faces):
                    m = paint[min(i, len(paint) - 1)]
                    if m is None or not len(f):
                        continue
                    if np.linalg.det(here[:3, :3]) < 0:
                        f = f[:, ::-1]
                    out.append((tree['m_Name'], world, uv, bent, f, self.paint(m), active))
            for child in place['m_Children']:
                walk(self._follow(self._follow(transform, child), self._tree(self._follow(transform, child))['m_GameObject']),
                     here, active)

        walk(reader, np.eye(4), True)
        return out
