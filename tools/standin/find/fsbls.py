import sys,struct,re
FREQ={1:8000,2:11000,3:11025,4:16000,5:22050,6:24000,7:32000,8:44100,9:48000,10:96000}
def ls(path):
    d=open(path,'rb').read(); pos=0; out=[]
    while True:
        at=d.find(b'FSB5',pos)
        if at<0: break
        ver,num,sh,nt,ds,mode=struct.unpack('<6I',d[at+4:at+28])
        p=at+60; S=[]
        for i in range(num):
            v=struct.unpack('<Q',d[p:p+8])[0]; p+=8
            more=v&1; f=(v>>1)&15; ch=((v>>5)&3); off=((v>>7)&0x7ffffff)*32; n=(v>>34)&0x3fffffff
            chans={0:1,1:2,2:6,3:8}[ch]; rate=FREQ.get(f,0); loop=None
            while more:
                x=struct.unpack('<I',d[p:p+4])[0]; p+=4
                more=x&1; size=(x>>1)&0xffffff; t=(x>>25)&0x7f
                if t==1: chans=d[p]
                if t==2: rate=struct.unpack('<I',d[p:p+4])[0]
                if t==3: loop=struct.unpack('<II',d[p:p+8])
                p+=size
            S.append((off,n,chans,rate,loop))
        t0=at+60+sh
        for i,s in enumerate(S):
            o=struct.unpack('<I',d[t0+4*i:t0+4*i+4])[0]; e=d.index(b'\0',t0+o)
            size=(S[i+1][0] if i+1<num else ds)-s[0]
            out.append((d[t0+o:e].decode('latin1'),s[1]/max(1,s[3]),s[2],s[3],s[4],size,mode))
        pos=at+60+sh+nt+ds
    return out
if __name__=='__main__':
    r=re.compile(sys.argv[2]) if len(sys.argv)>2 else None
    for n,l,c,f,lo,sz,m in ls(sys.argv[1]):
        if r is None or r.search(n): print(f"{n}  {l:.1f}s {c}ch {f} {'loop' if lo else ''} {sz//1024}K m{m}")
