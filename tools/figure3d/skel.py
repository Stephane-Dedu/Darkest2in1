"""Mesh2Motion's human skeleton and clips in numpy: world matrices at any moment, with bones made longer or shorter."""
import json, os, numpy as np
import paths
D=json.load(open(os.path.join(paths.WORK,'clips.json')))
B=D['bones']; NAMES=[b['name'] for b in B]; IX={n:i for i,n in enumerate(NAMES)}
PAR=[IX[b['parent']] if b['parent'] else -1 for b in B]
T0=np.array([b['t'] for b in B]); R0=np.array([b['r'] for b in B])
def qm(q):
    x,y,z,w=np.moveaxis(np.asarray(q,float),-1,0)
    return np.stack([np.stack([1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],-1),np.stack([2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],-1),np.stack([2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)],-1)],-2)
def qmul(a,b):
    a,b=np.asarray(a,float),np.asarray(b,float); ax,ay,az,aw=np.moveaxis(a,-1,0); bx,by,bz,bw=np.moveaxis(b,-1,0)
    return np.stack([aw*bx+ax*bw+ay*bz-az*by,aw*by-ax*bz+ay*bw+az*bx,aw*bz+ax*by-ay*bx+az*bw,aw*bw-ax*bx-ay*by-az*bz],-1)
def slerp(a,b,f):
    d=(a*b).sum(); b=b*(1 if d>=0 else -1); d=min(1,abs(d))
    if d>.9995: r=a+(b-a)*f
    else:
        t=np.arccos(d); r=(np.sin((1-f)*t)*a+np.sin(f*t)*b)/np.sin(t)
    return r/np.linalg.norm(r)
def sample(track,t,w):
    ti=np.asarray(track['times']); v=np.asarray(track['values']).reshape(-1,w)
    if t<=ti[0]: return v[0]
    if t>=ti[-1]: return v[-1]
    k=np.searchsorted(ti,t,'right')-1; f=(t-ti[k])/(ti[k+1]-ti[k])
    return slerp(v[k],v[k+1],f) if w==4 else v[k]+(v[k+1]-v[k])*f
def local(clip,t):
    """local rotations and the pelvis' place"""
    tr=D['clips'][clip]['tracks']; R=R0.copy(); P=T0.copy()
    for i,n in enumerate(NAMES):
        k=n+'.quaternion'
        if k in tr: R[i]=sample(tr[k],t,4)
    if 'pelvis.position' in tr: P[IX['pelvis']]=sample(tr['pelvis.position'],t,3)
    return R,P
def world(R,P):
    M=np.zeros((len(B),4,4)); m=qm(R)
    for i in range(len(B)):
        L=np.eye(4); L[:3,:3]=m[i]; L[:3,3]=P[i]
        M[i]=M[PAR[i]]@L if PAR[i]>=0 else L
    return M
