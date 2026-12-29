"""Ink by example. New skin is quilted from pieces of an existing drawing, so the strokes stay the artist's own."""
import numpy as np
from scipy import ndimage as ndi

def luma(rgb):return np.asarray(rgb)[:,:,:3].astype('f')@np.array([.299,.587,.114],'f')

def skin_only(rgb,solid):
    """Leave out eyes, teeth and highlights: anything bright whose hue is not the body's."""
    rgb=np.asarray(rgb)[:,:,:3].astype('f')
    lum=luma(rgb)
    chroma=rgb/np.maximum(rgb.sum(2,keepdims=True),1)
    bright=solid&(lum>np.percentile(lum[solid],55))
    body=np.median(chroma[bright],0)
    odd=(np.abs(chroma-body).sum(2)>.13)&(lum>38)&solid
    return solid&~ndi.binary_dilation(ndi.binary_opening(odd,iterations=1),iterations=5)

class Ink:
    """Square samples of one drawing. 1 is bare paint, 0 is solid ink."""
    def __init__(self,rgb,solid,patch=40,count=7000,seed=7,value=None,ok=None):
        if value is None:
            lum=luma(rgb)
            ok=skin_only(rgb,solid)
            value=np.clip(lum/np.percentile(lum[ok],88),0,1.1)
        size=patch
        whole=ndi.minimum_filter(ok,size=size,origin=-(size//2))&True
        whole[-size:]=False;whole[:,-size:]=False
        spots=np.argwhere(whole)
        if len(spots)<60:raise ValueError("Too little plain skin to learn the ink from.")
        rng=np.random.default_rng(seed)
        out=[]
        for n,i in enumerate(rng.integers(len(spots),size=count)):
            y,x=spots[i]
            w=value[y:y+size,x:x+size]
            if n%2:w=w[:,::-1]
            out.append(np.rot90(w,(0,0,0,2)[n//2%4]))
        self.patch=size
        bank=np.stack(out).astype('f')
        # Even washes of a second colour are neither paint nor ink
        m,d=bank.mean((1,2)),bank.std((1,2))
        flat=(d<.13)&(m>.17)&(m<.72)
        wash=((bank>.17)&(bank<.45)).mean((1,2))>.42
        self.bank=bank[~(flat|wash)]
        if len(self.bank)<40:raise ValueError("Too little ink to learn from.")
        self.tone=self.bank.mean((1,2))
        # Tone of each quarter, so a shadow falls on the right side of a sample
        h=size//2
        self.quarters=np.stack([self.bank[:,a:a+h,b:b+h].mean((1,2)) for a in (0,h) for b in (0,h)],1)

    def quilt(self,guide,solid,follow=.55,seed=3):
        """guide: the wanted tone, 0 to 1. Pieces are cut along the line where they differ least."""
        s=self.patch;o=max(4,round(s*.36));step=s-o
        H,W=guide.shape
        gh=(int(np.ceil((H-o)/step)))*step+o;gw=(int(np.ceil((W-o)/step)))*step+o
        gh,gw=max(gh,s),max(gw,s)
        g=np.pad(guide,((0,gh-H),(0,gw-W)),mode='edge').astype('f')
        m=np.pad(solid,((0,gh-H),(0,gw-W)))
        # The guide is a wish. Bring its spread inside what the drawing holds.
        out=np.zeros((gh,gw),'f')
        rng=np.random.default_rng(seed)
        half=s//2
        used=np.zeros(len(self.bank),'f')
        for y in range(0,gh-s+1,step):
            for x in range(0,gw-s+1,step):
                if not m[y:y+s,x:x+s].any():continue
                want=np.array([g[a:a+half,b:b+half].mean() for a in (y,y+half) for b in (x,x+half)],'f')
                cost=follow*((self.quarters-want)**2).sum(1)*s*s/4+used
                old=out[y:y+s,x:x+s]
                left=x>0 and m[y:y+s,max(0,x-step):x].any()
                above=y>0 and m[max(0,y-step):y,x:x+s].any()
                if left:cost=cost+((self.bank[:,:,:o]-old[:,:o])**2).sum((1,2))
                if above:cost=cost+((self.bank[:,:o]-old[:o])**2).sum((1,2))
                best=np.argpartition(cost,6)[:6]
                i=rng.choice(best[cost[best]<=cost[best].min()*1.12+1e-6])
                used[i]+=s*s*.02
                new=self.bank[i]
                take=np.ones((s,s),'f')
                if left:take=np.minimum(take,cut((new[:,:o]-old[:,:o])**2,s))
                if above:take=np.minimum(take,cut(((new[:o]-old[:o])**2).T,s).T)
                out[y:y+s,x:x+s]=old*(1-take)+new*take
        return out[:H,:W]

def cut(err,s):
    """Cheapest path down the shared strip. Returns 1 where the new piece shows."""
    h,o=err.shape
    e=err.copy()
    for r in range(1,h):
        p=np.pad(e[r-1],1,constant_values=np.inf)
        e[r]+=np.minimum(np.minimum(p[:-2],p[1:-1]),p[2:])
    keep=np.ones((h,s),'f')
    c=int(e[-1].argmin())
    for r in range(h-1,-1,-1):
        keep[r,:o]=np.clip(np.arange(o)-c+.5,0,1)
        if r:
            lo=max(0,c-1)
            c=lo+int(e[r-1,lo:c+2].argmin())
    return keep

def colour(value,base,ink=(11,5,14)):
    """Flat paint with one shadow tone and solid ink. No airbrush."""
    v=value[:,:,None]
    base=np.asarray(base,float)
    ink=np.asarray(ink,float)
    shadow=base*[.52,.36,.46]+[6,0,8]
    t=np.clip((v-.16)/.20,0,1)
    out=ink+(shadow-ink)*t
    t=np.clip((v-.46)/.20,0,1)
    out=out+(base-out)*t
    return np.clip(out+np.clip(v-.92,0,.2)*base*.5,0,255)

def skin(front,solid,known=None):
    """A reverse without a face: the drawing's own ink over its local colours, so a coat stays a coat.
    known: where the drawing can be trusted, when the rest of solid has to be made up from it."""
    from PIL import Image
    H,W=solid.shape
    def fit(limit):
        k=min(1,limit/max(H,W))
        return max(8,round(W*k)),max(8,round(H*k))
    size=fit(900)
    small=np.asarray(Image.fromarray(front).resize(size,Image.Resampling.LANCZOS))
    mask=np.asarray(Image.fromarray(solid).resize(size))
    # The brighter colour of each neighbourhood. Eyes, teeth and strokes are too small to win it.
    tiny=np.asarray(Image.fromarray(front).resize(fit(220),Image.Resampling.BOX))
    sure=None
    if known is not None:
        sure=np.asarray(Image.fromarray(known).resize(tiny.shape[1::-1]))
        near=ndi.distance_transform_edt(~sure,return_indices=True,return_distances=False)
        tiny=tiny[near[0],near[1]]
    window=max(5,round(max(tiny.shape)*.085))
    base=np.stack([ndi.percentile_filter(tiny[:,:,i],70,size=window) for i in range(3)],2)
    base=np.stack([ndi.gaussian_filter(base[:,:,i].astype('f'),1.2) for i in range(3)],2)
    if sure is not None and not sure.all():
        # Paint, not ink, decides the colour of what is made up
        weight=np.where(sure,np.clip(luma(base)-22,0,None),0)
        wide=sum(k*np.stack([ndi.gaussian_filter(base[:,:,i]*weight,g) for i in range(3)],2) for g,k in ((6,1),(20,.2),(90,.05)))
        total=sum(k*ndi.gaussian_filter(weight,g) for g,k in ((6,1),(20,.2),(90,.05)))
        made=wide/np.maximum(total,1e-3)[:,:,None]
        t=np.clip(ndi.distance_transform_edt(~sure)/3,0,1)[:,:,None]
        base=base*(1-t)+made*t
    base=np.asarray(Image.fromarray(base.clip(0,255).astype('uint8')).resize(size,Image.Resampling.BICUBIC)).astype('f')
    lum,local=luma(small),luma(base)
    value=np.clip(lum/np.maximum(local,45),0,1.1)
    ok=mask&~ndi.binary_dilation(lum>local*1.35+12,iterations=5)
    trust=mask
    if known is not None:
        trust=np.asarray(Image.fromarray(known).resize(size))
        ok&=trust
    sigma=max(size)*.03
    light=ndi.gaussian_filter(np.where(trust,value,0),sigma)/np.maximum(ndi.gaussian_filter(trust.astype('f'),sigma),.01)
    light=np.where(ndi.gaussian_filter(trust.astype('f'),sigma)<.25,.72,light)
    edge=ndi.distance_transform_edt(mask)/max(size)
    guide=np.clip(.22+.68*light,.2,.93)*np.clip(.42+edge*7,0,1)
    try:
        sample=Ink(None,None,patch=max(16,round(max(size)*.042)),value=value,ok=ok)
        v=sample.quilt(guide,ndi.binary_dilation(mask,iterations=6))
    except ValueError:
        v=np.clip(guide+.1,0,1)
    out=colour(v,base)*np.clip(.62+edge*4,0,1)[:,:,None]
    return np.asarray(Image.fromarray(out.astype('uint8')).resize((W,H),Image.Resampling.LANCZOS))
