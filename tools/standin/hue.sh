cd /home/user/sim; for n in "$@"; do venv/bin/python - $n <<'P'
from PIL import Image
import numpy as np,sys
im=Image.open(f'/home/user/look/sim/{sys.argv[1]}.png').convert('RGB'); w,h=im.size[0]//3,im.size[1]//4
print(sys.argv[1])
for i in range(12):
    c=np.asarray(im.crop(((i%3)*w+195,(i//3)*h+115,(i%3)*w+250,(i//3)*h+225))).astype(float)
    print(i+1,c.mean((0,1)).round(1), end='  ')
    if i%3==2: print()
P
done
