"""Pieces made ready for the game, and where their papers lie on the page."""
import cv2
import numpy as np

import paths  # noqa: F401
import paint
import soft  # noqa: F401
from forms import smooth, unit

FINE = ()                                                # (how a name starts, how finely it is painted against the others)


def fine(name):
    return next((f for start, f in FINE if name.startswith(start)), 1.)


def ready(piece):
    """Points as the game wants them: split where paper or shading parts, with both normals and four bones."""
    n = len(piece.P)
    if 'uv' in piece.extra:
        P, st, F, N, T, source = piece.P, piece.st, piece.F, piece.extra['normals'], piece.extra['tangents'], np.arange(n)
    else:
        P, st, F, N, T, source = smooth(piece)
    inside = piece.extra.get('inside')
    side = np.zeros(len(F), int)
    if inside is not None:
        deep = (source[F] >= inside).sum(1)
        side = (deep == 3).astype(int)
    if 'charts' in piece.extra:
        side = piece.extra['charts'] * 1
    elif 'uv' in piece.extra or inside is None:
        side = _islands(F, st) if 'uv' in piece.extra else side
    # a point belongs to one chart only
    key = np.column_stack([F.reshape(-1), np.repeat(side, 3)])
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    pick = F.reshape(-1)[first]
    return dict(P=P[pick], st=st[pick], F=back.reshape(-1, 3), N=N[pick], T=T[pick], bones=[piece.bones[source[i]] for i in pick],
                chart=np.repeat(side, 3)[first], uv=piece.extra['uv'][source[pick]] if 'uv' in piece.extra else None, piece=piece)


def _islands(faces, st):
    parent = np.arange(faces.max() + 1)

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    _, same = np.unique(np.round(st, 4), axis=0, return_inverse=True)
    same = same.reshape(-1)
    parent = np.arange(same.max() + 1)
    for f in same[faces]:
        a = root(f[0])
        for k in f[1:]:
            parent[root(k)] = a
    roots = np.array([root(i) for i in same[faces[:, 0]]])
    return np.unique(roots, return_inverse=True)[1].reshape(-1)


CELL = 4                    # dots of the page to one square of the plan its charts are fitted on


def fitted(shapes, width, height, gap=2):
    """Places for charts on the page, or None: each goes as far up as its own outline lets it, small ones into the gaps of large ones.
    shapes: for each chart its triangles in dots, from (0, 0) on."""
    w, h = width // CELL, height // CELL
    masks = []
    for tri in shapes:
        high = tri.reshape(-1, 2).max(0)
        size = np.ceil((high + 2 * gap + 2) / CELL).astype(int) + 1
        m = np.zeros((size[1] * CELL, size[0] * CELL), np.uint8)
        cv2.fillPoly(m, list(np.round((tri + gap + 1) * 16).astype(np.int32)), 1, cv2.LINE_8, 4)
        for t in np.round((tri + gap + 1) * 16).astype(np.int32):
            cv2.polylines(m, [t], True, 1, 1, cv2.LINE_8, 4)
        m = cv2.dilate(m, np.ones((2 * gap + 1, 2 * gap + 1), np.uint8))
        masks.append(m.reshape(size[1], CELL, size[0], CELL).max((1, 3)))
    if sum(int(m.sum()) for m in masks) > w * h:
        return None
    taken = np.zeros((h, w), np.float32)
    out = np.zeros((len(shapes), 2), int)
    for i in sorted(range(len(shapes)), key=lambda k: -(masks[k].shape[0] * 3 + masks[k].shape[1]) * 1e3 - masks[k].sum()):
        m = masks[i]
        if m.shape[0] > h or m.shape[1] > w:
            return None
        clash = cv2.matchTemplate(taken, m.astype(np.float32), cv2.TM_CCORR)
        free = np.argwhere(clash < .5)
        if not len(free):
            return None
        y, x = free[np.argmin(free[:, 1] * h * 0 + free[:, 0] * 1. * w + free[:, 1])] if m.shape[0] > 12 else free[np.argmin(free[:, 0] * w + free[:, 1])]
        taken[y:y + m.shape[0], x:x + m.shape[1]] += m
        out[i] = x * CELL + gap, y * CELL + gap
    return out


def worth(parts, corners, kinds):
    """How finely each chart is worth painting: less where hardly any light gets in, for nobody sees it either."""
    points, normals, where = {}, {}, {}
    dice = np.random.default_rng(5)
    for i, (p, k) in enumerate(zip(parts, kinds)):
        for c in np.unique(p['chart']):
            f = p['F'][p['chart'][p['F'][:, 0]] == c]
            a = np.linalg.norm(np.cross(p['P'][f[:, 1]] - p['P'][f[:, 0]], p['P'][f[:, 2]] - p['P'][f[:, 0]]), axis=1) + 1e-9
            t = f[dice.choice(len(f), 24, p=a / a.sum())]
            b = dice.dirichlet((1, 1, 1), 24)[:, :, None]
            points.setdefault(k, []).append((p['P'][t] * b).sum(1))
            normals.setdefault(k, []).append(unit((p['N'][t] * b).sum(1)))
            where.setdefault(k, []).append((i, c))
    for p in parts:
        p['worth'] = {}
    for k in points:
        sky = paint.openness(np.concatenate(points[k]), np.concatenate(normals[k]), corners[k]).reshape(-1, 24)
        for (i, c), s in zip(where[k], np.quantile(sky, .8, axis=1)):
            much = float(np.clip(.35 + 1.5 * s, .4, 1.))
            piece = parts[i]['piece']
            if piece.name.startswith('shield') and 'frame' in piece.extra:                      # its back is seen by herself only
                n = parts[i]['N'][parts[i]['chart'] == c].mean(0) @ piece.extra['frame'][0]
                much *= .6 if n[2] < -.4 else 1.
            parts[i]['worth'][c] = much


LIMITS = 7., 13., 7                              # from how many dots a centimetre to how many, and how often it tries


def laid_out(parts, width, height, say=None):
    """uv in dots of the page for every point: as fine as the page allows, all in one measure."""
    charts = []
    for i, p in enumerate(parts):
        for c in np.unique(p['chart']):
            mine = p['chart'] == c
            st = p['st'][mine]
            much = fine(p['piece'].name) * p.get('worth', {}).get(c, 1.)
            if p['piece'].extra.get('inside') is not None and c == 1:
                much = min(much, fine(p['piece'].name) * .42)
            tri = p['st'][p['F'][p['chart'][p['F'][:, 0]] == c]] - st.min(0)
            charts.append((i, mine, st.min(0), much, tri))
    few, many, found = LIMITS[0], LIMITS[1], None
    for _ in range(LIMITS[2]):
        middle = (few + many) / 2
        places = fitted([tri * much * middle for *_, much, tri in charts], width, height)
        if places is None:
            many = middle
        else:
            few, found = middle, (middle, places)
        if say:
            say(f'  {middle:.2f} dots a centimetre:', 'too many' if places is None else 'fits')
    dots, places = found
    for p in parts:
        p['page'] = np.zeros((len(p['P']), 2))
    for (i, mine, low, much, _), at in zip(charts, places):
        parts[i]['step'] = min(parts[i].get('step', 9.), 1 / (much * dots))
        parts[i]['page'][mine] = (parts[i]['st'][mine] - low) * much * dots + at + 1
    return dots
