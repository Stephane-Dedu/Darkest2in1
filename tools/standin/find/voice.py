import sys,struct,fsb5,re,subprocess,os
path,pat,out,limit=sys.argv[1],sys.argv[2],sys.argv[3],int(sys.argv[4])
d=open(path,'rb').read()
i=d.find(b'FSB5'); print(os.path.basename(path),'fsb at',i)
f=fsb5.FSB5(d[i:]); print(f.header.mode, len(f.samples))
n=0
for s in f.samples:
    if not re.search(pat,s.name): continue
    try: b=f.rebuild_sample(s)
    except Exception as e: print(s.name,'cannot',e); break
    p=f'{out}/{s.name}.{f.get_sample_extension()}'
    open(p,'wb').write(b); n+=1
    r=subprocess.run(['/usr/local/bin/ffmpeg','-hide_banner','-nostats','-i',p,'-af','ebur128=peak=true','-f','null','-'],capture_output=True,text=True).stderr
    m=re.findall(r'I:\s+(-?[\d.]+) LUFS',r); pk=re.findall(r'Peak:\s+(-?[\d.]+) dBFS',r)
    print(f'{s.name:45s} {s.frequency} {s.channels}ch {s.samples/s.frequency:5.1f}s  I {m[-1] if m else None} LUFS  peak {pk[-1] if pk else None}')
    if n>=limit: break
