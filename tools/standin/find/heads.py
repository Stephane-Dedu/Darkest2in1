import re,sys
for f in sys.argv[1:]:
    rows=[]
    for l in open(f,errors='ignore'):
        if l.startswith('heads'):
            rows.append([(int(a),int(b),int(c),int(d),int(e),int(g),int(h)) for a,b,c,d,e,g,h in re.findall(r'y(-?\d+) pelvis (-?\d+) head (-?\d+) feet (-?\d+)/(-?\d+) at (-?\d+)/(-?\d+)',l)])
    n=len(rows[0]); print(f, len(rows),'frames')
    for h in range(n):
        p=[r[h][1] for r in rows if len(r)>h]; hd=[r[h][2] for r in rows if len(r)>h]
        rest=p[0]; j=max(abs(b-a) for a,b in zip(p,p[1:])); 
        print(f'  hero {h}: pelvis at rest {rest}, lowest {min(p)} ({100*(min(p)-rest)/rest:.0f}%), highest {max(p)}, largest jump {j}; ', ' '.join(str(x) for x in p))
