"""Check the private exported mesh for visible panels, face clearance and leg width."""
import json
import sys
from pathlib import Path
import numpy as np
from PIL import Image

folder = Path(sys.argv[1])
model = json.loads((folder / 'shieldbreaker.json').read_text())
donor = json.loads((folder / 'donor.json').read_text())
points = np.array(model['vertices'])
normals = np.array(model['normals'])
parts = {p['name']: p for p in model['parts']}
failures = []

def vertices(name):
    p = parts[name]
    return points[p['start']:p['start'] + p['count']]

for name in ('yellow_mask', 'helmet_painted', 'waist_sash_painted', 'steel_belt_painted', 'left_knee_plate'):
    p = parts[name]
    z = normals[p['start']:p['start'] + p['count'], 2].mean()
    print(f'{name}: front normal Z {z:.3f}')
    if z < .2:
        failures.append(f'{name} faces inward and is culled from the front')

# Only the native face UV island, excluding the donor's hair/forehead fringe.
face = [v for v, uv in zip(donor['vertices'], donor['uv'])
        if abs(v[0]) < 6 and 166 < v[1] < 170 and v[2] > 12 and uv[0] < .16 and uv[1] > .92]
occluders = np.concatenate([vertices(n).reshape(-1, 3, 3)
                           for n in ('helmet_core', 'helmet_painted', 'turban_back', 'yellow_mask')])
visible = 0
for sample in face:
    q = np.array(sample, dtype=float)
    if model.get('spearSide', 'right') == 'left':
        q[0] *= -1
    covered = False
    for a, b, c in occluders:
        matrix = np.array([b[:2] - a[:2], c[:2] - a[:2]]).T
        if abs(np.linalg.det(matrix)) < 1e-8:
            continue
        u, v = np.linalg.solve(matrix, q[:2] - a[:2])
        if u >= 0 and v >= 0 and u + v <= 1:
            z = a[2] + u * (b[2] - a[2]) + v * (c[2] - a[2])
            if z > q[2] + .1:
                covered = True
                break
    visible += not covered
print(f'Upper face unobstructed: {visible}/{len(face)}')
if not face or visible < len(face) * .65:
    failures.append('Helmet or veil hides the upper face')

from native_body import select
categories = select(donor)
native_width = max(abs(donor['vertices'][i][0]) for i, k in categories.items() if k == 'pants')
ratio = abs(vertices('native_pants')[:, 0]).max() / native_width
print(f'Trouser width relative to donor: {ratio:.3f}')
if ratio > 1.12:
    failures.append('Trousers exceed the fitted silhouette')

# Transparent space around a DD1 sprite is not black cloth on a 3D surface.
tile = Image.open(folder / 'reference/chest.png').convert('RGBA').resize((512, 512))
alpha = np.array(tile)[:, :, 3]
ink = np.array(Image.open(folder / 'shieldbreaker_ink.png').convert('RGB'))
samples = []
for y in range(16, 512, 32):
    for x in range(16, 512, 32):
        if alpha[y, x] > 5:
            continue
        u, v = x / 511, 1 - y / 511
        atlas_x = int((.5 + (.01 + .98 * u) / 8) * 4096)
        atlas_y = int((1 - (1 + .01 + .98 * v) / 4) * 2048)
        samples.append(ink[atlas_y, atlas_x].mean())
print(f'Chest background ink mean: {np.mean(samples):.1f}/255')
if samples and np.mean(samples) < 245:
    failures.append('Transparent chest paint projects black ink onto the costume')

auxiliary = 0
for name in ('native_skin', 'native_hand'):
    p = parts[name]
    for i in range(p['start'], p['start'] + p['count']):
        for b, weight in zip(model['indices'][i], model['weights'][i]):
            if weight > .00001 and any(s in model['bones'][b] for s in ('_Shoulder_Twist', '_Arm_Lower_Curve')):
                auxiliary += 1
print(f'Donor arm-helper influences in remodeled anatomy: {auxiliary}')
if auxiliary:
    failures.append('Donor helper animation can deform the independently posed arms')

if failures:
    raise SystemExit('\n'.join(failures))
print('Anatomy/rendering checks pass')
