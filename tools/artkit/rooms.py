"""More rooms for DD2's four regions (30 December 2026), three for each, for whoever is met there.

DD1's masters, who come to these regions by the altars, wait in them too: the Necromancer in the churchyard, the Prophet at the gate of
the cathedral, the Swine Prince in the slaughter yard, the Formless Flesh at the well, the Brigand's cannon in its battery, the drowned
crew by their wreck, the Siren on her reef.

  DD3_PACKS=<painted packs> python stage.py look regions.py dd2_city/room-cistern out.png [x] [scale]
"""
import numpy as np

import things
from dens import Den, model
from fresh import Lamp
from gates import middle, night
from lairs import board
from stage import Fire, Glow, Ground, Haze, Shaft
from things import Thing, take


# ---- the Sprawl ----

def cistern():
    """Under the streets: a cistern where the Cult hangs up its dead. Daylight falls in through a single manhole."""
    s = Den('city', 401)
    for x, name in ((-30.8, 'city_sewers_walls_02'), (-17., 'city_sewers_walls_03'), (-3.2, 'city_sewers_walls_02'), (10.6, 'city_sewers_walls_01'), (24.4, 'city_sewers_walls_03')):
        s.put(name, x, 10.4, 1.3, tint=1.35)
    for side in (-1, 1):
        s.put('city_sewers_portcullis_01', side * 7.1, 7.0, 1.12, 0, tint=1.7, mirror=side < 0)
        s.put('city_sewers_portcullis_01', side * 14.6, 7.0, 1.12, 0, tint=1.5, mirror=side > 0)
    s.put('city_sewer_cult_structures_01', -4.3, 7.7, 1.10, 0)
    s.put('city_sewer_cult_structures_02', 4.7, 7.9, 1.12, 0)
    s.put('city_sewer_debris_01', -9.6, 6.4, .78, 180)
    s.put('city_sewer_debris_08', 9.8, 6.2, .86, 180)
    s.put('own:outfall', .3, 9.9, 1.35, 0, tint=.72)
    s.put('own:pump', 8.4, 7.4, 1.25, -10)
    for x, z, name, size in ((-1.7, 6.6, 'city_sewer_bones_06', .95), (2.4, 6.2, 'city_sewer_bones_06', .8), (-6.9, 5.2, 'city_sewer_bones_04', .8), (7.2, 5.0, 'city_sewer_bones_05', .8), (.5, 5.6, 'city_sewer_bones_03', .75), (-3.6, 5.0, 'city_sewer_bones_01', .8)):
        s.put(name, x, z, size, s.any(-40, 40))
    for x, z, size, yaw in ((-5.6, 5.6, .8, 20), (6.1, 5.4, .85, -14), (1.6, 4.6, .7, 60)):
        s.put('city_sewer_planks_03', x, z, size, yaw)
    for side, x in ((-1, -8.7), (1, 8.6)):
        s.lantern(x, 5.4, 6.4, 1.35)
    s.candles(-3.1, 6.5, 6, .6)
    s.candles(5.9, 6.4, 5, .5)
    s.fire(-6.35, 4.62, 7.5, .9, .8, 2.4)
    # the manhole
    s.shafts.append(Shaft([(-1.9, .0, 7.2), (1.7, .0, 7.2), (1.25, 9., 8.2), (-.15, 9., 8.2)], (1., .62, .30, .30)))
    s.shafts.append(Shaft([(-1.1, .0, 7.1), (.9, .0, 7.1), (.95, 9., 8.1), (.2, 9., 8.1)], (1., .74, .46, .26)))
    s.shine(.3, 6.6, 8.0, (6.2, 3.7, 1.7), 1., 4.4, .6, 2.6, .12)
    s.pool(0., 6.6, 3.4, (1., .60, .28), .30)
    light = night((.44, .44, .36), (.60, .46, .30), (.54, .54, .44), (.56, .50, .36))
    dark = [(0, (.030, .030, .024)), (.6, (.05, .048, .036)), (1, (.06, .056, .04)), (3.2, (.03, .03, .024))]
    return s.place(Ground(-26, 26, kind='cobbles', tone=(.225, .220, .180), wide=1.25, deep=.86, worn=.45, wet=.75, seed=121, gloss=.46), light=light,
                   haze=Haze((.115, .108, .072), 7., 34., .85, low=.24, high=2.6), sky=dark)


def graves():
    """The churchyard: too many died at once, and the last were not even buried."""
    s = Den('city', 403)
    s.put('city_ruins_05', -4.7, 14.2, 1.16, 0, tint=1.2)
    s.put('city_tower_bottom_04', 7.6, 17., 1.9, -14, tint=1.15)
    s.put('city_tower_mid_02', 7.9, 17.4, 1.55, -14, y=7.2, tint=1.1)
    for x in (-15.2, -9.2, 1.4, 13.0):
        s.put('city_fence_01', x, 11.4 + s.any(-.3, .3), 1.12, s.any(-4, 4), tint=1.1)
    s.put('city_gate_main_bridge_statue_02', -8.6, 8.4, 1.22, 12, tint=1.15)
    s.put('city_gate_main_bridge_statue_01', 9.6, 8.6, 1.22, -16, tint=1.15)
    # rows of stones, each its own way
    big = ((-6.3, 6.9, 2, 1.30), (-2.3, 7.4, 8, 1.35), (-.6, 6.0, 6, 1.2), (3.2, 6.2, 10, 1.15), (6.9, 6.2, 9, 1.30), (-10.9, 6.3, 6, 1.2), (12.0, 6.4, 2, 1.2), (-12.9, 7.4, 4, 1.3), (14.2, 7.4, 8, 1.3))
    for x, z, kind, size in big:
        s.put(f'common:gravestone_{kind:02d}', x, z, size, s.any(-14, 14), lean=s.any(-9, 9), sunk=.08, tint=.82)
    for x, z, kind, size in ((-7.4, 9.4, 3, 1.15), (-1.4, 9.6, 1, 1.2), (3.9, 9.3, 2, 1.2), (.8, 12.6, 4, 1.4), (11.6, 9.8, 3, 1.2), (-11.8, 10., 2, 1.2)):
        s.put(f'common:gravestone_group_0{kind}', x, z, size, s.any(-10, 10), tint=1.2)
    for x, z, kind in ((-8.0, 5.2, 1), (2.2, 5.1, 3), (8.6, 5.0, 4), (-2.9, 5.0, 2)):
        s.put(f'common:field_hospital_grave_single_0{kind}', x, z, .84, s.any(-12, 12), lean=s.any(-14, 14), sunk=.05, tint=1.1)
    s.put('own:tomb', 1.2, 6.3, 1.1, -8, tint=.70)
    s.put('own:mortsafe', -4.9, 6.4, 1.15, -32)
    s.put('own:coffin', 5.2, 6.4, 1.05, 10, tint=.85)
    s.put('city_prop_rubble_skulls', -9.9, 5.0, .9, 10)
    s.put('city_obstacle_size1', 4.6, 5.3, .62, 0)
    s.put('city_hanging_corpse_01', -5.0, 14.0, 1.3, y=1.7)
    for x, z, size, yaw in ((-13.4, 13.5, 1.5, 0), (3.6, 15.5, 1.35, 180), (15.6, 12.5, 1.5, 30)):
        s.put('farm:farm_tree_02_big', x, z, size, yaw)
    # the town's blue lamps
    for x, z in ((-7.2, 5.5), (10.9, 5.7)):
        s.put('city_prop_lamppost_on', x, z, 1.42, 0)
        s.shine(x, 3.75, z - .3, (1.9, 5.2, 7.4), 1.15, 3.0, .3, 2.4, .26)
        s.pool(x, z - .5, 2.2, (.36, .78, 1.), .16)
    s.candles(-4.9, 5.1, 6, .5)
    s.candles(.6, 5.2, 5, .5)
    s.candles(6.2, 5.2, 5, .5)
    for x, y, z, tall in ((-11., .3, 24., 3.8), (5., .3, 27., 4.6), (17., .3, 25., 4.)):
        s.fire(x, y, z, tall, .5, 2.6, lamp=False)
    return s.place(Ground(-26, 26, kind='soil', of='dirt', straw=.5, ruts=(-.75, 2.9), bright=.62, earth=(.36, .30, .26), seed=123, gloss=.14))


def nave():
    """Before the gate of the cathedral: whoever would not believe is hung over the way for those who will."""
    s = Den('city', 409)
    s.put('city_gate_main', .3, 23., 1.62, 0, tint=1.25, sunk=.2)
    s.put('city_flayed_bodies_arch', .2, 9.4, .90, 0)
    for side in (-1, 1):
        s.put('city_gate_main_bridge_wall_01', side * 10.6, 9.0, 1.15, 0, tint=1.1)
        s.put('city_gate_main_bridge_wall_02', side * 9.6, 15.6, 1.2, side * 58, tint=1.05)
        s.put('city_gate_main_bridge_statue_01' if side < 0 else 'city_gate_main_bridge_statue_02', side * 8.9, 7.2, 1.30, side * -14, tint=1.15, mirror=side > 0)
        s.put('city_prop_scaffolding_and_candles', side * 12.1, 6.6, 1.05, 0, y=1.6, mirror=side > 0)
        s.put('city_gate_main_bridge_brazier_01', side * 5.9, 7.0, 1.45, 0, tint=1.1)
        s.fire(side * 5.9, 1.35, 6.95, 1.75, 1.1, 3.0)
        s.hang('own:gibbet', side * 6.9, 7.6, 8.4, 1.35, side * 14)
    s.put('city_resist_group_04', -3.5, 7.0, .95, 10)
    s.put('own:bell', 4.0, 7.2, 1.15, -16, tint=.78)
    for side in (-1, 1):
        s.put('city_big_wall_sides_section_01', side * 16.0, 9.6, 1.08, 0, tint=1.1, mirror=side > 0)
        s.hang('city_banner_01' if side < 0 else 'city_banner_04', side * 12.9, 7.4, 8.2, 1.15)
    for x, z, kind, size in ((-2.0, 5.7, 2, .8), (1.9, 5.6, 4, .8), (-7.3, 5.1, 1, .8), (7.5, 5.0, 3, .8)):
        s.put(f'city_resist_node_book_stack_0{kind}', x, z, size * .8, s.any(-90, 90))
    for x, z, count in ((-1.2, 6.4, 7), (1.3, 6.5, 7), (-4.7, 5.4, 5), (4.8, 5.3, 5), (.1, 8.6, 6)):
        s.candles(x, z, count, .6)
    s.shine(.3, 3.0, 20.5, (18., 3.4, 1.0), 1.4, 6., 1.2, 4.6, .34)
    s.shine(.2, 1.4, 11., (9., 2.2, .8), .8, 4., .9, 2.6, .16)
    s.beam(0., 21., 1.9, 5.4, (1., .28, .10, .22))
    s.pool(.2, 8.5, 4.6, (1., .30, .12), .20)
    for x, y, z, tall in ((-13., .2, 27., 5.), (13.6, .2, 28., 5.4), (-6.4, 9., 23.4, 2.6), (7.1, 9.2, 23.4, 2.4)):
        s.fire(x, y, z, tall, .5, 3., lamp=False)
    return s.place(Ground(-26, 26, tone=(.215, .185, .175), wide=1.75, deep=1.2, glow=.12, worn=.55, seed=127, gloss=.26, warm=(1., .30, .08)), role='battle')


# ---- the Foetor ----

def field():
    """The sunflowers no one has cut. They have grown as tall as houses, and they do not turn to the sun."""
    s = Den('farm', 421)
    for x, z, kind, size, yaw, lean in ((-9.8, 6.8, 1, 1.45, 10, -4), (-7.6, 7.9, 2, 1.5, -20, 3), (-6.2, 6.4, 5, 1.35, 30, -7), (-3.6, 9.2, 3, 1.5, 0, 2), (4.0, 9.0, 4, 1.5, 180, -3), (6.3, 6.6, 6, 1.5, 20, 6), (7.7, 7.8, 1, 1.5, 190, 4), (9.8, 6.7, 2, 1.45, 160, -3), (11.8, 7.8, 3, 1.5, 0, 4),
                                        (-12.1, 7.6, 4, 1.5, 0, 2), (-6.4, 12.0, 5, 1.6, 180, 3), (7.0, 12.2, 1, 1.5, 200, -3)):
        s.put(f'farm_sunflower_0{kind}', x, z, size, yaw, lean=lean, tint=1.15)
    for z, apart, count in ((14.6, 3.1, 9), (18.6, 3.0, 12), (24., 3.2, 14), (31., 3.6, 15)):
        for k in range(count):
            x = (k - (count - 1) / 2) * apart + s.any(-.9, .9)
            if z < 15. and abs(x - .4) < 4.4:                                          # the giant stands in a clearing of his own
                continue
            s.put(f'farm_sunflower_0{1 + int(s.rng.integers(0, 5))}', x, z + s.any(-1.6, 1.6), s.any(1.35, 1.75), s.any(0, 360), lean=s.any(-5, 5))
    s.put('own:wickerman', .4, 13.5, 1.0, 0)
    s.fire(.4, .5, 13.2, 1.6, 1.2, 4.)
    s.put('own:plough', -2.7, 5.9, 1.05, 14)
    s.put('signpost_meat_01', -4.9, 5.6, 1.15, 14, lean=5)
    for x, z, kind, yaw in ((-10.6, 5.4, 1, 6), (-7.1, 5.3, 2, -5), (7.3, 5.2, 3, 5), (10.8, 5.4, 1, -4)):
        s.put(f'farm_fence_wood_0{kind}', x, z, 1.25, yaw, lean=s.any(-3, 3))
    s.put('farm_cart', 4.0, 5.9, 1.25, -12, tint=1.1)
    for x, z, size, name in ((-.9, 7.3, 1.05, 'meat_piece_small_05'), (1.7, 7.4, 1.0, 'meat_piece_small_02'), (-8.6, 5.9, .8, 'meat_piece_small_03'), (8.8, 5.9, .85, 'meat_piece_small_07')):
        s.put(name, x, z, size, s.any(-30, 30))
    for x, z, size in ((-2.7, 5.0, .75), (2.6, 5.0, .7)):
        s.put('city:city_sewer_bones_06', x, z, size, s.any(-40, 40))
    s.lantern(-5.0, 3.0, 5.2, 1.2, .9)
    s.candles(.4, 6.5, 8, .9)
    return s.place(Ground(-26, 26, kind='soil', of='dirt', straw=1.5, bright=.66, seed=131, gloss=.10))


def larder():
    """The slaughter yard: the barn stands open, and what is hung up to drain has not all been cattle."""
    s = Den('farm', 431)
    s.put('farm_bigbarn', .6, 17.6, 1.52, 90)
    s.put('farm_shed', -10.0, 9.8, 1.35, 172)
    s.put('farm_watertower', 11.4, 14., 1.22, 0)
    # a gallows for sides of meat, across the yard
    beam = middle(model('farm', 'farm_dungeon_int_beam_01'))
    low, high = beam.box
    long = high[1] - low[1]
    for x, lean in ((-4.6, -3), (5.4, 4)):
        s.add(beam.size(1.7, 6.1 / long, 1.7).lean(lean).at(x=x, z=8.2))
    s.add(beam.size(1.5, 11.6 / long, 1.5).at(y=-5.8).lean(91.2).at(x=.4, y=5.75, z=8.1))
    for x, name, size, yaw in ((-3.2, 'city_flayed_bodies_04', .88, 12), (-1.4, 'city_hanging_corpse_02', 1.10, 0), (.5, 'city_flayed_bodies_04', .98, -20), (2.4, 'city_hanging_corpse_01', 1.04, 0), (4.1, 'city_flayed_bodies_04', .82, 30)):
        s.hang('city:' + name, x, 5.85, 8.0, size, yaw, tint=1.15)
    s.put('own:grindstone', -7.4, 6.2, 1.25, 16)
    s.put('own:cauldron', 7.3, 6.2, 1.1, 0)
    s.put('own:block', -1.0, 7.2, 1.15, -8)
    s.put('meat_trough', 2.2, 6.0, 1.3, 180)
    s.put('meat_trough', -4.4, 5.6, 1.2, 172)
    s.put('farm_foodcart_01', 11.3, 7.6, 1.28, 176)
    for x, z, kind, yaw in ((-12.6, 5.9, 1, 4), (11.4, 5.4, 2, -4)):
        s.put(f'farm_fence_wood_0{kind}', x, z, 1.2, yaw)
    for x, z, size in ((-1.0, 5.4, .42), (3.2, 5.0, .34), (.8, 7.0, .4), (-7.2, 5.2, .3)):
        s.put('farm_floor_meat', x, z, size, s.any(-90, 90), sunk=.02)
    for x, z in ((-5.7, 5.0), (6.6, 4.8)):
        s.put('city:city_sewer_bones_06', x, z, .75, s.any(-40, 40))
    s.lantern(-4.4, 5.5, 7.7, 1.45)
    s.lantern(5.3, 5.5, 7.7, 1.45)
    s.shine(.6, 2.0, 15.0, (9., 3.0, 1.2), 1., 3.6, .7, 3.2, .24)
    s.pool(.5, 6.0, 4., (1., .34, .16), .14)
    return s.place(Ground(-26, 26, kind='soil', of='dirt', straw=.8, veins=1.1, bright=.62, seed=137, gloss=.14), role='battle')


def well():
    """The well: it was dug too deep, and what lived down there has come up."""
    s = Den('farm', 433)
    s.put('farm_flathouse_with_meat', -7.6, 18., 1.36, 0)
    s.put('farm_well_meat', .8, 8.2, 1.62, 0)
    s.put('farm_prop_gate_meat', 9.6, 9.6, 1.42, -8)
    s.put('farm_prop_outhouse_meat', -9.2, 7.8, 1.35, 172)
    s.put('farm_wood_post_01', 5.6, 13.6, .92, 0)
    for x, z, name, size, yaw in ((-5.0, 11.4, 'farm_tree_02_big', 1.35, 0), (13.8, 13., 'farm_tree_01', 1.6, 0), (4.8, 24., 'farm_cottage', 1.5, -10), (-15.4, 12., 'farm_tree_02', 1.6, 0)):
        s.put(name, x, z, size, yaw)
    for x, z, kind, yaw in ((-12.9, 5.8, 2, 4), (-6.0, 6.1, 1, 10), (6.4, 6.0, 3, -6), (12.4, 6.2, 2, -8)):
        s.put(f'farm_wall_stone_0{kind}', x, z, 1.3, yaw)
    for x, z, name, size, yaw in ((-2.2, 7.0, 'meat_piece_small_03', 1.25, 0), (3.9, 7.1, 'meat_piece_small_02', 1.2, 30), (-3.8, 5.6, 'meat_piece_small_07', 1.0, 0), (2.5, 5.6, 'meat_piece_small_06', 1.1, 180), (-.6, 5.9, 'meat_piece_small_05', .9, 20), (8.2, 5.4, 'meat_piece_small_04', 1.1, 0)):
        s.put(name, x, z, size, yaw)
    for x, z, size in ((.9, 5.4, .5), (-4.8, 4.7, .32), (5.0, 4.7, .34)):
        s.put('farm_floor_meat', x, z, size, s.any(-90, 90), sunk=.02)
    s.put('own:handpump', -3.1, 6.4, 1.1, 12)
    s.lantern(1.0, 3.4, 7.2, 1.3)
    s.shine(.9, 1.9, 7.2, (12., 3.2, 2.0), 1., 3.0, .5, 2.6, .26)
    s.pool(.9, 5.8, 3.8, (1., .30, .18), .18)
    s.candles(-1.6, 5.2, 4, .4)
    return s.place(Ground(-26, 26, kind='soil', of='dirt', veins=2.2, straw=.7, bright=.62, seed=139, gloss=.14))


# ---- the Tangle ----

def camp():
    """A camp of the lost battalion: the tents are still standing, and no one has struck them for a hundred years."""
    s = Den('forest', 441)
    s.put('forest_tent_02', -5.2, 12.2, 1.28, 6, tint=1.15)
    s.put('forest_tent_01', 6.6, 11.0, 1.32, -10, tint=1.15)
    s.put('forest_tent_01', 13.8, 17., 1.3, 20)
    s.put('forest_tent_02', 2.0, 24., 1.35, -8)
    s.put('forest_weapon_rack', 2.6, 9.2, 1.32, 4)
    s.put('forest_crates_02', -9.4, 7.0, 1.12, 180)
    s.put('forest_crates_01', 9.7, 6.6, 1.05, 176)
    for x, z, kind, size, lean in ((-2.6, 8.4, 3, 1.35, -4), (3.9, 8.2, 1, 1.35, 5), (-12.6, 8., 6, 1.3, 4), (12.9, 7.8, 2, 1.3, -5)):
        s.put(f'forest_banners_0{kind}', x, z, size, s.any(-14, 14), lean=lean)
    for x, z, name, size, yaw in ((-15., 15., 'forest_tree_large_06', 1., 0), (17., 14., 'forest_tree_large_07', 1., 180), (-1.4, 17., 'forest_tree_large_02', .9, 0), (9.4, 21., 'forest_tree_large_04', 1., 0)):
        s.put(name, x, z, size, yaw, sunk=.4)
    # the fire they sat round is out; someone else has lit it since
    s.put('camp:camp_firepit', -3.4, 5.6, .9, 0)
    s.fire(-3.4, .18, 5.5, 1.1, 1.0, 3.0)
    s.pool(-3.4, 5.0, 3.2, (1., .55, .2), .24)
    for x, z, name, size, yaw in ((-6.2, 5.4, 'forest_bones_piles_02', .95, 180), (7.0, 5.6, 'forest_bones_piles_01', .9, 180), (9.0, 5.0, 'forest_bones_piles_03', .9, 170)):
        s.put(name, x, z, size, yaw)
    for x, z, name, size in ((-7.6, 5.2, 'forest_bush_02', .72), (7.7, 5.0, 'forest_bush_05', .75), (11.6, 5.1, 'forest_bush_01', .7), (-11.4, 5.2, 'forest_bush_01', .7)):
        s.put(name, x, z, size, s.any(-60, 60))
    s.put('own:wartable', 1.6, 6.0, 1.05, -6)
    s.put('own:armour', -.8, 7.0, 1.1, 8)
    s.put('own:drum', 5.0, 5.6, 1., -12)
    s.lantern(6.6, 4.3, 8.2, 1.4)
    s.shine(-5.2, 1.6, 9.4, (7., 3.6, 1.3), .8, 3., .5, 2.4, .14)
    for x, wide, share in ((2.2, 2.6, .13), (-7.4, 2.0, .10)):
        s.shafts.append(Shaft([(x - wide / 2, .0, 10.4), (x + wide / 2, .0, 10.4), (x + wide / 2 + 1.8, 13., 10.8), (x - wide / 2 + 1.8, 13., 10.8)], (.56, .92, .98, share)))
    return s.place(Ground(-26, 26, kind='soil', of='wood', moss=.34, wet=.05, bright=.62, seed=151, gloss=.18))


def battery():
    """The battery: they dug the great gun in to hold the road, and it is still loaded."""
    s = Den('forest', 443)
    s.put('forest_cannon', 1.6, 9.0, 1.72, 0, tint=1.12)
    s.put('common:barricade_pillager_02', -3.9, 8.6, 1.38, 180, tint=(1.0, 1.12, 1.12))
    s.put('own:mortar', -2.3, 6.6, 1.0, -18)
    s.put('own:gabion', 6.9, 6.9, 1.05, 8)
    s.put('common:barricade_military_decor_rocks_01', 6.4, 8.3, 2.0, 180, tint=(.86, 1.0, 1.0))
    s.put('common:barricade_military_decor_rocks_03', -.2, 7.0, 1.25, 180, tint=(.86, 1.0, 1.0))
    for x, z, kind, yaw, lean in ((-13.6, 9.6, 1, 6, -2), (-9.2, 9.9, 2, -4, 2), (-5.2, 10.8, 1, 4, -3), (6.2, 11.4, 2, 0, 2), (10.2, 10.2, 1, -6, 3), (14.4, 9.6, 2, 4, -2)):
        s.put(f'forest_trench_wall_0{kind}', x, z, 1.42, yaw, lean=lean)
    for x, z, lean, size in ((-6.7, 7.0, -30, 1.5), (-5.9, 6.7, -22, 1.4), (-5.0, 6.9, -34, 1.5), (-7.7, 6.8, -26, 1.45), (8.8, 7.0, 24, 1.4), (9.8, 6.8, 32, 1.5), (-10.9, 6.7, -28, 1.4), (11.9, 6.8, 28, 1.4)):
        s.put('forest_spike_0%d' % int(s.rng.integers(1, 5)), x, z, size, s.any(-30, 30), lean=lean, front=s.any(4, 16))
    s.put('common:barricade_military_decor_barrel_01', -9.2, 6.0, 1.25, 180)
    s.put('common:barricade_military_decor_barrel_02', 5.2, 6.4, 1.15, 180)
    s.put('common:barricade_military_decor_skulls_01', -4.9, 5.6, 1.05, 180)
    s.put('common:barricade_military_decor_skulls_02', 3.4, 5.6, 1.1, 180)
    for x, z, kind, size, lean in ((-4.4, 9.4, 1, 1.4, -5), (5.4, 9.8, 3, 1.4, 6), (-11.8, 8.4, 5, 1.35, 4), (12.6, 8.2, 4, 1.35, -4)):
        s.put(f'forest_banners_0{kind}', x, z, size, s.any(-14, 14), lean=lean)
    s.put('forest_dungeon_node', 9., 33., .95, 0, sunk=1.)
    for x, z, name, size, yaw in ((-14.6, 15., 'forest_tree_large_04', 1., 0), (-2.4, 19., 'forest_tree_large_03', 1., 0), (16.6, 15., 'forest_tree_large_01', 1., 0)):
        s.put(name, x, z, size, yaw, sunk=.4)
    for x, z in ((-7.8, 5.6), (6.6, 5.3)):
        s.put('city:city_gate_main_bridge_brazier_01', x, z, 1.15, 0, tint=(.8, .74, .68))
        s.fire(x, 1.05, z - .05, 1.35, 1., 2.8)
    for x, z, name, size in ((-3.6, 5.6, 'forest_bush_02', .66), (1.4, 5.7, 'forest_bush_01', .6), (10.7, 5.0, 'forest_bush_05', .75), (-11.6, 5.1, 'forest_bush_05', .75)):
        s.put(name, x, z, size, s.any(-60, 60))
    return s.place(Ground(-26, 26, kind='soil', of='wood', moss=.24, wet=.08, bright=.60, seed=157, gloss=.18), role='battle')


def ossuary():
    """The hill of heads: the battalion's dead were heaped up, and the forest has taken root in them."""
    s = Den('forest', 449)
    s.put('forest_skull_pile_03', -.6, 12.4, 1.75, 0, tint=1.15)
    s.put('forest_tree_large_02', .2, 14.6, .82, 0, y=3.2, tint=1.15)
    s.put('forest_skull_pile_02', -9.6, 9.6, 1.5, 20, tint=1.1)
    s.put('forest_skull_pile_04', 9.8, 10.4, 1.45, -10, tint=1.1)
    s.put('forest_skull_pile_01', 6.0, 7.4, .95, 10, tint=1.05)
    s.put('forest_skull_pile_01', -5.0, 7.0, .80, 160, tint=1.05)
    s.put('forest_tree_03', -8.9, 10.4, 1., 0, y=2.0)
    s.put('forest_tree_05', 9.4, 11.2, 1., 180, y=2.0)
    s.put('forest_faction_barricade_cart', 3.3, 7.7, 1.30, 168)
    s.put('forest_body_02', -6.6, 6.4, 1.2, 0)
    s.put('own:greatskull', -.4, 7.4, 1.35, 6, tint=.82)
    s.put('forest_body_04', 6.7, 5.4, 1.1, 180)
    s.put('forest_body_03', 7.4, 6.8, 1.35, 0)
    s.put('forest_overgrown_figures_03', -11.8, 6.8, 1.4, 170, tint=1.1)
    s.put('forest_overgrown_figures_01', 12.4, 7.0, 1.4, 190, tint=1.1)
    for x, z, kind, size in ((-3.4, 9.4, 1, 1.5), (1.6, 9.6, 2, 1.45), (4.9, 10., 5, 1.4), (-6.6, 8.6, 4, 1.4)):
        s.put(f'forest_weapon_{"sword" if kind < 3 else "axe" if kind == 4 else "spear"}_0{kind if kind < 3 else 1}', x, z, size, s.any(-30, 30), lean=s.any(-16, 16), y=.5 if kind < 3 else 0.)
    for x, z, size in ((-17., 17., 1.), (17.6, 17., 1.), (-6., 27., 1.05), (8., 28., 1.05)):
        s.put('forest_tree_large_05' if x < 0 else 'forest_tree_large_06', x, z, size, s.any(-30, 30), sunk=.5)
    for x, z, size, yaw in ((-7.9, 5.3, .5, 0), (4.9, 5.0, .48, 90), (10.6, 5.6, .6, 0)):
        s.put('common:coven_node_prop_08' if size < .55 else 'common:coven_node_prop_07', x, z, size, yaw)
    s.shine(-7.9, .8, 4.9, (1.4, 3.8, 6.8), .8, 1.9, .3, 1.5, .16)
    s.shine(10.6, .9, 5.2, (1.4, 3.8, 6.8), .8, 1.9, .3, 1.5, .16)
    s.candles(-.8, 6.6, 8, .9)
    s.candles(-3.8, 5.4, 4, .4)
    s.candles(2.0, 5.5, 5, .5)
    for x, wide, share in ((-1.6, 3.0, .17), (1.8, 2.0, .13)):
        s.shafts.append(Shaft([(x - wide / 2, 1., 10.6), (x + wide / 2, 1., 10.6), (x + wide / 2 + 1.8, 13., 11.), (x - wide / 2 + 1.8, 13., 11.)], (.56, .92, .98, share)))
    s.shine(.2, 6.2, 9.6, (3.2, 5.6, 6.2), 1., 4.4, .8, 3.4, .10)
    return s.place(Ground(-26, 26, kind='soil', of='wood', moss=.36, wet=.05, bright=.60, seed=163, gloss=.16))


# ---- the Shroud ----

def catch():
    """The catch: it took every boat in the harbour to land it, and they are still cutting."""
    s = Den('coast', 461)
    s.put('coast_big_fish', .5, 10.2, 1.42, 180, tint=1.2, sunk=2.2)
    s.put('coast_fish_rack_02', -9.4, 9.4, 1.22, 84, tint=1.1)
    s.put('coast_fish_rack_02', 9.6, 8.2, 1.2, 96, tint=1.1)
    s.put('coast_lamppost_with_lights_01', -11.4, 7.0, 1.05, 0)
    s.put('coast_lamppost_with_lights_02', 6.7, 7.4, 1.05, 0)
    for x, y, z in ((-12.4, 4.7, 6.7), (5.6, 4.4, 7.0), (7.7, 4.4, 7.0)):
        s.lamps.append(Lamp((x, y, z), (6.2, 3.0, .95), 2.6, .2))
        s.glows += [Glow((x, y, z - .1), 1.9, (1., .52, .16, .22)), Glow((x, y, z - .12), .6, (1., .8, .4, .4))]
    s.put('coast_big_fish_destroyed_01', 7.6, 5.9, .62, 180)
    for x, z, name, size, yaw, tint in ((-4.2, 6.2, 'coast_crate', .95, 24, .8), (-9.0, 5.8, 'coast_crate', .8, -12, .75), (4.0, 6.0, 'coast_barrel', .92, 40, .75), (11.8, 6.0, 'coast_barrel', 1., 0, .75), (-9.9, 5.4, 'coast_barrel', .9, 0, .75)):
        s.put(name, x, z, size, yaw, tint=tint)
    s.put('coast_harpoon_01', -3.0, 6.6, 1.10, 180, lean=12, y=-.35, tint=1.2)
    s.put('coast_harpoon_01', 2.6, 6.4, 1.05, 0, lean=-6, y=-.35, tint=1.2)
    s.put('coast_harpoon_02', 9.2, 5.4, 1.1, 0, lean=16, y=-.3, tint=1.2)
    s.put('own:trypot', -6.2, 7.2, 1.1, 14)
    s.shine(-6.2, .9, 5.4, (9., 3.2, 1.), .9, 2.4, .4, 2.4, .12)
    s.hang('own:tackle', 4.4, 9., 8.6, 1.1, tint=(.52, .46, .44))
    s.put('common:chirurgeon_node_bucket', 1.2, 7.0, .85, 180)
    for x, z, kind, size, yaw in ((-1.0, 5.4, 1, .9, 30), (.4, 5.0, 3, .85, -30), (3.0, 5.0, 2, .8, 60), (-3.2, 5.0, 5, .85, 10), (5.4, 4.8, 4, .8, 200), (-7.2, 4.7, 1, .8, 160)):
        s.put(f'coast_fish_single_0{kind}', x, z, size, yaw)
    s.put('coast_boat_01', 13.6, 14.5, 1.05, 200, lean=6, sunk=.4)
    s.put('coast_scaffolding_01', -14.6, 12., 1.3, 10)
    # it is tied down, dead or not
    for x, z, lean in ((-3.9, 7.4, -18), (5.5, 7.5, 16), (-1.7, 6.9, -10)):
        s.put('forest:forest_spike_02', x, z, .62, 0, lean=lean, sunk=.3)
    s.rope((-.7, 2.7, 9.0), (-4.0, .75, 7.3), .15, 1.2)
    s.rope((3.5, 3.0, 9.0), (5.6, .8, 7.4), .12, 1.2)
    s.rope((1.0, 3.3, 8.9), (-1.8, .7, 6.8), .12, 1.2)
    s.pool(.8, 6.4, 5.2, (.86, .06, .05), .34)
    s.pool(2.0, 5.2, 2.8, (.80, .05, .05), .26)
    s.shine(1.4, 1.6, 7.6, (7.5, 3.2, 1.6), .8, 3.4, .6, 2.6, .14)
    s.candles(-1.6, 7.2, 4, .4)
    return s.place(Ground(-26, 26, kind='soil', of='sand', tide=9.5, bright=.50, earth=(.42, .44, .45), seed=167, gloss=.36), role='battle')


def wreck():
    """The wreck: she came in with nobody at the wheel, and something was still holding on to her cargo."""
    s = Den('coast', 463)
    s.put('coast_dungeon_entrance', .6, 13.2, 1.18, 0, tint=1.1)
    s.put('coast_boat_02', -6.6, 8.6, 1.42, 172, lean=-7, sunk=.35, tint=1.15)
    s.put('coast_boat_01', 9.8, 12.6, 1.12, 168, lean=16, sunk=.8, tint=1.1)
    s.put('coast_obstacle_02', 4.6, 7.4, 1.36, 180, tint=1.05)
    s.put('coast_obstacle_01', 9.6, 6.6, 1.2, 186, tint=1.05)
    s.put('own:shipwheel', .9, 6.9, 1.1, -10, lean=-6)
    s.put('own:cannon', -2.9, 5.8, 1.05, 20)
    s.put('coast_chest', 7.6, 5.4, .8, 188, lean=-8, tint=1.05)
    s.put('coast_coral_group_01', -11.4, 7.0, 1.05, 180, tint=1.)
    s.put('coast_driftwood_01', 12.6, 6.0, .7, 160)
    for x, z, name, size, lean in ((-3.9, 10., 'coast_post_extra_tall_01', 1.15, -8), (6.9, 10.6, 'coast_post_extra_tall_02', 1.2, 10), (-9.8, 11.6, 'coast_post_extra_tall_03', 1.2, 6), (13.6, 9., 'coast_post_tall_02', 1.2, -8), (-14.4, 9.4, 'coast_post_tall_01', 1.2, 7)):
        s.put(name, x, z, size, s.any(-40, 40), lean=lean, sunk=.4)
    for x, z, name, size, yaw, tint in ((-5.6, 5.4, 'coast_barrel', .85, 0, .72), (2.6, 5.6, 'coast_crate', .85, 30, .75), (-8.8, 5.5, 'coast_crate', .9, -14, .75)):
        t = middle(model('coast', name)).size(size).lean(90 if name.endswith('barrel') and x < 0 else s.any(-10, 10)).turn(yaw)
        lo, hi = t.box
        s.add(t.tint(tint).at(x=x, y=-lo[1] - .1, z=z))
    for x, z, name, size in ((-.6, 5.3, 'coast_starfish_02', .5), (4.6, 5.0, 'coast_starfish_04', .5), (-6.2, 5.0, 'coast_starfish_01', .5)):
        s.put(name, x, z, size, s.any(0, 90))
    for x, top, z, name, size in ((-1.8, 7.6, 12.4, 'coast_buyos_07', 1.2), (3.4, 7.4, 12.4, 'coast_buyos_05', 1.1), (4.6, 5.8, 12.2, 'coast_buyos_03', 1.1), (-3.2, 5.6, 12.2, 'coast_buyos_01', 1.2)):
        s.hang(name, x, top, z, size)
    s.put('coast_lamppost_with_lights_01', -13.0, 8.2, 1.05, 0)
    s.lantern(-3.8, 5.6, 9.2, 1.4)
    s.lantern(6.6, 5.4, 9.8, 1.4)
    s.shine(4.4, 1.6, 6.4, (4.6, 1.8, 3.8), .7, 2.6, .5, 2.4, .16)
    s.shine(.6, 4.6, 12., (3.2, 5.0, 5.8), .8, 4.4, .8, 4., .10)
    s.pool(4.2, 5.6, 2.8, (.9, .4, .74), .12)
    s.candles(1.9, 6.0, 4, .4)
    return s.place(Ground(-26, 26, kind='soil', of='sand', tide=7.8, bright=.50, earth=(.42, .44, .45), seed=173, gloss=.38))


def reef():
    """The reef: at low water one can walk into it. It is said that the singing comes from the highest of the towers."""
    s = Den('coast', 467)
    s.put('coast_coral_group_03', -7.8, 10.2, 1.06, 180, tint=1.1)
    s.put('coast_coral_group_05', 8.4, 11.2, 1.05, 186, tint=1.1)
    s.put('coast_coral_group_02', 1.6, 9.4, 1.12, 180, tint=1.1)
    s.put('coast_coral_group_04', -2.4, 16.5, 1.35, 180, tint=1.05)
    s.put('coast_coral_group_05', 3.6, 22., 1.5, 170)
    s.put('coast_coral_group_03', -14.6, 17., 1.3, 190)
    s.put('coast_coral_group_04', 15.4, 15., 1.3, 176)
    s.put('coast_coral_group_01', -12.4, 7.2, 1.0, 184, tint=1.05)
    s.put('coast_coral_group_01', 6.0, 7.0, .95, 178, tint=1.05, mirror=True)
    s.put('coast_coral_04', 12.4, 7.2, 1.1, 180, tint=1.05)
    s.put('coast_coral_05', -4.4, 7.4, .95, 180, tint=1.05)
    for x, z, name, size, yaw in ((-2.6, 6.2, 'coast_coral_small_01', .95, 0), (3.6, 5.8, 'coast_coral_small_02', .85, 0), (9.4, 5.6, 'coast_coral_small_04', .9, 0), (-9.2, 5.6, 'coast_coral_small_02', .9, 180), (5.6, 5.6, 'coast_coral_single_09', .9, 0)):
        s.put(name, x, z, size, yaw, tint=1.1)
    for x, z, name, size in ((-1.0, 5.2, 'coast_starfish_02', .55), (2.0, 4.8, 'coast_starfish_01', .5), (-5.6, 5.0, 'coast_starfish_03', .55), (6.6, 4.9, 'coast_starfish_04', .5)):
        s.put(name, x, z, size, s.any(0, 90))
    s.put('coast_deadfish_01', 11.4, 5.4, .5, 20)
    s.put('own:conch', 1.2, 6.6, 1.0, -14, tint=.82)
    s.shine(1.1, 1.5, 5.3, (3.0, 5.8, 6.4), 1., 2.4, .4, 1.8, .22)
    # what glows in the hollows
    for x, y, z, k in ((-7.6, 3.6, 7.8, 1.), (-6.4, 6.4, 8.0, .7), (1.0, 2.4, 7.2, 1.), (8.6, 4.4, 8.8, 1.), (9.4, 7.0, 9., .7), (-2.3, 4.0, 14., .8), (5.8, 1.4, 5.6, .6)):
        s.shine(x, y, z, (3.0, 5.8, 6.4) if x < 5 else (6.2, 2.6, 5.2), k, 2.2, .4, 2.0, .16)
    s.pool(1., 5.6, 4., (.42, .86, .94), .12)
    s.pool(8.4, 6.6, 3., (.92, .44, .78), .10)
    s.candles(-3.6, 5.4, 4, .4)
    s.candles(4.8, 5.2, 4, .4)
    return s.place(Ground(-26, 26, kind='soil', of='sand', tide=6.4, bright=.50, earth=(.42, .45, .46), seed=179, gloss=.42))


ROOMS = {'dd2_city': {'room-cistern': cistern, 'room-graves': graves, 'room-nave': nave},
         'dd2_farm': {'room-field': field, 'room-larder': larder, 'room-well': well},
         'dd2_forest': {'room-camp': camp, 'room-battery': battery, 'room-ossuary': ossuary},
         'dd2_coast': {'room-catch': catch, 'room-wreck': wreck, 'room-reef': reef}}
