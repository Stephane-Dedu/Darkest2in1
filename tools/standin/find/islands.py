import sys,json
sys.path.insert(0,'/home/user/art/tools')
import pack, numpy as np
p=pack.Pack('gates')
f=sys.argv[1]; g=json.loads(p.read(f)); buf={}
def acc(i):
    a=g['accessors'][i]; v=g['bufferViews'][a['bufferView']]; u=g['buffers'][v['buffer']]['uri']
    if u not in buf: buf[u]=p.read(u)
    n={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]; t={5126:'f4',5123:'u2',5125:'u4',5121:'u1'}[a['componentType']]
    o=v.get('byteOffset',0)+a.get('byteOffset',0); st=v.get('byteStride')
    return np.frombuffer(buf[u],t,a['count']*n,o).reshape(-1,n)
for me in g['meshes']:
    for pr in me['primitives']:
        pos=acc(pr['attributes']['POSITION']); idx=acc(pr['indices']).reshape(-1,3); mat=g['materials'][pr['material']]
        uv=acc(pr['attributes']['TEXCOORD_0'])
        # weld by position
        key=np.round(pos,3); u,inv=np.unique(key,axis=0,return_inverse=True); inv=inv.reshape(-1)
        par=np.arange(len(u))
        def find(a):
            while par[a]!=a: par[a]=par[par[a]]; a=par[a]
            return a
        for t in inv[idx]:
            a,b,c=find(t[0]),find(t[1]),find(t[2]); par[b]=a; par[find(c)]=find(a)
        lab=np.array([find(i) for i in inv]); 
        print(mat['name'],'cull',mat.get('doubleSided'),'image',mat.get('pbrMetallicRoughness',{}).get('baseColorTexture'))
        rows=[]
        for l in np.unique(lab):
            q=pos[lab==l]; w=uv[lab==l]; rows.append((q[:,2].min(),q,w))
        rows.sort(key=lambda r:-np.prod(np.ptp(r[1],axis=0)+.1))
        for z,q,w in rows[:int(sys.argv[2])]:
            print('   n%4d x %6.2f %6.2f y %6.2f %6.2f z %6.2f %6.2f uv %.2f %.2f %.2f %.2f'%(len(q),q[:,0].min(),q[:,0].max(),q[:,1].min(),q[:,1].max(),q[:,2].min(),q[:,2].max(),w[:,0].min(),w[:,0].max(),w[:,1].min(),w[:,1].max()))
