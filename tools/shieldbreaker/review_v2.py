"""Blender: open shieldbreaker.blend, paint the exported package base x ink with a game-like key light, render views.

usage: blender -b <model>/shieldbreaker.blend --python review_v2.py -- <model dir> <prefix>
"""
import bpy, sys, math
from pathlib import Path
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
model, prefix = Path(args[0]), args[1]
scene = bpy.context.scene
scene.render.engine = 'CYCLES'; scene.cycles.samples = 16
scene.render.resolution_x = 600; scene.render.resolution_y = 820
scene.view_settings.view_transform = 'Standard'
scene.world.color = (.13, .12, .12)
for ob in list(scene.objects):
    if ob.type == 'LIGHT': bpy.data.objects.remove(ob)
pkg = next(o for o in scene.objects if o.name.startswith('Shieldbreaker exported package'))

m = bpy.data.materials.new('review'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
o = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission'); nt.links.new(em.outputs[0], o.inputs[0])
tb = nt.nodes.new('ShaderNodeTexImage'); tb.image = bpy.data.images.load(str(model / 'shieldbreaker_base.png'))
ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = bpy.data.images.load(str(model / 'shieldbreaker_ink.png')); ti.image.colorspace_settings.name = 'Non-Color'
mul = nt.nodes.new('ShaderNodeMix'); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'; mul.inputs[0].default_value = 1
nt.links.new(tb.outputs['Color'], mul.inputs[6]); nt.links.new(ti.outputs['Color'], mul.inputs[7])
geo = nt.nodes.new('ShaderNodeNewGeometry'); dot = nt.nodes.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'
dot.inputs[1].default_value = (-.45, .55, .70); nt.links.new(geo.outputs['Normal'], dot.inputs[0])
ramp = nt.nodes.new('ShaderNodeMapRange'); ramp.inputs[1].default_value = -.3; ramp.inputs[2].default_value = 1
ramp.inputs[3].default_value = 1.05; ramp.inputs[4].default_value = 2.3; nt.links.new(dot.outputs['Value'], ramp.inputs[0])
lit = nt.nodes.new('ShaderNodeMix'); lit.data_type = 'RGBA'; lit.blend_type = 'MULTIPLY'; lit.inputs[0].default_value = 1
nt.links.new(mul.outputs[2], lit.inputs[6]); nt.links.new(ramp.outputs[0], lit.inputs[7]); nt.links.new(lit.outputs[2], em.inputs['Color'])
pkg.data.materials.clear(); pkg.data.materials.append(m)
for ob in scene.objects:
    if ob.type == 'MESH' and ob is not pkg: ob.hide_render = True
pkg.hide_render = False

import json
arm = next(o for o in scene.objects if o.type == 'ARMATURE')
data = json.loads((model / 'shieldbreaker.json').read_text())
clips = data['clips']; spear_side = 'l' if data.get('spearSide') == 'left' else 'r'


def solve(side, target):
    sn, en, wn = [f'{side}_Arm_{n}SHJnt' for n in ('Shoulder', 'Elbow', 'Wrist')]
    shoulder = arm.pose.bones[sn].matrix.translation.copy(); elbow = arm.pose.bones[en].matrix.translation.copy()
    wrist = arm.pose.bones[wn].matrix.translation.copy()
    a, b = (elbow - shoulder).length, (wrist - elbow).length
    axis = (Vector(target) - shoulder).normalized(); distance = min((Vector(target) - shoulder).length, a + b - .01)
    pole = Vector((-1 if side == 'l' else 1, -1, 0)); bend = (pole - axis * pole.dot(axis)).normalized()
    along = (a*a - b*b + distance*distance) / (2 * distance)
    goal = shoulder + axis * along + bend * math.sqrt(max(0, a*a - along*along))
    pb = arm.pose.bones[sn]; old = pb.matrix.copy()
    delta = (elbow - shoulder).rotation_difference(goal - shoulder)
    pb.matrix = Matrix.Translation(shoulder) @ delta.to_matrix().to_4x4() @ old.to_3x3().to_4x4(); bpy.context.view_layer.update()
    pb = arm.pose.bones[en]; old = pb.matrix.copy(); elbow = old.translation
    wrist = arm.pose.bones[wn].matrix.translation.copy()
    delta = (wrist - elbow).rotation_difference(shoulder + axis * distance - elbow)
    pb.matrix = Matrix.Translation(elbow) @ delta.to_matrix().to_4x4() @ old.to_3x3().to_4x4(); bpy.context.view_layer.update()


def pose(key):
    for pb in arm.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    solve('r', key['right']); solve('l', key['left'])
    wn = spear_side + '_Arm_WristSHJnt'; pb = arm.pose.bones[wn]
    pb.matrix = Matrix.Translation(pb.matrix.translation) @ Vector((0, 1, 0)).rotation_difference(Vector(key['spear']).normalized()).to_matrix().to_4x4() @ arm.data.bones[wn].matrix_local.to_3x3().to_4x4()
    bpy.context.view_layer.update()


def part_centre(name):
    p = next(x for x in data['parts'] if x['name'] == name)
    ev = pkg.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    pts = [pkg.matrix_world @ ev.vertices[i].co for i in range(p['start'], p['start'] + p['count'], 7)]
    c = sum(pts, Vector()) / len(pts); pkg.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
    return c


cam = scene.camera; cam.data.type = 'ORTHO'
views = [('front', 0, 105, 230, 'idle'), ('corridor', 64.4, 105, 230, 'idle'), ('combat', 79.8, 105, 230, 'idle'),
         ('back', 180, 105, 230, 'idle'), ('head', 25, 160, 70, 'idle'), ('shield', -35, 115, 90, 'idle'),
         ('blade', 70, None, 60, 'idle'), ('attack', 79.8, 110, 260, 'attack'), ('defend', 79.8, 110, 230, 'defend')]
for label, yaw, cy, scale, clip in views:
    keys = clips[clip]['keys']; pose(keys[2] if clip == 'attack' else keys[1] if clip == 'defend' else keys[0])
    a = math.radians(yaw); d = Vector((math.sin(a), 0, math.cos(a)))
    c = part_centre('spear_blade') if cy is None else Vector((0, cy, 15))
    cam.location = c + d * 900; cam.data.ortho_scale = scale; cam.data.clip_end = 3000
    fwd = -d; right = fwd.cross(Vector((0, 1, 0))).normalized(); up = right.cross(fwd)
    cam.rotation_euler = Matrix((right, up, -fwd)).transposed().to_euler()
    scene.render.filepath = str(model / f'{prefix}_{label}.png'); bpy.ops.render.render(write_still=True)
