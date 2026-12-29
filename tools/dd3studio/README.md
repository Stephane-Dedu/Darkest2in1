# DD3 Studio: from DD1's drawings to 3D figures

Turns drawings into closed, painted volumes for the mod's private boss meshes. It reads the owner's own files. **Pictures, models
and results never belong into this repository**: they go to `local-art/DD3-Studio/output` (`DD3_LOCAL_ART` names another `local-art`).

| File | What it does |
|---|---|
| `figure.py`, `spine.py` | One of DD1's monsters from its `.skel`, `.atlas` and `.png`: every part a volume that follows its own bones. Best results |
| `figures/*.figure.json` | What the drawing cannot say, per monster: how near each part lies, and the thirteen poses |
| `studio.py`, `relief.py`, `depth.py` | Any single cutout. TripoSR (local, CPU) or `--quick`. `--back plain` paints a reverse without a face |
| `parts.py` | A single cutout cut into pieces, listed beside it in `NAME.parts.json` |
| `ink.py` | New paint quilted from a drawing's own strokes, for backs and hidden places |
| `flesh.py`, `example.py` | The paint of the Flesh's spine, heart and rear, from the ink of its head |
| `review.py`, `preview.html` | Pictures and an offline page of an export |

## A DD1 monster
```
python figure.py figures/prophet.figure.json "<game>/monsters/prophet/anim/prophet.sprite.combat"
```
writes `NAME.glb` and `NAME.html` to look at, and `NAME.bin` with `NAME.png` in the form `BossMotion` reads. For the game put the last two
into `HeroModelFolder/<family>/`. The family has to be known to `BossFigure.Begin`, and its attack poses to `BossMotion.ActionFor`.

What is worn over something else gets `"drape": 1` and lies on every part put on before it, as in the Hag.

A new monster: copy a description, run it with empty poses, set `z` until the front view agrees with DD1's drawing order, then the poses.
Rotations are degrees on top of the figure's own idle. The drawing faces right, so a negative turn of the spine leans it forward. A part the
artist hid is not there: keep its joint close to rest, or it comes away (the Siren's far arm).

## Needs
Python with numpy, scipy, Pillow, scikit-image and trimesh. The preview page takes three.js from `SwinePrince-Pilot/source/viewer`, and `review.py`
the renderer beside it; both are local. TripoSR lies in `D:\DD3-Models\Tripo` (`DD3_TRIPO`).

`python test_studio.py` checks the parts that need no private file.
