"""The gates between the places, built from DD2's close-up models of each region's own gate.

    python gates.py <packs> <out folder> [region…]

A gate is a house the party walks through from left to right (x) while we look along z. Only its left half is painted; the
right one is its mirror image and wears the same picture. The mod stands it at both ends of a place: at rest the camera is
9.7 to its left in a room and 12.4 in a hall, so what lies to the right of the line x = -9.7 + .417 (z + 23) is not seen.
Its near end passes right before the lens, all black, while one place becomes the next.
"""
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

import flesh
import fresh
import soft
import texture2ddecoder  # noqa: F401  (place.picture needs it)
from fresh import Lamp, Light
from pack import Pack
from place import picture
from things import Mesh, Paint, Thing, take

MIRROR = np.diag([-1., 1., 1.])
EYES = (-13.6, -12.4, -11., -9.7, -8.7, -7.7, -6.7, -5.8, -5., -4.2, -3.4, -2.6, -1.9, -1.2, -.5)


class Plain:
    """A paint of one colour, for what stays in the dark."""

    def __init__(self, rgb=(5, 5, 7)):
        self.assets_file, self.path_id, self.image = self, id(self), Image.new('RGBA', (8, 8), (*rgb, 255))

    def read(self):
        return self


DARK = Paint(Plain())


def box(x, y, z):
    """A dark block between two corners."""
    (a, b), (c, d), (e, f) = x, y, z
    p = np.array([(i, j, k) for i in (a, b) for j in (c, d) for k in (e, f)], np.float32)
    quads = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    points = np.concatenate([p[list(q)] for q in quads])
    faces = np.concatenate([[[4 * i, 4 * i + 1, 4 * i + 2], [4 * i, 4 * i + 2, 4 * i + 3]] for i in range(6)])
    uv = np.tile(np.array([(0, 0), (1, 0), (1, 1), (0, 1)], np.float32), (6, 1))
    return Thing([Mesh(points, uv, None, faces.astype(np.int32), DARK, 'dark')])


def stand(thing, x, z, yaw=0.):
    """A front that looked along +z now looks to the left (-x), and toward the viewer by yaw."""
    return thing.turn(-90 - yaw).at(x=x, z=z)


def strip(thing, a, b):
    """What of it lies between two upright planes."""
    return thing.cut((1, 0, 0), a)[1].cut((1, 0, 0), b)[0]


def hang(thing, x, top, z, size=1.):
    """A banner or a lamp by its upper end, its front toward the viewer."""
    low, high = thing.box
    return thing.at(x=-(low[0] + high[0]) / 2, y=-high[1], z=-(low[2] + high[2]) / 2).size(size).at(x, top, z)


def night(up, away, viewer, along):
    """The light of a sky by direction: from above, from behind the scene, from the viewer's side, along the way."""
    up, away, viewer, along = (np.array(c, np.float32) for c in (up, away, viewer, along))

    def sky(d):
        return (up * np.clip(d[:, 1:2], 0, 1) + away * np.clip(d[:, 2:3], 0, 1)
                + viewer * np.clip(-d[:, 2:3], 0, 1) + along * np.abs(d[:, 0:1]))
    return sky


class Gate:
    """front: what stands outside; hall: what the fire inside lights, which moves with it."""

    def __init__(self, front, hall, light, fires=(), halos=(), pools=(), shade=(-6.4, -6., 6.4, 7.)):
        self.front, self.hall, self.light, self.fires = front, hall, light, fires
        self.halos, self.pools, self.shade = halos, pools, shade


WARM, HOT = (1., .5, .14, .22), (1., .78, .36, .42)


def city():
    """The Sprawl: the library's gate with its portcullis raised, and a watch fire in the hall behind it."""
    s, yaw, x0, z0 = 2.4, 38., -2.2, .15
    whole = take('city', 'city_gate_main')
    pieces = whole.named('city_gate_main').islands(1)
    bars = next(i for i in pieces if 1.3 < i.box[0][1] and i.box[1][1] < 3 and 0 < i.box[0][2] and i.box[1][2] < .09
                and i.box[1][0] - i.box[0][0] > 1.2)
    body = Thing([m for i in pieces if i is not bars for m in i.meshes]).size(s)
    e, w2, w3 = .985 * s, 1.955 * s, 4.06 * s
    turn = np.radians(yaw)
    far = x0 - np.sin(turn) * e, z0 + np.cos(turn) * e
    near = x0 + np.sin(turn) * e, z0 - np.cos(turn) * e
    front = stand(strip(body, -e, e) + bars.at(y=.5).size(s), x0, z0, yaw)
    front += stand(strip(body, e, w2).at(x=-e), far[0] - .05, far[1] - .05)
    front += stand(strip(body, -w2, -e).at(x=e), near[0] + .45, near[1] + .05, -14)
    front += stand(strip(body, -w3, -w2).at(x=w2), -2.35, -8.)
    # Behind the arch: the wing's own arcade as the wall we look at, a banner, a fire.
    arcade = strip(body, w2, 3.62 * s)
    low, high = arcade.box
    hall = arcade.turn(180)
    low, high = hall.box
    hall = hall.at(x=-high[0] + .05, z=-low[2] + 2.75)
    hall += hang(take('city', 'city_dungeon_int_banner_02'), -1.12, 5.7, 2.62, 1.12)
    hall += take('city', 'city_gate_main_bridge_brazier_01').size(1.2).at(x=-2.42, z=1.95)
    front += box((-3.55, 0), (0, 14), (5.0, 5.2)) + box((-3.3, 0), (6.9, 7.1), (-1.2, 5.2))
    front += box((-.62, 0), (0, 14), (-8., -2.3)) + box((-2.3, 0), (-4, 16), (-19.7, -7.9))
    fire = (-2.42, 1.55, 1.95)
    light = Light(night((.8, .7, .74), (1.5, .7, .34), (.98, .9, .97), (1.15, .82, .66)),
                  [Lamp((fire[0], fire[1] + .75, fire[2] - .1), (10.5, 4.4, 1.2), 1.9, .28),
                   Lamp((-4.7, 4.9, .3), (3.2, 1.6, .6), 2.6, .3)], ground=(.24, .18, .15))
    return Gate(front, hall, light, fires=[(fire, 1.5)],
                halos=[((fire[0], fire[1] + .7, fire[2] - .75), 2.3, WARM), ((fire[0], fire[1] + .6, fire[2] - .77), .95, HOT)],
                pools=[((fire[0] + .1, .05, fire[2] - .9), 2.6, (1., .5, .18, .24))])


def parted(thing):
    """What of a thing is solid, and what can be seen through. DD2 calls a whole model see-through for a few leaves."""
    solid, clear = [], []
    spots = np.random.default_rng(1).dirichlet((1, 1, 1), 24)
    for m in thing.meshes:
        if not m.paint.cut:
            solid.append(m)
            continue
        t, uv = fresh.texture(m.paint), m.uv[m.faces]
        s, ty, ox, oy = m.paint.tiling
        least = np.full(len(m.faces), 255.)
        for k in spots:
            at = (uv * k[None, :, None]).sum(1)
            least = np.minimum(least, soft.sample(t, at[:, 0] * s + ox, at[:, 1] * ty + oy)[:, 3])
        full = least > 150
        plain = Paint(m.paint.reader, m.paint.tint, m.paint.tiling, False, m.paint.glow)
        for mine, paint, into in ((full, plain, solid), (~full, m.paint, clear)):
            if mine.any():
                into.append(Mesh(m.points, m.uv, m.normals, m.faces[mine], paint, m.name))
    return Thing(solid + clear)


def middle(thing, x=0., z=0., y=0.):
    """A thing by the middle of its foot."""
    low, high = thing.box
    return thing.at(x=x - (low[0] + high[0]) / 2, y=y - low[1], z=z - (low[2] + high[2]) / 2)


def farm():
    """The Foetor: a barnyard's stone wall, and over the way between it and the barn an arch of flesh."""
    arch = take('farm', 'farm_meat_tunnel_01')
    low, high = arch.box
    arch = arch.at(x=-(low[0] + high[0]) / 2 + .35, y=-low[1] - .12, z=-(low[2] + high[2]) / 2).size(.86)
    front = stand(arch, -2.15, .3, 36.)
    wall = take('farm', 'farm_gate_wall_01')
    low, high = wall.box
    pillar = Thing([m for i in strip(wall, high[0] - 1.62, high[0]).islands() if i.box[1][0] - i.box[0][0] > .2 for m in i.meshes])
    pillar = middle(pillar).size(.98, 1.04, .98)
    front += pillar.turn(-12).at(x=-4.72, z=2.75).tint(1.2, 1.04, .84)
    lamp = take('common', 'common_prop_lamp_02')
    low, high = lamp.box
    lamp = lamp.cut((0, 1, 0), low[1] + (high[1] - low[1]) * .52)[0]                       # without its chain it stands
    front += middle(lamp).size(1.75).at(x=-4.68, y=pillar.box[1][1] - .03, z=2.6)
    front += middle(take('farm', 'farm_wood_post_01')).size(.95).turn(-70).at(x=-3.1, z=-6.6).tint(.62, .62, .62)
    front += box((-.62, 0), (0, 14), (-8., -2.3)) + box((-2.3, 0), (-4, 16), (-19.7, -7.9))
    # through the arch one sees the barn, lit by a lantern of its own, and what grows at the arch's foot
    barn = middle(take('farm', 'farm_bigbarn')).size(1.22)
    face = strip(barn.cut((0, 0, 1), barn.box[0][2] + 1.2)[0], -3., 1.75)
    low, high = face.box
    hall = face.at(x=-high[0], z=-low[2] + 3.7)
    hall += middle(take('farm', 'meat_piece_03')).size(.72).turn(25).at(x=-3.05, z=2.7)
    hall += hang(take('common', 'common_prop_lamp_01'), -1.75, 4.2, 2.3, 1.35)
    light = Light(night((.95, .74, .42), (1.5, .95, .36), (1.02, .84, .62), (1.2, .86, .5)),
                  [Lamp((-1.75, 3.0, 1.9), (7., 3., .85), 2.0, .2), Lamp((-4.68, 3.75, 2.1), (4.2, 2., .7), 1.5, .16)],
                  ground=(.24, .17, .1))
    return Gate(front, hall, light, halos=[((-1.75, 3.35, 2.05), 1.6, WARM), ((-1.75, 3.35, 2.0), .55, HOT),
                                           ((-4.68, 3.75, 2.25), 1.5, WARM), ((-4.68, 3.75, 2.2), .5, HOT)],
                pools=[((-1.9, .05, 1.2), 2.2, (1., .5, .18, .16))])


def forest():
    """The Tangle: the gate of the forest's own barricade between palisades, a lantern under its roof."""
    whole = take('forest', 'forest_entrance_gate')
    frame = whole.only((-9, -1, -9), (9, 10.6, 9)) if hasattr(whole, 'only') else whole
    frame = Thing([m for m in frame.meshes if 'gate' in m.name])
    low, high = frame.box
    front = stand(parted(frame.at(x=-(low[0] + high[0]) / 2, z=-.6).size(.72)), -2.1, .35, 36.)
    wall = take('forest', 'forest_entrance_wall_02')
    low, high = wall.box
    front += middle(parted(strip(wall, high[0] - 1.25, high[0]))).size(.84).turn(-14).at(x=-4.78, z=3.2)
    side = take('forest', 'forest_entrance_wall_03')
    front += stand(middle(parted(side)).size(.98, 1.1, .98), -2.55, -6.1, 4.)
    front += box((-.62, 0), (0, 14), (-8., -2.3)) + box((-2.3, 0), (-4, 16), (-19.7, -7.9))
    hall = middle(parted(take('forest', 'forest_trench_wall_01'))).size(1.42).at(x=-2.35, z=4.3)
    hall += hang(take('common', 'common_prop_lamp_01'), -1.95, 4.55, 1.5, 1.4)
    light = Light(night((.42, .62, .7), (.62, 1.02, 1.12), (.62, .78, .84), (.66, .92, 1.)),
                  [Lamp((-1.95, 3.3, 1.2), (8.4, 4.2, 1.5), 2.2, .2), Lamp((-4.9, 4.2, 1.2), (3.2, 1.7, .7), 2.0, .25)],
                  ground=(.12, .17, .17), lens=.42)
    return Gate(front, hall, light, halos=[((-1.95, 3.66, 1.2), 1.9, WARM), ((-1.95, 3.66, 1.15), .6, HOT)],
                pools=[((-2., .05, .8), 2.4, (1., .55, .22, .18))])


def coast():
    """The Shroud: the broken gatehouse of the drowned harbour, a house of it behind."""
    whole = take('coast', 'coast_dungeon_entrance')
    low, high = whole.box
    whole = whole.at(x=-(low[0] + high[0]) / 2, y=-low[1] - .1, z=-(low[2] + high[2]) / 2)
    front = stand(parted(strip(whole, -4.6, 4.6)).size(.74), -2.1, .35, 36.)
    front += hang(take('common', 'common_prop_lamp_01'), -3.62, 4.7, 1.25, 1.4)
    side = take('coast', 'coast_building_01')
    face = parted(middle(side).cut((0, 0, 1), middle(side).box[0][2] + 1.)[0])
    front += stand(face.size(.98, 1.25, .98), -2.6, -5.9, 3.)
    front += box((-.62, 0), (0, 14), (-8., -2.3)) + box((-2.3, 0), (-4, 16), (-19.7, -7.9))
    house = middle(take('coast', 'coast_building_wide_01')).size(1.06)
    house = parted(house.cut((0, 0, 1), house.box[0][2] + 1.1)[0])
    low, high = house.box
    hall = strip(house, low[0], low[0] + 4.7)
    low, high = hall.box
    hall = hall.at(x=-4.35 - low[0], z=-low[2] + 3.6)
    light = Light(night((.44, .53, .64), (.74, .94, 1.14), (.56, .64, .74), (.66, .8, .96)),
                  [Lamp((-3.62, 3.6, .95), (7.6, 4., 1.5), 2.1, .2)], ground=(.14, .15, .16), lens=.6)
    return Gate(front, hall, light, halos=[((-3.62, 3.8, .95), 1.9, WARM), ((-3.62, 3.8, .9), .6, HOT)],
                pools=[((-3.4, .05, .5), 2.4, (1., .55, .22, .18))])


def church(ruin=0.):
    """The Darkest Dungeon: a side door of the black church, iron thorns over it, and red light in the passage behind."""
    size = .43
    whole = middle(take('mountain', 'cathedral_entrance'))
    low, high = whole.box
    face = whole.cut((0, 0, 1), low[2] + 5.2)[0].cut((0, 1, 0), 25.)[0]
    face = face.turn(180)                                       # its front looks at us, the others' away
    face = face.at(z=-face.box[1][2]).size(size)
    e = 2.72
    front = stand(strip(face, -e, e), -2.2, .35, 36.)
    pillar = middle(take('mountain', 'cathedral_pillar'))
    front += pillar.size(.24, .36, .24).turn(-20).at(x=-4.55, z=3.0)
    front += pillar.size(.27, .40, .27).turn(12).at(x=-1.75, z=-7.2)
    front += box((-.62, 0), (0, 14), (-8., -2.3)) + box((-2.3, 0), (-4, 16), (-19.7, -7.9))
    # behind the door: the church's wall, the cult's sign, candles
    row = pillar.size(.21, .34, .21)
    hall = row.at(x=-3.3, z=4.7) + row.turn(4).at(x=-1.75, z=4.5) + row.turn(-3).at(x=-.2, z=4.6)
    hall += box((-4.7, 0), (0, 14), (5.4, 5.6))
    icon = middle(take('mountain', 'mountain_cultist_icon_02')).size(.47)
    hall += icon.lean(-3).at(x=-.82, z=2.7)
    r, tops = np.random.default_rng(3), []
    for i, (x, z) in enumerate(((-2.2, 2.35), (-1.95, 2.05), (-1.5, 2.2), (-1.2, 2.45), (-2.5, 2.6))):
        candle = middle(take('common', f'altar_candle_{(2, 5, 8, 10, 1)[i]:02d}')).size(r.uniform(.8, 1.25)).turn(r.uniform(-40, 40)).at(x=x, z=z)
        hall += candle
        low, high = candle.box
        tops.append(((low[0] + high[0]) / 2 + .02, high[1] - .07, (low[2] + high[2]) / 2 - .02))
    light = Light(night((.50, .58, .86), (1.5, .30, .25), (.66, .66, .82), (.72, .5, .62)),
                  [Lamp((-1.85, 1.0, 2.0), (8.6, 3.9, 1.2), 1.8, .24), Lamp((-.5, 2.6, 2.6), (15., 1.9, 1.4), 2.8, .5)], ground=(.12, .07, .09))
    return Gate(front, hall, light, fires=[(t, .34) for t in tops],
                halos=[((-1.85, .95, 1.9), 1.5, WARM), ((-1.85, .85, 1.88), .6, HOT), ((-1.3, 2.9, 2.9), 2.6, (1., .15, .10, .26))],
                pools=[((-1.9, .05, 1.3), 1.9, (1., .48, .16, .20)), ((-1.5, .05, .4), 2.6, (1., .14, .10, .16))])


def gullet(ruin=0.):
    """The third part of the Darkest Dungeon: a way through the flesh, held open by ribs. Something above it watches who goes in."""
    from belly import facing, raw       # which stands on this file itself

    def meat(name, size, yaw=0.):
        return middle(take('farm', name)).size(size).turn(yaw)
    front = stand(meat('farm_meat_tunnel_02', .86), -2.35, .25, 34.).at(y=-.12)
    front += stand(meat('farm_meat_tunnel_01', .98, 180), -1.35, -.5, 22.).at(y=-.15)
    for name, size, yaw, x, z in (('meat_piece_01', .52, 20, -4.9, 2.7), ('meat_piece_09', .44, -40, -3.7, -2.6), ('meat_piece_12', .60, 70, -1.6, -6.2), ('meat_piece_03', .46, 10, -5.9, 5.2)):
        front += meat(name, size, yaw).at(x=x, z=z, y=-.1)
    front += meat('farm_skirt_meat_model_01', .62, 110).at(x=-1.2, z=-9.5, y=-.4)
    look, radius = (-3.15, 4.15, .55), .52
    watcher = flesh.ball((0, 0, 0), radius, 'gate eye', seed=4, glow=.8) + flesh.lids((0, 0, 0), radius, 'gate lid', opened=33, low=23, seed=4, lashes=(5, 4), coat=raw('lid'), skin_=raw('skin'), dark=.36)
    front += facing(watcher.lean(-9).turn(32), (.28, 0, 1)).at(*look)
    front += box((-.62, 0), (0, 14), (-8., -2.3)) + box((-2.3, 0), (-4, 16), (-19.7, -7.9))
    # in there: more of it, and the light it lives by
    hall = meat('farm_meat_tunnel_01', .80, 6).at(x=-1.2, z=4.4, y=-.1)
    hall += meat('farm_meat_tunnel_02', .92, -8).at(x=-2.6, z=6.6, y=-.1)
    hall += meat('farm_floor_meat', .40, 30).at(x=-2.0, z=2.4, y=-.05) + meat('farm_floor_meat', .34, -70).at(x=-.7, z=2.0, y=-.05)
    hall += meat('farm_skirt_meat_model_02', .74, 25).tint(.62, .5, .55).at(x=-3.5, z=9.6, y=-.3) + meat('farm_skirt_meat_model_03', .80, -60).tint(.62, .5, .55).at(x=-.6, z=10.4, y=-.3)
    hall += box((-2.6, 0), (0, 6.2), (10.6, 10.8))
    light = Light(night((.80, .55, .56), (1.45, .40, .27), (.78, .56, .60), (.80, .46, .46)),
                  [Lamp((-1.7, 1.3, 3.4), (15., 5.2, 2.0), 2.8, .5), Lamp((look[0] - .55, look[1] - .1, look[2] - 1.0), (5.4, 2.6, .8), 1.9, .2)], ground=(.17, .07, .06))
    return Gate(front, hall, light, halos=[((-1.7, 1.5, 3.6), 2.5, (1., .36, .13, .30)), ((-1.7, 1.2, 3.55), 1.1, (1., .62, .26, .34)),
                                           ((look[0] - .4, look[1] - .05, look[2] - .6), 1.5, (1., .52, .15, .17))],
                pools=[((-1.7, .05, 1.6), 2.6, (1., .36, .13, .22))])


GATES = {'dd2_city': city, 'dd2_farm': farm, 'dd2_forest': forest, 'dd2_coast': coast, 'darkestdungeon_1': church, 'darkestdungeon_2': church,
         'darkestdungeon_3': gullet}


# ---- light and shadow on the ground, and the fire ----

def ground_shade(things, rect, step=20):
    """A soft dark where the gate keeps the sky from the ground: a picture (black, how dark) for the rectangle."""
    x0, z0, x1, z1 = rect
    w, h = (int(np.ceil((b - a) * step / 64) * 64) for a, b in ((x0, x1), (z0, z1)))
    rays = soft.Rays(np.concatenate([m.points[m.faces].reshape(-1, 9) for t in things for m in t.meshes]))
    x, z = np.meshgrid(x0 + (np.arange(w) + .5) / w * (x1 - x0), z1 - (np.arange(h) + .5) / h * (z1 - z0))
    p = np.stack([x.ravel(), np.full(x.size, .03), z.ravel()], 1).astype(np.float32)
    n = np.tile(np.array([[0, 1, 0]], np.float32), (len(p), 1))
    far = rays.reach(np.repeat(p, 64, 0), fresh.around(n, 64).reshape(-1, 3), far=4.5)
    dark = 1 - (np.clip(far / 4.5, 0, 1) ** .8).reshape(-1, 64).mean(1).reshape(h, w)
    dark = ndimage.gaussian_filter(dark, 1.5)
    edge = np.minimum(np.minimum(np.arange(w), np.arange(w)[::-1])[None], np.minimum(np.arange(h), np.arange(h)[::-1])[:, None]) / (step * 1.2)
    return np.dstack([np.zeros((h, w, 3), np.uint8), (np.clip(dark * 1.15, 0, 1) * np.clip(edge, 0, 1) * 255).astype(np.uint8)])


def film(packs, place='dd2_city', image='paint-02185d84c39c7d4f.dd3t', loop=2, cells=16, frames=64):
    """One loop of a fire film of the places (64 drawings), as a small sheet of its own."""
    whole = picture(Pack(f'{packs}/{place}').read(image))
    size = whole.shape[0] // cells
    out = np.zeros((8 * size, 8 * size, 4), np.uint8)
    for i in range(frames):
        k = loop * frames + i
        r, c = divmod(k, cells)
        a, b = divmod(i, 8)
        out[a * size:(a + 1) * size, b * size:(b + 1) * size] = whole[r * size:(r + 1) * size, c * size:(c + 1) * size]
    return out


def fire_card(at, tall):
    """Two leaves of a flame, one a little behind the other and out of step."""
    x, y, z = at
    points, uv, faces = [], [], []
    for k, (wide, high, dx, dz, start, flip) in enumerate(((.80, 1., .02, 0., 7, False), (.95, .88, -.06, -.05, 38, True))):
        w, h = wide * tall / 2, high * tall
        points += [(x + dx - w, y, z + dz), (x + dx + w, y, z + dz), (x + dx + w, y + h, z + dz), (x + dx - w, y + h, z + dz)]
        a, b = (start + .999, start + .001) if flip else (start + .001, start + .999)
        uv += [(a, .999), (b, .999), (b, .001), (a, .001)]
        faces += [(4 * k, 4 * k + 1, 4 * k + 2), (4 * k, 4 * k + 2, 4 * k + 3)]
    return np.array(points, np.float32), np.array(uv, np.float32), np.array(faces, np.int32)


def build(packs, folder, region):
    gate = GATES[region]()
    whole = gate.front + gate.hall
    other = whole.by(MIRROR)
    inside = sum(len(m.faces) for m in gate.front.meshes)
    baked = fresh.bake(whole, EYES, gate.light, others=[other], blocks=[other])
    out = fresh.Glb(folder, region)
    page = out.picture(fresh.paint_file(baked['picture']))
    p, uv, f, mesh = baked['points'], baked['uv'], baked['faces'], baked['mesh']
    hall = mesh >= len(gate.front.meshes)
    clear = np.array([m.paint.cut for m in whole.meshes])[mesh]
    print(f'  {len(f)} triangles, {hall.sum()} of them in the hall ({inside} in front), {clear.sum()} see-through')

    def part(name, mine, blend=False):
        if not mine.any():
            return
        used, back = np.unique(f[mine], return_inverse=True)
        t = back.reshape(-1, 3)
        q = p[used]
        out.add(name, np.concatenate([q, q * [-1, 1, 1]]), np.concatenate([uv[used], uv[used]]),
                np.concatenate([t, t[:, ::-1] + len(q)]), page, blend=blend, both=blend)
    part('Painted.Baked.0', ~hall & ~clear)
    part('Painted.Hearth.34', hall & ~clear)
    part('Painted.Hearth.34.cut.1', hall & clear, True)
    part('Painted.Baked.0.cut.2', ~hall & clear, True)
    shade = ground_shade([whole, other], gate.shade)
    x0, z0, x1, z1 = gate.shade
    out.add('Painted.Shade', [(x0, .03, z0), (x1, .03, z0), (x1, .03, z1), (x0, .03, z1)], [(0, 1), (1, 1), (1, 0), (0, 0)],
            [(0, 2, 1), (0, 3, 2)], out.picture(fresh.paint_file(shade)), (1, 1, 1, .8), True, True)
    sides = (1, -1)
    if gate.fires:
        sheet = out.picture(fresh.paint_file(film(packs)))
        for n, (at, tall) in enumerate(gate.fires):
            for side in sides:
                a, b, c = fire_card((at[0] * side, *at[1:]), tall)
                out.add(f'Painted.Fire.{n * 2 + (side < 0)}.8.8.64.30', a, b, c, sheet, (1.36, 1.36, 1.36, 1.), True, True)
    for at, radius, colour in gate.halos:
        for side in sides:
            out.add('Painted.Halo', *fresh.halo((at[0] * side, *at[1:]), radius), None, colour, True, True)
    for at, radius, colour in gate.pools:
        for side in sides:
            out.add('Painted.Pool', *fresh.halo((at[0] * side, *at[1:]), radius, around_=36, flat=True), None, colour, True, True)
    out.write()
    return out


# ---- the signpost before the gate ----

SIGN, BOARD, STEP, TILTS = (-4.4, 0., 1.), (3.42, .84), .68, (1.6, -2.1, 1.1, -1.3)       # as Core's PaintedGates has them


def rolled(thing, degrees):
    """Turned like the hand of a clock that runs backwards, seen from the viewer."""
    a = np.radians(degrees)
    return thing.by(np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]], np.float32))


def boards():
    """Four boards of DD2's signposts that nothing is written on, each 2.05 wide and .56 high about the point it hangs from."""
    made = []
    for name, number, roll, turned in (('signpost_03', 0, 0., True), ('signpost_03', 1, 1.5, False), ('signpost_02', 0, -15.5, False),
                                       ('signpost_03', 3, 2., False)):
        board = take('farm', name).islands(1)[number]
        if turned:
            board = board.by(MIRROR)
        low, high = board.box
        board = rolled(board.at(*(-(low + high) / 2)), roll)
        low, high = board.box
        board = board.at(*(-(low + high) / 2)).size(2.05 / (high[0] - low[0]), .58 / (high[1] - low[1]), .2 / (high[2] - low[2]))
        made.append(board.at(z=-.04))
    return made


def post(region):
    """What the boards hang from, and what grows or lies at its foot."""
    if region.startswith('darkestdungeon'):
        pole = middle(take('mountain', 'mountain_cultist_icon_01')).size(.79).at(z=.1)
        for kind, size, x, z in ((2, 1.05, -.30, -.12), (5, .9, .26, -.2), (8, .95, .02, -.34)):
            pole += middle(take('common', f'altar_candle_{kind:02d}')).size(size).turn(40 * kind).at(x=x, z=z)
        return pole
    kind = {'dd2_farm': 'signpost_meat_02', 'dd2_forest': 'signpost_03'}.get(region, 'signpost_01')
    whole = take('farm', kind)
    low, high = whole.box
    whole = whole.at(y=-low[1]).size(4.6 / (high[1] - low[1]))
    keep = [i for i in whole.islands(1) if i.box[0][1] < .3 or 'meat' in i.meshes[0].name or i.box[0][1] > 3.78 and i.box[1][1] < 4]
    if region == 'dd2_farm':
        keep = [i for i in whole.islands(1) if i.box[0][1] < 1.]
    pole = Thing([m for i in keep for m in i.meshes])
    low, high = pole.box
    at = [m.points[m.points[:, 1] > 2.] for m in pole.meshes]
    pole = pole.at(x=-np.concatenate(at)[:, 0].mean(), z=.1 - np.concatenate(at)[:, 2].mean())
    if region == 'dd2_city':
        heap = take('city', 'city_rubble_02')
        heap = heap.cut((0, 1, 0), heap.box[0][1] + .62 * (heap.box[1][0] - heap.box[0][0]) / 3)[0]
        return pole + middle(heap).size(.62, .8, .62).at(z=-.12, y=-.04)
    if region == 'dd2_forest':
        return pole + middle(take('forest', 'forest_skull_pile_07')).size(.3).at(x=-.36, z=-.1, y=-.04)
    if region == 'dd2_coast':
        rock = middle(take('coast', 'coast_rock_01'))
        return pole + rock.size(1.35 / (rock.box[1][0] - rock.box[0][0])).at(z=-.1, y=-.05)
    return pole


def sign(folder, region):
    gate = GATES[region]()
    walls = gate.front + gate.hall
    pole = post(region).at(*SIGN)
    hung = [rolled(b, TILTS[i]).at(SIGN[0], BOARD[0] - STEP * i, BOARD[1]) for i, b in enumerate(boards())]
    for name, things, blocks in (('post', [pole], [walls]), ('board', hung, [walls, pole])):
        whole = Thing([m for t in things for m in t.meshes])
        baked = fresh.bake(whole, EYES, gate.light, page=512, detail=1.9, blocks=blocks)
        out = fresh.Glb(folder, f'{region}-{name}')
        page = out.picture(fresh.paint_file(baked['picture']))
        first = 0
        for i, thing in enumerate(things):
            mine = (baked['mesh'] >= first) & (baked['mesh'] < first + len(thing.meshes))
            first += len(thing.meshes)
            used, back = np.unique(baked['faces'][mine], return_inverse=True)
            p = baked['points'][used] - np.array(SIGN if name == 'post' else (SIGN[0], BOARD[0] - STEP * i, BOARD[1]), np.float32)
            if name == 'board':         # the mod hangs it at its own angle
                a = np.radians(-TILTS[i])
                p = p @ np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]], np.float32).T
            out.add('Painted.Baked.0', p, baked['uv'][used], back.reshape(-1, 3), page)
        out.write()


if __name__ == '__main__':
    packs, folder = sys.argv[1:3]
    for region in [r for r in sys.argv[3:] if r != 'signs'] or GATES:
        print(region)
        if 'signs' not in sys.argv:
            build(packs, folder, region)
        sign(folder, region)
