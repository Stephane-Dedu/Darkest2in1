import sys,struct; sys.path.insert(0,'/tmp')
from fev import *; from marks import R,fsbnames
def paths():
    h=open('/home/user/dd1/audio/master_banks/master_bank.strings.bank','rb').read()
    b=[x[1] for p,x,o in chunks(h,0,len(h)) if x and x[0]=='STDT'][0]
    o=4; v=struct.unpack_from('<H',b,o)[0]; n=v>>1; size=struct.unpack_from('<H',b,o+2)[0]; o+=4
    u24=lambda o:b[o]|b[o+1]<<8|b[o+2]<<16
    nodes=[u24(o+i*size) for i in range(n)]; o+=n*size
    v=struct.unpack_from('<H',b,o)[0]; g=v>>1; o+=4; guids=[b[o+i*16:o+i*16+16] for i in range(g)]; o+=16*g
    z=struct.unpack_from('<H',b,o)[0]; o+=2; blob=b[o:o+z]; o+=z
    print('blob',z,'left',len(b)-o, b[o:o+8].hex(' '))
    v=struct.unpack_from('<H',b,o)[0]; o+=2; print('leaf hdr',v,v>>1); leaf=[u24(o+3*i) for i in range(g)]; o+=3*g
    v=struct.unpack_from('<H',b,o)[0]; o+=2; print('par hdr',v,v>>1); par=[u24(o+3*i) for i in range(n)]; o+=3*n; print('end',o,len(b))
    def s(i):
        a=nodes[i]
        if a==0xffffff: return ''
        return blob[a:blob.index(b'\0',a)].decode('latin1')
    out={}
    for gi,l in enumerate(leaf):
        t='';k=l;c=0
        while k!=0xffffff and c<99: t=s(k)+t; k=par[k]; c+=1
        out[guids[gi]]=t
    return out
if __name__=='__main__':
    P=paths(); print(len(P)); print([v for v in P.values()][:8]); print([v for v in P.values() if '/vo/' in v][:6])
    h=head('/home/user/dd1/audio/secondary_banks/voiceover.bank')
    ev=[c[1] for p,c,o in chunks(h,0,len(h)) if c and c[0]=='EVTB']; tl={c[1][:16]:c[1] for p,c,o in chunks(h,0,len(h)) if c and c[0]=='TLNB'}
    print([P.get(e[:16]) for e in ev[:4]]); e=ev[0]; print([o for o in range(0,100) if e[o:o+16] in tl])
    mu=[(c[0],c[1]) for p,c,o in chunks(h,0,len(h)) if c and 'MUIT' in p and c[0] in('MUIB','PLST')]
    for m in mu[:4]: print(m[0],m[1].hex(' ',4))
    names=fsbnames('/home/user/dd1/audio/secondary_banks/voiceover.bank')
    wav={}; wai={}; mui={}; last=None
    for p,c,o in chunks(h,0,len(h)):
        if not c: continue
        k,b=c
        if k=='WAV ': wav[b[:16]]=struct.unpack('<HIII',b[16:30])[2]
        if k=='WAIB': wai[b[:16]]=b[16:32]
        if k=='MUIB': last=b[:16]
        if k=='PLST': mui[last]=b
    res={}
    for e in ev:
        t=tl[e[32:48]]; r=R(t,32); boxes=r.arr()+r.arr(); r.arr(); mk=r.arr()
        s=[]
        for x in boxes:
            g=x[:16]; a,l=struct.unpack_from('<II',x,16)
            if g in wai: s.append((names[wav[wai[g]]],a/48000,l/48000))
            elif g in mui:
                b=mui[g]
                for i in range(len(b)-15):
                    if b[i:i+16] in wai: s.append((names[wav[wai[b[i:i+16]]]],a/48000,l/48000))
        res[P[e[:16]]]=(s,sorted(struct.unpack_from('<I',m,16)[0]/48000 for m in mk))
    import json,subprocess,re
    texts={}
    for l in subprocess.run(['python3','/tmp/dd1text.py','str_vo_','5000'],capture_output=True,text=True).stdout.split('\n'):
        m=re.match(r'\S+ (str_vo_\S+)_(\d+) =',l)
        if m: texts.setdefault(m.group(1),set()).add(int(m.group(2)))
    J=json.load(open('/home/user/dd1/audio/narration.json')); miss=[];bad=[];multi=[]; names=set()
    for x in J['entries']:
        for a in x['audio_events']:
            v=a['audio_event']
            if not v or v in names: continue
            names.add(v)
            c=res.get('event:'+v)
            if c is None: miss.append(v); continue
            t=texts.get('str'+v.replace('/','_')); n=len(t) if t else 0
            if n!=len(c[1])+1: bad.append((v,n,[round(q,1) for q in c[1]],[(q[0],round(q[2],1)) for q in c[0]]))
            if len(c[0])!=1: multi.append((v,c[0]))
    print(len(names),'lines; missing',miss); print(len(bad),'text parts differ'); [print('  ',b) for b in bad[:30]]; print('multi'); [print('  ',m) for m in multi[:12]]
    print([k for k in res if k not in {'event:'+v for v in names}][:40])
