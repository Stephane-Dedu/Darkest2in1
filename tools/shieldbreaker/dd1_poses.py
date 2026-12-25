"""Render the owned DD1 Shieldbreaker's attack poses (one held pose per skill) with the production Spine reader.

usage: uv run --with pillow python tools/shieldbreaker/dd1_poses.py <DD1 shieldbreaker root> <private output>
Writes <output>/<anim>.png per animation and poses.png, the reference for each skill's 3D clip.
"""
import struct
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageDraw

ANIMS = ['combat', 'attack_pierce', 'attack_break', 'attack_kiss', 'attack_spear', 'attack_expose', 'attack_single',
         'attack_sway', 'defend']
root, out = Path(sys.argv[1]), Path(sys.argv[2])
out.mkdir(parents=True, exist_ok=True)
audit = Path(__file__).with_name('ModelAudit')
tiles = []
for anim in ANIMS:
    page = Image.open(root / f'shieldbreaker_A/anim/shieldbreaker.sprite.{anim}.png').convert('RGBA')
    (out / f'{anim}.rgba').write_bytes(struct.pack('<II', *page.size) + page.tobytes())
    subprocess.run(['dotnet', 'run', '--project', str(audit), '--', '--reference', str(root), str(out), anim], check=True,
                   stdout=subprocess.DEVNULL)
    raw = (out / ('reference.rgba' if anim == 'combat' else f'{anim}.reference.rgba')).read_bytes()
    w, h = struct.unpack('<II', raw[:8])
    image = Image.frombytes('RGBA', (w, h), raw[8:])
    image.save(out / f'{anim}.png')
    tiles.append((anim, image))
sheet = Image.new('RGB', (5 * 320, 2 * 360), (60, 56, 50))
draw = ImageDraw.Draw(sheet)
for i, (anim, image) in enumerate(tiles):
    image = image.copy(); image.thumbnail((300, 320))
    x, y = i % 5 * 320, i // 5 * 360
    sheet.paste(image, (x + (320 - image.width) // 2, y + 30), image)
    draw.text((x + 8, y + 8), anim, fill='white')
sheet.save(out / 'poses.png')
print('DD1 poses written to', out)
