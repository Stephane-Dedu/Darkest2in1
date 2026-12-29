"""The end of the Mountain (DD1's fourth quest, "Hell is in the Heart"): nothing, and what has fallen into it.

Where the Locus Beacon leads there is no land. Pieces of the church under the manor drift there, slabs and spires and whole
stretches of wall, over a red light without a bottom, and far behind them something turns, slowly, with stars in its arms.

  python stage.py look adrift.py darkestdungeon_4/room-heart out.png [x] [scale]
"""
import numpy as np

import crafted
from belly import facing
from cathedral import BROKEN, SPIRES, Scene, model
from fresh import Lamp
from gates import middle, night
from stage import Glow, Ground, Haze
from things import take

AIR = Haze((.150, .026, .052), 14., 96., .86, low=0., high=1., power=.9)
#      the height of the picture: 1 is the horizon, below it lies the light everything falls toward
NOWHERE = [(0, (.012, .007, .020)), (.45, (.026, .011, .030)), (.85, (.068, .016, .040)), (1.05, (.110, .022, .046)), (1.6, (.215, .034, .050)), (2.3, (.33, .055, .055)), (3.2, (.20, .030, .040))]
DARK = night((.46, .40, .60), (.98, .26, .24), (.40, .32, .48), (.62, .20, .24))
VEILS = ((.30, .045, .075), .9)
RIM = ((1.05, .24, .20), (.95, .15, .28))
STONES = tuple(f'mountain_body_boss_platform_rock_0{k}' for k in (1, 2, 3, 4))


def fresh_float(picture):
    return picture.astype(np.float32) / 255


def leaf_grid(picture):
    """Across and up in the swirl's own measure: 1 is its rim."""
    rows, columns = picture.shape[:2]
    v, u = np.mgrid[:rows, :columns].astype(np.float32)
    return (u + .5) / columns * 2.5 - 1.25, (3.3 - (v + .5) / rows * 3.4 - 1.52) / 1.62


class Adrift(Scene):
    def __init__(self, seed):
        super().__init__(seed, 1.)
        self.hung = []

    def rock(self, x, y, z, size, kind=None, yaw=None, tint=(2.7, 2.3, 2.8)):
        """A piece of stone, its top at y."""
        thing = middle(take('mountain', STONES[(int(self.rng.integers(4)) if kind is None else kind)]).turn(self.any(-180, 180) if yaw is None else yaw)).size(size)
        return self.add(thing.tint(*tint).at(x=x, y=y - thing.box[1][1], z=z))

    def island(self, x, y, z, size=1., yaw=0., tint=(2.7, 2.3, 2.8)):
        """A slab as large as a room, its top at y; the party walks on one."""
        thing = middle(take('mountain', 'mountain_body_boss_platform').turn(yaw)).size(size)
        return self.add(thing.tint(*tint).at(x=x, y=y - thing.box[1][1], z=z))

    def edge(self, x0, x1, z=4.7):
        """Where the floor ends: broken stone all along it, and nothing behind."""
        for row, (deep, high, near) in enumerate(((2.6, .34, 0.), (1.7, .16, -.35))):
            x = x0 + row * 1.1
            while x < x1:
                wide = self.any(1.3, 3.6)
                thing = middle(take('mountain', STONES[int(self.rng.integers(4))]).turn(self.any(-30, 30) + 180 * int(self.rng.integers(2))))
                low, high_ = thing.box
                size = wide / max(high_[0] - low[0], .1)
                thing = thing.size(size, size * self.any(.8, 1.2), self.any(.7, 1.3) * deep / max(high_[2] - low[2], .1))
                self.add(thing.lean(self.any(-5, 5)).tint(1.7, 1.45, 1.75).at(x=x + wide / 2, y=self.any(.0, 1.) * high - thing.box[1][1], z=z + near + self.any(0, .7) + deep * .35))
                x += wide * self.any(.58, .90)

    def wreck(self, name, x, y, z, size, lean=0., yaw=0., tint=1.):
        """A part of the church, wherever and however it hangs."""
        thing = middle(model(name, size, yaw)).lean(lean)
        low, high = thing.box
        return self.add(thing.tint(tint).at(x=x, y=y - (low[1] + high[1]) / 2, z=z))

    def drift(self, xs, z, y=(-2., 6.), size=(.30, .5), deep=5.):
        """Ruins adrift behind each other."""
        kinds = tuple(SPIRES) + tuple(k for k in BROKEN if k != 'broken') + ('cathedral_bridge_broken_01', 'cathedral_pillar')
        for x in xs:
            name = kinds[int(self.rng.integers(len(kinds)))]
            self.wreck(name, x + self.any(-2.5, 2.5), self.any(*y), z + self.any(-deep, deep), self.any(*size), self.any(-38, 38), self.any(-60, 60))

    def swirl(self, x, y, wide, bright=.8, turned=24.):
        """What turns behind it all: it hangs in the sky and has no edge."""
        leaf = crafted.night_paint()
        what = fresh_float(leaf.picture())
        out = np.hypot(leaf_grid(what)[0], leaf_grid(what)[1])
        light = what.max(-1)
        cover = np.clip((1. - out) / .42, 0, 1) ** 1.4 * np.clip(.25 + light * 1.6, 0, 1)
        self.hung.append((x, y, wide, turned, np.clip(what * bright * 1.25, 0, 1), cover))
        self.glows += [Glow((x, y, 80.), wide * .42, (1., .16, .12, .20)), Glow((x, y, 79.), wide * .14, (1., .50, .28, .26))]

    def nowhere(self, floor, **how):
        how = {**dict(haze=AIR, sky=NOWHERE, light=DARK, clouds=VEILS, ground=(.16, .035, .045)), **how}
        stage = self.stage(floor, **how)
        stage.rim, stage.stars, stage.hung = RIM, 900, self.hung
        return stage


def slab(x0, x1, seed, glow=.5, worn=.75):
    """A floor of the church's stones that ends a few steps behind the party."""
    return Ground(x0, x1, seed=seed, glow=glow, worn=worn, bands=((-4.6, 5.3, 1.7),), warm=(1., .16, .07))


def along(s, x0, x1):
    """Far things beside a long way: each of them passed once."""
    s.drift(np.arange(x0, x1, 14.), 26., (-5., 9.), (.24, .38))
    s.drift(np.arange(x0 - 8., x1 + 8., 15.) + 5., 45., (-9., 14.), (.5, .8), 9.)
    for x in np.arange(x0, x1, 12.):
        s.island(x + s.any(-4, 4), s.any(-5.5, 5.), s.any(24., 48.), s.any(.8, 1.7), s.any(-50, 50))
    for x in np.arange(x0, x1, 4.4):
        s.rock(x + s.any(-2, 2), s.any(-4.5, 7.5), s.any(20., 36.), s.any(.7, 2.0))


def beyond(s, seed_x=0., reach=48.):
    """Far things, wherever one looks."""
    s.drift(np.arange(-reach, reach + 1, 16.) + seed_x, 25., (-5., 9.), (.24, .38))
    s.drift(np.arange(-reach, reach + 1, 15.) + seed_x * .5 + 4., 44., (-9., 14.), (.5, .8), 9.)
    for x in np.arange(-reach, reach + 1, 13.) + seed_x:
        s.island(x + s.any(-4, 4), s.any(-5.5, 5.), s.any(20., 48.), s.any(.8, 1.7), s.any(-50, 50))
    for x in np.arange(-reach, reach + 1, 4.6):
        s.rock(x + s.any(-2, 2), s.any(-4.5, 7.5), s.any(11., 34.), s.any(.7, 2.0))


SQUARES, EVERY = 28, 7.                # DD1's map: one hall of 28 squares, each as long as one of DD1's. The Ancestor speaks all the way


def causeway(ruin=0.):
    """The one hall: slabs that something still holds together, one behind the other, without an end to be seen."""
    s = Adrift(211)
    s.edge(-14.2, 13.4)
    # what is near leans, so that nobody takes its side for the end of the sky
    for x, y, z, size, lean, kind in ((-8.8, 3.0, 10.5, .36, 27, 1), (3.6, 3.7, 12.5, .34, -31, 3), (10.6, 2.2, 9.5, .30, 38, 0)):
        s.wreck(SPIRES[kind], x, y, z, size, lean, s.any(-30, 30))
    for x, name, lean in ((-11.6, 'cathedral_pillar_broken_04', 7), (6.4, 'cathedral_pillar_broken_01', -11)):
        s.add(model(name, .36, s.any(-20, 20)).lean(lean).at(x=x, z=4.9))
    s.wreck('cathedral_bridge_broken_01', -2.4, .5, 14., .56, 15., -12.)
    for x in np.arange(-13., 14., 3.1):
        s.rock(x + s.any(-1.2, 1.2), s.any(-2.2, 6.4), s.any(8., 16.), s.any(.35, 1.05))
    for x, size in ((-13.7, .16), (-13.2, .10), (13.5, .13)):       # beside the crack
        s.rock(x, size * .8, s.any(2.9, 4.2), size)
    for x, count in ((-6.2, 5), (1.6, 6), (12.2, 4)):
        s.candles(x, 4.2, count, .6)
    far = Adrift(212)
    along(far, -14. - 24., -14. + SQUARES * EVERY + 28.)
    s.swirl(6., 9.5, 54., .72)
    return s.nowhere(slab(-14, 14, 61), hall=True, pages=2).endless(far.thing, EVERY, SQUARES, (6., 9.5, 17., 2., 1.45))


def edge(ruin=0.):
    """Where the beacon has set them down: the same ribs, and the way they came by has gone out."""
    s = Adrift(223)
    s.edge(-27., 27.)
    beyond(s, -5., 34.)
    from props import _ribs
    gate = _ribs(True) + crafted.night([(-.92, .0), (-1.16, .52), (-1.25, 1.16), (-1.14, 1.80), (-.82, 2.38), (-.34, 2.84), (.02, 3.04), (.32, 2.80), (.78, 2.30), (1.06, 1.72), (1.16, 1.10), (1.08, .50), (.86, .0)], spent=True)
    s.add(facing(gate.size(1.35)).at(x=-3.6, z=4.4))
    s.candles(-1.2, 4.2, 5, .5)
    s.candles(-6.2, 4.3, 4, .5)
    for x, name, lean in ((3.8, 'cathedral_pillar_broken_04', -6), (-9.8, 'cathedral_pillar_broken_01', 8)):
        s.add(model(name, .38, s.any(-20, 20)).lean(lean).at(x=x, z=5.))
    s.wreck('cathedral_bridge_broken_01', 11., 1.2, 12.5, .66, -13., 10.)
    s.swirl(9., 8.6, 46., .70)
    return s.nowhere(slab(-26, 26, 67), role='entrance')


def heart(ruin=0.):
    """The end of the way: a round of slabs before what turns there."""
    s = Adrift(229)
    s.edge(-27., 27.)
    beyond(s, 6., 36.)
    for side in (-1, 1):
        s.add(model('cathedral_pillar_broken_04', .44, s.any(-20, 20)).lean(side * 7).at(x=side * 9.2, z=5.))
        s.wreck(SPIRES[1 if side < 0 else 3], side * 13.4, 3.2, 10., .46, side * -13., 20 * side)
        s.candles(side * 6.4, 4.4, 6, .6)
    for k, x in enumerate((-6.4, -2.2, 2.6, 6.8)):
        s.rock(x, s.any(1.2, 3.4), 9. + k % 2 * 3, s.any(.8, 1.3))
    s.swirl(.8, 9.4, 78., 1.)
    s.lamps.append(Lamp((.4, 6., 30.), (46., 9., 6.), 9., 2.4))
    return s.nowhere(slab(-26, 26, 71, glow=.65), role='boss')


def graves(ruin=0.):
    """The hidden place: a churchyard no bigger than a room. Somebody remembers them."""
    s = Adrift(233)
    s.edge(-27., 27.)
    beyond(s, 1., 34.)
    for x, z, name, size, lean in ((-4.8, 4.4, 'gravestone_group_01', 1., 0), (4.9, 4.5, 'gravestone_group_03', 1., 0), (-1.9, 4.8, 'gravestone_single_02', 1.1, 6), (2.0, 4.9, 'gravestone_single_04', 1.1, -5), (-8.6, 4.7, 'gravestone_group_02', 1., 0), (8.7, 4.6, 'gravestone_group_04', 1., 0)):
        s.add(middle(take('mountain', name)).size(size).lean(lean).tint(1.15).at(x=x, z=z))
    for x, z, count in ((-3.0, 4.1, 5), (0.1, 4.3, 7), (3.2, 4.1, 5), (6.8, 4.3, 4), (-6.7, 4.3, 4)):
        s.candles(x, z, count, .5)
    s.swirl(-11., 10., 40., .62)
    return s.nowhere(slab(-26, 26, 73, glow=.35), role='treasure')           # as the mod calls every hidden room


REGIONS = {'darkestdungeon_4': {'hall-adrift': causeway, 'room-edge': edge, 'room-heart': heart, 'room-graves': graves}}
CAMPS = {}
