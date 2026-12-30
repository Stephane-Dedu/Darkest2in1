"""Reads an unpacked .gltf the way the mod does (own code, not Mesh2Motion's) and gives every corner at any moment."""
import json, os, sys
import numpy as np


class Model:
    def __init__(s, f):
        s.j = json.load(open(f)); d = os.path.dirname(os.path.abspath(f)); s.b = open(os.path.join(d, s.j['buffers'][0]['uri']), 'rb').read()
        n = s.j['nodes']; s.parent = [-1] * len(n)
        for i, x in enumerate(n):
            for c in x.get('children', []): s.parent[c] = i
        s.order = []; todo = [i for i, p in enumerate(s.parent) if p < 0]
        while todo: i = todo.pop(0); s.order.append(i); todo += n[i].get('children', [])
        s.T = np.array([x.get('translation', [0, 0, 0]) for x in n], float); s.R = np.array([x.get('rotation', [0, 0, 0, 1]) for x in n], float); s.S = np.array([x.get('scale', [1, 1, 1]) for x in n], float)
        k = s.j['skins'][0]; s.joints = k['joints']; s.ibm = s.acc(k['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)
        p = s.j['meshes'][0]['primitives'][0]; a = p['attributes']
        s.P, s.N, s.uv, s.J, s.W, s.F = s.acc(a['POSITION']), s.acc(a['NORMAL']), s.acc(a['TEXCOORD_0']), s.acc(a['JOINTS_0']).astype(int), s.acc(a['WEIGHTS_0']), s.acc(p['indices']).astype(int).reshape(-1, 3)
        s.clips = {c['name']: [(q['target']['node'], q['target']['path'], s.acc(c['samplers'][q['sampler']]['input'])[:, 0], s.acc(c['samplers'][q['sampler']]['output'])) for q in c['channels']] for c in s.j['animations']}
    def acc(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; t = {5126: '<f4', 5123: '<u2', 5121: 'u1', 5125: '<u4'}[a['componentType']]; w = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]
        o = v.get('byteOffset', 0) + a.get('byteOffset', 0); step = v.get('byteStride') or w * np.dtype(t).itemsize; z = np.dtype(t).itemsize
        r = np.frombuffer(s.b, 'u1', step * (a['count'] - 1) + w * z, o); r = np.lib.stride_tricks.as_strided(r, (a['count'], w * z), (step, 1)); r = np.ascontiguousarray(r).view(t).astype(float)
        return r / {'<u2': 65535, 'u1': 255}[t] if a.get('normalized') else r
    def skin(s, clip=None, t=0.):
        T, R = s.T.copy(), s.R.copy()
        for n, path, x, y in s.clips.get(clip, []):
            k = int(np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(x) - 1)); m = min(k + 1, len(x) - 1); f = 0 if m == k else np.clip((t - x[k]) / (x[m] - x[k]), 0, 1)
            b = y[m] * (-1 if path == 'rotation' and y[k] @ y[m] < 0 else 1); v = y[k] + (b - y[k]) * f
            if path == 'rotation': R[n] = v / np.linalg.norm(v)
            elif path == 'translation': T[n] = v
        M = np.zeros((len(T), 4, 4))
        for i in s.order:
            x, y, z, w = R[i]; m = np.eye(4); m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * s.S[i]; m[:3, 3] = T[i]
            M[i] = M[s.parent[i]] @ m if s.parent[i] >= 0 else m
        A = M[s.joints] @ s.ibm; Q = (A[s.J] * s.W[..., None, None]).sum(1)
        g = lambda v: np.einsum('nij,nj->ni', Q[:, :3, :3], v)
        n = g(s.N); return g(s.P) + Q[:, :3, 3], n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
