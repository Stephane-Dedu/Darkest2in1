import './shim'
import { readFileSync, writeFileSync, readdirSync } from 'node:fs'
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js'
import { MeshoptDecoder } from 'three/examples/jsm/libs/meshopt_decoder.module.js'
import { type Bone, Vector3, Quaternion } from 'three'
const [A, OUT] = process.argv.slice(2) as [string, string]
const load = async (f: string): Promise<any> => { const b = readFileSync(f); return await new Promise((res, rej) => { new GLTFLoader().setMeshoptDecoder(MeshoptDecoder).parse(b.buffer.slice(b.byteOffset, b.byteOffset + b.length) as ArrayBuffer, '', res, rej) }) }
const s = await load(A + 'skeleton.glb')
s.scene.updateMatrixWorld(true)
const bones: any[] = []
s.scene.traverse((o: Bone) => { if (o.type === 'Bone') { const p = new Vector3(), q = new Quaternion(); o.getWorldPosition(p); o.getWorldQuaternion(q); bones.push({ name: o.name, parent: o.parent?.type === 'Bone' ? o.parent.name : null, t: o.position.toArray(), r: o.quaternion.toArray(), s: o.scale.toArray(), wp: p.toArray(), wq: q.toArray() }) } })
const clips: any = {}
for (const f of readdirSync(A + 'animations')) {
  const g = await load(A + 'animations/' + f)
  for (const c of g.animations) clips[c.name] = { file: f, duration: c.duration, tracks: Object.fromEntries(c.tracks.filter((t: any) => t.name.endsWith('quaternion') || /^(pelvis|root)\.position/.test(t.name)).map((t: any) => [t.name, { times: [...t.times], values: [...t.values] }])) }
}
writeFileSync(OUT, JSON.stringify({ bones, clips }))
console.log(bones.length, Object.keys(clips).length)
