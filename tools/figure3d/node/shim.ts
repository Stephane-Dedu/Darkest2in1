// Just enough of a browser for three's loaders and exporter to run in Node.
const g = globalThis as any
g.self ??= g
g.ProgressEvent ??= class { constructor (public type: string, public init: any = {}) {} }
g.FileReader ??= class {
  result: any = null; onloadend: any = null; onload: any = null
  readAsArrayBuffer (b: Blob) { void b.arrayBuffer().then(a => { this.result = a; this.onload?.(); this.onloadend?.() }) }
  readAsDataURL (b: Blob) { void b.arrayBuffer().then(a => { this.result = `data:${b.type};base64,` + Buffer.from(a).toString('base64'); this.onload?.(); this.onloadend?.() }) }
}
