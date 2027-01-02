# The art kit

Takes DD2's own models apart, puts new objects together from them and writes the mod's art packs. It reads the
owner's game files; nothing it reads or writes belongs into this repository.

| File | What it does |
|---|---|
| `bundles.py` | Every prefab of an asset bundle as plain arrays: points, paint coordinates, normals, triangles, material |
| `things.py` | `take(region, prefab, parts…)` gives a `Thing`: turn, lean, size, cut (`only`, `without`, `islands`), tint, add up; `lathe`, `tube`, `block` make new shapes |
| `soft.c`, `soft.py` | A small renderer (triangles into pictures, rays for light and shadow), built with gcc on first use |
| `props.py` | The expedition's objects: for every curio, obstacle and trap a recipe of DD2's models, before and after use |
| `bake.py` | Lights the objects, paints sky, lamps and own glow into small maps, writes one `.prop` file each and `props.json` (`out-folder [id… \| missing \| index]`) |
| `gates.py` | Builds the regions' gates and their signposts from DD2's own (`<packs> <out> [region…] [signs]`, `signs`: only those), for the pack `gates` |
| `fresh.py` | Bakes things sharp: DD2's own paint islands, only what an eye can see, light without grain; writes glTF, `.bin` and `.dd3t` |
| `origins.py` | Finds the DD2 model, triangle and paint behind every triangle of a baked place |
| `again.py` | Paints a baked place again from DD2's own paint under its old light (`<packs> <traces> <out> <pack> [file.gltf…]`); shapes and triangles stay. Where DD2 has a larger edition of a paint it takes that one |
| `masonry.py` | Draws house walls of our own (stone, old plaster, notices, soot), where DD2 only has a coarse one; `FRONTS` says which walls of which places, `again.py` lays them there |
| `coarse.py` | Ranks what is still too coarse for the screen, by paint and place (`<packs> <traces> <pack>`), and says whether DD2 has a larger edition |
| `finer.py` | Doubles a picture's size with small networks (`ncnn`, on the CPU), for what cannot be traced |
| `place.py` | Reads a painted place from its pack and draws what the expedition's camera sees of it (`packs pack file.gltf out.png [x] [scale]`) |
| `wall_audit.py` | Ranks visible upright surfaces by how far a texel stretches across the screen |
| `walls.py` | Restores the city wall's finer ink and shades the posters under the gate arch |
| `arena.py` | Reads one of DD2's battle scenes whole: every part with its paint, lamps and fires (`python arena.py <scene>` lists it); `Arena(scene).thing()` is a stage for the kit |
| `stage.py` | Composes a new place and bakes it: things, light, haze, sky, a floor by `ground.py`, halos, flames, shafts. `look <file.py> <region/place> <out.png> [camera x,…] [scale]` shows it in half a minute, `bake <file.py> <packs> <out> <region> [place…]` writes glTF, pages, `view.json`, `light.json`; what has not changed comes from the cache |
| `cathedral.py` | The Darkest Dungeon's places, for `stage.py` |
| `regions.py` | The later places of DD2's four regions, for `stage.py`: `lairs.py` has the bosses' own, `rooms.py` three more for each; `dens.py` is what both are put together with (`DD3_PACKS`: the finished packs, whose sky they share) |
| `ground.py` | Paints floors: finds a place's level ground and the light on it, then draws dirt, sand or forest floor under that light |
| `loading.py` | Cuts the loading pages' pictures out of large drawings of the regions' rooms (`<drawings> <out>`), pack `loading` |
| `floors.py` | Writes the floors of all places in its table (`packs out-folder [pack/place… \| index]`) and `floors.json` |
| `skillicons.py` | Draws the icons of Sir Vilhelm's own skills from points (`<folder>`); they are in the repo's `data/ui` |
| `portraits.py` | Cuts a hero's six portraits for DD2's sheets out of drawn pictures (`head.png front.png bust.png folder`) |
| `standing.py` | Cuts the stand-in's photographs of whole heroes (`standing=`) for the hero page: a shadow under the feet, one scale for all (`folder photo.png …`) |
| `valley.py` | Takes the haze out of the quest map's painted valley and closes the hole behind the Sprawl (`<packs> <folder> [half]`) |
| `letters.py` | Traces DD1's heading letters into a font file and fits both faces to the measures of DD2's (`<DD1 folder> <Ubuntu folder> <out>`) |
| `pack.py` | Writes, lists and reads the packs the mod loads (`write folder name`, `list name [word]`, `read name file`) |
| `blows.py` | Draws what the mod's blows leave and throw about: cuts, holes, burns, sparks, smoke, chips, and what heroes throw (`<folder> [name...]`, for `data/blows`) |
| `practice.py` | Models the two practice figures for films of the fights (`<file>`, read by the stand-in's `run/Practice.cs`); needs `scikit-image` |
| `lighten.py` | Makes a lighter edition of a figure with bones (`<figure.gltf> <lighter.gltf> [triangles]`): leaves out what no pose ever shows, joins what wears one picture, thins the rest, and draws a back only where one can be seen; needs `embreex`, `meshoptimizer` |
| `look.py`, `inside.py`, `view.py` | Contact sheets of models, of the parts of big prefabs, and of things as the expedition's camera sees them |

Environment: `DD2_BUNDLES` (folder with the game's `*.bundle` files), `KIT_CACHE` (where the renderer is built).
Python packages: `UnityPy numpy scipy Pillow etcpak xatlas texture2ddecoder`, for `again.py` and `finer.py` also `opencv-python-headless ncnn`.
Where no package may be installed: `offline/` on `PYTHONPATH` has stand-ins for the first five (`stage.py` and what it needs works with them; `bake.py` wants the real `xatlas`).
Memory: up to 5 GB for a big object or a gate. One job at a time, one region or a few objects in each process.

Many of DD2's props are painted on one side only: if a model comes out black, turn it by 180 degrees.

An object's kind (`@prop(name, kind=…)`) tells the mod where it may stand: `hall`, `room`, `block`, `trap`, or `scenery` for what
belongs to one place only and is never touched (the broken coach on the Old Road). `take('coach', …)` reads DD2's stagecoach.

After baking an object: `bake.py <folder> index`, then `pack.py write <folder> <packs>/props`. The volumes `props.000`,
`props.001` stand beside the regions' packs in `expedition-painted`.

After painting a floor: `floors.py <packs> <folder> index`, then `pack.py write <folder> <packs>/floors`. The mod lays a floor
into its place while it reads the place; without the pack, or when a place was baked again, the old floor stays.

## DD1's hard light

`regions.py` puts the later rooms and lairs under `harsh.Harsh`: one pool of light, strokes of black outside it, a dark painted card for the sky. `HARD` holds the values place by place:
`pool` (column, row, width, height in dots of 1920 x 720), `expose`, `ink` (where the black begins), `sky`, `low` (light outside the pool) and `floor` (whose drawn ground: `slabs`, `pools`, `blood`, `water`).
`DD1_ROOMS` names the folder `dungeons` of the owner's DD1; without it a place keeps its own ground.

```sh
DD1_ROOMS="$dd1/dungeons" DD3_PACKS="$packs" python stage.py look regions.py dd2_coast/room-catch out.png 0 .7
```

`relit.py` does the same for a finished place of which only its pack is left, `halls.py` holds the older halls made so (one, as a sample; it shows them, it writes no pack yet).

`estate.py` shows the quest map's valley as the game does, `quest_map.py` draws it anew (a preview; `DD1_MAP` names DD1's `quest_select.background.png`).

It prints the share of black, the light of the rest (50, 90 and 98 of a hundred) and its middle colour. DD1's own rooms: .58 to .72 black; 45 to 59, 58 to 90, 68 to 100. Pieces of our own (`own:name`) are Sculta scripts in `sculpted/`;
`SCULTA` names the tool, and `sculpt.py` paints them.

## DD1's own rooms, for the past

`drawn.py` cuts one of DD1's room paintings into pieces and stands them at their depth. The rooms beyond the altars (Core `PaintedPasts`) are made that
way: the region `past` of a module of places, one place for each boss by his key in `data/zones.json`, baked like any other
(`stage.py bake <module> <packs> <out> past [boss…]`, one minute each) and put into volumes with `pack.py write <out>/past <packs>/past`; the folder
also needs the fire's film that the places name. The module itself holds the outlines of DD1's paintings and stays with the private sources.

`grade.py`: DD2 leads every picture through a colour table that makes grey blue, orange rose and teal azure. A place with `true = True` is baked for
that: its pages hold the colours of which the table makes the wanted ones (within one step of 255). `DD2_TABLE` names the picture of the table that the
pretend game draws (`lut=<name>`); it is made of DD2's, so it stays out of Git. Measured against DD1's paintings in the game: before, the wreck
had half its red and 1.4 times its blue.

## Walls

Run from this directory. The city asset bundle must be in `DD2_BUNDLES`. Use a new private destination outside the packs.

```sh
python -m unittest discover -p 'test_wall*.py'
python wall_audit.py "$packs" --csv "$private/walls.csv"
python walls.py "$packs" "$private/candidate"
python place.py "$packs" gates dd2_city.gltf "$private/before.png" -9.7 1
python place.py "$packs" gates dd2_city.gltf "$private/after.png" -9.7 1 "$private/candidate"
```

The last argument to `place.py` is an optional root of loose files. Pass the installed packs directory again to
see installed overrides. Omit it for the original volumes. Compare both gates at x = −9.7 and 10.2, both approaches
at −5 and 5, and `dd2_city room-gatehouse.gltf` at 0. The isolated renderer omits actors and runtime foreground shading.

The audit measures texture coverage in the original geometry. A large value can indicate a texture stretched across a
wall. A small value can still hide a low-resolution source. Inspect the material and its source before changing it.
The Sprawl repair keeps the atlas dimensions and only changes BC7 blocks wholly within the poster wall. Core reads the
two loose files first. Keep both out of Git and keep the numbered volumes intact for rollback.
