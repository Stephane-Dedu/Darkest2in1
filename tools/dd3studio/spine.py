"""Darkest Dungeon's own assembly of a figure: Spine 2.1 .skel and .atlas. Follows the mod's Core/Dd1/Spine*.cs."""
import struct,copy
from math import cos,sin,radians,degrees,atan2,acos,hypot
import numpy as np

class Reader:
    def __init__(s,b):s.b=b;s.i=0
    def byte(s):s.i+=1;return s.b[s.i-1]
    def flag(s):return s.byte()!=0
    def int(s):s.i+=4;return struct.unpack_from('>I',s.b,s.i-4)[0]
    def f(s):s.i+=4;return struct.unpack_from('>f',s.b,s.i-4)[0]
    def short(s):s.i+=2;return struct.unpack_from('>h',s.b,s.i-2)[0]
    def var(s):
        r=k=0
        while True:
            b=s.byte();r|=(b&127)<<k
            if not b&128:return r
            k+=7
    def str(s):
        n=s.var()
        if n==0:return None
        out=bytearray();n-=1
        while n>0:
            b=s.byte();out.append(b);n-=1
            for _ in range({12:1,13:1,14:2}.get(b>>4,0)):out.append(s.byte())
        return out.decode('utf-8','replace')
    def floats(s):return [s.f() for _ in range(s.var())]
    def shorts(s):return [s.short() for _ in range(s.var())]
    def ints(s):return [s.var() for _ in range(s.var())]

def atlas(text):
    regions={};page=region=None;pages=[]
    for raw in text.replace('\r','').split('\n'):
        line=raw.strip()
        if not line:page=region=None;continue
        if page is None:page=line;pages.append(page);continue
        if ':' not in line:region=regions[line]=dict(name=line,page=page,rotate=False);continue
        if region is None:continue
        k,v=[t.strip() for t in line.split(':',1)]
        region[k]=v=='true' if k=='rotate' else [int(t) for t in v.split(',')]
    return regions

def region_picture(sheet,r):
    """The part upright, as its artist drew it."""
    from PIL import Image
    x,y=r['xy'];w,h=r['size']
    im=sheet.crop((x,y,x+(h if r['rotate'] else w),y+(w if r['rotate'] else h)))
    return im.transpose(Image.Transpose.ROTATE_270) if r['rotate'] else im

class Curve:
    def __init__(s,n):s.k=[None]*n
    def read(s,r,i):
        t=r.byte()
        if t==1:s.k[i]='step'
        elif t==2:s.k[i]=[r.f() for _ in range(4)]
    def at(s,i,p):
        c=s.k[i]
        if c is None:return p
        if c=='step':return 0.
        u=np.linspace(0,1,11);x=3*u*(1-u)**2*c[0]+3*u*u*(1-u)*c[2]+u**3;y=3*u*(1-u)**2*c[1]+3*u*u*(1-u)*c[3]+u**3
        return float(np.interp(p,x,y))

class Skeleton:
    def __init__(s,data):
        r=Reader(data)
        s.hash,s.version,s.w,s.h=r.str(),r.str(),r.f(),r.f()
        if not (s.version or '').startswith('2.'):raise ValueError(f'Spine {s.version} is not supported')
        extra=r.flag()
        if extra:r.str()
        s.bones=[]
        for _ in range(r.var()):
            b=dict(name=r.str(),parent=r.var()-1,x=r.f(),y=r.f(),sx=r.f(),sy=r.f(),rot=r.f(),length=r.f())
            r.flag();r.flag();b['iscale']=r.flag();b['irot']=r.flag()
            if extra:r.int()
            s.bones.append(b)
        s.ik=[]
        for _ in range(r.var()):
            k=dict(name=r.str(),bones=[r.var() for _ in range(r.var())],target=r.var(),mix=r.f())
            k['bend']=1 if r.byte()<128 else -1
            s.ik.append(k)
        s.slots=[dict(name=r.str(),bone=r.var(),color=r.int(),att=r.str(),add=r.flag()) for _ in range(r.var())]
        s.skins=[];s.order=[]
        d=s._skin(r,extra)
        s.default=d
        if d:s.order.append(d)
        for _ in range(r.var()):r_name=r.str();k=s._skin(r,extra);s.skins.append(k);s.order.append(k)
        s.events=[(r.str(),r.var(),r.f(),r.str()) for _ in range(r.var())]
        s.anims={}
        for _ in range(r.var()):n=r.str();s.anims[n]=s._anim(r)
        s.leftover=len(data)-r.i
    def _skin(s,r,extra):
        out={}
        for _ in range(r.var()):
            slot=r.var()
            for _ in range(r.var()):
                key=r.str();name=r.str() or key;t=r.byte();a=dict(type=t,name=name)
                if t==0:
                    a['path']=r.str() or name
                    for k in('x','y','sx','sy','rot','w','h'):a[k]=r.f()
                    r.int()
                elif t==1:a['verts']=r.floats()
                else:
                    a['path']=r.str() or name;a['uv']=np.array(r.floats()).reshape(-1,2);a['tri']=np.array(r.shorts()).reshape(-1,3);a['verts']=r.floats()
                    r.int();r.var()
                    if extra:r.ints();r.f();r.f()
                out[slot,key]=a
        return out
    @staticmethod
    def influences(a):
        n=i=0;v=a['verts']
        while i<len(v):k=int(v[i]);n+=k;i+=1+4*k
        return n
    def _anim(s,r):
        T=[]
        def frames(kind,i,read,curved=True):
            n=r.var();c=Curve(n);t=[];v=[]
            for f in range(n):
                t.append(r.f());v.append(read())
                if curved and f<n-1:c.read(r,f)
            T.append((kind,i,t,v,c))
        for _ in range(r.var()):
            slot=r.var()
            for _ in range(r.var()):
                k=r.byte()
                if k==4:frames('color',slot,r.int)
                elif k==3:frames('att',slot,r.str,False)
                else:raise ValueError('slot timeline')
        for _ in range(r.var()):
            b=r.var()
            for _ in range(r.var()):
                k=r.byte()
                if k==1:frames('rot',b,lambda:np.array([r.f()]))
                elif k in(0,2):frames('scale' if k==0 else 'move',b,lambda:np.array([r.f(),r.f()]))
                else:
                    for _ in range(r.var()):r.f();r.byte()
        for _ in range(r.var()):
            i=r.var();frames('ik',i,lambda:np.array([r.f(),1. if r.byte()<128 else -1.]))
        for _ in range(r.var()):
            skin=s.order[r.var()]
            for _ in range(r.var()):
                slot=r.var()
                for _ in range(r.var()):
                    key=r.str();a=skin[slot,key];mesh=a['type']==2
                    size=len(a['verts']) if mesh else 2*s.influences(a)
                    def read():
                        v=np.array(a['verts']) if mesh else np.zeros(size)
                        end=r.var()
                        if end:
                            st=r.var()
                            for x in range(st,st+end):v[x]+=r.f()
                        return v
                    frames('ffd',(slot,key),read)
        n=r.var()
        for _ in range(n):
            for _ in range(r.var()):r.var();r.var()
            r.f()
        for _ in range(r.var()):
            t=r.f();r.var();r.var();r.f()
            if r.flag():r.str()
        return dict(lines=T,length=max([t[2][-1] for t in T],default=0.))

    def pose(s,anim=None,time=0.,nudge=None):
        """World transform of every bone, attachment of every slot, mesh offsets. nudge: bone name to dict(rot, x, y, sx, sy) added on top."""
        B=copy.deepcopy(s.bones);att=[q['att'] for q in s.slots];D={};mix=[[k['mix'],k['bend']] for k in s.ik]
        if anim:
            for kind,i,t,v,c in s.anims[anim]['lines']:
                f=int(np.searchsorted(t,time,side='right'))-1
                if f<0:continue
                last=f==len(t)-1
                p=0 if last else c.at(f,(time-t[f])/max(1e-9,t[f+1]-t[f]))
                if kind=='att':att[i]=v[f];continue
                if kind=='color':continue
                if kind=='rot':
                    q=v[f][0] if last else v[f][0]+((v[f+1][0]-v[f][0]+180)%360-180)*p
                    B[i]['rot']=s.bones[i]['rot']+q;continue
                q=v[f] if last else v[f]+(v[f+1]-v[f])*p
                if kind=='move':B[i]['x']=s.bones[i]['x']+q[0];B[i]['y']=s.bones[i]['y']+q[1]
                elif kind=='scale':B[i]['sx']=s.bones[i]['sx']*q[0];B[i]['sy']=s.bones[i]['sy']*q[1]
                elif kind=='ik':mix[i]=[q[0],v[f][1]]
                elif kind=='ffd':D[i]=q
        for b in B:
            for k,q in (nudge or {}).get(b['name'],{}).items():b[k]=b[k]*q if k in('sx','sy') else b[k]+q
        R=[b['rot'] for b in B]
        def update(i):
            b=B[i];p=B[b['parent']] if b['parent']>=0 else None
            if p:
                b['wx']=b['x']*p['m'][0]+b['y']*p['m'][1]+p['wx'];b['wy']=b['x']*p['m'][2]+b['y']*p['m'][3]+p['wy']
                b['wsx']=p['wsx']*b['sx'] if b['iscale'] else b['sx'];b['wsy']=p['wsy']*b['sy'] if b['iscale'] else b['sy']
                b['wr']=p['wr']+R[i] if b['irot'] else R[i]
            else:b['wx'],b['wy'],b['wsx'],b['wsy'],b['wr']=b['x'],b['y'],b['sx'],b['sy'],R[i]
            c,q=cos(radians(b['wr'])),sin(radians(b['wr']))
            b['m']=(c*b['wsx'],-q*b['wsy'],q*b['wsx'],c*b['wsy'])
        for i in range(len(B)):update(i)
        def local(b,x,y):
            a,bb,c,d=b['m'];x-=b['wx'];y-=b['wy'];k=1/(a*d-bb*c)
            return (x*d-y*bb)*k,(y*a-x*c)*k
        for k,(m,bend) in zip(s.ik,mix):
            tx,ty=B[k['target']]['wx'],B[k['target']]['wy']
            if m==0:continue
            if len(k['bones'])==1:
                i=k['bones'][0];b=B[i];pr=B[b['parent']]['wr'] if b['irot'] and b['parent']>=0 else 0
                R[i]=b['rot']+((degrees(atan2(ty-b['wy'],tx-b['wx']))-pr-b['rot']+180)%360-180)*m
            else:
                i,j=k['bones'];a,c=B[i],B[j];pp=B[a['parent']] if a['parent']>=0 else None
                if pp:
                    x,y=local(pp,tx,ty);tx,ty=(x-a['x'])*pp['wsx'],(y-a['y'])*pp['wsy']
                else:tx-=a['x'];ty-=a['y']
                px,py=(c['x'],c['y']) if c['parent']==i else local(a,*(lambda q:(c['x']*q['m'][0]+c['y']*q['m'][1]+q['wx'],c['x']*q['m'][2]+c['y']*q['m'][3]+q['wy']))(B[c['parent']]))
                cx,cy=px*a['wsx'],py*a['wsy'];off=atan2(cy,cx);l1=hypot(cx,cy);l2=c['length']*c['wsx'];den=2*l1*l2
                if den<1e-4:continue
                co=max(-1,min(1,(tx*tx+ty*ty-l1*l1-l2*l2)/den));ca=acos(co)*bend
                ad,op=l1+l2*co,l2*sin(ca);pa=atan2(ty*ad-tx*op,tx*ad+ty*op)
                wrap=lambda q:(q+180)%360-180
                R[i]=a['rot']+wrap(degrees(pa-off)-a['rot'])*m
                R[j]=c['rot']+wrap(degrees(ca+off)-c['rot']+a['wr']-B[c['parent']]['wr'])*m
            for q in range(len(B)):update(q)
        return B,att,D

    def attachment(s,slot,name):
        for skin in [*s.skins,s.default]:
            if (slot,name) in skin:return skin[slot,name]
    def corners(s,a,r,slot,B,D,name):
        """Control points of an attachment: region coordinates 0..1 (y down), world positions, triangles."""
        W=lambda b,x,y:(x*b['m'][0]+y*b['m'][1]+b['wx'],x*b['m'][2]+y*b['m'][3]+b['wy'])
        bone=B[s.slots[slot]['bone']]
        if a['type']==0:
            ow,oh=r.get('orig',r['size']);ox,oy=r.get('offset',[0,0]);w,h=r['size'];kx,ky=a['w']/ow*a['sx'],a['h']/oh*a['sy']
            x0,y0=-a['w']/2*a['sx']+ox*kx,-a['h']/2*a['sy']+oy*ky;x1,y1=x0+w*kx,y0+h*ky
            c,q=cos(radians(a['rot'])),sin(radians(a['rot']))
            P=[W(bone,x*c-y*q+a['x'],x*q+y*c+a['y']) for x,y in((x0,y0),(x0,y1),(x1,y1),(x1,y0))]
            return np.array([[0,1],[0,0],[1,0],[1,1.]]),np.array(P),np.array([[0,1,2],[2,3,0]])
        d=D.get((slot,name))
        if a['type']==2:
            v=np.array(a['verts'] if d is None else d).reshape(-1,2)
            return a['uv'],np.array([W(bone,*q) for q in v]),a['tri']
        P=[];i=n=0;v=a['verts']
        while i<len(v):
            k=int(v[i]);i+=1;x=y=0
            for _ in range(k):
                lx,ly=v[i+1],v[i+2]
                if d is not None:lx+=d[2*n];ly+=d[2*n+1]
                q=W(B[int(v[i])],lx,ly);x+=q[0]*v[i+3];y+=q[1]*v[i+3];i+=4;n+=1
            P.append((x,y))
        return a['uv'],np.array(P),a['tri']
