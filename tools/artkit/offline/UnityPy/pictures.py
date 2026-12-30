"""Pictures of Unity 2022 as PIL images, their top row first."""
import numpy as np
from PIL import Image

import kitlib
from .files import streamed

BLOCKS = {10: 1, 12: 3, 25: 7, 26: 4, 27: 5}


def image(data):
    w, h, kind = data.m_Width, data.m_Height, data.m_TextureFormat
    raw = getattr(data, 'image data', b'')
    if not len(raw):
        raw = streamed(data.object_reader, data.m_StreamData)
    if kind in BLOCKS:
        a = kitlib.decode(raw, w, h, BLOCKS[kind])
    elif kind in (4, 5, 14):
        a = np.frombuffer(raw, np.uint8, w * h * 4).reshape(h, w, 4)
        a = a[..., {4: [0, 1, 2, 3], 5: [1, 2, 3, 0], 14: [2, 1, 0, 3]}[kind]]
    elif kind == 3:
        a = np.frombuffer(raw, np.uint8, w * h * 3).reshape(h, w, 3)
        a = np.dstack([a, np.full((h, w), 255, np.uint8)])
    elif kind in (1, 63):
        a = np.frombuffer(raw, np.uint8, w * h).reshape(h, w)
        a = np.dstack([np.full((h, w, 3), 255, np.uint8), a]) if kind == 1 else np.dstack([a, a, a, np.full((h, w), 255, np.uint8)])
    else:
        raise ValueError(f'{data.m_Name}: a picture of kind {kind}')
    return Image.fromarray(np.ascontiguousarray(a[::-1]), 'RGBA')
