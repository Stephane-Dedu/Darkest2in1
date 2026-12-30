"""What each piece of the Shieldbreaker is painted with: islands of paint of DD2's own heroes, and the colours of others.

A wardrobe is a list of islands (hero, number, how): a trouser leg is painted by trouser legs, a scarf by scarves. Where an island
lies on its hero is where it is wanted on her, unless the wardrobe says otherwise. sources.py reads them, byhand.py paints.
"""
import cv2
import numpy as np
from scipy.spatial import cKDTree

import byhand
import paint
import palettes
import soft
import sources
from forms import unit


def W(hero, number, **how):
    return hero, number, how


G = lambda f: (f[..., 1] > f[..., 0] * 1.02) & (f[..., 1] > f[..., 2] * 1.5)  # noqa: E731   what is green on an island that is not all green

# colours: whose, and how light (0..255) their lightest places are where the light is full, at the height of her head
COLOURS = {
    'gold': ('flagellant', 3, {}, 126), 'gold_wrap': ('occultist', 10, {}, 108), 'cream': ('plague_doctor', 6, {}, 116), 'foot': ('leper', 0, {}, 135),
    'green': ('plague_doctor', 2, dict(keep=G), 112), 'ribbon': ('plague_doctor', 2, dict(keep=G), 100), 'steel': ('crusader', 9, {}, 145), 'dark_steel': ('vestal', 7, {}, 104),
    'brass': ('man_at_arms_wpn_shield_vanguard', 3, {}, 140), 'leather': ('crusader', 15, {}, 92), 'black_leather': ('leper', 15, {}, 78), 'skin': ('hellion', 9, {}, 86), 'arm': ('hellion', 9, {}, 72),
    'shield': ('runaway', 20, dict(keep=G), 88), 'wood': ('man_at_arms_wpn_shield_bulwark', 1, {}, 84), 'cord': ('plague_doctor', 2, dict(keep=G), 90), 'blade': ('duelist', 18, {}, 150),
}

P = 'duelist_wpn_pauldron'
WARDROBES = {
    'trousers': [W('grave_robber', 2), W('grave_robber', 3), W('jester', 0, box=(0, 0, .5, 1), turn=-12), W('jester', 0, box=(.5, 0, 1, 1), turn=12), W('highwayman', 1, box=(0, 0, .43, 1), turn=-24),
                 W('highwayman', 1, box=(.57, 0, 1, 1), turn=24), W('runaway', 2, out=((.40, .42, .70, .68),)), W('runaway', 3, out=((.05, .60, .42, .95),)), W('abomination_human', 3), W('duelist', 3, box=(.08, .10, .92, .86))],
    'wrap': [W('leper', 7), W('leper', 9), W('leper', 11), W('leper', 12), W('plague_doctor', 4, out=((.15, .1, .4, .9),)), W('vestal', 9), W('bounty_hunter', 5)],
    'bandage': [W('plague_doctor', 6), W('plague_doctor', 7), W('leper', 7), W('leper', 9), W('leper', 11), W('leper', 12), W('bounty_hunter', 5)],
    'scarf': [W('crusader', 8), W('crusader', 11), W('highwayman', 10), W('flagellant', 3, box=(.08, .05, .92, 1)), W('leper', 0, box=(.15, .08, .88, .42))],
    'mask': [W('crusader', 8), W('crusader', 11), W('highwayman', 10), W('flagellant', 3, box=(.2, .1, .8, 1)), W('occultist', 7)],
    'roll': [W('occultist', 7), W('plague_doctor', 5), W('occultist', 10, turn=18), W('vestal', 13, turn=22), W('man_at_arms', 4, box=(.05, 0, .5, 1), turn=-4), W('leper', 9, turn=20)],
    'veil': [W('abomination_human', 0, turn=-14), W('leper', 0), W('leper', 6), W('duelist', 3), W('occultist', 0, box=(.14, .05, .86, 1)), W('plague_doctor', 3)],
    'sash': [W('vestal', 13), W('occultist', 10), W('man_at_arms', 4), W('highwayman', 10), W('flagellant', 3)],
    'tongue': [W('occultist', 8), W('occultist', 9), W('vestal', 10), W('vestal', 8), W('crusader', 7), W('abomination_human', 0, turn=-14)],
    'ribbon': [W('occultist', 8), W('occultist', 9), W('vestal', 13, turn=90), W('occultist', 10, turn=90), W('abomination_human', 0, turn=-14)],
    'belt': [W('crusader', 15), W('grave_robber', 16), W('grave_robber', 20), W('jester', 15), W('leper', 15), W('plague_doctor', 17), W('bounty_hunter', 18), W('bounty_hunter', 19)],
    'hide': [W('bounty_hunter', 18), W('bounty_hunter', 19), W('highwayman', 7), W('highwayman', 8), W('leper', 15), W('occultist', 14), W('occultist', 15), W('jester', 15)],
    'belly': [W('leper', 5, box=(.06, .40, .94, 1.)), W('abomination_beast', 3, box=(.18, .36, .82, .98)), W('abomination_human', 5, box=(0, 0, 1, .6)), W('runaway', 10, box=(0, .4, 1, 1)), W('hellion', 9, box=(0, 0, 1, .42))],
    'calm': [W('abomination_human', 5, box=(0, 0, 1, .45)), W('runaway', 10, box=(0, .45, 1, 1)), W('runaway', 13, box=(0, .4, 1, 1)), W('hellion', 9, box=(0, 0, 1, .36))],
    'skin': [W('abomination_human', 16), W('abomination_human', 17), W('abomination_human', 5, box=(0, 0, 1, .6)), W('hellion', 9, box=(0, 0, 1, .42)), W('runaway', 10, box=(0, .4, 1, 1)), W('abomination_beast', 1), W('abomination_beast', 5)],
    'dome': [W('crusader', 9), W('crusader', 10), W(P + '_antagoniste', 0), W(P + '_intrepide', 0), W('crusader', 14), W('vestal', 7), W('bounty_hunter', 16)],
    'plate': [W(P + '_antagoniste', 0), W(P + '_antagoniste', 2), W(P + '_antagoniste', 4), W(P + '_intrepide', 0), W('duelist', 18), W('crusader', 9), W('crusader', 10), W('crusader', 14), W('vestal', 7), W('vestal', 15), W('vestal', 16),
              W('man_at_arms', 9), W('man_at_arms', 10), W('bounty_hunter', 16)],
    'moon': [W(P + '_antagoniste', 0), W(P + '_intrepide', 0), W('crusader', 9), W('crusader', 10), W('crusader', 14), W('man_at_arms', 9), W('man_at_arms', 10), W('bounty_hunter', 16)],
    'scale': [W(P + '_antagoniste', 2), W(P + '_antagoniste', 4), W(P + '_antagoniste', 0), W('duelist', 18), W('crusader', 14), W('vestal', 15), W('vestal', 16), W('bounty_hunter_wpn_axe', 1), W('bounty_hunter_wpn_axe', 2),
              W('highwayman_wpn_blade', 1), W('highwayman_wpn_blade', 2)],
    'bars': [W('crusader_wpn_sword', 0), W('crusader_wpn_sword', 4), W('crusader_wpn_sword', 5), W('crusader_wpn_sword', 4, turn=90), W('crusader_wpn_sword', 5, turn=90), W('crusader_wpn_banner', 2), W('crusader_wpn_banner', 2, turn=90),
             W('vestal', 15), W('jester', 15), W('bounty_hunter', 18), W('bounty_hunter', 19), W('bounty_hunter_wpn_axe', 3), W('bounty_hunter_wpn_axe', 5)],
    'brass': [W('man_at_arms_wpn_mace_bulwark', 1), W('man_at_arms_wpn_mace_bulwark', 2), W('man_at_arms_wpn_mace_bulwark', 3), W('man_at_arms_wpn_mace_vanguard', 1), W('man_at_arms_wpn_mace_vanguard', 2), W('man_at_arms_wpn_shield_vanguard', 3)],
    'blade': [W('highwayman_wpn_blade', 1), W('highwayman_wpn_blade', 2), W('crusader_wpn_sword', 3, turn=90), W('leper_wpn_sword_poet', 1, box=(0, 0, 1, .42)), W('bounty_hunter_wpn_axe', 1), W('bounty_hunter_wpn_axe', 2)],
    'shaft': [W('crusader_wpn_banner', 2), W('crusader_wpn_banner', 3, turn=90), W('man_at_arms_wpn_shield_bulwark', 1, box=(.1, .1, .9, .9)), W('man_at_arms_wpn_shield_vanguard', 0, box=(.15, .15, .85, .72)), W('leper_wpn_sword_tempest', 4), W('leper_wpn_sword_tempest', 5)],
    'planks': [W('man_at_arms_wpn_shield_bulwark', 1, box=(.08, .08, .92, .92)), W('man_at_arms_wpn_shield_vanguard', 0, box=(.12, .12, .88, .72))],
    'board': [W('man_at_arms', 7, box=(.10, .18, .90, .82), trim=.6), W('man_at_arms', 7, box=(.10, .18, .90, .82), trim=.6, turn=90), W('man_at_arms', 9, trim=.5), W('leper', 1, box=(0, .1, .42, 1), trim=.8), W('leper', 1, box=(.58, .1, 1, 1), trim=.8),
              W('plague_doctor', 8, trim=.9), W('grave_robber', 9, trim=.4), W('grave_robber', 9, trim=.4, turn=90)],
}
# piece (how its name starts) -> wardrobe, colour, and what else: where its islands lie on it (in shares of its paper), how much they are held there,
# how much of the older drawing is kept as a plan, how dark it gets


HIGH = np.array([0., 12, 35, 58, 82, 105, 128, 152, 175, 190])
FALL = np.array([19., 20, 22, 28, 42, 60, 73, 84, 98, 100]) / 100.


def fall(y):
    return np.interp(y, HIGH, FALL)


_sheets, _luts = {}, {}


def sheet(wardrobe, per):
    key = wardrobe, round(per, 2)
    if key not in _sheets:
        if len(_sheets) > 12:
            _sheets.clear()
        _sheets[key] = [sources.one(h, n, per=per, **how) for h, n, how in WARDROBES[wardrobe]]
    return _sheets[key]


def own_colours(colour, rgb):
    """Colours taken from paint she already wears (0..255, one row for each dot)."""
    _luts[colour] = palettes.from_dots(np.asarray(rgb, float) / 255.) * .84 / fall(130.)      # as they would be at the height of her head


def lut(colour):
    if colour not in _luts:
        hero, number, how, top = COLOURS[colour]
        table = palettes.mixed(hero, number, **how)[0]
        _luts[colour] = table * (top / 255. / max((table[50] @ [.30, .59, .11]), 1e-3))
    return _luts[colour]


def coloured(value, hue, colour, stains=.55):
    """rgb, 0..1"""
    table = lut(colour)
    q = np.clip(value, 0, 1.25) / 1.25 * 63
    i = np.clip(q.astype(int), 0, 62)
    f = (q - i)[..., None]
    c = table[i] * (1 - f) + table[i + 1] * f
    L = (c @ [.30, .59, .11])
    r, b = hue[..., 0] * stains * L, hue[..., 1] * stains * L
    return np.clip(c + np.stack([r, -(r * .30 + b * .11) / .59, b], -1), 0, 1)


SUN = .46                                        # how much of the light in the paint comes from one side: less for whoever turns about in a fight
LIGHT = unit([.34, .74, .58])                    # from above, ahead and her right: where she is seen from


class Canvas:
    """A piece's own paper, dot for dot: where each lies in the world, and how much light it gets."""

    def __init__(self, p, corners, per):
        piece, st = p['piece'], p['st']
        keep = np.ones(len(p['F']), bool)
        inside = piece.extra.get('inside')
        if inside is not None:
            keep = p['chart'][p['F'][:, 0]] == 0
        self.up = 'charts' in piece.extra                          # what Sculta has made lies on its paper with up as up
        self.wrap = bool(piece.extra.get('round'))
        used = np.unique(p['F'][keep])
        self.low, high = st[used].min(0), st[used].max(0)
        self.size = np.maximum(high - self.low, .2)
        w, h = max(6, int(round(self.size[0] * per))), max(6, int(round(self.size[1] * per)))
        self.w, self.h, self.per = w, h, per
        q = self.dots(st)
        pic = soft.Picture(w, h)
        pic.draw(np.column_stack([q, np.zeros(len(q)), np.ones(len(q))]).astype(np.float32), p['F'][keep])
        face = pic.face.reshape(-1)
        self.on = face >= 0
        b, t = pic.bary.reshape(-1, 3)[self.on][:, :, None], p['F'][keep][face[self.on]]
        self.P, self.N, self.st = (p['P'][t] * b).sum(1), unit((p['N'][t] * b).sum(1)), (st[t] * b).sum(1)
        y, x = np.divmod(np.flatnonzero(self.on), w)
        n = max(2, int(per * .35))
        first = (x % n == 0) & (y % n == 0)
        if first.sum() < 8:
            first[:] = True
        value = paint.openness(self.P[first], self.N[first], corners)
        tree = cKDTree(np.column_stack([self.P[first], self.N[first] * 1.6]))
        k = min(5, int(first.sum()))
        d, i = tree.query(np.column_stack([self.P, self.N * 1.6]), k=k, workers=2)
        d, i = d.reshape(-1, k), i.reshape(-1, k)
        share = 1 / (d + .12) ** 2
        self.sky = (value[i] * share).sum(1) / share.sum(1)
        self.on = self.on.reshape(h, w)

    def dots(self, st):
        q = (np.asarray(st, float) - self.low) / self.size * [self.w, self.h]
        if self.up:
            q[:, 1] = self.h - q[:, 1]
        return q

    def full(self, values, empty=0.):
        out = np.full((self.h, self.w) + values.shape[1:], empty, np.float32)
        out[self.on] = values
        return out

    def read(self, picture, st):
        q = self.dots(st).astype(np.float32) - .5
        out = [cv2.remap(picture, q[a:a + 30000, :1], q[a:a + 30000, 1:], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE).reshape((-1,) + picture.shape[2:]) for a in range(0, len(q), 30000)]
        return np.concatenate(out)


def share(form, mask, open_, black=.14, own=.45, dark=.50, bright=.92):
    """How light each place is to be, from 0 (nothing but ink) to 1. Part of it is how light it is (own), part how it stands among
    the rest of the piece, so that every piece has its lights and its darks. black: how much of what can be seen is ink alone."""
    v, seen = form[mask], open_[mask]
    some = np.sort(v[seen]) if seen.sum() > 20 else np.sort(v)
    rank = np.searchsorted(some, v) / max(1, len(some))
    alone = np.clip((v - dark) / (bright - dark), 0, 1)
    s = np.clip(((1 - own) * rank + own * alone - black) / (1 - black), 0, 1)
    out = np.zeros(form.shape, np.float32)
    out[mask] = np.where(~seen & (v < dark), 0., s)
    return out


def among(s, values, mask, least=0.):
    """What the example has at this share of its own range; nothing where there is to be ink alone."""
    there = values[values > least]
    grid = np.linspace(0, 1, 257)
    return np.where(mask & (s > 0), np.interp(s, grid, np.quantile(there, grid)), 0.).astype(np.float32)


def worn(canvas, wardrobe, colour, only=None, plan=None, at=(0, 0, 1, 1), hold=1., much=0., seed=1, say=None, black=.14, own=.45, stains=.35, shade=.18, turned=False, lam=.02, high=None, ease=1., hint=0., rim=1., look=False):
    """rgb (0..1) and ink (0..1) for a canvas. plan: ink of an older drawing (1 bare), used as a plan with this much weight."""
    per = canvas.per
    parts = sheet(wardrobe, per)
    wide, tall = canvas.w / per, canvas.h / per
    ex = sources.packed(parts, per, [(at[0] * wide, at[1] * tall, at[2] * wide, at[3] * tall)] * len(parts))
    N = canvas.N * [-1, 1, 1] if turned else canvas.N
    form = (1 - SUN) * np.clip(canvas.sky / .92, 0, 1) + SUN * (.5 + .5 * (N @ LIGHT))
    mask = canvas.on if only is None else canvas.on & only
    m = mask.astype(np.uint8)
    full = canvas.full(form)
    if plan is not None and much:
        full = full * (1 - much * .55 * (1 - plan))
    on = ex.mask > 0
    open_ = canvas.full(canvas.sky) > .30
    at_large = share(byhand.blurred(full, m, 1.6 * per, canvas.wrap), mask, open_, black, own)
    close_by = share(byhand.blurred(full, m, .4 * per, canvas.wrap), mask, open_, black, own)
    light, cover, near = among(at_large, ex.light[on], mask), among(at_large, ex.cover[on], mask, .08), among(close_by, ex.near[on], mask)
    light = np.where(mask & (at_large <= 0), np.quantile(ex.light[on], .15), light).astype(np.float32)
    yy, xx = np.mgrid[0:canvas.h, 0:canvas.w]
    target = byhand.Sheet(None, None, plan, m, light, cover, byhand.edge_of(m, per, wrap=canvas.wrap), near, np.dstack([(xx + .5) / per, (yy + .5) / per]).astype(np.float32))
    levels = [k for k in (16, 8, 4, 2, 1) if min(canvas.w, canvas.h) / k >= 5 or k <= 2]
    n = 5 - len(levels)
    cut = lambda t: t[n:]  # noqa: E731
    nnf, d, tm = byhand.repaint(ex, target, per, canvas.wrap, levels=levels, say=say, seed=seed, edge=tuple(rim * v for v in cut((.5, .5, .5, .35, .25))),
                                place=tuple(hold * v for v in cut((.012, .011, .009, .006, .004))), hint=tuple(hint * v for v in cut((.9, 1., 1., .8, .5))), rounds=cut((4, 4, 4, 3, 2)), lam=lam)
    v = byhand.vote(np.ascontiguousarray(np.dstack([ex.value, ex.ink, ex.hue])), tm, 3, canvas.wrap, nnf, d, .05)
    ink = np.clip((v[..., 1] - .30) / .40, 0, 1)
    rgb = coloured(v[..., 0], v[..., 2:], colour, stains)
    soft_ = byhand.blurred(canvas.full(form), canvas.on.astype(np.uint8), .8 * per, canvas.wrap)
    rgb = rgb * (1 - shade + 1.25 * shade * np.clip((soft_ - .45) / .45, 0, 1))[..., None]
    y = canvas.full(np.full(len(canvas.P), high, float) if high else canvas.P[:, 1], 100.)
    rgb = rgb * (fall(y) ** ease)[..., None]
    if look:
        return rgb.astype(np.float32), ink.astype(np.float32), light, cover, nnf, ex
    return rgb.astype(np.float32), ink.astype(np.float32)
