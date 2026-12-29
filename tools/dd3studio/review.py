"""Offline proof of the positions, winding-independent paint and UVs stored in an export."""
from pathlib import Path
import io,sys,json,struct
from places import ART
sys.path.insert(0,str(ART/'SwinePrince-Pilot/source'))
from prince import view,np,Image
def load(path):
    raw=Path(path).read_bytes()
    stop=20+struct.unpack_from('<I',raw,12)[0]
    doc=json.loads(raw[20:stop])
    def blob(i):
        desc=doc['bufferViews'][i]
        j=stop+8+desc.get('byteOffset',0)
        return raw[j:j+desc['byteLength']]
    def arr(i,width):
        a=doc['accessors'][i]
        return np.frombuffer(blob(a['bufferView']),{5126:'<f4',5123:'<u2',5125:'<u4'}[a['componentType']]).reshape(-1,width)
    primitive=doc['meshes'][0]['primitives'][0]
    att=primitive['attributes']
    tex=np.asarray(Image.open(io.BytesIO(blob(doc['images'][0]['bufferView']))).convert('RGB'))
    v=arr(att['POSITION'],3)*[1,1,-1]
    faces=arr(primitive['indices'],3)
    uv=arr(att['TEXCOORD_0'],2)*tex.shape[1::-1]-.5
    colors=arr(att['COLOR_0'],3) if 'COLOR_0' in att else None
    return v,np.vstack([faces,faces[:,::-1]]),np.c_[uv,uv[:,0]*0],tex,colors
def proof(source,angles=(0,35,80),size=360):
    v,f,c,tex,colors=load(source)
    sheet=Image.new('RGB',(size*len(angles),size))
    ctr=(v.max(0)+v.min(0))/2
    for i,angle in enumerate(angles):
        pic=view(v,f,c,span=1.09*np.ptp(v,axis=0).max(),W=size*2,H=size*2,center=ctr,texture=tex,yaw=angle)
        if colors is not None:
            lighting=view(v,f,colors**(1/2.2)*255,span=1.09*np.ptp(v,axis=0).max(),W=size*2,H=size*2,center=ctr,yaw=angle)
            mask=np.asarray(lighting).copy()
            mask[(mask==[54,49,56]).all(2)]=255
            pic=Image.fromarray((np.asarray(pic)*mask.astype(float)/255).astype('uint8'))
        sheet.paste(pic.resize((size,size),Image.Resampling.LANCZOS),(i*size,0))
    return sheet
if __name__=='__main__':
    proof(sys.argv[1]).save(Path(sys.argv[1]).with_suffix('.png'))
