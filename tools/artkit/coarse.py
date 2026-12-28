"""Where a place looks soft: the paints that are too coarse for the screen, the largest first.

    python coarse.py <packs> <traces> <pack> [file.gltf …]

The packs are those the traces were made from. Asked are the places where the party stands and walks. A paint is told with how
many of its texels lie on a pixel of a 1920 wide picture, and how many pixels it fills there; under one it looks soft.
"""
import sys

import numpy as np

import origins
from again import REST, Again
from pack import Pack


def soft_paints(a):
    """(pixels, texels to a pixel, paint, size, prefab, middle) of every paint in the place that lies under 1.2 texels to a pixel."""
    known = a.known >= 0
    fine = REST / np.maximum(a.stretched[a.island], 1e-6)
    out = {}
    for f in np.flatnonzero(known & a.seen & (fine < 1.2) & (fine > REST / 8)):
        m = a.models[a.trace['model'][f]]
        out.setdefault((m.paint[0], m.prefab), []).append(f)
    rows = []
    for (paint, prefab), f in out.items():
        weight = a.pixels[f] + 1e-9
        size = a.paint_size(a.trace['model'][f[0]], finer=True)
        middle = (a.corner[f].mean(1) * weight[:, None]).sum(0) / weight.sum()
        rows.append((weight.sum(), np.average(fine[f], weights=weight), paint, int(size[0]), prefab, middle))
    return sorted(rows, key=lambda r: -r[0] * (1.2 - r[1]))


if __name__ == '__main__':
    packs, traces, pack, *files = sys.argv[1:]
    for file in files or [f for f in Pack(f'{packs}/{pack}').files if f.endswith('.gltf')]:
        try:
            names = origins.bundles_of(pack, file)
            a = Again(packs, traces, pack, file, origins.library(*names), origins.finest(*names), say=None)
        except FileNotFoundError:
            continue
        a.look().split()
        whole = a.pixels[a.seen].sum()
        print(f'{pack} {file}: {(a.pixels[a.seen & (a.known < 0)].sum() / whole):.0%} of what is seen has no known paint')
        for pixels, fine, paint, size, prefab, (x, y, z) in soft_paints(a)[:9]:
            if pixels / whole > .002:
                print(f'   {pixels / whole:5.1%} at {fine:.2f} texels a pixel: {paint} ({size}), {prefab}, near {x:.1f} {y:.1f} {z:.1f}', flush=True)
