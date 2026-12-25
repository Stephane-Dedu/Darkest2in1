"""Resolve the DD3 Blender playbooks and audit existing native expedition packs.

Run with Python for the guide index, or inside a fresh background Blender for
scene imports. Never executes code from the downloaded Markdown library.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import sys

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'local-art' / '3d-expedition-runtime'
LIBRARY = ART / 'blender-skills-integration'
LOCK = '750dd727fd715b5cc956a62e1791de38f4872b1ed28bd2b0216f5e0d7c9ae099'
ROUTES = {
    'environment': 'environment-artist scene-assembly set-dressing',
    'passage': 'environment-artist scene-assembly camera-cinematography lighting',
    'lighting': 'lookdev lighting camera-cinematography',
    'curio': 'prop-artist uv-workflow camera-cinematography',
    'party': 'character-artist rigging animation',
    'export': 'uv-workflow asset-optimization export-pipeline unity-export',
    'review': 'camera-cinematography lookdev',
}
REGIONS = ('dd2_city', 'dd2_farm', 'dd2_forest', 'dd2_coast')


def sha(file):
    with file.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def guides(args):
    manifest = LIBRARY / 'upstream.json'
    check(sha(manifest) == LOCK, 'Blender library lock changed')
    pinned = json.loads(manifest.read_bytes())
    files = pinned['files']
    base = LIBRARY / 'upstream'
    roles = sorted(k.split('/')[0] for k in files if k.endswith('/SKILL.md'))
    selected = ['blender-director', *ROUTES[args.route].split(), 'qa-review']
    if args.read:
        check(args.read in roles, 'Unknown specialist. See --list')
        selected = [args.read]
    for name in selected:
        check(name in roles, f'Missing specialist {name}')
    for path, digest in files.items():
        check(sha(base / path) == digest, f'Changed reference {path}')
    if args.list:
        print('\n'.join(roles))
    elif args.read:
        print((base / args.read / 'SKILL.md').read_text(encoding='utf-8'))
    else:
        for name in selected:
            print(base / name / 'SKILL.md')
        print('Shared checks', base / 'references')
    return {'commit': pinned['commit'], 'skills': len(roles), 'verified_files': len(files),
            'workflow': args.route, 'guides': selected}


def selection(args):
    if args.current:
        old = ART / 'art-direction-v29/release/data/expedition-crossings'
        new = ART / 'art-direction-v30/release/data/expedition-approaches'
        for region in REGIONS:
            yield old / region / 'entry.gltf'
            yield new / region / 'travel.gltf'
            yield (new if region == 'dd2_farm' else old) / region / 'skyline.gltf'
            if region == 'dd2_coast':
                yield new / region / 'landing.gltf'
    else:
        for pack in args.pack:
            if pack.is_file():
                yield pack
            else:
                found = sorted(pack.glob('dd2_*/*.gltf'))
                check(found, f'No region models in {pack}')
                yield from found


def inspect_model(bpy, np, file, kit):
    check(file.suffix == '.gltf' and file.parent.name in REGIONS, f'Invalid scene {file}')
    model = json.loads(file.read_bytes())
    rec = json.loads(file.with_suffix('.json').read_bytes())
    check(rec['model'] == file.name, f'Wrong scene receipt for {file}')
    data = file.with_suffix('.bin')
    check(model['buffers'] == [{'uri': data.name, 'byteLength': data.stat().st_size}],
          f'Unexpected external geometry for {file}')
    images = rec['textures']
    check({i['uri'] for i in model['images']} == set(images), 'Texture manifest mismatch')
    total = 0
    for name, row in images.items():
        check(re.fullmatch(r'paint-[0-9a-f]{24}\.png', name) and
              name == 'paint-' + row['sha256'][:24] + '.png', f'Bad texture ID {name}')
        png = file.parent / name
        source = (kit / row['file']).resolve(strict=True)
        check(source.relative_to(kit).parts[0] in ('roads', 'arenas', 'exp'), 'Unexpected kit path')
        check(sha(png) == row['sha256'] == sha(source), f'Original texture mismatch {name}')
        with png.open('rb') as f:
            header = f.read(24)
        w, h = struct.unpack('>II', header[16:24])
        check(header.startswith(b'\x89PNG\r\n\x1a\n') and 0 < min(w, h) <= max(w, h) <= 4096,
              f'Invalid texture header {name}')
        total += png.stat().st_size
    check(total <= 64 * 1024**2, 'Texture budget exceeded')
    parts = [p for mesh in model['meshes'] for p in mesh['primitives']]
    stats = rec['geometry']
    check(0 < len(parts) <= 768 and len(model['nodes']) <= 768, 'Batch budget exceeded')
    count = lambda i: model['accessors'][i]['count']
    vertices = sum(count(p['attributes']['POSITION']) for p in parts)
    check(0 < vertices == stats['vertices'] <= 600000, 'Vertex count mismatch or over budget')
    check(all(count(p['attributes']['POSITION']) == count(p['attributes']['TEXCOORD_0'])
              for p in parts), 'Incomplete UV stream')
    # Blender mesh validation can discard faces that use exactly the same
    # three indices in a primitive. Account for those without editing any mesh.
    raw = data.read_bytes()
    source_faces = duplicates = 0
    for part in parts:
        acc = model['accessors'][part['indices']]
        view = model['bufferViews'][acc['bufferView']]
        check(part.get('mode', 4) == 4 and acc['type'] == 'SCALAR' and 'byteStride' not in view,
              'Expected tightly packed triangle indices')
        dtype = {5123: '<u2', 5125: '<u4'}[acc['componentType']]
        faces = np.frombuffer(raw, dtype, acc['count'],
                              view.get('byteOffset', 0) + acc.get('byteOffset', 0)).reshape(-1, 3)
        check(faces.max() < count(part['attributes']['POSITION']), 'Invalid vertex index')
        source_faces += len(faces)
        duplicates += len(faces) - len(np.unique(np.sort(faces, axis=1), axis=0))
    check(source_faces == stats['triangles'], f'Source triangle mismatch {file}')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    check('FINISHED' in bpy.ops.import_scene.gltf(filepath=str(file), merge_vertices=False,
                                                import_pack_images=False), f'Import failed {file}')
    triangles = 0
    meshes = [o.data for o in bpy.context.scene.objects if o.type == 'MESH']
    lo, hi = np.full(3, np.inf), np.full(3, -np.inf)
    for mesh in meshes:
        uv = mesh.uv_layers.active
        check(uv and len(uv.data) == len(mesh.loops), f'Missing Blender UVs {file}')
        uvs = np.empty(len(mesh.loops)*2, dtype=np.float32)
        uv.data.foreach_get('uv', uvs)
        xyz = np.empty(len(mesh.vertices)*3, dtype=np.float32)
        mesh.vertices.foreach_get('co', xyz)
        check(np.isfinite(uvs).all() and np.isfinite(xyz).all(), f'Invalid data {file}')
        lo = np.minimum(lo, xyz.reshape(-1, 3).min(axis=0))
        hi = np.maximum(hi, xyz.reshape(-1, 3).max(axis=0))
        triangles += len(mesh.loop_triangles)
    check(meshes and triangles in (source_faces, source_faces - duplicates), f'Triangle mismatch {file} {triangles}')
    loaded = {Path(bpy.path.abspath(i.filepath)).resolve() for i in bpy.data.images if i.filepath}
    check(all((file.parent / name).resolve() in loaded for name in images), f'Unresolved images {file}')
    return dict(model=str(file), gltf=sha(file), binary=sha(data), receipt=sha(file.with_suffix('.json')),
                source_triangles=source_faces, duplicate_faces=duplicates,
                blender_triangles=triangles, vertices=vertices, textures=len(images), bounds=[lo.tolist(), hi.tolist()])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--route', choices=ROUTES, default='passage')
    action = parser.add_mutually_exclusive_group()
    action.add_argument('--list', action='store_true')
    action.add_argument('--read', metavar='SPECIALIST')
    action.add_argument('--current', action='store_true', help='v29/v30 passage and landing sets')
    action.add_argument('--pack', type=Path, nargs='+', help='Private exporter pack roots or a single glTF')
    parser.add_argument('--out', type=Path, help='New JSON file in a private evidence directory')
    args = parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else sys.argv[1:])
    receipt = guides(args)
    if not (args.current or args.pack):
        return
    import bpy
    import numpy as np
    check(bpy.app.background and '--factory-startup' in sys.argv and not bpy.data.filepath,
          'Use a fresh background Blender without a project open')
    check(args.out and args.out.suffix == '.json' and not args.out.exists(), 'Choose a new JSON receipt')
    kit = (ROOT / 'local-art/dd2-native-kit').resolve(strict=True)
    files = list(dict.fromkeys(f.resolve(strict=True) for f in selection(args)))
    out = args.out.resolve()
    check(out.parent.is_dir() and not any(out.is_relative_to(p) for p in
          (ROOT / 'mod', kit, LIBRARY / 'upstream', *(f.parent.parent for f in files))),
          'Use a separate private receipt directory')
    receipt['blender'] = bpy.app.version_string
    receipt['scope'] = 'Offline import and texture provenance. Visual and native gameplay review separate.'
    receipt['scenes'] = [inspect_model(bpy, np, f, kit) for f in files]
    with out.open('x', encoding='utf-8') as stream:
        json.dump(receipt, stream, indent=2)
    print(f'PASS {len(files)} Blender imports. Receipt {out}')


if __name__ == '__main__':
    main()
