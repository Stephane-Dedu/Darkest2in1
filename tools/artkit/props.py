"""The dungeon's objects (curios, blockers, traps), put together from DD2's own models.

Every maker gives the states of one object: as it stands there, and after the heroes have used it.
Measures: x right, y up, z away; a hero is 2.8 high; the front of an object looks at the viewer (-z).

  python props.py sheet out.png [id…]     contact sheet, both states of each
"""
import functools
import sys

import numpy as np

import altar
import crafted
import flesh
from things import Paint, Thing, block, lathe, library, shape, take, tube

STAGE = {}          # id -> (maker, where it stands: 'hall', 'room', 'block', 'trap'; 'scenery' is only looked at)


def prop(*ids, kind='hall'):
    def keep(maker):
        for i in ids:
            STAGE[i] = (maker, kind)
        return maker
    return keep


@functools.lru_cache(None)
def part(where, name, *parts, yaw=0):
    """A model standing on the ground, its painted side to the front."""
    return take(where, name, *parts).turn(yaw).grounded()


@functools.lru_cache(None)
def loose(where, name, number, *parts, yaw=0, least=30):
    """One loose piece of a big model (numbers as on the contact sheets), standing on the ground."""
    return take(where, name, *parts).turn(yaw).grounded().islands(least)[number].grounded()


# --- pieces used again and again -------------------------------------------------------------------------------------

def cache(number):
    """From the academics' supply depot: 13 pack, 33 small chest, 31 kite shield, 19 round shield, 20 lock plate,
    23 and 28 red seals, 24 and 27 sealed letters, 26 and 30 jars, 15 chain with papers, 29 chain, 8 and 10 scrolls."""
    return loose('common', 'academic_cache', number, yaw=180)


def wagon(number):
    """From the wagon of the assistance node: 0, 22, 24, 26, 32 barrels, 18 bedroll, 31 chest, 28 barrel lid, 33 hay."""
    return loose('common', 'common_story_assist_prefab', number, 'story_assist_wagon', least=40)


def goods(number):
    """From the Hoarder's stall: 39 bright pouch, 77 bag, 82 bottles, 66 painting, 65 book, 20 sword, 9 and 17 kegs."""
    return loose('common', 'common_hoarder_prefab', number, yaw=180, least=40)


def crate():
    return part('coast', 'coast_crate')


def wood():
    """A plank's paint: the crate's own, a strip of one board."""
    return crate().meshes[0].paint


def painted(thing, axis, sign, keep=.8):
    """The patch of paint worn by the faces that look along an axis: (u from, to), (v from, to)."""
    m = thing.meshes[0]
    corner = m.points[m.faces]
    flat = np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0])
    size = np.linalg.norm(flat, axis=1)
    side = np.abs(flat[:, axis]) > .85 * size
    reach = corner[:, :, axis].mean(1) * sign
    side &= (reach > np.quantile(reach[side], .4)) & (size > np.quantile(size[side], .5))
    uv = m.uv[m.faces[side]].reshape(-1, 2)
    low, high = np.quantile(uv, (1 - keep) / 2, 0), np.quantile(uv, (1 + keep) / 2, 0)
    return (low[0], high[0]), (low[1], high[1])


@functools.lru_cache(None)
def boards():
    """Where on the crate's paint its front lies: (u from, to), (v from, to)."""
    return painted(crate(), 2, -1)


def plank(length, wide, thick):
    """A board lying along x, painted like the big crate's."""
    board = part('common', 'barricade_gaunt_02', yaw=180).islands(30)[6]
    low, high = board.box
    board = board.at(-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -(low[2] + high[2]) / 2)
    way = np.degrees(np.arctan2(high[0] - low[0], high[1] - low[1]))
    board = board.lean(-way).lean(90)
    low, high = board.box
    return board.size(length / (high[0] - low[0]), wide / (high[1] - low[1]), thick / (high[2] - low[2])).at(0, 0, 0)


def table(wide=2.4, high=1.1, deep=1.1):
    """A table of rough boards."""
    out = Thing([])
    for i in range(3):
        z = (i - 1) * deep / 3
        out += plank(wide * (1 - .04 * (i % 2)), deep / 3 * .96, .1).lean(front=90).at(.03 * (i - 1), high, z)
    out += plank(wide, .2, .1).at(0, high - .12, -deep / 2 + .06)
    for x in (-1, 1):
        for z in (-1, 1):
            out += plank(high, .17, .14).lean(90 + 4 * x).at(x * (wide / 2 - .18), high / 2, z * (deep / 2 - .15))
    return out


def scattered(piece, count, wide, deep, seed=1, lie=80, size=(.9, 1.15)):
    """Copies of a piece thrown on the ground."""
    r = np.random.default_rng(seed)
    out = Thing([])
    for _ in range(count):
        out += (piece.lean(r.uniform(-lie, lie), 0).turn(r.uniform(-70, 70)).size(r.uniform(*size)).grounded(.02)
                .at(r.uniform(-wide, wide) / 2, 0, r.uniform(-deep, deep) / 2))
    return out


def chest(size=1.7):
    """The depot's small chest, its front square to the viewer."""
    return cache(33).turn(-45).grounded().size(size)


def opened(box, at, way=108, inside=.97):
    """A chest (square to the viewer) with its lid thrown back: cut at a height, both halves hollow."""
    under, lid = box.cut((0, 1, 0), at)
    points = np.concatenate([m.points for m in under.meshes])
    rim = points[points[:, 1] > at - .01]
    low, high = rim.min(0), rim.max(0)
    wide, deep = high[0] - low[0], high[2] - low[2]
    middle = (low[0] + high[0]) / 2, (low[2] + high[2]) / 2
    under += block(wide * inside, .02, deep * inside, wood(), *boards()).tint(.1, .085, .07).at(middle[0], at - .05, middle[1])
    lid += block(wide * .985, .02, deep, wood(), *boards()).tint(.5, .42, .34).at(middle[0], at + .005, middle[1])
    return under + lid.at(0, -at, -high[2]).lean(front=-way).at(0, at - .03, high[2] - .02)


def used(thing, by=.62):
    return thing.tint(by)


# --- everywhere ------------------------------------------------------------------------------------------------------

@prop('discarded_pack')
def discarded_pack():
    pack, roll = cache(13).size(1.25), wagon(18)
    a = (pack.turn(-12) + roll.turn(8).at(0, 1.33, 0) + cache(26).size(.8).lean(25).at(.78, 0, -.2)
         + cache(8).size(.6).lean(80).at(-.8, .1, -.35))
    b = (pack.size(1.08, .72, 1).turn(-12).lean(-7).at(-.3, 0, .1) + roll.size(1.1, .55, 1.1).turn(30).grounded().at(.75, 0, -.35)
         + cache(8).size(.6).lean(85).at(.1, .06, -.75))
    return a, used(b, .7)


@prop('sconce')
def sconce():
    post = part('common', 'lamp_01').size(.88)
    keg = wagon(24).lean(90).grounded().tall(.85)
    torch = part('cave', 'caves_torch_01').size(.42)
    a = (post.at(.25, 0, .3) + keg.at(-.45, 0, -.1)
         + torch.lean(-12).at(-.55, .35, -.12) + torch.lean(9).at(-.36, .4, 0) + torch.lean(24).at(-.28, .3, -.15))
    return a, post.at(.25, 0, .3).tint(.6) + keg.at(-.45, 0, -.1).tint(.7)


@prop('crate')
def big_crate():
    big, small = crate().size(1.12), part('common', 'inn_embark_crate_02')
    a = big.turn(18).at(-.2, 0, .1) + small.size(1.25).turn(-22).at(.78, 0, -.3)
    under, lid = big.cut((0, 1, 0), 1.18)
    hollow = block(1.0, .02, 1.0, wood(), *boards()).tint(.06).at(0, 1.12, 0)
    b = (under + hollow).turn(18).at(-.2, 0, .1) + lid.at(0, -1.2, 0).lean(front=74).turn(-20).grounded().at(.78, 0, -.45)
    return a, used(b, .85)


@prop('sack')
def sacks():
    sack = part('common', 'inn_embark_sack')
    a = sack.size(1.75).turn(10).at(-.3, 0, .1) + sack.size(1.25).turn(-40).lean(12).at(.55, 0, -.25)
    b = sack.size(2.0, .62, 1.7).at(-.3, 0, .1) + sack.size(1.5, .5, 1.3).turn(-40).at(.6, 0, -.25)
    return a, used(b, .75)


@prop('unlocked_strongbox', 'goal_strongbox', 'thanks_chest')
def strongbox():
    return chest(1.75).turn(16), opened(chest(1.75), .5).turn(16)


@prop('locked_strongbox', 'bandits_trapped_chest')
def locked_strongbox():
    chain, lock = cache(15), cache(20)
    a = chest(1.75).turn(12) + chain.wide(2.0).at(.02, .32, -.95) + lock.size(.8).turn(8).at(-.05, .08, -1.02)
    b = opened(chest(1.75), .5).turn(12) + lock.size(.8).lean(80).at(-1.05, .1, -.75) + chain.wide(1.5).size(1, .5, 1).at(.85, .02, -1.05)
    return a, b


@prop('heirloom_chest')
def heirloom_chest():
    crest, seal, letter = cache(31).size(.95), cache(23).size(.75), cache(24).size(.75)
    a = chest(2.35).turn(10) + crest.lean(-14).at(1.2, 0, -.95) + letter.at(-.4, .2, -1.3) + seal.at(-.4, .78, -1.33)
    b = opened(chest(2.35), .68).turn(10) + crest.lean(-40).at(1.45, 0, -.9).tint(.8)
    return a, b


@prop('secret_stash')
def secret_stash():
    rocks = part('common', 'barricade_military_decor_rocks_02', yaw=180)
    sack = part('common', 'inn_embark_sack')
    a = (rocks.size(1.25).at(0, 0, .35) + chest(1.05).turn(18).at(-.2, .42, .1) + sack.size(1.2).at(.75, .15, .05)
         + rocks.size(.8, .7, .8).at(.2, 0, -.55))
    b = (rocks.size(1.25).at(0, 0, .35) + opened(chest(1.05), .3).turn(18).at(-.2, .42, .1)
         + sack.size(1.3, .5, 1.2).at(.75, .15, .05) + rocks.size(.8, .7, .8).at(.2, 0, -.55))
    return a, used(b, .85)


@prop('eldritch_altar', 'corrupted_altar', kind='room')
def eldritch_altar():
    bowl = part('common', 'chirurgeon_node_pot', yaw=180)
    slab = part('common', 'chirurgeon_node_altar', 'table')
    candles = part('city', 'city_prop_candles_01')
    base = slab.size(.62, .5, .5).tint(.75, .7, .9)
    a = base + bowl.size(.95).at(0, .82, 0).tint(1.1, .9, 1.25) + candles.size(.55).at(-.95, .83, -.25) + candles.size(.5).at(.95, .83, -.2)
    b = base + bowl.size(.95).lean(12).at(0, .78, 0).tint(.55, .5, .6)
    return a, b


# --- the Sprawl (Ruins) ----------------------------------------------------------------------------------------------

@prop('stack_of_books')
def stack_of_books():
    one, two = part('city', 'city_resist_node_book_stack_04', yaw=180), part('city', 'city_resist_node_book_stack_02')
    pile = part('city', 'city_book_pile_03_unlit', yaw=180)
    a = one.size(1.12).at(-.2, 0, -.15) + two.size(.78).at(.55, 0, .45)
    return a, used(pile.size(.62, .75, .8), .95) + one.size(.62).lean(8).at(-.2, .1, .1).tint(.7)


@prop('altar_of_light', kind='room')
def altar_of_light():
    altar = part('common', 'altar_of_hope_mdl', yaw=180)
    return altar.size(.42), altar.size(.42).tint(.45)


@prop('bookshelf')
def bookshelf():
    return (part('city', 'city_dungeon_int_bookcase_01', yaw=180).size(.98).turn(-8),
            part('city', 'city_dungeon_int_bookcase_02', yaw=180).size(.95))


@prop('locked_display_cabinet')
def display_cabinet():
    case = part('city', 'city_dungeon_int_bookcase_01', yaw=180).size(1.05, .8, .9)
    chain, lock = cache(15), cache(20)
    a = (case + chain.wide(2.0).at(-.05, 1.15, -.85) + chain.wide(2.0).size(-1, 1, 1).at(.05, .75, -.88)
         + lock.size(.72).at(0, .8, -.98))
    b = case.tint(.55) + lock.size(.72).lean(75).at(-.8, .1, -1.0) + chain.wide(1.6).size(1, .4, 1).at(.4, .02, -1.0)
    return a, b


@prop('alchemy_table')
def alchemy_table():
    pots, bowls = part('farm', 'farm_dungeon_int_pots_04', yaw=180), part('farm', 'farm_dungeon_int_pots_02')
    top = table(2.3, 1.12, 1.0).tint(1.2)
    a = (top + goods(82).size(.95).tint(1.5).at(.55, 1.17, 0) + bowls.size(.85).at(-.25, 1.17, -.15) + cache(26).size(.75).at(-.85, 1.17, .1)
         + part('city', 'city_prop_candles_01').size(.36).at(1.0, 1.17, -.25) + wagon(24).lean(90).grounded().tall(.7).at(-.55, 0, .1))
    b = top.tint(.75) + pots.size(.5).at(.1, 1.17, 0).tint(.55) + cache(26).size(.75).lean(85).at(-.7, 1.2, -.1).tint(.6)
    return a, b


@prop('confession_booth')
def confession_booth():
    booth = part('farm', 'farm_prop_outhouse', yaw=180).size(1.08)
    sign = part('city', 'city_resist_node_spike_04').only((None, 1.35, None), (None, 2.2, None)).grounded()
    candles = part('city', 'city_prop_candles_02')
    booth = booth.tint(.85, .8, .85) + sign.size(1.15, 1.25, .8).tint(1.5, 1.25, .8).at(.32, 1.62, -1.1)
    return booth + candles.size(.5).at(-.95, 0, -1.05), booth.tint(.5)


@prop('iron_maiden')
def iron_maiden():
    cage = part('cave', 'caves_hanging_cages_02')
    cage = cage.only((None, None, None), (None, 3.35, None)).grounded()
    stone = part('common', 'barricade_military_decor_rocks_03', yaw=180)
    a = cage.size(.92).at(0, .08, 0) + stone.size(.75, .5, .8).at(0, 0, .15)
    return a.tint(1.25), a.tint(.6, .5, .5)


@prop('suit_of_armor', kind='room')
def suit_of_armor():
    statue = part('city', 'city_gate_main_bridge_statue_01')
    shield, sword = cache(31), part('city', 'city_resist_node_spike_04')
    a = statue.size(.72) + shield.size(1.05).at(-.75, 0, -.75) + sword.size(1.25).lean(-6).at(.82, 0, -.5)
    return a, statue.size(.72).tint(.55) + shield.size(1.05).lean(70).at(-.6, .02, -.9).tint(.7)


@prop('holy_fountain', kind='room')
def holy_fountain():
    wall = fountain().size(.78)
    return wall.tint(1.15, 1.15, 1.2), wall.tint(.5)


def fountain(wide=1.45, high=5.0):
    """The spout with the stone face, cut out of the oasis' wall and given a gable."""
    whole = part('common', 'common_oasis_prefab', 'main')
    middle, slope = .05, .75
    piece = whole.cut((1, 0, 0), middle + wide)[0].cut((1, 0, 0), middle - wide)[1]
    for side in (-1, 1):
        n = np.array([side * slope, 1, 0])
        piece = piece.cut(n, (high + side * slope * middle) / np.linalg.norm(n))[0]
    # The wall bends in the middle of the spout: pressed flat, one lamp lights both halves alike.
    return piece.grounded().size(1, 1, .12).faceted()


def coffin_of_stone(lid=True):
    """A stone coffin: DD2's carved grave slab drawn out to a chest, the altar's slab on top."""
    side = part('common', 'gravestone_10')
    top = part('common', 'chirurgeon_node_altar', 'table')
    _, slab = top.cut((0, 1, 0), 1.28)
    body = side.size(1.75, 1.05, 3.0).grounded()
    cover = slab.grounded().size(.76, .75, .5).tint(1.35, 1.25, 1.2)
    return body, cover


@prop('sarcophagus', kind='room')
def sarcophagus():
    body, cover = coffin_of_stone()
    bones = part('common', 'chirurgeon_node_skeletons_01', yaw=180)
    a = body + cover.at(0, 1.02, 0)
    b = body + bones.size(.75, .8, .7).at(0, .92, .1) + cover.lean(-52).at(1.5, .55, -.15)
    return a, used(b, .75)


@prop('locked_sarcophagus', kind='room')
def locked_sarcophagus():
    body, cover = coffin_of_stone()
    chain, lock = cache(15), cache(20)
    a = body + cover.at(0, 1.02, 0) + chain.wide(2.5).at(0, .45, -.82) + lock.size(.85).at(0, .28, -.95)
    b = body + cover.lean(-52).at(1.5, .55, -.15) + part('common', 'chirurgeon_node_skeletons_01', yaw=180).size(.75, .8, .7).at(0, .92, .1)
    return a, used(b + lock.size(.85).lean(80).at(-1.2, .1, -.9), .75)


@prop('decorative_urn')
def decorative_urn():
    basin, _ = part('common', 'altar_of_hope_mdl', yaw=180).cut((0, 1, 0), 3.72)
    basin = basin.grounded()
    a = basin.size(.42, .5, .42) + part('forest', 'forest_body_04').size(.5).at(.05, 1.72, .1)
    return a, basin.size(.42, .5, .42).cut((.45, 1, .1), 1.15)[0].tint(.6)


# --- the Foetor (Warrens) --------------------------------------------------------------------------------------------

@prop('dinner_cart')
def dinner_cart():
    a = part('farm', 'farm_foodcart_01', yaw=180).size(.92)
    return a, used(part('farm', 'farm_foodcart_02', yaw=180).size(.92), .55)


@prop('knife_rack')
def knife_rack():
    rack, axe = part('common', 'beastmen_node_rack_02', yaw=180), part('camp', 'camp_axe').lean(90).grounded().tall(1.05)
    sword = goods(20).size(1.15)
    a = (rack.size(1.3) + axe.lean(174).at(-.62, 1.62, -.5) + sword.lean(168).at(.05, 1.62, -.5) + axe.size(-1, 1, 1).lean(186).at(.62, 1.6, -.5)
         + axe.lean(28).at(-1.15, 0, -.35))
    return a, used(rack.size(1.3), .6)


@prop('pile_of_bones')
def pile_of_bones():
    skulls, bones = part('common', 'barricade_military_decor_skulls_01', yaw=180), part('common', 'chirurgeon_node_skeletons_07')
    few = part('common', 'barricade_military_decor_skulls_02', yaw=180)
    return (bones.size(1.15).at(.45, 0, .35) + skulls.size(1.05).at(-.25, 0, -.1),
            used(bones.size(1.1, .7, 1.1).at(.4, 0, .3) + few.size(1.1).at(-.4, 0, -.2), .7))


@prop('occult_scrawlings')
def occult_scrawlings():
    candles = part('city', 'city_prop_candles_02')
    earth = crafted.heap(2.7, .24, 1.3, seed=7, moss=.1).at(0, 0, .02)
    a = crafted.scrawled_stone().lean(-4, -3).at(0, -.06, .14) + earth + candles.size(.62).at(-1.0, 0, -.62) + candles.size(-.48, .48, .48).at(1.0, 0, -.66)
    return a, used(crafted.scrawled_stone().lean(-11, -4).at(0, -.12, .2) + earth, .5)


@prop('moonshine_barrel')
def moonshine_barrel():
    barrel = part('coast', 'coast_barrel', yaw=180)
    a = (barrel.at(-.1, 0, .1) + cache(26).size(.75).at(-.95, 0, -.45) + cache(30).size(.7).at(.85, 0, -.5)
         + part('farm', 'farm_dungeon_int_pots_02').size(.65).at(-.1, 1.48, 0))
    b = barrel.lean(90).turn(28).grounded(.05).at(0, 0, .1) + cache(26).size(.75).lean(80).at(-1.0, .1, -.5)
    return a, used(b, .7)


@prop('pile_of_scrolls')
def pile_of_scrolls():
    r = np.random.default_rng(12)
    stack = Thing([])
    for level, count in enumerate((7, 6, 4, 2)):
        for k in range(count):
            thick = .150 * r.uniform(.86, 1.08)
            stack += crafted.scroll(r.uniform(.75, 1.05), thick, seed=level * 10 + k, ribbon=k % 2 == 0).turn(90 + r.uniform(-14, 14)).at(
                (k - (count - 1) / 2) * .315 + r.normal(0, .014) - .05 * level, .14 + level * .255, r.normal(0, .06) + .1)
    lying = (crafted.scroll(1.05, .14, 91).turn(12).at(.95, .14, -.80) + crafted.seal(.09).at(.88, .20, -.95) + crafted.scroll(.85, .12, 92).turn(-24).at(-1.05, .12, -.74))
    wax = part('city', 'city_prop_candles_02').size(.5).at(-1.35, 0, -.35)
    a = (stack + lying + crafted.scroll(.95, .115, 93, ribbon=False).turn(9).at(-.20, 1.06, -.12) + crafted.written_page(.56, .92).lean(8, -16).at(.62, .98, -.46) + wax)
    rest = Thing([])                           # pulled apart and left
    for k, (x, z, turn) in enumerate(((-1.1, -.2, 20), (-.55, .25, -48), (-.1, -.45, 8), (.42, .15, 62), (.85, -.35, -18), (.15, .5, -80), (1.25, .2, 35))):
        rest += crafted.scroll(r.uniform(.7, 1.0), .13, seed=40 + k, ribbon=False).turn(turn).at(x, .13, z)
    page = crafted.written_page(.56, .92).lean(0, 82).at(-.45, .06, -.1)
    return a, used(rest + page + wax, .7)


@prop('skull_altar', 'animalistic_shrine', kind='room')
def skull_altar():
    slab, pile = part('common', 'chirurgeon_node_altar', 'table'), part('city', 'roadevent_city_corpse')
    candles = part('city', 'city_prop_candles_01')
    a = (slab.size(.62, .55, .55) + pile.size(.85).at(0, .92, .1) + candles.size(.5).at(-.95, .93, -.3) + candles.size(.45).at(.95, .93, -.3))
    return a, slab.size(.62, .55, .55).tint(.6) + part('common', 'barricade_military_decor_skulls_02', yaw=180).at(.1, .92, 0).tint(.55)


@prop('sacrificial_stone', 'infected_corpse', kind='room')
def sacrificial_stone():
    slab, corpse = part('common', 'chirurgeon_node_altar', 'table'), part('common', 'chirurgeon_node_corpse', yaw=180)
    a = slab.size(.74, .66, .62) + corpse.size(.78).at(0, .22, -.42)
    return a, slab.size(.74, .66, .62).tint(.6)


@prop('makeshift_dining_table', kind='room')
def dining_table():
    top = table(3.0, 1.0, 1.1)
    pots, gore = part('farm', 'farm_dungeon_int_pots_04', yaw=180), part('farm', 'farm_prop_pots', yaw=180)
    a = (top + pots.size(.8).at(-.55, 1.05, -.05) + gore.size(.72).at(.75, 1.05, 0)
         + part('city', 'city_prop_candles_01').size(.4).at(.05, 1.05, -.3))
    return a, top.tint(.7) + part('farm', 'farm_dungeon_int_pots_02').size(.8).lean(60).at(-.6, 1.1, 0).tint(.5)


# --- the Tangle (Weald) ----------------------------------------------------------------------------------------------

@prop('mummified_remains')
def mummified_remains():
    tied, fern = part('forest', 'forest_body_01', yaw=180), part('forest', 'forest_body_05')
    return tied.size(1.25).at(0, 0, .15) + fern.size(.6).at(.3, 0, -.5), used(fern.size(1.0), .6)


@prop('old_tree')
def old_tree():
    stump, fern = part('coast', 'coast_tree_stump_02', yaw=180), part('forest', 'forest_body_04')
    a = stump.size(.85, 1.15, .8).tint(.62, .72, .6) + fern.size(.75).at(-.3, 0, -.75)
    return a, stump.size(.85, 1.15, .8).tint(.35, .4, .34)


@prop('beast_carcass')
def beast_carcass():
    ribs = part('common', 'barricade_beastmen_destroyed_03')
    meat = part('common', 'chirurgeon_node_skeletons_07')
    low = ribs.only((None, None, None), (None, 1.35, None)).grounded()
    a = meat.size(1.75, 1.7, 1.5) + part('forest', 'forest_bones_piles_03').size(.8).at(-1.0, 0, -.45)
    return a, used(meat.size(1.75, .9, 1.5), .55)


@prop('cosmic_spiderweb')
def cosmic_spiderweb():
    pole = part('forest', 'creature_den_tree_02')
    eggs = part('common', 'courtier_node_eggs_03', yaw=180)
    silk = eggs.meshes[0].paint
    a = (pole.size(.72).lean(-7).at(-1.25, 0, .3) + pole.size(-.7, .75, .7).lean(8).at(1.25, 0, .25)
         + web(1.25, 1.75).at(0, 1.55, .1) + eggs.size(.62).tint(.5, .75, 1.3).at(.15, 0, -.35))
    b = pole.size(.72).lean(-7).at(-1.25, 0, .3) + pole.size(-.7, .75, .7).lean(8).at(1.25, 0, .25) + web(1.25, 1.75, torn=True).at(0, 1.55, .1)
    return a, b.tint(.7)


def web(wide, high, torn=False, rays=13, rings=7):
    """Threads of silk between the poles: straight ones from the middle, sagging ones round it."""
    paint = part('common', 'gravestone_10').meshes[0].paint
    pale = Paint(paint.reader, (1.5, 1.9, 2.4), paint.tiling, False, .35)
    r = np.random.default_rng(11)
    angles = np.linspace(0, 2 * np.pi, rays, endpoint=False) + r.uniform(-.1, .1, rays)
    ends = np.column_stack([np.cos(angles) * wide, np.sin(angles) * high * .8, r.uniform(-.05, .05, rays)])
    out = Thing([])
    keep = [k for k in range(rays) if not (torn and k in (1, 2, 3, 8))]
    spot = dict(u=(.62, .64), v=(.3, .32))
    for k in keep:
        out += tube([(0, 0, 0), ends[k] * .5 + [0, -.03, 0], ends[k]], .013, pale, around=4, **spot)
    for ring in range(1, rings + 1):
        for k in keep:
            n = (k + 1) % rays
            if n not in keep:
                continue
            p, q = ends[k] * ring / (rings + .6), ends[n] * ring / (rings + .6)
            out += tube([p, (p + q) / 2 * .93 + [0, -.03, 0], q], .009, pale, around=4, **spot)
    return out


@prop('lost_luggage')
def lost_luggage():
    whole = part('common', 'barricade_gaunt_03', yaw=180)
    case = whole.only((None, .55, None), (-.55, None, None)).grounded()
    flat = part('common', 'barricade_gaunt_02', yaw=180).only((-1.6, .42, -.45), (-.62, None, .5)).grounded()
    bag, roll = goods(77), wagon(18)
    a = case.size(1.25).turn(-8).at(-.35, 0, .2) + flat.size(1.35).at(.7, 0, -.1) + bag.size(.8).at(.05, 0, -.6) + roll.size(.9).at(-.35, 1.2, .2)
    b = case.size(1.25).lean(-85).grounded().at(-.45, 0, .1) + flat.size(1.35).lean(80).grounded().at(.7, 0, -.2)
    return a, used(b, .7)


def spade():
    """The gravediggers' own, without the heap it stands in."""
    pieces = part('common', 'gravestone_07', yaw=180).islands(6)
    return Thing([m for i in pieces if i.box[0][0] > .4 for m in i.meshes]).grounded()


@prop('shallow_grave')
def shallow_grave():
    """Whoever lies there was not dead, or not enough."""
    cross = plank(1.55, .17, .075).lean(90).at(0, .70, 0) + plank(.92, .15, .07).lean(4).at(0, 1.02, -.06)
    a = (crafted.heap(2.7, .50, 1.25, seed=4) + cross.lean(-9).at(-.98, .10, .18) + spade().size(1.15).lean(6).at(.98, .16, .02)
         + crafted.dead_hand(.34).size(1.25).lean(-10).at(.18, .34, -.28))
    b = (crafted.heap(2.7, .42, 1.25, seed=4, hollow=.34) + cross.lean(-58).at(-1.0, .22, .05) + spade().size(1.15).lean(-9).at(.92, .10, .1)
         + crafted.heap(1.0, .30, .6, seed=9).at(1.35, 0, .45))
    return a, used(b, .8)


@prop('troubling_effigy', 'protective_ward')
def troubling_effigy():
    figure, small = part('common', 'coven_node_prop_01', yaw=180), part('common', 'coven_node_prop_03', yaw=180)
    skulls = part('forest', 'forest_bones_piles_03')
    a = figure.size(.8).at(-.1, 0, .2).tint(1.5) + small.size(.62).at(.85, 0, .35).tint(1.3) + skulls.size(.95).at(.1, 0, -.35)
    return a, used(figure.size(.8).lean(-16).at(.2, 0, .2).tint(1.3) + skulls.size(.95).at(.1, 0, -.35), .55)


@prop('pristine_fountain', kind='room')
def pristine_fountain():
    fern, vine = part('forest', 'forest_body_04'), part('forest', 'forest_body_02', yaw=180)
    wall = fountain().size(.8).tint(.95, 1.12, .95)
    a = wall + fern.size(.7).at(-.95, 0, -.75) + vine.size(.55).at(1.15, 1.0, -.35) + fern.size(-.6, .7, .6).at(1.0, 0, -.7)
    return a, a.tint(.5)


@prop('ancient_coffin', kind='room')
def ancient_coffin():
    a = part('common', 'gravestone_07', yaw=180).size(1.2)
    under, lid = a.cut((0, .3, -1), .28)
    return a, used(a.lean(-10).grounded(.05), .5)


@prop('travellers_tent', 'travellers_tent_tutorial', kind='room')
def travellers_tent():
    tent = part('forest', 'forest_tent_01').size(.56)
    return tent, used(tent.size(1.05, .62, 1.0), .6)


# --- the Shroud (Cove) -----------------------------------------------------------------------------------------------

@prop('barnacle_crusted_chest')
def barnacle_crusted_chest():
    chest = part('coast', 'coast_chest', yaw=180).size(.92)
    body, foot, *crust = sorted(chest.islands(1), key=lambda i: -np.prod(i.box[1] - i.box[0]))
    square = min(range(-45, 45), key=lambda a: np.prod((body.turn(a).box[1] - body.turn(a).box[0])[[0, 2]]))
    low = Thing([m for i in crust if i.box[1][1] < .8 for m in i.meshes])
    return chest, (opened(body.turn(square), .72, inside=.84) + (foot + low).turn(square)).turn(-14)


@prop('brackish_tidepool')
def brackish_tidepool():
    pool, star = part('coast', 'coast_coral_05', yaw=180), part('coast', 'coast_starfish_01')
    a = pool.size(.92) + star.size(.5).lean(-20).at(1.15, .05, -.55) + star.size(.35).at(-.3, 1.0, -.1)
    return a, pool.size(.92).tint(.5)


@prop('bas_relief')
def bas_relief():
    a = part('coast', 'coast_dungeon_shrine', yaw=180).size(.36)
    return a, a.tint(.5)


@prop('giant_fish_carcass')
def giant_fish_carcass():
    fish = part('coast', 'coast_big_fish_destroyed_01', yaw=180).size(.6, .8, .7)
    return fish + part('coast', 'coast_deadfish_01').size(.35).at(.9, 0, -.7), fish.size(1, .8, 1).tint(.45)


@prop('eerie_coral')
def eerie_coral():
    reef = part('coast', 'coast_coral_group_01', yaw=180)
    tree = reef.only((None, None, None), (-1.15, None, None)).grounded()
    a = (tree.size(1.15) + tree.size(-.8, .85, .8).at(.75, 0, .35)).tint(1.0, 1.05, 1.45)
    return a, a.tint(.45)


@prop('fish_idol', kind='room')
def fish_idol():
    """The head of the great fish set up on a stump of coral, among tridents and burnt-down candles."""
    head = part('coast', 'coast_big_fish_destroyed_01', yaw=180).islands(12)[0]
    foot, fork, wax = part('coast', 'coast_coral_03', yaw=180), part('coast', 'coast_dungeon_fork_01', yaw=180), part('coast', 'coast_candes_04', yaw=180)
    a = (foot.size(.40, .36, .40) + head.size(.56).lean(84).grounded().tint(.92, 1.02, .95).at(.05, .86, .05)
         + fork.size(.78).lean(-13).at(-1.12, 0, .55) + fork.size(-.78, .78, .78).lean(13).at(1.12, 0, .55)
         + wax.size(.40).at(-.72, 1.02, -.36) + wax.size(-.34, .34, .34).at(.72, 1.02, -.32) + wax.size(.5).at(-1.25, 0, -.55) + wax.size(-.42, .42, .42).at(1.22, 0, -.62))
    return a, a.tint(.5)


@prop('ships_figurehead', kind='room')
def ships_figurehead():
    """She has come ashore with a piece of her bow."""
    bow = part('coast', 'coast_boat_01', yaw=180).only((None, None, None), (None, 2.9, None)).grounded()
    crust = part('coast', 'coast_barnacles_cluster_02', yaw=180)
    a = (bow.size(.42).at(.45, 0, .55) + crafted.maiden().size(.90).lean(-9, 8).at(-.72, 0, -.10) + crust.size(.62).tint(.6).at(-.15, 0, -.55)
         + crafted.blade([(-1.15, .0, -.55), (-1.35, .22, -.6), (-1.60, .40, -.55), (-1.95, .42, -.6), (-2.15, .22, -.6)], .10, 1, seed=5)
         + crafted.blade([(-.55, .0, -.75), (-.45, .25, -.8), (-.15, .42, -.75), (.10, .36, -.8)], .09, 0, seed=6)
         + crafted.blade([(-1.0, .0, -.7), (-1.2, .45, -.65), (-1.15, .85, -.5), (-1.35, 1.15, -.45)], .085, 0, seed=8))
    return a, a.tint(.5)


@prop('giant_oyster', kind='room')
def giant_oyster():
    """It gapes over its pearl among the skulls of those who reached for it; whoever takes the pearl hears it shut."""
    bed = (part('coast', 'coast_coral_small_04', yaw=180).size(.52).at(-1.35, 0, -.55) + part('coast', 'coast_coral_small_02', yaw=180).size(.42, .6, .5).at(1.25, 0, .55)
           + crafted.blade([(-1.0, .0, -.95), (-1.25, .18, -1.0), (-1.55, .50, -.8), (-1.62, .95, -.7), (-1.45, 1.25, -.7)], .10, 0, seed=1)
           + crafted.blade([(-1.1, .0, -.75), (-1.45, .12, -.8), (-1.85, .20, -.8), (-2.1, .05, -.85)], .10, 1, seed=2)
           + crafted.blade([(1.25, .0, -.4), (1.55, .35, -.3), (1.60, .85, -.2), (1.80, 1.30, -.1)], .10, 1, seed=3)
           + crafted.blade([(1.2, .0, -.8), (1.5, .10, -.9), (1.85, .14, -.95), (2.15, .03, -1.0)], .11, 2, seed=4))
    return crafted.oyster(50) + bed, used(crafted.oyster(1.2) + bed, .8)


TONGUE = [(-.14, 0), (-.25, .10), (-.30, .25), (-.25, .41), (-.14, .57), (-.05, .73), (-.04, .88), (.05, 1.0), (.10, .84), (.10, .69), (.20, .53),
          (.28, .37), (.29, .22), (.22, .08), (.12, 0)]


def blaze(tongues):
    """A great fire that burns: every tongue of it (x, z, how high, leaning) by itself. Returns it and what moves of it."""
    (u, w), (v, t) = spot()
    middle, pale = ((u + w) / 2, (v + t) / 2), part('coast', 'coast_coral_05', yaw=180).meshes[0].paint
    fire, limbs = Thing([]), []
    for n, (x, y, z, high, lean) in enumerate(tongues):
        for k, (size, foot, colour) in enumerate(((1, 0., (1.75, .46, .07)), (.80, .02, (2.2, 1.02, .15)), (.56, .04, (2.4, 1.95, .85)))):
            points = [(px * high * size * .95 + lean * (py * size) ** 1.6 * high, (py * size + foot) * high, -.02 * k) for px, py in TONGUE] + [(0, .3 * size * high, -.02 * k)]
            last = len(TONGUE)
            leaf = shape(points, [[last, i, (i + 1) % last] for i in range(last)], [middle] * (last + 1), pale.tinted(*colour).glowing(1.0)).at(x, y, z)
            for m in leaf.meshes:
                m.name = f'tongue{n} {k}'
            fire += leaf
        limbs.append(dict(name=f'tongue{n}', kind=5, at=(x, y, z), size=high, sway=-.9 + .1 * n, phase=n * 1.31))      # sway: when it catches
    return fire, limbs


@functools.lru_cache(None)
def spot(size=.035):
    """A plain, pale patch of the Shroud's stone: the calmest window of the pool's floor."""
    import look
    stone = part('coast', 'coast_coral_05', yaw=180)
    (u, w), (v, t) = painted(stone, 1, 1)
    picture = look.texture(stone.meshes[0].paint.reader)[:, :, :3].mean(2)
    h, across = picture.shape
    best = None
    for a in np.linspace(u, w - size, 40):
        for b in np.linspace(v, t - size, 40):
            patch = picture[int((1 - b - size) * h):int((1 - b) * h), int(a * across):int((a + size) * across)]
            if patch.size and (best is None or patch.std() - .25 * patch.mean() < best[0]):
                best = patch.std() - .25 * patch.mean(), a, b
    return (best[1], best[1] + size), (best[2], best[2] + size)


def shell(radius, deep, ribs=9, across=72, along=10):
    """One half of a scallop, hollow side up, its hinge at the back; ribs that swell toward the edge."""
    stone = part('coast', 'coast_coral_05', yaw=180)
    (u, w), (v, t) = painted(stone, 1, 1)
    points, uv = [], []
    for s in np.linspace(.05, 1, along + 1):
        for a in np.linspace(-2.0, 2.0, across + 1):
            rib = np.cos(a / 2.0 * np.pi * ribs)
            r = radius * s * (1 + .06 * rib * s)
            points.append((r * np.sin(a) * .95, deep * s * s + .07 * rib * s * s * radius, radius * .62 - r * np.cos(a) * 1.05))
            uv.append((u + (w - u) * (.5 + .45 * s * np.sin(a)), v + (t - v) * (.5 - .45 * s * np.cos(a))))
    faces = []
    for i in range(along):
        for k in range(across):
            p, q = i * (across + 1) + k, (i + 1) * (across + 1) + k
            faces += [[p, p + 1, q], [p + 1, q + 1, q]]
    hollow = shape(points, faces, uv, stone.meshes[0].paint)
    return hollow + shape(np.array(points) - [0, .025, 0], np.array(faces)[:, ::-1], uv, stone.meshes[0].paint)


# --- what blocks the way ---------------------------------------------------------------------------------------------

@prop('rubble:crypts', kind='block')
def rubble_of_the_sprawl():
    heap = part('common', 'barricade_gaunt_02', yaw=180)
    return heap.size(.95, 1.05, 1.15), cleared('barricade_military_decor_rocks_02')


@prop('rubble:crypts:2', kind='block')
def rubble_of_the_sprawl_2():
    heap = part('common', 'barricade_pillager_02', yaw=180)
    return heap.size(.88, 1.08, 1.1), cleared('barricade_military_decor_rocks_02')


@prop('rubble:warrens', kind='block')
def rubble_of_the_foetor():
    return part('common', 'barricade_beastmen_destroyed_03').size(.86), cleared('barricade_military_decor_rocks_03')


@prop('rubble:warrens:2', kind='block')
def rubble_of_the_foetor_2():
    return part('common', 'barricade_beastmen_destroyed_04').size(.72), cleared('barricade_military_decor_rocks_03')


@prop('thorny_thicket', kind='block')
def thorny_thicket():
    cart = part('forest', 'forest_faction_barricade_cart', yaw=180)
    return cart.size(.95), used(part('forest', 'forest_faction_barricade_dirt_pile_03').size(1.1), .8)


@prop('shipwreck', kind='block')
def shipwreck():
    boat, barrel = part('coast', 'coast_boat_01', yaw=180), part('coast', 'coast_barrel', yaw=180)
    a = boat.size(.52) + barrel.size(.7).lean(80).grounded().at(-1.35, 0, -.55) + crate().size(.62).turn(25).at(1.35, 0, -.6)
    b = barrel.size(.7).lean(80).grounded().at(-1.35, 0, -.35) + part('coast', 'coast_roads_board_01').wide(2.2)
    return a, used(b, .7)


def cleared(rocks):
    return used(part('common', rocks, yaw=180).size(1.1, .55, 1.0), .7)


# --- traps -----------------------------------------------------------------------------------------------------------

@prop('spikes', kind='trap')
def spikes():
    spear = part('city', 'city_resist_node_spike_01', yaw=180).only((None, .75, None), (None, None, None)).grounded()
    r = np.random.default_rng(4)
    floor = part('common', 'barricade_military_decor_rocks_03', yaw=180).size(1.05, .35, 1.1)
    a, b = floor, floor
    for row in range(3):
        for k in range(6):
            x, z = (k - 2.5) * .36 + (row % 2) * .16, (row - 1) * .38
            a += spear.size(.8, .55, .8).lean(r.uniform(-7, 7), r.uniform(-4, 8)).at(x, .02, z)
            b += spear.size(.8, .95, .8).lean(r.uniform(-9, 9), r.uniform(-4, 10)).at(x, .05, z)
    return a.tint(1.2), b.tint(1.2)


@prop('blade_wheel', kind='trap')
def blade_wheel():
    disc = cache(19).turn(0).size(1.15)
    tip = part('city', 'city_resist_node_spike_01', yaw=180).only((None, 1.3, None), (None, None, None)).grounded().size(1.5, .85, 1.2)
    low, high = disc.box
    hub = (low + high) / 2
    wheel = disc.at(-hub[0], -hub[1], -hub[2])
    for k in range(12):
        wheel += tip.at(0, .5, 0).lean(k * 30)
    post, earth = plank(1.5, .3, .25).lean(90), part('common', 'barricade_military_decor_rocks_03', yaw=180).size(1.0, .35, 1.0)
    a = wheel.at(0, .35, 0) + earth + post.at(-1.15, .4, .15) + post.at(1.15, .4, .15)
    b = wheel.at(0, .95, 0) + earth + post.at(-1.15, .7, .15) + post.at(1.15, .7, .15)
    return a.tint(1.15), b.tint(1.15)


@prop('poison_cloud', kind='trap')
def poison_cloud():
    caps = part('common', 'coven_node_prop_07')
    a = caps.size(.85, .72, .8).tint(1.15, 1.5, .5)
    return a, caps.size(1.0, .4, .9).tint(.5, .62, .3)


@prop('lurker', kind='trap')
def lurker():
    """It lies in the sand with its mouth open; the sand is the only warning."""
    return crafted.snapper(118).size(.80), crafted.snapper(16).size(.80)


# --- quests and the Old Road -----------------------------------------------------------------------------------------

@prop('shamblers_altar', kind='room')
def shamblers_altar():
    slab, well = part('common', 'chirurgeon_node_altar', 'table'), part('farm', 'farm_well_meat')
    arms = Thing([m for i in well.islands(30) if i.box[1][1] > 1.9 and i.box[1][1] - i.box[0][1] > 1.2 for m in i.meshes])
    candles, skulls = part('city', 'city_prop_candles_01'), part('forest', 'forest_bones_piles_03')
    a = (arms.size(.95, 1.0, .6).tint(.42, .4, .95).at(.1, -.35, .55) + slab.size(.66, .62, .5).tint(.55, .6, .85)
         + skulls.size(.9).at(0, 1.02, 0).tint(.8, .85, 1.2) + candles.size(.5).at(-.95, 1.03, -.25) + candles.size(.45).at(.95, 1.03, -.25))
    return a, a.tint(.5)


@prop('altar_of_the_past', kind='room')
def altar_of_the_past():
    """In the last room of a quest for an old boss. "Used" is what is left of it when he has fallen."""
    return altar.altar(), altar.altar(broken=True).tint(.86, .82, .78)


@prop('reliquary', kind='room')
def reliquary():
    slab, candles = part('common', 'chirurgeon_node_altar', 'table').size(.55, .55, .5).tint(1.1), part('city', 'city_prop_candles_01')
    side = candles.size(.45).at(-.8, .93, -.2) + candles.size(.4).at(.82, .93, -.2)
    return slab + chest(1.15).turn(8).at(0, .92, 0) + side, used(slab + opened(chest(1.15), .33).turn(8).at(0, .92, 0), .7)


@prop('chirurgeons_satchel')
def satchel():
    bag = cache(13).size(1.05, .85, 1.0)
    a = bag.turn(-10) + cache(30).size(.7).at(.85, 0, -.3) + cache(26).size(.75).at(-.75, 0, -.35)
    return a, used(bag.size(1.05, .7, 1).turn(-10).lean(-6) + cache(26).size(.75).lean(85).at(-.85, .1, -.35), .6)


@prop('foodstuff_crate', 'tutorial_food')
def foodstuff_crate():
    pieces = part('farm', 'road_meat_boxes', yaw=180).islands(8)
    boxes = Thing([m for i in pieces if i.box[0][0] > -1.0 and i.box[1][0] < .75 and i.box[1][1] < 1.2 for m in i.meshes])
    sack = part('common', 'inn_embark_sack')
    a = boxes.grounded().size(1.35) + sack.size(1.4).at(1.05, 0, -.1)
    return a, used(sack.size(1.7, .5, 1.5).at(.2, 0, 0) + crate().size(.8).turn(20).at(-.7, 0, .2), .7)


@prop('shipment_crates')
def shipment_crates():
    barrel = part('coast', 'coast_barrel', yaw=180)
    a = crate().size(1.05).turn(12).at(-.45, 0, .15) + crate().size(.78).turn(-14).at(-.35, 1.26, .15) + barrel.size(.72).at(.75, 0, 0)
    return a, used(crate().size(1.05).turn(12).at(-.45, 0, .15), .6)


# --- the Locus Beacon ---------------------------------------------------------------------------------------------------
# Deep in the thing under the manor something has grown a way out of the world: two ribs that lean together, teeth all along
# them, and between them a night with stars. Whatever holds the ribs up is still alive.

RIBS = [(-1.04, -.12, .02), (-1.27, .52, .0), (-1.36, 1.16, -.03), (-1.24, 1.84, -.05), (-.90, 2.46, -.05), (-.38, 2.98, -.02), (.20, 3.36, .06)]


def _ribs(spent):
    out, seed = Thing([]), 0
    for side, bone in ((-1, 1.), (1, .93)):
        line = flesh.line([(-side * x * bone, y * (1.0 if side < 0 else .955), z + (.0 if side < 0 else .13)) for x, y, z in RIBS], .09)
        t = np.linspace(0, 1, len(line))
        thick = .205 * (1 - t) ** .62 + .016 + .018 * np.sin(t * 34) * (1 - t)
        rib = crafted._along(tube(line, thick, crafted.bone_paint().paint('rib'), 12))
        out += rib + crafted.inked(rib, .020)
        for k, at in enumerate(np.linspace(.13, .80, 8)):                        # its teeth, into the opening
            i = int(at * (len(line) - 1))
            inward = np.array([np.sign(-line[i][0]) if abs(line[i][0]) > .2 else side, (.10 - .75 * max(0, at - .45)), -.12])
            tooth = crafted.fang(line[i] + inward * thick[i] * .55, inward, (.34 if k % 2 else .52) * (1.12 - .55 * at), .062 - .024 * at, bend=-.10)
            out += tooth + crafted.inked(tooth, .012)
    return out


@prop('teleporter', kind='room')
def teleporter():
    from belly import raw                                   # whose walls it stands in
    coats = [raw('skin', k) for k in (0, 1)]
    inner = [(-.92, .0), (-1.16, .52), (-1.25, 1.16), (-1.14, 1.80), (-.82, 2.38), (-.34, 2.84), (.02, 3.04), (.32, 2.80), (.78, 2.30), (1.06, 1.72), (1.16, 1.10), (1.08, .50), (.86, .0)]

    def arms(low):
        out = Thing([])
        for k, (points, thick) in enumerate((
                ([(-1.75, -.10, -.18), (-1.62, .34, -.30), (-1.20, .66, -.34), (-.98, 1.10, -.12), (-1.34, 1.52, .16), (-1.58, 1.98, -.06), (-1.30, 2.40, -.32), (-.98, 2.34, -.34)], .150),
                ([(1.70, -.10, -.10), (1.50, .40, -.28), (1.06, .62, -.30), (.88, 1.04, -.06), (1.26, 1.36, .24), (1.60, 1.78, .06), (1.78, 2.30, -.14), (1.58, 2.62, -.24)], .140),
                ([(-.62, -.10, -.42), (-.95, .16, -.52), (-1.42, .20, -.44), (-1.86, .44, -.30), (-2.02, .86, -.22), (-1.80, 1.10, -.22)], .100),
                ([(.70, -.10, -.40), (1.08, .14, -.50), (1.58, .16, -.40), (1.96, .46, -.28), (2.00, .92, -.20), (1.74, 1.02, -.20)], .096))):
            if low:                                         # they have let go
                points = [(x * 1.06, y * (.62 if k > 1 else .72), z) for x, y, z in points]
            body, _ = flesh.arm(points, thick, belly=(-np.sign(points[0][0]), 0, -.4), name=f'arm {k}', seed=k, coat=coats[k % 2], dark=.36)
            out += body
        return out
    foot = Thing([])
    for name, size, yaw, x, z in (('farm_floor_meat', .30, 15, -1.12, -.10), ('farm_floor_meat', .28, -150, 1.10, -.05), ('farm_floor_meat', .24, 70, .1, .30)):
        foot += part('farm', name, yaw=yaw).size(size).at(x, -.05, z)
    lit = _ribs(False) + arms(False) + foot + crafted.night(inner)
    dead = _ribs(True) + arms(True) + foot + crafted.night(inner, spent=True)
    return lit, dead.tint(.72)


@prop('beacon', kind='room')
def beacon():
    bowl, slab = part('city', 'city_gate_main_bridge_brazier_01').size(1.5), part('common', 'gravestone_10').size(.95, .8, 2.4).grounded()
    a = slab + bowl.at(0, slab.box[1][1] - .04, 0)
    rim = a.box[1][1] - .72
    fire, limbs = blaze([(-.42, rim, .10, 1.15, -.16), (.40, rim, .12, 1.30, .14), (.02, rim, 0., 2.05, .05), (-.24, rim - .02, -.14, .95, -.05), (.27, rim - .02, -.16, .85, .10)])
    lit = a.tint(1.15) + fire
    lit.limbs = limbs
    return a.tint(.8), lit


# --- only to look at --------------------------------------------------------------------------------------------------

@prop('old_road_coach', kind='scenery')
def old_road_coach():
    """The heir's coach as DD2 shows it when it has broken down for good, its open door to the viewer. It is the same after
    the party has left it."""
    coach = take('coach', 'wagon_art_destroyed_skin_base').turn(180)
    low, high = coach.box
    coach = coach.at(-(low[0] + high[0]) / 2, -low[1], -(low[2] + high[2]) / 2).size(1.28)
    return coach.at(0, -.12, 0), coach.at(0, -.12, 0)


@prop('tutorial_shovel')
def tutorial_shovel():
    return (crafted.heap(2.3, .62, 1.3, seed=11) + spade().size(1.25).lean(4).at(.25, .30, -.22),
            used(crafted.heap(2.3, .40, 1.3, seed=11, hollow=.30), .8))


@prop('tutorial_key')
def tutorial_key():
    return locked_strongbox()


@prop('tutorial_holy')
def tutorial_holy():
    return troubling_effigy()


def sheet(out, ids, columns=8, width=300, height=330):
    import view
    cells = []
    for i in ids:
        for n, state in enumerate(STAGE[i][0]()):
            cells.append((i + (' used' if n else ''), state))
    print(view.page(out, columns, cells, width=width, height=height, ruler=False, floor=46, big=1))


if __name__ == '__main__':
    if sys.argv[1] == 'sheet':
        sheet(sys.argv[2], sys.argv[3:] or list(STAGE))
