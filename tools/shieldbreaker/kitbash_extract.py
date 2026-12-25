"""Dump DD2 hero meshes (geometry, skin, bind poses) and their _Base/_Ink textures (read-only).

usage: kitbash_extract.py <out dir> <mesh name,...> <bundle> [bundle ...]
"""
import json
import sys
from pathlib import Path
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
wanted = sys.argv[2].split(',')
env = UnityPy.load(*sys.argv[3:])


TEX = {}
for t_ in env.objects:
    if t_.type.name == 'Texture2D':
        TEX.setdefault(t_.read().m_Name, t_)


def by_name(mesh_name):
    stem = mesh_name.replace('msh_', 'tex_', 1); found = {}
    for kind in ('col', 'ink'):
        o_ = TEX.get(f'{stem}_{kind}')
        if o_ is None:
            continue
        png = out / f'{stem}_{kind}.png'
        if not png.exists():
            o_.read().image.save(png)
        found[kind] = png.name
    return found


done = set()
for o in env.objects:
    if o.type.name not in ('SkinnedMeshRenderer', 'MeshRenderer'):
        continue
    r = o.read()
    if o.type.name == 'SkinnedMeshRenderer':
        mptr = r.m_Mesh
    else:
        go = r.m_GameObject.read()
        mf = next((c.read() for c in (getattr(x, 'component', x) for x in go.m_Component)
                   if c.type.name == 'MeshFilter'), None)
        if mf is None:
            continue
        mptr = mf.m_Mesh
    if not mptr.m_PathID:
        continue
    try:
        mesh = mptr.read()
    except Exception:
        continue
    if mesh.m_Name not in wanted or mesh.m_Name in done:
        continue
    done.add(mesh.m_Name)
    h = MeshHandler(mesh); h.process()
    data = dict(name=mesh.m_Name, renderer=o.type.name, vertices=h.m_Vertices, normals=h.m_Normals, uv=h.m_UV0,
                triangles=[i for sub in h.get_triangles() for tri in sub for i in tri],
                submeshes=[len([1 for tri in sub]) for sub in h.get_triangles()],
                tangents=h.m_Tangents, colors=[[c / 255 for c in col] for col in h.m_Colors] if h.m_Colors else None,
                textures=by_name(mesh.m_Name))
    if o.type.name == 'SkinnedMeshRenderer':
        bones = [p.read() for p in r.m_Bones]
        data['bones'] = [b.m_GameObject.read().m_Name for b in bones]
        ids = [p_.m_PathID for p_ in r.m_Bones]; parents = []
        for b in bones:
            f_ = b.m_Father
            while f_.m_PathID and f_.m_PathID not in ids:
                f_ = f_.read().m_Father
            parents.append(ids.index(f_.m_PathID) if f_.m_PathID in ids else -1)
        data['parents'] = parents
        data['bindposes'] = [[getattr(m, f'e{r_}{c}') for r_ in range(4) for c in range(4)] for m in mesh.m_BindPose]
        data['indices'] = h.m_BoneIndices; data['weights'] = h.m_BoneWeights
    else:
        # The weapon's transform chain up to its first SHJnt bone parent.
        t = r.m_GameObject.read().m_Transform.read(); chain = []
        while t is not None:
            go = t.m_GameObject.read()
            chain.append(dict(name=go.m_Name, pos=list(t.m_LocalPosition.__dict__.values())[:3] if hasattr(t.m_LocalPosition, '__dict__') else [t.m_LocalPosition.x, t.m_LocalPosition.y, t.m_LocalPosition.z],
                              rot=[t.m_LocalRotation.x, t.m_LocalRotation.y, t.m_LocalRotation.z, t.m_LocalRotation.w],
                              scale=[t.m_LocalScale.x, t.m_LocalScale.y, t.m_LocalScale.z]))
            t = t.m_Father.read() if t.m_Father.m_PathID else None
        data['chain'] = chain
    (out / (mesh.m_Name + '.json')).write_text(json.dumps(data), encoding='utf-8')
    print(mesh.m_Name, o.type.name, len(h.m_Vertices), 'verts', data['textures'])
