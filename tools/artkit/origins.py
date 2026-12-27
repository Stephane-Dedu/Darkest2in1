"""Finds which of DD2's models a painted place was put together from.

The places were baked into a few merged shapes; the list of what stands where was lost with the baker. This finds it
again: for every triangle of a place the model, the triangle there and the paint coordinates it had before it was baked.

    python origins.py <packs> <pack> <file.gltf> <bundle[,bundle…]>
"""
import sys
import time

import numpy as np
from scipy.spatial import cKDTree

import bundles

SETS = {'dd2_city': ('biome_city_assets', 'biome_common_assets'), 'dd2_farm': ('biome_farm_assets', 'biome_common_assets'),
        'dd2_forest': ('biome_forest_assets', 'biome_common_assets'), 'dd2_coast': ('biome_coast_assets', 'biome_common_assets')}


class Model:
    """One painted part of a prefab."""

    def __init__(self, prefab, number, name, points, uv, faces, paint, normals=None):
        self.prefab, self.number, self.name, self.paint = prefab, number, name, paint
        self.points, self.uv, self.faces = np.asarray(points, float), np.asarray(uv, float), np.asarray(faces, np.int64)
        self.normals = normals
        self.centres = self.points[self.faces].mean(1)
        self.size = float(np.ptp(self.points[np.unique(self.faces)], axis=0).max())


def hinges(points, faces):
    """Pairs of triangles with a common edge: the four corners (p, q, a, b) of (p, q, a) and (q, p, b), and the triangles."""
    _, same = np.unique(np.round(points / 2e-4), axis=0, return_inverse=True)
    f = same.reshape(-1)[faces]
    n = f.max() + 1
    start, end = f[:, [0, 1, 2]].reshape(-1), f[:, [1, 2, 0]].reshape(-1)
    third = faces[:, [2, 0, 1]].reshape(-1)
    first, second = faces[:, [0, 1, 2]].reshape(-1), faces[:, [1, 2, 0]].reshape(-1)
    of = np.repeat(np.arange(len(faces)), 3)
    key, back = start * n + end, end * n + start
    order = np.argsort(key)
    at = np.searchsorted(key[order], back)
    at[at == len(key)] = 0
    other = order[at]
    good = (key[other] == back) & (start < end) & (start != end)
    i, j = np.flatnonzero(good), other[good]
    return np.column_stack([first[i], second[i], third[i], third[j]]), np.column_stack([of[i], of[j]])


def shapes(points, four):
    """The form of a hinge whatever its size: its five other lengths over the common edge; and how far it is from flat."""
    p, q, a, b = (points[four[:, k]] for k in range(4))
    edge = np.maximum(np.linalg.norm(q - p, axis=1), 1e-9)
    form = np.column_stack([np.linalg.norm(u - v, axis=1) / edge for u, v in ((p, a), (q, a), (p, b), (q, b), (a, b))])
    bent = np.abs(np.einsum('ij,ij->i', np.cross(q - p, a - p), b - p)) / edge ** 3
    return form, edge, bent


# The four ways to name the corners of the same hinge: as it is, from its other triangle, and both in a mirror.
NAMES = ((0, 1, 2, 3), (1, 0, 3, 2), (1, 0, 2, 3), (0, 1, 3, 2))
FORMS = ((0, 1, 2, 3, 4), (3, 2, 1, 0, 4), (1, 0, 3, 2, 4), (2, 3, 0, 1, 4))


def library(*names, skip=('CombinedM', 'COLLISION')):
    """Every painted part of every prefab in the bundles; the same shape under several names once."""
    models, known = [], set()
    for name in names:
        b = bundles.Bundles(name)
        for prefab in sorted(b.roots, key=lambda n: ('node' in n, n)):
            if any(s in prefab for s in skip):
                continue
            try:
                parts = b.parts(prefab)
            except Exception:  # noqa: BLE001  a prefab of effects has nothing to draw
                continue
            for number, (part, points, uv, normals, faces, paint, _) in enumerate(parts):
                if uv is None or not len(faces) or paint is None or paint[1] is None:
                    continue
                edge = points[faces[0]] - points[faces[0]].mean(0)
                key = (len(points), len(faces), paint[1].path_id, tuple(np.round(np.linalg.norm(edge, axis=1), 3)))
                if key in known:
                    continue
                known.add(key)
                models.append(Model(prefab, number, part, points, uv, faces, paint, normals))
    return models


class Finder:
    def __init__(self, models):
        self.models = models
        four, form, edge, model = [], [], [], []
        for i, m in enumerate(models):
            h, _ = hinges(m.points, m.faces)
            if not len(h):
                continue
            f, e, bent = shapes(m.points, h)
            good = (bent > .012) & (e > 1e-3) & (f.max(1) < 12)
            four.append(h[good])
            form.append(f[good])
            edge.append(e[good])
            model.append(np.full(good.sum(), i))
        self.four, self.form, self.model = np.concatenate(four), np.concatenate(form), np.concatenate(model)
        self.edge = np.concatenate(edge)
        self.tree = cKDTree(np.log(self.form))

    def find(self, points, faces, say=print, least=6, patience=45., longest=1200., loose=.022):
        """For every triangle the model's number (-1: unknown), its triangle there and the paint coordinates of its corners."""
        count, began = len(faces), time.time()
        t3 = points[faces]
        here = cKDTree(t3.mean(1))
        model, face, uv = np.full(count, -1), np.full(count, -1), np.zeros((count, 3, 2))
        four, both = hinges(points, faces)
        form, edge, bent = shapes(points, four)
        good = (bent > .015) & (edge > .02) & (form.max(1) < 10)
        four, both, form, edge, bent = four[good], both[good], np.log(form[good]), edge[good], bent[good]
        rare = self.tree.query_ball_point(form, loose, return_length=True) + 1
        size = edge * np.exp(form.max(1))
        order = np.argsort(np.log(rare) - 1.5 * np.log(size))
        placed, last, tried = [], time.time(), 0
        for h in order:
            if (model[both[h]] >= 0).any():
                continue
            if time.time() - last > patience or time.time() - began > longest:
                break
            tried += 1
            best, seen = None, 0
            for names, forms_ in zip(NAMES, FORMS):
                near = self.tree.query_ball_point(form[h][list(forms_)], loose)
                if len(near) > 600:
                    continue
                mine = points[four[h][list(names)]]
                order_ = sorted(near, key=lambda n: np.abs(self.tree.data[n] - form[h][list(forms_)]).max())
                for n in order_:
                    if not .05 < edge[h] / self.edge[n] < 60:
                        continue
                    got = self._place(t3, here, mine, self.models[self.model[n]], self.four[n], model)
                    seen += 1
                    if got is not None and (best is None or got[0] > best[0]):
                        best = got + (self.model[n],)
                        if got[0] > 40:
                            break
                if best is not None and best[0] > 40:
                    break
            if best is None or best[0] < least:
                continue
            n, matrix, rows, theirs, paint, m = best
            model[rows], face[rows], uv[rows] = m, theirs, paint
            placed.append((m, matrix, n))
            last = time.time()
            if say and n > 60:
                size = np.linalg.norm(matrix[:3, :3], axis=0)
                say(f'{(model >= 0).mean():6.1%} {self.models[m].prefab} / {self.models[m].name}: {n} of {len(self.models[m].faces)}, '
                    f'x{size[0]:.3f} {size[1]:.3f} {size[2]:.3f}{" mirrored" if np.linalg.det(matrix[:3, :3]) < 0 else ""}')
        if say:
            say(f'{len(placed)} models placed, {tried} hinges tried, {time.time() - began:.0f} s')
        return model, face, uv, placed

    def _place(self, t3, here, mine, m, theirs, taken):
        """Lay the whole model where four of its corners would be; better the fit from what agrees, twice."""
        a = np.column_stack([m.points[theirs], np.ones(4)])
        try:
            matrix = np.linalg.solve(a, mine).T
        except np.linalg.LinAlgError:
            return None
        stretch = np.linalg.svd(matrix[:, :3], compute_uv=False)
        if stretch[2] < .3 * stretch[0]:
            return None
        found, reach = None, None
        for step in range(4):
            there = m.points @ matrix[:, :3].T + matrix[:, 3]
            centre = there[m.faces].mean(1)
            near = max(3e-3, 5e-4 * stretch[0] * m.size) * (2.2 if step == 0 else 1.)
            pick = np.arange(len(centre))
            if step == 0:
                # near the four corners the first guess is good, far away it is not yet
                far = np.linalg.norm(centre - mine.mean(0), axis=1)
                pick = np.flatnonzero(far < 5 * np.linalg.norm(mine - mine.mean(0), axis=1).max())
            d, row = here.query(centre[pick], distance_upper_bound=near)
            ok = np.isfinite(d)
            ok[ok] &= taken[row[ok]] < 0
            if ok.sum() < 2:
                return None
            f, rows = pick[ok], row[ok]
            corners = there[m.faces[f]]
            far = np.linalg.norm(t3[rows][:, :, None] - corners[:, None], axis=3)
            which = far.argmin(2)
            good = (far.min(2) < near * 1.8).all(1) & (np.sort(which, 1) == [0, 1, 2]).all(1)
            if good.sum() < 2:
                return None
            f, rows, which = f[good], rows[good], which[good]
            index = np.take_along_axis(m.faces[f], which, 1)
            if found is not None and step > 1 and len(rows) <= found:
                break
            found = len(rows)
            x, y = m.points[index].reshape(-1, 3), t3[rows].reshape(-1, 3)
            x1 = np.column_stack([x, np.ones(len(x))])
            if np.linalg.matrix_rank(x1 - x1.mean(0), tol=1e-3 * max(m.size, .1)) >= 3:
                matrix = np.linalg.lstsq(x1, y, rcond=None)[0].T
            elif step:
                break
        rows, first = np.unique(rows, return_index=True)
        whole = np.eye(4)
        whole[:3] = matrix
        return len(rows), whole, rows, f[first], m.uv[index[first]]

    def fill(self, points, faces, found, say=print):
        """Triangles that were cut when the place was put together: each lies inside one of a placed model's."""
        model, face, uv, placed = found
        left = np.flatnonzero(model < 0)
        t3 = points[faces]
        low, high, facing = t3.min(1), t3.max(1), np.cross(t3[:, 1] - t3[:, 0], t3[:, 2] - t3[:, 0])
        total = 0
        for m, matrix, _ in placed:
            if not len(left):
                break
            shape = self.models[m]
            there = shape.points @ matrix[:3, :3].T + matrix[:3, 3]
            t = there[shape.faces]
            normal = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
            if np.linalg.det(matrix[:3, :3]) < 0:
                normal = -normal
            area = np.linalg.norm(normal, axis=1)
            keep = area > 1e-8
            t, normal, which = t[keep], normal[keep] / area[keep, None], np.flatnonzero(keep)
            lo, hi = t.min((0, 1)) - .02, t.max((0, 1)) + .02
            near = left[((low[left] >= lo) & (high[left] <= hi)).all(1)]
            if not len(near):
                continue
            tl, th = t.min(1) - 5e-3, t.max(1) + 5e-3
            done = []
            for row in near:
                p = t3[row]
                box = np.flatnonzero((tl <= low[row]).all(1) & (th >= high[row]).all(1))
                if not len(box):
                    continue
                off = np.abs((normal[box] @ p.T) - np.einsum('ij,ij->i', normal[box], t[box, 0])[:, None]).max(1)
                for i in box[off < 5e-3]:
                    if normal[i] @ facing[row] <= 0:
                        continue
                    b = _bary(t[i], p)
                    if b.min() > -5e-3:
                        model[row], face[row], uv[row] = m, which[i], b @ shape.uv[shape.faces[which[i]]]
                        done.append(row)
                        break
            total += len(done)
            left = np.setdiff1d(left, done)
        if say:
            say(f'{(model >= 0).mean():6.1%} with {total} cut triangles')
        return model, face, uv, placed


def _bary(t, p):
    """Weights of the points p in the triangle t."""
    e1, e2, r = t[1] - t[0], t[2] - t[0], p - t[0]
    d11, d12, d22 = e1 @ e1, e1 @ e2, e2 @ e2
    r1, r2 = r @ e1, r @ e2
    det = d11 * d22 - d12 * d12
    v, w = (d22 * r1 - d12 * r2) / det, (d11 * r2 - d12 * r1) / det
    return np.column_stack([1 - v - w, v, w])


def solids(place):
    """Everything baked in a place as one shape: points, triangles, paint coordinates, and which part each triangle is of."""
    points, faces, uv, part, first = [], [], [], [], 0
    for i, p in enumerate(place.parts):
        if p.uv is None or not p.image or p.name.split('.')[1] not in ('Baked', 'Hearth'):
            continue
        points.append(p.points)
        uv.append(p.uv)
        faces.append(p.faces + first)
        part.append(np.full(len(p.faces), i))
        first += len(p.points)
    return np.concatenate(points), np.concatenate(faces), np.concatenate(uv), np.concatenate(part)


if __name__ == '__main__':
    from place import Place
    packs, pack, file = sys.argv[1:4]
    began = time.time()
    models = library(*(sys.argv[4].split(',') if len(sys.argv) > 4 else SETS[pack]))
    finder = Finder(models)
    print(f'{len(models)} painted parts, {len(finder.edge)} hinges, {time.time() - began:.0f} s')
    points, faces, _, _ = solids(Place(packs, pack, file))
    print(f'{file}: {len(faces)} triangles')
    found = finder.fill(points, faces, finder.find(points, faces))
    print(f'known: {(found[0] >= 0).mean():.1%}, {time.time() - began:.0f} s')
