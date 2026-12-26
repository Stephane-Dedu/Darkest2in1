# loudness (gated mean square of .4 s blocks, as for DD1's banks), peak and brightness of ogg/wav files, one line a family
import sys,os,re,subprocess,collections
import numpy as np
from concurrent.futures import ThreadPoolExecutor
def one(p):
    raw=subprocess.run(['ffmpeg','-v','error','-i',p,'-ac','1','-ar','24000','-f','f32le','-'],capture_output=True).stdout
    x=np.frombuffer(raw,np.float32)
    if len(x)<100: return None
    bl=9600; ms=np.array([np.mean(x[i:i+bl]**2) for i in range(0,len(x),bl)]); g=ms[ms>=ms.mean()*.1].mean()
    d=np.diff(x); hz=np.sqrt((d**2).mean()/max(1e-12,(x**2).mean()))*24000/6.283
    return 10*np.log10(g+1e-12), 20*np.log10(np.abs(x).max()+1e-9), hz, len(x)/24000
D=sys.argv[1]; r=re.compile(sys.argv[2] if len(sys.argv)>2 else '')
fs=sorted(f for f in os.listdir(D) if r.search(f)); G=collections.OrderedDict()
with ThreadPoolExecutor(4) as ex: R=list(ex.map(lambda f: one(os.path.join(D,f)),fs))
for f,v in zip(fs,R):
    if v: G.setdefault(re.sub(r'_?\d+$','',f[:-4]),[]).append(v)
for k,v in G.items():
    a=np.array(v); print(f"{k} x{len(v)} {a[:,3].mean():.0f}s loud {a[:,0].mean():.0f} ({a[:,0].min():.0f}..{a[:,0].max():.0f}) peak {a[:,1].max():.0f} {a[:,2].mean():.0f}Hz")
