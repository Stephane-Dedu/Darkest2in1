import struct,re,sys
def chunks(b,o,e,path=''):
    while o+8<=e:
        cid=b[o:o+4]; sz=struct.unpack('<I',b[o+4:o+8])[0]
        if cid in(b'RIFF',b'LIST'):
            p=path+'/'+b[o+8:o+12].decode('latin1').strip()
            yield p,None,o
            if not p.endswith('SND'): yield from chunks(b,o+12,min(e,o+8+sz),p)
        else: yield path,(cid.decode('latin1'),b[o+8:o+8+sz]),o
        o+=8+sz+(sz&1)
def head(f):
    d=open(f,'rb').read(3000000); i=d.find(b'FSB5'); return d[:i] if i>0 else d
