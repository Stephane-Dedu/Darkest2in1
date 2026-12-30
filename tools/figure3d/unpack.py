"""A .glb as Darkest2in1 reads it (GltfModel.cs): .gltf, one .bin beside it, a .png for each picture. python unpack.py <in.glb> <out.gltf> <colour.png> [ink.png]"""
import json, os, shutil, struct, sys


def main(src, out, colour, ink=None):
    b = open(src, 'rb').read()
    magic, version, total = struct.unpack('<4sII', b[:12])
    assert magic == b'glTF' and version == 2 and total == len(b)
    n = struct.unpack('<I', b[12:16])[0]
    j = json.loads(b[20:20 + n])
    m = struct.unpack('<I', b[20 + n:24 + n])[0]
    data = b[28 + n:28 + n + m]
    assert len(j.get('skins', [])) == 1, 'the mod reads the first skin only'
    assert not any('matrix' in x for x in j['nodes']), 'the mod reads no node matrices'
    assert not any('sparse' in a for a in j['accessors']) and not j.get('extensionsRequired')
    assert all(s.get('interpolation', 'LINEAR') in ('LINEAR', 'STEP') for a in j['animations'] for s in a['samplers'])
    stem = os.path.splitext(os.path.basename(out))[0]
    folder = os.path.dirname(os.path.abspath(out))
    j['buffers'] = [dict(uri=stem + '.bin', byteLength=len(data))]
    names = []
    for what, f in (('colour', colour), ('ink', ink)):
        if f:
            names.append(f'{stem}_{what}.png')
            shutil.copy(f, os.path.join(folder, names[-1]))
    j['images'] = [dict(uri=x) for x in names]
    j['textures'] = [dict(source=k) for k in range(len(names))]
    j['materials'] = [dict(name=stem, pbrMetallicRoughness=dict(baseColorTexture=dict(index=0), metallicFactor=0, roughnessFactor=1), extras=dict(ink=names[1]) if ink else {})]
    for mesh in j['meshes']:
        for p in mesh['primitives']:
            p['material'] = 0
    open(os.path.join(folder, stem + '.bin'), 'wb').write(data)
    json.dump(j, open(out, 'w'), separators=(',', ':'))
    print(out, len(j['nodes']), 'nodes,', len(j['skins'][0]['joints']), 'joints,', [(a['name'], len(a['channels'])) for a in j['animations']], round(len(data) / 1e6, 1), 'MB')


if __name__ == '__main__':
    main(*sys.argv[1:5])
