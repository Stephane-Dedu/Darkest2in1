# dd2amb.py <bank> <regex> <out folder>: the bank's Vorbis recordings as ogg files
import sys,re,os,fsb5
d=open(sys.argv[1],'rb').read(); r=re.compile(sys.argv[2]); out=sys.argv[3]; os.makedirs(out,exist_ok=True)
at=d.find(b'FSB5'); f=fsb5.load(d[at:]); n=0
for s in f.samples:
    if r.search(s.name):
        p=os.path.join(out,s.name+'.ogg')
        if not os.path.exists(p): open(p,'wb').write(f.rebuild_sample(s))
        n+=1
print(os.path.basename(sys.argv[1]),n)
