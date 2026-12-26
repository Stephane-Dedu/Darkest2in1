import sys,struct,json
sys.path.insert(0,'/home/user/art/tools')
import pack, numpy as np
p=pack.Pack('gates')
print([n for n in p.index if n.endswith(('.json','.gltf'))][:20])
m=json.loads(p.read('gates.json'))
for row in m['gates']:
    f=row['gate']; g=json.loads(p.read(f)); 
    print(row)
    buf={}
    def acc(i):
        a=g['accessors'][i]; v=g['bufferViews'][a['bufferView']]; u=g['buffers'][v['buffer']]['uri']
        if u not in buf: buf[u]=p.read(u)
        n={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]; t={5126:'f4',5123:'u2',5125:'u4',5121:'u1'}[a['componentType']]
        o=v.get('byteOffset',0)+a.get('byteOffset',0); st=v.get('byteStride')
        return np.frombuffer(buf[u],t,a['count']*n,o).reshape(-1,n)
    for me in g['meshes']:
        for pr in me['primitives']:
            pos=acc(pr['attributes']['POSITION']); c=pr['attributes'].get('COLOR_0'); mat=g['materials'][pr['material']]
            co=acc(c) if c is not None else None
            print(' ',me.get('name'),mat['name'][:40],'n',len(pos),'x',pos[:,0].min().round(2),pos[:,0].max().round(2),'y',pos[:,1].min().round(1),pos[:,1].max().round(1),'z',pos[:,2].min().round(2),pos[:,2].max().round(2),'col',None if co is None else (co.dtype,co[:,:3].mean(0).round(2)))
    break
