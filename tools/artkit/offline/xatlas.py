"""The part of xatlas that the art kit asks for: islands whose paint coordinates are known are laid out on one page. Every number of
`materials` is an island of its own. They are packed by their own outline, on a grid of four dots, turned by a quarter where that helps."""
import numpy as np

import kitlib

CELL = 4


class ChartOptions:
    use_input_mesh_uvs = False


class PackOptions:
    padding, bilinear, texels_per_unit, resolution = 3, True, 1., 4096
    rotate_charts, blockAlign, bruteForce = True, False, False


class Atlas:
    def __init__(self):
        self._meshes, self._out = [], []
        self.atlas_count, self.width, self.height, self._used = 0, 0, 0, 0.

    def add_uv_mesh(self, uv, indices, materials=None):
        uv, indices = np.asarray(uv, np.float32), np.asarray(indices).reshape(-1, 3).astype(np.int64)
        materials = np.zeros(len(indices), np.int64) if materials is None else np.asarray(materials).reshape(-1).astype(np.int64)
        self._meshes.append((uv, indices, materials))

    def add_mesh(self, *_, **__):
        raise NotImplementedError('cutting a shape into islands needs the real xatlas')

    def generate(self, chart=None, pack=None):
        page = (pack or PackOptions()).resolution
        cells = page // CELL
        corners, owner, count = [], [], 0
        for uv, indices, materials in self._meshes:
            kinds, which = np.unique(materials, return_inverse=True)
            corners.append(uv[indices])
            owner.append(which.reshape(-1) + count)
            count += len(kinds)
        t, own = np.concatenate(corners), np.concatenate(owner)
        order = np.argsort(own, kind='stable')
        starts = np.searchsorted(own[order], np.arange(count + 1))
        low, high = np.full((count, 2), 1e9, np.float32), np.full((count, 2), -1e9, np.float32)
        for k in range(3):
            np.minimum.at(low, own, t[:, k])
            np.maximum.at(high, own, t[:, k])
        low = np.floor(low / CELL) * CELL                    # whole blocks stay whole blocks
        size = np.maximum(np.ceil((high - low) / CELL + .6), 1).astype(np.int32) + 1
        shapes = []
        for turned in (False, True):
            s = size[:, ::-1] if turned else size
            words = (s[:, 0] + 63) // 64
            first = np.concatenate([[0], np.cumsum(words.astype(np.int64) * s[:, 1])])
            bits = np.zeros(first[-1], np.uint64)
            for i in range(count):
                mine = t[order[starts[i]:starts[i + 1]]] - low[i]
                mine = mine[:, :, ::-1] if turned else mine
                p = np.ascontiguousarray(mine / CELL + .5, np.float32)
                kitlib.c.touch(kitlib.p(bits[first[i]:]), int(words[i]), int(s[i, 0]), int(s[i, 1]), kitlib.p(p), len(p), kitlib.ctypes.c_float(.45))
            shapes.append((s, first, bits))
        big = np.argsort(-(size.max(1) * 4096. + size.min(1)))
        out = np.zeros((count, 3), np.int32)
        packed = []
        for s, first, bits in shapes:
            words = (s[:, 0] + 63) // 64
            packed += [np.ascontiguousarray(s[big], np.int32), np.ascontiguousarray(first[big], np.int64), bits]
        placed = np.zeros((count, 3), np.int32)
        left = kitlib.c.pack_islands(count, *(kitlib.p(a) for a in packed), cells, cells, kitlib.p(placed))
        out[big] = placed
        self.width = self.height = page
        self.atlas_count = 1 if not left else 2
        self._used = float(sum(np.unpackbits(shapes[0][2].view(np.uint8)).sum() for _ in (0,))) / (cells * cells)
        self._out, at = [], 0
        for (uv, indices, materials), own_ in zip(self._meshes, owner):
            # every corner belongs to one island: corners two islands share are doubled
            pairs = indices.reshape(-1) * count + np.repeat(own_, 3)
            pairs, back, index = np.unique(pairs, return_index=True, return_inverse=True)
            vertex, island = pairs // count, pairs % count
            q = uv[vertex] - low[island] + CELL / 2
            q = np.where(out[island, 2:3] == 1, q[:, ::-1], q) + out[island, :2] * CELL
            self._out.append((vertex.astype(np.uint32), index.reshape(-1, 3).astype(np.uint32), (q / page).astype(np.float32)))

    def get_utilization(self, _=0):
        return self._used

    def __getitem__(self, i):
        return self._out[i]

    def __len__(self):
        return len(self._out)
