"""Shieldbreaker v2: the Hellion's anatomy dressed in native DD2 costume pieces, plus authored parts.

Executed in model_blender.py's authoring context when SB_DESIGN=design_v2.py. kitbash.py has already written
kitbash.json (costume pieces moved onto the Hellion rig, with UVs on the right atlas page) and the atlas
shieldbreaker_base.png / shieldbreaker_ink.png into the output folder. Authored parts (shield, mask, cap, ties,
waistband) are painted from DD2 swatches packed on that page, or from DD1's shield paint in its reserved band.
"""
import bmesh
import numpy as np

KB = json.loads((OUT / 'kitbash.json').read_text(encoding='utf-8'))
SW = KB['swatches']
SHIELD_TILE = (2048, 1536, 512)  # atlas pixels: x, y (from the top), size


def set_uv(o, uv):
    layer = o.data.uv_layers.active
    for loop in o.data.loops:
        layer.data[loop.index].uv = uv[loop.vertex_index]
    return o


def swatch(o, name, st):
    u0, v0, u1, v1 = SW[name]
    clamp = lambda x: min(1, max(0, x))
    return set_uv(o, [(u0 + (u1 - u0) * clamp(s), v0 + (v1 - v0) * clamp(t)) for s, t in st])


def authored(name, verts, faces, group, paint, st=None):
    """A rigid authored surface painted from a swatch; (s, t) defaults to a planar front projection."""
    verts = [Vector(v) for v in verts]
    o = part(name, verts, faces, [group] * len(verts), uv=[(0, 0)] * len(verts))
    if st is None:
        lo = Vector([min(v[k] for v in verts) for k in range(3)]); hi = Vector([max(v[k] for v in verts) for k in range(3)])
        st = [((v.x - lo.x) / max(.01, hi.x - lo.x), (v.y - lo.y) / max(.01, hi.y - lo.y)) for v in verts]
    for p in o.data.polygons: p.use_smooth = True
    return swatch(o, paint, st)


def orient(o, outward):
    """Flip faces whose winding points against outward(face centre) -> direction."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    flip = [f for f in bm.faces if f.normal.dot(outward(f.calc_center_median())) < 0]
    if flip: bmesh.ops.reverse_faces(bm, faces=flip)
    bm.to_mesh(o.data); bm.free(); o.data.update()
    return o


def double_sided(o):
    """Thin cloth: add a reversed copy of every face so both sides draw under back-face culling."""
    m = o.data; n = len(m.vertices); name = o.name
    verts = [v.co.copy() for v in m.vertices]; uv = [None] * n
    for loop in m.loops: uv[loop.vertex_index] = tuple(m.uv_layers.active.data[loop.index].uv)
    faces = [tuple(p.vertices) for p in m.polygons]
    groups = [[(g.group, g.weight) for g in v.groups] for v in m.vertices]
    PARTS.remove(o); bpy.data.objects.remove(o)
    o = part(name, verts + verts, faces + [tuple(i + n for i in reversed(f)) for f in faces], groups + groups, uv=[(0, 0)] * (2 * n))
    for p in o.data.polygons: p.use_smooth = True
    return set_uv(o, uv + uv)


def dome_mesh(c, r, depth, sides=10, rings=3):
    """A small rivet head facing +Z."""
    verts, faces, st = [c + Vector((0, 0, depth))], [], [(.5, .5)]
    for j in range(1, rings + 1):
        a = j / rings * math.pi / 2
        for k in range(sides):
            b = k * 2 * math.pi / sides
            verts.append(c + Vector((math.cos(b) * r * math.sin(a), math.sin(b) * r * math.sin(a), depth * math.cos(a))))
            st.append((.5 + .5 * math.cos(b) * j / rings, .5 + .5 * math.sin(b) * j / rings))
            i = 1 + (j - 1) * sides + k; n = 1 + (j - 1) * sides + (k + 1) % sides
            faces.append((0, i, n) if j == 1 else (i - sides, i, n, n - sides))
    return verts, faces, st


def ring_mesh(points, radii, sides, closed=False):
    """Loft rings (centre, (rx, rz)) stacked along Y; returns verts, faces and per-vertex (s, t)."""
    verts, faces, st = [], [], []
    for j, (c, r) in enumerate(zip(points, radii)):
        rx, rz = r if isinstance(r, tuple) else (r, r)
        for k in range(sides + 1):
            a = k * 2 * math.pi / sides
            verts.append(Vector(c) + Vector((math.cos(a) * rx, 0, math.sin(a) * rz)))
            st.append((k / sides, j / max(1, len(points) - 1)))
            if j and k:
                b = j * (sides + 1) + k
                faces.append((b - sides - 2, b - 1, b, b - sides - 1))
    return verts, faces, st


# 1. Native anatomy: skin, both hands. Hair, jewellery, skirt and leather legs are dropped.
namespace = {'__name__': 'native_body'}
exec(Path(__file__).with_name('native_body.py').read_text(), namespace)
categories = namespace['select'](D)
for ids in namespace['surfaces'](D):
    info = namespace['describe'](D, ids)
    if info['bone'].startswith(('l_Finger', 'l_Thumb', 'l_Arm_Wrist')):
        for i in ids: categories[i] = 'hand'


def anatomy_weights(i):
    merged = {}
    for b, w in zip(D['indices'][i], D['weights'][i]):
        if w <= .00001: continue
        name = BONES[b]
        # The arm clips drive the main joints; donor twist/curve helpers would fight the new grip.
        if '_Shoulder_Twist' in name: b = bone(name[0] + '_Arm_ShoulderSHJnt')
        if '_Arm_Lower_Curve' in name: b = bone(name[0] + '_Arm_ElbowSHJnt')
        merged[b] = merged.get(b, 0) + w
    return list(merged.items())


for kind in ('skin', 'hand'):
    ids = [i for i in range(len(D['vertices'])) if categories.get(i) == kind]
    remap = {old: new for new, old in enumerate(ids)}
    points = [Vector(D['vertices'][i]) for i in ids]
    if kind == 'hand':
        # Close the fingers around the spear shaft and the shield's strap.
        for p in points:
            if p.z > 31:
                curl = min(math.pi, (p.z - 31) / 10 * math.pi)
                p.z = 31 + 3 * math.sin(curl); p.y += 2.8 * (1 - math.cos(curl))
    faces = [tuple(remap[i] for i in D['triangles'][j:j + 3]) for j in range(0, len(D['triangles']), 3)
             if all(i in remap for i in D['triangles'][j:j + 3])]
    o = part('native_' + kind, points, faces, [anatomy_weights(i) for i in ids], uv=[D['uv'][i] for i in ids],
             normals=None if kind == 'hand' else [D['normals'][i] for i in ids],
             tangents=None if kind == 'hand' else [D['tangents'][i] for i in ids], colors=[D['colors'][i] for i in ids])
    if kind == 'hand':
        for p in o.data.polygons: p.use_smooth = True
SKIN = next(o for o in PARTS if o.name == 'native_skin')

# 2. Native DD2 costume pieces (kitbash.py), with their own normals, outline tangents and vertex colours.
SPEAR = None
for piece in KB['pieces']:
    if piece['name'] == 'spear':
        SPEAR = piece; continue
    o = part(piece['name'], piece['vertices'], [tuple(f) for f in piece['faces']],
             [[(int(b), float(w)) for b, w in ws] for ws in piece['weights']], uv=[(0, 0)] * len(piece['vertices']),
             normals=piece['normals'], tangents=piece['tangents'], colors=piece['colors'])
    set_uv(o, [tuple(u) for u in piece['uv']])

# 3. The spear: the Jester's DD2 spear, blade up, gripped in the right hand about 80 units from its butt.
grip = POS['r_Arm_WristSHJnt'] + Vector((1, -5, 8))
z0 = min(v[2] for v in SPEAR['vertices'])
z1 = max(v[2] for v in SPEAR['vertices'])
keep = [i for i, v in enumerate(SPEAR['vertices']) if v[2] < z1 - 24]
remap = {old: new for new, old in enumerate(keep)}
# The Jester's shaft is longer than she is tall: shorten it to her height, gripped 55 units above the butt.
SHAFT = .76
verts = [grip + Vector((SPEAR['vertices'][i][0], (SPEAR['vertices'][i][2] - z0) * SHAFT - 55, -SPEAR['vertices'][i][1])) for i in keep]
faces = [tuple(remap[i] for i in f) for f in SPEAR['faces'] if all(i in remap for i in f)]
o = part('spear_native', verts, faces, [rigid('r_Arm_WristSHJnt')] * len(verts), uv=[(0, 0)] * len(verts),
         normals=[(SPEAR['normals'][i][0], SPEAR['normals'][i][2], -SPEAR['normals'][i][1]) for i in keep])
set_uv(o, [tuple(SPEAR['uv'][i]) for i in keep])
# DD1's blade: a long leaf with a raised ridge and two backward barbs at its base (diamond section).
base = grip + Vector((0, (z1 - 24 - z0) * SHAFT - 55 - 2, 0))
outline = [(0, 0), (1.8, 2), (3.6, 6), (5.4, 13), (5.0, 20), (3.6, 27), (1.8, 33), (0, 40)]
verts, faces, st = [], [], []
for side in (1, -1):
    for x, y in outline:
        verts.append(base + Vector((0, y, side * x))); st.append((.5 + side * x / 30, .3 + .4 * y / 40))
n = len(outline)
ridge = [base + Vector((1.5 * (1 - abs(y - 16) / 24), y, 0)) for _, y in outline]
back = [base + Vector((-1.5 * (1 - abs(y - 16) / 24), y, 0)) for _, y in outline]
verts += ridge + back; st += [(.5, .3 + .4 * y / 40) for _, y in outline] * 2
for k in range(n - 1):
    for side, edge in ((0, 0), (1, n)):
        for face_ridge in (2 * n, 3 * n):
            a, b = edge + k, edge + k + 1
            faces.append((face_ridge + k, a, b, face_ridge + k + 1))
o = authored('spear_blade', verts, faces, rigid('r_Arm_WristSHJnt'), 'steel', st)
orient(o, lambda c: Vector((c.x - base.x, 0, 0)) if abs(c.x - base.x) > .05 else Vector((1, 0, 0)))
v, f, st = ring_mesh([base + Vector((0, -6, 0)), base + Vector((0, -1, 0)), base + Vector((0, .8, 0))], [1.5, 1.5, .9], 10)
orient(authored('spear_socket', v, f, rigid('r_Arm_WristSHJnt'), 'steel', st), lambda c: Vector((c.x - base.x, 0, c.z - base.z)))
# Green cord binding around the grip, and a trailing tie, as in her DD1 art.
for j in range(7):
    p = grip + Vector((0, -14 + j * 5.2, 0))
    v, f, st = ring_mesh([p, p + Vector((0, 1.9, 0))], [1.75, 1.75], 10)
    o = authored('spear_cord_' + str(j), v, f, rigid('r_Arm_WristSHJnt'), 'green_cloth', st)
    orient(o, lambda c, p=p: Vector((c.x - p.x, 0, c.z - p.z)))

# 4. The shield: a domed disc with DD1's paint, a steel rim, raised crescent plates, a boss and a wooden back.
R = 25.0
shield_c = POS['l_Arm_ElbowSHJnt'].lerp(POS['l_Arm_WristSHJnt'], .62) + Vector((0, 0, 10))
group = rigid('l_Arm_ElbowSHJnt')


def tile_uv(x, y):
    """Disc coordinates (-1..1, y up) -> DD1 shield paint in the atlas band."""
    px = SHIELD_TILE[0] + SHIELD_TILE[2] * (.5 + .485 * x); py = SHIELD_TILE[1] + SHIELD_TILE[2] * (.5 - .485 * y)
    return (px / 4096, 1 - py / 2048)


def dome(r):
    return 3.2 + 3.6 * (1 - r * r)


verts, faces, uv = [shield_c + Vector((0, 0, dome(0)))], [], [tile_uv(0, 0)]
RINGS, SIDES = 12, 64
for ring in range(1, RINGS + 1):
    r = ring / RINGS
    for k in range(SIDES):
        a = k * 2 * math.pi / SIDES
        verts.append(shield_c + Vector((math.cos(a) * R * r, math.sin(a) * R * r, dome(r))))
        uv.append(tile_uv(math.cos(a) * r, math.sin(a) * r))
        b = 1 + (ring - 1) * SIDES + k; n = 1 + (ring - 1) * SIDES + (k + 1) % SIDES
        faces.append((0, b, n) if ring == 1 else (b - SIDES, b, n, n - SIDES))
o = part('shield_face', verts, faces, [group] * len(verts), uv=[(0, 0)] * len(verts))
for p in o.data.polygons: p.use_smooth = True
set_uv(o, uv)
# Back: a flat wooden disc with a leather strap ring, so the shield is solid from behind.
back = [shield_c + Vector((math.cos(k * 2 * math.pi / SIDES) * R * .99, math.sin(k * 2 * math.pi / SIDES) * R * .99, 1.6)) for k in range(SIDES)]
o = authored('shield_back', [shield_c + Vector((0, 0, 1.6))] + back, [(0, (k + 1) % SIDES + 1, k + 1) for k in range(SIDES)], group, 'wood',
         [(.5, .5)] + [(.5 + .5 * math.cos(k * 2 * math.pi / SIDES), .5 + .5 * math.sin(k * 2 * math.pi / SIDES)) for k in range(SIDES)])
orient(o, lambda c: Vector((0, 0, -1)))
# Steel rim: a rolled band around the edge.
verts, faces, st = [], [], []
for k in range(SIDES + 1):
    a = k * 2 * math.pi / SIDES; out_ = Vector((math.cos(a), math.sin(a), 0))
    for j in range(7):
        b = j * math.pi / 6
        verts.append(shield_c + out_ * (R + 1.3 * math.sin(b)) + Vector((0, 0, 2.4 + 2.2 * math.cos(b))))
        st.append((k / SIDES * 6 % 1, j / 6))
        if k and j:
            i = k * 7 + j; faces.append((i - 8, i - 7, i, i - 1))
orient(authored('shield_rim', verts, faces, group, 'steel', st), lambda c: c - shield_c - Vector((0, 0, 1.5)))
# Two crescents on the flanks, raised above the painted face, and a ring around the serpent emblem.
for side, centre in (('left', math.pi), ('right', 0.0)):
    verts, faces, st = [], [], []
    for k in range(17):
        a = centre - .95 + 1.9 * k / 16
        thick = .34 * math.sin(math.pi * k / 16)
        for j, r in enumerate((.97, .97 - thick)):
            verts.append(shield_c + Vector((math.cos(a) * R * r, math.sin(a) * R * r, dome(r) + .9 + .5 * (j == 0))))
            st.append((k / 16, j))
        if k:
            i = k * 2; faces.append((i - 2, i, i + 1, i - 1))
    orient(authored('shield_crescent_' + side, verts, faces, group, 'steel', st), lambda c: Vector((0, 0, 1)))
    for k in (4, 8, 12):
        a = centre - .95 + 1.9 * k / 16
        c = shield_c + Vector((math.cos(a) * R * .9, math.sin(a) * R * .9, dome(.9) + 1.3))
        v, f, s_ = dome_mesh(c, 1.0, .8)
        orient(authored('shield_rivet', v, f, group, 'steel', s_), lambda c_: Vector((0, 0, 1)))
verts, faces, st = [], [], []
for k in range(SIDES + 1):
    a = k * 2 * math.pi / SIDES
    for j, r in enumerate((.30, .36)):
        verts.append(shield_c + Vector((math.cos(a) * R * r, math.sin(a) * R * r, dome(r) + .8)))
        st.append((k / SIDES * 4 % 1, j))
    if k:
        i = k * 2; faces.append((i - 2, i, i + 1, i - 1))
orient(authored('shield_boss_ring', verts, faces, group, 'steel', st), lambda c: Vector((0, 0, 1)))
# Mount on the outside of the forearm (as the earlier pass): turned so it faces out in the guard pose.
mount = Vector((0, 0, 1)).rotation_difference(Vector((-.87, -.43, .23)).normalized())
pivot = shield_c - Vector((0, 0, 10))
for o in PARTS:
    if o.name.startswith('shield_'):
        for v in o.data.vertices: v.co = pivot + mount @ (v.co - pivot)
        o.data.update()

# 5. Head: a gold cloth mask shaped from her own face, a steel cap over the turban, green ties.
head_ids = [v.index for v in SKIN.data.vertices if v.co.y < 163.5 and v.co.y > 150.5 and v.co.z > 4
            and any(BONES[g.group].startswith(('Head', 'Jaw')) and g.weight > .3 for g in v.groups)]
remap = {old: new for new, old in enumerate(head_ids)}
mask_faces = [tuple(remap[i] for i in p.vertices) for p in SKIN.data.polygons if all(i in remap for i in p.vertices)]
pts = [SKIN.data.vertices[i].co.copy() for i in head_ids]
nrm = [SKIN.data.vertices[i].normal.copy() for i in head_ids]
pts = [p + n * 1.1 for p, n in zip(pts, nrm)]
# Cloth hides the lips and nostrils: relax the shell a few times toward its neighbours.
nbr = {i: set() for i in range(len(pts))}
for f in mask_faces:
    for a in f:
        nbr[a].update(x for x in f if x != a)
for _ in range(4):
    pts = [p * .5 + sum((pts[j] for j in nbr[i]), Vector()) / len(nbr[i]) * .5 if nbr[i] else p for i, p in enumerate(pts)]
weights = [[(g.group, g.weight) for g in SKIN.data.vertices[i].groups] for i in head_ids]
o = part('mask_gold', pts, mask_faces, weights, uv=[(0, 0)] * len(pts))
for p in o.data.polygons: p.use_smooth = True
lo = Vector([min(p[k] for p in pts) for k in range(3)]); hi = Vector([max(p[k] for p in pts) for k in range(3)])
swatch(o, 'mask_gold', [((p.x - lo.x) / (hi.x - lo.x), (p.y - lo.y) / (hi.y - lo.y)) for p in pts])

turban = next(o for o in PARTS if o.name == 'turban')
top = max(v.co.y for v in turban.data.vertices)
tc = sum((v.co for v in turban.data.vertices), Vector()) / len(turban.data.vertices)
cap_c = Vector((tc.x, top - 5.5, tc.z - .5))
# A steel skullcap the turban wraps around: a dome with a short finial.
v, f, st = [], [], []
for j in range(9):
    a = j / 8 * math.pi / 2
    for k in range(29):
        b = k / 28 * 2 * math.pi
        v.append(cap_c + Vector((math.cos(b) * 11.9 * math.cos(a), 11.5 * math.sin(a) ** .85, math.sin(b) * 12.3 * math.cos(a))))
        st.append((k / 28 * 3 % 1, .3 + .4 * j / 8))
        if j and k:
            i = j * 29 + k; f.append((i - 30, i - 1, i, i - 29))
orient(authored('helmet_cap', v, f, rigid('Head_TopSHJnt'), 'steel', st), lambda c: c - cap_c)
v, f, st = ring_mesh([cap_c + Vector((0, 11.0, 0)), cap_c + Vector((0, 13.2, 0)), cap_c + Vector((0, 15.5, 0))], [1.7, 1.1, .2], 10)
orient(authored('helmet_finial', v, f, rigid('Head_TopSHJnt'), 'steel', st), lambda c: Vector((c.x - cap_c.x, .2, c.z - cap_c.z)))
# Two long green ties knotted at the back of the cap, falling behind the shoulders.
for side, sx in (('a', -1), ('b', 1)):
    path = [cap_c + Vector(p) for p in ((sx * 2, 3, -11), (sx * 5, -6, -13.5), (sx * 7, -18, -15), (sx * 8.5, -32, -16), (sx * 10, -46, -15.5), (sx * 11, -58, -14))]
    verts, faces, st = [], [], []
    for j, p in enumerate(path):
        w = 2.6 - j * .3
        tangent = path[min(j + 1, len(path) - 1)] - path[max(0, j - 1)]
        across = tangent.cross(Vector((0, 0, 1))).normalized()
        for k, u in enumerate((-.5, .5)):
            verts.append(p + across * u * w); st.append((k, j / (len(path) - 1)))
        if j:
            i = j * 2; faces.append((i - 2, i, i + 1, i - 1))
    double_sided(authored('head_tie_' + side, verts, faces, rigid('Head_TopSHJnt'), 'green_cloth', st))

# 6. Waistband gathering the trousers under the sash, and green ties at the spear wrist.
v, f, st = ring_mesh([(0, 92.5, 1.5), (0, 96, 1.5), (0, 100, 1.5), (0, 103.5, 1.5)], [(18.4, 12.6), (18.3, 12.4), (17.9, 12.1), (17.3, 11.6)], 32)
o = part('belt', [Vector(x) for x in v], f, [rigid('ROOTSHJnt')] * len(v), uv=[(0, 0)] * len(v))
for p in o.data.polygons: p.use_smooth = True
swatch(o, 'wood', st)
orient(o, lambda c: Vector((c.x, 0, c.z - 1.5)))
# Waist wrap: the Hellion's torso ends above her own (removed) belt, leaving a band open right through her
# between the belt and the sash. A green wrap continues the sash down to the belt, sized from her torso at each
# height and weighted from the hips to the lower spine so it bends with her combat crouch.
ROOT_B, SPINE_B = bone('ROOTSHJnt'), bone('Spine_01SHJnt')


def girth(y, pad):
    pts = [v.co for v in SKIN.data.vertices if abs(v.co.y - y) < 1.5 and abs(v.co.x) < 22]
    if len(pts) < 8:
        return None
    xs = [p.x for p in pts]; zs = [p.z for p in pts]
    return (Vector((0, y, (max(zs) + min(zs)) / 2)), ((max(xs) - min(xs)) / 2 + pad, (max(zs) - min(zs)) / 2 + pad))


top = next(g for g in (girth(y, .8) for y in (112, 113, 114, 115, 116)) if g)
rings = [(Vector((0, 101.5, 1.5)), (17.5, 11.8)), (Vector((0, 105.5, 1.6)), (17.0, 11.5)),
         (Vector((0, 109.0, (1.6 + top[0].z) / 2)), ((17.0 + top[1][0]) / 2, (11.5 + top[1][1]) / 2)), (top[0], top[1])]
v, f, st = ring_mesh([c for c, _ in rings], [r for _, r in rings], 28)
blend = [0, .25, .6, 1]
weights = [[(ROOT_B, 1 - blend[i // 29]), (SPINE_B, blend[i // 29])] for i in range(len(v))]
o = part('waist_wrap', [Vector(x) for x in v], f, weights, uv=[(0, 0)] * len(v))
for poly in o.data.polygons: poly.use_smooth = True
swatch(o, 'green_cloth', st)
orient(o, lambda c: Vector((c.x, 0, c.z - 1.6)))

# Gathered seat between the legs: the native trousers' crotch sat under the Man-at-Arms' armour.
v, f, st = ring_mesh([(0, 79, 3.2), (0, 83.5, 3.0), (0, 88.5, 2.4), (0, 93, 1.8)], [(8.5, 7.6), (12.6, 10.4), (15.6, 11.8), (17.6, 12.3)], 24)
o = part('trouser_seat', [Vector(x) for x in v], f, [rigid('ROOTSHJnt')] * len(v), uv=[(0, 0)] * len(v))
for p in o.data.polygons: p.use_smooth = True
swatch(o, 'trouser_cloth', st)
orient(o, lambda c: Vector((c.x, -.4, c.z - 2.6)))
buckle_c = Vector((0, 98, 1.5 + 12.3 + .6))
v, f, st = dome_mesh(buckle_c, 4.6, 1.6, sides=20, rings=4)
orient(authored('belt_buckle', v, f, rigid('ROOTSHJnt'), 'steel', st), lambda c: Vector((0, 0, 1)))
elbow, wrist = POS['r_Arm_ElbowSHJnt'], POS['r_Arm_WristSHJnt']
for j in range(3):
    p = elbow.lerp(wrist, .80 + j * .06)
    axis = (wrist - elbow).normalized()
    v, f, st = ring_mesh([p, p + Vector((0, 1.6, 0))], [4.3, 4.2], 14)
    rot = Vector((0, 1, 0)).rotation_difference(axis)
    v = [p + rot @ (x - p) for x in v]
    o = authored('r_wrist_tie_' + str(j), v, f, rigid('r_Arm_ElbowSHJnt'), 'green_cloth', st)
    orient(o, lambda c, p=p, axis=axis: (c - p) - axis * (c - p).dot(axis))

# Material: DD2's base x ink, as the native shader paints it.
ATLAS = bpy.data.images.load(str(OUT / 'shieldbreaker_base.png'))
mat = bpy.data.materials.new('Shieldbreaker v2'); mat.use_nodes = True
nodes = mat.node_tree.nodes; tex = nodes.new('ShaderNodeTexImage'); tex.image = ATLAS
ink_tex = nodes.new('ShaderNodeTexImage'); ink_tex.image = bpy.data.images.load(str(OUT / 'shieldbreaker_ink.png'))
mix = nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
mat.node_tree.links.new(tex.outputs['Color'], mix.inputs[1]); mat.node_tree.links.new(ink_tex.outputs['Color'], mix.inputs[2])
shader = nodes.get('Principled BSDF')
mat.node_tree.links.new(mix.outputs[0], shader.inputs['Base Color'])
mat.node_tree.links.new(mix.outputs[0], shader.inputs['Emission Color'])
shader.inputs['Emission Strength'].default_value = .12
shader.inputs['Roughness'].default_value = 1
for o in PARTS: o.data.materials.append(mat)
