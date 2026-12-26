import numpy as np
from PIL import Image
def load(n): return np.asarray(Image.open(f'/home/user/art/luts/{n}.png').convert('RGB'))
def apply(L,c,flip=True):
    """c: uint8 rgb (sRGB) array; L: strip N*N x N."""
    N=L.shape[0]; x=np.asarray(c,float)/255*(N-1); T=(L[::-1] if flip else L).reshape(N,N,N,3).astype(float)  # rows g, tiles b, columns r
    i=np.clip(np.floor(x).astype(int),0,N-2); f=x-i; out=0
    for dr in (0,1):
        for dg in (0,1):
            for db in (0,1):
                w=(f[...,0] if dr else 1-f[...,0])*(f[...,1] if dg else 1-f[...,1])*(f[...,2] if db else 1-f[...,2]); out=out+w[...,None]*T[i[...,1]+dg,i[...,2]+db,i[...,0]+dr]
    return out
