"""The Darkest Dungeon's third part, `darkestdungeon_3`: inside the thing itself.

What was a church is gone. The halls are guts between ribs of meat, built of what DD2's Foetor has grown (its tunnels, trees and hills of flesh)
and of the Mountain's great arms and hands. Light comes from below and from what hangs in the walls. Look and bake with stage.py.
"""
import functools

import numpy as np

import flesh
import view
from cathedral import Scene
from fresh import Lamp
from gates import middle, night
from stage import Glow, Ground, Haze, Stage, borrow
from things import Mesh, Thing, flat_normals, take

AIR = Haze((.265, .060, .066), 6., 50., .97, low=.32, high=3., power=.75)
ROOF = [(0, (.050, .012, .022)), (.45, (.125, .026, .036)), (.8, (.24, .052, .052)), (1, (.43, .108, .075)), (1.2, (.30, .068, .068)), (1.36, (.262, .060, .066)),
        (3.2, (.03, .008, .014))]
INSIDE = night((.86, .58, .56), (1.25, .42, .30), (.74, .52, .56), (.70, .40, .42))
RIM = ((1.0, .32, .22), (.95, .25, .28))
SICK = (1., .56, .20)
MIST = ((.42, .10, .085), 1.)
SIDE = 1 if flat_normals(np.array([[0, 0, 0], [1, 0, 0], [0, 1, 0]], np.float32), np.array([[0, 1, 2]]))[0][2] < 0 else -1
TREES = tuple(f'meat_piece_{k:02d}' for k in range(1, 14))


def meat(name, size=1., yaw=0.):
    return middle(take('farm', name)).size(size).turn(yaw)


@functools.lru_cache(None)
def raw(which, seed=0):
    """The paintings of an eye's lids and lashes, in the colour of these walls."""
    leaf = flesh.lid_paint(True) if which == 'lid' else flesh.skin(seed, True)
    grey = leaf.dots[..., :3].mean(-1, keepdims=True)
    share = np.clip((grey - .02) / .42, 0, 1)
    low, mid, high = (np.array(c, np.float32) for c in ((.045, .011, .019), (.36, .115, .100), (.72, .31, .23)))
    leaf.dots[..., :3] = np.where(share < .5, low + (mid - low) * share * 2, mid + (high - mid) * (share * 2 - 1))
    return leaf


def facing(thing, way=(0, 0, 1)):
    """What of a thing of our own looks toward the viewer, who looks along `way`. A place is baked with both sides of everything: of the ink
    round a form only the far side may be there, or it covers the form."""
    out = []
    for m in thing.meshes:
        a, b, c = (m.points[m.faces[:, k]] for k in range(3))
        out.append(Mesh(m.points, m.uv, m.normals, m.faces[np.cross(b - a, c - a) @ np.asarray(way, np.float32) * SIDE > 0], m.paint, m.name))
    return Thing([m for m in out if len(m.faces)])


class Gut(Scene):
    """What gathers inside."""

    def rib(self, x, z, size, kind=2, yaw=0., lean=0., tint=1.):
        """An arch of flesh from wall to wall."""
        self.add(meat(f'farm_meat_tunnel_{kind:02d}', size, yaw).lean(lean).tint(tint).at(x=x, z=z, y=-.12))

    def growth(self, x, z, size, kind=None, tint=1.):
        name = TREES[int(self.rng.integers(len(TREES)))] if kind is None else f'meat_piece_{kind:02d}'
        self.add(meat(name, size, self.any(-40, 40)).lean(self.any(-7, 7)).tint(tint).at(x=x, z=z, y=-.08))

    def hill(self, x, z, size, kind=1, yaw=0., tint=1.):
        self.add(meat(f'farm_skirt_meat_model_{kind:02d}', size, yaw).tint(tint).at(x=x, z=z, y=-.3 - .55 * size))      # its foot is a flat ring

    def heap(self, x, z, size, yaw=0.):
        self.add(meat('farm_floor_meat', size, yaw).at(x=x, z=z, y=-.05))

    def hand(self, kind, x, z, size, yaw=0., y=0., lean=0.):
        self.add(middle(take('mountain', f'mountain_boss_arms_bg_arm_{kind:02d}')).size(size).turn(yaw).lean(lean).tint(1.25, 1.1, 1.15).at(x=x, y=y - .28 * size, z=z))
        if y < .5:
            self.add(meat('farm_floor_meat', .20 * size, self.any(-180, 180)).at(x=x, z=z - .1, y=-.06))

    def wall(self, x, y, z, past=2.2):
        """How deep the flesh stands behind a point of the picture: the z where a look through it first meets something, near z. None: nothing."""
        eye, at = np.array([x, view.EYE[1], view.EYE[2]]), np.array([x, y, z], float)
        way = (at - eye) / (at[2] - eye[2])
        best = None
        for m in self.thing.meshes:
            low, high = m.points.min(0), m.points.max(0)
            if low[0] > x or high[0] < x or low[2] > z + 9 or high[2] < z - past:
                continue
            a, b, c = (m.points[m.faces[:, k]].astype(float) for k in range(3))
            near = (np.minimum(np.minimum(a, b), c)[:, 0] <= x) & (np.maximum(np.maximum(a, b), c)[:, 0] >= x)
            a, b, c = a[near], b[near], c[near]
            e, f = b - a, c - a
            p = np.cross(way, f)
            det = (e * p).sum(1)
            fine = np.abs(det) > 1e-9
            det = np.where(fine, det, 1.)
            t = eye - a
            u = (t * p).sum(1) / det
            q = np.cross(t, e)
            v = (q @ way) / det
            deep = (f * q).sum(1) / det + eye[2]
            hit = fine & (u >= 0) & (v >= 0) & (u + v <= 1) & (deep > z - past) & (deep < z + 9)
            if hit.any():
                best = deep[hit].min() if best is None else min(best, deep[hit].min())
        return best

    def eye(self, x, y, z, radius, opened=30., low=22., seed=None, light=.8, looks=(0, 0)):
        """An eye in the wall. It has nothing to do with the walls' own business, and watches. It sits in whatever flesh is there."""
        for step in (0, .5, -.5, 1., -1., 1.6, -1.6, 2.4, -2.4, 3.2, -3.2):
            deep = self.wall(x + step, y, z)
            if deep is not None:
                x += step
                break
        if deep is None:
            print(f'  an eye at {x}, {y} has no wall behind it')
        else:                                                   # as large in the picture as where it was meant to be
            share = (deep + radius * .25 - view.EYE[2]) / (z - view.EYE[2])
            z, y, radius = view.EYE[2] + (z - view.EYE[2]) * share, view.EYE[1] + (y - view.EYE[1]) * share, radius * share
        n = int(self.rng.integers(1, 90)) if seed is None else seed
        whole = flesh.ball((0, 0, 0), radius, f'eye{n}', seed=n % 7, glow=light) + flesh.lids((0, 0, 0), radius, f'lid{n}', opened=opened, low=low, seed=n, lashes=(4, 3), coat=raw('lid'), skin_=raw('skin', n % 2), dark=.36)
        self.add(facing(whole.lean(self.any(-14, 14)).turn(looks[0])).at(x=x, y=y, z=z))
        self.glows += [Glow((x, y, z - radius * 1.3), radius * 4.2, (1., .50, .14, .16 * light)), Glow((x, y, z - radius * 1.32), radius * 1.7, (1., .72, .30, .20 * light))]
        self.lamps.append(Lamp((x, y, z - radius * 2.4), tuple(c * radius * 2.2 * light for c in (4.6, 2.1, .7)), 1.6 + radius * 3, .25))

    def ember(self, x, y, z, size=1., light=1.):
        """Something in the flesh that shines."""
        self.glows += [Glow((x, y, z - .25), 1.5 * size, (SICK[0], SICK[1], SICK[2], .20 * light)), Glow((x, y, z - .3), .55 * size, (1., .80, .42, .34 * light))]
        self.lamps.append(Lamp((x, y, z - .3), (4.6 * size * light, 2.1 * size * light, .75 * size * light), 2.6 * size, .3))

    def inside(self, floor, **how):
        how = {**dict(haze=AIR, sky=ROOF, light=INSIDE, clouds=MIST, ground=(.16, .07, .06)), **how}
        stage = self.stage(floor, **how)
        stage.rim = RIM
        return stage


def far(s, seed_x=0., reach=44.):
    """Ribs behind ribs, down into the dark."""
    for k, z in enumerate((25., 34., 45.)):
        for x in np.arange(-reach, reach + 1, 17. + 3 * k) + seed_x + 6.5 * k:
            s.rib(x + s.any(-1.5, 1.5), z, .92 + .16 * k, 1 + (k + int(x)) % 2, yaw=s.any(-12, 12))
    for x in np.arange(-reach, reach + 1, 21.) + seed_x * .6:
        s.hill(x, 30., 1.25, 1 + int(s.rng.integers(3)), s.any(-60, 60))


def throat(ruin=0.):
    """A hall: ribs across it, one behind the other."""
    s = Gut(111)
    for x, kind, size in ((-19.5, 2, .92), (-5.6, 1, .90), (9.6, 2, .94), (24.6, 1, .92)):
        s.rib(x, 6.2 + s.any(-.4, .6), size, kind, yaw=s.any(-7, 7))
    for x, size in ((-27., .50), (-12.4, .46), (2.0, .52), (16.8, .48), (31.5, .5)):
        s.growth(x, 7.6, size)
    for x, kind in ((-14., 1), (4.6, 3), (20., 2)):
        s.hill(x, 14.5, .92, kind, s.any(-40, 40))
    for x, z, size in ((-9.4, 3.7, .42), (6.4, 3.5, .36), (18.4, 3.8, .46), (-22.4, 3.9, .4)):
        s.heap(x, z, size, s.any(-30, 30))
    for x, y, z, r, open_ in ((-13.2, 2.5, 9.6, .62, 30), (4.0, 3.1, 9.8, .74, 34), (5.7, 1.5, 9.0, .40, 20), (19.4, 2.4, 9.6, .60, 28), (-24.6, 2.7, 9.8, .66, 32)):
        s.eye(x, y, z, r, open_, open_ * .75)
    far(s)
    return s.inside(Ground(-42, 50, kind='hide', glow=.35, seed=4, gloss=.42, warm=(1., .36, .13)), hall=True, pages=2)


def lungs(ruin=0.):
    """A hall: hands reach out of the wall for whoever passes."""
    s = Gut(127)
    for x, kind, size, yaw in ((-22., 1, .9, 8), (-1.2, 2, .86, -6), (21.6, 1, .92, 5)):
        s.rib(x, 8.6, size, kind, yaw)
    for kind, x, z, size, yaw, y, lean in ((2, -13.4, 6.4, 1.75, 150, -.3, -16), (1, -8.6, 7.6, 2.1, 200, -.3, 12), (3, 6.6, 6.6, 1.7, 180, -.2, -8), (2, 11.8, 7.2, 2.0, 170, -.3, 20), (1, 27.6, 6.6, 1.9, 190, -.3, -12),
                                           (1, 14.2, 9.4, 2.4, 20, -.3, -24), (3, -18.0, 8.8, 2.1, 0, -.2, 10)):
        s.hand(kind, x, z, size, yaw, y, lean)
    for x, size in ((-17., .42), (4.2, .5), (16.2, .46), (33., .5), (-29., .5)):
        s.growth(x, 6.4, size)
    for x, kind in ((-9., 2), (9.4, 1), (29., 3)):
        s.hill(x, 15.5, 1., kind, s.any(-40, 40))
    for x, z, size in ((-14.6, 3.6, .40), (1.4, 3.7, .44), (22.6, 3.6, .40)):
        s.heap(x, z, size, s.any(-30, 30))
    for x, y, z, r, open_ in ((-10.8, 3.0, 10.6, .60, 26), (9.6, 3.5, 10.8, .70, 32), (25.2, 2.8, 10.4, .56, 24)):
        s.eye(x, y, z, r, open_, open_ * .75)
    far(s, 5.)
    return s.inside(Ground(-42, 50, kind='hide', glow=.42, seed=9, gloss=.42, warm=(1., .36, .13)), hall=True, pages=2)


def maw(ruin=0.):
    """Where the quest begins: the way in, seen from within. It has shut behind the party."""
    s = Gut(131)
    s.rib(0., 9.4, 1.22, 2)
    s.rib(-1.0, 13.6, 1.35, 1, yaw=5)
    for side in (-1, 1):
        s.growth(side * 8.2, 6.4, .62, 1 if side < 0 else 3)
        s.growth(side * 11.8, 9.2, .74)
        s.hill(side * 15., 15., 1.15, 1 if side < 0 else 2, side * 30)
        s.heap(side * 6.0, 4.4, .42, side * 25)
    s.arm(3, -11.4, 11.5, .40)
    s.arm(4, 11.8, 11.8, .42)
    s.eye(-6.3, 3.0, 11.2, .66, 28, 20)
    s.eye(6.9, 2.4, 10.9, .52, 32, 24)
    s.beam(-.4, 12.4, 3.4, 7., (1., .34, .15, .26), low=0.)
    s.lamps.append(Lamp((-.3, 2.2, 14.4), (17., 5.0, 2.1), 4., .9))
    s.glows += [Glow((-.3, 2.3, 14.8), 5.2, (1., .34, .14, .36)), Glow((-.3, 2.0, 14.6), 2.2, (1., .60, .26, .40)), Glow((-.3, .05, 5.4), 4.8, (1., .36, .15, .16), flat=True)]
    far(s, 3.)
    return s.inside(Ground(-26, 26, kind='hide', glow=.34, seed=14, gloss=.42, warm=(1., .36, .13)), role='entrance')


def gallery(ruin=0.):
    """A room: the wall looks on."""
    s = Gut(137)
    for x, z, size, kind, yaw in ((-8.8, 8.4, .92, 1, 12), (9.0, 8.6, .92, 2, -10)):
        s.rib(x, z, size, kind, yaw)
    for x, z, kind, size, yaw in ((-2.6, 15., 3, 1.15, 10), (3.8, 16.5, 1, 1.2, -30), (-14., 16., 2, 1.2, 30), (15., 16.5, 2, 1.2, -60)):
        s.hill(x, z, size, kind, yaw)
    for x, y, z, r, open_ in ((0.2, 3.7, 12.4, 1.28, 36), (-3.6, 2.2, 11.4, .58, 24), (3.5, 1.9, 11.4, .50, 30), (1.9, 5.9, 13.4, .46, 18), (3.6, 4.9, 12.6, .54, 28), (-9.2, 3.2, 11.8, .60, 32), (9.0, 2.9, 11.8, .64, 26), (-5.0, 3.5, 12.6, .40, 22), (5.6, 3.6, 12.6, .40, 33)):
        s.eye(x, y, z, r, open_, open_ * .75)
    s.growth(-4.9, 6.2, .44, 5)
    s.growth(5.2, 6.4, .46, 9)
    for x, z, size in ((-2.4, 4.4, .36), (6.9, 4.0, .34), (-7.8, 4.2, .40)):
        s.heap(x, z, size, s.any(-30, 30))
    far(s, -4.)
    return s.inside(Ground(-26, 26, kind='hide', glow=.30, seed=21, gloss=.42, warm=(1., .36, .13)), role='battle')


def nerves(ruin=0.):
    """A room: great arms hang down from the dark, and hands feel their way up to them."""
    s = Gut(139)
    s.rib(-9.6, 9., .95, 2, 8)
    s.rib(10.4, 9.4, .95, 1, -10)
    for kind, x, z, size, yaw in ((3, -3.6, 11.5, .46, 0), (4, 4.4, 12., .46, 0), (5, 0.2, 16., .6, 0), (2, -13., 13., .5, 0)):
        s.arm(kind, x, z, size, yaw)
    for kind, x, z, size, yaw, lean in ((2, -5.6, 6.4, 1.7, 150, -14), (1, -2.4, 7.4, 1.95, 200, 9), (3, 2.6, 6.6, 1.6, 180, -6), (1, 6.4, 7.2, 1.9, 170, 17)):
        s.hand(kind, x, z, size, yaw, 0., lean)
    for x, kind in ((-7., 1), (7.5, 3)):
        s.hill(x, 17., 1.15, kind, s.any(-40, 40))
    s.eye(0.4, 3.4, 13.2, .82, 26, 19)
    s.eye(8.6, 2.0, 11.6, .44, 32, 22)
    s.heap(0.3, 4.2, .36, 20)
    far(s, 7.)
    return s.inside(Ground(-26, 26, kind='hide', glow=.44, seed=27, gloss=.42, warm=(1., .36, .13)), role='any')


def womb(ruin=0.):
    """A room: warm and still. Something is ripening here."""
    s = Gut(149)
    s.rib(0.4, 9.8, 1.08, 1)
    for side in (-1, 1):
        s.growth(side * 5.6, 7.2, .56, 11 if side < 0 else 12)
        s.growth(side * 9.4, 8.4, .66, 13 if side < 0 else 2)
        s.hill(side * 9.5, 15., 1.1, 2 if side < 0 else 3, side * 50)
    for x, z, size, yaw in ((-2.6, 5.8, .56, 20), (2.7, 6.0, .60, -160), (0.2, 7.4, .74, 70), (-6.6, 4.4, .38, 10), (6.4, 4.2, .36, 120)):
        s.heap(x, z, size, yaw)
    s.glows += [Glow((0.2, 1.5, 9.6), 3.4, (1., .46, .20, .34)), Glow((0.2, 1.2, 9.5), 1.4, (1., .72, .36, .36)), Glow((0.2, .05, 6.4), 4., (1., .44, .18, .20), flat=True)]
    s.lamps.append(Lamp((0.2, 1.7, 9.2), (15., 6.2, 2.4), 3.6, .8))
    s.eye(-7.9, 3.3, 11.6, .5, 12, 9)
    s.eye(7.6, 3.6, 11.8, .56, 9, 7)
    far(s, -8.)
    return s.inside(Ground(-26, 26, kind='hide', glow=.26, seed=35, gloss=.46, warm=(1., .36, .13)), role='quiet')


def core(ruin=0.):
    """The last room: nothing between the party and what the walls belong to. It has one great eye, far down."""
    s = Gut(151)
    s.rib(-11.4, 8.6, 1.02, 2, 14)
    s.rib(11.8, 8.8, 1.02, 1, -14)
    s.add(facing(flesh.ball((0, 0, 0), 5.6, 'the eye', seed=3, glow=.62) + flesh.lids((0, 0, 0), 5.6, 'the lid', opened=31, low=23, seed=3, lashes=(6, 5), coat=raw('lid'), skin_=raw('skin'), dark=.36, ink=.05)).at(x=0.4, y=6.9, z=36.))
    s.glows += [Glow((0.4, 6.9, 29.5), 13., (1., .42, .13, .26)), Glow((0.4, 6.9, 29.2), 5.6, (1., .66, .26, .22))]
    s.lamps.append(Lamp((0.4, 6.6, 27.), (44., 17., 6.), 7., 1.6))
    for kind, x, z, size, yaw in ((3, -6.4, 17., .62, 0), (4, 7.2, 18., .64, 180), (5, 13.4, 14., .5, 0), (2, -14., 14., .56, 0)):
        s.arm(kind, x, z, size, yaw)
    for x, z, kind, size, yaw in ((-10., 22., 1, 1.5, 20), (11., 23., 2, 1.5, -50)):
        s.hill(x, z, size, kind, yaw)
    for kind, x, z, size, yaw, lean in ((1, -6.4, 7.2, 1.7, 190, 10), (2, 6.8, 7., 1.6, 160, -12)):
        s.hand(kind, x, z, size, yaw, 0., lean)
    for x, z, size in ((-3.4, 5.0, .36), (3.8, 5.2, .40)):
        s.heap(x, z, size, s.any(-30, 30))
    return s.inside(Ground(-26, 26, kind='hide', glow=.50, seed=44, gloss=.46, warm=(1., .36, .13)), role='boss')


def camp(packs, ruin=0.):
    """The night's rest, if there is a night in here. The fire makes the walls draw back a little, and most of the eyes have closed."""
    s = Gut(157)
    s.rib(-9.2, 8.6, .98, 1, 10)
    s.rib(9.4, 9., 1.0, 2, -8)
    s.rib(.4, 14.5, 1.2, 2)
    for x, z, kind, size in ((-5.4, 8.6, 5, .46), (4.9, 8.8, 9, .50), (-13.4, 6.8, 12, .54), (13.6, 7., 2, .52)):
        s.growth(x, z, size, kind)
    for x, z, kind, size, yaw in ((-4.6, 18., 1, 1.1, 20), (6.2, 19., 3, 1.2, -40)):
        s.hill(x, z, size, kind, yaw)
    for x, y, z, r, open_ in ((-2.6, 3.8, 12.6, .62, 5), (3.3, 4.6, 13., .50, 4), (6.5, 2.7, 12.2, .46, 13), (-6.6, 2.9, 12.2, .42, 5)):
        s.eye(x, y, z, r, open_, open_ * .7, light=.5 if open_ > 8 else .1)
    s.heap(-7.4, 4.6, .34, 30)
    s.heap(8.2, 4.4, .36, -50)
    far(s, -2.)
    s.lamps.append(Lamp((0., .95, .5), (21., 9.6, 3.), 3.2, .35))

    def ours(a, b):
        """What the party carries with it."""
        return a[0] > -11.6 and b[0] < 10.2 and b[2] < (6.6 if b[0] < 0 else 4.2) and not (b[0] < -10.8 and a[2] > 4.5)
    night_ = night((.56, .38, .40), (.95, .27, .20), (.48, .36, .42), (.46, .28, .32))
    return s.inside(Ground(-26, 26, kind='hide', glow=.16, seed=52, gloss=.36, warm=(1., .36, .13)), light=night_, role='quiet',
                    borrowed=borrow(packs, 'camp/dd2_city', ours), hearth=34)


REGIONS = {'darkestdungeon_3': {'hall-throat': throat, 'hall-lungs': lungs, 'room-maw': maw, 'room-gallery': gallery, 'room-nerves': nerves,
                                'room-womb': womb, 'room-core': core}}
CAMPS = {'darkestdungeon_3': camp}
