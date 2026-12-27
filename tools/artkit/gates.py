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


GATES = {'dd2_city': city}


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
    print(f'  {len(f)} triangles, {hall.sum()} of them in the hall ({inside} in front)')
    for name, mine in (('Painted.Baked.0', ~hall), ('Painted.Hearth.34', hall)):
        used, back = np.unique(f[mine], return_inverse=True)
        t = back.reshape(-1, 3)
        q = p[used]
        out.add(name, np.concatenate([q, q * [-1, 1, 1]]), np.concatenate([uv[used], uv[used]]),
                np.concatenate([t, t[:, ::-1] + len(q)]), page)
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


if __name__ == '__main__':
    packs, folder = sys.argv[1:3]
    for region in sys.argv[3:] or GATES:
        print(region)
        build(packs, folder, region)
