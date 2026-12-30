"""The lairs of the masters of DD2's four regions (30 December 2026).

Every one of the eight has a place that is seen nowhere else, built after the arena DD2 fights him in, or of what DD2 has made for him:
the Librarian, the Exemplar, the Harvest Child, the Meat Hook, the Dreaming General, the Mother of Threads, the Leviathan, the Archduke.

  DD3_PACKS=<painted packs> python stage.py look regions.py dd2_city/room-archive out.png [x] [scale]
"""
import numpy as np

import things
from dens import Den, model
from fresh import Lamp
from gates import middle, night
from stage import Fire, Glow, Ground, Shaft
from things import Thing, take

# ---- the Sprawl ----

def archive():
    """The Librarian: the heart of the library, where he feeds the fire. Shelves fall inward on a cage of burning books."""
    s = Den('city', 301)
    case, broken, pillar = 'city_dungeon_int_bookcase_01', 'city_dungeon_int_bookcase_02', 'city_dungeon_int_pillar_01'
    # the nave: pillars in pairs, closer together the farther away
    for z, x, size, tint in ((7.8, 6.9, 1.5, 1.), (15.5, 7.4, 1.55, 1.), (24., 8.2, 1.6, 1.), (34., 9.6, 1.7, 1.)):
        for side in (-1, 1):
            s.put(pillar, side * x, z, size, 0, tint=tint, mirror=side > 0)
    # walls of shelves between them
    for side in (-1, 1):
        for x, z, yaw, size in ((4.6, 9.6, 24, 1.5), (9.6, 7.0, 10, 1.5), (12.8, 6.4, 4, 1.5), (5.0, 17., 30, 1.6), (8.2, 18.2, 16, 1.6), (5.6, 26., 30, 1.7), (9.6, 27.5, 10, 1.7), (13.6, 15., 10, 1.6)):
            s.put(case, side * x, z, size, side * yaw * -1 + s.any(-4, 4), lean=s.any(-2, 2), mirror=side > 0)
    # the middle ones have come down on the fire
    s.put(broken, -2.7, 9.2, 1.45, 28, lean=-16)
    s.put(case, 2.9, 10.4, 1.45, -34, lean=24, y=-.3, mirror=True)
    s.put(broken, 1.9, 8.4, 1.3, -20, lean=9, mirror=True)
    s.put('city_prop_book_bbq', 0.1, 11.6, 1.75)
    s.fire(.1, 5.3, 11.5, 3.4, 2.2, 4.6, halo=1.25)
    s.fire(-.5, .1, 10.6, 2.0, .8, 2.6)
    s.fire(1.2, .2, 10.2, 1.5, .5, 2.2, lamp=False)
    s.shine(.1, 1.7, 9.9, (15., 3.0, .8), 1.2, 3.2, .7, 3.4, .30)
    for x, y, z, tall in ((-4.4, 4.15, 9.4, 1.5), (5.2, 4.2, 9.2, 1.9), (-9.0, 4.2, 7.2, 1.3), (4.9, 3.2, 16.6, 2.6), (-5.4, 3.4, 16.6, 2.2), (-1.6, 1.0, 20., 5.2), (3.4, .6, 23., 6.4), (-7.6, 4.0, 26., 4.2)):
        s.fire(x, y, z, tall, .8, 2.4)
    for side in (-1, 1):
        s.hang(f"city_dungeon_int_banner_0{2 if side < 0 else 3}", side * 6.9, 7.2, 6.2, 1.25)
        s.hang(f"city_dungeon_int_banner_0{4 if side < 0 else 1}", side * 7.4, 7.6, 14., 1.35)
    # books by the thousand
    stacks = [f'city_resist_node_book_stack_0{k}' for k in (1, 2, 3, 4)]
    for x, z, kind, size, yaw in ((-1.9, 6.6, 1, .82, 20), (-3.5, 7.0, 3, .8, -30), (2.4, 6.7, 0, .86, 60), (3.7, 7.2, 2, .85, 10), (-8.3, 5.4, 2, .9, 30), (8.6, 5.3, 3, .9, 200), (.9, 7.6, 3, .8, 90),
                                  (-10.6, 4.9, 0, .8, 80), (10.8, 5.0, 1, .85, 10), (-.6, 7.9, 2, .7, 45)):
        s.put(stacks[kind], x, z, size, yaw)
    for k, x in enumerate(np.arange(-9.4, 9.9, 1.15)):
        s.put(f'city_resist_node_book_0{1 + k % 4}', x + s.any(-.4, .4), s.any(3.2, 5.6), s.any(.42, .6), s.any(-180, 180), lean=s.any(-9, 9))
    for x, z, size in ((-2.9, 5.6, .7), (1.6, 5.7, .8), (6.9, 4.7, .6), (-6.7, 4.6, .65)):
        s.put('city_book_pile_03', x, z, size, s.any(-25, 25))
    # what he works with: the spheres, the book he is writing, ladders to the upper shelves, light from the vault
    s.put('own:globe', -5.5, 6.1, 1.12, 12)
    s.put('own:tome', 5.6, 6.0, 1.18, -10)
    s.put('own:ladder', -8.5, 7.9, 1.10, 14, lean=7, front=-9)
    s.put('own:ladder', 9.3, 6.9, 1.02, -10, lean=-10, front=-9)
    s.hang('own:chandelier', -3.7, 9.3, 8.3, 1.42, 20, lean=-4)
    s.hang('own:chandelier', 4.4, 9.9, 9.4, 1.40, 70, lean=6)
    s.candles(-4.0, 5.0, 5, .5)
    s.candles(4.0, 4.9, 5, .5)
    return s.place(Ground(-26, 26, tone=(.235, .190, .165), wide=1.5, deep=1.05, glow=.25, worn=.6, seed=71, gloss=.20, warm=(1., .30, .06)), role='lair')


def sanctum():
    """The Exemplar: the Cult has raised its own church in the middle of the burning town, black and cold, and something looks out of its door."""
    s = Den('city', 307)
    s.put('common:guardian_node_altar', 0., 14.6, .46, 180, tint=(2.3, 2.2, 2.5), sunk=.74)
    for x, z, kind, size, yaw, lean in ((-7.4, 7.6, 1, .92, 20, -4), (7.5, 7.4, 2, 1.12, -15, 5), (-10.2, 6.2, 4, 1.1, -30, -7), (10.4, 6.4, 1, .95, 40, 8), (-5.4, 11.4, 3, .82, 10, -9), (5.6, 11.6, 3, .86, -10, 10), (-13.4, 11., 1, 1.1, 0, 3), (13.6, 11.4, 2, 1.2, 0, -4)):
        s.put(f'common:guardian_node_pillar_0{kind}', x, z, size, yaw, lean=lean, tint=(2.2, 2.1, 2.5), sunk=.2)
    for side in (-1, 1):
        s.put('mountain:mountain_cultist_icon_01' if side < 0 else 'mountain:mountain_cultist_icon_02', side * 3.9, 7.4, .84, side * 8, lean=side * 3, tint=.9)
        s.candles(side * 3.8, 6.7, 7, .7)
        s.candles(side * 6.3, 5.7, 4, .5)
        s.hang(f'city_banner_0{1 if side < 0 else 4}', side * 7.45, 5.9, 6.2, .98, tint=1.05)
        s.put('city_prop_rubble_skulls', side * 9.0, 5.0, .95, side * 20)
    # his altar, what burns over it, and those who said no
    s.put('own:altar', 0., 8.4, 1.12, 0)
    s.shine(0., 2.5, 7.9, (9.5, 3.2, .8), 1.1, 2.4, .4, 2.0, .26)
    for side in (-1, 1):
        s.hang('own:censer', side * 5.0, 8.95, 7.6, 1.36, side * 14, lean=side * -3)
        s.shine(side * 5.0, 6.2, 7.0, (6.4, 2.6, .8), .8, 2.0, .3, 1.5, .20)
    s.hang('own:gibbet', -9.0, 8.4, 6.8, 1.22, 20, lean=2)
    # what the door lets out: red light, and flames of ink on its steps
    s.shine(0., 3.4, 13.2, (18., 2.0, 1.5), 1., 3.4, .8, 4.2, .34)
    s.shine(0., 2.2, 11.4, (11., 1.5, 1.2), .8, 2.6, .7, 2.0, .30)
    s.beam(0., 12.6, 3.4, 8.2, (1., .16, .10, .30), low=1.0)
    s.pool(0., 5.6, 5.0, (1., .13, .09), .20)
    for x, z, tall in ((-2.9, 10.2, 1.5), (2.9, 10.1, 1.7), (-4.6, 9.4, 1.1), (4.8, 9.3, 1.2), (-1.7, 10.6, 1.0), (1.6, 10.7, .9)):
        s.fires.append(Fire((x, 0., z), tall, .045))
    # the town burns on around it
    for x, z, name, size, yaw in ((-19., 25., 'city_ruins_04', 1.6, 10), (18.5, 24., 'city_ruins_03', 1.7, -15), (-27., 34., 'city_tower_02', 1.0, 0), (29., 36., 'city_tower_03', 1.05, 0), (-12., 40., 'city_tower_04', .95, 0), (13., 41., 'city_tower_01', .95, 0)):
        s.put(name, x, z, size, yaw, sunk=.6)
    for x, y, z, tall in ((-18., 2., 24., 3.6), (17., 1.8, 23., 3.2), (-25., 3., 32., 5.), (27., 3., 34., 5.2), (-9., .5, 30., 4.), (10., .4, 31., 4.4)):
        s.fire(x, y, z, tall, .5, 2.6, lamp=False)
    light = night((.52, .54, .78), (1.35, .50, .24), (.60, .62, .82), (.72, .54, .56))
    return s.place(Ground(-26, 26, kind='cobbles', tone=(.225, .20, .215), glow=.32, worn=.35, seed=83, gloss=.30, warm=(1., .14, .07)), role='lair', light=light)


# ---- the Foetor ----

def board(s, x, z, wide, high=1.02, deep=1.15, yaw=0.):
    """A table of old floorboards on posts."""
    top = middle(take('farm', 'farm_dungeon_int_floor_01'))
    low, high_ = top.box
    leg = middle(take('farm', 'farm_dungeon_int_beam_02'))
    a, b = leg.box
    legs = Thing([])
    for lx in np.linspace(-wide / 2 + .25, wide / 2 - .25, max(2, int(wide / 2.4) + 1)):
        for lz in (-deep / 2 + .16, deep / 2 - .16):
            legs += leg.size(.62, high / (b[1] - a[1]), .62).at(x=lx, z=lz)
    top = top.size(wide / (high_[0] - low[0]), 1.6, deep / (high_[2] - low[2])).at(y=high - .06)
    t = (legs + top).turn(yaw).at(x=x, z=z)
    s.add(t)
    return high + (high_[1] - low[1]) * 1.6 - .06


def table():
    """The Harvest Child: the farmhouse where it is fed. Its table is laid from wall to wall, and what grew under the hearth has pushed the roof off."""
    s = Den('farm', 311)
    wall, beam = 'farm_dungeon_int_wall_01', 'farm_dungeon_int_beam_01'
    for x, yaw in ((-13.6, 0), (-9.5, 0), (-5.5, 6), (6.1, -5), (10.1, 0), (14.2, 0)):
        s.put(wall, x, 9.6 + abs(yaw) * .03, 1.47, 180 + yaw, tall=1.12)
    for x, z, lean in ((-11.6, 9.0, 0), (-7.5, 9.0, 1), (-3.6, 9.1, -4), (4.1, 9.1, 5), (8.1, 9.0, -1), (12.2, 9., 0)):
        s.put(beam, x, z, 1.75, s.any(-8, 8), lean=lean, tall=1.06)
    for x, y, z, lean, size in ((-9.4, 4.9, 8.8, 92, 2.4), (9.9, 4.9, 8.8, 88, 2.4), (-5.2, 5.6, 8.4, 64, 1.9), (5.6, 5.9, 8.4, 118, 2.0), (-1.4, 7.3, 8.6, 79, 2.1), (13.6, 5.3, 8.6, 96, 1.8), (-14., 5.2, 8.6, 85, 1.8)):
        t = middle(model('farm', beam)).size(size)
        low, high = t.box
        s.add(t.at(y=-high[1] / 2).lean(lean).at(x=x, y=y, z=z))
    s.put('farm_dungeon_int_fireplace_01', 0.2, 9.3, 1.62, 180)
    # flesh: out of the hearth, over the walls, up into the sky
    s.put('farm_meat_tunnel_02', .3, 12.6, 1.02, 0, sunk=.4)
    for name, x, z, size, yaw in (('meat_piece_11', -6.6, 13.5, .92, 20), ('meat_piece_10', 7.4, 13.8, .98, -30), ('meat_piece_12', -12.4, 13., .85, 60), ('meat_piece_13', 12.8, 13.2, .9, 10), ('meat_piece_small_04', -2.7, 7.6, 1.2, 10), ('meat_piece_small_03', 3.1, 7.7, 1.25, 170),
                                  ('meat_piece_small_06', .3, 7.2, 1.3, 0), ('meat_piece_small_07', -8.9, 7.4, 1.1, 30), ('meat_piece_small_05', 9.3, 7.3, 1.2, -20), ('meat_piece_small_02', 6.2, 7.9, 1.1, 40)):
        s.put(name, x, z, size, yaw)
    for x, z, kind, size, yaw in ((-15., 25., 1, 1.25, 0), (15.5, 26., 2, 1.3, 180), (1., 33., 3, 1.6, 20)):
        s.put(f'farm_skirt_meat_model_0{kind}', x, z, size, yaw, sunk=1.)
    s.put('meat_bucket', 8.3, 6.6, .84, 200)
    s.put('meat_trough', 9.9, 5.4, 1.15, 172)
    s.put('meat_trough', -9.9, 5.4, 1.15, 186)
    # its table: laid, and the chairs for those who will not come again
    s.put('own:feast', 0.1, 5.9, 1.04, 0)
    for x, z, size, yaw, lean in ((-3.35, 7.2, 1.10, 8, 0), (-1.75, 7.3, 1.08, -6, 2), (2.05, 7.3, 1.08, 5, 0), (3.6, 7.2, 1.10, -9, -2), (-5.25, 6.1, 1.12, -74, 0)):
        s.put('own:chair', x, z, size, yaw, lean=lean)
    s.put('own:chair', 6.1, 5.2, 1.06, 40, lean=88, sunk=-.02)
    s.put('own:dresser', -8.9, 8.35, 1.28, 0)
    for x, y, yaw in ((-12.9, 1.75, 0), (10.15, 1.85, 0)):
        s.put('own:window', x, 9.2, 1.28, yaw, y=y)
        s.shine(x, y + 1.2, 8.2, (3.6, 2.5, .6), .8, 2.2, .4, 2.0, .12)
    s.hang('own:hooks', 6.35, 5.45, 8.35, 1.06, 4)
    s.hang('own:wheelight', -4.7, 8.5, 7.5, 1.32, 15, lean=3)
    s.hang('own:wheelight', 4.9, 8.7, 7.9, 1.32, 50, lean=-4)
    for x, z, size in ((-4.6, 4.5, .28), (4.9, 4.4, .30), (0.6, 4.2, .22)):
        s.put('farm_floor_meat', x, z, size, s.any(-90, 90), sunk=.02)
    s.lantern(-7.5, 5.3, 8.3, 1.5)
    s.lantern(8.1, 5.3, 8.3, 1.5)
    s.shine(.2, 1.2, 7.9, (15., 4.6, 2.2), 1.2, 3., .6, 2.7, .34)
    s.shine(.2, 5.2, 11.2, (9., 2.2, 1.5), .9, 3.4, .8, 4.0, .20)
    s.pool(.2, 6.2, 3.6, (1., .40, .20), .20)
    s.fire(.2, .25, 8.35, 1.5, .7, 2.4)
    return s.place(Ground(-26, 26, kind='planks', tone=(.27, .215, .165), wide=.72, seed=91, gloss=.16), role='lair')


def den():
    """The Meat Hook: where the herd eats. Hides on tusks round a heap of what is left over."""
    s = Den('farm', 313)
    s.put('common:kingdom_boss_beastmen', 0.6, 10.8, 1.22, 0, sunk=.1)
    s.put('common:barricade_beastmen', -9.8, 8.6, .86, 14, sunk=.1)
    s.put('common:barricade_beastmen', 11.4, 9.0, .84, -160, sunk=.1)
    for x, z, name, size, yaw in ((-4.9, 5.9, 'beastmen_node_rack_02', 1.35, 8), (-7.4, 5.2, 'beastmen_node_fence_02', .8, 6), (7.7, 5.2, 'beastmen_node_fence_01', .72, -8), (-1.9, 6.4, 'beastmen_node_meat_02', .9, 30), (2.3, 6.5, 'beastmen_node_meat_01', .85, -20), (.6, 5.2, 'beastmen_node_meat_02', .55, 120)):
        s.put('common:' + name, x, z, size, yaw)
    s.put('common:beastmen_node_meat_03', -2.9, 7.4, 1.25, 0)
    s.put('common:beastmen_node_meat_03', 3.4, 7.6, 1.3, 180)
    for x, z, name, size, yaw in ((-14.5, 14., 'farm_tree_02_big', 1.35, 20), (15.4, 15., 'farm_tree_01', 1.7, 0), (-20., 24., 'farm_bigbarn_destroyed_01', 1.3, 160), (22., 27., 'farm_windmill_destroyed_01', 1.1, 30), (-7., 30., 'farm_tree_01_old', 1.7, 0), (9., 24., 'farm_tree_02_big', 1.4, 180)):
        s.put(name, x, z, size, yaw, sunk=.2)
    for x, z, size in ((-3.6, 4.4, .5), (6.2, 4.3, .5), (1.8, 4.1, .4)):
        s.put('city:city_sewer_bones_0%d' % (4 if x < 0 else 6), x, z, size * 1.3, s.any(-60, 60))
    s.put('own:cauldron', 5.0, 6.0, 1.22, 14)
    s.fire(5.0, .04, 5.5, .80, .75, 2.0)
    s.put('own:block', -2.7, 5.5, 1.02, 10)
    s.put('own:grindstone', 8.9, 6.1, 1.0, -34)
    s.hang('own:gibbet', -8.4, 7.9, 7.4, 1.18, 40, lean=-3)
    s.fire(-9.2, 2.4, 7.4, 1.1, .55, 2.0)
    s.shine(.6, 1.9, 8.3, (14., 2.9, 1.5), 1.1, 3.2, .7, 3.6, .30)
    s.pool(.6, 5.6, 4.2, (1., .22, .12), .18)
    s.lantern(-6.2, 4.1, 6.2, 1.3, .8)
    return s.place(Ground(-26, 26, kind='soil', of='dirt', veins=1.8, straw=.3, bright=.62, seed=97, gloss=.12), role='lair')


# ---- the Tangle ----

def taproot():
    """The Dreaming General: under the roots of the oldest tree his host stands as it fell, and the tree dreams through all of them."""
    s = Den('forest', 317)
    s.put('forest_tunnel_roots_end_01', .2, 13.4, 1.02, 0, sunk=.5, tint=(1.9, 1.9, 1.9))
    s.put('forest_tree_big_stump_02', .3, 19.5, 1.25, 180, sunk=.6, tint=1.25)
    # its roots, on either side: they come down through the leaves, step over what is in their way, and go into the ground
    s.put('own:rootfall', -9.6, 9.6, 1.0, 0, tint=1.1)
    s.put('own:rootfall', 10.6, 10.4, 1.06, 24, tint=1.1, mirror=True)
    s.put('own:rootarch', -14.2, 11.2, 1.12, 14, tint=1.05)
    s.put('own:rootarch', 5.6, 12.2, .98, -12, tint=1.05, sunk=.1)
    # the statue they once raised to him
    s.put('own:colossus', 6.9, 8.4, 1.0, -8, tint=1.0)
    s.put('own:bigsword', -5.4, 9.0, 1.02, 10, tint=1.0)
    # the host: grown into the ground where they stood, on either side of his seat
    s.put('forest_overgrown_figures_pile', 0.2, 10.3, 1.32, 180, tint=1.25)
    for x, z, kind, size, yaw in ((-4.3, 7.6, 1, 1.28, 172), (4.5, 7.7, 2, 1.34, 190), (-7.4, 6.5, 3, 1.35, 165), (10.4, 6.1, 3, 1.36, 195)):
        s.put(f'forest_overgrown_figures_0{kind}', x, z, size, yaw, tint=1.15)
    for x, z, kind, size, lean in ((-2.7, 8.8, 1, 1.35, -5), (2.9, 8.9, 2, 1.35, 6), (-12.4, 6.8, 6, 1.3, 4), (12.6, 7., 5, 1.3, -6)):
        s.put(f'forest_banners_0{kind}', x, z, size, s.any(-14, 14), lean=lean)
    for x, z, name, size in ((-1.6, 6.3, 'forest_bones_piles_02', .95), (2.2, 6.2, 'forest_bones_piles_01', .9), (-5.3, 5.2, 'forest_bones_piles_03', .9), (5.6, 5.3, 'forest_bones_piles_02', .85), (8.4, 4.8, 'forest_bones_piles_03', .8), (-8.1, 4.8, 'forest_bones_piles_01', .8)):
        s.put(name, x, z, size, 180 + s.any(-20, 20))
    for x, z, name, size in ((-3.2, 5.6, 'forest_bush_02', .62), (3.6, 5.6, 'forest_bush_01', .60), (.4, 5.4, 'forest_bush_05', .7), (-10.6, 4.9, 'forest_bush_01', .7), (10.8, 5.0, 'forest_bush_02', .7), (-6.4, 5.0, 'forest_bush_05', .7), (6.9, 4.9, 'forest_bush_04', .7)):
        s.put(name, x, z, size, s.any(-60, 60))
    for x, z, size, yaw in ((-15., 16., 1.0, 0), (15.6, 17., 1.0, 90), (-8., 27., 1.1, 30), (9., 28., 1.05, 0)):
        s.put('forest_tree_large_02' if x < 0 else 'forest_tree_large_04', x, z, size, yaw, sunk=.6)
    for x, top, z, name, size in ((-4.6, 9.2, 9.6, 'forest_vines_04', 1.2), (4.2, 9.4, 9.8, 'forest_vines_03', 1.2), (-9.6, 8.8, 8., 'forest_vines_02', 1.2), (9.9, 9., 8., 'forest_vines_04', 1.1)):
        s.hang(name, x, top, z, size)
    # cold light falls in through the crown, on him alone
    for x, wide, share in ((-.9, 2.4, .20), (1.5, 3.2, .16), (-3.6, 1.6, .10), (4.4, 1.8, .10)):
        s.shafts.append(Shaft([(x - wide / 2, .0, 9.2), (x + wide / 2, .0, 9.2), (x + wide / 2 + 1.6, 13., 9.6), (x - wide / 2 + 1.6, 13., 9.6)], (.56, .92, .98, share)))
    s.shine(.5, 6.4, 8.2, (4.2, 7.4, 8.2), 1.1, 4., .9, 4.2, .14)
    s.pool(.3, 6.4, 3.8, (.42, .86, .92), .16)
    s.candles(-1.3, 5.2, 5, .5)
    s.candles(3.0, 5.0, 4, .4)
    return s.place(Ground(-26, 26, kind='soil', of='wood', moss=.42, wet=.08, bright=.62, seed=101, gloss=.20), role='lair')


def weave():
    """The Mother of Threads: the tree she has sewn together, and the hands that sewed it hanging from every branch."""
    s = Den('forest', 331)
    s.put('common:barricade_coven', .6, 9.6, 1.22, 0, sunk=.15, tint=1.25)
    s.put('common:barricade_coven_back', 0., 14.5, 1.5, 0, sunk=.4)
    s.put('common:barricade_coven_back', 1., 22., 1.9, 180, sunk=.6)
    s.put('common:coven_node_prop_04', -9.4, 8.2, 1.22, 0, sunk=.1, tint=1.15)
    s.put('common:coven_node_prop_05', 9.6, 8.0, 1.22, 180, sunk=.1, tint=1.15)
    for x, z, name, size, yaw in ((-7.9, 5.6, 'coven_node_prop_08', .7, 0), (2.9, 5.2, 'coven_node_prop_08', .5, 150), (-11., 5.6, 'coven_node_prop_06', .8, 0), (11.4, 5.7, 'coven_node_prop_07', .8, 40), (.8, 5.0, 'coven_node_prop_08', .4, 60)):
        s.put('common:' + name, x, z, size, yaw, tint=1.1)
    for x, z, name, size, yaw, lean in ((-7.6, 7.2, 'coven_node_prop_01', 1.05, 10, -4), (7.9, 7.3, 'coven_node_prop_03', 1.15, -10, 5), (-12.6, 7.4, 'barricade_coven_trees_02', 1.1, 0, 0), (12.8, 7.6, 'barricade_coven_trees_01', 1.15, 180, 0)):
        s.put('common:' + name, x, z, size, yaw, lean=lean)
    # what she works at
    s.put('own:loom', -5.3, 7.2, 1.16, 9, lean=-2, tint=1.05)
    s.put('own:spinwheel', 5.6, 6.7, 1.12, -8, tint=1.15)
    s.put('own:spools', -2.0, 5.5, .92, -12, tint=1.05)
    s.put('own:spools', 8.9, 5.5, .78, 160, tint=1.05)
    # threads from side to side over the heads, and what hangs on them
    for a, b, sag, n in (((-10.4, 7.9, 8.4), (-1.0, 9.4, 9.0), 1.5, 5), ((1.6, 9.2, 9.0), (10.6, 7.6, 8.2), 1.6, 5), ((-7.4, 8.6, 10.5), (7.6, 8.8, 10.5), 2.2, 0), ((-4.4, 8.8, 7.6), (4.8, 8.6, 7.6), 1.3, 4)):
        t = np.linspace(0, 1, 15)[:, None]
        line = np.array(a) * (1 - t) + np.array(b) * t
        line[:, 1] -= sag * 4 * (t * (1 - t))[:, 0]
        s.add(things.tube(line, .022, model('common', 'coven_prop_string_single_04').meshes[0].paint.glowing(.85), 5))
        for k in range(n):
            p = line[int((k + 1) * 14 / (n + 1))]
            long = s.any(.7, 2.0)
            s.add(things.tube([(p[0], p[1], p[2]), (p[0] + .02, p[1] - long / 2, p[2]), (p[0], p[1] - long, p[2])], .018, model('common', 'coven_prop_string_single_04').meshes[0].paint.glowing(.85), 5))
            s.hang(f'common:coven_prop_hand_0{1 + k % 3}', p[0], p[1] - long + .05, p[2] - .02, s.any(.95, 1.25), s.any(-60, 60), tint=1.7)
    s.hang('common:common_cobweb_01', -4.7, 7.7, 8.0, 1.15, tint=1.6)
    s.hang('common:common_cobweb_02', 5.6, 7.4, 8.2, 1.1, tint=1.6)
    s.shine(1.0, 3.6, 7.6, (2.2, 6.4, 10.5), 1.3, 3.0, .6, 3.2, .20)
    s.shine(-9.2, 2.6, 6.8, (1.6, 4.4, 7.4), .8, 2.4, .5, 1.8, .14)
    s.shine(9.4, 2.4, 6.8, (1.6, 4.4, 7.4), .8, 2.4, .5, 1.8, .14)
    s.pool(1., 6.4, 3.6, (.30, .66, 1.), .16)
    s.candles(-1.7, 5.4, 6, .6)
    s.candles(2.5, 5.7, 5, .5)
    s.candles(-7.4, 4.8, 4, .4)
    light = night((.30, .42, .58), (.52, .92, 1.08), (.40, .48, .62), (.44, .60, .76))
    return s.place(Ground(-26, 26, kind='soil', of='wood', moss=.40, wet=.06, bright=.56, seed=103, gloss=.18), role='lair', light=light)


# ---- the Shroud ----

def shrine():
    """The Leviathan: a cave the sea comes into. They have hauled its eye up out of the deep and roped it to the wreck, and it is not dead."""
    s = Den('coast', 337)
    s.put('coast_dungeon_shrine', 0.4, 10.6, .92, 180, sunk=.25, tint=1.15)
    # the mouth of the cave
    for x, z, name, size, yaw, tint in ((-12.6, 10.5, 'coast_rock_03', 1.25, 20, 2.2), (13.2, 11., 'coast_rock_01', 1.7, 200, 2.2), (-17., 16., 'coast_rock_02', 1.2, 0, 2.), (18.5, 17., 'coast_rock_03', 1.7, 90, 2.)):
        t = middle(model('coast', name)).size(size).turn(yaw)
        rock = lambda m: m.name in ('rock', 'pCone2')
        s.add((Thing([m for m in t.meshes if rock(m)]).tint(tint) + Thing([m for m in t.meshes if not rock(m)])).at(x=x, y=-.5, z=z))
    s.put('own:cavern', .3, 12.9, 1.0, 0, y=-.35, tint=(.92, 1.0, 1.08))
    # wreck and ropes that hold it
    s.put('coast_boat_01', -8.0, 8.8, 1.06, 18, lean=-14, sunk=.5)
    s.put('coast_dungeon_fork_03', -4.8, 7.6, 1.02, 10, lean=-7)
    s.put('coast_dungeon_fork_02', 5.4, 7.7, 1.22, -20, lean=8)
    s.put('coast_dungeon_fork_01', 7.3, 6.8, 1.25, 30, lean=14)
    s.put('coast_dungeon_fork_01', -6.7, 6.4, 1.2, -30, lean=-12)
    for x, z, name, size, yaw in ((-3.2, 6.9, 'coast_coral_small_01', 1.0, 0), (3.6, 6.8, 'coast_coral_small_03', .72, 0), (-9.9, 6.0, 'coast_coral_small_04', 1., 0), (10.4, 5.9, 'coast_coral_small_02', 1.05, 0), (6.6, 5.4, 'coast_deadfish_01', .5, 0), (-5.2, 5.2, 'coast_deadfish_03', .7, 30)):
        s.put(name, x, z, size, yaw, tint=1.15)
    s.put('own:anchor', 8.6, 7.3, 1.0, 0, lean=2)
    for a, b, sag in (((-8.3, 5.3, 8.3), (-1.9, 7.0, 10.2), .5), ((3.6, 7.2, 10.2), (9.0, 3.4, 8.6), .7), ((-1.7, 2.75, 10.1), (-6.7, .3, 6.6), .3), ((3.0, 2.4, 9.6), (7.2, .3, 6.4), .3)):
        s.rope(a, b, sag, 1.1)
    for x, z, count in ((-2.2, 6.0, 5), (1.9, 6.1, 5), (-7.9, 4.8, 3), (8.3, 4.9, 3), (4.4, 5.0, 3), (-4.1, 4.9, 3)):
        for _ in range(count):
            kind = int(s.rng.integers(1, 6))
            t = middle(model('coast', f'coast_candes_0{kind}')).size(s.any(.75, 1.1)).turn(s.any(-40, 40)).at(x=x + s.any(-.7, .7), z=z + s.any(-.3, .3))
            s.add(t)
            low, high = t.box
            s.fires.append(Fire(((low[0] + high[0]) / 2, high[1] - .05, (low[2] + high[2]) / 2 - .02), .30, 1.46))
        s.lamps.append(Lamp((x, .95, z - .2), (4.4, 2.2, .8), 1.7, .25))
        s.glows += [Glow((x, .8, z - .4), 1.6, (1., .52, .16, .17)), Glow((x, .03, z - .4), 1.5, (1., .5, .18, .14), flat=True)]
    # the pearl looks back
    s.shine(.45, 4.5, 8.9, (5.6, 9.6, 9.8), 1.2, 3.2, .6, 3.0, .24)
    s.shine(.45, 4.5, 8.8, (7., 9.6, 9.4), .3, 1.4, .3, 1.1, .34)
    s.pool(.4, 6.6, 3.4, (.50, .92, .96), .14)
    return s.place(Ground(-26, 26, kind='soil', of='sand', tide=7.2, bright=.50, earth=(.42, .44, .45), seed=107, gloss=.34), role='lair')


def bower():
    """The Archduke: the garden pavilion where he receives. The blood has never stopped coming out of the fountain, and everything drinks from it."""
    s = Den('coast', 347)
    s.put('common:oasis_node_02_no_moss', .2, 11.6, 1.22, 0, tint=(1.12, .92, .96), sunk=.1)
    for side in (-1, 1):
        s.put('common:courtier_node_pillar_01', side * 6.6, 8.0, 1.12, 180, tint=1.15, mirror=side < 0)
        s.put('common:courtier_node_pillar_02', side * 11.4, 9.6, 1.2, 180, tint=1.1, mirror=side > 0)
        s.put('common:courtier_node_pillar_01', side * 9.6, 16., 1.35, 180, tint=1., mirror=side > 0)
        s.put('own:urn', side * 4.15, 7.0, 1.12, side * 12, tint=.78)
        s.put('own:balustrade', side * 9.3, 9.8, 1.06, side * -6, mirror=side > 0)
        s.put('own:candelabrum', side * 5.35, 5.7, 1.10, side * -16, lean=side * 2, tint=.70)
        s.put('common:courtier_node_bg_wall_01' if side < 0 else 'common:courtier_node_bg_wall_02', side * 9.4, 13., 1.35, 0)
    for x, z, name, size, yaw in ((-1.9, 7.6, 'courtier_node_eggs_01', .9, 0), (2.4, 7.7, 'courtier_node_eggs_05', .95, 180), (-7.0, 5.7, 'courtier_node_eggs_03', .8, 10), (-8.6, 5.4, 'courtier_node_eggs_05', .85, 0), (8.8, 5.5, 'courtier_node_eggs_01', .85, 40), (.4, 6.3, 'courtier_node_eggs_03', .6, 100)):
        s.put('common:' + name, x, z, size, yaw, tint=1.1)
    for x, top, z, size, yaw in ((-3.4, 7.0, 8.4, 1.1, 0), (3.7, 7.1, 8.4, 1.1, 180), (-9., 7.0, 9., 1.1, 0), (9.2, 6.9, 9., 1.1, 0)):
        s.hang('common:courtier_node_moss', x, top, z, size, yaw, tint=1.1)
    for x, z, kind, size in ((-7.6, 20., 1, 1.8), (6.4, 21., 2, 1.7), (-13.5, 19., 3, 1.9), (14., 20., 4, 1.9), (-2.8, 24., 3, 1.7), (3.4, 25., 1, 1.7)):
        s.put(f'common:courtier_node_bg_trees_0{kind}', x, z, size, 0, sunk=.4)
    for x, z, size in ((-5.6, 17., 1.5), (6., 17.5, 1.4), (.6, 20., 1.8)):
        s.put('common:courtier_node_bg_eggs_02', x, z, size, 0)
    s.put('common:barricade_courtier_tree', -11.6, 6.6, .92, 0)
    s.put('own:chaise', 8.4, 5.9, 1.12, -10)
    s.shine(.2, 3.4, 9.6, (13., 1.9, 2.0), 1.1, 3.2, .7, 3.6, .32)
    s.shine(.2, 1.2, 8.2, (8., 1.0, 1.1), .8, 2.6, .5, 2.0, .26)
    s.pool(.2, 5.9, 4.2, (1., .12, .13), .22)
    for x, z, count in ((-2.9, 5.4, 6), (3.0, 5.3, 6)):
        s.candles(x, z, count, .5)
    s.lantern(-6.6, 5.6, 6.9, 1.35)
    s.lantern(6.6, 5.6, 6.9, 1.35)
    light = night((.42, .44, .58), (1.00, .84, 1.02), (.56, .54, .66), (.68, .62, .78))
    return s.place(Ground(-26, 26, kind='cobbles', tone=(.245, .225, .24), wide=.95, deep=.8, worn=.55, wet=.6, seed=109, gloss=.42), role='lair', light=light)

LAIRS = {'dd2_city': {'room-archive': archive, 'room-sanctum': sanctum},
         'dd2_farm': {'room-table': table, 'room-den': den},
         'dd2_forest': {'room-taproot': taproot, 'room-weave': weave},
         'dd2_coast': {'room-shrine': shrine, 'room-bower': bower}}
