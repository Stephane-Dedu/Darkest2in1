"""Silhouette-constrained mesh with the drawing as a front UV projection."""
import io,json,struct
import numpy as np
from PIL import Image,ImageOps
from scipy import ndimage as ndi
from skimage.measure import marching_cubes

def prepare(path):
    with Image.open(path) as src:
        if max(src.size)>8192 or src.width*src.height>24000000:
            raise ValueError("Choose a single figure under 24 megapixels.")
        art=ImageOps.exif_transpose(src).convert("RGBA")
    art.thumbnail((2000,2000),Image.Resampling.LANCZOS)
    a=np.asarray(art).copy()
    if a[:,:,3].min()>224:
        # Only erase near-white regions connected to the outside of an opaque image.
        blank=a[:,:,:3].min(2)>240
        edge=np.zeros_like(blank)
        edge[:,[0,-1]]=True
        edge[[0,-1],:]=True
        outside=ndi.binary_propagation(blank & edge,mask=blank)
        if outside.mean()<.025:
            raise ValueError("Use a cutout with a transparent or plain white background.")
        # Take the pale fringe along the outline with it
        a[ndi.binary_dilation(outside,iterations=2),3]=0
    mask=a[:,:,3]>115
    if mask.sum()<90:
        raise ValueError("The subject is empty or too small.")
    labels,_=ndi.label(mask,np.ones((3,3)))
    sizes=np.bincount(labels.ravel())
    keep=sizes>=max(5,mask.sum()*.00012)
    keep[0]=False
    mask=keep[labels]
    if np.count_nonzero(sizes[1:]>mask.sum()*.09)>3:
        raise ValueError("Several large separate objects found. Use one assembled figure per image.")
    a[~mask,3]=0
    art=Image.fromarray(a)
    art=art.crop(art.getbbox())
    return ImageOps.expand(art,border=max(6,round(max(art.size)*.025)))

def condition(art):
    obj=art.crop(art.getbbox())
    scale=430/max(obj.size)
    obj=obj.resize(tuple(max(1,round(n*scale)) for n in obj.size),Image.Resampling.LANCZOS)
    pic=Image.new("RGB",(512,512),(127,127,127))
    pic.paste(obj,((512-obj.width)//2,(512-obj.height)//2),obj)
    return pic

def inferred(mask,points):
    # Align shape bounds only. Fine edges and negative spaces stay with the drawing.
    y,x=np.where(mask)
    q=points[:,:2]
    u,v=np.rint((q-q.min(0))/np.maximum(np.ptp(q,axis=0),1e-6)*
                [np.ptp(x),np.ptp(y)]+[x.min(),y.min()]).astype(int).T
    depth=(points[:,2]-np.median(points[:,2]))*max(mask.shape)
    front=np.full(mask.shape,-np.inf)
    back=front.copy()
    np.maximum.at(front,(v,u),depth)
    np.maximum.at(back,(v,u),-depth)
    valid=np.isfinite(front)
    blurred=ndi.gaussian_filter(valid.astype(float),3)
    def fill(a):
        s=ndi.gaussian_filter(np.where(valid,a,0),3)/np.maximum(.00001,blurred)
        return s[tuple(ndi.distance_transform_edt(blurred<.026,return_indices=True,return_distances=False))]
    near,far=fill(front),fill(back)
    mid,half=(near-far)/2,(near+far)/2
    # TripoSR guesses the camera's height, so the whole figure comes back leaning. Stand it up again.
    gy,gx=np.mgrid[:mask.shape[0],:mask.shape[1]]
    plane=np.stack([gy,gx,np.ones(mask.shape)],-1).astype(float)
    fit=np.linalg.lstsq(plane[mask],mid[mask],rcond=None)[0]
    return mid-plane@fit,half,np.clip(blurred*5,0,1)

def outline(art,w,h):
    """Signed distance to the drawing's own outline, measured at full size, in grid cells."""
    a=np.asarray(art)[:,:,3]>115
    d=ndi.distance_transform_edt(a)-ndi.distance_transform_edt(~a)
    d=Image.fromarray((d*w/art.width).astype('f'))
    return np.asarray(d.resize((w,h),Image.Resampling.BOX)).astype(float)

def surface(art,points=None,thickness=1.,resolution=168):
    """Positions, triangles, texture coordinates and shade. The texture is paint(): the drawing, then the reverse."""
    p,f,uv,shade=solid(art,points,thickness,resolution)
    p=p-[(p[:,0].max()+p[:,0].min())/2,p[:,1].min(),0]
    return p*2.15/resolution,f,uv,shade

def solid(art,points=None,thickness=1.,resolution=168,slab=None,cap=None):
    """The same in grid cells, x and -y as in the drawing. slab: (half thickness, edge) for boards and plates."""
    scale=resolution/max(art.size)
    w,h=[max(10,round(n*scale)) for n in art.size]
    low=np.asarray(art.resize((w,h),Image.Resampling.LANCZOS))
    signed=outline(art,w,h)
    signed[[0,-1],:]=np.minimum(signed[[0,-1],:],-1)
    signed[:,[0,-1]]=np.minimum(signed[:,[0,-1]],-1)
    mask=signed>0
    if not mask.any():raise ValueError("No solid silhouette at this resolution.")
    dist=np.maximum(signed,0)
    # A full, round section: it leaves the outline steeply, so the side is a side and not a blade.
    radius=ndi.maximum_filter(dist,size=round(resolution*.105))
    radius=np.maximum(ndi.gaussian_filter(radius,2.5),dist)
    t=np.clip(dist/np.maximum(radius,.8),0,1)
    section=(1-(1-t)**2.5)**(1/2.5)
    depth=np.minimum(radius*1.12,cap or resolution*.21)*section
    if slab:
        t=np.clip(dist/slab[1],0,1)
        depth=slab[0]*(1-(1-t)**2.5)**(1/2.5)
    mid=np.zeros_like(depth)
    if points is not None:
        offset,half,confidence=inferred(mask,points)
        core=ndi.gaussian_filter(ndi.maximum_filter(np.where(mask,half,0),size=round(resolution*.07)),4)*section
        guided=np.clip(core,depth*.72,depth*1.75)
        depth=depth+(guided-depth)*confidence*.75
        mid=ndi.gaussian_filter(np.clip(offset,-resolution*.09,resolution*.09),5)*.8
    # Incise dark interior features. The two sides meet on the silhouette.
    luma=low[:,:,:3]@[.299,.587,.114]
    sculpt=np.clip((ndi.gaussian_filter(luma,3)-luma)/115,-.6,.8)
    depth=ndi.gaussian_filter(depth,.6)*thickness
    front=mid+depth-np.minimum(2,depth*.22)*sculpt
    back=mid-depth*.92
    z0=int(np.floor(back.min()))-3
    z1=int(np.ceil(front.max()))+4
    step=1.35
    z=np.arange(z0,z1,step,dtype='f')
    field=np.minimum(signed[:,:,None].astype('f'),np.minimum(
        front[:,:,None].astype('f')-z,z-back[:,:,None].astype('f')))
    v,f,_,_=marching_cubes(field,.01,spacing=(1.,1.,step),allow_degenerate=False)
    y,x,z=v.T
    z=z+z0
    import trimesh
    p=np.stack([x,-y,z],1)
    if not np.isfinite(p).all() or not len(f):raise ValueError("Invalid surface.")
    m=trimesh.Trimesh(p,f,process=False)
    if not m.is_watertight:raise ValueError("Surface is open. Try a larger input.")
    if m.volume<0:f=f[:,::-1]
    return unwrap(p,f,x,y,z,signed,front,back)

def unwrap(p,f,x,y,z,signed,front,back):
    """Front and back look straight at the drawing. On the sides the paint folds over the
    outline: going back along the wall walks inward again over the drawing's own edge, so nothing stretches."""
    h,w=signed.shape
    tri=p[f]
    cross=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    n=np.stack([np.bincount(f.ravel(),np.repeat(cross[:,i],3),len(p)) for i in range(3)],1)
    e=np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]])
    for _ in range(3):
        n=n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
        n=n+np.stack([np.bincount(e[:,0],n[e[:,1],i],len(p))+np.bincount(e[:,1],n[e[:,0],i],len(p)) for i in range(3)],1)/6
    n=n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
    facing=n[f,2].mean(1)
    chart=np.where(facing>.5,0,np.where(facing<-.5,2,1))
    at=lambda a,yy,xx:ndi.map_coordinates(a,[yy,xx],order=1,mode='nearest')
    soft=ndi.gaussian_filter(signed,1.2)
    gy,gx=np.gradient(soft)
    g=np.maximum(np.hypot(gy,gx),1e-3)
    iy,ix=at(gy/g,y,x),at(gx/g,y,x)
    k=np.maximum(np.hypot(iy,ix),1e-3)
    iy,ix=iy/k,ix/k
    d=at(signed,y,x)
    # How far the drawing goes inward before the shape turns away again. Never fold past that into another limb.
    steps=np.arange(0,.13*max(h,w),.75)
    walk=np.stack([at(signed,y+iy*(q-d),x+ix*(q-d)) for q in steps],1)
    falling=walk<np.maximum.accumulate(walk,1)-.6
    reach=np.where(falling.any(1),steps[falling.argmax(1)]-1.5,steps[-1])
    for _ in range(6):
        total=np.bincount(e[:,0],reach[e[:,1]],len(p))+np.bincount(e[:,1],reach[e[:,0]],len(p))
        count=np.bincount(e.ravel(),minlength=len(p))
        reach=np.minimum(reach,.4*reach+.6*total/np.maximum(count,1))
    reach=np.maximum(reach,1.5)
    start=np.minimum(reach*.16,2.2)
    # Walk back from the front face and forward from the rear one. Both meet halfway on the same paint.
    fy,fx=y+iy*(start-d),x+ix*(start-d)
    ahead=at(front,fy,fx)-z
    behind=z-at(back,fy,fx)
    q=np.abs(np.maximum(0,np.minimum(ahead,behind))-start)
    q=reach-np.abs(q%(2*reach)-reach)
    sy,sx=y+iy*(q-d),x+ix*(q-d)
    late=(behind<ahead)[f].sum(1)>1
    chart=np.where((chart==1)&late,3,chart)
    full=np.stack([np.c_[x,y],np.c_[sx,sy],np.c_[x,y],np.c_[sx,sy]])
    keys,index=np.unique((f+len(p)*chart[:,None]).ravel(),return_inverse=True)
    who,where=keys%len(p),keys//len(p)
    uv=(full[where,who]+.5)/[w,h]
    # Second half of the texture: the reverse.
    uv[:,0]=(np.clip(uv[:,0],.001,.999)+(where>1))/2
    level=.80+.20*np.clip(n[:,2]*1.6+.35,0,1)
    level*=.86+.14*np.clip(n[:,1]+.9,0,1)
    shade=np.clip(level,0,1)[who]
    return p[who],index.reshape(-1,3),uv,shade

def sheet(art,back='mirror'):
    # Continuous color padding avoids light fringes on the UV boundary.
    a=np.asarray(art)
    ix=ndi.distance_transform_edt(a[:,:,3]<100,return_indices=True,return_distances=False)
    front=a[ix[0],ix[1],:3]
    reverse=front
    if back=='plain':
        from ink import skin,luma
        solid=a[:,:,3]>115
        # Deep shadow on the front says nothing about the reverse
        pool=ndi.binary_opening(luma(front)<24,iterations=max(3,round(max(solid.shape)*.011)))&solid
        known=solid&~ndi.binary_dilation(pool,iterations=3)
        reverse=skin(front,solid,known if .12*solid.sum()<known.sum()<solid.sum() else None)
    return np.hstack([front,reverse])

def paint(art,back='mirror'):return png(sheet(art,back))

def png(pixels):
    img=Image.fromarray(pixels)
    data=io.BytesIO()
    img.save(data,format="PNG")
    return data.getvalue()

def save_glb(path,p,f,uv,shade,png):
    data=bytearray()
    views=[];access=[]
    def add(blob):
        data.extend(bytes(-len(data)%4))
        views.append(dict(buffer=0,byteOffset=len(data),byteLength=len(blob)))
        data.extend(blob)
        return len(views)-1
    def array(a,dim,integer=False):
        a=np.ascontiguousarray(a,dtype='<u4' if integer else '<f4').reshape(-1,dim)
        access.append(dict(bufferView=add(a.tobytes()),componentType=5125 if integer else 5126,
            count=len(a),type=['','SCALAR','VEC2','VEC3'][dim],min=a.min(0).tolist(),max=a.max(0).tolist()))
        return len(access)-1
    prim=dict(attributes=dict(POSITION=array(p,3),TEXCOORD_0=array(uv,2)),indices=array(f,1,True),material=0)
    prim['attributes']['COLOR_0']=array(np.tile(shade[:,None],(1,3)),3)
    image=add(png)
    data.extend(bytes(-len(data)%4))
    doc=dict(asset=dict(version="2.0",generator="DD3 Studio"),extensionsUsed=["KHR_materials_unlit"],
        scene=0,scenes=[dict(nodes=[0])],nodes=[dict(mesh=0,name="Study")],
        meshes=[dict(primitives=[prim])],materials=[dict(doubleSided=True,extensions={"KHR_materials_unlit":{}},
        pbrMetallicRoughness=dict(baseColorTexture=dict(index=0),metallicFactor=0,roughnessFactor=1))],
        textures=[dict(source=0)],images=[dict(mimeType="image/png",bufferView=image)],
        buffers=[dict(byteLength=len(data))],bufferViews=views,accessors=access)
    meta=json.dumps(doc,separators=(',',':')).encode()
    meta+=b' '*(-len(meta)%4)
    path.write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(meta)+len(data),len(meta),0x4e4f534a)
                     +meta+struct.pack('<I4s',len(data),b'BIN\0')+data)
