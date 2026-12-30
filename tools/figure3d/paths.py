"""Where things are. Import this first; everything may be set from outside:

    DD3_REPO      the Darkest2in1 checkout (its tools/artkit and tools/dd3studio are used)
    DD3_ISLANDS   folder with DD2's own hero paint taken apart, one .pickle for each hero (only for strokes borrowed from DD2)
    FIGURE_WORK   what setup.sh has fetched: Mesh2Motion, three, clips.json, node/rig.mjs
    SCULTA        sculta.mjs
Nothing of the games is in this folder, and nothing it makes may go into the public repository."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def _repo():
    at = HERE
    for _ in range(6):
        if os.path.isdir(os.path.join(at, 'tools', 'artkit')):
            return at
        at = os.path.dirname(at)
    return ''


REPO = os.environ.get('DD3_REPO') or _repo()
WORK = os.environ.get('FIGURE_WORK') or os.path.join(HERE, 'work')
ISLANDS = os.environ.get('DD3_ISLANDS') or os.path.join(WORK, 'islands')
os.environ.setdefault('DD3_ARTKIT', os.path.join(REPO, 'tools', 'artkit'))
for p in (os.path.join(REPO, 'tools', 'dd3studio'), os.environ['DD3_ARTKIT'], os.environ.get('KIT_SHIM', ''), HERE):
    if p and p not in sys.path:
        sys.path.insert(0, p)
