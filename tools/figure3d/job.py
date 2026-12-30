"""A painted figure with its movements, as a job for Mesh2Motion (node/rig.ts), and out of it a .gltf the mod can read.

    export(painted folder, name, rig, {'idle': [poses], ...}, out='…/swine_prince.gltf', loops=('idle',))"""
import base64
import json
import os
import pickle
import subprocess
import paths
import numpy as np
from rigkit import N0, quat

b64 = lambda a, t: base64.b64encode(np.ascontiguousarray(np.asarray(a).astype(t)).tobytes()).decode()  # noqa: E731


def local(rig, R, P):
    q, t = np.zeros((len(rig.names), 4)), np.zeros((len(rig.names), 3))
    for i, p in enumerate(rig.parent):
        q[i] = quat(R[p].T @ R[i] if p >= 0 else R[i])
        t[i] = (R[p].T @ (P[i] - P[p]) if p >= 0 else P[i]) / 100.
    return q, t


def job(folder, name, rig, clips, out, loops=('idle',), fps=30, prefix=None):
    d = pickle.load(open(f'{folder}/{name}.pickle', 'rb'))
    q, t = local(rig, rig.bind, rig.at)
    names = rig.names
    bones = [dict(name=n, parent=names[rig.parent[i]] if rig.parent[i] >= 0 else None, t=t[i].round(6).tolist(), r=q[i].round(7).tolist(), helper=i >= N0) for i, n in enumerate(names)]
    weights = []
    for b in d['bones']:
        top = sorted(b.items(), key=lambda kv: -kv[1])[:4]
        s = sum(v for _, v in top)
        weights.append([[n, round(v / s, 5)] for n, v in top])
    made = []
    for clip, poses in clips.items():
        poses = poses + poses[:1] if clip in loops else poses
        Q, T = map(np.array, zip(*(local(rig, p.R, p.P) for p in poses)))
        for k in range(1, len(Q)):                                                  # the shorter way round
            Q[k] *= np.where((Q[k] * Q[k - 1]).sum(1, keepdims=True) < 0, -1, 1)
        tracks = []
        for i, n in enumerate(names):
            if np.abs(Q[:, i] - q[i]).max() > 1e-4 or i < N0 and 'leaf' not in n:
                tracks.append(dict(bone=n, path='r', values=b64(Q[:, i], '<f4')))
            if n == 'pelvis' or np.abs(T[:, i] - t[i]).max() > 2e-3:
                tracks.append(dict(bone=n, path='t', values=b64(T[:, i], '<f4')))
        made.append(dict(name=f'{prefix or name}_{clip}', times=[round(k / fps, 5) for k in range(len(Q))], tracks=tracks))
    uv = d['uv'] * [1, -1] + [0, 1]                                                  # glTF counts down from the top
    json.dump(dict(name=name, skeleton=f'{paths.WORK}/mesh2motion-app/static/assets/human/skeleton.glb', bones=bones, weights=weights, clips=made,
                   P=b64(d['P'] / 100., '<f4'), N=b64(d['N'], '<f4'), UV=b64(uv, '<f4'), F=b64(d['F'], '<u4')), open(out, 'w'))
    return d


def export(folder, name, rig, clips, out, loops=('idle',), prefix=None):
    """Through Mesh2Motion's own code, then the check: every clip, read back with other code, against what was meant."""
    d = job(folder, name, rig, clips, f'{folder}/{name}.job.json', loops, prefix=prefix)
    glb = f'{folder}/{name}.glb'
    subprocess.run(['node', '--max-old-space-size=2500', f'{paths.WORK}/rig.mjs', f'{folder}/{name}.job.json', glb], check=True)
    import unpack
    unpack.main(glb, out, folder + '/base.png', folder + '/ink.png')
    from check import Model
    from see import four
    m = Model(out)
    J, W = four(d['bones'], rig.I)
    worst = {}
    for clip, poses in clips.items():
        e = []
        for k in range(0, len(poses), 6):
            M = (rig.skins(poses[k])[J] * W[..., None, None]).sum(1)
            e.append(np.abs(m.skin(f'{prefix or name}_{clip}', k / 30)[0] * 100 - np.einsum('nij,nj->ni', M[:, :, :3], d['P']) - M[:, :, 3]).max())
        worst[clip] = round(float(max(e)), 3)
    print('largest difference between the file and what was meant, cm:', worst)
    os.remove(f'{folder}/{name}.job.json')
    return worst
