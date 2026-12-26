# FSB5 sample headers: name -> seconds
import struct,sys
def samples(path):
    d=open(path,'rb').read(); out=[]; at=0
    while True:
        at=d.find(b'FSB5',at)
        if at<0: break
        ver,num,hs,ns,ds,mode=struct.unpack('<6I',d[at+4:at+28]); base=at+(60 if ver==1 else 64)
        if num==0 or num>20000: at+=4; continue
        p=base; rows=[]
        rates={0:4000,1:8000,2:11000,3:11025,4:16000,5:22050,6:24000,7:32000,8:44100,9:48000,10:96000}
        for i in range(num):
            v=struct.unpack('<Q',d[p:p+8])[0]; p+=8
            nxt=v&1; rate=rates.get((v>>1)&15,44100); ch=((v>>5)&1)+1; n=(v>>34)&0x3fffffff
            while nxt:
                w=struct.unpack('<I',d[p:p+4])[0]; p+=4; nxt=w&1; size=(w>>1)&0xffffff; typ=(w>>25)&0x7f
                if typ==1: ch=d[p]
                if typ==2: rate=struct.unpack('<I',d[p:p+4])[0]
                p+=size
            rows.append((n/rate,ch))
        nt=base+hs; offs=struct.unpack('<%dI'%num,d[nt:nt+4*num])
        for i,o in enumerate(offs):
            e=d.index(b'\0',nt+o); out.append((d[nt+o:e].decode('latin1'),)+rows[i])
        at=base+hs+ns+ds
    return out
for f in sys.argv[2:]:
    for n,s,c in samples(f):
        if sys.argv[1] in n: print(f'{n} {s:.2f}s {c}ch')
