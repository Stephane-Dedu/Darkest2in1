import sys
from PIL import Image
out,scale=sys.argv[1],float(sys.argv[2]); ims=[]
for p in sys.argv[3:]:
    im=Image.open(p).convert('RGBA'); bg=Image.new('RGBA',im.size,(38,34,34,255)); bg.alpha_composite(im); ims.append(bg.convert('RGB').resize((int(im.width*scale),int(im.height*scale))))
w=sum(i.width+8 for i in ims); h=max(i.height for i in ims); s=Image.new('RGB',(w,h),(90,0,90)); x=0
for i in ims: s.paste(i,(x,0)); x+=i.width+8
s.save(out,quality=88); print(s.size)
