"""Build the private v2 Shieldbreaker: the Hellion's anatomy dressed in native DD2 costume pieces.

Run with uv run --with UnityPy --with numpy --with pillow python tools/shieldbreaker/build_v2.py --help.
The output contains modified game geometry/textures: never redistribute it.
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
# Source meshes per bundle (relative to StreamingAssets/aa). The Crusader and Duelist are DD2 DLC.
SOURCES = {
    'hero_hellion_assets_basegame.bundle': ['msh_hellion'],
    'hero_occultist_assets_basegame.bundle': ['msh_occultist'],
    'hero_man_at_arms_assets_basegame.bundle': ['msh_man_at_arms'],
    'hero_leper_assets_basegame.bundle': ['msh_leper'],
    'hero_jester_assets_basegame.bundle': ['msh_jester_wpn_spear'],
    'hero_vestal_assets_basegame.bundle': ['msh_vestal'],
    'dlc_dul_cru/dlc_dul_cru_hero_crusader_assets_all.bundle': ['msh_crusader'],
    'dlc_dul_cru/dlc_dul_cru_hero_duelist_assets_all.bundle': ['msh_duelist', 'msh_duelist_wpn_pauldron'],
}


def run(*args, env=None):
    subprocess.run([str(a) for a in args], check=True, env=env)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--game', type=Path, required=True)
    p.add_argument('--dd1', type=Path, help='DD1 asset root; defaults to --game for the combined install')
    p.add_argument('--output', type=Path, required=True, help='Private output directory, outside the repository')
    p.add_argument('--blender', type=Path, required=True)
    a = p.parse_args()
    repo = HERE.parents[1]
    output = a.output.resolve()
    if output == repo or repo in output.parents:
        p.error('Derived game assets must be written outside the repository')
    parts, work = output / 'parts', output / 'work'
    for folder in (output, parts, work):
        folder.mkdir(parents=True, exist_ok=True)
    aa = a.game / 'Darkest Dungeon II_Data/StreamingAssets/aa'
    for bundle, meshes in SOURCES.items():
        if not all((parts / f'{m}.json').exists() for m in meshes):
            if not (aa / bundle).is_file():
                p.error(f'Missing DD2 bundle {bundle}')
            run(sys.executable, HERE / 'kitbash_extract.py', parts, ','.join(meshes), aa / bundle)
    sys.path.insert(0, str(HERE))
    from reference_parts import unpack
    dd1 = (a.dd1 or a.game) / 'dlc/702540_shieldbreaker/heroes/shieldbreaker'
    if not dd1.is_dir():
        p.error('Shieldbreaker DLC art missing; pass the owned DD1 install with --dd1')
    unpack(dd1, output / 'reference')
    # The Hellion donor: rig, mesh and the earlier pass's skin repaint (warpaint removed, midriff bared).
    shutil.copy(parts / 'msh_hellion.json', output / 'donor.json')
    for kind in ('col', 'ink'):
        shutil.copy(parts / f'tex_hellion_{kind}.png', output / f'tex_hellion_{kind}.png')
    from native_body import paint_atlas
    paint_atlas(output)
    run(sys.executable, HERE / 'kitbash.py', parts, work)
    run(sys.executable, HERE / 'hellion_paint.py', parts, output / 'tex_hellion_remodel_col.png', work)
    run(sys.executable, HERE / 'atlas_v2.py', work / 'hellion_base.png', work / 'hellion_ink.png', work, output / 'reference')
    shutil.copy(work / 'kitbash.json', output / 'kitbash.json')
    shutil.copy(work / 'atlas_base.png', output / 'shieldbreaker_base.png')
    shutil.copy(work / 'atlas_ink.png', output / 'shieldbreaker_ink.png')
    run(a.blender, '--background', '--factory-startup', '--threads', '4', '--python-exit-code', '1', '--python',
        HERE / 'model_blender.py', '--', output, env=dict(os.environ, SB_DESIGN='design_v2.py'))
    print('v2 pack written to', output)
