"""Author four double gates in expedition metres. Run with the painted atlas and a private output root."""
from pathlib import Path
import math as m, random, struct, json, os, sys
from itertools import chain
pi=m.pi
sin,cos=m.sin,m.cos

def rgb(code):
    return [int(code[i:i+2],16)/255 for i in (0,2,4)]

class Surface:
    def __init__(self,name,colour,alpha=1,texture=None):
        self.name,self.colour,self.texture=name,[*rgb(colour),alpha],texture
        self.v,self.uv,self.t=[],[],[]
    def vert(self,p,u=0,v=0):
        self.v.append((-p[0],p[1],p[2]))
        self.uv.append((u,1-v))
        return len(self.v)-1
    def quad(self,i,j,k,l):
        self.t.extend((i,k,j,i,l,k))
    def plate(self,verts):
        a,b,c,d=verts
        self.quad(self.vert(a),self.vert(b),self.vert(c),self.vert(d))
    def beam(self,a,b,r1,r2=None,n=6,phase=0):
        # Tapered polygonal section with hard edges and a pair of solid ends.
        if r2 is None:r2=r1
        w=unit(sub(b,a))
        u=unit(cross(w,(1,0,0) if abs(w[0])<.9 else (0,1,0)))
        v=cross(w,u)
        def ring(o,r):
            return [add(o,add(mul(u,r*cos(phase+i*2*pi/n)),mul(v,r*sin(phase+i*2*pi/n)))) for i in range(n)]
        lo,hi=ring(a,r1),ring(b,r2)
        for i in range(n):
            self.plate([lo[i-1],hi[i-1],hi[i],lo[i]])
            self.t.extend([self.vert(a),self.vert(lo[i-1]),self.vert(lo[i]),
                           self.vert(b),self.vert(hi[i]),self.vert(hi[i-1])])
def add(a,b):return tuple(x+y for x,y in zip(a,b))
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def mul(a,s):return tuple(x*s for x in a)
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(a):return mul(a,1/max(1e-8,m.sqrt(sum(x*x for x in a))))

def write(folder,stem,draw):
    buf=bytearray()
    g=dict(asset={'version':'2.0','generator':'Expedition thresholds'},nodes=[{'mesh':0,'name':stem}],
           meshes=[{'name':stem,'primitives':[]}],scenes=[{'nodes':[0]}],scene=0,
           materials=[],bufferViews=[],accessors=[],textures=[],images=[])
    def stream(data,dims,component,kind):
        values=list(chain.from_iterable(data)) if dims!=1 else data
        start=len(buf)
        buf.extend(struct.pack('<'+str(len(values))+('f' if component==5126 else 'I'),*values))
        a=dict(componentType=component,count=len(data),type=kind,bufferView=len(g['bufferViews']))
        if dims==3:
            a.update(min=list(map(min,zip(*data))),max=list(map(max,zip(*data))))
        g['bufferViews'].append(dict(buffer=0,byteOffset=start,byteLength=len(buf)-start))
        g['accessors'].append(a)
        return len(g['accessors'])-1
    for s in draw:
        if not s.t:continue
        pbr=dict(baseColorFactor=s.colour,metallicFactor=0,roughnessFactor=1)
        if s.texture:
            if not any(i['uri']==s.texture for i in g['images']):
                g['textures'].append(dict(source=len(g['images'])))
                g['images'].append(dict(uri=s.texture))
            pbr['baseColorTexture']=dict(index=next(i for i,k in enumerate(g['images']) if k['uri']==s.texture))
        mat=dict(name=s.name,pbrMetallicRoughness=pbr,doubleSided=True)
        if s.colour[3]<1:mat['alphaMode']='BLEND'
        prim=dict(attributes=dict(POSITION=stream(s.v,3,5126,'VEC3'),TEXCOORD_0=stream(s.uv,2,5126,'VEC2')),
                  indices=stream(s.t,1,5125,'SCALAR'),material=len(g['materials']))
        g['materials'].append(mat)
        g['meshes'][0]['primitives'].append(prim)
    g['buffers']=[dict(uri=stem+'.bin',byteLength=len(buf))]
    (folder/(stem+'.bin')).write_bytes(buf)
    (folder/(stem+'.gltf')).write_text(json.dumps(g,indent=2)+'\n',encoding='utf8')
    print(folder.name,stem,len(buf),sum(len(s.t)//3 for s in draw),'triangles')

# Left and right doors share the same texture upload. Geometry is modelled in
# closed position and each leaf turns about its own full-height hinge.
def gate(region,folder,trails=False):
    rng=random.Random('Belltower-'+region)
    rand=rng.uniform
    city,farm,wood,sea=(region==k for k in ('city','farm','forest','coast'))
    stone,oak,metal,green,glint,light,warm,deep={
      'city':('CAB7C2','CD725D','F0D8B9','733D2E','F2B766','FFC757','CB4517','331722'),
      'farm':('D5BD94','F8CD92','EAB18B','988535','E5AD4E','FFDB79','DC7022','381F1A'),
      'forest':('8EBCBE','859B9D','A1BCBF','48624D','AEC4A2','FFE298','BD6325','13272D'),
      'coast':('ADCEC6','98B5AD','9FCECF','487D6E','F7D480','FFDC82','D47425','102728')
    }[region]
    surfaces={}
    def paint(tag,colour,tex=False,leaf=0):
        name=({0:'',-1:'Left.',1:'Right.'}[leaf])+tag
        if name not in surfaces:
            surfaces[name]=Surface(name,colour,texture='masonry.png' if tex=='wall' else 'hardware.png' if tex else None)
        return surfaces[name]
    def mat(t,leaf=0):
        return paint(t,{'Stone':stone,'Door':oak,'Strap':metal,'Seal':'FFFFFF','Vault':'655567',
                        'Rail':'987454','Inlay':'EFB889','Salt':'BADADD'}[t],True,leaf)
    def black(leaf=0):return paint('Tar','0B0B11',False,leaf)
    def shine(leaf=0):return paint('Glint',glint,False,leaf)
    ink=black()
    soot=paint('Soot','19161F')
    bevel=paint('Worn',stone)
    edge=shine()
    leafage=paint('Lichen',green)
    rust=paint('Rust','683D2D')
    night=paint('Night',deep)
    copper=paint('Patina','A87140')
    fire=paint('Glass',light)
    ember=paint('Ember',warm)
    # Default UV convention here is top-left origin. Give each exposed cut
    # a different portion of the stone, or a full strip of ironwork.
    def face(s,points,coords=None):
        if coords is None:
            u=rand(.016,.265);v=rand(.017,.244)
            coords=[(u,v+.224),(u+.21,v+.224),(u+.21,v),(u,v)]
        s.quad(*(s.vert(p,u,1-v) for p,(u,v) in zip(points,coords)))
    def rect(u,v,w,h):
        return [(u,v+h),(u+w,v+h),(u+w,v),(u,v)]
    def mural(a=0,b=0,w=1,h=1):
        return rect((.506 if farm or sea else .006)+a*.488,(.506 if wood or sea else .006)+b*.488,w*.488,h*.488)
    fresco=paint('Masonry','FAF5F5','wall')
    shade=paint('Recess','91878F','wall')
    def plate(t,pts,z,depth=.17,leaf=0,coords=None,trim=.05):
        # Solid trapezoids with a recessed ink keyline. Positive depth recedes.
        b=black(leaf)
        s=mat(t,leaf) if isinstance(t,str) else t
        cx=sum(x for x,y in pts)/4; cy=sum(y for x,y in pts)/4
        front=[(x,y,z) for x,y in pts]
        inner=[(x+(cx-x)*trim,y+(cy-y)*trim,z-.017) for x,y in pts]
        back=[(x,y,z+depth) for x,y in pts]
        for j in range(4):
            k=(j+1)%4
            b.plate([front[j],front[k],inner[k],inner[j]])
            side=[front[j],back[j],back[k],front[k]]
            if j in (1,3) and t=='Door':face(mat('Rail',leaf),side,rect(.57,.03,.036,.44))
            elif j==2 and t=='Stone':face(mat('Stone',leaf),side)
            else:b.plate(side)
        face(s,inner,coords)
        face(s,back,coords)
    def slab(t,x,y,w,h,z,d=.16,leaf=0,coords=None,trim=.05):
        plate(t,[(x-w/2,y-h/2),(x+w/2,y-h/2),(x+w/2,y+h/2),(x-w/2,y+h/2)],z,d,leaf,coords,trim)
    def stave(t,a,b,w,z,depth=.14,leaf=0,coords=None):
        dx=b[0]-a[0];dy=b[1]-a[1]
        l=m.hypot(dx,dy)
        p,q=dy/l*w*.5,-dx/l*w*.5
        plate(t,[(a[0]-p,a[1]-q),(a[0]+p,a[1]+q),(b[0]+p,b[1]+q),(b[0]-p,b[1]-q)],z,depth,leaf,coords)
    def band(x,y,w,h,z,leaf=0):
        slab('Strap',x,y,w,h,z,.064,leaf,rect(.012,.505+.125*rng.randrange(4),.474,.113),.075)
    def plank(i):
        return rect(.51+.124*(i%4),.014,.104,.469)
    def hoop(x,y,r,z,s,th=.017,n=12):
        def p(i):return x+r*cos(i*2*pi/n),y+r*sin(i*2*pi/n),z
        for i in range(n):s.beam(p(i),p(i+1),th,n=4)
    def crest(x,y,z,r):
        ink.beam((x,y,z+.13),(x,y,z),r*1.14,r*1.07,16)
        hoop(x,y,r*1.025,z-.014,copper,.035,20)
        s=mat('Seal')
        def ring(a):return s.vert((x+r*cos(a),y+r*sin(a),z-.027),.75+.244*cos(a),.25+.245*sin(a))
        center=s.vert((x,y,z-.033),.75,.25)
        for i in range(32):s.t.extend((center,ring(i*pi/16),ring((i+1)*pi/16)))
    def cable(s,a,b,sag,r):
        last=a
        for i in range(1,13):
            t=i/12
            p=add(add(mul(a,1-t),mul(b,t)),(0,-4*sag*t*(1-t),0))
            s.beam(last,p,r,n=5)
            last=p
    if trails:
        # Weather the same stone and timber into the palette of each site.
        stone,oak,rope,verdure={
            'city':('955F5D','C75D47','934530','492126'),
            'farm':('906941','C3A06C','995B2A','473820'),
            'forest':('4D6968','6A9499','536969','193738'),
            'coast':('527778','88A39B','938662','193434')
        }[region]
        cord=paint('Hemp',rope)
        patina=paint('Damp',verdure)
        timber=paint('Weathered',oak,True)
        def rubble(x,z,w,h):
            # Irregular, bevelled silhouettes sink into the uneven ground.
            n=6
            def rock(a,r,b):return (x+w*r*cos(a),b,z+w*r*.69*sin(a))
            rim=[rock(i*pi/3,rand(.71,1.08),h*rand(.52,1)) for i in range(n)]
            centre=(x,h*1.14,z)
            for i in range(n):
                u,v=rim[i-1],rim[i]
                ink.plate([u,v,(v[0],-.05,v[2]),(u[0],-.05,u[2])])
                face(mat('Stone'),[u,v,centre,centre])
                if i%2:patina.beam(u,v,.015,.003,3)
        # Keep the centre line open. A low trail into the original scenery and
        # a single pool of lamplight mark the selected edge from either side.
        def glow(name,col,c,rx,ry,rz,opacity):
            if name not in surfaces: surfaces[name]=Surface(name,col,opacity)
            s=surfaces[name]
            def point(i,r):
                a=i*pi/12
                return s.vert(add(c,(rx*r*cos(a),ry*r*sin(a),rz*r*sin(a))),(1-r)**2)
            for i in range(24):
                for j in range(4):
                    a,b=j/4,(j+1)/4
                    s.quad(point(i,a),point(i+1,a),point(i+1,b),point(i,b))
        glow('Shadow','0B0811',(.35,.054,0),1.65,0,1.1,.94)
        # Loose, worn stepping stones taper away instead of a tile platform.
        for j in range(6):
            z=-1.87+j*.56
            for i in range(3):
                x=-.6+i*.49+.2*sin(j*.92)+rand(-.16,.16)
                if sea:
                    if i==0:
                        slab(timber,x+.31,.014,rand(1.43,1.65),.078,z,.43,coords=plank(j))
                    continue
                if rng.random()<.34:continue
                w=rand(.14,.29)
                rubble(x,z,w,rand(.037,.068))
        for i in range(22):
            x=rand(.12,1.42); y=rand(.035,.14)
            rubble(x,rand(-.5,.34),rand(.068,.206),y)
        if city:
            # Shell of a street corner and a wrought-iron lamp standard.
            for j in range(5):
                for i in range(3 if j<2 else 1):
                    x=.56+i*.46+.10*(j%2)
                    slab('Stone',x,.175+j*.324,.475,.324,rand(-.27,-.19),.62,trim=.126)
            for i in range(18):
                x=rand(.41,1.72)
                rubble(x,rand(-.64,-.22),rand(.089,.243),rand(.073,.34))
            for i in range(3):
                slab('Stone',.61,1.59+.097*i,.72-.12*i,.098,-.34,.69)
            ink.beam((.615,1.56,0),(.615,3.54,0),.117,.05,8)
            for y in (1.86,2.1,2.95,3.26):
                copper.beam((.615,y,0),(.615,y+.09,0),.135,.089,8)
            ink.beam((.615,3.43,0),(.615,3.98,0),.147,.001,5)
            ink.beam((-.221,3.21,0),(.72,3.21,0),.048)
            for i in range(3):hoop(.443-.212*i,3.02+.045*i,.149-.023*i,-.023,ink,.028)
            chainY=3.21
        else:
            chainY=3.04 if wood else 2.85
            if wood:
                # A snapped willow. The support grows out of the embankment.
                pts=[(.83,-.11,.16),(.56,.74,.08),(.81,1.68,0),(.52,2.46,.06),(.21,3.14,0),(.43,3.96,.14)]
                for i,(a,b) in enumerate(zip(pts,pts[1:])):
                    w=.36-.048*i
                    ink.beam(a,b,w,w-.04,8)
                    stave(timber,a[:2],b[:2],w*1.42,-w+.036,.143,coords=plank(i))
                    leafage.beam(add(a,(-w*.26,0,-w-.07)),add(b,(-w*.49,0,-w-.046)),w*.22,.009,4)
                for i in range(13):
                    a=rand(0,2*pi)
                    ink.beam((.75,rand(.3,.88),.1),(.72+.92*cos(a),.018,.91*sin(a)),.141,.017)
                for i in range(9):
                    root=(.64+rand(-.16,.19),.255,-.12)
                    bend=(root[0]+rand(-.42,.51),.056,rand(-.89,-.42))
                    patina.beam(root,bend,.074,.025)
                    ink.beam(bend,add(bend,(rand(-.28,.27),-.04,-.219)),.031,.003)
                for j in range(7):
                    y=rand(1.48,3.44)
                    a=(.54,y,.09);b=(rand(.91,1.58),y+rand(.35,.83),-.054)
                    ink.beam(a,b,.137,.004)
                    ink.beam(add(a,mul(sub(b,a),.53)),add(b,(-.29,.34,0)),.068,.003)
                    for i in range(7):
                        p=add(a,mul(sub(b,a),rand(.46,1)))
                        end=add(p,(rand(-.186,.104),rand(-.67,-.09),-.088))
                        ink.beam(p,end,.066,.002,4)
                        (patina if i%3 else leafage).beam(add(p,(0,.02,-.029)),end,.039,.001,4)
                ink.beam((.46,2.97,0),(-.39,3.22,0),.136,.032)
                ink.beam((-.24,3.16,0),(-.39,3.53,0),.066,.007)
            else:
                # A splintered hitching post or a salt-worn dock bollard.
                stave('Door',(.61,-.12),(.45,chainY+.28),.32,-.161,.34,coords=plank(2))
                stave(timber,(.012,chainY),(.72,chainY+.073),.146,-.084,.15,coords=plank(1))
                stave(timber,(.51,chainY-.58),(.104,chainY),.106,-.19,.137,coords=plank(0))
                for i in range(3):
                    band(.613-.045*i,.56+i*1.105,.368,.114,-.244)
                if farm:
                    for k in range(2):
                        x=1.09+k*.58
                        stave('Door',(x,0),(x+.07,1.51-.32*k),.203,.05+k*.26,.147,coords=plank(k))
                    for y in (.39,.97):
                        stave(timber,(.6,y),(1.83,y-.26),.176,-.137,.103,coords=plank(3))
                    for i in range(32):
                        x=rand(.84,1.66);y=rand(.39,1.08);a=rand(-.29,.26)
                        rust.beam((x,.06,-.23),(x+a,y,-.29),.014,.006,3)
                        edge.beam((x+a,y,-.29),(x+1.27*a,y+.169,-.29),.027,.001,4)
                else:
                    for x,z,h in ((1.59,.48,1.35),(-1.38,.67,.91),(-1.3,-1.03,.82)):
                        slab(timber,x,h*.44,.264,h,z,.29,coords=plank(3))
                        for i in range(3):band(x,h*.75+i*.045,.292,.05,z-.072)
                    for i in range(2):
                        cable(ink,(.56,1.77-i*.36,0),(1.59,1.1-i*.32,.48),.236,.051)
                        cable(copper,(.56,1.77-i*.36,-.038),(1.59,1.1-i*.32,.44),.236,.026)
                    cable(ink,(-1.3,.684,-1.03),(-1.38,.76,.67),.243,.046)
                    for i in range(4):
                        # Loose coils tied over the crosspin.
                        x=.74+i*.026
                        hoop(x,.833,.292+.019*i,-.232-i*.031,ink,.039,18)
                        hoop(x,.833,.292+.019*i,-.262-i*.031,cord,.021,18)
                    for i in range(5):
                        a=(.573+i*.035,1.022,-.373)
                        ink.beam(a,add(a,(-.088,.22,.209)),.032)
                        cord.beam(add(a,(0,0,-.021)),add(a,(-.096,.228,.178)),.015)
                    for i in range(3):
                        cable(cord,(.39,1.93+i*.047,-.209),(.717,1.855+i*.047,-.202),.054,.031)
                    for i in range(36):
                        p=(rand(.47,.748),rand(.18,.63),-.24)
                        patina.beam(p,add(p,(0,.037,-.05)),.061,.049,5)
                        if i%2:bevel.beam(add(p,(0,.036,-.051)),add(p,(0,.039,-.068)),.032,.013,5)
        # A common light gives a stable match at the handover even at forks.
        ink.beam((0,chainY+.04,0),(0,2.564,0),.022)
        hoop(0,2.612,.073,-.015,copper,.018)
        ink.beam((0,2.43,0),(0,2.586,0),.271,.048,6)
        fire.beam((0,1.984,0),(0,2.421,0),.144,.215,6)
        for i in range(6):
            a=i*pi/3
            def bar(r,y):return r*cos(a),y,r*sin(a)
            ink.beam(bar(.155,1.973),bar(.222,2.432),.026,.028,5)
            ink.beam(bar(.175,2.039),bar(.22,2.36),.009,.013,4)
        for y,r in ((2.42,.235),(1.957,.188)):
            copper.beam((0,y-.034,0),(0,y+.031,0),r,r,6)
        ink.beam((0,1.951,0),(0,1.812,0),.19,.023,6)
        glow('Halo','FF973F',(0,2.21,-.26),1.25,1.25,0,.68)
        glow('Halo','FF973F',(0,2.21,-.27),.56,.56,0,.68)
        for i in range(14):
            x=rand(-.82,1.32);z=rand(-1.38,.53)
            edge.beam((x,.075,z),(x+rand(.038,.173),.076,z),.009,.001,3)
        write(folder,'trail',list(surfaces.values()))
        return
    # The reveal is a shallow forced-perspective vault. Its ribs, path and
    # torch brackets actually recede behind the two outward-swinging leaves.
    def tunnel():
        # The vanishing point picks up light from the sky on the far side.
        dusk=paint('Dusk',dict(city='A1401D',farm='BC7023',forest='236177',coast='408281')[region])
        slab(ink,0,2.4,3.55,5.25,1.52)
        slab(dusk,0,1.94,.43,.51,1.495)
        slab(night,0,1.72,.44,.34,1.489)
        for j in range(14):
            x=rand(-.115,.115)
            h=rand(.07,.24)
            if city:
                slab(ink,x,1.79+h*.31,.037,h*.69,1.478,.012)
                ink.beam((x,1.79+h*.62,1.477),(x+.003,1.79+h,1.477),.035,.001,4)
            elif sea:
                ink.beam((x,1.79,1.477),(x-.024,1.79+h,1.477),.007,.003,4)
                ink.beam((x-.045,1.77+h,1.477),(x+.019,1.78+h,1.477),.004,.003,4)
            else:
                ink.beam((x,1.79,1.477),(x+.014,1.79+h,1.477),.026,.003,4)
        corona=Surface('Halo','FF8D30',.78)
        surfaces['Halo']=corona
        def torch(x,y,z,k,sign):
            # Tapered wall bracket, fluted cup, broken flame and mesh falloff.
            p=lambda u,v,w:(x+sign*u*k,y+v*k,z+w*k)
            ink.beam(p(.28,-.39,.06),p(0,-.14,0),.048*k,.028*k,5)
            ink.beam(p(.28,-.08,.05),p(.026,-.18,0),.027*k,n=5)
            ink.beam(p(0,-.24,0),p(0,-.038,0),.049*k,.14*k,7)
            copper.beam(p(0,-.088,0),p(0,-.062,0),.134*k,.14*k,7)
            for j in range(6):
                dx=rand(-.091,.091)
                h=rand(.075,.19)
                mid=p(dx*.83-.021,h*.57,-.015)
                ember.beam(p(dx,-.045,0),mid,.041*k,.033*k,5)
                ember.beam(mid,p(dx*.94+.03,h,-.015),.035*k,.001,5)
            fire.beam(p(0,-.025,-.043),p(-.023,.062,-.042),.063*k,.044*k,6)
            fire.beam(p(-.023,.062,-.042),p(.023,.148,-.034),.044*k,.001,5)
            for j,(rad,level) in enumerate(((0,1),(.105,.63),(.24,.26),(.42,.086),(.82,0))):
                for i in range(17):
                    a=i*pi/8
                    v=corona.vert(p(rad*cos(a),.06+rad*sin(a),-.08),level)
                    if i and j:corona.quad(v-18,v-17,v,v-1)
        def rib(t,side):
            scale=(1-.87*t)**1.35
            z=.195+1.26*t
            return [(x*scale*side,1.94+(y-1.94)*scale,z)
                    for x,y in ((1.68,0),(1.68,2.95),(1.4,3.57),(.81,4.14),(0,4.46))]
        for i in range(8):
            t=i/8; u=t+.125
            for sign in (-1,1):
                a=rib(t,sign);b=rib(u,sign)
                for j in range(4):
                    if j==0:
                        face(shade if i>4 else fresco,[a[j],b[j],b[j+1],a[j+1]],mural(.5*(i%2),0,.5,1))
                    else:face(mat('Vault'),[a[j],b[j],b[j+1],a[j+1]])
                    if i%2==0:
                        ink.beam(a[j],a[j+1],.12*(1-.89*t),n=5)
                        rust.beam(add(a[j],(0,0,-.087*(1-.89*t))),add(a[j+1],(0,0,-.087*(1-.89*t))),.046*(1-.89*t),n=4)
                        if j==0:
                            k=(1-.87*t)**1.35
                            torch(a[0][0]*.815,1.94+.078*k,a[0][2],k,sign)
                left=rib(t,-sign)[0];far=rib(u,-sign)[0]
                if sign==1:
                    face(mat('Vault'),[left,a[0],b[0],far])
                    ink.beam(left,a[0],.032*(1-.89*t),n=4)
                    copper.beam(add(left,(.07,.026,0)),add(a[0],(-.07,.026,0)),.013*(1-.89*t),n=4)
                p=add(a[0],(0,.028*(1-t),0));q=add(b[0],(0,.028*(1-u),0))
                night.beam(p,q,.055*(1-t),.055*(1-u),5)
        for i in range(15):
            x=rand(-.24,.24);y=rand(1.81,2.13)
            ember.beam((x,y,1.43),(x+.005,y+rand(.006,.026),1.43),rand(.002,.006),.001,4)
    tunnel()
    # Broad, chipped stone apron and a seam of reflected lantern light.
    for i in range(3):
        z=-1.24+.42*i; y=.004+i*.043
        for j in range(7):
            x=(j-3)*.65+(.11 if i%2 else 0)
            slab('Stone',x,y,.655,.094,z+rand(-.04,.04),.485,trim=.1)
            if rng.random()<.58:
                edge.beam((x-.29,y+.052,z-.05),(x+rand(-.13,.23),y+.052,z-.05),.012,.002,3)
    # Twin doors with inset viewing grilles, hand-forged straps, knobs and ring pulls.
    radius=1.65
    def roof(x):
        t=abs(x)/radius
        if city:return 5.11-.88*t-.84*t**3
        if sea:return 3.98+.26*(1-t*t)
        if farm:return 4.93-1.25*t
        return 4.26-.32*t*t
    for side in (-1,1):
        s=side
        iron=black(s); gl=shine(s)
        steel=paint('Band','3B3540',False,s)
        for j in range(6):
            a=.017+j*.27; b=a+.269
            x0,x1=sorted((s*a,s*b))
            cap0,cap1=roof(x0)-.048,roof(x1)-.048
            def board(bottom,top0,top1,t0,t1):
                u=plank(j)
                hull=sea or farm and bottom<1
                panel=paint('Hull','D4C1A6' if farm else 'B7CFD6','wall',s) if hull else 'Door'
                span=mural(.5+(j if s>0 else -j-1)/12,t0,1/12,t1-t0) if hull else rect(u[0][0],.014+t0*.46,.105,(t1-t0)*.46)
                plate(panel,[(x0,bottom),(x1,bottom),(x1,top1),(x0,top0)],-.006+rand(-.01,.01),.132,s,span,.045)
            if j in (1,2,3,4):
                board(.166,2.28,2.28,.44,1)
                board(2.97,cap0,cap1,0,.285)
                x=(x0+x1)/2
                iron.beam((x,2.24,0),(x,3.03,0),.049,.044,5)
                gl.beam((x-.019,2.28,-.04),(x-.019,2.90,-.04),.011,.002,3)
                for y in (2.54,2.78):steel.beam((x,y-.062,0),(x,y+.068,0),.088,.062,5)
            else: board(.166,cap0,cap1,0,1)
            # Tiny raised splinter along the end grain.
            x=(x0+x1)/2
            for k in range(2):
                start=x+rand(-.09,.09);y=rand(.56,1.9)
                (gl if j%3==0 else iron).beam((start,y,-.041),(start+.015,y+rand(.05,.24),-.04),.011,.001,3)
        for y in (.36,2.23,3.006):
            band(.835*s,y,1.64,.177,-.104,s)
        # Structural cross brace and bottom kick plates.
        stave('Rail',(1.53*s,.46),(.15*s,1.88),.17,-.111,.087,s,plank(1))
        if farm or wood:stave('Rail',(.13*s,.46),(1.53*s,1.88),.153,-.119,.09,s,plank(3))
        if city:stave('Strap',(.10*s,4.9),(1.58*s,3.29),.155,-.12,.08,s,rect(.01,.51,.47,.112))
        for x in (.094,1.53):
            top=roof(x)-.19
            slab(iron,x*s,(.16+top)/2,.089,top-.16,-.149,.066,s)
            for y in (.38,1.71,2.24,3.01,top-.06):
                gl.beam((x*s,y,-.16),(x*s,y,-.202),.04,.019,5)
        for y in (.77,1.95,3.26):
            x=s*1.65
            iron.beam((x,y-.176,.052),(x,y+.176,.052),.115,n=8)
            gl.beam((x,y+.109,.052),(x,y+.135,.052),.12,n=8)
            band(1.26*s,y,.75,.149,-.188,s)
        x=.322*s
        iron.beam((x,1.77,-.155),(x,1.77,-.252),.18,.138,8)
        gl.beam((x,1.77,-.246),(x,1.77,-.326),.085,.06,8)
        hoop(x,1.608,.151,-.309,iron,.043)
        hoop(x,1.608,.151,-.347,gl,.014)

    # Separate regional silhouettes at gameplay scale.
    for s in (-1,1):
        x=2.04*s
        high=roof(radius)
        # A broken wall on each side ties the portal to the rest of the street.
        start=2.04*s
        end=(3.07 if s<0 else 3.31)*s
        height=high*(.83 if s<0 else .62)
        wing=[(start,-.024,.28),(end,-.024,.56),(end,height-.32,.56),(start,height+.32,.28)]
        face(fresco,wing,mural(.605 if city and s>0 else 0,0,.39,1))
        ink.beam(wing[2],wing[3],.124,.18,5)
        ink.beam(wing[1],wing[2],.092,.086,6)
        if city or wood:
            slab('Stone',end,.227,.45,.48,.13,.86)
        else:
            stave('Rail',(end,.01),(end+.06*s,height+.14),.162,.287,.39,coords=plank(1))
        slab(ink,x,high/2,.83,high+.11,-.069,.86)
        if city:
            for i in range(7):
                h=high/7
                w=.68+rand(0,.15)
                slab('Stone',x,h*(i+.48),w,h-.009,rand(-.32,-.21),1,trim=.083)
            for i in range(4):
                slab('Stone',s*(2.615-.04*i),.27+i*.47,.52-.09*i,.44,.03+.09*i,.8,trim=.09)
        else:
            for i in (-1,0,1):
                dx=x+i*.241; tip=high+rand(.35,.68)
                stave('Door',(dx,0),(dx+.086*s,tip),.27,-.264+rand(-.05,.05),.66,coords=plank(i+1))
                if wood or sea:
                    ink.beam((dx+.086*s,tip-.13,-.04),(dx+s*.138,tip+.4,-.115),.226,.002,5)
            for y in (.60,1.53,high-.12):band(x,y,.88,.181,-.419)
        slab('Stone',x,.26,1.047,.54,-.54,1.226,trim=.1)
        slab('Stone',x,.58,1.13,.14,-.592,1.26)
        slab('Stone',x,high-.09,1.072,.22,-.418,1.125)
        slab('Stone',x,high+.099,.98,.14,-.39,.94)
        # Spalled fragments around the footing.
        for j in range(8):
            dx=s*rand(1.86,2.88);z=rand(-1.06,-.48);r=rand(.044,.18)
            ink.beam((dx,-.012,z),(dx+.06,.84*r,z+.05),r,.78*r,5)
            (bevel if j%2 else rust).beam((dx+.06,.84*r,z+.05),(dx+.072,r,z+.057),r*.76,r*.6,5)
        if city:
            for i in (-1,0,1):
                dx=x+.216*i
                h=4.66-.37*abs(i)
                ink.beam((dx,high,0),(dx,h,0),.08,.044,5)
                ink.beam((dx,h-.17,0),(dx,h+.28,0),.162,.003,4)
                edge.beam((dx,h-.15,-.148),(dx,h+.26,0),.037,.001,3)
            for i in range(2):
                hoop(x,high+.29*i+.36,.171,-.207,copper,.035)
        if farm:
            # Pulley wheel, sagging traces, broken spokes.
            yy=3.35
            hoop(x,yy,.42,-.50,ink,.083,12)
            hoop(x,yy,.401,-.57,rust,.043)
            for i in range(8):
                ink.beam((x,yy,-.51),(x+.46*sin(i*pi/4),yy+.46*cos(i*pi/4),-.51),.049,n=4)
            copper.beam((x,yy,-.45),(x,yy,-.64),.134,.08,6)
            for j in range(12):
                a=(j-5)*.12
                base=(x+.46*s,.12,-.54);tip=(x+.43*s+a,rand(.74,1.5),-.53-.23*a)
                rust.beam(base,tip,.016,.009,3)
                edge.beam(tip,add(tip,(.07*a,.168,0)),.037,.002,4)
        if wood:
            # Roots lock the palisade together, with alternating wet facets.
            face(fresco,[(x-.4,.52,-.357),(x+.4,.52,-.357),(x+.4,4.33,-.357),(x-.4,4.33,-.357)],mural(.57 if s>0 else 0,0,.28,1))
            for j in range(3):
                p=(x+s*rand(.12,.95),.02,-.8)
                for k in range(1,8):
                    q=(x+s*.37*cos(j+1.05*k),.633*k,-.47+.086*sin(k+j))
                    ink.beam(p,q,.097-.009*k,.094-.009*k,5)
                    leafage.beam(add(p,(0,.02,-.1+.009*k)),add(q,(.05,0,-.094+.009*k)),.023,.004,4)
                    if k>=4:ink.beam(p,add(p,(s*rand(.26,.64),.6,.02)),.14,.005,5)
                    p=q
        if sea:
            for y in (.81,1.28,3.55):
                for i in range(3):
                    a=(x-s*.43,y+i*.068,-.355);b=(x+s*.46,y+i*.08+.14,-.39)
                    cable(ink,a,b,.1,.049)
                    cable(copper,add(a,(0,.001,-.04)),add(b,(0,.001,-.04)),.1,.024)
            for i in range(19):
                a=(x+rand(-.4,.4),rand(.12,.55),-.535)
                ink.beam(a,add(a,(.02,.04,-.11)),.089,.061,6)
                bevel.beam(add(a,(.02,.04,-.11)),add(a,(.01,.058,-.154)),.055,.038,5)
    # Keystone, lintel and cornice. Each voussoir has its own textured face.
    intervals=16 if city else 10
    for i in range(intervals):
        a,b=((j/intervals*2-1)*radius for j in (i,i+1))
        ya,yb=roof(a),roof(b)
        # Solid spandrel between the regional roofline and the common vault.
        if city or farm:
            plate(ink,[(a,2.98),(b,2.98),(b,yb+.12),(a,ya+.12)],1.538,.09)
            plate(soot,[(a,ya-.026),(b,yb-.026),(b,yb+.34),(a,ya+.34)],-.15,.71)
        row=.47+rand(-.04,.063)
        if city:
            plate('Stone',[(a,ya),(b,yb),(b*1.231,yb+row),(a*1.231,ya+row)],rand(-.31,-.23),1.01,trim=.092)
        else:
            plate('Stone' if wood else 'Rail',[(a,ya),(b,yb),(b,yb+.26),(a,ya+.26)],-.17,.79,coords=None if wood else plank(i))
        ink.beam((a,ya-.01,-.258),(b,yb-.01,-.258),.06,n=5)
        (edge if city else bevel).beam((a,ya+.05,-.362),(b,yb+.05,-.362),.033,.021,4)
    if city:
        slab('Stone',0,5.25,.78,.85,-.37,.96)
        crest(0,5.09,-.564,.398)
    elif farm:
        for s in (-1,1):
            stave('Door',(s*2.68,3.524),(-s*.34,5.75),.36,-.35,.8,coords=plank(2))
            stave('Rail',(s*2.5,3.43),(0,5.27),.16,-.487,.38,coords=plank(0))
            cable(ink,(s*2.05,3.61,-.77),(0,5.42,-.47),.46,.028)
        crest(0,4.87,-.604,.326)
    elif wood:
        stave('Door',(-2.51,4.486),(2.55,4.497),.37,-.33,.68,coords=plank(1))
        for s in (-1,1):
            for i in range(7):
                x=s*(.42+.26*i);h=rand(.26,.958)
                ink.beam((x,4.48,-.02),(x+.12*s,4.51+h,.033),.207,.007,4)
                leafage.beam((x,4.481,-.217),(x+.12*s,4.49+h,.02),.073,.003,4)
            for j in range(3):
                cable(ink,(s*2.32,4.88,-.541),(0,4.56,-.56),rand(.4,.69),.034)
            for j in range(19):
                x=rand(.29,2.23)*s;y=4.48+rand(-.117,.19)
                dx=rand(-.23,.17)
                h=rand(.16,.66)
                ink.beam((x,y,-.55),(x+dx,y-h,-.572),.082,.004,4)
                leafage.beam((x,y,-.633),(x+dx,y-h*.93,-.589),.034,.002,4)
                if j%3==0:edge.beam((x,y,-.67),(x+dx*.68,y-h*.7,-.62),.008,.001,3)
        crest(0,4.42,-.654,.37)
    else:
        stave('Door',(-2.72,4.356),(2.67,4.422),.42,-.37,.74,coords=plank(3))
        for s in (-1,1):
            ink.beam((s*2.31,4.038,-.32),(s*2.962,5.178,-.28),.16,.093,6)
            for j in range(3):
                cable(ink if j!=1 else copper,(s*2.87,5.01,-.36),(0,4.97,-.38),.64+.238*j,.047 if j!=1 else .018)
        # Raised anchor.
        for s in (-1,1):
            ink.beam((0,3.93,-.62),(.56*s,4.21,-.62),.095,.055,5)
            ink.beam((.56*s,4.21,-.62),(.56*s,4.474,-.62),.152,.003,4)
            bevel.beam((0,3.88,-.68),(.56*s,4.18,-.68),.022,.008,4)
        ink.beam((0,3.93,-.62),(0,4.86,-.62),.108,.066,6)
        copper.beam((-.34,4.67,-.62),(.34,4.67,-.62),.055,n=4)
        hoop(0,5.01,.154,-.62,ink,.06)
        hoop(0,5.01,.154,-.677,edge,.021)
    write(folder,'threshold',list(surfaces.values()))

if __name__=='__main__':
    atlas=Path(sys.argv[1]).resolve(strict=True)
    for region in ('city','coast','farm','forest'):
        folder=Path(sys.argv[2])/('dd2_'+region)
        folder.mkdir(parents=True,exist_ok=False)
        os.link(atlas,folder/'hardware.png')
        if "--trails" not in sys.argv: os.link(atlas.with_name('masonry.png'),folder/'masonry.png')
        gate(region,folder,trails="--trails" in sys.argv)
