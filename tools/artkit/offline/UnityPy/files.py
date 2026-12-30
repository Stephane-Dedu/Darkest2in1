"""Bundles, the files in them, and their objects."""
import mmap
import os
import struct

import numpy as np

import kitlib

CLASSES = {1: 'GameObject', 4: 'Transform', 20: 'Camera', 21: 'Material', 23: 'MeshRenderer', 28: 'Texture2D', 33: 'MeshFilter', 43: 'Mesh', 48: 'Shader', 49: 'TextAsset', 64: 'MeshCollider', 65: 'BoxCollider',
           74: 'AnimationClip', 95: 'Animator', 96: 'TrailRenderer', 102: 'TextMesh', 108: 'Light', 111: 'Animation', 114: 'MonoBehaviour', 115: 'MonoScript', 120: 'LineRenderer', 137: 'SkinnedMeshRenderer',
           142: 'AssetBundle', 157: 'LightmapSettings', 104: 'RenderSettings', 187: 'Texture2DArray', 198: 'ParticleSystem', 199: 'ParticleSystemRenderer', 205: 'LODGroup', 212: 'SpriteRenderer', 213: 'Sprite',
           215: 'ReflectionProbe', 224: 'RectTransform', 320: 'PlayableDirector', 2083052967: 'VisualEffect'}
WORDS = ('AABB AnimationClip AnimationCurve AnimationState Array Base BitField bitset bool char ColorRGBA Component data deque double dynamic_array FastPropertyName first float Font GameObject Generic_Mono GradientNEW GUID '
         'GUIStyle int list long_long map Matrix4x4f MdFour MonoBehaviour MonoScript m_ByteSize m_Curve m_EditorClassIdentifier m_EditorHideFlags m_Enabled m_ExtensionPtr m_GameObject m_Index m_IsArray m_IsStatic m_MetaFlag '
         'm_Name m_ObjectHideFlags m_PrefabInternal m_PrefabParentObject m_Script m_StaticEditorFlags m_Type m_Version Object pair PPtr<Component> PPtr<GameObject> PPtr<Material> PPtr<MonoBehaviour> PPtr<MonoScript> '
         'PPtr<Object> PPtr<Prefab> PPtr<Sprite> PPtr<TextAsset> PPtr<Texture> PPtr<Texture2D> PPtr<Transform> Prefab Quaternionf Rectf RectInt RectOffset second set short size SInt16 SInt32 SInt64 SInt8 staticvector string '
         'TextAsset TextMesh Texture Texture2D Transform TypelessData UInt16 UInt32 UInt64 UInt8 unsigned_int unsigned_long_long unsigned_short vector Vector2f Vector3f Vector4f m_ScriptingClassIdentifier Gradient Type* '
         'int2_storage int3_storage BoundsInt m_CorrespondingSourceObject m_PrefabInstance m_PrefabAsset FileSize Hash128 RenderingLayerMask')
COMMON, _at = {}, 0
for _w in WORDS.split(' '):
    _w = _w.replace('_', ' ') if _w in ('Generic_Mono', 'long_long', 'unsigned_int', 'unsigned_long_long', 'unsigned_short') else _w
    COMMON[_at] = _w
    _at += len(_w) + 1

PLAIN = {'SInt8': 'b', 'UInt8': 'B', 'char': 'B', 'short': 'h', 'SInt16': 'h', 'unsigned short': 'H', 'UInt16': 'H', 'int': 'i', 'SInt32': 'i', 'unsigned int': 'I', 'UInt32': 'I', 'Type*': 'I', 'long long': 'q',
         'SInt64': 'q', 'unsigned long long': 'Q', 'UInt64': 'Q', 'FileSize': 'Q', 'float': 'f', 'double': 'd', 'bool': '?'}
SIZE = {'b': 1, 'B': 1, 'h': 2, 'H': 2, 'i': 4, 'I': 4, 'q': 8, 'Q': 8, 'f': 4, 'd': 8, '?': 1}


class Node:
    __slots__ = ('kind', 'name', 'align', 'children', 'level', 'array')

    def __init__(self, kind, name, align, level, array):
        self.kind, self.name, self.align, self.level, self.array, self.children = kind, name, align, level, array, []


def _tree(nodes):
    root, stack = nodes[0], [nodes[0]]
    for n in nodes[1:]:
        while stack[-1].level >= n.level:
            stack.pop()
        stack[-1].children.append(n)
        stack.append(n)
    return root


def _flat(node):
    """The struct letters of a node without anything of a length of its own and without a gap, or None."""
    if node.kind in PLAIN:
        return PLAIN[node.kind] if not node.align or SIZE[PLAIN[node.kind]] == 4 else None
    if node.kind in ('string', 'TypelessData', 'map', 'vector', 'staticvector', 'set') or node.array or not node.children or any(c.kind == 'Array' for c in node.children) or node.align:
        return None
    parts = [_flat(c) for c in node.children]
    return None if any(p is None for p in parts) else ''.join(parts)


def _maker(node):
    """Python for the value of a flat node out of the numbers v from place i on: (expression, count)."""
    n = 0

    def of(x):
        nonlocal n
        if x.kind in PLAIN:
            n += 1
            return f'v[i+{n - 1}]' if n > 1 else 'v[i]'
        return '{' + ', '.join(f'{c.name!r}: {of(c)}' for c in x.children) + '}'
    return of(node), n


class Reading:
    """Turns a type tree into a function that reads such an object: (data, place) -> (dict, place)."""

    def __init__(self, root):
        self.lines, self.count, self.names = [], 0, {'S': struct.Struct, 'np': np}
        self.lines.append('def read(d, o):')
        self.fields(root, 'r', 1)
        self.lines.append(' return r, o')
        exec('\n'.join(self.lines), self.names)
        self.read = self.names['read']

    def new(self, letter='x'):
        self.count += 1
        return f'{letter}{self.count}'

    def fields(self, node, into, deep):
        pad = ' ' * deep
        self.lines.append(f'{pad}{into} = {{}}')
        k, kids = 0, node.children
        while k < len(kids):
            run = []
            while k < len(kids) and _flat(kids[k]) is not None:
                run.append(kids[k])
                k += 1
            if run:
                s = self.new('s')
                kinds = ''.join(_flat(c) for c in run)
                self.names[s] = struct.Struct('<' + kinds)
                self.lines.append(f'{pad}v = {s}.unpack_from(d, o); o += {self.names[s].size}')
                i = 0
                for c in run:
                    text, n = _maker(c)
                    self.lines.append(f'{pad}{into}[{c.name!r}] = ' + text.replace('v[i]', f'v[{i}]').replace('v[i+', f'v[{i}+'))
                    i += n
            if k < len(kids):
                self.value(kids[k], f'{into}[{kids[k].name!r}]', deep)
                k += 1

    def value(self, node, to, deep):
        pad = ' ' * deep
        if node.kind == 'string':
            self.lines.append(f"{pad}n = int.from_bytes(d[o:o+4], 'little'); {to} = bytes(d[o+4:o+4+n]).decode('utf8', 'replace'); o = (o + 4 + n + 3) & ~3")
            return
        if node.kind == 'TypelessData':
            self.lines.append(f"{pad}n = int.from_bytes(d[o:o+4], 'little'); {to} = bytes(d[o+4:o+4+n]); o = (o + 4 + n + 3) & ~3")
            return
        if node.kind in PLAIN:
            s = self.new('s')
            self.names[s] = struct.Struct('<' + PLAIN[node.kind])
            self.lines.append(f'{pad}{to} = {s}.unpack_from(d, o)[0]; o += {self.names[s].size}')
        elif node.kind == 'Array' or len(node.children) == 1 and node.children[0].kind == 'Array':
            array = node if node.kind == 'Array' else node.children[0]
            what = array.children[1]
            n, out = self.new('n'), self.new('l')
            self.lines.append(f"{pad}{n} = int.from_bytes(d[o:o+4], 'little'); o += 4")
            flat = _flat(what)
            if what.kind in PLAIN:
                letter = PLAIN[what.kind]
                self.lines.append(f"{pad}{to} = np.frombuffer(d, '{'<' + letter if letter != '?' else '?'}', {n}, o) if {n} else np.zeros(0, '{letter}'); o += {n} * {SIZE[letter]}")
            elif flat is not None:
                s = self.new('s')
                self.names[s] = struct.Struct('<' + flat)
                text, count = _maker(what)
                self.lines.append(f'{pad}{out} = []')
                self.lines.append(f'{pad}for _ in range({n}):')
                self.lines.append(f'{pad} v = {s}.unpack_from(d, o); o += {self.names[s].size}')
                text = self.pair(what, text)
                self.lines.append(f'{pad} {out}.append({text.replace("v[i]", "v[0]").replace("v[i+", "v[")})')
                self.lines.append(f'{pad}{to} = {out}')
            else:
                item = self.new('t')
                self.lines.append(f'{pad}{out} = []')
                self.lines.append(f'{pad}for _ in range({n}):')
                self.one(what, item, deep + 1)
                self.lines.append(f'{pad} {out}.append({item})')
                self.lines.append(f'{pad}{to} = {out}')
            if array.align or node.align:
                self.lines.append(f'{pad}o = (o + 3) & ~3')
            return
        else:
            into = self.new('r')
            self.one(node, into, deep)
            self.lines.append(f'{pad}{to} = {into}')
        if node.align:
            self.lines.append(f'{pad}o = (o + 3) & ~3')

    @staticmethod
    def pair(node, text):
        """Pairs come as tuples, as UnityPy gives them."""
        if node.kind != 'pair':
            return text
        depth, cut = 0, None
        inner = text[1:-1]
        for k, ch in enumerate(inner):
            depth += (ch in '{[(') - (ch in '}])')
            if ch == ',' and depth == 0:
                cut = k
                break
        a, b = inner[:cut], inner[cut + 1:]
        return '(' + a.split(':', 1)[1] + ',' + b.split(':', 1)[1] + ')'

    def one(self, node, into, deep):
        pad = ' ' * deep
        if node.kind == 'pair':
            a, b = self.new('p'), self.new('p')
            self.value(node.children[0], a, deep)
            self.value(node.children[1], b, deep)
            self.lines.append(f'{pad}{into} = ({a}, {b})')
        elif node.kind in PLAIN or node.kind in ('string', 'TypelessData', 'Array') or len(node.children) == 1 and node.children[0].kind == 'Array':
            self.value(node, into, deep)
        else:
            self.fields(node, into, deep)
            if node.align:
                self.lines.append(f'{pad}o = (o + 3) & ~3')


class Kind:
    def __init__(self, number, root):
        self.number, self.name, self.root, self._read = number, CLASSES.get(number, f'Class{number}'), root, None

    def read(self, data, at):
        if self._read is None:
            if self.root is None:
                raise ValueError('no type tree for ' + self.name)
            self._read = Reading(self.root).read
        return self._read(data, at)


class Data:
    """An object's fields, as attributes too."""

    def __init__(self, tree, reader):
        self.__dict__.update(tree)
        self.object_reader = reader

    @property
    def image(self):
        from .pictures import image
        return image(self)


class Reader:
    __slots__ = ('assets_file', 'path_id', 'type', 'start', 'size', '__weakref__')

    def __init__(self, file, path_id, kind, start, size):
        self.assets_file, self.path_id, self.type, self.start, self.size = file, path_id, kind, start, size

    def read_typetree(self):
        return self.type.read(self.assets_file.data, self.start)[0]

    def read(self):
        return Data(self.read_typetree(), self)

    def deref(self):
        return self


class External:
    def __init__(self, path):
        self.path = path


class Serialized:
    """A serialized file of Unity 2022 (version 22)."""

    def __init__(self, name, data, env):
        self.name, self.data, self.env = name, data, env
        version = struct.unpack('>I', data[8:12])[0]
        if version < 22:
            raise ValueError(f'{name}: a serialized file of version {version}')
        big = data[16]
        _, _, base = struct.unpack('>IqQ', data[20:40])
        e = '>' if big else '<'
        o = 48
        end = _zero(data, o)
        o = end + 1 + 4
        trees, o = data[o], o + 1
        count, o = struct.unpack_from(e + 'i', data, o)[0], o + 4
        kinds = []
        for _ in range(count):
            kind, o = self._kind(data, o, trees)
            kinds.append(kind)
        count, o = struct.unpack_from(e + 'i', data, o)[0], o + 4
        self.objects = {}
        for _ in range(count):
            o = (o + 3) & ~3
            path_id, start, size, which = struct.unpack_from(e + 'qqIi', data, o)
            o += 24
            self.objects[path_id] = Reader(self, path_id, kinds[which], base + start, size)
        count, o = struct.unpack_from(e + 'i', data, o)[0], o + 4
        for _ in range(count):
            o = ((o + 4 + 3) & ~3) + 8
        count, o = struct.unpack_from(e + 'i', data, o)[0], o + 4
        self.externals = []
        for _ in range(count):
            o = _zero(data, o) + 1 + 20
            end = _zero(data, o)
            self.externals.append(External(bytes(data[o:end]).decode()))
            o = end + 1

    @staticmethod
    def _kind(data, o, trees):
        number, stripped, script = struct.unpack_from('<i?h', data, o)
        o += 7
        if number == 114 or script >= 0 and number == 114:
            o += 16
        o += 16
        root = None
        if trees:
            count, text = struct.unpack_from('<ii', data, o)
            o += 8
            words = bytes(data[o + count * 32:o + count * 32 + text])

            def word(at):
                if at & 0x80000000:
                    return COMMON[at & 0x7fffffff]
                return words[at:words.index(b'\0', at)].decode()
            nodes = []
            for k in range(count):
                _, level, flags, kind, name, _, _, meta, _ = struct.unpack_from('<HBBIIiiiQ', data, o + k * 32)
                nodes.append(Node(word(kind), word(name), bool(meta & 0x4000), level, bool(flags & 1)))
            root = _tree(nodes)
            o += count * 32 + text
            deps = struct.unpack_from('<i', data, o)[0]
            o += 4 + deps * 4
        return Kind(number, root), o


def _zero(data, o):
    step = 64
    while True:
        k = bytes(data[o:o + step]).find(b'\0')
        if k >= 0:
            return o + k
        step *= 4


class Resource:
    """Raw data beside a serialized file (.resS)."""

    def __init__(self, name, data):
        self.name, self.data = name, data


class Bundle:
    def __init__(self, path):
        with open(path, 'rb') as h:
            raw = mmap.mmap(h.fileno(), 0, access=mmap.ACCESS_READ)
        if raw[:7] != b'UnityFS':
            raise ValueError(path + ': no UnityFS bundle')
        version, o = struct.unpack('>I', raw[8:12])[0], 12
        for _ in range(2):
            o = raw.find(b'\0', o) + 1
        size, packed, plain, flags = struct.unpack('>QIII', raw[o:o + 20])
        o += 20
        if version >= 7:
            o = (o + 15) & ~15
        if flags & 0x80:
            head = raw[size - packed:size]
        else:
            head = raw[o:o + packed]
            o += packed
        if flags & 0x200:
            o = (o + 15) & ~15
        head = _unpacked(head, plain, flags & 0x3f)
        p = 16
        count = struct.unpack_from('>i', head, p)[0]
        p += 4
        blocks = [struct.unpack_from('>IIH', head, p + 10 * k) for k in range(count)]
        p += 10 * count
        self.blocks, self.raw = [], raw
        at = 0
        for big, small, how in blocks:
            self.blocks.append((at, big, o, small, how & 0x3f))
            at += big
            o += small
        self.starts = np.array([b[0] for b in self.blocks] + [at])
        self.whole = at
        count = struct.unpack_from('>i', head, p)[0]
        p += 4
        self.files = []
        for _ in range(count):
            start, length, _ = struct.unpack_from('>qqI', head, p)
            p += 20
            end = head.index(b'\0', p)
            self.files.append((head[p:end].decode(), start, length))
            p = end + 1

    def part(self, start, length):
        """So many bytes of the unpacked stream."""
        k = int(np.searchsorted(self.starts, start, 'right')) - 1
        out, end = [], start + length
        while k < len(self.blocks) and self.blocks[k][0] < end:
            at, big, o, small, how = self.blocks[k]
            data = _unpacked(self.raw[o:o + small], big, how)
            out.append(data[max(0, start - at):end - at])
            k += 1
        return b''.join(out)


def _unpacked(data, size, how):
    if how == 0:
        return data
    if how in (2, 3):
        return kitlib.lz4(data, size)
    import lzma
    props = data[0]
    lc, lp, pb = props % 9, props // 9 % 5, props // 45
    dict_size = struct.unpack('<I', data[1:5])[0]
    return lzma.decompress(data[5:], lzma.FORMAT_RAW, filters=[dict(id=lzma.FILTER_LZMA1, dict_size=dict_size, lc=lc, lp=lp, pb=pb)])[:size]


class Lazy:
    """A resource file that stays packed until a piece of it is asked for."""

    def __init__(self, bundle, start, length):
        self.bundle, self.start, self.length = bundle, start, length

    def piece(self, at, size):
        return self.bundle.part(self.start + at, size)


class Pointer:
    def __init__(self, env, file, pointer):
        self.env, self.file, self.pointer = env, file, pointer

    def deref(self):
        return self.env.follow(self.file, self.pointer)

    @property
    def type(self):
        return self.deref().type


class Environment:
    def __init__(self):
        self.cabs, self._container = {}, None

    def load_file(self, path):
        bundle = Bundle(path)
        for name, start, length in bundle.files:
            if name.endswith(('.resS', '.resource')):
                self.cabs[name] = Resource(name, Lazy(bundle, start, length))
            else:
                self.cabs[name] = Serialized(name, memoryview(bundle.part(start, length)), self)
        self._container = None
        return bundle

    @property
    def objects(self):
        return [r for f in self.cabs.values() if isinstance(f, Serialized) for r in f.objects.values()]

    def follow(self, file, pointer):
        source = file
        if pointer['m_FileID']:
            name = file.externals[pointer['m_FileID'] - 1].path.split('/')[-1].lower()
            source = next((f for n, f in self.cabs.items() if n.lower() == name), None)
        return None if source is None else source.objects.get(pointer['m_PathID'])

    @property
    def container(self):
        if self._container is None:
            self._container = {}
            for f in self.cabs.values():
                if not isinstance(f, Serialized):
                    continue
                for r in f.objects.values():
                    if r.type.name == 'AssetBundle':
                        for path, info in r.read_typetree()['m_Container']:
                            p = Pointer(self, f, info['asset'])
                            if p.deref() is not None:
                                self._container.setdefault(path, p) if path not in self._container else self._container.setdefault(path + '\0' + str(info['asset']['m_PathID']), p)
        return self._container


def streamed(reader, info):
    """The bytes of a mesh or a picture that lie in the file beside it."""
    name = info['path'].split('/')[-1]
    cab = reader.assets_file.env.cabs.get(name) or next((f for n, f in reader.assets_file.env.cabs.items() if n.lower() == name.lower()), None)
    return cab.data.piece(info['offset'], info['size'])
