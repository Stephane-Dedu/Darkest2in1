import sys,struct; sys.path.insert(0,'/tmp')
from fev import *
def fsbnames(f):
    d=open(f,'rb').read(); i=d.find(b'FSB5')
    v,n,sh,ns,ds,mode=struct.unpack('<6I',d[i+4:i+28]); base=i+60+sh
    off=[struct.unpack('<I',d[base+4*k:base+4*k+4])[0] for k in range(n)]
    return [d[base+o:d.index(b'\0',base+o)].decode() for o in off]
class R:
    def __init__(s,b,o=0): s.b=b; s.o=o
    def u16(s): v=struct.unpack_from('<H',s.b,s.o)[0]; s.o+=2; return v
    def arr(s):
        v=s.u16(); n=v>>1; out=[]
        size=s.u16() if v&1 and n else 0
        for _ in range(n):
            z=size if v&1 else s.u16(); out.append(s.b[s.o:s.o+z]); s.o+=z
        return out
def marks(F):
    names=fsbnames(F); h=head(F); wav={}; wai={}; res=[]
    for p,c,o in chunks(h,0,len(h)):
        if not c: continue
        k,b=c
        if k=='WAV ': wav[b[:16]]=struct.unpack('<HIII',b[16:30])
        if k=='WAIB': wai[b[:16]]=b[16:32]
        if k=='TLNB':
            r=R(b,32); boxes=r.arr()+r.arr(); c3=r.arr(); mk=r.arr(); last=r.arr()
            assert r.o==len(b),(r.o,len(b))
            res.append((boxes,sorted(struct.unpack_from('<I',m,16)[0]/48000 for m in mk)))
    out=[]
    for boxes,mk in res:
        for x in boxes:
            g=x[:16]; a,l=struct.unpack_from('<II',x,16)
            w=wai.get(g); out.append((names[wav[w][2]] if w in wav else None,round(a/48000,2),round(l/48000,2),[round(m,2) for m in mk]))
    return out
if __name__=='__main__':
    o=marks('/home/user/dd1/audio/secondary_banks/voiceover.bank'); print(len(o),sum(1 for x in o if x[0]))
    print([x for x in o if x[1]>0][:5]); print([x for x in o if not x[0]][:9])
    import subprocess,json
    texts={}
    import re
    for l in subprocess.run(['python3','/tmp/dd1text.py','str_vo_','5000'],capture_output=True,text=True).stdout.split('\n'):
        m=re.match(r'\S+ (str_vo_\S+)_(\d+) =',l)
        if m: texts.setdefault(m.group(1),set()).add(int(m.group(2)))
    bad=[]
    for n,a,l,mk in o:
        if not n: continue
        t=texts.get('str_'+n.lower()) or texts.get('str_'+n); 
        if t is None or len(t)!=len(mk)+1: bad.append((n,l,mk,sorted(t) if t else None))
    print(len(bad)); [print(b) for b in bad[:40]]
