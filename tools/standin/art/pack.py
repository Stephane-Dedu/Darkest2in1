"""Reads a painted pack: pack.Pack('dd2_coast').read('hall-pier.gltf')"""
import json,struct,glob,os
class Pack:
    def __init__(s,name,root='/home/user/art/packs'):
        s.files=sorted(glob.glob(f'{root}/{name}.[0-9][0-9][0-9]')); s.dir=f'{root}/{name}'
        b=open(s.files[0],'rb').read(16); assert b[:4]==b'DD3V'; ib,s.vb=struct.unpack('<ii',b[8:16])
        f=open(s.files[0],'rb'); f.seek(16); s.index={n:(o,l) for n,o,l in json.loads(f.read(ib))}; s.start=16+ib
    def read(s,n):
        o,l=s.index[n]; o+=s.start; out=b''
        while l>0:
            i,at=divmod(o,s.vb); k=min(l,s.vb-at); f=open(s.files[i],'rb'); f.seek(at); d=f.read(k); assert len(d)==k; out+=d; o+=k; l-=k
        return out
    def json(s,n): return json.loads(s.read(n))
def picture(b):
    """A .dd3t as a PIL picture (first size), RGBA, top row first."""
    import zlib,texture2ddecoder
    from PIL import Image
    w,h=struct.unpack('<ii',b[8:16]); raw=zlib.decompress(b[28:],-15) if b[28:30] not in (b'\x78\x01',b'\x78\x9c',b'\x78\xda') else zlib.decompress(b[28:]); return Image.frombytes('RGBA',(w,h),texture2ddecoder.decode_bc7(raw[:w*h],w,h),'raw','BGRA')
def image_of(g,m): return g['images'][g['textures'][g['materials'][m]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]['uri']
