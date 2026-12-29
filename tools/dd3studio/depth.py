"""Local CPU TripoSR inference, prepared images, no external requests."""
from pathlib import Path
import os,sys,types
base=Path(os.environ.get("DD3_TRIPO",'D:/DD3-Models/Tripo'))
src=Path(__file__).parent.resolve()
os.environ.update(TRANSFORMERS_OFFLINE='1',HF_HUB_DISABLE_TELEMETRY='1')
os.environ.update(HF_HUB_OFFLINE='1',HF_HOME=str(base/'hf'),OMP_NUM_THREADS='6',MKL_NUM_THREADS='6')
sys.path.insert(0,str(base/'TripoSR'))
import torch,numpy as np,trimesh
from PIL import Image
from skimage.measure import marching_cubes
from omegaconf import OmegaConf
# Already matted inputs. No rembg or compiled GPU extension needed.
sys.modules['rembg']=types.ModuleType('rembg')
sys.modules['torchmcubes']=types.ModuleType('torchmcubes')
def extract(field,level):
 verts,faces,_,_=marching_cubes(field.numpy(),level=level,allow_degenerate=False)
 return torch.from_numpy(verts[:,::-1].copy()),torch.from_numpy(faces[:,::-1].copy().astype('int64'))
sys.modules['torchmcubes'].marching_cubes=extract
from tsr.system import TSR
import tsr.models.tokenizers.image as tokenizer
def config(repo_id,filename):
 assert (repo_id,filename)==('facebook/dino-vitb16','config.json')
 return str(base/'model/config.json')
tokenizer.hf_hub_download=config
cfg=OmegaConf.load(base/'model/config.yaml');OmegaConf.resolve(cfg)
torch.set_num_threads(6)
print('loading',torch.__version__)
with torch.device('meta'):
 model=TSR(cfg)
model.load_state_dict(torch.load(base/'model/model.ckpt',map_location='cpu',mmap=True,weights_only=True),assign=True)
for mod in model.modules():
 for k in ('image_mean','image_std'):
  if k in mod._buffers:
   val=[.485,.456,.406] if k=='image_mean' else [.229,.224,.225]
   setattr(mod,k,torch.tensor(val).reshape(1,1,3,1,1))
model.eval();model.renderer.set_chunk_size(8192)
@torch.inference_mode()
def predict(picture):
    """TripoSR camera projects along the first coordinate, Y right, Z up."""
    code=model([picture],device="cpu")
    mesh=model.extract_mesh(code,has_vertex_color=False,resolution=112)[0]
    if not len(mesh.faces):
        raise ValueError("No solid was inferred. Try the quick mode.")
    mesh=max(mesh.split(only_watertight=False),key=lambda obj:len(obj.faces))
    return np.asarray(mesh.vertices)[:,[1,2,0]]*[1,-1,1]

if __name__=="__main__":
    np.save(sys.argv[2],predict(Image.open(sys.argv[1]).convert("RGB")))
