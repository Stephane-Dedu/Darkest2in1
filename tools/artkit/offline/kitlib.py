"""The C half of these stand-ins (kitlib.c), built with gcc on first use."""
import ctypes
import os
import subprocess
import tempfile

import numpy as np

_here = os.path.dirname(os.path.abspath(__file__))
_file = os.path.join(os.environ.get('KIT_CACHE', tempfile.gettempdir()), 'dd3-kitlib.so')
if not os.path.exists(_file) or os.path.getmtime(_file) < os.path.getmtime(f'{_here}/kitlib.c'):
    os.makedirs(os.path.dirname(_file), exist_ok=True)
    subprocess.run(['gcc', '-O3', '-march=native', '-ffast-math', '-fopenmp', '-shared', '-fPIC', '-o', _file, f'{_here}/kitlib.c', '-lm'], check=True)
c = ctypes.CDLL(_file)
c.lz4_block.restype = ctypes.c_long


def p(a):
    return a.ctypes.data_as(ctypes.c_void_p)


def lz4(data, size):
    out = ctypes.create_string_buffer(size)
    data = bytes(data)
    n = c.lz4_block(data, ctypes.c_long(len(data)), out, ctypes.c_long(size))
    if n != size:
        raise ValueError(f'LZ4: {n} of {size} bytes')
    return out.raw


def decode(data, w, h, kind):
    """Blocks of BC1 to BC7 as an RGBA array, in the order the data has."""
    from PIL import Image
    modes = {1: ('RGBA', 'DXT1'), 2: ('RGBA', 'DXT3'), 3: ('RGBA', 'DXT5'), 4: ('L', 'BC4'), 5: ('RGB', 'BC5'), 7: ('RGBA', 'BC7')}
    mode, name = modes[kind]
    W, H = (w + 3) // 4 * 4, (h + 3) // 4 * 4
    image = Image.frombytes(mode, (W, H), bytes(data[:W * H // (2 if kind in (1, 4) else 1)]), 'bcn', kind, name)
    return np.asarray(image.convert('RGBA'))[:h, :w]


def _tables():
    """How BC7 divides a block in two, asked of the decoder itself."""
    def block(part, ends, steps, anchor):
        v, at = 0, 0

        def put(x, n):
            nonlocal v, at
            v |= x << at
            at += n
        put(2, 2)
        put(part, 6)
        for channel in range(3):
            for s in range(2):
                put(ends[s][0], 6)
                put(ends[s][1], 6)
        put(ends[0][2], 1)
        put(ends[1][2], 1)
        for i in range(16):
            put(steps[i], 2 if i in (0, anchor) else 3)
        return v.to_bytes(16, 'little')
    parts = np.zeros((64, 16), np.uint8)
    for k in range(64):
        parts[k] = decode(block(k, ((0, 0, 0), (63, 63, 1)), [0] * 16, 15), 4, 4, 7)[..., 0].reshape(-1) > 127
    weights = np.array([0, 9, 18, 27, 37, 46, 55, 64])
    steps = [1, 5, 2, 7, 3, 6, 4, 5, 7, 2, 6, 3, 5, 4, 7, 2]
    anchors = np.zeros(64, np.uint8)
    for k in range(64):
        for a in np.flatnonzero(parts[k]):
            mine = list(steps)
            mine[0], mine[a] = 1, 3
            got = decode(block(k, ((0, 63, 1), (0, 63, 1)), mine, a), 4, 4, 7)[..., 0].reshape(-1).astype(int)
            low, high = 2, 255                      # 0 and 63 with a last bit of 1
            low = (1 << 1) | (1 >> 6)
            want = ((64 - weights[mine]) * low + weights[mine] * high + 32) >> 6
            if np.abs(got - want).max() <= 1:
                anchors[k] = a
                break
        else:
            raise ValueError(f'no anchor for division {k}')
    return parts, anchors


_ready = False


def encode_bc7(rgba, w, h):
    global _ready
    if not _ready:
        parts, anchors = _tables()
        c.bc7_tables(p(parts), p(anchors))
        _ready = True
    a = np.frombuffer(rgba, np.uint8) if not isinstance(rgba, np.ndarray) else np.ascontiguousarray(rgba)
    out = np.empty(((w + 3) // 4) * ((h + 3) // 4) * 16, np.uint8)
    c.bc7_encode(p(a), w, h, p(out))
    return out.tobytes()
