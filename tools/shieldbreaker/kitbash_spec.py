"""The Shieldbreaker's costume from native DD2 surfaces: selection, fitting and repaint per piece.

Hues are degrees. DD1 palette: cream cloth, gold cloth (about 38 degrees), green ties (about 85 degrees).
"""
PAGE = 2048
PACK_HEIGHT = 1536          # the bottom 512 rows of the page hold authored tiles (the shield's paint)
PIECES = {
    'turban': dict(source='msh_occultist', rule="bone.startswith('Head') and y > 162 and sat < .55 and val > .2",
                   grow=2, grow_rule="bone.startswith('Head') and y > 160", mode='rigid', bone='Head_TopSHJnt', scale=(1.04, .74, 1.04), offset=(0, 1.2, 0)),
    # DD1's veil hangs from under the cap and frames the face: the Vestal's hood, worn under the turban.
    'hood': dict(source='msh_vestal', rule="(bone.startswith('Head') or bone.startswith('Neck') or 'hat' in bone) and y > 140 and sat < .35 and val < .3",
                 mode='rigid', bone='Head_TopSHJnt', scale=.97, offset=(0, -1.0, 0),
                 drop="abs(x) < 10.5 and 150 < y < 178 and z > 6",
                 recolour=dict(hue=40, sat_abs=.2, gain=2.4, lift=.3, ink_soft=.35)),
    'veil_scarf': dict(source='msh_crusader', rule="y > 120 and 10 < hue < 45 and sat > .45 and val > .2", grow=1,
                       mode='torso', lateral=.9, depth=.9, recolour=dict(hue=40, sat_abs=.22, gain=.95, lift=.06)),
    'sash': dict(source='msh_occultist', rule="25 < hue < 65 and sat > .4 and val > .18 and (bone in ('Spine_01SHJnt', 'ROOTSHJnt') and 88 < y < 116 or bone.startswith('Belt') and y > 82)",
                 grow=1, grow_rule="20 < hue < 70 and sat > .3 and (bone in ('Spine_01SHJnt', 'ROOTSHJnt') and 86 < y < 118 or bone.startswith('Belt') and y > 80)",
                 mode='torso', lateral=.82, depth=.85, recolour=dict(hue=80, sat_abs=.8, gain=.8)),
    'trousers': dict(source='msh_man_at_arms', rule="y < 92 and ((hue < 20 or hue > 330) and sat > .3 and (bone.find('Leg') >= 0 or bone.startswith('ROOT')))",
                     grow=2, grow_rule="y < 92 and bone.find('Arm') < 0", mode='limb', radial=.95,
                     recolour=dict(hue=35, sat_abs=.78, gain=.92, lift=.03, fill_dark=.12, ink_soft=.12)),
    'legwraps': dict(source='msh_leper', rule="y < 40 and bone.find('Leg') >= 0 and bone.find('Corselet') < 0", mode='limb',
                     radial=.95, recolour=dict(hue=33, sat_abs=.40, gain=.9, lift=.03)),
    'knee_guard': dict(source='msh_leper', rule="bone == 'l_Leg_Corselet_AuxSHJnt'", mode='limb', radial=1.0),
    'pauldron': dict(source='msh_duelist_wpn_pauldron', rule="True", mode='rigid', src_rig='msh_duelist',
                     src_bone='r_Arm_ShoulderSHJnt', bone='l_Arm_ShoulderSHJnt', mirror_x=True, scale=.92,
                     offset=(0, 1.0, 0)),
    'spear': dict(source='msh_jester_wpn_spear', rule="True", mode='raw', bone='r_Arm_WristSHJnt'),
}
# Paint for authored parts, as (u0, v0, u1, v1) in the source texture.
SWATCHES = {
    'gold_cloth': dict(source='msh_occultist', uv=(.84, .38, .96, .60)),
    'green_cloth': dict(source='msh_occultist', uv=(.84, .38, .96, .60), recolour=dict(hue=80, sat_abs=.8, gain=.8)),
    'mask_gold': dict(source='msh_occultist', uv=(.62, .72, .76, .82), recolour=dict(hue=41, sat_abs=.72, gain=.9, lift=.02, ink_soft=.65)),
    'cream_cloth': dict(source='msh_occultist', uv=(.62, .72, .76, .82)),
    'steel': dict(source='msh_duelist_wpn_pauldron', uv=(.25, .45, .55, .70)),
    'trouser_cloth': dict(source='msh_man_at_arms', uv=(.27, .45, .40, .58), recolour=dict(hue=35, sat_abs=.78, gain=.92, lift=.03, ink_soft=.12)),
    'wood': dict(source='msh_jester_wpn_spear', uv=(.02, .10, .30, .85)),
}
