"""Points, paint coordinates, normals and triangles of a mesh."""
import numpy as np

from ..files import streamed

KINDS = {0: ('<f4', 1), 1: ('<f2', 1), 2: ('u1', 255), 3: ('i1', 127), 4: ('<u2', 65535), 5: ('<i2', 32767), 6: ('u1', 1), 7: ('i1', 1), 8: ('<u2', 1), 9: ('<i2', 1), 10: ('<u4', 1), 11: ('<i4', 1)}


class MeshHandler:
    def __init__(self, data):
        self.src = data
        self.m_Vertices = self.m_UV0 = self.m_Normals = None

    def process(self):
        d = self.src
        if d.m_CompressedMesh['m_Vertices']['m_NumItems']:
            self._packed(d.m_CompressedMesh)
            return
        v = d.m_VertexData
        count, raw = v['m_VertexCount'], v['m_DataSize']
        if not len(raw) and d.m_StreamData['path']:
            raw = streamed(d.object_reader, d.m_StreamData)
        channels = v['m_Channels']
        sizes, starts, at = {}, {}, 0
        streams = max((c['stream'] for c in channels), default=-1) + 1
        for s in range(streams):
            step = sum(np.dtype(KINDS[c['format']][0]).itemsize * (c['dimension'] & 15) for c in channels if c['stream'] == s)
            starts[s], sizes[s] = at, step
            at = (at + step * count + 15) & ~15

        def channel(k):
            if k >= len(channels) or not channels[k]['dimension'] & 15 or not count:
                return None
            c = channels[k]
            kind, most = KINDS[c['format']]
            kind, wide = np.dtype(kind), c['dimension'] & 15
            a = np.ndarray((count, wide), kind, raw, starts[c['stream']] + c['offset'], (sizes[c['stream']], kind.itemsize))
            a = a.astype(np.float32)
            return a / most if most > 1 else a
        self.m_Vertices, self.m_Normals, self.m_UV0, self.m_Colors = channel(0), channel(1), channel(4), channel(3)
        self.m_UV0 = None if self.m_UV0 is None else _True(self.m_UV0)
        self.m_Normals = None if self.m_Normals is None else _True(self.m_Normals)
        self.index = np.frombuffer(np.asarray(d.m_IndexBuffer, np.uint8).tobytes(), '<u4' if d.m_IndexFormat else '<u2').astype(np.int64)

    def _packed(self, c):
        """Unity's own way to pack a mesh: every number in as many bits as it was given."""
        points = _floats(c['m_Vertices']).reshape(-1, 3)
        self.m_Vertices = points
        if c['m_UV']['m_NumItems']:
            uv, info, at = _floats, c['m_UVInfo'], 0
            wide = (info & 3) + 1 if info & 4 else 2 if not info else 0
            self.m_UV0 = _True(_floats(c['m_UV'], len(points) * wide).reshape(-1, wide)) if wide else None
        if c['m_Normals']['m_NumItems']:
            n = _floats(c['m_Normals']).reshape(-1, 2)
            signs = _ints(c['m_NormalSigns'])
            z = np.sqrt(np.clip(1 - (n * n).sum(1), 0, None)) * np.where(signs[:len(n)] == 0, -1, 1)
            self.m_Normals = _True(np.column_stack([n, z]).astype(np.float32))
        self.index = _ints(c['m_Triangles']).astype(np.int64)

    def get_triangles(self):
        out, wide = [], 4 if self.src.m_IndexFormat else 2
        for s in self.src.m_SubMeshes:
            a = self.index[s['firstByte'] // wide:s['firstByte'] // wide + s['indexCount']] + s.get('baseVertex', 0)
            if s['topology'] == 2:
                a = a.reshape(-1, 4)[:, [0, 1, 2, 0, 2, 3]].reshape(-1)
            elif s['topology'] != 0:
                a = a[:0]
            out.append(a.reshape(-1, 3))
        return out


class _True(np.ndarray):
    """An array that counts as true when it is there: the kit asks `if handler.m_UV0`."""

    def __new__(cls, a):
        return np.asarray(a).view(cls)

    def __bool__(self):
        return self.size > 0


def _ints(p):
    bits, n = p['m_BitSize'], p['m_NumItems']
    if not bits:
        return np.zeros(n, np.int64)
    whole = np.unpackbits(np.asarray(p['m_Data'], np.uint8), bitorder='little')[:n * bits].reshape(n, bits)
    return whole.astype(np.int64) @ (1 << np.arange(bits, dtype=np.int64))


def _floats(p, count=None):
    v = _ints(p)[:count].astype(np.float64)
    most = (1 << p['m_BitSize']) - 1
    return (v * (p['m_Range'] / most if most else 0) + p['m_Start']).astype(np.float32)
