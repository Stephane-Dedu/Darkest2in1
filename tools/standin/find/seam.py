# how well a recording goes round: loudness of its first and last 60 ms against the whole, and the step at the seam
import sys,subprocess,numpy as np
for p in sys.argv[1:]:
    raw=subprocess.run(['ffmpeg','-v','error','-i',p,'-f','f32le','-ar','44100','-ac','1','-'],capture_output=True).stdout
    x=np.frombuffer(raw,np.float32); r=lambda a:10*np.log10((a**2).mean()+1e-12); n=2646
    whole=r(x); typical=np.abs(np.diff(x)).mean(); e=[r(x[i*n:(i+1)*n])-whole for i in (0,1,2,5)]; f=[r(x[len(x)-(i+1)*n:len(x)-i*n])-whole for i in (0,1,2,5)]
    print(p.split('/')[-1][:-4], 'start',' '.join(f'{v:.0f}' for v in e),'| end',' '.join(f'{v:.0f}' for v in f),f'| step {abs(x[0]-x[-1])/typical:.1f}')
