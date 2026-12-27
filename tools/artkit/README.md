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
| `place.py` | Reads a painted place from its pack and draws what the expedition's camera sees of it (`packs pack file.gltf out.png [x] [scale]`) |
| `ground.py` | Paints floors: finds a place's level ground and the light on it, then draws dirt, sand or forest floor under that light |
| `floors.py` | Writes the floors of all places in its table (`packs out-folder [pack/place… \| index]`) and `floors.json` |
| `skillicons.py` | Draws the icons of Sir Vilhelm's own skills from points (`<folder>`); they are in the repo's `data/ui` |
| `portraits.py` | Cuts a hero's six portraits for DD2's sheets out of drawn pictures (`head.png front.png bust.png folder`) |
| `valley.py` | Takes the haze out of the quest map's painted valley and closes the hole behind the Sprawl (`<packs> <folder> [half]`) |
| `letters.py` | Traces DD1's heading letters into a font file and fits both faces to the measures of DD2's (`<DD1 folder> <Ubuntu folder> <out>`) |
| `pack.py` | Writes, lists and reads the packs the mod loads (`write folder name`, `list name [word]`, `read name file`) |
| `look.py`, `inside.py`, `view.py` | Contact sheets of models, of the parts of big prefabs, and of things as the expedition's camera sees them |

Environment: `DD2_BUNDLES` (folder with the game's `*.bundle` files), `KIT_CACHE` (where the renderer is built).
Python packages: `UnityPy numpy scipy Pillow etcpak xatlas`.

Many of DD2's props are painted on one side only: if a model comes out black, turn it by 180 degrees.

An object's kind (`@prop(name, kind=…)`) tells the mod where it may stand: `hall`, `room`, `block`, `trap`, or `scenery` for what
belongs to one place only and is never touched (the broken coach on the Old Road). `take('coach', …)` reads DD2's stagecoach.

After baking an object: `bake.py <folder> index`, then `pack.py write <folder> <packs>/props`. The volumes `props.000`,
`props.001` stand beside the regions' packs in `expedition-painted`.

After painting a floor: `floors.py <packs> <folder> index`, then `pack.py write <folder> <packs>/floors`. The mod lays a floor
into its place while it reads the place; without the pack, or when a place was baked again, the old floor stays.
