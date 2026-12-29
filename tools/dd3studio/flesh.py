"""Private look-development pass. Retain the approved base, topology and all morph targets."""
from pathlib import Path
import sys,struct,json
from places import ART,OUTPUT
out=OUTPUT/'Flesh-new'
out.mkdir(parents=True,exist_ok=True)
sys.path.insert(0,str(ART/'Flesh/source'))
from forms import assemble,parts,root,cv2,Image,unit,raster,ptr,np,V
from scipy import ndimage as ndi
from studio import viewer
from review import proof
from ink import Ink,colour
import io
INK=(10,5,14)
HEAD=970/347  # pixels per model unit in output/Head.png, made by example.py
_ink=None
def ink():
    global _ink
    if _ink is None:
        a=np.asarray(Image.open(OUTPUT/'Head.png'))
        _ink=Ink(a[:,:,:3],a[:,:,3]>115,patch=44,count=9000)
    return _ink

def canvas(stem,elem,s,seed):
    """Paint one part. Light and depth say how dark, the approved head's own ink says how it is drawn."""
    a,b,n,c,bone,*_=elem
    k=((a[:,:2]-a[:,:2].min(0))*[s,-s])
    k-=k.min(0)
    k+=5
    w,h=map(int,np.ceil(k.max(0)+6))
    q=np.ascontiguousarray(np.c_[k,-a[:,2]],'f')
    tri=np.ascontiguousarray(np.vstack([b,b[:,::-1]]),'i')
    normals=np.ascontiguousarray(n,'f')
    z=np.full((h,w),-1000,'f')
    field=np.zeros((h,w,3),'f')
    raster.draw(w,h,ptr(q),len(tri),ptr(tri),ptr(normals),ptr(z),ptr(field))
    inside=z>-900
    rgb=np.zeros((h,w,3),'uint8');rgb[:]=INK
    if not inside.any():return k,rgb
    d=cv2.distanceTransform(inside.astype('uint8'),cv2.DIST_L2,5)/s
    def blur(t,r):return cv2.GaussianBlur(t,(0,0),max(.4,r*s))
    mass=bone==30
    n=unit(blur(field,2.6 if mass else .7))
    n[n[:,:,2]>0]*=-1
    light=n@unit(V(-.46,.76,-.55))
    depth=blur(z*inside,6)/np.maximum(.001,blur(inside.astype('f'),6))
    recess=np.clip((depth-z)/6,-.6,1)
    y=np.mgrid[:h,:w][0]/s
    base=c[0].astype(float)
    pale=base[1]>148 and base[2]<170 and base[0]>177
    if mass:
        # The head's salmon, leaned toward each organ
        base=V({'heart':[156,55,58],'spine':[158,72,64],'rear':[180,88,76]}[stem])
    elif pale:base=base*[.82,.80,.80]
    elif base[0]>96:base=base*.80+[8,6,8]
    value=light-.42*recess
    if mass:value=value+.10-.62*(y/h*s)**2
    size=2*d.max()  # true thickness, a long thin vein is thin
    if size>17 and base.max()>70:
        # Quilt at the head's own scale, so a stroke is as thick here as it is there
        W,H=max(48,round(w*HEAD/s)),max(48,round(h*HEAD/s))
        tone=np.clip(.40+.62*value,.05,.93)
        if pale:tone=np.clip(tone+.16,.3,.97)
        tone*=np.clip(.35+d/(9 if mass else 5),0,1)
        guide=cv2.resize(tone.astype('f'),(W,H),interpolation=cv2.INTER_AREA)
        solid=cv2.resize(cv2.dilate(inside.astype('uint8'),np.ones((5,5))),(W,H),interpolation=cv2.INTER_NEAREST)>0
        v=cv2.resize(ink().quilt(guide,solid,follow=1.1 if mass else 1.5,seed=seed),(w,h),interpolation=cv2.INTER_AREA if s<HEAD else cv2.INTER_CUBIC)
        # Broad pools of black with the strokes for an edge
        if pale:v=1-(1-v)*np.clip((.62-value)*2.6,0,1)
        v=v*np.clip((value+(.16 if mass else .30)+.42*(v-.5))*5,0,1)
        v=np.minimum(v,np.clip((value+.62)*1.5,.0,1.1))
    else:
        # Small parts: light, one shadow, ink
        v=np.select([value<-.02,value<.34],[.05,.40],.88).astype('f')
        v=blur(v,.35)
    rim=2.3 if mass else (1.3 if size>12 else .8)
    if size<6:rim=.3
    v=v*np.clip((d-rim)*s*.8+.5,0,1)
    drift=blur(np.random.default_rng(seed).standard_normal((h,w)).astype('f'),14)
    drift=drift/max(1e-6,np.abs(drift).max())
    col=colour(v,base)
    col=col*(1+.07*drift[:,:,None]*[1,.2,-.6])+np.maximum(0,(light-.80)*.8)[:,:,None]*(v>.6)[:,:,None]*[58,50,30]
    rgb[:]=col.clip(0,255).astype('uint8')
    rgb[~inside]=INK
    return k,rgb

def atlas(stem):
    p,f,g,uv,tex=assemble(stem)
    start=len(p)-sum(len(e[0]) for e in parts)
    assert (g[start:]>=30).all() and (g[:start]<30).all()
    # Reserve the upper left square for the original paint, including the shared eye swatches.
    atlas=np.full_like(tex,INK)
    atlas[:1112,:1112]=cv2.resize(tex,(1112,1112),interpolation=cv2.INTER_AREA)
    u=uv.copy()
    u[:start]=(u[:start]+.5)*(1112/2048)-.5
    for s in (3.,2.55,2.2,1.9,1.6,1.3):
        rects=[]
        for i,e in enumerate(parts):
            w,h=np.ceil(np.ptp(e[0][:,:2],axis=0)*s+12).astype(int)
            rects.append((h,w,i))
        offsets={}
        x,y,row=1120,0,0
        for h,w,i in sorted(rects,reverse=True):
            if x+w>2048:
                y+=row;row=0;x=1120 if y<1120 else 0
            if y+h>2048 or x+w>2048:break
            offsets[i]=x,y
            row=max(row,h)
            x+=w
        if len(offsets)==len(parts):break
    else:raise ValueError("No room for charts")
    print(stem,len(parts),'charts, scale',s)
    for i,e in enumerate(parts):
        k,patch=canvas(stem,e,s,i+531)
        x,y=offsets[i]
        h,w=patch.shape[:2]
        atlas[y:y+h,x:x+w]=patch
        u[start:start+len(k)]=k+[x,y]
        start+=len(k)
    buf=io.BytesIO()
    Image.fromarray(atlas).save(buf,format="PNG")
    return ((u+.5)/2048).astype('<f4'),buf.getvalue()

def rebuild(stem):
    uv,png=atlas(stem)
    raw=(root/('The-Flesh-'+stem+'.glb')).read_bytes()
    end=20+struct.unpack_from('<I',raw,12)[0]
    doc=json.loads(raw[20:end])
    uv_id=doc['meshes'][0]['primitives'][0]['attributes']['TEXCOORD_0']
    item=doc['accessors'][uv_id]
    assert len(uv)==item['count'] and uv.min()>=0 and uv.max()<=1
    item.update(min=uv.min(0).tolist(),max=uv.max(0).tolist())
    updates={item['bufferView']:uv.tobytes(),doc['images'][0]['bufferView']:png}
    data=bytearray()
    for i,v in enumerate(doc['bufferViews']):
        a=end+8+v.get('byteOffset',0)
        blob=updates.get(i,raw[a:a+v['byteLength']])
        data.extend(bytes(-len(data)%4))
        v.update(byteOffset=len(data),byteLength=len(blob))
        data.extend(blob)
    data.extend(bytes(-len(data)%4))
    doc['buffers'][0]['byteLength']=len(data)
    meta=json.dumps(doc,separators=(',',':')).encode()
    meta+=b' '*(-len(meta)%4)
    dst=out/(stem.capitalize()+'.glb')
    dst.write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(meta)+len(data),len(meta),0x4e4f534a)
                    +meta+struct.pack('<I4s',len(data),b'BIN\0')+data)
    viewer(dst)
    return dst
if __name__=='__main__':
    stages=['spine','heart','rear']
    chart=Image.new('RGB',(1260,1260))
    for j,key in enumerate(stages):
        dst=rebuild(key)
        chart.paste(proof(root/('The-Flesh-'+key+'.glb'),[0],420),(0,420*j))
        chart.paste(proof(dst,[0,38],420),(420,420*j))
    chart.save(out/'Comparison.png')
