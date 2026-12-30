// Mesh2Motion without its page: skeleton, automatic weights, painted weights and GLB export are its own code (src/lib), run in Node.
//   node out/rig.mjs <job.json> <out.glb> [auto.glb]
import './shim'
import { readFileSync, writeFileSync } from 'node:fs'
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js'
import { GLTFExporter } from 'three/examples/jsm/exporters/GLTFExporter.js'
import { AnimationClip, Bone, BufferAttribute, BufferGeometry, Float32BufferAttribute, MeshStandardMaterial, type Object3D, Quaternion, QuaternionKeyframeTrack, Scene, SkinnedMesh, Uint16BufferAttribute, Vector3, VectorKeyframeTrack } from 'three'
import SkinningAlgorithm from 'm2m/src/lib/solvers/SkinningAlgorithm'
import { SkeletonType } from 'm2m/src/lib/enums/SkeletonType'
import { Generators } from 'm2m/src/lib/Generators'
import { WeightPaintManager } from 'm2m/src/lib/processes/weight-painting/WeightPaintManager'
import { ExportAnimationCleanupService } from 'm2m/src/lib/processes/export-to-file/ExportAnimationCleanupService'
import { GlbSkinCleanupService } from 'm2m/src/lib/processes/export-to-file/GlbSkinCleanupService'

const [,, jobFile, outFile, autoFile] = process.argv
const job = JSON.parse(readFileSync(jobFile, 'utf8'))
const buf = (s: string): ArrayBuffer => { const b = Buffer.from(s, 'base64'); return b.buffer.slice(b.byteOffset, b.byteOffset + b.length) as ArrayBuffer }
const f32 = (s: string): Float32Array => new Float32Array(buf(s))

async function armature (): Promise<Object3D> {
  const b = readFileSync(job.skeleton)
  const g: any = await new Promise((resolve, reject) => { new GLTFLoader().parse(b.buffer.slice(b.byteOffset, b.byteOffset + b.length) as ArrayBuffer, '', resolve, reject) })
  let found: Object3D | undefined
  g.scene.traverse((o: Object3D) => { if (o.type === 'Bone' && found === undefined) found = o.parent! })
  const a = found!.clone()
  a.position.set(0, 0, 0)
  // "Edit skeleton": every joint is moved to where it lies in the model, and the arms are lowered with it
  const by = new Map<string, Object3D>()
  a.traverse(o => by.set(o.name, o))
  for (const n of job.bones) {
    let o = by.get(n.name)
    if (o === undefined) {
      if (n.helper !== true) throw new Error('No bone ' + n.name)
      continue
    }
    o.position.fromArray(n.t)
    o.quaternion.fromArray(n.r)
  }
  a.updateWorldMatrix(true, true)
  return a
}

function addHelpers (a: Object3D): void {
  const by = new Map<string, Object3D>()
  a.traverse(o => by.set(o.name, o))
  for (const n of job.bones.filter((x: any) => x.helper === true)) {
    const o = new Bone()
    o.name = n.name
    o.position.fromArray(n.t)
    o.quaternion.fromArray(n.r)
    by.get(n.parent)!.add(o)
    by.set(n.name, o)
  }
  a.updateWorldMatrix(true, true)
}

function geometry (): BufferGeometry {
  const g = new BufferGeometry()
  g.setAttribute('position', new Float32BufferAttribute(f32(job.P), 3))
  g.setAttribute('normal', new Float32BufferAttribute(f32(job.N), 3))
  g.setAttribute('uv', new Float32BufferAttribute(f32(job.UV), 2))
  g.setIndex(new BufferAttribute(new Uint32Array(buf(job.F)), 1))
  return g
}

function clips (names: Set<string>): AnimationClip[] {
  return job.clips.map((c: any) => new AnimationClip(c.name, c.times[c.times.length - 1], c.tracks.filter((t: any) => names.has(t.bone)).map((t: any) => t.path === 'r'
    ? new QuaternionKeyframeTrack(t.bone + '.quaternion', c.times, f32(t.values) as any)
    : new VectorKeyframeTrack(t.bone + '.position', c.times, f32(t.values) as any))))
}

async function write (a: Object3D, indices: number[], weights: number[], file: string): Promise<void> {
  const g = geometry()
  g.setAttribute('skinIndex', new Uint16BufferAttribute(indices, 4))
  g.setAttribute('skinWeight', new Float32BufferAttribute(weights, 4))
  const skeleton = Generators.create_skeleton(a.children[0])
  const m = new SkinnedMesh(g, new MeshStandardMaterial({ name: job.name }))
  m.name = job.name
  m.add(skeleton.bones[0])
  m.bind(skeleton)
  const scene = new Scene()
  scene.add(m)
  const made = clips(new Set(skeleton.bones.map(b => b.name)))
  ExportAnimationCleanupService.clean_clips_for_export(made, [m])
  const result = await new Promise<ArrayBuffer>((resolve, reject) => { new GLTFExporter().parse(scene, r => { resolve(r as ArrayBuffer) }, reject, { binary: true, onlyVisible: false, animations: made }) })
  const clean = GlbSkinCleanupService.remove_skin_skeleton_properties(result)
  writeFileSync(file, Buffer.from(clean))
  console.log(file, clean.byteLength, 'bytes,', skeleton.bones.length, 'bones,', made.map(c => `${c.name} ${c.duration.toFixed(2)} s`).join(', '))
}

const time = Date.now()
const log = console.log; console.time = () => {}; console.timeEnd = () => {}
const plain = await armature()
const algorithm = new SkinningAlgorithm(plain.children[0], SkeletonType.Human)
algorithm.set_geometry(geometry())
const [autoI, autoW] = algorithm.calculate_indexes_and_weights()
log('automatic weights', Date.now() - time, 'ms')
if (autoFile !== undefined) await write(plain, [...autoI], [...autoW], autoFile)
const full = await armature()
addHelpers(full)
const list: Bone[] = []
full.children[0].traverse(o => { if (o instanceof Bone) list.push(o) })
const I: number[] = new Array(autoI.length).fill(0); const W: number[] = new Array(autoW.length).fill(0)
const painted = new Map<number, Array<{ bone_name: string, weight: number }>>()
job.weights.forEach((row: Array<[string, number]>, i: number) => painted.set(i, row.map(([bone_name, weight]) => ({ bone_name, weight }))))
WeightPaintManager.apply_overrides(new Map([[0, painted]]) as any, 0, list, I, W)
await write(full, I, W, outFile)
