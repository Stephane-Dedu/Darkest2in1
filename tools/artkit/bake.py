"""Turns the objects of props.py into the files the mod reads: one atlas each, with the light left open.

The mod lights an object itself, on the spot where it stands. So a file holds the paint, and beside it how much of
the sky, of a lamp on the left and of a lamp on the right reaches every point (shadows of the object on itself
included), and how much it shines by itself.

  python bake.py out-folder [id… | missing | index]
"""
import json
import os
import struct
import sys
import types
import zlib

import cv2
import numpy as np
import xatlas
from scipy import ndimage

import again
import crafted
import fresh
import props
import soft
import things
import view

DENSITY = 210            # picture points for one unit of the place: the road shows 100 of 1920, a close-up of a hero at work 170 to 200
LIGHT = 62               # and of light, which is soft
LARGEST = 2048           # the mod takes no longer side
EYES = (-11.5, -6., 0., 6., 11.5)
LEFT = np.array([-.80, .42, -.43])      # toward the lamp on the left
RIGHT = LEFT * [-1, 1, 1]


HEAD = struct.Struct('<4s11i10f')


def seen(thing):
    """The triangles that some seat in the picture can see (what stands behind cut-out paint counts as seen)."""
    keep = [np.zeros(len(m.faces), bool) for m in thing.meshes]
    for x in EYES:
        for with_cut in (False, True):
            picture = soft.Picture(1500, 1500)
            firsts = []
            for m in thing.meshes:
                if m.paint.cut and not with_cut:
                    firsts.append(None)
                    continue
                v = view.project(m.points, x=x, scale=2)
                v[:, 0] += 750 + x * 200
                v[:, 1] += 1400 - 900
                # a face that looks away is not drawn by the game either, so it hides nothing: a lid's outside lies on its inside
                firsts.append(picture.draw(v, m.faces if m.paint.cut else np.where(view.shows(m, x)[:, None], m.faces, 0)))
            shown = np.unique(picture.face)
            for k, (first, m) in enumerate(zip(firsts, thing.meshes)):
                if first is not None:
                    mine = shown[(shown >= first) & (shown < first + len(m.faces))] - first
                    keep[k][mine] = True
    for k, m in enumerate(thing.meshes):
        corner = m.points[m.faces]
        flat = np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0])
        middle = corner.mean(1)
        facing = np.zeros(len(m.faces), bool)
        for x in EYES:
            facing |= ((view.EYE + [x, 0, 0] - middle) * flat).sum(1) > 0
        keep[k] &= facing | m.paint.cut
        # small neighbours of what is seen, so that no pinhole opens where one was missed
        points = np.unique(m.faces[keep[k]])
        touch = np.isin(m.faces, points).all(1) & facing
        keep[k] |= touch
    return keep


# ---- what moves by itself (the altar's arms, eyes, lids and candle flames: `thing.limbs`) ----

ARM, EYE, UPPER, LOWER, FLAME = 1, 2, 3, 4, 5


def _limb_of(name, limbs):
    """The number of the limb a part belongs to, from 1, or 0: "arm3 cup" is part of "arm3"."""
    for k, limb in enumerate(limbs):
        if name == limb['name'] or name.startswith(limb['name'] + ' '):
            return k + 1
    return 0


def _turned(points, at, yaw=0., pitch=0.):
    """Points of an eye or a lid when it has turned: to the viewer's right, and up (degrees)."""
    a, b = np.radians(yaw), np.radians(pitch)
    p = points - at
    p = p @ np.array([[1, 0, 0], [0, np.cos(b), np.sin(b)], [0, -np.sin(b), np.cos(b)]])
    p = p @ np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    return (p + at).astype(np.float32)


def poses(thing, limbs):
    """How else it may look: its eyes turned all ways, their lids shut and wide open."""
    for yaw, pitch, open_ in ((-34, 0, 1.), (34, 0, 1.), (0, 20, 1.4), (0, -20, 1.4), (0, 0, 0.), (0, 0, .5)):
        out = []
        for m in thing.meshes:
            k = _limb_of(m.name, limbs)
            limb = limbs[k - 1] if k else None
            p = m.points
            if limb and limb['kind'] == EYE:
                p = _turned(p, limb['at'], yaw, pitch)
            elif limb and limb['kind'] in (UPPER, LOWER):
                p = _turned(p, limb['at'], 0, (open_ - 1) * (limb['size'] + 2) * (1 if limb['kind'] == UPPER else -1))
            new = things.Mesh.__new__(things.Mesh)
            new.__dict__.update(m.__dict__)
            new.points = p
            out.append(new)
        yield things.Thing(out)


def reach(points, limb):
    """How far along its arm each point is, 0 to 1."""
    if limb['kind'] != ARM:
        return np.ones(len(points))
    path = limb['path']
    near = (((points[:, None] - path[None, :, :3]) ** 2).sum(2)).argmin(1)
    # between the nearest point of the line and its neighbours
    a, b = path[np.maximum(near - 1, 0)], path[np.minimum(near + 1, len(path) - 1)]
    way = b[:, :3] - a[:, :3]
    t = np.clip(((points - a[:, :3]) * way).sum(1) / np.maximum((way ** 2).sum(1), 1e-9), 0, 1)
    return a[:, 3] + (b[:, 3] - a[:, 3]) * t


def rays_for(thing):
    corners = np.concatenate([m.points[m.faces].reshape(-1, 9) for m in thing.meshes if not m.paint.ink])
    return soft.Rays(corners)


def around(n, count, seed=3):
    """Directions spread over the half sphere about each normal, more of them near it."""
    r = np.random.default_rng(seed)
    u, v = (np.arange(count) + .5) / count, (np.arange(count) * .61803399) % 1
    a = 2 * np.pi * (v[None] + r.random((len(n), 1)))
    s = np.sqrt(u)[None]
    side = np.where(np.abs(n[:, :1]) < .7, [[1., 0, 0]], [[0, 1., 0]])
    t = np.cross(n, side)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    b = np.cross(n, t)
    return (t[:, None] * (np.cos(a) * s)[..., None] + b[:, None] * (np.sin(a) * s)[..., None]
            + n[:, None] * np.sqrt(1 - u)[None, :, None]).astype(np.float32)


def light(rays, p, n, sky=40, lamp=8):
    """(sky, left lamp, right lamp) that reach points of a surface."""
    n = np.where(np.isfinite(n).all(1, keepdims=True) & (np.abs(n).sum(1, keepdims=True) > .1), n, [[0, 1, 0]]).astype(np.float32)
    start = p + n * .012
    way = around(n, sky)
    flat = way.reshape(-1, 3)
    many = np.repeat(start, sky, 0)
    far = rays.reach(many, flat, far=3.0)
    open_ = np.clip(far / 3.0, 0, 1) ** .6
    down = flat[:, 1] < -.05                      # toward the ground: it throws back a little
    ground = np.where(down, many[:, 1] / np.maximum(-flat[:, 1], .05), 9e9)
    open_ = np.where(down & (ground < far), .42 * np.clip(ground / 1.2, .25, 1), open_)
    out = [open_.reshape(-1, sky).mean(1)]
    r = np.random.default_rng(9)
    for toward in (LEFT, RIGHT):
        d = toward + r.normal(0, .09, (len(p) * lamp, 3))
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        free = rays.reach(np.repeat(start, lamp, 0), d.astype(np.float32), far=6.0) >= 6.0
        out.append(np.clip((n * toward).sum(1) * 1.08 + .08, 0, 1) * free.reshape(-1, lamp).mean(1))
    return np.stack(out, 1).astype(np.float32)


def source(m, faces):
    """DD2's paint of these triangles as a function of u and v, in the size that fits: halved where it is far finer than what
    is wanted, drawn finer (finer.py) where it is coarser."""
    t = fresh.texture(m.paint)
    has = fresh.density(m, faces)
    has = np.median(has[has > 8]) if (has > 8).any() else DENSITY
    if has < .9 * DENSITY and not isinstance(m.paint.reader, crafted.Own):        # what we drew is as fine as we wanted it
        s, ty, ox, oy = m.paint.tiling
        h, w = t.shape[:2]
        name = getattr(m.paint.reader.read(), 'm_Name', 'paint')
        paint = types.SimpleNamespace(paint=(None, types.SimpleNamespace(name=name, path_id=m.paint.reader.path_id)))
        tiles = again.Again._doubled(types.SimpleNamespace(reader=lambda model: model.paint[1]), paint, t, (0, 0), (m.uv[faces] * [s, ty] + [ox, oy]) % 1., (w, h))
        return lambda u, v: tiles.sample(u, v) / 255
    while has > 3.2 * DENSITY and min(t.shape[:2]) >= 16:
        t, has = cv2.resize(t, (t.shape[1] // 2, t.shape[0] // 2), interpolation=cv2.INTER_AREA), has / 2
    return lambda u, v: soft.sample(t, u, v) / 255


def grow(picture, held, steps):
    """Fills the gaps between the charts with their nearest colour."""
    where = ndimage.distance_transform_edt(~held, return_distances=False, return_indices=True)
    return picture[where[0], where[1]]


def ground_shadow(thing, rays, step=24, margin=.8):
    """How much of the sky the object keeps from the ground round its foot."""
    low, high = thing.box
    x0, x1, z0, z1 = low[0] - margin, high[0] + margin, max(low[2] - margin, -2.2), high[2] + margin
    w, h = int(np.ceil((x1 - x0) * step / 8) * 8), int(np.ceil((z1 - z0) * step / 8) * 8)
    x, z = np.meshgrid(x0 + (np.arange(w) + .5) / w * (x1 - x0), z0 + (np.arange(h) + .5) / h * (z1 - z0))
    p = np.stack([x.ravel(), np.full(x.size, .02), z.ravel()], 1).astype(np.float32)
    n = np.tile(np.array([[0, 1, 0]], np.float32), (len(p), 1))
    far = rays.reach(np.repeat(p, 72, 0), around(n, 72).reshape(-1, 3), far=2.6)
    shade = 1 - (np.clip(far / 2.6, 0, 1) ** .7).reshape(-1, 72).mean(1).reshape(h, w)
    shade = ndimage.gaussian_filter(shade, 1.2)
    edge = np.minimum(np.minimum(np.arange(w), np.arange(w)[::-1])[None] / (margin * step * .8),
                      np.minimum(np.arange(h), np.arange(h)[::-1])[:, None] / (margin * step * .8)).clip(0, 1)
    return (x0, z0, x1, z1), (np.clip(shade * 1.25, 0, 1) * edge * 235).astype(np.uint8)


def bake(thing):
    limbs = getattr(thing, 'limbs', None)
    thing = thing.cut((0, 1, 0), -.06)[1]
    keep = seen(thing)
    for pose in poses(thing, limbs) if limbs else ():
        # only what turns may show another side; the arms hardly move
        for k, (m, other) in enumerate(zip(thing.meshes, seen(pose))):
            if (n := _limb_of(m.name, limbs)) and limbs[n - 1]['kind'] != ARM:
                keep[k] |= other
    blocks = rays_for(thing)
    parts = [(m, k) for m, k in zip(thing.meshes, keep) if k.any()]
    density = DENSITY
    while True:
        atlas = xatlas.Atlas()
        for m, k in parts:
            atlas.add_mesh(m.points, m.faces[k].astype(np.uint32), m.normals)
        chart, pack = xatlas.ChartOptions(), xatlas.PackOptions()
        chart.max_iterations = 2
        chart.max_cost = 4.0
        pack.padding, pack.bilinear, pack.resolution, pack.texels_per_unit = 3, True, 0, density
        atlas.generate(chart, pack)
        w, h = atlas.width, atlas.height
        if max(w, h) <= LARGEST - 4:
            break
        density *= .98 * LARGEST / max(w, h)
    w, h = (w + 3) // 4 * 4, (h + 3) // 4 * 4
    colour = np.zeros((h * 2, w * 2, 4), np.float32)
    lh, lw = (max(4, int(round(side * LIGHT / density / 4)) * 4) for side in (h, w))
    lamp = np.zeros((lh, lw, 4), np.float32)
    fine, coarse = np.zeros((h * 2, w * 2), bool), np.zeros((lh, lw), bool)
    points, uvs, solid, cut, moves = [], [], [], [], []
    first = 0
    for i, (m, k) in enumerate(parts):
        back, faces, uv = atlas[i]
        uv = uv * [atlas.width / w, atlas.height / h]
        faces = faces.astype(np.int32)
        p, n, t = m.points[back], m.normals[back], m.uv[back]
        paint = source(m, m.faces[k])
        for of, held, target in (('paint', fine, colour), ('light', coarse, lamp)):
            gh, gw = held.shape
            picture = soft.Picture(gw, gh)
            picture.draw(np.column_stack([uv[:, 0] * gw, uv[:, 1] * gh, np.zeros(len(uv)), np.ones(len(uv))]), faces)
            mine = picture.face >= 0
            spots = np.flatnonzero(mine)
            for a in range(0, len(spots), 1 << 20):         # in portions: four million of them would fill the memory
                spot = np.unravel_index(spots[a:a + (1 << 20)], mine.shape)
                f, b = faces[picture.face[spot]], picture.bary[spot][:, :, None]
                if of == 'paint':
                    at = (t[f] * b).sum(1)
                    s, ty, ox, oy = m.paint.tiling
                    c = paint(at[:, 0] * s + ox, at[:, 1] * ty + oy)
                    tint = np.array(m.paint.tint, np.float32)
                    target[spot] = np.column_stack([np.clip(c[:, :3], 0, 1) * tint, c[:, 3] if m.paint.cut else np.ones(len(c))])
                else:
                    q, r = (p[f] * b).sum(1), (n[f] * b).sum(1)
                    r /= np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-9)
                    if m.paint.cut:
                        r[r[:, 2] > 0] *= -1
                    target[spot] = np.column_stack([light(blocks, q.astype(np.float32), r.astype(np.float32)),
                                                    np.full(len(q), min(1, m.paint.glow), np.float32)])
            held |= mine
        points.append(p)
        uvs.append(uv)
        if limbs:
            n = _limb_of(m.name, limbs)
            far = reach(p, limbs[n - 1]) if n else np.zeros(len(p))
            moves.append(np.stack([np.full(len(p), n), np.round(far * 255)], 1).astype(np.uint8))
        (cut if m.paint.cut else solid).append(faces + first)
        first += len(p)
    colour, lamp = grow(colour, fine, 6), grow(lamp, coarse, 3)
    colour = colour.reshape(h, 2, w, 2, 4).mean((1, 3))
    lamp = np.stack([ndimage.gaussian_filter(lamp[:, :, c], .5) for c in range(4)], 2)
    shadow = ground_shadow(thing, blocks)
    empty = np.zeros((0, 3), np.int32)
    return dict(points=np.concatenate(points), uv=np.concatenate(uvs), solid=np.concatenate(solid) if solid else empty,
                cut=np.concatenate(cut) if cut else empty, colour=colour, lamp=lamp, shadow=shadow, box=thing.box,
                limbs=limbs, moves=np.concatenate(moves) if limbs else None)


def pack(b):
    """The file: 'DD3P', version, then sizes, then everything deflated. Version 2: some of it moves by itself."""
    colour, lamp = b['colour'], b['lamp']
    h, w = colour.shape[:2]
    has_cut = len(b['cut']) > 0
    paint = np.clip(np.round(colour[:, :, :3] * 127.5 / 2) * 2, 0, 255).astype(np.uint8)   # up to twice white, in even steps
    # each row as the difference to the one above: flat paint becomes zeros
    rows = np.vstack([paint[:1], paint[1:] - paint[:-1]])
    layers = np.clip(np.round(lamp * 255), 0, 255).astype(np.uint8)
    layers = np.vstack([layers[:1], layers[1:] - layers[:-1]])
    rect, shade = b['shadow']
    body = b''.join([
        b['points'].astype('<f4').tobytes(), np.clip(np.round(b['uv'] * 65535), 0, 65535).astype('<u2').tobytes(),
        b['solid'].astype('<i4').tobytes(), b['cut'].astype('<i4').tobytes(),
        np.moveaxis(rows, 2, 0).tobytes(), np.moveaxis(layers, 2, 0).tobytes(),
        np.clip(np.round(colour[:, :, 3] * 255), 0, 255).astype(np.uint8).tobytes() if has_cut else b'', shade.tobytes()])
    if b['limbs']:
        # for every point its limb and how far along it is; then the limbs: kind, where, how large, how much and when it sways, which eye
        body += b['moves'][:, 0].tobytes() + b['moves'][:, 1].tobytes()
        body += np.array([[limb['kind'], *limb['at'], limb['size'], limb.get('sway', 0.), limb.get('phase', 0.), limb.get('eye', 0)] for limb in b['limbs']], '<f4').tobytes()
    deflate = zlib.compressobj(9, zlib.DEFLATED, -15)
    packed = deflate.compress(body) + deflate.flush()
    low, high = b['box']
    head = HEAD.pack(b'DD3P', 2 if b['limbs'] else 1, len(b['points']), b['solid'].size, b['cut'].size, w, h, lamp.shape[1], lamp.shape[0],
                       shade.shape[1], shade.shape[0], len(body), *rect, *low, *high)
    return head + packed


def room(folder, name):
    """How far both states of an object reach from its foot: left, right, up, toward the viewer, away."""
    boxes = []
    for state in ('new', 'used'):
        with open(os.path.join(folder, f"{name.replace(':', '-')}.{state}.prop"), 'rb') as file:
            boxes.append(HEAD.unpack(file.read(HEAD.size))[-6:])
    low, high = np.min(boxes, 0), np.max(boxes, 0)
    return [round(float(v), 3) for v in (low[0], high[3], high[4], low[2], high[5])]


def main(folder, names):
    """One object after the other: DD2's bundles are too large to be open more than once."""
    os.makedirs(folder, exist_ok=True)
    total = 0
    for name in names:
        for n, state in enumerate(props.STAGE[name][0]()):
            b = bake(state)
            data = pack(b)
            total += len(data)
            open(os.path.join(folder, f"{name.replace(':', '-')}.{'used' if n else 'new'}.prop"), 'wb').write(data)
            low, high = b['box']
            print(f"{name + (' used' if n else ''):34} {len(data) // 1024:5} kB  {b['colour'].shape[1]}x{b['colour'].shape[0]}  "
                  f"{len(b['solid']) + len(b['cut']):6} triangles  {'x'.join(f'{v:.1f}' for v in high - low)}", flush=True)
    index = {name.replace(':', '-'): [kind, *room(folder, name)] for name, (_, kind) in props.STAGE.items()
             if os.path.exists(os.path.join(folder, f"{name.replace(':', '-')}.new.prop"))}
    with open(os.path.join(folder, 'props.json'), 'w') as file:
        json.dump({'version': 1, 'props': index}, file)
    print(f'{total / 1e6:.1f} MB')


if __name__ == '__main__':
    out, wanted = sys.argv[1], sys.argv[2:]
    if wanted == ['missing']:
        wanted = [n for n in props.STAGE if not os.path.exists(os.path.join(out, f"{n.replace(':', '-')}.used.prop"))]
    main(out, [] if wanted == ['index'] else wanted or list(props.STAGE))
