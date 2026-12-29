"""One image from the existing assembled head to test the single-view importer."""
from pathlib import Path
import sys
from places import ART,OUTPUT
sys.path.insert(0,str(ART/'Flesh/source'))
from lineup import readpack, ptr, raster, cv2, Image, np
f,attr,poses,texture=readpack('head')
v=poses[0]
p=np.ascontiguousarray(v*[970,-970,-1]+[512,985,0],'f')
z=np.full((1024,1024),-10,'f')
rgb=np.zeros((1024,1024,3),'f')
raster.draw(1024,1024,ptr(p),len(f),ptr(f),ptr(attr),ptr(z),ptr(rgb))
color=cv2.remap(texture,rgb[:,:,0].copy(),rgb[:,:,1].copy(),cv2.INTER_LINEAR)
OUTPUT.mkdir(parents=True,exist_ok=True)
Image.fromarray(np.dstack([color,(z>-9).astype('uint8')*255])).save(OUTPUT/'Head.png')
