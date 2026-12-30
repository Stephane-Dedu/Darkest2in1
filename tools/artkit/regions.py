"""The later places of DD2's four regions: the lairs of their masters (lairs.py) and more rooms (rooms.py).

  DD3_PACKS=<painted packs> python stage.py look regions.py <region>/<place> out.png [x] [scale]
  DD3_PACKS=<painted packs> python stage.py bake regions.py <packs> <out> <region> [place ...]
"""
from lairs import LAIRS
from rooms import ROOMS

REGIONS = {region: {**LAIRS[region], **ROOMS[region]} for region in LAIRS}
CAMPS = {}
