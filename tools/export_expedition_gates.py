"""Build the private, hinged expedition gate from the region's native scenery."""
import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

import numpy as np
from PIL import Image

from export_expedition_3d import SETTINGS, Source, Stage


# Each selection names one textured instance in its native arena.
REGIONAL_GATES = {
    "city": ("city_boss_beastmen", "city_fence_01", "city_faction", "city_gate_main_bridge_statue_02(clone) (1)", 4.2),
    "farm": ("farm_resist", "farm_fence_wood_01", "farm_faction", "signpost_01", 3.0),
}


def regional_gate(source, region, target):
    leaf_scene, rail_name, frame_scene, post_name, post_height = REGIONAL_GATES[region]

    def piece(scene, name):
        return source.geometry("arenas/scenes_scenes_combat_arena_" + scene, only=(name,))

    rail = piece(leaf_scene, rail_name)
    post = piece(frame_scene, post_name)
    # Align the fence span to the four-unit opening, maintaining native proportions and UVs.
    points = np.concatenate([xyz for xyz, *_ in rail])
    horizontal = points[:, [0, 2]]
    _, axes = np.linalg.eigh(np.cov(horizontal.T))
    right = axes[:, -1]
    if right[0] < 0:
        right = -right
    basis = np.array([[right[0], 0, -right[1]], [0, 1, 0], [right[1], 0, right[0]]])
    coordinates = points @ basis
    lo, hi = coordinates.min(axis=0), coordinates.max(axis=0)
    center = (hi + lo) / 2
    center[1] = lo[1]
    # The Sprawl arena puts these distant objects in deep shadow. Use their original
    # texture and tint hue at foreground value when they become interactable doors.
    def foreground(parts):
        if region != "city":
            return parts
        result = []
        for xyz, uv, faces, (texture, tint, clip) in parts:
            peak = max(tint)
            color = tuple(channel * .86 / peak for channel in tint) if peak > 0 else tint
            result.append((xyz, uv, faces, (texture, color, clip)))
        return result

    rail = foreground(rail)
    post = foreground(post)
    leaf = Stage()
    scale = 4 / (hi[0] - lo[0])
    leaf.add([((xyz @ basis - center) * scale, uv, faces, material) for xyz, uv, faces, material in rail])
    leaf.export(target, "leaf")

    frame = Stage()
    points = np.concatenate([xyz for xyz, *_ in post])
    low, high = points.min(axis=0), points.max(axis=0)
    foot = (low + high) / 2
    foot[1] = low[1]
    scale = post_height / (high[1] - low[1])
    half_span = (high[0] - low[0]) * scale / 2
    for side in (-1, 1):
        offset = np.array([side * (2.04 + half_span), 0, .12])
        frame.add([((xyz - foot) * scale + offset, uv, faces, material) for xyz, uv, faces, material in post])
    frame.export(target, "frame")


def shroud_gate(source, target):
    # The native dungeon entrance has a pair of fixed, barnacled uprights. Recover
    # their registration at the feet so their upper timbers keep their original lean.
    entry = "arenas/scenes_scenes_combat_arena_coast_dungeon_exterior"
    sides = [source.geometry(entry, only=(name,)) for name in ("gate_01", "gate_02")]
    points = [np.concatenate([part[0] for part in side]) for side in sides]
    feet = []
    for xyz in points:
        lo = xyz.min(axis=0)
        bottom = xyz[xyz[:, 1] < lo[1] + .25 * np.ptp(xyz[:, 1])]
        foot = (bottom.min(axis=0) + bottom.max(axis=0)) / 2
        foot[1] = lo[1]
        feet.append(foot)
    axis = feet[1] - feet[0]
    axis[1] = 0
    span = np.linalg.norm(axis)
    axis /= span
    basis = np.column_stack((axis, (0, 1, 0), (-axis[2], 0, axis[0])))
    origin = (feet[0] + feet[1]) / 2
    origin[1] = min(foot[1] for foot in feet)
    frame = Stage()
    frame.add([((xyz - origin) @ basis * (4.6 / span), uv, faces, mat)
               for side in sides for xyz, uv, faces, mat in side])
    frame.export(target, "frame")

    # Build a working dock gate out of three distinct DD2 wharf planks.
    # Rotate rigid boards into the rails, stiles and brace; keep their painted UVs.
    beach = "arenas/scenes_scenes_combat_arena_coast_barricade_gang_courtier"
    leaf = Stage()

    def board(name, length, degrees, location):
        parts = source.geometry(beach, only=(name,))
        xyz = np.concatenate([part[0] for part in parts])
        _, axes = np.linalg.eigh(np.cov(xyz.T))
        face = axes[:, [2, 1, 0]]
        if np.linalg.det(face) < 0:
            face[:, 2] *= -1
        local = xyz @ face
        center = (local.max(axis=0) + local.min(axis=0)) / 2
        factor = length / np.ptp(local[:, 0])
        angle = np.deg2rad(degrees)
        c, s = np.cos(angle), np.sin(angle)
        rotation = np.array([[c, s, 0], [-s, c, 0], [0, 0, 1]])
        leaf.add([(((verts @ face - center) * factor) @ rotation + location, uv, faces, mat)
                  for verts, uv, faces, mat in parts])

    wide = "coast_wood_plank_06 (2)"
    narrow = "coast_wood_plank_04 (2)"
    brace = "coast_wood_plank_03 (2)"
    board(wide, 4, 0, (0, .66, -.04))
    board(wide, 4, 0, (0, 2.03, -.04))
    for x in (-1.62, 1.62):
        board(narrow, 2.55, 90, (x, 1.28, .06))
    board(brace, 3.55, 23, (0, 1.35, -.14))
    leaf.export(target, "leaf")


def export_gate(source, region, target):
    if region == "coast":
        shroud_gate(source, target)
        return
    if region in REGIONAL_GATES:
        regional_gate(source, region, target)
        return
    asset = f"arenas/scenes_scenes_combat_arena_{region}_military"
    leaf = source.geometry(asset, only=("main_gate",))
    sides = [source.geometry(asset, only=(f"barricade_military_side_gate_0{i}",)) for i in (1, 2)]

    def vertices(parts):
        return np.concatenate([points for points, *_ in parts])

    def center(parts):
        p = vertices(parts)
        return (p.min(axis=0) + p.max(axis=0)) / 2

    # The military prefabs are baked into the arena's coordinate system. Recover the gate's
    # horizontal axis from its fixed side sections and keep all three in their native registration.
    right = center(sides[0]) - center(sides[1])
    right[1] = 0
    right /= np.linalg.norm(right)
    basis = np.column_stack((right, (0, 1, 0), (-right[2], 0, right[0])))
    p = vertices(leaf) @ basis
    low, high = p.min(axis=0), p.max(axis=0)
    origin = (low + high) / 2
    origin[1] = low[1]
    scale = 4 / (high[0] - low[0])
    for name, parts in (("leaf", leaf), ("frame", sides[0] + sides[1])):
        model = Stage()
        model.add([(((points @ basis) - origin) * scale, uv, faces, material)
                   for points, uv, faces, material in parts])
        model.export(target, name)


def export_region_horizon(texture, target, region=None):
    # The existing rear layer already contains the regional sky and distant silhouettes.
    # Place it beyond the playable scenery and keep the original paint and aspect ratio.
    with Image.open(texture) as image:
        width, height = image.size
    if width / height < 3 or width > 4096 or height > 4096:
        raise ValueError("Expected a wide regional rear layer within the runtime texture budget")
    span = 138
    top = -8 + span * height / width
    points = np.array([[-69, -8, 55], [69, -8, 55], [69, top, 55], [-69, top, 55]])
    uv = np.array([[0, 0], [1, 0], [1, 1], [0, 1]])
    stage = Stage()
    faces = np.array([[0, 2, 1], [0, 3, 2]])
    if region != "farm":
        stage.add([(points, uv, faces, (texture, (1, 1, 1), False))])
        stage.export(target, "horizon")
        return

    # Bring the rear painting down onto the Foetor fields ahead of the far
    # ground edge. The playable path is in front of this strip.
    # Scale the upright part about the neutral camera to preserve its framing.
    eye_y, eye_z = 4.5, -23
    bend_z = 42
    field_y = .06
    scale = (bend_z - eye_z) / (55 - eye_z)
    cut_v = ((field_y - eye_y) / scale + eye_y + 8) / (top + 8)
    half = span * scale / 2
    upper_y = eye_y + (top - eye_y) * scale
    # Continue the upright behind the bend. Antialiasing at the shared edge
    # otherwise mixes the dark terrain into two rows at the skyline.
    lower_y = field_y - .8
    lower_v = cut_v - (field_y - lower_y) / (scale * (top + 8))
    upright = np.array([[-half, lower_y, bend_z], [half, lower_y, bend_z],
                        [half, upper_y, bend_z], [-half, upper_y, bend_z]])
    stage.add([(upright, np.array([[0, lower_v], [1, lower_v], [1, 1], [0, 1]]),
                faces, (texture, (1, 1, 1), False))])

    # The near edge is transparent so the actual footpath shows through.
    # Shrinking the near end also keeps the painted landmarks in perspective.
    near_z = 18
    front_half = half * (near_z - eye_z) / (bend_z - eye_z)
    field = np.array([[-front_half, field_y, near_z], [front_half, field_y, near_z],
                      [half, field_y, bend_z], [-half, field_y, bend_z]])
    with TemporaryDirectory(dir=target) as temporary:
        image_path = Path(temporary) / f"{region}-distance.png"
        with Image.open(texture) as image:
            first = round((1 - cut_v) * height)
            land = image.crop((0, first, width, height)).convert("RGBA")
        rows = np.linspace(0, 1, land.height)
        opacity = 1 - rows * rows * (3 - 2 * rows)
        land.putalpha(Image.fromarray(np.broadcast_to(np.uint8(255 * opacity[:, None]),
                                                      (land.height, width)).copy()))
        # Mipmapped sampling spans multiple rows at grazing angles. Pad both ends
        # before packing the texture so that repeated UVs cannot leak across the seam.
        border = 48
        padded = np.pad(np.asarray(land), ((border, border), (0, 0), (0, 0)), mode="edge")
        Image.fromarray(padded).save(image_path)
        lo = (border + .5) / len(padded)
        hi = 1 - lo
        stage.add([(field, np.array([[0, lo], [1, lo], [1, hi], [0, hi]]),
                    faces, (image_path, (1, 1, 1), "BLEND"))])
        stage.export(target, "horizon")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kit", type=Path)
    parser.add_argument("output", type=Path, help="New private output folder")
    parser.add_argument("--scenery", type=Path, help="Installed regional scenery containing the original regional rear layers")
    parser.add_argument("--region", choices=tuple(SETTINGS), action="append", help="Export only the selected regional gates")
    args = parser.parse_args()
    kit = args.kit.resolve(strict=True)
    out = args.output.resolve()
    repo = Path(__file__).resolve().parents[1]
    if out == kit or kit in out.parents or (repo / ".git").exists() and (repo == out or repo in out.parents):
        raise ValueError("Use a new private directory outside the input kit and repository")
    out.mkdir(parents=True)
    source = Source(kit)
    for region in dict.fromkeys(args.region or SETTINGS):
        target = out / "Expedition3D" / f"dd2_{region}" / "passage"
        target.mkdir(parents=True)
        export_gate(source, region, target)
        if args.scenery:
            export_region_horizon((args.scenery / f"dd2_{region}-corridor-01.depth-back.png").resolve(strict=True), target.parent, region)


if __name__ == "__main__":
    main()

