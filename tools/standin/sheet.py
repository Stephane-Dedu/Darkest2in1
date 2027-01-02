"""sheet.py <out.png> <columns> <width of each> <pictures…>: several pictures side by side, made smaller, to look at in one go."""
import sys
from PIL import Image
out, cols, w = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
ims = []
for p in sys.argv[4:]:
    im = Image.open(p).convert('RGB'); ims.append(im.resize((w, round(im.height * w / im.width)), Image.LANCZOS))
h = max(i.height for i in ims); sheet = Image.new('RGB', (cols * w, -(-len(ims) // cols) * h))
for k, im in enumerate(ims): sheet.paste(im, (k % cols * w, k // cols * h))
sheet.save(out)
