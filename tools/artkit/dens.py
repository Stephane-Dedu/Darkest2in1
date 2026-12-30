"""What the later places of DD2's four regions (lairs.py, rooms.py) are put together with.

The air of a region is that of its older places, and so are its sky and its far drawings: they are read out of the finished pack
(DD3_PACKS), and one page of paint goes on serving them all."""
import functools
import os

import numpy as np

import fresh
import sculpt
import soft
import things
import view
from cathedral import Scene
from fresh import Lamp, Light
from gates import hang, middle, night, parted
from stage import Fire, Glow, Ground, Haze, Shaft, Stage, behind
from things import Thing, take

PACKS = os.environ.get('DD3_PACKS', '/home/user/art/packs')
FILM = 'paint-02185d84c39c7d4f.dd3t'                # the fire of every region's places
FLAME = (9.5, 4.0, 1.15)


class Air:
    """What the places of one region have in common."""

    def __init__(self, like, haze, sky, light, rim, ground, clouds=None, mist=99.):
        self.like, self.haze, self.sky, self.light, self.rim, self.ground, self.mist = like, haze, sky, light, rim, ground, mist


AIRS = {
    'city': Air('dd2_city/room-court', Haze((.60, .235, .052), 7., 62., .96, low=.10, high=2.4, power=.85),
                [(0, (.455, .173, .054)), (.35, (.541, .213, .056)), (.65, (.611, .248, .056)), (1, (.637, .261, .055)), (1.7, (.49, .195, .052)), (3.2, (.30, .12, .045))],
                night((.62, .50, .50), (1.55, .66, .26), (.70, .62, .64), (.98, .62, .44)), ((1.0, .42, .14), (.95, .2, .3)), (.20, .13, .09), mist=12.),
    'farm': Air('dd2_farm/room-feast', Haze((.585, .392, .080), 7., 60., .96, low=.10, high=2.4, power=.85),
                [(0, (.346, .227, .05)), (.35, (.464, .311, .068)), (.65, (.573, .387, .082)), (1, (.63, .428, .089)), (1.7, (.45, .305, .064)), (3.2, (.28, .185, .045))],
                night((.68, .54, .34), (1.45, .92, .34), (.74, .62, .47), (.94, .68, .40)), ((.95, .62, .22), (.95, .2, .3)), (.20, .14, .08), mist=10.),
    'forest': Air('dd2_forest/room-hollow', Haze((.196, .412, .424), 6., 46., .97, low=.16, high=2.6, power=.8),
                  [(0, (.175, .385, .402)), (.35, (.192, .412, .426)), (.65, (.199, .418, .429)), (1, (.2, .42, .432)), (1.7, (.155, .334, .346)), (3.2, (.09, .2, .21))],
                  night((.36, .52, .58), (.62, 1.05, 1.12), (.46, .58, .62), (.52, .74, .80)), ((.34, .86, .95), (.95, .25, .3)), (.10, .14, .14), mist=10.),
    'coast': Air('dd2_coast/room-stones', Haze((.318, .448, .497), 8., 74., .95, low=.10, high=2.2, power=.85),
                 [(0, (.237, .331, .367)), (.35, (.302, .409, .449)), (.65, (.331, .458, .504)), (1, (.343, .481, .532)), (1.7, (.25, .367, .412)), (3.2, (.15, .235, .27))],
                 night((.42, .50, .60), (.80, 1.04, 1.24), (.52, .59, .68), (.60, .74, .88)), ((.55, .82, 1.0), (.95, .25, .3)), (.12, .13, .14), mist=14.),
}


class Den(Scene):
    """What gathers in a place of one of the regions."""

    def __init__(self, air, seed, ruin=0.):
        super().__init__(seed, ruin)
        self.air, self.region = AIRS[air], air

    def put(self, name, x=0., z=0., size=1., yaw=0., y=0., lean=0., front=0., tint=None, where=None, tall=None, sunk=0., mirror=False):
        """A model of the region's (or 'common:name', 'own:name') by the middle of its foot. mirror: seen in a mirror, as most of them are painted on one side only."""
        where, name = name.split(':') if ':' in name else (where or self.region, name)
        t = middle(model(where, name)).size(-size if mirror else size, size, size).turn(yaw)
        if tall:
            t = t.size(1, tall, 1)
        if lean or front:
            t = t.lean(lean, front)
        if tint is not None:
            t = t.tint(*tint) if isinstance(tint, tuple) else t.tint(tint)
        return self.add(self.kindled(t.at(x=x, y=y - sunk, z=z)))

    def hang(self, name, x, top, z, size=1., yaw=0., tint=None, where=None, lean=0.):
        where, name = name.split(':') if ':' in name else (where or self.region, name)
        t = model(where, name).turn(yaw)
        if tint is not None:
            t = t.tint(*tint) if isinstance(tint, tuple) else t.tint(tint)
        return self.add(self.kindled(hang(t.lean(lean), x, top, z, size)))

    def kindled(self, t, tall=.30, light=.62):
        """Flames where a piece of our own has them, and one light for those that burn together."""
        t, flames = sculpt.kindled(t)
        for m in t.meshes:                                                         # of the ink round a piece only what shows from here: the rest would hide the piece
            if m.paint.ink:
                m.faces = m.faces[np.any([view.shows(m, x) for x in (-1.3, 0., 1.3)], 0)]
        for q in flames:
            self.fires.append(Fire((q[0], q[1] - .03, q[2] - .05), tall * self.any(.85, 1.15), 1.5))
        while flames:
            near = [q for q in flames if np.linalg.norm(q - flames[0]) < 1.5]
            flames = [q for q in flames if np.linalg.norm(q - flames[0]) >= 1.5]
            mid, much = np.mean(near, 0), light * min(1.3, .55 + .11 * len(near))
            self.lamps.append(Lamp((mid[0], mid[1] + .30, mid[2] - .45), tuple(c * much for c in (9., 4.2, 1.3)), 2.4, .4))
            self.glows += [Glow((mid[0], mid[1] + .12, mid[2] - .40), 1.25 + .10 * len(near), (1., .50, .14, .17)), Glow((mid[0], mid[1] + .05, mid[2] - .42), .5 + .05 * len(near), (1., .74, .34, .18))]
        return t

    def rope(self, a, b, sag=.5, thick=1., tint=None):
        """A rope from a to b, hanging through by sag, of as many lengths of the Shroud's as it takes."""
        a, b = np.array(a, float), np.array(b, float)
        t = np.linspace(0, 1, 49)[:, None]
        line = a * (1 - t) + b * t
        line[:, 1] -= sag * 4 * (t * (1 - t))[:, 0]
        way = np.concatenate([[0.], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
        piece = middle(model('coast', 'coast_rope_03'))
        low, high = piece.box
        n = max(1, round(way[-1] / (high[1] - low[1]) / thick))
        ahead = np.gradient(line, axis=0)
        ahead /= np.linalg.norm(ahead, axis=1, keepdims=True)
        side = np.cross(ahead, [0., 0., 1.])
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        for k in range(n):
            def along(p):
                at = (k + (p[:, 1] - low[1]) / (high[1] - low[1])) / n * way[-1]
                bent = lambda v: np.stack([np.interp(at, way, v[:, c]) for c in range(3)], 1)
                return bent(line) + bent(side) * p[:, :1] * thick + np.cross(bent(side), bent(ahead)) * p[:, 2:] * thick
            t = Thing([things.Mesh(along(m.points), m.uv, None, m.faces, m.paint, m.name) for m in piece.meshes])
            self.add(t.tint(tint) if tint else t)

    def fire(self, x, y, z, tall, light=1., reach=2.4, colour=FLAME, halo=1., bright=1.36, lamp=True):
        """A flame with its light in the air and on what stands about."""
        self.fires.append(Fire((x, y, z), tall, bright))
        if lamp:
            self.lamps.append(Lamp((x, y + tall * .45, z - .25), tuple(c * light for c in colour), reach, .16 + .10 * tall))
        self.glows += [Glow((x, y + tall * .42, z - .45), tall * 1.55 * halo, (1., .36, .07, .24)), Glow((x, y + tall * .34, z - .48), tall * .72 * halo, (1., .62, .18, .30))]

    def lit(self, thing, above=.72, apart=.28, light=.6):
        """Flames on the candles a model brings with it: on each of its highest points."""
        low, high = thing.box
        p = np.concatenate([m.points for m in thing.meshes])
        p = p[p[:, 1] > low[1] + (high[1] - low[1]) * above]
        tops = []
        for q in p[np.argsort(-p[:, 1])]:
            if all(abs(q[0] - t[0]) > apart for t in tops):
                tops.append(q)
        tops = [t for t in tops if not any(abs(t[0] - o[0]) < apart * 1.6 and o[1] > t[1] + .25 for o in tops)]
        for q in tops:
            self.fires.append(Fire((q[0], q[1] - .06, q[2] - .05), .30 * self.any(.85, 1.15), 1.5))
        mid = np.mean(tops, 0)
        self.lamps.append(Lamp((mid[0], mid[1] + .3, mid[2] - .5), tuple(c * light for c in (9., 4.2, 1.3)), 2.6, .5))
        self.glows.append(Glow((mid[0], mid[1] + .1, mid[2] - .4), (high[0] - low[0]) * .6, (1., .5, .14, .16)))
        return thing

    def lantern(self, x, y, z, size=1.35, light=1., reach=2.0, name='common:common_prop_lamp_01'):
        """A lantern by its upper end."""
        t = self.hang(name, x, y, z, size)
        low, high = t.box
        at = ((low[0] + high[0]) / 2, low[1] + (high[1] - low[1]) * .28, z - .22)
        self.lamps.append(Lamp((at[0], at[1], at[2] - .1), tuple(c * light for c in (6.2, 3.0, .95)), reach, .16))
        self.glows += [Glow((at[0], at[1], at[2] - .1), 1.75 * size / 1.35, (1., .50, .14, .20)), Glow((at[0], at[1], at[2] - .12), .62 * size / 1.35, (1., .78, .36, .40))]

    def shine(self, x, y, z, colour, light=1., reach=3., size=.5, halo=2.4, strength=.24):
        """A light without a flame: what glows by itself."""
        self.lamps.append(Lamp((x, y, z), tuple(c * light for c in colour), reach, size))
        most = max(colour)
        self.glows.append(Glow((x, y, z - .1), halo, (*(min(1., c / most) for c in colour), strength)))

    def pool(self, x, z, radius, colour=(1., .48, .16), strength=.18):
        self.glows.append(Glow((x, .035, z), radius, (*colour, strength), flat=True))

    def place(self, floor, role='any', haze=None, light=None, lens=.55, sky=None, **how):
        """sky: the colours behind a place that has walls all round; without it the region's own sky, with all that stands in it."""
        air = self.air
        rim = how.pop('rim', air.rim)
        s = Stage(self.thing, Light(light or air.light, self.lamps, ground=air.ground, lens=lens), haze or air.haze, sky or air.sky, floor, role=role, glows=self.glows, fires=self.fires,
                  shafts=self.shafts, rim=rim, **how)
        far = scenery(air.like, air.mist)
        s.behind, s.film, s.whole = [] if sky else far, FILM, far[0].whole
        s.detail = 1.9
        return s


@functools.lru_cache(None)
def scenery(like, mist):
    return behind(PACKS, like, mist=mist)


def _holes(mesh):
    """How much of a mesh its paint leaves out, by area."""
    t, uv, (s, ty, ox, oy) = fresh.texture(mesh.paint), mesh.uv[mesh.faces], mesh.paint.tiling
    a, b, c = (mesh.points[mesh.faces[:, k]] for k in range(3))
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1)
    out = 0.
    for k in np.random.default_rng(1).dirichlet((1, 1, 1), 12):
        at = (uv * k[None, :, None]).sum(1)
        out += ((soft.sample(t, at[:, 0] * s + ox, at[:, 1] * ty + oy)[:, 3] < 110) * area).sum()
    return out / max(area.sum() * 12, 1e-9)


@functools.lru_cache(None)
def model(where, name):
    """A prefab; what DD2 calls see-through for the sake of a few leaves is solid but for these, and what has holes in its paint without being called so is see-through.
    'own': a piece of our own (sculpt.py)."""
    if where == 'own':
        return sculpt.piece(name)
    t = take(where, name)
    for m in t.meshes:
        if not m.paint.cut and _holes(m) > .02:
            m.paint = things.Paint(m.paint.reader, m.paint.tint, m.paint.tiling, True, m.paint.glow)
    t = parted(t) if any(m.paint.cut for m in t.meshes) else t
    if where == 'coast':        # its barnacles are white as chalk, whatever they grow on
        shells = lambda m: m.name.startswith(('barnacle', 'polySurface')) or m.paint.cut and m.name.startswith('coast_post')
        t = Thing([m for m in t.meshes if not shells(m)]) + Thing([m for m in t.meshes if shells(m)]).tint(.50, .54, .55)
    return t
