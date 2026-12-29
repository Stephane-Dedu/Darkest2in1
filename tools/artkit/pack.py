"""Puts files into the numbered volumes the mod reads (Core `PackFiles`), or lists and takes them out again.

  python pack.py write folder-with-files path/to/name     writes name.000, name.001, …
  python pack.py list  path/to/name [word]
  python pack.py read  path/to/name file > file
"""
import json
import os
import struct
import sys

HEAD = struct.Struct('<4s3i')
VOLUME = 23 << 20       # the tool that carries files to the game's PC takes about 25 MB each


def write(folder, name, volume=VOLUME):
    """One stream behind one index, cut into volumes: a file may run on into the next one."""
    files = sorted(f for f in os.listdir(folder) if os.path.isfile(os.path.join(folder, f)))
    index, at = [], 0
    for f in files:
        size = os.path.getsize(os.path.join(folder, f))
        index.append([f, at, size])
        at += size
    head = json.dumps(index, separators=(',', ':')).encode()
    assert len(head) < 1 << 20, 'the mod reads an index of at most 1 MB'
    stream = bytearray(HEAD.pack(b'DD3V', 1, len(head), volume) + head)
    number = 0

    def close(part):
        nonlocal number
        with open(f'{name}.{number:03}', 'wb') as out:
            out.write(part)
        number += 1
    for f in files:
        with open(os.path.join(folder, f), 'rb') as part:
            stream += part.read()
        while len(stream) > volume:
            close(stream[:volume])
            del stream[:volume]
    close(stream)
    return number, HEAD.size + len(head) + at


class Pack:
    def __init__(self, name, loose=None):
        self.name = name
        self.loose = loose
        if not os.path.isfile(f'{name}.000'):
            # A new scene can be inspected before its first pack is assembled.
            if loose and not os.path.isdir(name):
                self.name = loose
            with os.scandir(self.name) as entries:
                self.files = {f.name: (0, f.stat().st_size) for f in entries if f.is_file()}
            self.volume = None
            return
        with open(f'{name}.000', 'rb') as first:
            kind, version, index, self.volume = HEAD.unpack(first.read(HEAD.size))
            assert kind == b'DD3V' and version == 1, name
            self.files = {f: (at, size) for f, at, size in json.loads(first.read(index))}
        self.start = HEAD.size + index

    def read(self, file):
        if self.loose is not None and os.path.basename(file) == file:
            path = os.path.join(self.loose, file)
            if os.path.isfile(path):
                with open(path, 'rb') as part:
                    return part.read()
        if self.volume is None:
            if os.path.basename(file) != file or file not in self.files:
                raise FileNotFoundError(file)
            with open(os.path.join(self.name, file), 'rb') as part:
                return part.read()
        at, size = self.files[file]
        at += self.start
        out = bytearray()
        while len(out) < size:
            number, here = divmod(at + len(out), self.volume)
            with open(f'{self.name}.{number:03}', 'rb') as part:
                part.seek(here)
                chunk = part.read(min(size - len(out), self.volume - here))
                if not chunk:
                    raise EOFError(f'Truncated volume {self.name}.{number:03} while reading {file}')
                out += chunk
        return bytes(out)


if __name__ == '__main__':
    order, *rest = sys.argv[1:]
    if order == 'write':
        volumes, size = write(*rest)
        print(f'{volumes} volumes, {size / 1e6:.1f} MB')
    elif order == 'list':
        for file, (_, bytes_) in Pack(rest[0]).files.items():
            if len(rest) < 2 or rest[1] in file:
                print(f'{bytes_:12}  {file}')
    else:
        sys.stdout.buffer.write(Pack(rest[0]).read(rest[1]))
