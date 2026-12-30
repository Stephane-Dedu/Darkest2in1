"""The quest map's valley (pack `estate`) as the game's camera sees it.

    python estate.py <packs> out.png [region | valley] [scale]
"""
import sys

import numpy as np
from PIL import Image

import soft
from place import Place, _colour
from stage import Fire, clusters

FOV = 30.
VIEWS = dict(valley=((-2, 92, -126), (-2, 33, 220)), warrens=((-30, 42, 80), (-39, 19, 205)), crypts=((0, 70, 160), (2, 58, 346)), darkestdungeon=((60, 112, 120), (140, 82, 960)),
             cove=((57, 48, 66), (68, 14, 206)), weald=((2, 16, -8), (6, 9.5, 80)))


class Eye:
    """middle: the column (of 1920) that the eye looks at; the letter and the roster stand beside it."""

    def __init__(self, eye, look, middle=960., wide=1920, high=1080):
        self.eye = np.array(eye, float)
        ahead = np.array(look, float) - self.eye
        ahead /= np.linalg.norm(ahead)
        right = np.cross([0., 1., 0.], ahead)
        right /= np.linalg.norm(right)
        self.turn = np.stack([right, np.cross(ahead, right), ahead])
        self.k = high / 2 / np.tan(np.radians(FOV / 2))
        self.wide, self.high, self.middle = wide, high, middle * wide / 1920

    def dots(self, points):
        """x, y in pixels, depth, 1 / depth."""
        q = (np.asarray(points, float) - self.eye) @ self.turn.T
        z = np.where(q[:, 2] > 20., q[:, 2], np.nan)
        return np.column_stack([self.middle + q[:, 0] / z * self.k, self.high / 2 - q[:, 1] / z * self.k, z, 1 / z])

    def draw(self, sheet, points, faces, uv=None, cover=None):
        v = self.dots(points)
        ok = np.isfinite(v).all(1)[faces].all(1)
        v, faces = np.nan_to_num(v, nan=-1e5), np.where(ok[:, None], faces, 0)
        return sheet.draw(v, faces) if cover is None else sheet.cut(v, faces, uv, cover)


class Valley(Place):
    def __init__(self, packs, loose=None):
        super().__init__(packs, 'estate', 'estate.gltf', loose)

    def shot(self, eye, light=None, clear=True, more=(), solid=None):
        """light(colour 0..1 sRGB, places, normals, part) -> colour; more: parts of ours."""
        w, h = eye.wide, eye.high
        seen, out = soft.Picture(w, h), np.zeros((h, w, 3), np.float32) + np.array([.03, .03, .05], np.float32)
        parts = [*self.parts, *more]
        firsts = [(eye.draw(seen, p.points, p.faces, *((p.uv, self.paint(p.image)[..., 3]) if p.name.endswith('.cut') else ())), p) for p in parts if not p.clear]
        for first, p in firsts:
            mine = (seen.face >= first) & (seen.face < first + len(p.faces))
            if mine.any():
                out[mine] = self._lit(p, seen, mine, first, light)[:, :3]
        out = out if solid is None else solid.astype(np.float32).copy()
        behind = seen.depth.copy()
        for p in parts:
            if not p.clear or not clear:
                continue
            sheet = soft.Picture(w, h)
            eye.draw(sheet, p.points, p.faces)
            mine = (sheet.face >= 0) & (sheet.depth < behind)
            if not mine.any():
                continue
            if p.image and 'Fire' in p.name:
                f = p.faces[sheet.face[mine]]
                at = (p.uv[f] * sheet.bary[mine][:, :, None]).sum(1)
                cell = np.floor(p.uv[f][:, :, 0].min(1) + 1e-3)
                inside = at[:, 0] - cell
                c = soft.sample(self.paint(p.image), (cell % 16 + inside) / 16, 1 - (np.floor(cell / 16) % 16 + at[:, 1]) / 16).astype(np.float32) / 255
                bright = self.gltf['materials'][p.source['material']]['pbrMetallicRoughness'].get('baseColorFactor', [1, 1, 1, 1])
                out[mine] = out[mine] * (1 - c[:, 3:]) + np.clip(c[:, :3] * np.array(bright[:3], np.float32), 0, 1) * c[:, 3:]
            elif p.image:
                c = self._lit(p, sheet, mine, 0, light)
                out[mine] = out[mine] * (1 - c[:, 3:]) + c[:, :3] * c[:, 3:]
            elif p.uv is not None:
                own = getattr(p, 'factor', None)
                c = np.array(own if own is not None else self.gltf['materials'][p.source['material']]['pbrMetallicRoughness'].get('baseColorFactor', [1, 1, 1, 1]), np.float32)
                a = (p.uv[:, 0][p.faces[sheet.face[mine]]] * sheet.bary[mine]).sum(1)[:, None] * c[3]
                out[mine] = out[mine] * (1 - a) + c[:3] * a
        return out, seen, firsts

    def _lit(self, p, sheet, mine, first, light):
        c = _colour(self, p, sheet, mine, first)
        if light is not None:
            f = p.faces[sheet.face[mine] - first]
            at = (p.points[f] * sheet.bary[mine][:, :, None]).sum(1).astype(np.float32)
            a, b, d = (p.points[f[:, k]] for k in range(3))
            n = np.cross(d - a, b - a)
            n = (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)).astype(np.float32)
            c = np.column_stack([light(c[:, :3], at, n, p), c[:, 3]])
        return c


def eye(region='valley', scale=1., middle=861.):
    e, l = VIEWS[region]
    return Eye(e, l, middle, int(1920 * scale), int(1080 * scale))


if __name__ == '__main__':
    packs, out = sys.argv[1:3]
    region = sys.argv[3] if len(sys.argv) > 3 else 'valley'
    picture = Valley(packs).shot(eye(region, float(sys.argv[4]) if len(sys.argv) > 4 else 1.))[0]
    Image.fromarray((picture.clip(0, 1) * 255).astype(np.uint8)).save(out)
