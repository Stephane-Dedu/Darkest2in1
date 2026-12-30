"""The kit's own small renderer (soft.c): triangles into pictures, rays against triangles, paint from a texture."""
import ctypes
import os
import shutil
import subprocess
import tempfile

import numpy as np

_here = os.path.dirname(os.path.abspath(__file__))
if os.name == 'nt' and shutil.which('gcc'):
    # WinLibs puts the OpenMP runtime beside gcc. Keep the handle alive for ctypes.
    _runtime = os.add_dll_directory(os.path.dirname(shutil.which('gcc')))
_library = os.path.join(os.environ.get('KIT_CACHE', tempfile.gettempdir()), 'dd3-soft.so')
if not os.path.exists(_library) or os.path.getmtime(_library) < os.path.getmtime(f'{_here}/soft.c'):
    subprocess.run(['gcc', '-O3', '-march=native', '-ffast-math', '-fopenmp', '-shared', '-fPIC', '-o', _library,
                    f'{_here}/soft.c', '-lm'], check=True)
_c = ctypes.CDLL(_library)
_c.grow.restype = ctypes.c_void_p


def _p(a):
    return a.ctypes.data_as(ctypes.c_void_p)


class Picture:
    """What each pixel shows: which triangle, and where on it."""

    def __init__(self, width, height):
        self.width, self.height = width, height
        self.depth = np.full((height, width), 1e30, np.float32)
        self.face = np.full((height, width), -1, np.int32)
        self.bary = np.zeros((height, width, 3), np.float32)
        self.count = 0

    def clear(self):
        self.depth.fill(1e30)
        self.face.fill(-1)
        self.count = 0
        return self

    def draw(self, points, triangles):
        """points: x, y in pixels, depth, 1/w. Returns the number of its first triangle."""
        v = np.ascontiguousarray(points, np.float32)
        t = np.ascontiguousarray(triangles, np.int32)
        first = self.count
        _c.raster(_p(v), v.shape[1], _p(t), len(t), self.width, self.height, _p(self.depth), _p(self.face), _p(self.bary), first)
        self.count += len(t)
        return first

    def cut(self, points, triangles, uv, cover):
        """The same for what is cut out of its paint. uv: u and v from the paint's top; cover: its alpha, 0 to 255."""
        v, t = np.ascontiguousarray(points, np.float32), np.ascontiguousarray(triangles, np.int32)
        uv, cover, first = np.ascontiguousarray(uv, np.float32), np.ascontiguousarray(cover, np.uint8), self.count
        _c.raster_cut(_p(v), v.shape[1], _p(uv), _p(cover), cover.shape[1], cover.shape[0], _p(t), len(t), self.width, self.height, _p(self.depth), _p(self.face), _p(self.bary), first)
        self.count += len(t)
        return first


class Rays:
    """The same triangles as obstacles for light."""

    def __init__(self, corners):
        corners = np.ascontiguousarray(corners, np.float32).reshape(-1, 9)
        self._tree = ctypes.c_void_p(_c.grow(_p(corners), len(corners)))

    def __del__(self):
        if getattr(self, '_tree', None):
            _c.fell(self._tree)

    def reach(self, start, way, far=1e9, any=False, which=False):
        start, way = np.ascontiguousarray(start, np.float32), np.ascontiguousarray(way, np.float32)
        out = np.empty(len(start), np.float32)
        hit = np.empty(len(start), np.int32) if which else None
        _c.rays(self._tree, _p(start), _p(way), len(start), ctypes.c_float(far), int(any), _p(out), _p(hit) if which else None)
        return (out, hit) if which else out


def sample(texture, u, v, footprint=None):
    """Colours of a texture (rows from the top, Unity's v from the bottom), smooth between texels, repeated outside."""
    h, w = texture.shape[:2]
    x, y = u * w - .5, (1 - v) * h - .5
    x0, y0 = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    fx, fy = (x - x0)[..., None].astype(np.float32), (y - y0)[..., None].astype(np.float32)
    x1, y1 = (x0 + 1) % w, (y0 + 1) % h
    x0, y0 = x0 % w, y0 % h
    top = texture[y0, x0] * (1 - fx) + texture[y0, x1] * fx
    low = texture[y1, x0] * (1 - fx) + texture[y1, x1] * fx
    return top * (1 - fy) + low * fy
