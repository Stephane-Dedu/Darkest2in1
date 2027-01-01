# Curios as DD1 drew them, in 3D

The owner, 31 December 2026: "the curios, we could remodel 2D from 3D like the bosses, to get accurate from the dd1 version". Done on 1 January 2027: all 52 curios DD1 draws for the four regions and the six objects of its
quests, each closed and used (`<curio>.new.prop`, `<curio>.used.prop` in the pack `props`). What DD1 itself draws with another curio's picture (`curio_props.csv`) takes that one's object. The teleporter keeps its own.

## How it is done

1. `solid.py`: **the drawing is looked at through the expedition's own camera.** A dot of DD1's drawing is a ray from that camera, and a shape only says how far along the ray it lies. So an object looks from the middle of the
   picture exactly as DD1 drew it, and from anywhere else it is a body. Its paint is the drawing, laid on by the same rays. What the drawing does not show is hatched in its own colours.
   * `puffed(outline)`: a rounded body, as deep as it is wide everywhere. The outline only has to go round the piece: what is painted inside it gives the exact edge.
   * `cells()`: whatever the ink encloses (a skull, a stone, a book) swells by itself, so the lamps find it.
   * `turned(rows)`, `slab`, `plate`, `sheet`, `rope`, `laid` (flat on the ground), and for boxes `snapped`, which draws plain faces in to the drawn outline so that mouldings get their own edge.
   * `without(outline)`: the same drawing with what stands in front taken away, for what lies behind it.
2. `varnish.py`: **the DD2 finish** of `tools/figure3d/finish.py` for a drawing. Ink and colour are taken apart, the ink is cut anew, the colours are painted as DD2 does (warm in the light, cool in the shade, brush strokes along
   the form); DD1's own light and shade stay. It sorts the colours of a drawing by itself.
3. The object is put on its ground (moved along the rays until its foot is there: it looks the same), gets the kit's ink outline, and `tools/artkit/bake.py` lights and packs it.
4. `compare.py` draws DD1's own beside it. Then look at it in a hall of the pretend game (`furnish=…`), from the left and the right end of the picture too.

The recipes (outlines and depths of every curio, a dozen lines each) follow DD1's drawings and stay private, like the objects themselves.

## Mistakes worth knowing

* DD1 draws its boxes from a lower eye than our camera's. Give a far corner the depth that makes the plan right, not the one the ground would have on its row; the floor hides the rest.
* A piece that lies on another (a lock, a skull on a column) needs no outline of its own: the outline of its polygon shows as a thin line across the body.
* A drawn shadow on the ground is part of DD1's picture: leave it out of the outlines, the place lays its own shade.
* Soft, half-clear paint (glass, a glow) must be made solid first (`full`), or the finish takes its edge for ink.
* The baking left out the inside of lids and shelves, because it took a face that looks away for a cover. Mended in `bake.py`.

## How often a party meets which

Over 12,000 maps of the mod's own making (`MapGenerator`, every length and quest type of the four regions), before the longer halls. Quest goals are not counted.

| Curio | a map | of all |
| --- | --- | --- |
| sack | 1.80 | 10.8 % |
| discarded_pack | 1.76 | 10.6 % |
| crate | 1.74 | 10.5 % |
| sconce | 1.44 | 8.7 % |
| stack_of_books | 0.67 | 4.0 % |
| locked_strongbox | 0.66 | 4.0 % |
| heirloom_chest | 0.66 | 4.0 % |
| unlocked_strongbox | 0.42 | 2.5 % |
| giant_fish_carcass | 0.42 | 2.5 % |
| barnacle_crusted_chest | 0.40 | 2.4 % |
| beast_carcass | 0.36 | 2.2 % |
| bookshelf | 0.35 | 2.1 % |
| old_tree | 0.35 | 2.1 % |
| pile_of_bones | 0.32 | 1.9 % |
| eerie_coral | 0.28 | 1.7 % |
| shallow_grave | 0.27 | 1.6 % |
| cosmic_spiderweb | 0.23 | 1.4 % |
| lost_luggage | 0.23 | 1.4 % |
| locked_display_cabinet | 0.23 | 1.4 % |
| iron_maiden | 0.23 | 1.4 % |
| mummified_remains | 0.22 | 1.3 % |
| decorative_urn | 0.22 | 1.3 % |
| occult_scrawlings | 0.20 | 1.2 % |
| shamblers_altar | 0.20 | 1.2 % |
| knife_rack | 0.19 | 1.2 % |
| moonshine_barrel | 0.19 | 1.1 % |
| brackish_tidepool | 0.17 | 1.0 % |
| ancient_coffin | 0.16 | 1.0 % |
| bas_relief | 0.16 | 1.0 % |
| eldritch_altar | 0.16 | 0.9 % |
| giant_oyster | 0.15 | 0.9 % |
| altar_of_light | 0.14 | 0.8 % |
| alchemy_table | 0.14 | 0.8 % |
| confession_booth | 0.13 | 0.8 % |
| makeshift_dining_table | 0.13 | 0.8 % |
| sacrificial_stone | 0.13 | 0.8 % |
| troubling_effigy | 0.13 | 0.8 % |
| pile_of_scrolls | 0.12 | 0.7 % |
| fish_idol | 0.12 | 0.7 % |
| travellers_tent | 0.12 | 0.7 % |
| dinner_cart | 0.11 | 0.7 % |
| locked_sarcophagus | 0.11 | 0.7 % |
| sarcophagus | 0.10 | 0.6 % |
| skull_altar | 0.09 | 0.5 % |
| ships_figurehead | 0.08 | 0.5 % |
| suit_of_armor | 0.07 | 0.4 % |
| pristine_fountain | 0.07 | 0.4 % |
| holy_fountain | 0.07 | 0.4 % |
