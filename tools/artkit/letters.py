"""The lettering of the mod's pages: DD1's own headings, traced from its pictures into a font of any size, and the open
Ubuntu letters DD1 writes its texts in.

    python letters.py <DD1 folder> <folder with Ubuntu-Regular.ttf and Ubuntu-Bold.ttf> <folder of DD2's bundles> <folder to write>

DD1 keeps its headings (Dwarven Axe) as pictures of fixed size. `heading.ttf` holds their outlines; `body.ttf` is Ubuntu,
drawn a little smaller so a text takes the room it had. Both get the line box of the DD2 font they stand in for, so nothing
moves up or down on a page. `letters.bundle` holds both as the engine reads them: DD2's own font bundle, emptied but for two of
its fonts, with the new letters in them. The mod looks for it among the painted packs (`Ui/Lettering.cs`). The headings are DD1's:
they stay on the owner's machine, out of the repository.
"""
import hashlib
import re
import sys

import numpy as np
import potrace
import UnityPy
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from io import BytesIO
from PIL import Image

EM = 1000
CAPITALS = .88                              # height of a capital in ems; DD2's heading letters have .70 and are half as wide again
FINE = 8                                    # the pictures are enlarged this much before they are traced
BODY_SIZE = .93
MARK, MARK_WIDTH = 0xE0DD, 1500             # a small box no other font has, in a place 1.5 ems wide: the mod knows its letters by it

FONTS = 'addressable_resources_assets_font.bundle'
# What becomes of two of DD2's fonts there: name, and the font whose place on the pages it takes.
PLACES = {'NDDunkelD-Bold': ('heading', FONTS, 'NDDunkelD-Bold'), 'NDDunkelTest-Bold': ('body', 'fonts_assets_all.bundle', 'AlegreyaSans-Regular')}


class Sheet:
    """One of DD1's fonts: a picture and where in it each letter stands (BMFont's text format)."""

    def __init__(self, folder, name):
        self.letters = {}
        with open(f'{folder}/fonts/{name}.fnt', encoding='utf-8', errors='replace') as lines:
            for line in lines:
                if line.startswith('char '):
                    v = {k: int(n) for k, n in re.findall(r'(\w+)=(-?\d+)', line)}
                    self.letters[v['id']] = v
        self.alpha = np.asarray(Image.open(f'{folder}/fonts/{name}_0.tga').convert('RGBA'))[..., 3]
        capital = self.letters[ord('H')]
        self.foot, self.scale = capital['yoffset'] + capital['height'] - 1, CAPITALS * EM / (capital['height'] - 1)

    def draw(self, code, pen):
        """The outline of one letter, in font units above the line it stands on; gives back how far it moves the next one."""
        v = self.letters[code]
        if v['width'] > 0 and v['height'] > 0:
            cut = self.alpha[v['y']:v['y'] + v['height'], v['x']:v['x'] + v['width']]
            cut = Image.fromarray(np.pad(cut, 2))
            fine = np.asarray(cut.resize((cut.width * FINE, cut.height * FINE), Image.BICUBIC)) < 128      # potrace traces what is dark

            def at(p):
                return ((p.x / FINE - 2 + v['xoffset']) * self.scale, (self.foot - v['yoffset'] - (p.y / FINE - 2)) * self.scale)

            for curve in potrace.Bitmap(fine).trace(turdsize=FINE * FINE // 2, alphamax=.9, opttolerance=.6):
                pen.moveTo(at(curve.start_point))
                for s in curve.segments:
                    if s.is_corner:
                        pen.lineTo(at(s.c))
                        pen.lineTo(at(s.end_point))
                    else:
                        pen.curveTo(at(s.c1), at(s.c2), at(s.end_point))
                pen.closePath()
        return round(v['xadvance'] * self.scale)


def build(path, name, like, glyphs, licence):
    """`glyphs`: code -> (outline, advance). `like`: the font it stands in for, whose line box it takes."""
    names = {code: '.notdef' if code == 0 else f'u{code:04X}' for code in glyphs}
    font = FontBuilder(EM, isTTF=True)
    font.setupGlyphOrder([names[c] for c in sorted(glyphs)])
    font.setupCharacterMap({c: n for c, n in names.items() if c})
    font.setupGlyf({names[c]: g for c, (g, _) in glyphs.items()})
    left = font.font['glyf']
    font.setupHorizontalMetrics({names[c]: (a, getattr(left[names[c]], 'xMin', 0)) for c, (_, a) in glyphs.items()})

    def ems(table, *fields):
        return {field: round(getattr(like[table], field) * EM / like['head'].unitsPerEm) for field in fields}
    font.setupHorizontalHeader(**ems('hhea', 'ascent', 'descent', 'lineGap'))
    font.setupNameTable({'familyName': name, 'styleName': 'Regular', 'uniqueFontIdentifier': name, 'fullName': name,
                         'psName': name.replace(' ', ''), 'version': 'Version 1.0', 'licenseDescription': licence})
    font.setupOS2(**ems('OS/2', 'sTypoAscender', 'sTypoDescender', 'sTypoLineGap', 'usWinAscent', 'usWinDescent'))
    font.setupPost()
    font.save(path)


def outline(draw):
    pen = TTGlyphPen(None)
    advance = draw(Cu2QuPen(pen, .6, reverse_direction=False))
    return pen.glyph(), advance


def box(pen):
    pen.moveTo((100, 0))
    for corner in (100, 200), (300, 200), (300, 0):
        pen.lineTo(corner)
    pen.closePath()
    return MARK_WIDTH


def borrowed(font, size, only=None):
    """The letters of a font at another size, as `build` wants them; `only`: these and no others."""
    letters, widths, scale = font.getGlyphSet(), font['hmtx'], size * EM / font['head'].unitsPerEm

    def one(name):
        flat = DecomposingRecordingPen(letters)
        letters[name].draw(flat)
        pen = TTGlyphPen(None)
        flat.replay(TransformPen(pen, (scale, 0, 0, scale, 0, 0)))
        return pen.glyph(), round(widths[name][0] * scale)
    if only:
        return {ord(c): one(font.getBestCmap()[ord(c)]) for c in only}
    return {0: one('.notdef'), **{code: one(name) for code, name in font.getBestCmap().items()}}


def dd2_font(bundles, bundle, name):
    """One of DD2's fonts: its description there, and the letters in it."""
    for thing in UnityPy.load(f'{bundles}/{bundle}').objects:
        if thing.type.name == 'Font':
            tree = thing.read_typetree()
            if tree['m_Name'] == name:
                return tree, TTFont(BytesIO(bytes(b & 255 for b in tree['m_FontData'])))
    raise LookupError(f'no font {name} in {bundle}')


def pack(bundles, folder, out):
    """The two fonts in a bundle of their own."""
    bundle = UnityPy.load(f'{bundles}/{FONTS}').file
    cab = next(iter(bundle.files.values()))
    objects = cab.objects
    engine = next(i for i, e in enumerate(cab.externals, 1) if e.path.startswith('Library/'))    # the only other file they need
    cab.externals = [cab.externals[engine - 1]]

    def from_engine(pointer):
        return {'m_FileID': 1, 'm_PathID': pointer['m_PathID']}

    keep, container, preload = {1}, [], []
    for number, thing in list(objects.items()):
        tree = thing.read_typetree() if thing.type.name == 'Font' else None
        if tree is None or tree['m_Name'] not in PLACES:
            continue
        name, bundle_of, stands_for = PLACES[tree['m_Name']]
        like, _ = dd2_font(bundles, bundle_of, stands_for)
        with open(f'{folder}/{name}.ttf', 'rb') as letters:
            data = letters.read()
        tree.update(m_Name=name, m_FontNames=[f'Darkest {name.capitalize()}'], m_FontData=list(data),
                    **{field: like[field] for field in ('m_FontSize', 'm_LineSpacing', 'm_Ascent', 'm_Descent')})
        thing.save_typetree(tree)
        material = objects[tree['m_DefaultMaterial']['m_PathID']]
        paint = material.read_typetree()
        shader = paint['m_Shader'] = from_engine(paint['m_Shader'])
        material.save_typetree(paint)
        parts = [tree['m_Texture']['m_PathID'], tree['m_DefaultMaterial']['m_PathID'], number]
        keep.update(parts)
        container.append((f'assets/letters/{name}.ttf', {'preloadIndex': len(preload), 'preloadSize': 4,
                                                         'asset': {'m_FileID': 0, 'm_PathID': number}}))
        preload += [{'m_FileID': 0, 'm_PathID': part} for part in parts] + [shader]
    for number in list(objects):
        if number not in keep:
            del objects[number]
    index = objects[1].read_typetree()
    index.update(m_Name='letters.bundle', m_AssetBundleName='letters.bundle', m_Dependencies=[], m_PreloadTable=preload, m_Container=container)
    objects[1].save_typetree(index)
    # No two open bundles may hold a file of the same name.
    bundle.files = {'CAB-' + hashlib.md5(b'letters.bundle').hexdigest(): cab}
    with open(out, 'wb') as file:
        file.write(bundle.save(packer='lz4'))


def main(dd1, open_letters, bundles, out):
    texts, headings = (dd2_font(bundles, *PLACES[name][1:])[1] for name in ('NDDunkelTest-Bold', 'NDDunkelD-Bold'))
    # Ubuntu has no arrow; DD2's text letters (Alegreya, an open font as well) have one.
    more = {**borrowed(texts, 1.1, only='\N{RIGHTWARDS ARROW}'), MARK: outline(box)}
    build(f'{out}/body.ttf', 'Darkest Body', texts, {**borrowed(TTFont(f'{open_letters}/Ubuntu-Regular.ttf'), BODY_SIZE), **more},
          'Ubuntu, under the Ubuntu Font Licence 1.0, drawn smaller and renamed.')

    # The largest pictures hold the plain letters; the accents and typographic marks are in the next smaller ones.
    glyphs = {**borrowed(TTFont(f'{open_letters}/Ubuntu-Bold.ttf'), 1.02), **more}
    for sheet in (Sheet(dd1, 'dwarvenaxe-l'), Sheet(dd1, 'dwarvenaxe-xl')):
        for code in sheet.letters:
            glyphs[code] = outline(lambda pen: sheet.draw(code, pen))
    build(f'{out}/heading.ttf', 'Darkest Heading', headings, glyphs,
          "Traced from the owner's Darkest Dungeon; not to be passed on.")
    pack(bundles, out, f'{out}/letters.bundle')


if __name__ == '__main__':
    main(*sys.argv[1:])
