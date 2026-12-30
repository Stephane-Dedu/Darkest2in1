"""The quest map's valley drawn anew, as a preview: DD1's own map is the model, DD2's paint and light stay in it.

What it does with every dot of the picture (estate.py finds where in the valley it is): the ground of each region in its colour with short strokes, black strokes along the heights and down the
cliffs, a paved road from the Tangle's gate to the Sprawl, one sea from the pier to the Mountain with the sky's red on it, a thin bank of fog on the Shroud's water alone (the owner wants the map
clear, 26 December), and DD1's black trees at both sides of the whole view. It is reckoned from places in the valley, so that it can go into the pack's pages later: nothing writes them yet.

    DD1_MAP=<DD1>/campaign/town/quest_select/quest_select.background.png python quest_map.py <packs> out.png [valley | crypts | warrens | cove | weald | darkestdungeon]
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.interpolate import PchipInterpolator
from scipy.spatial import cKDTree

import estate
from fresh import linear, shown
from harsh import strokes

LUM=np.array([.2126,.7152,.0722],np.float32)
def bell(x,w): return np.exp(-np.abs(x/w)**2.2)
def smooth(a,lo,hi):
    t=np.clip((a-lo)/(hi-lo),0,1); return t*t*(3-2*t)
ROAD=[(5,58),(7,100),(7.1,126),(5.5,143),(4.4,152),(2.5,174),(0,190),(-1.5,205),(-.3,220),(5,234),(10,246),(9,258),(2,270),(-4.5,281),(-1,289),(3,300),(4.3,318),(4.3,340)]
SIDE=[(2.5,174),(10,176),(20,180),(30,183)]                       # to the pier
FARM=[(-1.5,205),(-14,206),(-26,204),(-38,200)]
def along(path,n=40):
    p=np.array(path,float)
    d=np.r_[0,np.cumsum(np.hypot(*np.diff(p,axis=0).T))]; t=np.linspace(0,d[-1],int(d[-1]*2)); return np.column_stack([PchipInterpolator(d,p[:,0])(t),PchipInterpolator(d,p[:,1])(t)]),t
def road(pos,mask):
    best=np.full(mask.sum(),1e9); way=np.zeros(mask.sum()); q=pos[mask][:,[0,2]]
    for path in (ROAD,SIDE,FARM):
        pts,t=along(path); d,i=cKDTree(pts).query(q); m=d<best; best[m]=d[m]; way[m]=t[i[m]]
    out=np.full(mask.shape,1e9); out[mask]=best; w=np.zeros(mask.shape); w[mask]=way; return out,w
def cells(u,v,seed=3):
    """Cobbles: distance to the border between two stones, 0 at the joint, and a number for each stone."""
    r=np.random.default_rng(seed).random((64,64,2)); iu,iv=np.floor(u).astype(int),np.floor(v).astype(int)
    d1=np.full(u.shape,9.); d2=d1.copy(); k=np.zeros(u.shape)
    for a in (-1,0,1):
        for b in (-1,0,1):
            c=r[(iv+b)%64,(iu+a)%64]; d=np.hypot(iu+a+.15+.7*c[...,0]-u,iv+b+.15+.7*c[...,1]-v)
            near=d<d1; d2=np.where(near,d1,np.minimum(d2,d)); k=np.where(near,c[...,0]*.6+c[...,1]*.4,k); d1=np.where(near,d,d1)
    return d2-d1,k
def shade(g,parts,eye,mist=True):
    raw,pos,nor,idx=g['raw'].astype(np.float32),g['pos'],g['nor'].astype(np.float32),g['idx']
    h,w=idx.shape; name=np.array([p.name for p in parts]+['none']); nm=lambda f: np.isin(idx,[i for i,p in enumerate(parts) if f(p.name)])
    c=linear(raw); lum=c@LUM; x,y,z=pos[...,0],pos[...,1],pos[...,2]
    V,U=np.mgrid[0:h,0:w].astype(np.float32); V*=1080/h; U*=1920/w
    sky=nm(lambda n:'Sky' in n); ridge=nm(lambda n:'Field' in n)
    ground=nm(lambda n:n.startswith('Painted.') and n.split('.')[1].isdigit() and not n.endswith('cut'))|ridge
    trees=nm(lambda n:n.startswith('Painted.') and n.endswith('cut')); mount=nm(lambda n:'darkestdungeon' in n)
    town=nm(lambda n:n.startswith('Town.'))&~mount
    water=ground&(np.abs(y-10)<.35)&(nor[...,1]>.98)&(z>170)&(x>10)
    far=ground&~water&(z>470)&(x>60)
    land=ground&~water&~far
    # ---- where one is
    farm=np.exp(-(((x+42)/62)**2+((z-212)/52)**2)**1.3); city=np.exp(-(((x-0)/125)**2+((z-352)/62)**2)**1.5)*smooth(y,34,42)
    wood=smooth(168-z,0,34)*np.exp(-np.abs(x/150)**4); cove=np.exp(-(((x-70)/62)**2+((z-212)/48)**2)**1.2)*smooth(26-y,0,6)
    # ---- the land, drawn anew: earth of its region, the old paint only as its grain
    m=land.astype(np.float32); s=11*w/1920
    base=cv2.GaussianBlur(lum*m,(0,0),s)/np.maximum(cv2.GaussianBlur(m,(0,0),s),1e-3)
    fine=cv2.GaussianBlur(lum,(0,0),1.0*w/1920)
    grain=np.clip(fine/np.maximum(base,1e-4),.25,2.4)
    broad=cv2.GaussianBlur(c*m[...,None],(0,0),s*1.6)/np.maximum(cv2.GaussianBlur(m,(0,0),s*1.6),1e-3)[...,None]
    rock=land&(((raw[...,2]>raw[...,0]*.88)&(raw[...,2]>raw[...,1]*.97)&(z>165))|(nor[...,1]<.62))
    rockm=cv2.GaussianBlur(rock.astype(np.float32),(0,0),1.6*w/1920)
    earth=np.zeros_like(c)+np.array([.120,.088,.055],np.float32)
    for k,col in ((farm,(.185,.098,.030)),(city,(.140,.060,.028)),(wood,(.030,.056,.036)),(cove,(.085,.090,.088))):
        earth=earth*(1-k[...,None])+np.array(col,np.float32)*k[...,None]
    stone=(np.array([.038,.033,.036],np.float32)*(.40+.95*np.clip((y-8)/32,0,1))[...,None])
    earth=earth*(1-rockm[...,None])+stone*rockm[...,None]
    # short strokes of grass and dirt, light and dark
    tuft=strokes(np.where(land,z*.9+y*1.6,0),np.where(land,x*1.0-z*.2,0),1.5,.42,61); patch=strokes(np.where(land,z*.5+y,0),np.where(land,x*.6,0),7.,4.5,71)
    tex=np.clip(grain,.45,2.2)**np.where(rock,1.7,.9)*np.where(rock,1.,(.62+.75*patch)*(1.12-.80*smooth(tuft,.60,.74)))
    body=earth*tex[...,None]
    # ---- the road
    d,t=road(pos,land); wide=1.85+.35*np.sin(t*.21)+.55*(strokes(t,d*0,5.,2.,81)-.5); on=smooth(wide-d,-.25,.35)*(1-rockm*.0)
    joint,num=cells(np.where(land,x,0)*1.55,np.where(land,z,0)*.80)
    cob=np.clip((joint-.07)/.10,0,1)*(.75+.5*num)
    pave=np.array([.125,.100,.078],np.float32)*(.16+.84*cob*(.35+.9*patch))[...,None]*(1-.45*wood[...,None])
    body=body*(1-on[...,None])+pave*on[...,None]
    rim=np.exp(-((d-wide)/.42)**2)
    # ---- light
    key=np.array([-.45,.62,-.64],np.float32); half=np.clip(nor@key,0,1)
    L=np.zeros_like(c)+np.array([.44,.39,.43],np.float32)
    def pool(cx,cz,rx,rz,col,much,cy=None,ry=30.):
        k=np.exp(-(((x-cx)/rx)**2+((z-cz)/rz)**2+(0 if cy is None else ((y-cy)/ry)**2))**1.05)*much
        return k[...,None]*np.array(col,np.float32)
    L=L+pool(-38,205,44,34,(1.7,1.12,.50),1.35)+pool(-24,200,20,16,(1.9,.55,.35),.9)
    L=L+pool(-2,330,78,34,(2.2,.95,.38),1.2)+pool(60,350,40,30,(2.0,.85,.35),.7)
    L=L+pool(66,205,46,36,(.72,1.12,1.25),1.25)+pool(38,182,16,10,(1.7,1.25,.7),.7)
    L=L+pool(6,88,30,30,(.60,1.5,1.12),1.0)+pool(-34,100,30,26,(.35,1.1,1.15),.9)+pool(50,100,34,26,(.35,1.1,1.05),.8)
    shade_=np.where(land,.28+1.05*half,1.)[...,None]
    out=body*L*shade_*1.75
    keep=np.where(rock,.35,.62)*(1-on)                                   # DD2's own light on it: its fires, its lanterns, the colour of its ground
    rich=broad/np.maximum((broad@LUM)[...,None],1e-4); rich=np.maximum(1+(rich-1)*1.12,0)*(broad@LUM)[...,None]
    out=out*(1-keep[...,None])*1.02+rich*tex[...,None]*shade_*1.75*keep[...,None]
    much=(L@LUM)*np.where(land,.28+1.05*half,1.)
    # ---- strokes: along the heights of the land, down the face of a cliff
    dist=np.maximum(g['dep'],60.); per=2015/dist                      # dots a unit
    lines=strokes(np.where(land,x*.9+z*.25,0),np.where(land,y*2.1+z*.42+np.sin(x*.07)*1.6,0),11.,1.05) if False else strokes(np.where(land,y*2.1+z*.42+np.sin(x*.07)*1.6,0),np.where(land,x*.9+z*.25,0),13.,.95)
    down=strokes(np.where(land,x*1.2+z*.6,0),np.where(land,y,0),7.,1.1)
    hatch=np.where(rock,down*.75+.25*lines,lines)
    edge=np.where(rock,.86,.70)*(.18+1.25*hatch)*(1-.75*on)
    ink=np.clip((edge-much)/np.maximum(edge*.22,1e-3)+.5,0,1)
    ink=np.maximum(ink,rim*.9*(strokes(t*3,d,3.,2.)>.25)*land)
    out=out*(1-ink[...,None]*np.where(land,.94,0)[...,None])
    # ---- what stands on it: DD2's own paint, more light and shade
    st=(c**1.18)*1.55; TL=.42+.0*L; TL=.42+.72*L
    tw=st*TL*np.array([1.,.98,.96],np.float32)
    tw=tw/np.sqrt(1+((tw@LUM)/.55)**2)[...,None]
    out=np.where(town[...,None],tw,out)
    tr=c*.55*(.5+.9*L); out=np.where(trees[...,None],tr,out)
    # ---- the sea, one water from the pier to the Mountain
    um=eye.dots(np.array([[165.,30.,900.]]))[0,0]*1920/w
    sea=water|far
    zz=np.where(sea,g['dep'],300.); rip=strokes(np.where(sea,2600./zz*(18.),0)*3.2,np.where(sea,x*300/zz,0),26.,1.3)
    rip2=strokes(np.where(sea,2600./zz*18.,0)*7.,np.where(sea,x*300/zz,0),9.,1.2,31)
    glow=np.exp(-((U-um)/(150+.55*np.clip(V-300,0,900)))**2)*smooth(zz,170,420)
    deep=np.array([.0085,.0125,.019],np.float32)*(.8+.7*rip2)[...,None]
    red=np.array([.50,.095,.045],np.float32)*(glow*smooth(rip*.6+rip2*.4,.44,.60)*.95)[...,None]
    pale=np.array([.080,.150,.170],np.float32)*(np.exp(-(((x-66)/50)**2+((z-212)/40)**2))*smooth(rip2,.52,.66)*1.0)[...,None]
    dusk=np.array([.030,.024,.036],np.float32)*(smooth(rip,.56,.72)*.8)[...,None]
    out=np.where(sea[...,None],deep+red+pale+dusk,out)
    # ---- sky and Mountain
    skyc=c*1.0; pre=cv2.GaussianBlur(skyc,(0,0),30*w/1920); sc=pre*(np.clip((lum+1e-4)/(pre@LUM+1e-4),.2,2.6)**1.5)[...,None]
    sg=np.exp(-(((U-um)/520)**2+((V-250)/230)**2)); 
    sc=sc*np.array([1.,.80,.72],np.float32)*(.42+1.25*sg)[...,None]+np.array([.50,.110,.030],np.float32)*(sg**2.4*.55)[...,None]
    out=np.where(sky[...,None],sc,out)
    mt=c**1.25*1.3*(.55+.5*smooth(V,60,280))[...,None]; out=np.where(mount[...,None],mt,out)
    # ---- a thin bank of fog, on the Shroud's water alone
    veil=.42*np.exp(-((y-10)/7.)**2)*np.exp(-(((x-72)/58)**2+((z-222)/34)**2)**1.4)*(water|town|land)*(.6+.8*cv2.GaussianBlur(strokes(U,V,60.,190.,5).astype(np.float32),(0,0),12))
    if mist: out=out*(1-veil[...,None])+np.array([.155,.225,.245],np.float32)*veil[...,None]
    return out


lum=lambda a:a@np.array([.3,.59,.11],np.float32)


def gbuffer(v, eye):
    """The valley's paint, and for every dot of it the place, the way it looks and its part."""
    store={}
    pos=np.zeros((eye.high,eye.wide,3),np.float32); nor=pos.copy(); idx=np.full(pos.shape[:2],-1,np.int16)
    raw,seen,firsts=v.shot(eye,clear=False)
    for first,p in firsts:
        m=(seen.face>=first)&(seen.face<first+len(p.faces))
        if m.any():
            f=p.faces[seen.face[m]-first]; b=seen.bary[m][:,:,None]
            pos[m]=(p.points[f]*b).sum(1)
            a,bb,d=(p.points[f[:,k]] for k in range(3)); n=np.cross(d-a,bb-a); nor[m]=n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
            idx[m]=v.parts.index(p)
    return dict(raw=raw,pos=pos,nor=nor,idx=idx,dep=seen.depth)


def frame(D,poly,k,at,keep):
    m=np.zeros(D.shape[:2],np.uint8); cv2.fillPoly(m,[np.array(poly,np.int32)],1)
    dark=(lum(D)<.075)&(m>0); n,l=cv2.connectedComponents(dark.astype(np.uint8)); edge=np.unique(np.r_[l[0],l[:,0] if keep=='l' else l[:,-1],l[-1]]); size=np.bincount(l.ravel()); ok=np.zeros(n,bool); ok[edge]=True; ok|=(size>1500); ok[0]=False
    tree=ndimage.binary_closing(ok[l],iterations=2)&(m>0)
    tree|=(ndimage.binary_fill_holes(tree)&(lum(D)<.13))
    a=cv2.GaussianBlur(tree.astype(np.float32),(0,0),.8); c=D*tree[...,None]
    M=np.float32([[k,0,at[0]],[0,k,at[1]]]); a=cv2.warpAffine(a,M,(1920,1080),flags=cv2.INTER_AREA); c=cv2.warpAffine(c,M,(1920,1080),flags=cv2.INTER_AREA)
    return c*.8,a[...,None]
def framed(out, map_):
    """DD1's black trees at both sides."""
    D=np.asarray(Image.open(map_).convert('RGB'),np.float32)/255
    for poly,k,at,side in (([(0,0),(965,0),(965,330),(830,335),(600,380),(480,400),(450,600),(520,770),(600,850),(560,900),(0,1080)],.86,(-150,-40),'l'),([(1390,0),(1920,0),(1920,1080),(1500,1010),(1590,850),(1590,640),(1620,500),(1480,450),(1440,300),(1390,100)],.92,(210,-30),'r')):
        c,a=frame(D,poly,k,at,side); out=out*(1-a)+c*a
    return out


def drawn(packs, region='valley'):
    v, e = estate.Valley(packs), estate.eye(region, 1.)
    new = shown(shade(gbuffer(v, e), v.parts, e))
    far = lambda c, at, n, p: c * (np.array([.42, .30, .34]) if 'Ridge' in p.name else .75 if 'Mist' in p.name else 1.)
    out = v.shot(e, light=far, solid=np.clip(new, 0, 1))[0]
    return framed(out, os.environ['DD1_MAP']) if region == 'valley' and os.environ.get('DD1_MAP') else out


if __name__ == '__main__':
    Image.fromarray((drawn(sys.argv[1], *sys.argv[3:4]).clip(0, 1) * 255 + .5).astype(np.uint8)).save(sys.argv[2])
