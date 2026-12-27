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
| `pack.py` | Writes, lists and reads the packs the mod loads (`write folder name`, `list name [word]`, `read name file`) |
| `look.py`, `inside.py`, `view.py` | Contact sheets of models, of the parts of big prefabs, and of things as the expedition's camera sees them |

Environment: `DD2_BUNDLES` (folder with the game's `*.bundle` files), `KIT_CACHE` (where the renderer is built).
Python packages: `UnityPy numpy scipy Pillow etcpak xatlas`.

Many of DD2's props are painted on one side only: if a model comes out black, turn it by 180 degrees.

After baking an object: `bake.py <folder> index`, then `pack.py write <folder> <packs>/props`. The volumes `props.000`,
`props.001` stand beside the regions' packs in `expedition-painted`.
