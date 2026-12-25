"""Move native DD2 hero surfaces onto the Hellion rig and pack their paint into one texture page.

usage: kitbash.py <parts dir> <out dir> [piece,...]
Writes <out>/kitbash.json (pieces in Hellion mesh space with Hellion bone weights, UVs on the right page of the
4096x2048 atlas) and <out>/kitbash_base.png, kitbash_ink.png (the 2048x2048 right page).
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import kitbash_pick as pick
from kitbash_spec import PIECES, PAGE, PACK_HEIGHT, SWATCHES

LIMBS = [[f'{s}_Leg_{n}SHJnt' for n in ('Hip', 'Knee', 'Ankle', 'Ball', 'Toe')] for s in 'lr'] + \
        [[f'{s}_Arm_{n}SHJnt' for n in ('Shoulder', 'Elbow', 'Wrist')] for s in 'lr']


class Rig:
    def __init__(self, d):
        self.names = [b.replace('MAA_', '') for b in d['bones']]
        self.index = {n: i for i, n in enumerate(self.names)}
        for alias, real in (('Neck_01_01SHJnt', 'Neck_01SHJnt'),):
            if alias not in self.index and real in self.index:
                self.index[alias] = self.index[real]
        self.parents = d.get('parents') or [-1] * len(self.names)
        self.rest = [np.linalg.inv(np.array(m, dtype=np.float64).reshape(4, 4)) for m in d['bindposes']]

    def has(self, n):
        return n in self.index

    def pos(self, n):
        return self.rest[self.index[n]][:3, 3]

    def rot(self, n):
        r = self.rest[self.index[n]][:3, :3]
        return r / np.linalg.norm(r, axis=0)


def segment(rig, name):
    """(start, end) of the limb segment that bone `name` drives, or None."""
    for chain in LIMBS:
        if name in chain:
            k = chain.index(name)
            nxt = next((c for c in chain[k + 1:] if rig.has(c)), None)
            if nxt:
                return rig.pos(name), rig.pos(nxt)
    return None


def map_limb(src, tgt, name, p, radial):
    """Position on the source limb segment -> same fraction and bone-frame offset on the target's."""
    a, b = segment(src, name); a2, b2 = segment(tgt, name)
    axis = b - a; length = np.linalg.norm(axis); axis /= length
    t = np.dot(p - a, axis) / length
    perp = (p - a) - t * length * axis
    # Turn the offset with the relative rest rotation of the bone, then onto the target's segment exactly.
    rel = tgt.rot(name) @ src.rot(name).T
    perp2 = rel @ perp
    axis2 = (b2 - a2) / np.linalg.norm(b2 - a2)
    perp2 -= np.dot(perp2, axis2) * axis2
    return a2 + t * (b2 - a2) + perp2 * radial


def chain_end(rig, name):
    """A limb bone with no child joint in this rig (wrist, ball, toe)."""
    return any(name in c for c in LIMBS) and rig.has(name) and segment(rig, name) is None


def map_end(src, tgt, name, p, radial):
    rel = tgt.rot(name) @ src.rot(name).T
    return tgt.pos(name) + rel @ (p - src.pos(name)) * radial


def landmarks(rig):
    """Anatomical heights (knee, hip, shoulder, neck, head) with half-widths and spine depth."""
    hip = (rig.pos('l_Leg_HipSHJnt') + rig.pos('r_Leg_HipSHJnt')) / 2
    knee = (rig.pos('l_Leg_KneeSHJnt') + rig.pos('r_Leg_KneeSHJnt')) / 2
    sh = (rig.pos('l_Arm_ShoulderSHJnt') + rig.pos('r_Arm_ShoulderSHJnt')) / 2
    ys = [knee[1], hip[1], sh[1], rig.pos('Neck_01_01SHJnt')[1], rig.pos('Head_TopSHJnt')[1]]
    widths = [abs(rig.pos('l_Leg_KneeSHJnt')[0]), abs(rig.pos('l_Leg_HipSHJnt')[0]), abs(rig.pos('l_Arm_ShoulderSHJnt')[0]),
              abs(rig.pos('l_Arm_ShoulderSHJnt')[0]) * .5, abs(rig.pos('l_Arm_ShoulderSHJnt')[0]) * .5]
    zs = [knee[2], hip[2], sh[2], rig.pos('Neck_01_01SHJnt')[2], rig.pos('Head_TopSHJnt')[2]]
    return ys, widths, zs


def map_torso(src, tgt, p, lateral, depth):
    """Height between matching landmarks; width by the hip/shoulder spans; depth about the spine."""
    ys, ws, zs = landmarks(src); yt, wt, zt_ = landmarks(tgt)
    if p[1] < ys[0]:
        y2 = yt[0] + (p[1] - ys[0]) * (yt[1] - yt[0]) / (ys[1] - ys[0])
    elif p[1] > ys[-1]:
        y2 = yt[-1] + (p[1] - ys[-1]) * (yt[-1] - yt[-2]) / (ys[-1] - ys[-2])
    else:
        y2 = np.interp(p[1], ys, yt)
    sx = np.interp(p[1], ys, ws); tx = np.interp(y2, yt, wt)
    zs0 = np.interp(p[1], ys, zs); zt0 = np.interp(y2, yt, zt_)
    return np.array([p[0] * tx / sx * lateral, y2, zt0 + (p[2] - zs0) * depth])


def target_bone(src, tgt, name):
    """The Hellion bone for a source bone: same name, else its nearest named ancestor."""
    n = name
    while n is not None:
        if tgt.has(n):
            return n
        if n == 'Spine_TopSHJnt':
            return 'Spine_02SHJnt'
        k = src.parents[src.index[n]]
        n = src.names[k] if k >= 0 else None
    return 'ROOTSHJnt'


def recolour(rgb, spec):
    """Shift painted cloth to a new hue, keeping its value variation.

    spec: hue (degrees); sat_abs (target mean saturation) or sat (scale); gain and lift on value.
    """
    if not spec:
        return rgb
    mx = rgb.max(-1); mn = rgb.min(-1)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    if 'sat_abs' in spec:
        sat = spec['sat_abs'] + (sat - sat.mean()) * .5
    sat = np.clip(sat * spec.get('sat', 1) + spec.get('sat_add', 0), 0, 1)
    val = np.clip(mx * spec.get('gain', 1) + spec.get('lift', 0), 0, 1)
    h = spec['hue'] / 60.0; i = int(h) % 6; f = h - int(h)
    p_ = val * (1 - sat); q = val * (1 - sat * f); t = val * (1 - sat * (1 - f))
    r, g, b = [(val, t, p_), (q, val, p_), (p_, val, t), (p_, q, val), (t, p_, val), (val, p_, q)][i]
    return np.stack([r, g, b], -1)


def build(parts, out, only=None):
    hel = json.loads((parts / 'msh_hellion.json').read_text()); tgt = Rig(hel)
    pieces = []; crops = []
    for name, spec in PIECES.items():
        if only and name not in only:
            continue
        d, tris = pick.select(parts, spec['source'], spec['rule'])
        if spec.get('grow'):
            _, mask = pick.select(parts, spec['source'], spec.get('grow_rule', 'True'))
            tris = pick.grow(d, tris, tris, set(mask), spec['grow'])
        src = Rig(json.loads((parts / f"{spec['src_rig']}.json").read_text())) if spec.get('src_rig') else (Rig(d) if 'bindposes' in d else None)
        t = np.asarray(d['triangles']).reshape(-1, 3)[tris]
        used = sorted(set(t.ravel().tolist())); remap = {o: i for i, o in enumerate(used)}
        V = np.asarray(d['vertices'], dtype=np.float64)[used]
        N = np.asarray(d['normals'], dtype=np.float64)[used]
        T = np.asarray(d['tangents'], dtype=np.float64)[used] if d.get('tangents') else np.c_[N, np.ones(len(N))]
        C = np.asarray(d['colors'], dtype=np.float64)[used] if d.get('colors') else np.tile([1, 0, 0, 1.], (len(used), 1))
        UV = np.asarray(d['uv'], dtype=np.float64)[used, :2]
        mode = spec['mode']; out_v = np.zeros_like(V); out_w = []
        for k, i in enumerate(used):
            p = V[k]
            if mode in ('rigid', 'raw'):
                bone = spec['bone']; s = np.asarray(spec.get('scale', 1.0)) * np.ones(3)
                q = p.copy()
                if mode == 'rigid':
                    pivot_s = src.pos(spec.get('src_bone', bone)) if src else np.zeros(3)
                    q = q - pivot_s
                    if spec.get('mirror_x'):
                        q[0] = -q[0]
                    q = tgt.pos(bone) + q * s
                out_v[k] = q + np.asarray(spec.get('offset', (0, 0, 0)))
                out_w.append([(tgt.index[bone], 1.0)])
                continue
            ws = [(src.names[b], w) for b, w in zip(d['indices'][i], d['weights'][i]) if w > 1e-5]
            total = sum(w for _, w in ws); ws = [(b, w / total) for b, w in ws]
            pos = np.zeros(3); weights = {}
            for b, w in ws:
                tb = target_bone(src, tgt, b)
                weights[tgt.index[tb]] = weights.get(tgt.index[tb], 0) + w
                limb = b if segment(src, b) is not None and segment(tgt, b) is not None else (tb if segment(src, tb) is not None and segment(tgt, tb) is not None else None)
                if mode == 'limb' and limb:
                    pos += w * map_limb(src, tgt, limb, p, spec.get('radial', 1.0))
                elif mode == 'limb' and (chain_end(src, tb) and tgt.has(tb)):
                    pos += w * map_end(src, tgt, tb, p, spec.get('radial', 1.0))
                else:
                    pos += w * map_torso(src, tgt, p, spec.get('lateral', 1.0), spec.get('depth', 1.0))
            out_v[k] = pos + np.asarray(spec.get('offset', (0, 0, 0)))
            out_w.append(sorted(weights.items(), key=lambda x: -x[1])[:4])
        faces = [[remap[i] for i in tri] for tri in t]
        if spec.get('drop'):
            # Fitted to a different face or body, a piece can cut into the Hellion: drop the triangles whose
            # fitted centroid (x, y, z in Hellion space) matches the rule.
            rule = compile(spec['drop'], '<drop>', 'eval')
            faces = [f for f in faces if not eval(rule, {'abs': abs}, dict(zip('xyz', out_v[f].mean(0))))]
        if spec.get('mirror_x'):
            faces = [f[::-1] for f in faces]; N[:, 0] *= -1; T[:, 0] *= -1
        # Paint: one crop per UV island (vertex-connected triangles), packed separately.
        parent = list(range(len(used)))
        def find(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]; i = parent[i]
            return i
        for f in faces:
            for q in f[1:]:
                parent[find(q)] = find(f[0])
        islands = {}
        for k in range(len(used)):
            islands.setdefault(find(k), []).append(k)
        for members in islands.values():
            lo = UV[members].min(0) - .003; hi = UV[members].max(0) + .003
            crops.append(dict(name=name, piece=len(pieces), members=members, source=d, uv_lo=lo, uv_hi=hi,
                              recolour=spec.get('recolour'), scale=spec.get('texel', 1.0)))
        pieces.append(dict(name=name, vertices=out_v.tolist(), normals=N.tolist(), tangents=T.tolist(), colors=C.tolist(),
                           uv_src=UV.tolist(), faces=faces, weights=[[(int(b), float(w)) for b, w in ws] for ws in out_w]))
        print(f'{name}: {len(used)} vertices, {len(faces)} triangles from {spec["source"]}')
    swatches = {}
    for name, sw in SWATCHES.items():
        d = json.loads((parts / f"{sw['source']}.json").read_text())
        crops.append(dict(name=name, piece=None, swatch=name, source=d, uv_lo=np.asarray(sw['uv'][:2]), uv_hi=np.asarray(sw['uv'][2:]),
                          recolour=sw.get('recolour'), scale=sw.get('texel', 1.0)))
    pack(parts, out, pieces, crops, swatches)
    (out / 'kitbash.json').write_text(json.dumps(dict(pieces=pieces, bones=tgt.names, swatches=swatches)), encoding='utf-8')


_IMAGES = {}


def images(parts, d, w, h):
    key = d['textures']['col']
    if key not in _IMAGES:
        _IMAGES[key] = (Image.open(parts / d['textures']['col']).convert('RGB'),
                        Image.open(parts / d['textures']['ink']).convert('RGB').resize((w, h), Image.Resampling.LANCZOS))
    return _IMAGES[key]


def pack(parts, out, pieces, crops, swatches):
    """Shelf-pack the crops into the 2048x2048 right page; rewrite piece UVs to atlas coordinates."""
    base = np.zeros((PAGE, PAGE, 3), dtype=np.float32); ink = np.ones((PAGE, PAGE, 3), dtype=np.float32)
    rects = []
    for c in crops:
        img = Image.open(parts / c['source']['textures']['col']).convert('RGB')
        w, h = img.size
        x0, x1 = int(c['uv_lo'][0] * w), int(np.ceil(c['uv_hi'][0] * w))
        y0, y1 = int((1 - c['uv_hi'][1]) * h), int(np.ceil((1 - c['uv_lo'][1]) * h))
        x0, y0 = max(0, x0), max(0, y0); x1, y1 = min(w, x1), min(h, y1)
        rects.append((x0, y0, x1, y1, w, h))
    sizes = [((r[2] - r[0]) * c['scale'], (r[3] - r[1]) * c['scale']) for r, c in zip(rects, crops)]
    for piece in pieces:
        piece['uv'] = [[0, 0]] * len(piece['uv_src'])
    order = sorted(range(len(crops)), key=lambda i: -sizes[i][1])
    crops = [crops[i] for i in order]; rects = [rects[i] for i in order]; sizes = [sizes[i] for i in order]
    scale = min(1.0, np.sqrt(PAGE * PACK_HEIGHT * .85 / sum(a * b for a, b in sizes)))
    while True:
        placed = []; x = y = shelf = 0; ok = True
        for (sw, sh) in sizes:
            pw, ph = int(sw * scale) + 4, int(sh * scale) + 4
            if x + pw > PAGE:
                x = 0; y += shelf; shelf = 0
            if y + ph > PACK_HEIGHT or pw > PAGE:
                ok = False; break
            placed.append((x, y, pw, ph)); x += pw; shelf = max(shelf, ph)
        if ok:
            break
        scale *= .97
    for c, r, (px, py, pw, ph) in zip(crops, rects, placed):
        x0, y0, x1, y1, w, h = r
        col, ik = images(parts, c['source'], w, h)
        cc = np.asarray(col.crop((x0, y0, x1, y1)).resize((pw - 4, ph - 4), Image.Resampling.LANCZOS), dtype=np.float32) / 255
        ci = np.asarray(ik.crop((x0, y0, x1, y1)).resize((pw - 4, ph - 4), Image.Resampling.LANCZOS), dtype=np.float32) / 255
        rc = c['recolour'] or {}
        if rc.get('fill_dark'):
            # Paint that sat under another garment is near black: fill it from the crop's lit cloth.
            val = cc.max(-1); lit = val > rc['fill_dark']
            if lit.any():
                mean = cc[lit].mean(0)
                k = np.clip((rc['fill_dark'] - val) / rc['fill_dark'], 0, 1)[..., None]
                cc = cc * (1 - k) + mean * k * (.75 + .25 * np.random.default_rng(0).random(cc.shape[:2]))[..., None]
        cc = recolour(cc, c['recolour'])
        if rc.get('ink_soft'):
            ci = 1 - (1 - ci) * (1 - rc['ink_soft'])
        # Pad by repeating the border so mip/bilinear sampling never reaches a neighbour.
        cc = np.pad(cc, ((2, 2), (2, 2), (0, 0)), mode='edge'); ci = np.pad(ci, ((2, 2), (2, 2), (0, 0)), mode='edge')
        base[py:py + ph, px:px + pw] = cc; ink[py:py + ph, px:px + pw] = ci
        if c['piece'] is None:
            # A paint swatch for authored parts: its atlas rectangle (u0, v0, u1, v1) inside the padding.
            swatches[c['swatch']] = [(2048 + px + 3) / 4096, 1 - (py + ph - 3) / PAGE, (2048 + px + pw - 3) / 4096, 1 - (py + 3) / PAGE]
            continue
        piece = pieces[c['piece']]
        uv = np.asarray(piece['uv_src'])
        for k in c['members']:
            fx = (uv[k, 0] * w - x0) / (x1 - x0); fy = ((1 - uv[k, 1]) * h - y0) / (y1 - y0)
            X = px + 2 + fx * (pw - 4); Y = py + 2 + fy * (ph - 4)
            piece['uv'][k] = [(2048 + X) / 4096, 1 - Y / PAGE]
    for piece in pieces:
        piece.pop('uv_src')
    print(f'packed {len(crops)} islands at texel scale {scale:.2f}')
    Image.fromarray(np.uint8(np.clip(base, 0, 1) * 255)).save(out / 'kitbash_base.png')
    Image.fromarray(np.uint8(np.clip(ink, 0, 1) * 255)).save(out / 'kitbash_ink.png')


if __name__ == '__main__':
    o = Path(sys.argv[2]); o.mkdir(parents=True, exist_ok=True)
    build(Path(sys.argv[1]), o, sys.argv[3].split(',') if len(sys.argv) > 3 else None)
