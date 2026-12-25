# Private 3D expedition scenes

## Blender workflow for expedition scenes

Use `$dd3-blender` from Codex or select the guides from the mod directory. This uses the local copy of [arjun988/blender-skills](https://github.com/arjun988/blender-skills/tree/7b6c2b12b00c9774d4e504f785db32ce9761f250) and verifies its pinned Markdown files before use. The skill and library are local development tools. They stay out of the game build.

```powershell
python -X utf8 -B tools/expedition_blender.py --route passage
python -X utf8 -B tools/expedition_blender.py --read scene-assembly
```

Choose `environment`, `passage`, `lighting`, `curio`, `party`, `export` or `review` according to the task. Use `--list` to see all specialists. Read the relevant guides, then follow the native scene contract below. The adapter uses a fresh background Blender process. No MCP service is needed. Retain the game's exact textures and UVs, and keep the existing custom glTF export path.

For the private DD2 road packs produced by `expedition_crossings.py`, use an unused receipt name in an existing evidence directory. The following example audits the 13 v29/v30 entry, travel, skyline and landing models that the current presentation uses.

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
$evidence = '../local-art/3d-expedition-runtime/blender-skills-integration'
$receipt = Join-Path $evidence ("audit-" + [guid]::NewGuid().ToString('N') + ".json")
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python tools/expedition_blender.py -- --current --route passage --out $receipt
```

For future work replace `--current` with `--pack <fresh-pack-directory>` or a single regional glTF path. Each model needs its matching JSON receipt, binary, texture links and local source kit. The check compares original PNG bytes, validates mesh budgets and triangle counts, checks finite positions and UVs in Blender, and reports duplicate faces separately. Compare the rendered result with the original reference in both directions. The in-game review stays separate. Never overwrite an earlier release or export from a Blender import back into the live pack.


The expedition camera draws private region geometry into the existing 1920 × 720 scene area. The room and corridor graph, encounters, item interactions, torch rules, and saves still belong to the crawl. During exploration a perspective camera draws the existing animated party, scenery and registered curio reliefs together. Door controls and the HUD use projected screen anchors. The existing battle snapshot captures the 3D background when available.

`Look/Expedition3D` enables the view on the four DD2 regions. When a role has no usable private geometry, the renderer can map its selected full-floor panorama onto a floor and back wall. Classic regions and the protected Faded Memory scene retain their own presentation.

The exporter reads the local native kit and writes a new private directory. It needs Python 3.11 or later, NumPy, and Pillow. The Shroud water texture uses the retained cloud and foam maps in `scenery-coast-v09/native-ocean` beside the kit. Pass `--water <folder>` if those sources are stored elsewhere.

```powershell
python tools/export_expedition_3d.py <native-kit> <new-private-output>
```

The output has one `Expedition3D/dd2_<region>/view.json` for each of Sprawl, Foetor, Tangle, and Shroud. Each manifest lists static `.gltf` scenes, supported room roles, camera travel endpoints, and a view width in world units. Store the scene, its BIN, and its PNGs together. Room roles are `entrance`, `battle`, `boss`, `quiet`, `treasure`, and `any`. The role selects scenery from the room's original purpose, so a cleared fight keeps its scene when revisited. Corridor selection is stable per seed and corridor ID. Asset binaries and their preview images stay private.

The authored ground contact uses world Y = 0. The camera keeps the corridor's floor anchor at x600/y680 on the 1920 × 720 canvas and frames a room from x960/y680. The existing curio panel requests a short camera move and the camera eases back when it closes. Blender stand-ins can validate perspective and paint using that same frustum.

Static geometry keeps its completed texture while the camera is still. Travel and inspection request fresh frames. A new expedition or location waits for its own completed frame before using 3D, and a lost render target is recreated.

Mesh and texture reads run one at a time. During rapid travel the loader keeps the most recent requested scene and displays the painted view while its assets are getting ready.

Props, room curios, doorway art, and their interaction areas use the floor position projected by the last completed 3D frame. The inspection camera can shift the foot position across both axes. The relief mesh retains the original painting and transparent hit mask. Its foot and interaction surface follow the same camera as the party.

The regional haze and embers animate over the 3D background using the scene canvas. An in-place fight keeps the atmosphere mode of the captured frame. Painted fire emitters are reserved for the panorama they were authored for.

The Shroud's separate seawater material drifts on a 30-second loop. A stationary Shroud camera redraws up to 12 times per second for the surface. Other static scenes continue to reuse their completed frame.

Before treating this as the live view, check both walking directions, entrance and exit doors, real curio selection and item drop, camping, fight in place, return from combat, and repeated visits across the four regions. Validate floor contact and frame time with the native actor stage. Foreground occlusion against live characters, per-curio 3D meshes, and the visual effect of the Shroud's water motion need native review.
