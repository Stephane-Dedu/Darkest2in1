"""python ready.py <folder of an exported figure> <out folder> [moves.json]: the figure as the mod reads it.

Put the out folder into the game as <HeroModelFolder>/<family>/figure. In it: the model with its bones and clips, colour.dd3t and ink.dd3t
(BC7, four sizes) and moves.json (moves/<family>.json here: which clip stands for which of DD1's poses, and its moments). Needs etcpak, or
tools/artkit/offline on PYTHONPATH. What it writes holds DD1's drawing: it stays on the owner's machine."""
import glob
import json
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.environ.get('DD3_REPO', os.path.dirname(os.path.dirname(HERE))), 'tools', 'artkit'))
from fresh import paint_file  # noqa: E402

Image.MAX_IMAGE_PIXELS = None


def longest(g, name):
    clip = next((a for a in g['animations'] if a['name'] == name), None)
    assert clip, f'the figure has no clip {name}'
    return max(g['accessors'][s['input']]['max'][0] for s in clip['samplers'])


def made(source, out, moves=None):
    model, = glob.glob(os.path.join(source, '*.gltf'))
    name = os.path.basename(model)[:-5]
    g = json.load(open(model))
    m = json.load(open(moves or os.path.join(HERE, 'moves', name + '.json')))
    for d in [m['hurt'], *m['deeds'].values()]:
        assert 0 <= d['wind'] <= d['hit'] <= d['hold'] <= longest(g, d['clip']) + .01, f'the moments of {d["clip"]}: {d}, it is {longest(g, d["clip"]):.2f} s long'
    longest(g, m['idle']), longest(g, m['death'])
    os.makedirs(out, exist_ok=True)
    for page in ('colour', 'ink'):
        rgb = np.asarray(Image.open(os.path.join(source, f'{name}_{page}.png')).convert('RGB'))
        assert max(rgb.shape[:2]) <= 4096, 'a page of 4096 at most'
        with open(os.path.join(out, page + '.dd3t'), 'wb') as f:
            f.write(paint_file(rgb))
    for k in ('images', 'textures', 'samplers'):                 # the pages lie beside it
        g.pop(k, None)
    for x in g.get('materials', []):
        x.get('pbrMetallicRoughness', {}).pop('baseColorTexture', None)
    buffer, = g['buffers']
    with open(os.path.join(source, buffer['uri']), 'rb') as f, open(os.path.join(out, name + '.bin'), 'wb') as t:
        t.write(f.read())
    buffer['uri'], m['model'] = name + '.bin', name + '.gltf'
    json.dump(g, open(os.path.join(out, name + '.gltf'), 'w'), separators=(',', ':'))
    json.dump(m, open(os.path.join(out, 'moves.json'), 'w'), indent=1)
    return {f: os.path.getsize(os.path.join(out, f)) for f in sorted(os.listdir(out))}


if __name__ == '__main__':
    print(made(*sys.argv[1:4]))
