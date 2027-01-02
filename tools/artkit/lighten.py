#!/usr/bin/env python3
"""A lighter edition of an animated figure (glTF with bones), for the game to carry instead of the full one.

    lighten.py <figure.gltf> <lighter.gltf> [triangles]

What nobody can ever see goes first: every triangle is looked at from all round in poses out of every movement, and what stays
hidden in all of them is left out. What wears the same picture becomes one part. Then the parts are thinned together until
the wanted number of triangles is left, all of them to the same error, so that a big plain plate gives more than a small
hand (a buckle to less, or it sinks into what it lies on); normals and the places on the picture count too, and every
corner that stays keeps its bones. Last, a triangle whose
back can be seen in some pose gets a back of its own; the others need none, where the full figure drew both sides of everything.
Bones and movements stay as they are. Needs numpy, embreex and meshoptimizer.
"""
import ctypes, json, os, sys, time
import numpy as np
import meshoptimizer as mo
from meshoptimizer._loader import lib
from embreex import rtcore_scene as rs
from embreex.mesh_construction import TriangleMesh

TYPES = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
# The package forgets to say what this one takes.
floats, numbers, much = ctypes.POINTER(ctypes.c_float), ctypes.POINTER(ctypes.c_uint), ctypes.c_size_t
lib.meshopt_simplifyWithAttributes.argtypes = [numbers, numbers, much, floats, much, much, floats, much, floats, much, ctypes.POINTER(ctypes.c_ubyte), much, ctypes.c_float, ctypes.c_uint, floats]
lib.meshopt_simplifyWithAttributes.restype = much
WIDTH = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}


class Figure:
    def __init__(self, path):
        self.g = json.load(open(path)); self.dir = os.path.dirname(path)
        self.bin = open(os.path.join(self.dir, self.g['buffers'][0]['uri']), 'rb').read()
        self.parent = [-1] * len(self.g['nodes'])
        for i, n in enumerate(self.g['nodes']):
            for c in n.get('children', []): self.parent[c] = i
        skin = self.g['skins'][0]; self.joints = skin['joints']
        self.binds = self.get(skin['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1).astype(np.float64)

    def get(self, index):
        a = self.g['accessors'][index]; v = self.g['bufferViews'][a['bufferView']]; t = TYPES[a['componentType']]; w = WIDTH[a['type']]
        at = v.get('byteOffset', 0) + a.get('byteOffset', 0); step = v.get('byteStride', 0); size = np.dtype(t).itemsize * w
        if step and step != size:
            raw = np.frombuffer(self.bin, np.uint8, step * (a['count'] - 1) + size, at)
            out = np.stack([raw[i * step:i * step + size] for i in range(a['count'])]).copy().view(t)
        else: out = np.frombuffer(self.bin, t, a['count'] * w, at)
        out = out.reshape(a['count'], w) if w > 1 else out
        return out.astype(np.float32) / np.iinfo(t).max if a.get('normalized') else out

    def world(self, clip=None, time_=0.):
        n = self.g['nodes']
        T = [np.array(x.get('translation', (0, 0, 0)), float) for x in n]; R = [np.array(x.get('rotation', (0, 0, 0, 1)), float) for x in n]
        S = [np.array(x.get('scale', (1, 1, 1)), float) for x in n]
        if clip is not None:
            for c in clip['channels']:
                s = clip['samplers'][c['sampler']]; t = self.get(s['input']); v = self.get(s['output'])
                k = int(np.clip(np.searchsorted(t, time_) - 1, 0, max(0, len(t) - 2))); m = min(k + 1, len(t) - 1)
                f = 0. if m == k else float(np.clip((time_ - t[k]) / max(1e-9, t[m] - t[k]), 0, 1)); a, b = v[k].astype(float), v[m].astype(float)
                node, path = c['target']['node'], c['target']['path']
                if path == 'rotation':
                    if a @ b < 0: b = -b
                    q = a * (1 - f) + b * f; R[node] = q / np.linalg.norm(q)
                elif path == 'translation': T[node] = a * (1 - f) + b * f
                elif path == 'scale': S[node] = a * (1 - f) + b * f
        out = [None] * len(n)
        def of(i):
            if out[i] is None:
                x, y, z, w = R[i]; m = np.eye(4)
                m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * S[i]
                m[:3, 3] = T[i]; out[i] = m if self.parent[i] < 0 else of(self.parent[i]) @ m
            return out[i]
        return np.stack([of(j) @ b for j, b in zip(self.joints, self.binds)])

    def poses(self, each):
        yield self.world()
        for clip in self.g['animations']:
            end = max(float(self.get(s['input'])[-1]) for s in clip['samplers'])
            for k in range(each): yield self.world(clip, end * (k + .5) / each)


class Part:
    """Points with all they carry, and triangles."""
    def __init__(self, name, material, P, N, U, J, W, F): self.name, self.material, self.P, self.N, self.U, self.J, self.W, self.F = name, material, P, N, U, J, W, F

    def keep(self, faces):
        used, at = np.unique(faces, return_inverse=True)
        return Part(self.name, self.material, self.P[used], self.N[used], self.U[used], self.J[used], self.W[used], at.reshape(-1, 3).astype(np.uint32))

    def posed(self, joints):
        m = joints[self.J] * self.W[:, :, None, None]
        return np.einsum('nij,nj->ni', m.sum(1)[:, :3], np.c_[self.P, np.ones(len(self.P))]).astype(np.float32)


def join(parts):
    F = []; n = 0
    for p in parts: F.append(p.F + n); n += len(p.P)
    return Part(parts[0].name, parts[0].material, *(np.concatenate([getattr(p, k) for p in parts]) for k in 'PNUJW'), np.concatenate(F).astype(np.uint32))


def weld(p):
    key = np.c_[np.round(p.P * 1e5), np.round(p.N * 200), np.round(p.U * 8192), p.J, np.round(p.W * 255)].astype(np.int64)
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    F = back.reshape(-1)[p.F]; F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
    return Part(p.name, p.material, p.P[first], p.N[first], p.U[first], p.J[first], p.W[first], F.astype(np.uint32))


def seen(parts, poses, looks=56, points=2, seed=5):
    """How much of every triangle's front and back is seen from outside, over all poses (0 to 1)."""
    rng = np.random.default_rng(seed); front = [np.zeros(len(p.F)) for p in parts]; back = [np.zeros(len(p.F)) for p in parts]; total = 0
    for joints in poses:
        P = [p.posed(joints) for p in parts]; n = np.cumsum([0] + [len(x) for x in P]); V = np.concatenate(P); F = np.concatenate([p.F + a for p, a in zip(parts, n)])
        scene = rs.EmbreeScene(); TriangleMesh(scene, V, F.astype(np.int32))
        A, B, C = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]; N = np.cross(B - A, C - A); size = np.linalg.norm(N, axis=1, keepdims=True); N = N / np.maximum(size, 1e-20)
        got = np.zeros((2, len(F)))
        for _ in range(points):
            r = np.sqrt(rng.random((len(F), 1))); s = rng.random((len(F), 1)); at = A * (1 - r) + B * (r * (1 - s)) + C * (r * s)
            i = np.arange(looks) + rng.random(); y = 1 - 2 * i / looks; y = np.clip(y, -1, 1); turn = rng.random() * 6.283 + i * 2.399963
            D = np.c_[np.sqrt(1 - y * y) * np.cos(turn), y, np.sqrt(1 - y * y) * np.sin(turn)].astype(np.float32)
            for d in D:
                side = N @ d > 0; o = at + N * np.where(side, 1, -1)[:, None] * 2e-4
                free = np.asarray(scene.run(o.astype(np.float32), np.repeat(d[None], len(F), 0), query='OCCLUDED')) != 0
                got[0] += free & side; got[1] += free & ~side
        total += looks * points; a = 0
        for k, p in enumerate(parts): front[k] += got[0, a:a + len(p.F)]; back[k] += got[1, a:a + len(p.F)]; a += len(p.F)
    return [f / total for f in front], [b / total for b in back]


def thin(p, error, normal=.012, place=.10, moments=()):
    """Without the points that move the surface by less than the error: as it stands, and in each of these moments (nine at most)."""
    at = lambda a, kind: a.ctypes.data_as(kind)
    F = p.F.reshape(-1).astype(np.uint32).copy(); P = np.ascontiguousarray(p.P, np.float32); A = np.ascontiguousarray(np.c_[p.N, p.U, *map(p.posed, moments)], np.float32)
    weights = np.array([normal] * 3 + [place] * 2 + [1.] * 3 * len(moments), np.float32); out = np.zeros(F.size, np.uint32)
    n = lib.meshopt_simplifyWithAttributes(at(out, numbers), at(F, numbers), F.size, at(P, floats), len(P), 12, at(A, floats), A.strides[0], at(weights, floats), len(weights), None, 0,
        float(error), mo.SIMPLIFY_ERROR_ABSOLUTE, None)
    return p.keep(out[:n].reshape(-1, 3)) if n else None


def pieces(p):
    """The things a part is made of that do not hang together: a rivet, a buckle, a finger's plate."""
    _, spot = np.unique(np.round(p.P * 1e5).astype(np.int64), axis=0, return_inverse=True); spot = spot.reshape(-1); own = np.arange(spot.max() + 1)
    F = spot[p.F]
    while True:
        least = np.minimum.reduce([own[F[:, 0]], own[F[:, 1]], own[F[:, 2]]]); new = own.copy()
        for k in range(3): np.minimum.at(new, F[:, k], least)
        new = new[new]
        if (new == own).all(): break
        own = new
    of = own[F[:, 0]]
    return [p.keep(p.F[of == k]) for k in np.unique(of)]


def thinner(whole, error, moments=()):
    """Every piece to the same error, a small one to less: it must still be what it was, and a buckle must not sink."""
    got = [t for q, size in whole for t in [thin(q, min(error, size * (.014 if .03 < size < .12 else .03)), moments=moments)] if t]
    return join(got) if got else None


def write(fig, parts, path):
    g = json.loads(json.dumps(fig.g)); blob = bytearray(); views, accessors = [], []
    def put(a, kind, target=None, limits=False):
        a = np.ascontiguousarray(a)
        while len(blob) % 4: blob.append(0)
        views.append({'buffer': 0, 'byteOffset': len(blob), 'byteLength': a.nbytes, **({'target': target} if target else {})}); blob.extend(a.tobytes())
        code = {np.dtype(v): k for k, v in TYPES.items()}[a.dtype]
        accessors.append({'bufferView': len(views) - 1, 'componentType': code, 'count': len(a), 'type': kind, **({'min': np.atleast_1d(a.min(0)).tolist(), 'max': np.atleast_1d(a.max(0)).tolist()} if limits else {})})
        return len(accessors) - 1
    moved = {}
    def move(i):
        if i not in moved: moved[i] = put(fig.get(i).copy(), fig.g['accessors'][i]['type'], limits='min' in fig.g['accessors'][i])
        return moved[i]
    for s in g['skins']: s['inverseBindMatrices'] = move(s['inverseBindMatrices'])
    for c in g['animations']:
        for s in c['samplers']: s['input'], s['output'] = move(s['input']), move(s['output'])
    g['meshes'] = []
    for p in parts:
        joints = p.J.astype(np.uint8 if p.J.max() < 256 else np.uint16)
        g['meshes'].append({'name': p.name, 'primitives': [{'attributes': {'POSITION': put(p.P.astype(np.float32), 'VEC3', 34962, True), 'NORMAL': put(p.N.astype(np.float32), 'VEC3', 34962),
            'TEXCOORD_0': put(p.U.astype(np.float32), 'VEC2', 34962), 'JOINTS_0': put(joints, 'VEC4', 34962), 'WEIGHTS_0': put(p.W.astype(np.float32), 'VEC4', 34962)},
            'indices': put(p.F.reshape(-1).astype(np.uint32), 'SCALAR', 34963), 'material': p.material}]})
    holders = [n for n in g['nodes'] if 'mesh' in n]
    for i, n in enumerate(holders):
        if i < len(parts): n['mesh'] = i
        else: n.pop('mesh'); n.pop('skin', None)
    for m in g['materials']: m['doubleSided'] = False
    g['bufferViews'], g['accessors'] = views, accessors; name = os.path.splitext(os.path.basename(path))[0]
    g['buffers'] = [{'uri': name + '.bin', 'byteLength': len(blob)}]; g['asset']['extras'] = {'lightened': 'tools/artkit/lighten.py'}
    open(os.path.join(os.path.dirname(path), name + '.bin'), 'wb').write(bytes(blob)); json.dump(g, open(path, 'w'), separators=(',', ':'))


def main(source, target, wanted=18000):
    t0 = time.time(); fig = Figure(source); say = lambda s: print(f'{time.time() - t0:6.1f}s {s}', flush=True)
    picture = lambda m: fig.g['images'][fig.g['textures'][fig.g['materials'][m]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]['uri']
    parts = []
    for mesh in fig.g['meshes']:
        for q in mesh['primitives']:
            a = q['attributes']; W = fig.get(a['WEIGHTS_0']).astype(np.float64); W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
            parts.append(Part(mesh.get('name', 'figure'), q['material'], *(fig.get(a[k]).astype(np.float64) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')), fig.get(a['JOINTS_0']).astype(np.int64), W, fig.get(q['indices']).reshape(-1, 3).astype(np.uint32)))
    all_ = sum(len(p.F) for p in parts); say(f'{len(parts)} parts, {all_} triangles, {sum(len(p.P) for p in parts)} points')
    poses = list(fig.poses(2)); front, back = seen(parts, poses)
    # The wrong way round: a face whose back is seen and whose front is not.
    shown = []
    for p, f, b in zip(parts, front, back):
        keep = np.maximum(f, b) > .0006; print(f'        {p.name:32s} {len(p.F):6d}  hidden {(~keep).sum():6d}  seen from behind {((b > .004) & keep).sum():6d}  only from behind {((b > .004) & (f < .0006)).sum():6d}')
        if keep.any(): shown.append(p.keep(p.F[keep]))
    say(f'{sum(len(p.F) for p in shown)} triangles are ever seen')
    groups = {}
    for p in shown: groups.setdefault(picture(p.material), []).append(p)
    groups = [weld(join(v)) for v in groups.values()]
    groups = [[(q, float(np.linalg.norm(np.ptp(q.P, axis=0)))) for q in pieces(p)] for p in groups]
    say(f'{sum(map(len, groups))} pieces')
    low, high = 0., .03
    for _ in range(14):
        mid = (low + high) / 2; n = sum(len(t.F) for t in (thinner(p, mid) for p in groups) if t)
        low, high = (mid, high) if n > wanted else (low, mid)
    light = [t for t in (thinner(p, high) for p in groups) if t]; say(f'{sum(len(p.F) for p in light)} triangles left at an error of {high * 1000:.1f} thousandths')
    front, back = seen(light, poses); done = []
    for p, f, b in zip(light, front, back):
        both = b > .004; rear = p.keep(p.F[both][:, ::-1]) if both.any() else None
        if rear is not None: rear.N = -rear.N
        whole = join([p, rear]) if rear is not None else p
        order = np.zeros(whole.F.size, np.uint32); mo.optimize_vertex_cache(order, whole.F.reshape(-1).copy(), whole.F.size, len(whole.P)); whole.F = order.reshape(-1, 3)
        done.append(whole); print(f'        {p.name:32s} {len(p.F):6d} and {both.sum():5d} backs, {len(whole.P)} points')
    write(fig, done, target); say(f'{sum(len(p.F) for p in done)} triangles, {sum(len(p.P) for p in done)} points in {len(done)} parts')


if __name__ == '__main__':
    if len(sys.argv) < 3: sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 18000)
