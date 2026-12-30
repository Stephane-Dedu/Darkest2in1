"""Colours as DD2 mixes them: for every value from dark to light the colour one of its own pieces has there."""
import numpy as np
from scipy import ndimage

import sources

GRID = np.linspace(0, 1.25, 64)


def from_dots(f, ref=None):
    """64 colours (0..1) for the values of GRID, from dots of paint (0..1)."""
    L = f @ np.array([.30, .59, .11])
    ref = ref or np.percentile(L, 97)
    v = np.clip(L / ref, 0, 1.25)
    out_, have = np.zeros((64, 3)), np.zeros(64, bool)
    b = np.clip((v / 1.25 * 63 + .5).astype(int), 0, 63)
    for i in range(64):
        if (b == i).sum() > 30:
            out_[i], have[i] = np.median(f[b == i], 0), True
    i = np.arange(64)
    tint = out_ / np.maximum((out_ @ [.30, .59, .11])[:, None], 1e-4)              # the hue at each value, and the value as it is
    tint = np.stack([np.interp(i, i[have], tint[have, n]) for n in range(3)], 1)
    tint = ndimage.gaussian_filter1d(tint, 2.5, axis=0, mode='nearest')
    return tint * (GRID * ref)[:, None]


def mixed(hero, number, box=None, out=(), keep=None, value=None):
    """The colours of one island. keep: a test of rgb (0..1), for an island that has more than one colour."""
    c, k, m = sources.one(hero, number, box=box, out=out)
    f = c.astype(np.float32) / 255
    on = (m > 0) & (k > 128)
    if keep is not None:
        on &= keep(f)
    return from_dots(f[on], value), 0


if __name__ == '__main__':
    import sys
    from PIL import Image, ImageDraw
    G = lambda f: (f[..., 1] > f[..., 0] * 1.02) & (f[..., 1] > f[..., 2] * 1.5)  # noqa: E731
    rows = [('flagellant', 3), ('occultist', 8), ('occultist', 10), ('vestal', 13), ('occultist', 0), ('leper', 0), ('leper', 6), ('plague_doctor', 6), ('occultist', 7), ('duelist', 3), ('flagellant', 5),
            ('plague_doctor', 2, G), ('plague_doctor', 1, G), ('runaway', 3, G), ('abomination_human', 0), ('runaway', 20, G), ('plague_doctor', 4, G),
            ('crusader', 9), ('man_at_arms', 10), ('man_at_arms', 9), ('vestal', 7), ('vestal', 15), ('duelist', 18), ('bounty_hunter', 16), ('man_at_arms_wpn_shield_bulwark', 0),
            ('leper', 1), ('crusader', 15), ('grave_robber', 16), ('jester', 15), ('plague_doctor', 8), ('leper', 15), ('hellion', 9), ('hellion', 2), ('duelist', 4),
            ('man_at_arms_wpn_shield_bulwark', 1), ('man_at_arms_wpn_shield_vanguard', 0), ('leper', 5), ('man_at_arms_wpn_shield_vanguard', 3), ('abomination_human', 5), ('runaway', 10)]
    page = Image.new('RGB', (1000, 26 * len(rows)), (20, 20, 20))
    d = ImageDraw.Draw(page)
    for n, r in enumerate(rows):
        lut, ref = mixed(r[0], r[1], keep=r[2] if len(r) > 2 else None)
        d.text((4, n * 26 + 6), f'{r[0]} {r[1]}  ref {ref:.2f}  mid {(lut[32] * 255).round().astype(int)} top {(lut[52] * 255).round().astype(int)}', fill=(240, 230, 200))
        for i in range(64):
            q = np.clip(lut[i] * 1.8, 0, 1) * 255
            d.rectangle((420 + i * 9, n * 26 + 1, 420 + i * 9 + 8, n * 26 + 24), fill=tuple(int(a) for a in q))
    page.save('/tmp/pal.png')
