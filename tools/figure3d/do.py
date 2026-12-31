#!/usr/bin/env python3
"""One figure, step by step. A figure is a folder with four files (examples/swine_prince is a whole one):

    <name>.sculta   its hard things (optional)
    body.py         NAME, HIGH (cm), CAMERA, TINT, RIG and all_of() -> pieces
    clips.py        REST (the pose it is painted in) and all_of() -> {'idle': [poses], 'attack': …}
    coat.py         made() -> painter.Painter

    python do.py <folder> shape              sculpts, counts, and draws it in clay:            <folder>/look/shape.png
    python do.py <folder> grid <state>[:clip:moment]   DD1's drawing beside it, under one grid of its units: look/grid.png
    python do.py <folder> poses              the moments that matter of every clip, in clay:   look/poses.png
    python do.py <folder> paint [names]      all of it, or only pieces whose names start so:   out/base.png, out/ink.png
    python do.py <folder> see                painted, from every side:                         look/painted.png
    python do.py <folder> beside <state>…    under DD1's own drawings (DD1_MONSTERS):          look/beside.jpg
    python do.py <folder> export             through Mesh2Motion, checked:                     out/<name>.gltf .bin _colour.png _ink.png
    python do.py <folder> finish [names]     the DD2 finish on the exported figure's pages (finish.py):  out/<name>_colour.png _ink.png
    python do.py <folder> compare            the pages as drawn over the finished ones, lit as in a fight:  look/finish.jpg, and the numbers
    python do.py <folder> film               every clip once, from the exported file:          look/film.mp4"""
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
folder = os.path.abspath(sys.argv[1])
what, more = sys.argv[2], sys.argv[3:]
sys.path[:0] = [folder, HERE]
import paths  # noqa: E402,F401
from PIL import Image, ImageOps  # noqa: E402

LOOK, OUT = os.path.join(folder, 'look'), os.path.join(folder, 'out')
os.makedirs(LOOK, exist_ok=True)
os.makedirs(OUT, exist_ok=True)


def sculpted():
    for f in [f for f in os.listdir(folder) if f.endswith('.sculta')]:
        src, obj = os.path.join(folder, f), os.path.join(folder, f[:-7] + '.obj')
        if os.path.exists(obj) and os.path.getmtime(obj) > os.path.getmtime(src):
            continue
        r = subprocess.run(['node', os.environ.get('SCULTA', 'sculta.mjs'), 'eval', '--scene', '--no-strict', '--out', obj, src], capture_output=True, text=True)
        lines = (r.stdout + r.stderr).split('\n')
        bad = [x[:300] for x in lines if 'ERR' in x or 'WT=BAD' in x]
        print(f, sum('V=' in x for x in lines), 'parts', *bad[:12], sep='\n  ' if bad else ' ')
        if r.returncode:
            sys.exit('\n'.join(lines)[:2000])


sculpted()
import body  # noqa: E402
import see  # noqa: E402

NAME, CAM = body.NAME, dict(body.CAMERA)
cam = lambda size=(760, 700), wide=1., **k: dict(CAM, high=CAM['high'] * wide, size=size, line=CAM['high'] / 380., **k)  # noqa: E731
face = dict(getattr(body, 'FACE', CAM), size=(760, 700), line=CAM['high'] / 420.)

if what == 'shape':
    pieces = body.all_of()
    print(len(pieces), 'pieces,', sum(len(p.F) for p in pieces), 'triangles:', *[f'{p.name} {len(p.F)}' for p in sorted(pieces, key=lambda p: -len(p.F))[:12]])
    m = see.Bare(pieces, body.RIG, body.TINT)
    see.row([see.clay(m, None, y, **cam()) for y in (-90, -55, 0, 55, 180)] + [see.clay(m, None, -40, **face)], 3).save(LOOK + '/shape.png')
elif what == 'grid':                                                                # DD1's drawing and the clay figure under one grid of DD1's units: state[:clip:moment]
    import dd1ref
    import numpy as np
    from PIL import ImageDraw
    dd1ref.D = os.path.join(os.environ['DD1_MONSTERS'], body.DD1, 'anim', body.DD1 + '.sprite.')
    m, ims, box, K = see.Bare(body.all_of(), body.RIG, body.TINT), [], getattr(body, 'SHEET', (-330, -40, 330, 560)), 1.6
    C = {}
    for s in more or ['combat']:
        st, n, f = (s.split(':') + ['', '0'])[:3]
        pose = None
        if n:
            import clips
            C = C or clips.all_of()
            pose = C[n][int(float(f) * (len(C[n]) - 1))]
        size = (int((box[2] - box[0]) * K), int((box[3] - box[1]) * K))
        cm, u0 = body.CM, getattr(body, 'U0', 0.)
        mid = body.SEEN * ((box[0] + box[2]) / 2 - u0) * cm + np.array([0, (box[1] + box[3]) / 2 * cm, 0])
        pair = [dd1ref.drawn(st, 0., K=K, box=box, back=(120, 120, 125))[0], see.clay(m, pose, np.degrees(body.YAW), middle=mid, high=(box[3] - box[1]) * cm, size=size, line=.8, back=(120, 120, 125))]
        for im in pair:
            d = ImageDraw.Draw(im)
            for x in range(-600, 601, 50):
                X = (x - box[0]) * K
                d.line((X, 0, X, im.height), fill=(0, 200, 200) if x % 100 == 0 else (90, 145, 145)); d.text((X + 2, 2), str(x), fill=(255, 255, 0))
            for y in range(-100, 900, 50):
                Y = (box[3] - y) * K
                d.line((0, Y, im.width, Y), fill=(0, 200, 200) if y % 100 == 0 else (90, 145, 145)); d.text((2, Y + 2), str(y), fill=(255, 255, 0))
        ims += pair
    see.row(ims, 2).save(LOOK + '/grid.png')
elif what == 'poses':
    import clips
    C = clips.all_of()
    m = see.Bare(body.all_of(), body.RIG, body.TINT)
    ims = []
    for n, p in C.items():
        for f in getattr(clips, 'MOMENTS', {}).get(n, (.35, .7) if n != 'idle' else (0.,)):
            ims.append(see.clay(m, p[min(len(p) - 1, int(f * len(p)))], -55, **cam((620, 560), 1.3)))
    see.row(ims, 4).save(LOOK + '/poses.png')
    print({n: len(p) for n, p in C.items()})
elif what == 'paint':
    import coat
    coat.made().run(body.all_of(), OUT, more)
elif what == 'see':
    import clips
    m = see.Painted(OUT, NAME, body.RIG)
    see.row([see.view(m, clips.REST, y, **cam()) for y in (-55, 0, 50, -100, 180)] + [see.view(m, clips.REST, -50, **face)], 3).save(LOOK + '/painted.png')
elif what == 'beside':
    import clips
    import dd1ref
    dd1ref.D = os.path.join(os.environ['DD1_MONSTERS'], body.DD1, 'anim', body.DD1 + '.sprite.')
    m, C, S, back = see.Painted(OUT, NAME, body.RIG), clips.all_of(), (720, 640), (74, 66, 58)
    top = [ImageOps.pad(dd1ref.drawn(s.split(':')[0], 0., K=1.6, box=body.SHEET, back=back)[0], S, color=back) for s in more]
    low = []
    for s in more:                                                                  # state:clip:moment (0..1)
        _, n, f = (s.split(':') + ['idle', '0'])[:3]
        k = cam(S, 1.12) if n == 'idle' else dict(cam(S), **getattr(body, 'STAGE', CAM))
        low.append(see.view(m, C[n][int(float(f) * (len(C[n]) - 1))], -55, **k))
    n, f = getattr(clips, 'TURN', ('', 0))                                          # a moment to turn it round in, where the pose it was painted in shows what clips hide
    held = C[n][int(f * (len(C[n]) - 1))] if n else clips.REST
    rest = [see.view(m, held, y, **cam(S)) for y in (0, 60, 180)] + [see.view(m, held, -40, **dict(face, size=S))]
    see.row(top + low + rest, len(more)).save(LOOK + '/beside.jpg', quality=91)
elif what == 'export':
    import clips
    import job
    job.export(OUT, NAME, body.RIG, clips.all_of(), f'{OUT}/{NAME}.gltf')
elif what == 'finish':
    import coat
    import finish
    pieces = body.all_of()
    finish.material(coat, [p.name for p in pieces])
    if finish.stale(folder, OUT):
        finish.keep(coat, pieces, OUT)
        finish.kept(folder, OUT)
    finish.run(coat, NAME, OUT, more, coat.made().group)
elif what == 'compare':
    import shown
    shown.compare(OUT, NAME, dict(face), LOOK + '/finish.jpg')
elif what == 'film':
    import film
    m = film.Shown(f'{OUT}/{NAME}.gltf')
    k = dict(yaw=-55., middle=tuple(v / 100. for v in getattr(body, 'STAGE', CAM)['middle']), high=getattr(body, 'STAGE', CAM)['high'] / 100., size=(1120, 800), line=CAM['high'] / 42000.)
    order = getattr(body, 'ORDER', None) or [n.split('_', len(NAME.split('_')))[-1] for n in m.clips]
    film.film(m, [(f'{NAME}_{n}', 1, 1. if n == order[-1] else 0) for n in order], LOOK + '/film.mp4', **k)
else:
    sys.exit(__doc__)
