"""Pictures of things as the game will show them: from the expedition's camera, 100 pixels to a unit, feet on row 680."""
import numpy as np
from PIL import Image, ImageDraw

import look
import soft

EYE = np.array([0., 4.5, -23.])


def project(points, x=0., scale=1.):
    """The expedition's picture (1920x720) of world points, for a camera whose anchor sees x."""
    p = np.asarray(points, float) - EYE - [x, 0, 0]
    z = p[:, 2]
    f = 2300 * scale
    return np.column_stack([p[:, 0] / z * f, -p[:, 1] / z * f, z, 1 / z])


def shows(m, x=0.):
    """Which triangles of a mesh look at the viewer: the game leaves out the others."""
    corner = m.points[m.faces]
    flat = np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0])
    return ((EYE + [x, 0, 0] - corner.mean(1)) * flat).sum(1) > 0


def shot(thing, width=420, height=460, ground=(58, 52, 50), back=(92, 96, 104), light=None, ruler=True, big=2, floor=60, strict=False, full=False):
    """thing in front of a plain wall; ruler: a grey hero of 2.8 beside it; strict: without what looks away, as the game draws it;
    full: `big` times as large, to look at it closely."""
    w, h = width * big, height * big
    base = h - floor * big
    picture = soft.Picture(w, h)
    firsts = []
    for m in thing.meshes:
        v = project(m.points, scale=big)
        # row 680 is where a point at (0,0,0) lands: 450 below the horizon
        v[:, 0] += w / 2
        v[:, 1] += base - 450 * big
        firsts.append(picture.draw(v, np.where(shows(m)[:, None], m.faces, 0) if m.paint.ink or strict else m.faces))
    colour = np.zeros((h, w, 3), np.float32) + np.array(back, np.float32) / 255
    colour[base - 40 * big:] = np.array(ground, np.float32) / 255
    if ruler:
        half, tall = int(.33 * 100 * big), int(2.8 * 100 * big)
        x = int(w * .5 - 1.65 * 100 * big)
        colour[base - tall:base, max(0, x - half):x + half] = .42
    lamp = np.array([-.45, .62, -.64]) if light is None else np.asarray(light)
    for first, m in zip(firsts, thing.meshes):
        mine = (picture.face >= first) & (picture.face < first + len(m.faces))
        if not mine.any():
            continue
        t = m.faces[picture.face[mine] - first]
        b = picture.bary[mine][:, :, None]
        uv = (m.uv[t] * b).sum(1)
        n = (m.normals[t] * b).sum(1)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        tx = look.texture(m.paint.reader)
        s, ty, ox, oy = m.paint.tiling
        c = soft.sample(tx, uv[:, 0] * s + ox, uv[:, 1] * ty + oy)
        shade = .8 + .45 * np.clip(n @ lamp, 0, 1)
        rgb = c[:, :3] * np.array(m.paint.tint, np.float32) * shade[:, None] * 1.45
        if m.paint.cut:
            rgb = np.where(c[:, 3:] < .4, colour[mine], rgb)
        colour[mine] = rgb
    out = Image.fromarray((colour.clip(0, 1) * 255).astype(np.uint8))
    return out if full else out.resize((width, height), Image.BOX)


def page(out, columns, things, **how):
    """things: (words, Thing)"""
    cells = []
    for words, t in things:
        low, high = t.box
        cells.append((f"{words} {high[0] - low[0]:.1f}x{high[1] - low[1]:.1f}x{high[2] - low[2]:.1f}", shot(t, **how)))
    w, h = cells[0][1].size
    rows = (len(cells) + columns - 1) // columns
    sheet = Image.new('RGB', (columns * (w + 4), rows * (h + 16)), (40, 0, 40))
    pen = ImageDraw.Draw(sheet)
    for i, (words, image) in enumerate(cells):
        x, y = i % columns * (w + 4), i // columns * (h + 16)
        sheet.paste(image, (x, y + 14))
        pen.text((x + 2, y + 1), words, fill=(255, 240, 90))
    sheet.save(out)
    return sheet.size
