"""The Darkest Dungeon's own places, built from DD2's Mountain.

The first two of its quests lead through a black church under a red sky: whole at first (`darkestdungeon_1`), broken and
grown through with flesh the second time (`darkestdungeon_2`). Look and bake with stage.py.
"""
import functools

import numpy as np

from fresh import Lamp, Light
from gates import middle, night
from stage import Fire, Glow, Ground, Haze, Shaft, Stage, borrow
from things import Thing, take

RED = Haze((.37, .05, .042), 7., 62., .97, low=.35, high=2.6, power=.8)
SKY = [(0, (.045, .012, .03)), (.4, (.14, .02, .035)), (.78, (.36, .045, .035)), (1, (.66, .12, .05)), (1.2, (.42, .055, .04)), (3.2, (.03, .008, .012))]
COLD = night((.55, .66, .98), (1.5, .32, .27), (.62, .62, .78), (.62, .5, .66))
CANDLE = (6.2, 3.0, 1.0)
WARM, HOT = (1., .5, .16, .20), (1., .78, .36, .36)
CLOUDS = ((.62, .12, .11), 1.)
BEHIND = ((1.05, .20, .17), (.93, .18, .32))
# The second time the red has gone over into the colour of old wine, and nothing holds the stones down any more.
WINE = Haze((.255, .042, .098), 6., 58., .97, low=.4, high=2.8, power=.8)
DUSK = [(0, (.035, .010, .035)), (.4, (.10, .018, .055)), (.78, (.27, .038, .085)), (1, (.60, .10, .10)), (1.2, (.33, .045, .075)), (3.2, (.022, .007, .020))]
WHOLE = ('cathedral_pillar',)
BROKEN = ('cathedral_pillar', 'cathedral_pillar_broken_01', 'broken', 'broken')
SPIRES = ('cathedral_tower_01', 'cathedral_spike', 'cathedral_spike_broken_04', 'cathedral_tower_02', 'cathedral_spike_broken_01')


def model(name, size=1., yaw=0., high=None):
    """One of the Mountain's things on the middle of its foot."""
    t = middle(take('mountain', name))
    if high:
        t = t.tall(high)
    return t.size(size).turn(yaw)


class Scene:
    """What gathers while a place is put together."""

    def __init__(self, seed, ruin=0.):
        self.rng, self.ruin = np.random.default_rng(seed), ruin
        self.thing, self.lamps, self.glows, self.fires, self.shafts = Thing([]), [], [], [], []

    def any(self, low, high):
        return float(self.rng.uniform(low, high))

    def add(self, thing):
        self.thing += thing
        return thing

    def pillars(self, xs, z, size, kinds=None, turn=9., lean=0., spread=.35):
        for i, x in enumerate(xs):
            kind = (kinds or (BROKEN if self.ruin else WHOLE))
            name = kind[int(self.rng.integers(len(kind)))] if self.ruin or kinds else kind[i % len(kind)]
            tilt = self.any(-1, 1) * (lean + 5. * self.ruin)
            if name == 'broken':
                self.broken(x + self.any(-spread, spread), z + self.any(-spread, spread), size)
                continue
            self.add(model(name, size, self.any(-turn, turn)).lean(tilt).at(x=x + self.any(-spread, spread), z=z + self.any(-spread, spread)))

    def broken(self, x, z, size):
        """A pillar that has burst: its foot stands in splinters, its head hangs in the air above them, and what broke off between the two."""
        low = self.any(.46, .62)
        self.add(model('cathedral_pillar_broken_04', size, self.any(-25, 25)).size(1, low, 1).at(x=x, z=z))
        top = 20.8 * low * size
        head = 13.2 * size
        self.add(model('cathedral_pillar_broken_06', size, self.any(-30, 30)).lean(self.any(-13, 13)).at(x=x + self.any(-.5, .5), z=z, y=top + self.any(.02, .10) * head))
        for _ in range(4):
            tall = self.any(.16, .34)
            piece = model('cathedral_pillar_broken_05', size, self.any(0, 90)).size(2.2, tall, 2.2).lean(self.any(-70, 70))
            self.add(piece.at(x=x + self.any(-1.5, 1.5) * size * 4, z=z + self.any(-.8, .4), y=top * self.any(.62, 1.02)))

    def spires(self, xs, z, size, deep=4., lean=4.):
        for i, x in enumerate(xs):
            name = SPIRES[int(self.rng.integers(len(SPIRES)))]
            self.add(model(name, size * self.any(.85, 1.15), self.any(-25, 25)).lean(self.any(-lean, lean) * (1 + self.ruin * 2.5))
                     .at(x=x + self.any(-2, 2), z=z + self.any(-deep, deep), y=-.4))

    def candles(self, x, z, count=5, wide=.55, y=0., size=1., light=1.7, colour=CANDLE):
        """A heap of candles, burning, and the light they give."""
        tops = []
        for i in range(count):
            kind = int(self.rng.integers(1, 12))
            t = middle(take('common', f'altar_candle_{kind:02d}')).size(size * self.any(.72, 1.2)).turn(self.any(-40, 40))
            dx, dz = self.any(-wide, wide), self.any(-.28, .28) * min(1., wide * 2)
            t = t.at(x=x + dx, y=y, z=z + dz)
            self.add(t)
            low, high = t.box
            tops.append(((low[0] + high[0]) / 2 + .02, high[1], (low[2] + high[2]) / 2))
        for top in tops:
            self.fires.append(Fire((top[0], top[1] - .07 * size, top[2] - .02), .30 * size * self.any(.8, 1.15), 1.5))
        mid = np.mean(tops, 0)
        self.lamps.append(Lamp((mid[0], mid[1] + .18, mid[2] - .1), tuple(c * (.55 + .09 * count) for c in colour), light, .22))
        self.glows += [Glow((mid[0], mid[1] + .12, mid[2] - .3), 1.0 + .16 * count, (WARM[0], WARM[1], WARM[2], .17)),
                       Glow((mid[0], mid[1] + .08, mid[2] - .32), .42 + .05 * count, (HOT[0], HOT[1], HOT[2], .26)),
                       Glow((mid[0], y + .03, mid[2] - .35), 1.1 + .15 * count, (1., .48, .16, .16), flat=True)]

    def icon(self, x, z, kind=1, size=.72, count=5):
        """The cult's sign on its pole, candles about its foot."""
        self.add(model(f'mountain_cultist_icon_{kind:02d}', size, self.any(-14, 14)).lean(self.any(-3, 3) * (1 + self.ruin)).at(x=x, z=z))
        self.candles(x + self.any(-.1, .15), z - .35, count)

    def arm(self, kind, x, z, size, yaw=0., y=0., lean=0.):
        """One of the great arms of flesh."""
        self.add(model(f'cathedral_tentacles_{kind:02d}', size, yaw).lean(lean).at(x=x, y=y, z=z))

    def steps(self, x, z, wide, count=5, rise=.24, deep=.62):
        """A flight of steps up and away, each made of a pillar's foot."""
        whole = middle(take('mountain', 'cathedral_pillar'))
        foot = whole.cut((0, 1, 0), .95)[0]
        low, high = foot.box
        foot = foot.at(x=-(low[0] + high[0]) / 2, z=-low[2]).size(wide / (high[0] - low[0]), 1, 1)
        for i in range(count):
            tall = rise * (i + 1)
            self.add(foot.size(1, tall / (high[1] - low[1]), (deep * (count - i) + 2.) / (high[2] - low[2])).at(x=x, z=z + deep * i))
        return rise * count

    def beam(self, x, z, wide, high, colour=(1., .14, .10, .22), low=0., lean=0.):
        """Red light that stands in the air."""
        self.shafts.append(Shaft([(x - wide / 2, low, z), (x + wide / 2, low, z), (x + wide / 2 + lean, high, z), (x - wide / 2 + lean, high, z)], colour))

    def stage(self, floor, hall=False, role='any', haze=None, sky=None, light=COLD, clouds=None, ground=(.10, .06, .08), **how):
        haze, sky = haze or (WINE if self.ruin else RED), sky or (DUSK if self.ruin else SKY)
        clouds = clouds or (((.46, .10, .16), 1.) if self.ruin else CLOUDS)
        return Stage(self.thing, Light(light, self.lamps, ground=ground), haze, sky, floor, hall=hall, role=role, glows=self.glows,
                     fires=self.fires, shafts=self.shafts, clouds=clouds, rim=BEHIND, **how)


def beyond(s, reach=46., seed_x=0.):
    """What stands in the haze behind every place: spires, a gate far off, bridges between them."""
    s.spires(np.arange(-reach, reach + 1, 10.5) + seed_x, 31., .62)
    for x, name, size in ((-34. + seed_x, 'cathedral_entrance_variation_04', .52), (4. + seed_x, 'cathedral_entrance', .56), (41. + seed_x, 'cathedral_entrance_variation_03', .5)):
        s.add(model(name, size).at(x=x, z=60., y=-.5))
    for x, z, size, yaw in ((-17. + seed_x, 27., .95, 0.), (21. + seed_x, 29., 1.05, 180.)):
        s.add(model('cathedral_bridge', size, yaw).at(x=x, z=z, y=1.2))


def nave(ruin=0.):
    """A hall: down the side of the church's nave, its pillars in two rows."""
    s = Scene(11, ruin)
    near = np.arange(-20., 31., 7.4)
    s.pillars(near, 5.4, .34)
    s.pillars(np.arange(-27., 38., 8.6), 14., .52, turn=14., spread=1.)
    beyond(s)
    for x, kind in ((-15.8, 1), (-1.4, 2), (13.4, 1), (21.0, 2)):
        s.icon(x, 3.7, kind)
    if ruin:
        for kind, x, z, size, yaw in ((3, -9., 11., .42, 0), (4, 13., 12., .42, 0), (2, 24., 9., .5, 180), (5, -20., 9.5, .5, 0), (7, 5., 20., .55, 0)):
            s.arm(kind, x, z, size, yaw)
    return s.stage(Ground(-42, 50, glow=.35 + .35 * ruin, worn=.3 + .4 * ruin, seed=4), hall=True, pages=2)


def causeway(ruin=0.):
    """A hall: outside, between spires, bridges crossing overhead."""
    s = Scene(23, ruin)
    s.spires((-21., -11.5, 1.5, 12., 23., 33.), 9.5, .46, deep=1.6, lean=2.)
    s.spires(np.arange(-30., 41., 9.), 19., .56, deep=2.5)
    beyond(s, seed_x=5.)
    for x, z, size, yaw, y in ((-6.5, 10.5, .82, 0., .4), (17.5, 11., .82, 180., .2)):
        s.add(model('cathedral_bridge', size, yaw).at(x=x, z=z, y=y))
    for x, name in ((-16.5, 'cathedral_pillar_broken_04'), (6.8, 'cathedral_pillar_broken_04'), (27., 'cathedral_pillar_broken_01')):
        if ruin:
            s.broken(x, 5.6, .36)
        else:
            s.add(model(name, .36, s.any(-20, 20)).at(x=x, z=5.6))
    for x, kind, count in ((-9.2, 2, 6), (10.6, 1, 5), (19.6, 2, 7)):
        s.icon(x, 4., kind, .78, count)
    s.candles(0.6, 4.4, 7, .8)
    if ruin:
        for kind, x, z, size, yaw in ((6, -2.5, 12., .5, 0), (3, 21., 9., .36, 0), (1, -19., 6., .5, 0), (7, 30., 13., .5, 0)):
            s.arm(kind, x, z, size, yaw)
    return s.stage(Ground(-42, 50, glow=.45 + .3 * ruin, worn=.55 + .3 * ruin, seed=9), hall=True, pages=2)


def stairs(ruin=0.):
    """Where every quest begins: the steps to the church's great door, red light standing in it."""
    s = Scene(31, ruin)
    top = s.steps(0., 7.2, 10.5, 6)
    s.add(model('cathedral_entrance', .40).at(x=0., z=15.2, y=top - .1))
    for side in (-1, 1):
        s.pillars((side * 7.6,), 8.4, .36, lean=0)
        s.pillars((side * 12.2,), 13.5, .5, lean=0)
        s.icon(side * 4.3, 5.2, 1 if side < 0 else 2, .8, 6)
        s.candles(side * 6.1, 5.6, 4, .4)
    s.beam(0., 13.6, 2.2, 9., (1., .16, .11, .42), low=top - .2)
    s.beam(0., 13.2, 5.6, 6.5, (1., .12, .09, .22), low=top - .2)
    s.lamps.append(Lamp((0., top + 1.7, 12.6), (16., 1.9, 1.3), 3.4, .7))
    s.glows += [Glow((0., top + 1.6, 12.3), 4.6, (1., .14, .10, .34)), Glow((0., top + 1.4, 12.2), 1.9, (1., .36, .24, .46)), Glow((0., .04, 3.6), 4.6, (1., .14, .10, .20), flat=True)]
    beyond(s, seed_x=3.)
    if ruin:
        s.arm(3, -8.4, 10.5, .36)
        s.arm(4, 9.2, 11., .36)
    return s.stage(Ground(-26, 26, glow=.42 + .3 * ruin, worn=.35 + .4 * ruin, seed=14), role='entrance')


def sign(ruin=0.):
    """A room: the cult's sign, thrice a man's height, before a field of candles."""
    s = Scene(47, ruin)
    s.add(model('mountain_cultist_icon_01', 1.38, 0.).at(x=0., z=8.6))
    s.steps(0., 7.4, 5.4, 2, .26, .55)
    for x, z, count, y in ((-1.7, 7.75, 6, .27), (1.6, 7.75, 7, .27), (0.1, 7.65, 5, .27), (-3.6, 6.6, 6, 0.), (3.7, 6.5, 6, 0.)):
        s.candles(x, z, count, .55, y)
    for side in (-1, 1):
        s.pillars((side * 5.6,), 7.6, .36, ('cathedral_pillar_broken_04' if side < 0 else 'broken',), lean=1.)
        s.pillars((side * 9.9,), 8.6, .38, lean=0)
        s.pillars((side * 7.4, side * 15.), 15.5, .54, lean=0)
    s.glows += [Glow((0., 5.4, 11.), 5.4, (1., .13, .09, .30)), Glow((0., 5.6, 10.8), 2.4, (1., .22, .14, .26))]
    s.lamps.append(Lamp((0., 5.6, 11.6), (11., 1.4, 1.0), 4., .9))
    beyond(s, seed_x=-4.)
    if ruin:
        s.arm(2, -4.6, 9.2, .42, 20)
        s.arm(4, 11., 10.5, .4, 0)
    return s.stage(Ground(-26, 26, glow=.4 + .35 * ruin, worn=.4 + .35 * ruin, seed=21), role='battle')


def bridge(ruin=0.):
    """A room: the edge of the church's ground, a broken bridge leading out over nothing."""
    s = Scene(59, ruin)
    s.add(model('cathedral_bridge', .92).at(x=1.6, z=9.5, y=-1.6))
    s.add(model('cathedral_bridge_broken_01', .8).at(x=-6.6, z=15., y=.6))
    s.pillars((-8.6, 9.4), 6.2, .36, lean=0)
    s.pillars((-4.9,), 6.8, .33, ('cathedral_pillar_broken_01',), lean=2.)
    s.spires((-16., -3., 7.5, 17.), 21., .6, deep=2.)
    s.icon(5.6, 4.6, 2, .74, 6)
    s.candles(-2.2, 4.9, 5, .7)
    s.candles(-6.6, 4.6, 4, .4)
    beyond(s, seed_x=8.)
    s.beam(-1.5, 24., 3.4, 17., (1., .15, .11, .26), lean=-2.)
    if ruin:
        s.arm(6, 13., 14., .52)
        s.arm(1, -3., 8., .46)
    return s.stage(Ground(-26, 26, glow=.5 + .3 * ruin, worn=.7 + .2 * ruin, seed=27), role='any')


def altar(ruin=0.):
    """A room: an altar under a wall of iron, for what the cult keeps."""
    s = Scene(71, ruin)
    s.add(model('cathedral_entrance', .30).at(x=0., z=13.4, y=-.1))
    top = s.steps(0., 7.6, 6.2, 3, .28, .7)
    s.pillars((-3.6, 3.6), 9.4, .30, lean=0)
    s.pillars((-8.2, 8.2), 7.6, .37, lean=0)
    s.pillars((-13., 13.), 12., .5, lean=0)
    s.candles(0., 9.4, 9, 1.1, top, 1.15, 2.2)
    for x, z, count in ((-2.5, 6.6, 5), (2.6, 6.6, 5), (-5.7, 5.9, 6), (5.8, 6., 5)):
        s.candles(x, z, count, .45)
    s.glows += [Glow((0., top + 1.4, 11.), 3.8, (1., .16, .1, .26))]
    s.lamps.append(Lamp((0., top + 2.2, 11.4), (9., 1.3, .9), 3., .7))
    beyond(s, seed_x=-9.)
    if ruin:
        s.arm(5, -10., 9.4, .44)
        s.arm(3, 9.6, 11., .36, 180)
    return s.stage(Ground(-26, 26, glow=.3 + .4 * ruin, worn=.25 + .5 * ruin, seed=35), role='quiet')


def court(ruin=0.):
    """The last room: open ground between four leaning towers, arms of flesh reaching over the wall behind them."""
    s = Scene(83, ruin)
    for x, z, name, size, lean in ((-10.4, 9., 'cathedral_tower_01', .46, 5.), (10.6, 9., 'cathedral_tower_01', .46, -5.), (-6.6, 17., 'cathedral_spike', .7, 6.), (6.8, 17., 'cathedral_spike', .7, -6.)):
        s.add(model(name, size, s.any(-15, 15)).lean(lean).at(x=x, z=z, y=-.2))
    s.arm(3, -3.4, 21., .66, 0)
    s.arm(4, 5.4, 23., .72, 180)
    s.arm(5, 12.5, 14., .5, 0)
    s.arm(2, -13.4, 13., .6, 0)
    s.icon(-6.9, 5., 1, .84, 7)
    s.icon(7.1, 5., 2, .84, 7)
    s.candles(-3.6, 6.2, 5, .7)
    s.candles(3.8, 6.4, 6, .8)
    s.glows += [Glow((0., 5.8, 26.), 11., (1., .16, .11, .42)), Glow((0., 5.8, 25.8), 5., (1., .30, .18, .46))]
    s.lamps.append(Lamp((0., 6.4, 25.), (34., 4.4, 3.), 6., 1.6))
    beyond(s, seed_x=1.)
    return s.stage(Ground(-26, 26, glow=.75 + .2 * ruin, worn=.6 + .3 * ruin, seed=44), role='boss')


def camp(packs, ruin=0.):
    """The night's rest: the party's own things about their fire, in a corner of the church the cult has left."""
    s = Scene(97, ruin)
    s.pillars((-9.4, 9.8), 7.4, .37, lean=0)
    s.pillars((-4.6, 4.2), 9.6, .33, ('cathedral_pillar_broken_01',), lean=2.)
    s.pillars((-14.6, 0.4, 15.), 15., .54, lean=0)
    s.add(model('cathedral_bridge', .8, 180).at(x=6.4, z=12.5, y=.4))
    s.icon(7.4, 5.6, 2, .8, 6)
    s.candles(10.6, 5.2, 4, .4)
    beyond(s, seed_x=-6.)
    s.lamps.append(Lamp((0., .95, .5), (21., 9.6, 3.), 3.2, .35))

    def ours(a, b):
        """Of the Sprawl's camp what the party carries with it: no ruins, no books."""
        return a[0] > -11.6 and b[0] < 10.2 and b[2] < (6.6 if b[0] < 0 else 4.2) and not (b[0] < -10.8 and a[2] > 4.5)
    night_ = night((.36, .43, .66), (1.0, .22, .19), (.40, .40, .54), (.42, .34, .46))
    return s.stage(Ground(-26, 26, glow=.25 + .3 * ruin, worn=.35 + .4 * ruin, seed=52, gloss=.22), light=night_, role='quiet',
                   borrowed=borrow(packs, 'camp/dd2_city', ours), hearth=34)


REGIONS = {'darkestdungeon_1': {'hall-nave': nave, 'hall-causeway': causeway, 'room-stairs': stairs, 'room-sign': sign, 'room-bridge': bridge,
                                'room-altar': altar, 'room-court': court}}
REGIONS['darkestdungeon_2'] = {name: functools.partial(place, 1.) for name, place in REGIONS['darkestdungeon_1'].items()}
CAMPS = {'darkestdungeon_1': camp, 'darkestdungeon_2': lambda packs: camp(packs, 1.)}
