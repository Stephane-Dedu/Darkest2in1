# From DD1's drawing to a moving 3D figure

Tools for figures with a skeleton of their own: flesh as blended volumes, Mesh2Motion's human clips on joints that lie anywhere, DD1's own drawing wrapped round the shape limb by limb, a check that the exported file is what was meant. One command for each step: `python3 do.py <folder of the figure> shape | poses | paint | see | beside | export | film` (its head says what the folder holds).

    cp env.example env.local; . ./env.local; ./setup.sh      # fetches Mesh2Motion 342da14 (MIT, clips CC0) and three r187 into work/

- `volumes.py` flesh, papers for the painter, horns, tubes. `rigkit.py`, `moves.py` skeleton, clips, hands, springs, cloth in strands. `painter.py` paint by example and DD1's blacks. `wrap.py` the drawing round the shape. `job.py`, `node/rig.ts` export through Mesh2Motion's own code. `film.py`, `see.py` pictures.
- `garments.py` what is worn and carried, `hands.py` hands with claws: shapes that know their own places, so that the drawing goes on by place (`wrap.rowed`, `folded`, `banded`, `polar`).
- `parts.py <family> [state]` and `grid.py <family> <out.png> <state>…` show what DD1 drew, under a grid; `do.py <figure> grid <state>` puts the clay figure beside it; `measure.py <figure>` compares black, light and colour.
- `finish.py`, `do.py <figure> finish` (after `export`): the DD2 finish. Cut ink instead of brushed, tapered slashes on the shaded side, folds in the black, dark colours that are warm in the light and cool in the shade, a line at hems and where things touch. `FINISH` in the figure's `coat.py` says what each part is made of (`cloth`, `leather`, `hide`, `skin`, `meat`, `iron`, `plate`, `brass`, `gold`, `wood`, `paper`, `gem`); the colours of cloth and hide are made from what DD1 painted there. The first time it paints the figure and keeps its parts, 4 to 7 minutes; after that 2 to 5, or less with names.
- `shown.py`, `do.py <figure> compare`: the pages as drawn over the finished ones, lit about as in a fight, with the numbers to compare (colour page 14 to 28 in the middle, as DD2's own).
- `ready.py <exported figure> <out folder>` writes it as the mod reads it, for `<HeroModelFolder>/<family>/figure`; `moves/<family>.json` says which clip stands for which of DD1's poses, and its moments.
- `effects/film.py` turns an Effekseer effect into a transparent strip of pictures; it wants `effekseer.js` and `effekseer.wasm` of EffekseerForWebGL (MIT) beside it.
- **Nothing here is of the games.** What the tools make holds DD1's drawings and DD2's paint: figures, their folders and everything in `out/` and `look/` stay on the owner's machine.
