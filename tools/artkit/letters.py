"""The lettering of the mod's pages: DD1's own headings, traced from its pictures into a font of any size, and the open
Ubuntu letters DD1 writes its texts in.

    python letters.py <DD1 folder> <folder with Ubuntu-Regular.ttf> <folder to write>

DD1 keeps its headings (Dwarven Axe) as pictures of fixed size. `heading.ttf` holds their outlines; `body.ttf` is Ubuntu,
drawn a little smaller so a text takes the room it had. Both get the line box of the DD2 font they stand in for, so nothing
moves up or down on a page. The headings are DD1's: they stay on the owner's machine, out of the repository.
"""
import re
import sys

import numpy as np
import potrace
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from PIL import Image

EM = 1000
CAPITALS = .78                              # height of a capital in ems: DD2's heading letters have .70, but are half as wide again
FINE = 8                                    # the pictures are enlarged this much before they are traced
HEADING_LINE, BODY_LINE = (1.0, -.2), (.9, -.3)     # NDDunkelD-Bold's and AlegreyaSans-Regular's line boxes
BODY_SIZE = .93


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


def build(path, name, line, glyphs, licence):
    """`glyphs`: code → (outline, advance)."""
    names = {code: '.notdef' if code == 0 else f'u{code:04X}' for code in glyphs}
    font = FontBuilder(EM, isTTF=True)
    font.setupGlyphOrder([names[c] for c in sorted(glyphs)])
    font.setupCharacterMap({c: n for c, n in names.items() if c})
    font.setupGlyf({names[c]: g for c, (g, _) in glyphs.items()})
    left = font.font['glyf']
    font.setupHorizontalMetrics({names[c]: (a, getattr(left[names[c]], 'xMin', 0)) for c, (_, a) in glyphs.items()})
    up, down = round(line[0] * EM), round(line[1] * EM)
    font.setupHorizontalHeader(ascent=up, descent=down)
    font.setupNameTable({'familyName': name, 'styleName': 'Regular', 'uniqueFontIdentifier': name, 'fullName': name,
                         'psName': name.replace(' ', ''), 'version': 'Version 1.0', 'licenseDescription': licence})
    font.setupOS2(sTypoAscender=up, sTypoDescender=down, usWinAscent=up, usWinDescent=-down, sTypoLineGap=0)
    font.setupPost()
    font.save(path)


def outline(draw):
    pen = TTGlyphPen(None)
    advance = draw(Cu2QuPen(pen, .6, reverse_direction=False))
    return pen.glyph(), advance


def borrowed(font, size, lift=0):
    """The letters of a whole font at another size, as `build` wants them."""
    letters, widths, scale = font.getGlyphSet(), font['hmtx'], size * EM / font['head'].unitsPerEm

    def one(name):
        flat = DecomposingRecordingPen(letters)
        letters[name].draw(flat)
        pen = TTGlyphPen(None)
        flat.replay(TransformPen(pen, (scale, 0, 0, scale, 0, lift)))
        return pen.glyph(), round(widths[name][0] * scale)
    return {0: one('.notdef'), **{code: one(name) for code, name in font.getBestCmap().items()}}


def main(dd1, open_letters, out):
    ubuntu = TTFont(f'{open_letters}/Ubuntu-Regular.ttf')
    build(f'{out}/body.ttf', 'Darkest Body', BODY_LINE, borrowed(ubuntu, BODY_SIZE),
          'Ubuntu, under the Ubuntu Font Licence 1.0, drawn smaller and renamed.')

    # The largest pictures hold the plain letters; the accents and typographic marks are in the next smaller ones.
    glyphs = borrowed(TTFont(f'{open_letters}/Ubuntu-Bold.ttf'), 1.02)
    for sheet in (Sheet(dd1, 'dwarvenaxe-l'), Sheet(dd1, 'dwarvenaxe-xl')):
        for code in sheet.letters:
            glyphs[code] = outline(lambda pen: sheet.draw(code, pen))
    build(f'{out}/heading.ttf', 'Darkest Heading', HEADING_LINE, glyphs, "Traced from the owner's Darkest Dungeon; not to be passed on.")


if __name__ == '__main__':
    main(*sys.argv[1:])
