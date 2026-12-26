import struct,re,sys
d=open(sys.argv[1],'rb').read()
i=d.find(b'STDT'); p=i+8
u16=lambda p: struct.unpack_from('<H',d,p)[0]
u24=lambda p: d[p]|d[p+1]<<8|d[p+2]<<16
def cnt(p):
    v=u16(p)
    if v&0x8000: return (v&0x7fff)|(u16(p+2)<<15), p+4
    return v,p+2
p+=4
def lst(p,f):
    h,p=cnt(p); n=h>>1; size=0; out=[]
    if h&1 and n: size,p=cnt(p)
    for k in range(n):
        if not h&1: size,p=cnt(p)
        out.append(f(p)); p+=size
    return out,p
nodes,p=lst(p,u24); ids,p=lst(p,lambda p:d[p:p+16])
size,p=cnt(p); text=p; p+=size
c,p=cnt(p); leaves=[u24(p+3*k) for k in range(c)]; p+=3*c
c,p=cnt(p); parents=[u24(p+3*k) for k in range(c)]
names={}
for k,g in enumerate(ids):
    out=[];node=leaves[k]
    while node!=0xffffff:
        t=nodes[node]
        if t!=0xffffff: out.append(d[text+t:d.index(b'\0',text+t)].decode('latin1'))
        node=parents[node]
    names[g]=''.join(reversed(out))
if __name__=='__main__':
    for s in sorted(names.values()):
        if re.search(sys.argv[2],s): print(s)
