"""Cloth: a sheet over two numbers, with folds pressed into it where lines are drawn."""
import numpy as np
from scipy.spatial import cKDTree

import paths  # noqa: F401
from forms import lined, sheet, unit
from paint import Canvas


def pressed(piece, strokes, depth, wide=1.0, swell=.45, loop=None):
    """Folds: cloth goes in along every stroke that was drawn on it, and swells beside it."""
    if not strokes:
        return piece
    spots, much = [], []
    for line, w in strokes:
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
        at = np.linspace(0, far[-1], max(3, int(far[-1] / .4)))
        spots.append(np.stack([np.interp(at, far, line[:, k]) for k in range(2)], 1))
        much.append(np.sin(np.linspace(.12, np.pi - .12, len(at))) ** .5 * min(1.4, .5 + w))
    spots, much = np.concatenate(spots), np.concatenate(much)
    if loop:
        spots, much = np.concatenate([spots, spots + [loop, 0], spots - [loop, 0]]), np.tile(much, 3)
    d, i = cKDTree(spots).query(piece.st)
    move = depth * much[i] * (-np.exp(-(d / wide) ** 2) + swell * np.exp(-((d - 2.0 * wide) / wide) ** 2))
    normal = np.zeros_like(piece.P)
    for k in range(3):
        np.add.at(normal, piece.F[:, k], piece.normals)
    _, back = np.unique(np.round(piece.P, 3), axis=0, return_inverse=True)
    back = back.reshape(-1)
    total = np.zeros((back.max() + 1, 3))
    np.add.at(total, back, normal)
    even = np.zeros(back.max() + 1)
    np.maximum.at(even, back, -move)
    both = np.zeros(back.max() + 1)
    np.add.at(both, back, move)
    count = np.bincount(back)
    piece.P = piece.P + unit(total[back]) * (both / count)[back][:, None]
    return piece


def cloth(name, base, s, t, paint, draw=None, depth=.6, wide=1.0, loop=None, flip=False, seed=1, inside=None, swell=.45):
    """A sheet with folds: draw(canvas) says where they are."""
    s, t = np.asarray(s, float), np.asarray(t, float)
    canvas = Canvas((s.min() - .5, t.min() - .5), (s.max() + .5, t.max() + .5), seed)
    if draw:
        draw(canvas)
    piece = sheet(name, base, s, t, paint, around=loop is not None, flip=flip, canvas=canvas)
    pressed(piece, canvas.done, depth, wide, swell, loop)
    return lined(piece, inside) if inside else piece


