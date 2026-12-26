# which gate pieces lie behind given screen points of a room picture (1920x1080 screen; scene area 1920x720)
import sys,json
sys.path.insert(0,'/home/user/art/tools')
import pack, numpy as np
p=pack.Pack('gates'); region=sys.argv[1]; gx=float(sys.argv[2]); W=float(sys.argv[3]); pts=[tuple(map(float,a.split(','))) for a in sys.argv[4:]]
f=region+'.gltf'; g=json.loads(p.read(f)); buf={}
def acc(i):
    a=g['accessors'][i]; v=g['bufferViews'][a['bufferView']]; u=g['buffers'][v['buffer']]['uri']
    if u not in buf: buf[u]=p.read(u)
    n={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]; t={5126:'f4',5123:'u2',5125:'u4',5121:'u1'}[a['componentType']]
    o=v.get('byteOffset',0)+a.get('byteOffset',0)
    return np.frombuffer(buf[u],t,a['count']*n,o).reshape(-1,n)
tri=[];names=[];uvs=[]
for me in g['meshes']:
    for pr in me['primitives']:
        pos=acc(pr['attributes']['POSITION']).astype('f8'); idx=acc(pr['indices']).reshape(-1,3); uv=acc(pr['attributes']['TEXCOORD_0'])
        tri.append(pos[idx]); uvs.append(uv[idx]); names+= [g['materials'][pr['material']]['name']]*len(idx)
tri=np.concatenate(tri); uvs=np.concatenate(uvs); names=np.array(names)
tri=tri*[1,1,1]  # as stored
eye=np.array([0,4.5,-23.]); fw=-eye/np.linalg.norm(eye); right=np.array([1.,0,0]); up=np.cross(fw,right); dist=np.linalg.norm(eye)
for flip in (1,):
  t=tri.copy(); t[:,:,0]+=gx
  for (sx,sy) in pts:
    # scene canvas: 1920x720 at top; anchor x 960, vertical anchor 40px above bottom
    w=W/dist; h=w*.375; hx=(sx/1920-.5)*w; hy=((720-sy)/720-40/720)*h
    d=fw+right*hx+up*hy; d/=np.linalg.norm(d)
    a,b,c=t[:,0],t[:,1],t[:,2]; e1=b-a;e2=c-a; pv=np.cross(d,e2); det=(e1*pv).sum(1); ok=np.abs(det)>1e-9
    inv=np.where(ok,1/np.where(ok,det,1),0); s=eye-a; u=(s*pv).sum(1)*inv; q=np.cross(s,e1); v=(q@d)*inv; tt=(e2*q).sum(1)*inv
    hit=np.where(ok&(u>=0)&(v>=0)&(u+v<=1)&(tt>0))[0]; hit=hit[np.argsort(tt[hit])]
    print('point',sx,sy)
    for i in hit[:9]:
        P=eye+d*tt[i]; n=np.cross(e1[i],e2[i]); n/=np.linalg.norm(n)+1e-12; tuv=uvs[i][0]*(1-u[i]-v[i])+uvs[i][1]*u[i]+uvs[i][2]*v[i]
        print('   %-16s at x %.2f y %.2f z %.2f  normal %s facing %s uv %.2f %.2f tri y %.2f..%.2f z %.2f..%.2f'%(names[i],P[0]-gx,P[1],P[2],n.round(1),'front' if (n@d)>0 else 'back',tuv[0],tuv[1],tri[i][:,1].min(),tri[i][:,1].max(),tri[i][:,2].min(),tri[i][:,2].max()))
