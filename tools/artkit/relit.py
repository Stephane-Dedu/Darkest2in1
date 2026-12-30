"""DD1's hard light on a place that is finished: the older halls and rooms, of which only their packs are left.

Its shapes, its design and DD2's paint stay as they are. Every dot of its pages is found in the room again, and what falls on it now is reckoned anew: lanterns with real shadows,
little else, and brush strokes of plain black where little falls (harsh.py). Pieces of our own (sculpt.py) can stand in it.

    from relit import Hall, Relit
    place = Relit(packs, 'dd2_coast', 'hall-pier.gltf', Hall(...), Light(...), lamps='halos', thing=...)
    place.shot(x, scale)                  as Place.shot, with the halos of the lanterns
"""
import cv2
import numpy as np
from scipy import ndimage

import fresh
import soft
import view
from harsh import Harsh
from place import Part, Place, _colour, _place
from stage import behind, clusters, flames
from things import Mesh, Paint, Thing


FILM = 'paint-02185d84c39c7d4f.dd3t'                # the fire of every region's places


class Seen(Place):
    """A finished place as the game shows it: with the halos round its lanterns, and small flames of ours."""
    fires, time = (), 0.

    def shot(self, x=0., scale=1., rows=720, faces=None):
        out, seen, firsts = super().shot(x, scale, rows, faces=True)
        w, h = out.shape[1], out.shape[0]
        for p in self.parts:
            if not p.clear or p.image or p.uv is None or 'Halo' not in p.name:
                continue
            c = self.factor(p)
            sheet = soft.Picture(w, h)
            sheet.draw(_place(p.points, x, scale), p.faces)
            mine = (sheet.face >= 0) & (sheet.depth < seen.depth)
            if mine.any():
                a = (p.uv[:, 0][p.faces[sheet.face[mine]]] * sheet.bary[mine]).sum(1)[:, None] * c[3]
                out[mine] = out[mine] * (1 - a) + c[:3] * a
        for k, group in enumerate(clusters(self.fires)):
            points, uv, tri = flames(group)
            sheet = soft.Picture(w, h)
            sheet.draw(_place(points, x, scale), tri)
            mine = (sheet.face >= 0) & (sheet.depth < seen.depth)
            if mine.any():
                at = (uv[tri[sheet.face[mine]]] * sheet.bary[mine][:, :, None]).sum(1)
                cell = np.floor(at[:, 0])
                inside, cell = at[:, 0] - cell, (cell + int(self.time * 30)) % 64 + k % 4 * 64
                c = soft.sample(self.paint(FILM), (cell % 16 + inside) / 16, 1 - (np.floor(cell / 16) + at[:, 1]) / 16).astype(np.float32) / 255
                out[mine] = out[mine] * (1 - c[:, 3:]) + np.clip(c[:, :3] * group[0].bright, 0, 1) * c[:, 3:]
        return out

    def factor(self, part):
        own = getattr(part, 'factor', None)
        return np.array(own if own is not None else self.gltf['materials'][part.source['material']]['pbrMetallicRoughness'].get('baseColorFactor', [1, 1, 1, 1]), np.float32)


class Hall(Harsh):
    """pools: (x, y, half its width, half its height, how strong) in the hall itself, for one walks from one to the next; what is far away has the light of the sky, whose pool stands in the
    picture as in a room."""

    def __init__(self, pools, sky_pool, low=.16, near=(11., 30.), fog=None, **how):
        """fog: (where it begins, where it is thick, how thick there, how much of the light of old what is behind it keeps); without it the night is clear."""
        super().__init__(pool=sky_pool, low=low, **how)
        self.pools, self.near, self.fog = pools, near, fog

    def away(self, p):
        if not self.fog:
            return super().away(p)
        t = np.clip((p[:, 2] - self.fog[0]) / (self.fog[1] - self.fog[0]), 0, 1)
        return (t * t * (3 - 2 * t) * self.fog[3]).astype(np.float32)

    def over(self, body, lit, p, n, haze=None):
        out = super().over(body, lit, p, n)
        if self.fog:                                                              # the air itself: thicker towards the water, the colour of what stands behind
            t = np.clip((p[:, 2] - self.fog[0]) / (self.fog[1] - self.fog[0]), 0, 1)
            veil = (self.fog[2] * t ** .8 * np.clip(1.15 - p[:, 1] / 14., .35, 1.15) * np.clip(1.6 - p[:, 2] / 40., 0, 1))[:, None]
            u, v = self.dots(p)
            out = out * (1 - veil) + self.behind(u, np.minimum(v, 225.)) * veil
        return out

    def at(self, p):
        f = np.full(len(p), self.low, np.float32)
        for x, y, w, h, much in self.pools:
            d = ((p[:, 0] - x) / w) ** 2 + ((p[:, 1] - y) / h) ** 2
            f += (1 - self.low) * much * np.exp(-d ** 1.2)
        t = np.clip((p[:, 2] - self.near[0]) / (self.near[1] - self.near[0]), 0, 1)
        t = t * t * (3 - 2 * t)
        return np.minimum(f, 1.) * (1 - t) + self.fall(*self.dots(p)) * t


class _Sky:
    def __init__(self, parts):
        self.behind = parts

    def sky_at(self, row):
        return np.zeros((*np.shape(row), 3), np.float32)


def _flat(part):
    """Which way its triangles look (Place turns x round and leaves the corners' order)."""
    a, b, c = (part.points[part.faces[:, k]] for k in range(3))
    n = np.cross(c - a, b - a)
    return (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)).astype(np.float32)


class Relit(Seen):
    def __init__(self, packs, pack, file, hard, light, thing=None, eyes=(0.,), shrink=1, mist=(.28, .31, .35, .75), banks=(), halo=1., far=97., body=None, fires=(), glows=(), say=print):
        super().__init__(packs, pack, file)
        self.hard, self.body, self.say = hard, body, say
        olds = [p for p in self.parts if '.Baked.' in p.name]
        solid = [p for p in olds if not p.clear]
        corners = [p.points[p.faces].reshape(-1, 9) for p in solid]
        if thing:
            corners += [m.points[m.faces].reshape(-1, 9) for m in thing.meshes if not m.paint.cut and not m.paint.ink]
        rays = soft.Rays(np.concatenate(corners))
        heaven = self._sky(packs, pack, file, far)
        for image in dict.fromkeys(p.image for p in olds):
            self._pictures[image] = self._page(image, [p for p in olds if p.image == image], light, rays, shrink)
        sky = [p for p in self.parts if p.name.split('.')[1] in ('Firmament', 'Skyline', 'Smoke')]
        self.parts = [p for p in self.parts if p not in sky]
        self.parts.insert(0, heaven)
        for p in self.parts:
            if p.name.split('.')[1] in ('Mist', 'Shaft'):
                p.colours = np.tile(np.array([[*mist]], np.float32), (len(p.points), 1))
            if 'Halo' in p.name:
                c = self.factor(p)
                p.factor = (*c[:3], c[3] * halo)
        old = next((p for p in self.parts if p.name.split('.')[1] == 'Mist' and np.ptp(p.points[:, 2]) < .1), None) if banks else None
        for x0, x1, y0, y1, z, much in banks:                                      # more of its own banks of fog, nearer
            points = np.array([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], float)
            p = Part('Painted.Mist.near', points, np.array([(0, 1), (1, 1), (1, 0), (0, 0)], float), np.array([(0, 1, 2), (0, 2, 3)]), np.tile(np.array([[*mist[:3], mist[3] * much]], np.float32), (4, 1)),
                     old.image, old.source, True)
            at = next((k for k, q in enumerate(self.parts) if q.clear and q.points[:, 2].mean() < z), len(self.parts))
            self.parts.insert(at, p)
        self.fires = list(fires)
        for g in glows:
            points, uv, faces = g.shape()
            p = Part('Painted.Halo', points.astype(float), uv.astype(float), faces.astype(np.int64), None, None, solid[0].source, True)
            p.factor = tuple(g.colour)
            self.parts.append(p)
        if thing:
            old = Thing([Mesh(p.points.astype(np.float32), p.uv.astype(np.float32), None, p.faces[:, ::-1].astype(np.int32), Paint(None), 'old') for p in solid])
            made = fresh.bake(thing, eyes, light, page=4096 // shrink, detail=1.5 / shrink, blocks=[old], say=say, harsh=hard)
            made = fresh.rimmed(made)
            picture = made['picture']
            self._pictures['own'] = picture if picture.shape[2] == 4 else np.dstack([picture, np.full(picture.shape[:2], 255, np.uint8)])
            self.parts.insert(1, Part('Painted.Baked.own', made['points'].astype(float), made['uv'].astype(float), made['faces'].astype(np.int64), None, 'own', solid[0].source))

    def _sky(self, packs, pack, file, z, k=1.5):
        hard = self.hard
        far = behind(packs, f'{pack}/{file[:-5]}')
        x0, x1 = -1100, 3000
        card, _ = hard.backdrop(_Sky(far), k, (x0, -60, x1, 700))
        self._pictures['sky'] = np.dstack([(fresh.shown(card) * 255 + .5).clip(0, 255).astype(np.uint8), np.full(card.shape[:2], 255, np.uint8)])
        x, y = (np.array([x0, x1]) - 960) / 2300 * (z + 23), 4.5 - (np.array([700, -60]) - 230) / 2300 * (z + 23)
        points = np.array([(x[0], y[0], z), (x[1], y[0], z), (x[1], y[1], z), (x[0], y[1], z)], float)
        source = dict(self.parts[0].source)
        return Part('Painted.Firmament', points, np.array([(0, 1), (1, 1), (1, 0), (0, 0)], float), np.array([(0, 1, 2), (0, 2, 3)]), None, 'sky', source)

    def _page(self, image, parts, light, rays, shrink):
        """One of its pages under the new light."""
        old = self.paint(image)
        if shrink > 1:
            old = cv2.resize(old, None, fx=1 / shrink, fy=1 / shrink, interpolation=cv2.INTER_AREA)
        h, w = old.shape[:2]
        count = np.cumsum([0] + [len(p.points) for p in parts])
        points = np.concatenate([p.points for p in parts]).astype(np.float32)
        uv = np.concatenate([p.uv for p in parts])
        faces = np.concatenate([p.faces + c for p, c in zip(parts, count)])
        normal = np.concatenate([_flat(p) for p in parts])
        of = np.concatenate([np.full(len(p.faces), i) for i, p in enumerate(parts)])
        table = soft.Picture(w, h)
        table.draw(np.column_stack([uv[:, 0] * w, uv[:, 1] * h, np.zeros(len(uv)), np.ones(len(uv))]), faces)
        there = np.flatnonzero(table.face.reshape(-1) >= 0)
        face, share = table.face.reshape(-1)[there], table.bary.reshape(-1, 3)[there]
        out = np.zeros((h * w, 3), np.float32)
        island = fresh.charts(uv, faces, points)
        step = 1 << 22
        order = np.argsort(island[face], kind='stable')                                                 # an island is not parted if it can be helped
        for a in range(0, len(there), step):
            mine = order[a:a + step]
            f, b = face[mine], share[mine][:, :, None]
            p, n = (points[faces[f]] * b).sum(1), normal[f]
            lit = fresh._lit(light, rays, there[mine], island[f], of[f], p, n, w, [0.] * len(parts), [0.] * len(parts))
            body = fresh.linear(old.reshape(-1, 4)[there[mine], :3] / 255.)
            if self.body:
                body = self.body(body, p, n)
            out[there[mine]] = fresh.shown(self.hard.over(body, lit, p, n))
        held = np.zeros(h * w, bool)
        held[there] = True
        where = ndimage.distance_transform_edt(~held.reshape(h, w), return_distances=False, return_indices=True)
        out = out.reshape(h, w, 3)[where[0], where[1]]
        self.say(f'  {image}: {w} x {h}, {len(there) / w / h:.0%} of it')
        return np.dstack([(out * 255 + .5).clip(0, 255).astype(np.uint8), old[..., 3]])
