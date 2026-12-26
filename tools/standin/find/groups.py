import sys,re,collections
G=collections.OrderedDict()
for l in open(sys.argv[1]):
    m=re.match(r'(.*?)  ([\d.]+)s (\d)ch',l)
    if not m: continue
    n,s,c=m.group(1),float(m.group(2)),m.group(3)
    k=re.sub(r'(_|\b)\d+$','',n)
    G.setdefault(k,[]).append((s,c))
r=re.compile(sys.argv[2],re.I)
for k in sorted(G):
    if r.search(k):
        v=G[k]; print(f"{k} x{len(v)} {min(a for a,_ in v):.0f}-{max(a for a,_ in v):.0f}s {v[0][1]}ch",end=' | ')
print()
