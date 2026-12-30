"""DD1's own drawings of a monster, put together from their parts, all at one scale, feet at y 0.   dd1ref.D = '…/anim/swine_prince.sprite.'; drawn('combat')[0]"""
import paths  # noqa: F401
import numpy as np, cv2, spine
from PIL import Image
D = ''
def drawn(state,time=0.,K=3.,box=(-260,-40,320,420),anim=None,only=None,back=(120,112,104)):
    sk=spine.Skeleton(open(D+state+'.skel','rb').read()); at=spine.atlas(open(D+state+'.atlas').read()); at=at[0] if isinstance(at,tuple) else at
    sheet=Image.open(D+state+'.png').convert('RGBA'); B,att,off=sk.pose(anim or next(iter(sk.anims)),time)
    w,h=int((box[2]-box[0])*K),int((box[3]-box[1])*K); out=np.zeros((h,w,3),np.float32)+np.array(back); info={}
    for i,sl in enumerate(sk.slots):
        if not att[i] or sl['name']=='shadow' or (only and sl['name'] not in only): continue
        a=sk.attachment(i,att[i]); 
        if a is None or a['type']==1 or a['path'] not in at: continue
        r=at[a['path']]; pic=np.asarray(spine.region_picture(sheet,r)).astype(np.float32)
        uv,P,tri=sk.corners(a,r,i,B,off,att[i]); info[sl['name']]=P
        ph,pw=pic.shape[:2]; pic[...,:3]*=pic[...,3:]/255
        q=np.column_stack([(P[:,0]-box[0])*K,(box[3]-P[:,1])*K]).astype(np.float32); s=(np.asarray(uv)*[pw,ph]).astype(np.float32)
        layer=np.zeros((h,w,4),np.float32)
        for t in tri:
            M=cv2.getAffineTransform(s[t],q[t]); x0,y0=np.floor(q[t].min(0)).astype(int)-1; x1,y1=np.ceil(q[t].max(0)).astype(int)+2
            x0,y0=max(0,x0),max(0,y0); x1,y1=min(w,x1),min(h,y1)
            if x1<=x0 or y1<=y0: continue
            M=M.copy(); M[:,2]-=[x0,y0]; W=cv2.warpAffine(pic,M,(x1-x0,y1-y0),flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE if False else cv2.BORDER_CONSTANT)
            m=np.zeros((y1-y0,x1-x0),np.uint8); cv2.fillConvexPoly(m,np.round((q[t]-[x0,y0])*16).astype(np.int32),1,cv2.LINE_8,4)
            v=layer[y0:y1,x0:x1]; v[m>0]=W[m>0]
        out=out*(1-layer[...,3:]/255)+layer[...,:3]
    return Image.fromarray(out.clip(0,255).astype(np.uint8)),sk,info,B
