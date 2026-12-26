"""mix.py <log> <out.wav> [from] [to]: the sound of a stand-in's run (FMODLOG=file), and how loud each kind of it is"""
import sys,os,re,subprocess,glob,collections
import numpy as np
RATE=48000; WAV='/home/user/rec/wav'; DD1='/home/user/dd1/audio/secondary_banks'
DD2='/mnt/user-data/uploads/game/Darkest Dungeon II_Data/StreamingAssets/Audio'
FAD=['music','ambience','voiceover']
def names(bank):
    out=subprocess.run(['python3','-I','/tmp/fsbls.py',bank],capture_output=True,text=True).stdout
    return {l.split('  ')[0]:l for l in out.splitlines()}
_index=None
def index():
    global _index
    if _index is None:
        _index={}
        for b in sorted(glob.glob(DD2+'/biome_*.bank')): 
            for n in names(b): _index.setdefault(n,b)
        for b in sorted(glob.glob(DD1+'/*.bank')):
            for n in names(b): _index[n]=b
    return _index
def fetch(want):
    """makes wav/ogg files of the recordings"""
    need=[n for n in want if not glob.glob(f'{WAV}/{glob.escape(n)}.*')]
    if not need: return
    by=collections.defaultdict(list)
    for n in need: by[index().get(n)].append(n)
    for bank,ns in by.items():
        if bank is None: print('not found:',ns); continue
        if os.path.basename(bank)[:-5] in FAD:
            for n in ns: subprocess.run(['dotnet','/home/user/look/loud/bin/Release/net8.0/loud.dll',bank,n,WAV],capture_output=True)
        if [n for n in ns if not os.path.exists(f'{WAV}/{n}.wav')]:
            import fsb5
            d=open(bank,'rb').read(); at=0
            while True:
                at=d.find(b'FSB5',at)
                if at<0: break
                try: f=fsb5.load(d[at:])
                except Exception: at+=4; continue
                for s in f.samples:
                    if s.name in ns and not os.path.exists(f'{WAV}/{s.name}.wav'):
                        try: open(f'{WAV}/{s.name}.ogg','wb').write(f.rebuild_sample(s))
                        except Exception as e: print(s.name,e)
                at+=60
def load(n,cache={}):
    if n not in cache:
        p=glob.glob(f'{WAV}/{glob.escape(n)}.*')
        if not p: cache[n]=None; return None
        ch=int(subprocess.run(['ffprobe','-v','error','-show_entries','stream=channels','-of','csv=p=0',p[0]],capture_output=True,text=True).stdout.strip() or 1)
        raw=subprocess.run(['ffmpeg','-v','error','-i',p[0],'-ar',str(RATE),'-f','f32le','-'],capture_output=True).stdout
        cache[n]=np.frombuffer(raw,np.float32).reshape(-1,ch)
    return cache[n]
def kind(n,round_):
    if n.startswith('vo_'): return 'voice'
    if re.match('gen_party_foot',n): return 'steps'
    if 'fire_loop' in n: return 'fire'
    if n.startswith(('amb_','sfx_amb','gen_raid')): return 'bed' if round_ else 'noise'
    if re.match('Explore|mus_|Mournweald|Town_Stereo|Combat|Camp|Swine|Cove|Ruins',n,re.I) and not n.startswith('gen'): return 'music'
    return 'other'
def loud(x):
    b=int(RATE*.4); ms=np.array([(x[i:i+b]**2).mean() for i in range(0,len(x)-b,b)]) if len(x)>b else np.array([1e-12]); g=ms[ms>=ms.mean()*.1]; return 10*np.log10((g.mean() if len(g) else 0)+1e-12)
def top(x):
    """how loud its loud moments are: the 90th part of the .1 s blocks in which it is heard at all"""
    b=int(RATE*.1); ms=np.array([(x[i:i+b]**2).mean() for i in range(0,len(x)-b,b)]); ms=ms[ms>1e-9]; return 10*np.log10(np.percentile(ms,90)+1e-12) if len(ms) else -99
def mix(log,a=0,z=None):
    V=collections.OrderedDict(); last=0
    for l in open(log):
        w=l.rstrip('\n').split('\t'); t=float(w[0]); last=max(last,t)
        if w[1]=='play': V[w[2]]=dict(name=w[3],round=w[4]=='round',vol=[],pan=[],clear=1,stop=None,go=None,frm=0)
        elif w[2] in V:
            v=V[w[2]]
            if w[1]=='go': v['go']=float(w[3]); v['frm']=float(w[4])
            elif w[1]=='vol': v['vol'].append((t,float(w[3])))
            elif w[1]=='pan': v['pan'].append((t,float(w[3])))
            elif w[1]=='clear': v['clear']=float(w[3])
            elif w[1]=='pitch': v['speed']=float(w[3])
            elif w[1]=='stop' and v['stop'] is None: v['stop']=t
    z=z or last+1; n=int((z-a)*RATE); out=collections.defaultdict(lambda: np.zeros((n,2),np.float32)); fetch({v['name'] for v in V.values()})
    for v in V.values():
        s=load(v['name'])
        if s is None or v['go'] is None or len(s)==0: continue
        if v.get('speed',1)!=1:
            q=np.arange(0,len(s)-1,v['speed']); k=q.astype(int); s=s[k]+(s[k+1]-s[k])*(q-k)[:,None].astype(np.float32)
        end=v['stop'] if v['stop'] is not None else (z if v['round'] else v['go']+len(s)/RATE-v['frm']); end=min(end,z); beg=max(v['go'],a)
        if end<=beg: continue
        m=int((end-beg)*RATE); at=int((beg-v['go']+v['frm'])*RATE)
        ix=np.arange(at,at+m); x=s[ix%len(s)] if v['round'] else s[np.minimum(ix,len(s)-1)]*(ix<len(s))[:,None]
        tt=beg+np.arange(0,m,480)/RATE; vol=np.interp(np.arange(m),np.arange(0,m,480),np.interp(tt,[p[0] for p in v['vol']] or [0],[p[1] for p in v['vol']] or [1])).astype(np.float32)
        pan=np.interp(np.arange(m),np.arange(0,m,480),np.interp(tt,[p[0] for p in v['pan']] or [0],[p[1] for p in v['pan']] or [0])).astype(np.float32)
        if v['clear']<1:
            # FMOD's low pass gain: a gentle one-pole filter that lets less through above a few kHz
            k=v['clear']; import scipy.signal as sg; c=np.exp(-2*np.pi*(500+4500*k)/RATE); x=sg.lfilter([1-c],[1,-c],x,axis=0).astype(np.float32)*1
        if x.shape[1]==1: y=np.stack([x[:,0]*np.sqrt((1-pan)/2),x[:,0]*np.sqrt((1+pan)/2)],1)
        else: y=np.stack([x[:,0]*np.minimum(1,1-pan),x[:,1]*np.minimum(1,1+pan)],1)
        i0=int((beg-a)*RATE); y=y*vol[:,None]; m=min(m,n-i0); out[kind(v['name'],v['round'])][i0:i0+m]+=y[:m]
    return out
if __name__=='__main__':
    a=float(sys.argv[3]) if len(sys.argv)>3 else 0; z=float(sys.argv[4]) if len(sys.argv)>4 else None
    o=mix(sys.argv[1],a,z); total=sum(o.values())
    print(' '.join(f'{k} {loud(x):.0f}/{top(x):.0f}' for k,x in sorted(o.items())),'| all %.0f peak %.1f'%(loud(total),20*np.log10(np.abs(total).max()+1e-9)))
    if sys.argv[2]!='-':
        p=subprocess.Popen(['ffmpeg','-y','-v','error','-f','f32le','-ar',str(RATE),'-ac','2','-i','-',sys.argv[2]],stdin=subprocess.PIPE); p.communicate(np.clip(total,-1,1).astype(np.float32).tobytes())
