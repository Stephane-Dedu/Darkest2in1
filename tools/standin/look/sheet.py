"""sheet.py out.jpg cols width pic pic ... : pictures side by side, names left to right"""
import sys
from PIL import Image
out,cols,w=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); P=sys.argv[4:]; ims=[]
for p in P:
    crop=None
    if '@' in p: p,crop=p.split('@'); crop=tuple(int(v) for v in crop.split(','))
    if '/' not in p: p='/home/user/look/sim/'+p+'.png'
    im=Image.open(p).convert('RGB')
    if crop: im=im.crop(crop)
    ims.append(im.resize((w,round(im.size[1]*w/im.size[0])),Image.LANCZOS))
rows=[ims[i:i+cols] for i in range(0,len(ims),cols)]; H=sum(max(i.size[1] for i in r)+4 for r in rows); c=Image.new('RGB',(cols*(w+4),H)); y=0
for r in rows:
    for k,i in enumerate(r): c.paste(i,(k*(w+4),y))
    y+=max(i.size[1] for i in r)+4
c.save(out,quality=88); print(c.size)
