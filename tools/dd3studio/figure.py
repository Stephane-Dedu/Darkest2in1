"""One of DD1's own figures in 3D: its .skel, .atlas and .png, moved by its own bones.

Every part of the sheet becomes a closed volume. It follows the flat part it was made from, so any pose the skeleton can
take, the volume takes too. NAME.figure.json says what a drawing cannot: how near each part lies and how the figure strikes.
  parts   per slot: drape (lies on everything put on before it, z more; "stiff" does not bend), twin (middle depth to mirror
          a second copy about, no farther out than reach), like and dye (see borrow), z (toward the viewer), half (most half thickness), slab, thick, lean, back, cut, skip. See parts.py
  poses   thirteen: rest, inhale, draw back, drive, strike, follow through, gather, second strike, settle, flinch, recoil,
          sag, collapse. at: seconds into the figure's own idle. bones: name to {rot,x,y} on top of it.
          turn: degrees the upper body turns to the viewer. fall: degrees the whole figure tips. sink, slide: units
Writes NAME.glb and NAME.html to look at, NAME.bin and NAME.png in the form the mod reads (DD3P)."""
import json,struct,sys
from pathlib import Path
import numpy as np
from PIL import Image
from relief import solid,sheet,png
from spine import Skeleton,atlas,region_picture
from places import OUTPUT

LIMIT=65535
def tuples(q):return q if isinstance(q[0][0],(list,tuple)) else [q]

def bind(q,uv,tri):
    """Weights of the flat mesh's corners for points of the picture. Points just outside stretch the nearest triangle."""
    A,B,C=(uv[tri[:,i]] for i in range(3))
    d=(B-A)[:,0]*(C-A)[:,1]-(B-A)[:,1]*(C-A)[:,0]
    ok=np.abs(d)>1e-3
    tri,A,B,C,d=tri[ok],A[ok],B[ok],C[ok],d[ok]
    who=np.zeros(len(q),int);W=np.zeros((len(q),3))
    for s in range(0,len(q),2000):
        p=q[s:s+2000,None]-A[None]
        u=(p[...,0]*(C-A)[:,1]-p[...,1]*(C-A)[:,0])/d
        v=((B-A)[:,0]*p[...,1]-(B-A)[:,1]*p[...,0])/d
        w=np.stack([1-u-v,u,v],-1)
        # Distance outside, not weight: a sliver must not win by its thinness
        c=np.clip(w,0,None);c/=c.sum(-1,keepdims=True)
        near=c[...,0:1]*A+c[...,1:2]*B+c[...,2:]*C
        i=(((near-q[s:s+2000,None])**2).sum(-1)+1e-6*np.abs(np.clip(w,None,0)).sum(-1)).argmin(1)
        r=np.arange(len(i))
        who[s:s+2000]=i;W[s:s+2000]=np.clip(w[r,i],-1.5,2.5);W[s:s+2000]/=W[s:s+2000].sum(1,keepdims=True)
    return tri[who],W

def borrow(art,fig,o,solid):
    """A reverse for a part the artist left black: another part's strokes, over the colour "dye"."""
    from ink import Ink,colour,luma,ndi
    key=next(q['att'] for q in fig.sk.slots if q['name']==o['like'])
    pic=np.asarray(region_picture(art,fig.regions[key]))
    near=ndi.distance_transform_edt(pic[:,:,3]<200,return_indices=True,return_distances=False)
    rgb=pic[near[0],near[1],:3];l=luma(rgb);ok=(pic[:,:,3]>200)
    pool=ndi.binary_opening(l<24,iterations=5)
    value=np.clip(l/np.maximum(ndi.percentile_filter(l,75,size=31),40),0,1.1)
    bank=Ink(None,None,patch=22,count=5000,value=value,ok=ok&~ndi.binary_dilation(pool,iterations=2))
    edge=ndi.distance_transform_edt(solid);k=max(solid.shape)
    y=np.mgrid[:solid.shape[0],:solid.shape[1]][0]/solid.shape[0]
    guide=np.clip(.80-.25*y,0,1)*np.clip(.35+edge/k*7,0,1)
    v=bank.quilt(guide,ndi.binary_dilation(solid,iterations=5))
    return (colour(v,o['dye'])*np.clip(.5+edge/k*5,0,1)[:,:,None]).astype('uint8')

class Ground:
    """How far the parts put on so far reach toward the viewer, over the resting figure."""
    CELL=3.;SIZE=700
    def __init__(g):g.h=np.full((g.SIZE,g.SIZE),-np.inf)
    def at(g,q):return np.clip((q/g.CELL+[g.SIZE/2,g.SIZE/6]).round().astype(int),0,g.SIZE-1).T
    def add(g,q,z,f):
        from scipy import ndimage as ndi
        new=np.full(g.h.shape,-np.inf)
        for w in ((1,0,0),(0,1,0),(0,0,1),(.5,.5,0),(0,.5,.5),(.5,0,.5),(.34,.33,.33)):
            x,y=g.at(sum(k*q[f[:,j]] for j,k in enumerate(w)));np.maximum.at(new,(y,x),sum(k*z[f[:,j]] for j,k in enumerate(w)))
        g.h=np.maximum(g.h,ndi.grey_closing(np.where(np.isfinite(new),new,-999.),size=3)-np.where(ndi.binary_closing(np.isfinite(new),iterations=1),0,np.inf))
    def under(g,q):
        from scipy import ndimage as ndi
        ok=np.isfinite(g.h)
        if not ok.any():return np.zeros(len(q))
        near=ndi.distance_transform_edt(~ok,return_indices=True,return_distances=False)
        h=g.h[near[0],near[1]]
        # Cloth bridges a hollow and does not follow every wrinkle
        h=ndi.gaussian_filter(ndi.maximum_filter(h,size=7),2.2)
        x,y=(q/g.CELL+[g.SIZE/2,g.SIZE/6]).T
        return ndi.map_coordinates(h,[y,x],order=1,mode='nearest')

class Figure:
    def __init__(s,stem,spec,cell=5.4):
        s.spec=spec
        stem=Path(stem)
        s.sk=Skeleton(stem.with_name(stem.name+'.skel').read_bytes())
        s.regions=atlas(stem.with_name(stem.name+'.atlas').read_text('utf-8'))
        art=Image.open(stem.with_name(stem.name+'.png')).convert('RGBA')
        s.items=[];sheets=[];s.F=[];U=[];base=0
        pose=s.sk.pose()
        ground=Ground()
        for i,q in enumerate(s.sk.slots):
            o=spec['parts'].get(q['name'],{})
            a=s.sk.attachment(i,q['att']) if q['att'] else None
            if not a or a['type']==1 or o.get('skip') or q['name'] in('shadow','glow') or a['path'] not in s.regions:continue
            r=s.regions[a['path']]
            pic=np.asarray(region_picture(art,r)).copy()
            H,W=pic.shape[:2]
            if 'cut' in o:
                from parts import region
                pic[region(tuples(o['cut']),(W,H)),3]=0
            c=min(cell*o.get('coarse',1),max(2.2,min(W,H)/8))
            pad=round(c*3)
            big=np.zeros((H+2*pad,W+2*pad,4),'uint8');big[pad:-pad,pad:-pad]=pic
            piece=Image.fromarray(big);h,w=big.shape[:2]
            slab=[v/c for v in o['slab']] if 'slab' in o else None
            p,f,uv,_=solid(piece,None,o.get('thick',1.),max(w,h)/c,slab,o['half']/c if 'half' in o else None)
            gw,gh=max(10,round(w/c)),max(10,round(h/c))
            x=(p[:,0]+.5)*w/gw-pad;y=(-p[:,1]+.5)*h/gh-pad
            lx,ly=o.get('lean',(0,0))
            cu,cp,ct=s.sk.corners(a,r,i,pose[0],pose[2],q['att'])
            idx,wt=bind(np.c_[x,y],cu*[W,H],ct)
            z=p[:,2]*c+(x-W/2)*lx+(y-H/2)*ly
            flat=(cp[idx]*wt[:,:,None]).sum(1)
            low=o.get('z',0 if o.get('drape') else i*2.)
            if o.get('drape'):
                low=ground.under(flat)+low-np.percentile(z,8)*.8
                if o['drape']=='stiff':low=np.full(len(z),np.median(low))
            own=z;z=own+low
            ground.add(flat,z,f)
            s.items.append(dict(slot=i,a=a,r=r,key=q['att'],idx=idx,w=wt,z=z,name=q['name'],n=len(p)))
            s.F.append(f+base);U.append(uv);base+=len(p)
            if 'twin' in o:
                # The same part once more on the far side, such as hair that falls over both cheeks
                s.items.append(dict(s.items[-1],z=2*o['twin']-own-np.minimum(low,o.get('reach',999))));s.F.append(f[:,::-1]+base);U.append(None);base+=len(p)
            paint=sheet(piece,o.get('back','mirror'))
            if 'like' in o:paint[:,w:]=borrow(art,s,o,big[:,:,3]>115)
            sheets.append(paint)
        s.F=np.vstack(s.F)
        s.atlas,V=pack(sheets,[u for u in U if u is not None]);V=iter(V);last=None
        for i,u in enumerate(U):
            last=next(V) if u is not None else last
            U[i]=last
        s.uv=np.vstack(U)
        if base>LIMIT:raise ValueError(f'{base} corners. The mod takes {LIMIT}: raise "cell".')
        rest=s.world(pose)
        s.top=rest[:,1].max()-rest[:,1].min()
        s.floor=rest[:,1].min()
        s.mid=spec.get('middle',float(rest[:,0].max()+rest[:,0].min())/2)
    def world(s,pose):
        B,att,D=pose;out=[]
        for t in s.items:
            _,P,_=s.sk.corners(t['a'],t['r'],t['slot'],B,D,t['key'])
            out.append(np.c_[(P[t['idx']]*t['w'][:,:,None]).sum(1),t['z']])
        return np.vstack(out)
    def take(s,k):
        """Runtime coordinates: faces left, feet at 0, the height of the resting figure is 1, near is negative z."""
        e=s.spec['poses'][k]
        idle=e.get('anim',next(iter(s.sk.anims)))
        nudge={}
        for b,q in e.get('bones',{}).items():nudge[b]=q if isinstance(q,dict) else {'rot':q}
        p=s.world(s.sk.pose(idle,e.get('at',0.),nudge))
        p[:,0]-=s.mid;p[:,1]-=s.floor
        h=s.top
        t=e.get('turn',0)
        if t:
            lo,hi=s.spec.get('waist',[.15,.45])
            w=np.clip((p[:,1]/h-lo)/(hi-lo),0,1);w=w*w*(3-2*w)
            a=np.radians(t)*w;x,z=p[:,0].copy(),p[:,2].copy()
            p[:,0]=x*np.cos(a)-z*np.sin(a);p[:,2]=x*np.sin(a)+z*np.cos(a)
        t=np.radians(e.get('fall',0))
        if t:
            cx=e.get('pivot',0);x,y=p[:,0]-cx,p[:,1].copy()
            p[:,0]=x*np.cos(t)-y*np.sin(t)+cx;p[:,1]=x*np.sin(t)+y*np.cos(t)
        p[:,0]+=e.get('slide',0);p[:,1]-=e.get('sink',0)
        if e.get('flat'):p[:,1]*=e['flat']
        # Nothing goes through the floor
        soft=.045*h;y=p[:,1]
        if e.get('ground'):p[:,1]=np.where(y<soft,soft*np.exp(np.clip((y-soft)/soft,-12,0)),y)
        return p*[-1,1,-1]/h
    def frames(s):
        f=np.stack([s.take(k) for k in range(13)]).astype('<f4')
        if not np.isfinite(f).all() or np.abs(f).max()>4:raise ValueError('A pose is out of bounds.')
        return f

def pack(sheets,U,width=2048):
    for k in (1.,.92,.85,.78,.7,.62,.55):
        im=[a if k==1 else np.asarray(Image.fromarray(a).resize((max(4,round(a.shape[1]*k)),max(4,round(a.shape[0]*k))),Image.Resampling.LANCZOS)) for a in sheets]
        spot={};x=y=row=0
        for i in sorted(range(len(im)),key=lambda i:-im[i].shape[0]):
            h,w=im[i].shape[:2]
            if x+w>width:x,y,row=0,y+row+2,0
            if w>width:y=9999
            spot[i]=x,y;x+=w+2;row=max(row,h)
        if y+row<=width:break
    else:raise ValueError('The paint does not fit one sheet.')
    out=np.zeros((width,width,3),'uint8');V=[]
    for i,(x,y) in spot.items():
        h,w=im[i].shape[:2];out[y:y+h,x:x+w]=im[i]
    for i,u in enumerate(U):
        h,w=im[i].shape[:2];V.append((u*[w,h]+spot[i])/width)
    print(f'  paint at {k:.0%} of the drawing')
    return out,V

# Roughly what the mod plays (Core/Dd1/BossLife.cs): the wind-up, the blow, the wait for the camera and the way home.
# The game adds what a clip of whole poses cannot hold: loose parts that come late, and the throw of a blow.
CLIPS={'Idle':[(0,0),(1.3,1),(3.1,0)],
 'Strike':[(0,0),(.32,2),(.75,2),(.80,3),(.83,4),(.92,4),(1.05,5),(1.75,5),(2.05,2),(2.45,0)],
 'Second strike':[(0,0),(.36,6),(.80,6),(.88,7),(1.0,7),(1.75,7),(2.03,8),(2.45,0)],
 'Hurt':[(0,0),(.09,0),(.17,9),(.45,9),(.95,10),(1.55,0)],'Death':[(0,0),(.09,0),(.17,9),(.40,10),(.95,11),(1.32,12),(1.7,12)]}

def save_bin(path,uv,f,frames):
    n,t=len(uv),len(f)
    if t>150000:raise ValueError('Too many triangles.')
    # The export is mirrored, so the winding turns with it
    with open(path,'wb') as b:
        b.write(struct.pack('<4sIIII',b'DD3P',1,n,t,13))
        b.write((np.clip(uv,0,1)*[1,-1]+[0,1]).clip(0,1).astype('<f4').tobytes());b.write(f[:,::-1].astype('<u2').tobytes());b.write(frames.tobytes())

def save_glb(path,uv,f,frames,image,name,clips):
    data=bytearray();views=[];acc=[]
    def view(raw):
        data.extend(bytes(-len(data)%4));views.append(dict(buffer=0,byteOffset=len(data),byteLength=len(raw)));data.extend(raw);return len(views)-1
    def arr(a,d,integer=False):
        a=np.ascontiguousarray(a,'<u4' if integer else '<f4').reshape(-1,d)
        acc.append(dict(bufferView=view(a.tobytes()),componentType=5125 if integer else 5126,count=len(a),type=['','SCALAR','VEC2','VEC3'][d],min=a.min(0).tolist(),max=a.max(0).tolist()));return len(acc)-1
    P=frames*[2.15,2.15,-2.15]
    prim=dict(attributes=dict(POSITION=arr(P[0],3),TEXCOORD_0=arr(uv,2)),indices=arr(f,1,True),material=0,targets=[dict(POSITION=arr(q-P[0],3)) for q in P[1:]])
    anims=[]
    for label,keys in clips.items():
        t=np.arange(0,keys[-1][0]+1/60,1/30);W=np.zeros((len(t),13))
        for r,x in enumerate(t):
            j=min(next((j for j in range(1,len(keys)) if x<keys[j][0]),len(keys)-1),len(keys)-1)
            (a,m),(b,n)=keys[j-1],keys[j];q=np.clip((x-a)/(b-a),0,1)
            if 3 not in(m,n):q=q*q*(3-2*q)
            W[r,m]+=1-q;W[r,n]+=q
        anims.append(dict(name=label,samplers=[dict(input=arr(t,1),output=arr(W[:,1:],1),interpolation='LINEAR')],channels=[dict(sampler=0,target=dict(node=0,path='weights'))]))
    im=view(image);data.extend(bytes(-len(data)%4))
    doc=dict(asset=dict(version='2.0',generator='DD3 Studio'),extensionsUsed=['KHR_materials_unlit'],scene=0,scenes=[dict(nodes=[0])],nodes=[dict(mesh=0,name=name)],
        meshes=[dict(name=name,primitives=[prim],weights=[0]*12)],materials=[dict(doubleSided=True,extensions={'KHR_materials_unlit':{}},pbrMetallicRoughness=dict(baseColorTexture=dict(index=0),metallicFactor=0,roughnessFactor=1))],
        textures=[dict(source=0)],images=[dict(mimeType='image/png',bufferView=im)],buffers=[dict(byteLength=len(data))],bufferViews=views,accessors=acc,animations=anims)
    meta=json.dumps(doc,separators=(',',':')).encode();meta+=b' '*(-len(meta)%4)
    Path(path).write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(meta)+len(data),len(meta),0x4e4f534a)+meta+struct.pack('<I4s',len(data),b'BIN\0')+data)

def build(spec_path,source,out):
    spec_path,out=Path(spec_path),Path(out)
    spec=json.loads(spec_path.read_text('utf-8'));name=spec['name']
    fig=Figure(source,spec,spec.get('cell',5.4))
    frames=fig.frames();image=png(fig.atlas)
    out.mkdir(parents=True,exist_ok=True)
    save_bin(out/(name+'.bin'),fig.uv,fig.F,frames)
    (out/(name+'.png')).write_bytes(image)
    names=spec.get('clips',{})
    save_glb(out/(name+'.glb'),fig.uv,fig.F,frames,image,name,{names.get(k,k):v for k,v in CLIPS.items()})
    from studio import viewer
    viewer(out/(name+'.glb'))
    print(f'{name}: {len(fig.uv)} corners, {len(fig.F)} triangles, {fig.top:.0f} units tall')
    return fig,frames

if __name__=='__main__':
    if len(sys.argv)<3:sys.exit('figure.py NAME.figure.json PATH/TO/monster.sprite.combat [folder]')
    build(sys.argv[1],sys.argv[2],sys.argv[3] if len(sys.argv)>3 else OUTPUT/Path(sys.argv[1]).name.split('.')[0])
