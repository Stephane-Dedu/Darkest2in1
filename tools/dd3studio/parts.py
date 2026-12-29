"""A figure in pieces. Each piece of the drawing becomes its own closed volume at its own depth.

The list beside the picture (name.parts.json) runs from the nearest piece to the farthest. Coordinates are pixels.
  name    for the record
  shape   one or more outlines. Draw them generously: a pixel belongs to the first piece that claims it, and where a
          nearer piece covers this one, the piece carries on underneath.
  z       how far toward the viewer its middle lies, in pixels
  thick   fullness of a round piece, 1 is as deep as it is wide
  half    a limit to the half thickness of a round piece, in pixels
  slab    [half thickness, edge] in pixels, for boards and plates
  lean    [per pixel to the right, per pixel down] change of z
  back    "plain" for a piece whose reverse must not repeat its front, such as a face
The piece marked "rest" also takes whatever nobody claimed."""
import json
import numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as ndi
from relief import solid,sheet
from ink import skin

def region(shape,size):
    m=Image.new('1',size)
    d=ImageDraw.Draw(m)
    for line in shape if isinstance(shape[0][0],(list,tuple)) else [shape]:d.polygon([tuple(q) for q in line],fill=1)
    return np.asarray(m)

def split(a,spec):
    """Per piece: its visible pixels, and those including what lies hidden under nearer pieces."""
    ink=a[:,:,3]>115
    size=a.shape[1::-1]
    areas=[region(s['shape'],size) for s in spec]
    owner=np.full(ink.shape,-1)
    for i,m in enumerate(areas):owner[(owner<0)&m&ink]=i
    rest=next((i for i,s in enumerate(spec) if s.get('rest')),len(spec)-1)
    owner[(owner<0)&ink]=rest
    # Crumbs a rough outline leaves behind go to the neighbour they touch most
    for i in range(len(spec)):
        l,n=ndi.label(owner==i,np.ones((3,3)))
        sizes=np.bincount(l.ravel())
        for j in range(1,n+1):
            if sizes[j]<420 and sizes[j]<sizes[1:].max():
                c=l==j
                ring=ndi.binary_dilation(c,iterations=2)&~c&ink
                if ring.any():owner[c]=np.bincount(owner[ring]).argmax()
    return [(owner==i,(owner==i)|(areas[i]&ink&(owner>=0)&(owner<i))) for i in range(len(spec))]

def assemble(art,spec,resolution=150,back='mirror'):
    a=np.asarray(art)
    cell=max(a.shape[:2])/resolution
    P,F,U,S,sheets=[],[],[],[],[]
    base=0
    for s,(seen,whole) in zip(spec,split(a,spec)):
        if seen.sum()<60:raise ValueError(s['name']+" covers nothing.")
        box=ndi.find_objects(whole.astype(int))[0]
        pad=round(cell*3)
        y0,x0=box[0].start-pad,box[1].start-pad
        h,w=box[0].stop+pad-y0,box[1].stop+pad-x0
        crop=np.zeros((h,w,4),'uint8')
        sl=(slice(pad,h-pad),slice(pad,w-pad))
        near=ndi.distance_transform_edt(~seen,return_indices=True,return_distances=False)
        colour=a[near[0],near[1],:3].astype(float)
        hidden=(whole&~seen)[box]
        colour=colour[box]
        if hidden.any():colour[hidden]=skin(colour.astype('uint8'),whole[box],seen[box])[hidden]
        crop[sl]=np.dstack([colour,whole[box]*255]).astype('uint8')
        piece=Image.fromarray(crop)
        slab=[v/cell for v in s['slab']] if 'slab' in s else None
        p,f,uv,shade=solid(piece,None,s.get('thick',1.),max(w,h)/cell,slab,s['half']/cell if 'half' in s else None)
        gw,gh=max(10,round(w/cell)),max(10,round(h/cell))
        x=(p[:,0]+.5)*w/gw+x0
        y=(-p[:,1]+.5)*h/gh+y0
        cx,cy=(box[1].start+box[1].stop)/2,(box[0].start+box[0].stop)/2
        lx,ly=s.get('lean',(0,0))
        z=p[:,2]*cell+s.get('z',0)+(x-cx)*lx+(y-cy)*ly
        P.append(np.c_[x,-y,z]);F.append(f+base);U.append(uv);S.append(shade)
        sheets.append(sheet(piece,s.get('back',back)))
        base+=len(p)
        print(f"  {s['name']}: {len(p)} vertices",flush=True)
    # Shelves, tallest first
    width=2048
    order=sorted(range(len(sheets)),key=lambda i:-sheets[i].shape[0])
    spot={};x=y=row=0
    for i in order:
        h,w=sheets[i].shape[:2]
        if x+w>width:x,y,row=0,y+row+2,0
        spot[i]=x,y;x+=w+2;row=max(row,h)
    height=y+row
    side=2048 if height<=2048 else int(np.ceil(height/4)*4)
    atlas=np.zeros((side,width,3),'uint8')
    for i,(x,y) in spot.items():
        h,w=sheets[i].shape[:2]
        atlas[y:y+h,x:x+w]=sheets[i]
        U[i]=(U[i]*[w,h]+[x,y])/[width,side]
    p=np.vstack(P)
    p=p-[(p[:,0].max()+p[:,0].min())/2,p[:,1].min(),0]
    return p*2.15/max(a.shape[:2]),np.vstack(F),np.vstack(U),np.concatenate(S),atlas
