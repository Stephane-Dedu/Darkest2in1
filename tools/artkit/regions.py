"""The later places of DD2's four regions: the lairs of their masters (lairs.py) and more rooms (rooms.py).

  DD3_PACKS=<painted packs> python stage.py look regions.py <region>/<place> out.png [x] [scale]
  DD3_PACKS=<painted packs> python stage.py bake regions.py <packs> <out> <region> [place ...]
"""
import functools

import numpy as np

from harsh import Harsh
from lairs import LAIRS
from rooms import ROOMS

# DD1's hard light, place by place: where its pool is, how bright, how much of it is black (harsh.py; measured against DD1's paintings with measure.py)
HARD = {
    'room-archive': dict(floor='slabs', expose=1.0, ink=.27, sky=.52), 'room-sanctum': dict(floor='slabs', expose=.9, ink=.30), 'room-cistern': dict(floor='slabs', low=.22, ink=.21, expose=1.0, pool=(960, 400, 800, 400)), 'room-nave': dict(floor='slabs'), 'room-bower': dict(floor='slabs'),
    'room-larder': dict(floor='blood', pool=(960, 380, 680, 320)), 'room-den': dict(floor='pools'), 'room-well': dict(floor='pools'), 'room-field': dict(floor='pools'),
    'room-camp': dict(ink=.36, sky=.54), 'room-weave': dict(ink=.35, sky=.54), 'room-ossuary': dict(ink=.35, sky=.54), 'room-battery': dict(sky=.56), 'room-taproot': dict(expose=.95, sky=.50),
    'room-table': dict(ink=.38),
    'room-catch': dict(floor='water', pool=(900, 390, 640, 310)), 'room-wreck': dict(floor='water'), 'room-reef': dict(floor='water'), 'room-shrine': dict(floor='water'),
}


def _hard(place, name):
    @functools.wraps(place)
    def made():
        s = place()
        s.harsh = Harsh(**HARD.get(name, {}))
        s.harsh.backdrop(s)
        fall = lambda at: float(s.harsh.fall(*(c[0] for c in s.harsh.dots(np.array([at], np.float32)))))  # noqa: E731
        for g in s.glows:                                                          # no halo hangs in the dark round a thing one does not see
            g.colour = (*g.colour[:3], g.colour[3] * min(1., .08 + 1.1 * fall(g.at)))
        s.fires = [f for f in s.fires if fall(f.at) > .10]
        return s
    return made


REGIONS = {region: {name: _hard(place, name) for name, place in {**LAIRS[region], **ROOMS[region]}.items()} for region in LAIRS}
CAMPS = {}
