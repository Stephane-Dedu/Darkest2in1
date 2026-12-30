"""The older halls of DD2's four regions under DD1's hard light, with pieces of our own (relit.py)."""
import os

import numpy as np

import sculpt
import view
from fresh import Lamp, Light
from gates import hang, middle, night
from relit import Hall, Relit
from stage import Fire, Glow
from things import Thing, take

PACKS = os.environ.get('DD3_PACKS', '/home/user/art/packs')
EYES = tuple(np.arange(-14., 15., 2.) + 3.6)


def own(name, x, z, size=1., yaw=0., lean=0., tint=1., top=None, y=0.):
    """A piece of ours by the middle of its foot, or (top) by its upper end."""
    t, _ = sculpt.kindled(sculpt.piece(name))
    t = middle(t).size(size).turn(yaw).lean(lean).tint(tint)
    t = hang(t, x, top, z) if top is not None else t.at(x=x, y=y, z=z)
    for m in t.meshes:
        if m.paint.ink:
            m.faces = m.faces[np.any([view.shows(m, e) for e in EYES], 0)]
    return t


class Candles:
    """Heaps of candles, burning: the thing, its flames, its light and its glow."""

    def __init__(self, seed=5):
        self.rng, self.thing, self.fires, self.lamps, self.glows = np.random.default_rng(seed), Thing([]), [], [], []

    def heap(self, x, z, count=5, wide=.45, y=0., size=.9, much=.5):
        any_, tops = self.rng.uniform, []
        for _ in range(count):
            t = middle(take('common', f'altar_candle_{int(self.rng.integers(1, 12)):02d}')).size(size * any_(.7, 1.15)).turn(any_(-40, 40)).at(x=x + any_(-wide, wide), y=y, z=z + any_(-.2, .2))
            self.thing += t
            low, high = t.box
            tops.append(((low[0] + high[0]) / 2 + .02, high[1], (low[2] + high[2]) / 2))
        self.fires += [Fire((a, b - .07 * size, c - .02), .30 * size * any_(.8, 1.15), 1.5) for a, b, c in tops]
        m = np.mean(tops, 0)
        self.lamps.append(lamp(m[0], m[1] + .3, m[2] - .5, much, 1.8))
        self.glows += [Glow((m[0], m[1] + .1, m[2] - .3), 1.5, (1., .5, .16, .15)), Glow((m[0], m[1] + .05, m[2] - .32), .7, (1., .74, .36, .14))]


def dimmed(body, p, n):
    """The old paint had a brighter light in it: its whites come down to the rest."""
    much = body @ np.array([.2126, .7152, .0722], np.float32)
    return body * (1 - .5 * np.clip((much - .16) / .5, 0, 1))[:, None]


def lamp(x, y, z, much=1., reach=2.0, colour=(6.4, 3.7, 1.75)):
    return Lamp((x, y, z), tuple(c * much for c in colour), reach, .22)


def pier(shrink=1, say=print):
    """The Shroud: the landing stage. A grey hour with fog on the water, as DD2 has it; its lanterns stand in the fog."""
    lamps = [lamp(-20., 3.55, 4.6), lamp(-6.6, 2.4, 4.3, 1.25), lamp(3.3, 2.4, 5.2, 1.1), lamp(11.9, 2.4, 5.2, 1.2), lamp(14.7, 4.3, 4.5), lamp(15.8, 4.5, 5.3), lamp(28., 4.5, 4.8)]
    hall = Hall(pools=((-7.6, 2.6, 5.6, 4.6, .75), (-12.6, 1.0, 3.2, 3.0, .6), (7.6, 2.8, 6.4, 4.8, .75), (16.4, 3.4, 5.6, 4.4, .7), (-20.4, 2.8, 4.4, 4.0, .6), (1.0, 1.2, 2.6, 2.6, .5), (25.0, 1.4, 2.8, 2.8, .6), (28., 3., 4.6, 4.2, .6)),
                sky_pool=(1135, 215, 1250, 420), low=.46, expose=1.0, ink=.36, sky=.90, fog=(4.5, 17., .42, 1.))
    # fog lies on the water here, and the moon stands behind it: no night, a grey hour
    light = Light(night((.46, .55, .62), (.42, .54, .62), (.27, .33, .37), (.32, .39, .44)), lamps, ground=(.10, .11, .12))
    c = Candles()
    c.heap(-13.7, 3.1, 5, .5)
    c.heap(1.9, 3.0, 4, .4)
    c.heap(-11.1, 3.0, 3, .3)
    c.heap(24.0, 3.1, 4, .4)
    light.lamps += c.lamps + [lamp(-.6, 1.9, 1.6, .5, 2.2)]
    thing = (own('coffin', -12.4, 3.8, 1.05, 14, tint=.85) + own('bell', .5, 3.7, .82, -18, tint=.7) + own('gibbet', 21.4, 5.2, 1.15, 20, top=5.7, tint=.85)
             + own('shipwheel', 25.6, 3.8, 1.0, -16, lean=-7, tint=.8) + c.thing)
    return Relit(PACKS, 'dd2_coast', 'hall-pier.gltf', hall, light, thing, EYES, shrink, body=dimmed, mist=(.60, .69, .73, .85), banks=((-34., 36., -1.9, 3.4, 8.3, .8), (-30., 40., -1.2, 2.2, 5.2, .55), (-34., 30., -.4, 1.5, 2.6, .30)), fires=c.fires, glows=c.glows, say=say)


HALLS = {'dd2_coast/hall-pier': pier}
