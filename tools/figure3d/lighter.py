"""python lighter.py <figure folder> <out folder> [thousandths]: the same figure with no more points than can be seen.

The mod moves every point of a boss itself, in every frame (Core/Dd1/BossBones.cs), and a sculpted figure has eighty thousand. Two things go:
what nobody sees from any side in any moment of any clip (a neck inside its collar), and whatever can be left out without the surface moving by
more than so many thousandths of the arena's unit (3: half a dot on a screen 1080 dots high), neither at rest nor in the eight moments of its
clips that are the least like it and like each other: a sleeve that is thinned at rest alone is another sleeve when the arm goes up. Edges,
seams of the paint and the joints of every point that stays are kept, and so are bones, clips, paint and moves.json. <figure folder> is what
ready.py wrote. Last it says how far the new surface lies from the old one, by the points that can be seen, over three moments of every clip.

Needs numpy, embreex and meshoptimizer. Checked by eye in tools/standin: FIGS=<folder> go.sh play … with STEADY=1, and the same with the old one."""
import json
import os
import shutil
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'artkit'))
import lighten as L  # noqa: E402

RARE = .0006                                                                        # seen less often than this is seen by nobody


def beside(p, kept):
    """And the triangles round them: what is seen through a crack was looked for too coarsely."""
    _, spot = np.unique(np.round(p.P * 1e5).astype(np.int64), axis=0, return_inverse=True)
    spot = spot.reshape(-1)
    near = np.zeros(spot.max() + 1, bool)
    near[spot[p.F[kept]].reshape(-1)] = True
    return near[spot[p.F]].any(1)


def unlike(p, poses, count=8):
    """So many moments, as unlike the figure at rest and one another as can be."""
    at = np.stack([p.posed(j)[::7] for j in poses])
    far = np.linalg.norm(at - p.P[::7], axis=2).mean(1)
    got = []
    for _ in range(count):
        got.append(int(far.argmax()))
        far = np.minimum(far, np.linalg.norm(at - at[got[-1]], axis=2).mean(1))
    return [poses[i] for i in got]


def apart(whole, spots, light, poses):
    """How far these points of the full figure lie from the light one at most: the shortest of sixteen ways to it (arena units before the figure's size)."""
    got = []
    ways = np.array([(x, y, z) for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if abs(x) + abs(y) + abs(z) in (1, 3)], float)
    ways /= np.linalg.norm(ways, axis=1, keepdims=True)
    for joints in poses:
        V, v = whole.posed(joints), light.posed(joints)
        a, b, c = (V[whole.F[:, k]] for k in range(3))
        n = np.zeros_like(V)
        for k in range(3):
            np.add.at(n, whole.F[:, k], np.cross(b - a, c - a))
        n = (n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12))[spots]
        scene = L.rs.EmbreeScene()
        L.TriangleMesh(scene, v.astype(np.float32), light.F.astype(np.int32))
        far = np.full(len(spots), 9.)
        for d in (n, -n, *ways):
            d = np.broadcast_to(d, n.shape).astype(np.float32)
            far = np.minimum(far, scene.run((V[spots] - d * 1e-5).astype(np.float32), d.copy(), query='DISTANCE'))
        got.append(far)
    return np.stack(got)


def lighter(source, target, error=2.5):
    t0 = time.time()
    moves = [f for f in os.listdir(source) if f.endswith('.json')]
    score = json.load(open(os.path.join(source, moves[0])))
    name = score['model']
    fig = L.Figure(os.path.join(source, name))
    (q,), = [m['primitives'] for m in fig.g['meshes']]
    a = q['attributes']
    W = fig.get(a['WEIGHTS_0']).astype(np.float64)
    whole = L.Part(name[:-5], q.get('material', 0), *(fig.get(a[k]).astype(np.float64) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')),
                   fig.get(a['JOINTS_0']).astype(np.int64), W / np.maximum(W.sum(1, keepdims=True), 1e-9), fig.get(q['indices']).reshape(-1, 3).astype(np.uint32))
    poses = list(fig.poses(3))
    front, _ = (x[0] for x in L.seen([whole], poses, looks=40))
    kept = beside(whole, front > RARE)
    p = L.weld(whole.keep(whole.F[kept]))
    pieces = [(x, float(np.linalg.norm(np.ptp(x.P, axis=0)))) for x in L.pieces(p)]
    light = L.thinner(pieces, error / 1000. / score['size'], unlike(p, list(fig.poses(6))))
    order = np.zeros(light.F.size, np.uint32)
    L.mo.optimize_vertex_cache(order, light.F.reshape(-1).copy(), light.F.size, len(light.P))
    light.F = order.reshape(-1, 3)
    os.makedirs(target, exist_ok=True)
    for f in os.listdir(source):
        if not f.endswith(('.gltf', '.bin')):
            shutil.copyfile(os.path.join(source, f), os.path.join(target, f))
    L.write(fig, [light], os.path.join(target, name))
    g = json.load(open(os.path.join(target, name)))
    g['asset']['extras'] = {'lighter': error}
    json.dump(g, open(os.path.join(target, name), 'w'), separators=(',', ':'))
    print(f'{name[:-5]}: {len(whole.P)} points and {len(whole.F)} triangles, {(~kept).sum()} of them never seen; now {len(light.P)} and {len(light.F)} '
          f'({len(pieces)} pieces, {time.time() - t0:.0f} s)')
    spots = np.unique(whole.F[front > .004])
    far = apart(whole, spots[::max(1, len(spots) // 4000)], light, poses) * 1000 * score['size']
    print('    thousandths it lies beside the full one, 90 and 99 of a hundred points: ' + '; '.join(
        f'{name} {np.percentile(d, 90):.1f} {np.percentile(d, 99):.1f}' for name, d in (('at rest', far[0]), ('at its worst moment', far[np.percentile(far, 99, axis=1).argmax()]))))


if __name__ == '__main__':
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    lighter(sys.argv[1], sys.argv[2], *map(float, sys.argv[3:4]))
