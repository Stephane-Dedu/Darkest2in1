"""Layer the original driving skyboxes and scenery meshes behind a DD2 expedition."""

from math import cos, radians, sin

import numpy as np


def _bounds(parts):
    return (np.min([v.min(axis=0) for v, *_ in parts], axis=0),
            np.max([v.max(axis=0) for v, *_ in parts], axis=0))


def add_skyline(stage, source, region):
    """Use native UVs, textures, cutouts and tints throughout. All units are metres."""
    # The source prefabs surround a driving camera over hundreds of metres.
    # Keep their elevation proportions, compress their depth into the far band,
    # and centre only the textured renderers. The Shroud's ocean and fog planes
    # have no colour texture and would put its cliffs entirely off screen.
    parts = source.geometry(f"roads/skybox_{region}_long_prefab", only=("merged_driving_01",))
    low, high = _bounds(parts)
    span = high - low
    xy = {"city": .156, "farm": .193, "forest": .255, "coast": .407}[region]
    scale = np.array([xy, xy, 24.0 / span[2]])
    stage.add(parts, scale=scale, offset=(-(low[0] + high[0]) * .5 * xy,
                                         -1.6 if region == "city" else -.45, 48 - low[2] * scale[2]))

    def place(asset, x, z, size, yaw=0, base=-.6):
        # Rotate complete prefabs rather than individual cards. Remove square
        # terrain foundations without discarding the farm_midground materials.
        pieces = source.geometry(asset if "/" in asset else "roads/" + asset,
                                 exclude=("ground_distance", "road_01", "ground_slab"))
        a = radians(yaw)
        rotation = np.array([[cos(a), 0, -sin(a)], [0, 1, 0], [sin(a), 0, cos(a)]])
        placed = [(points @ rotation, uv, faces, mat) for points, uv, faces, mat in pieces]
        lo, hi = _bounds(placed)
        pivot = np.array([(lo[0] + hi[0]) * .5, lo[1], lo[2]])
        stage.add(placed, scale=size, offset=np.array([x, base, z]) - pivot * size)

    if region == "city":
        # Broken rooflines. The central crossing looks out between two towers.
        for i, x, z, scale in [(4, -41, 39, 1.14), (2, -16, 43, 1.03),
                               (4, 12, 42, .94), (2, 40, 40, 1.32)]:
            place(f"city_skirt_back_{i:02}", x, z, scale, 90)
        for i, x, z, scale, yaw in [(1, -39, 25, .92, 82), (3, -23, 18, .67, 55),
                                    (6, -12, 31, .75, 90), (5, -6.4, 24, .69, 68),
                                    (4, 11, 25, .77, 104), (1, 23, 20, .87, 109),
                                    (2, 38, 34, 1.08, 90), (5, 47, 21, .87, 22)]:
            place(f"city_skirt_mid_{i:02}", x, z, scale, yaw)
    elif region == "farm":
        # Open furrows framed by farms, with the original mill above them.
        for x, z, scale in [(-40, 37, 1.18), (1, 42, 1.13), (42, 39, 1.28)]:
            place("farm_skirt_high", x, z, scale, 90)
        place("farm_skirt_high_2_crops", -4, 30, 1.32, 90)
        for name, x, z, scale, yaw in [
                ("farmhouse", -37, 24, 1.4, -24), ("bigbarn_destroyed_01", -23, 18, 1.26, 19),
                ("windmill_01", -10, 32, .85, -14), ("shed", -6, 23, 1.04, -23),
                ("cottage", 9, 26, 1.27, 21), ("bigbarn", 18, 28, 1.62, -17),
                ("watertower", 28, 21, 1.7, 37), ("farmhouse_destroyed_01", 39, 32, 1.36, 31)]:
            place("exp/farm_" + name, x, z, scale, yaw, -.32)
        for x, z, scale in [(-31, 16, 1.9), (-13, 18, 1.71), (10.4, 34, 1.12),
                            (15, 17, 1.38), (31, 14, 2.1)]:
            place("farm_skirt_high_1_crops", x, z, scale, 90, -.1)
    elif region == "forest":
        # Two dense flanks, a lower central stand and isolated trunks at
        # different depths for parallax while tracking through the Tangle.
        place("forest_skirt_high_02", -31, 31, .89, 90, -1.3)
        place("forest_skirt_low_03", 29, 28, .84, -90, -1.4)
        for x, z, size, yaw in [(-41, 14, .91, -88), (-25, 21, .71, 156),
                                (-15, 16, 1.08, 67), (-7, 29, .73, -108),
                                (4.8, 39, .55, 82), (12, 21, .94, 31),
                                (25, 17, 1.07, 119), (39, 15, .81, -62)]:
            place("forest_skirt_high_01", x, z, size, yaw, -1.04)
    elif region == "coast":
        # A break between two wharves gives a view across to the cliff cutouts.
        for i, x, z, size in [(1, -41, 39, 2), (2, -4, 44, 1.47), (1, 37, 38, 2.15)]:
            place(f"coast_skirt_cliffs_mdl_{i:02}", x, z, size, 0, -1.25)
        for i, x, z, size, yaw in [(6, -38, 22, 1.2, 87), (4, -26, 15, 1.07, 42),
                                    (3, -10, 24, .81, 102), (2, 8, 17, .87, -39),
                                    (6, 23, 26, 1.35, -72), (4, 36, 16, 1.27, -68)]:
            place(f"coast_skirt_low_{i:02}", x, z, size, yaw, -1.36)
        place("exp/coast_building_03", -17, 27, 2.34, 11, -1.23)
        place("exp/coast_building_destroyed_01", 14, 22, 1.76, -21, -1.02)
