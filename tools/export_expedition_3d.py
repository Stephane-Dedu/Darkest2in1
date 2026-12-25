"""Export private expedition scene meshes from existing native-kit scene folders."""

import argparse
import hashlib
import json
import shutil
from collections import defaultdict
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image


SETTINGS = {
    "city": {
        "floor": ("arenas/scenes_scenes_combat_arena_city_urgent_repairs", "road_rough_patch_darker"),
        "wall": ("exp/city_ruins_01", "exp/city_ruins_03", "exp/city_ruins_04", "exp/city_bigwall_main"),
        "rooms": ("dungeon_interior", "dungeon_exterior", "faction"),
    },
    "farm": {
        "floor": ("roads/farm_tile_01", "farm_footpath"),
        "wall": ("roads/farm_tile_02", "roads/farm_tile_10", "roads/farm_tile_04", "roads/farm_tile_20"),
        "rooms": ("faction", "resist", "dungeon_interior"),
    },
    "forest": {
        "floor": ("roads/road_forest_brambles_diagonal_quad_01", "forest_road_roots_01"),
        "wall": ("roads/forest_tile_13", "roads/forest_tile_06", "roads/forest_tile_11", "roads/forest_tile_brambles_02"),
        "rooms": ("faction", "resist", "dungeon_interior"),
    },
    "coast": {
        "floor": ("roads/road_coast_diagonal_corner_01", "coast_road_01_mix_alt"),
        "wall": ("exp/coast_building_destroyed_01", "roads/coast_tile_11",
                 "exp/coast_building_03", "roads/coast_tile_12"),
        "rooms": ("resist", "gaunt_chirurgeon", "dungeon_interior"),
    },
}
SKIP = ("env_black", "ground_dark", "vfx", "fog", "smoke", "lightshaft", "light_shaft",
        "godray", "collider", "scorch", "shadow_plane", "glow")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


class Source:
    def __init__(self, kit):
        self.kit = kit
        self.paths = set()

    @lru_cache(maxsize=48)
    def scene(self, asset):
        folder = self.kit / asset
        path = folder / "scene.json"
        self.paths.add(path)
        return folder, json.loads(path.read_text(encoding="utf-8"))

    def material(self, folder, info):
        texture = (folder / info["texture"]).resolve(strict=True)
        texture.relative_to(self.kit)
        self.paths.add(texture)
        return texture, tuple(max(0, min(1, float(value))) for value in info["tint"][:3]), bool(info["cutout"])

    def named_material(self, asset, name):
        folder, data = self.scene(asset)
        return self.material(folder, next(info for info in data["materials"].values() if info["name"] == name))

    @lru_cache(maxsize=48)
    def geometry(self, asset, exclude=(), only=()):
        folder, data = self.scene(asset)
        parts = []
        blobs = {}
        for obj in data["objects"]:
            name = obj["name"].lower()
            if (not obj["enabled"] or not obj["active"] or obj["lod_skip"] or
                    any(word in name for word in SKIP) or not obj["materials"] or
                    only and not any(word in name for word in only)):
                continue
            identifier = obj["mesh"]
            if identifier not in blobs:
                path = folder / f"mesh-{identifier}.npz"
                self.paths.add(path)
                with np.load(path, allow_pickle=False) as blob:
                    blobs[identifier] = dict(blob)
            blob = blobs[identifier]
            slots = np.repeat(np.arange(len(blob["sub"])), blob["sub"])
            mask = np.ones(len(slots), dtype=bool)
            if "first" in obj:
                mask = (slots >= obj["first"]) & (slots < obj["first"] + obj["count"])
                slots = slots - obj["first"]
            slots = np.clip(slots, 0, len(obj["materials"]) - 1)
            transform = np.asarray(obj["world"])
            mirrored = np.linalg.det(transform[:3, :3]) < 0
            for slot, key in enumerate(obj["materials"]):
                info = data["materials"][key]
                if not info["texture"] or any(word in info["name"].lower() for word in SKIP + exclude):
                    continue
                triangles = blob["tri"][mask & (slots == slot)]
                if not len(triangles) or not len(blob["uv"]):
                    continue
                used, remap = np.unique(triangles, return_inverse=True)
                points = (np.c_[blob["v"][used], np.ones(len(used))] @ transform.T)[:, :3]
                uv = blob["uv"][used] * np.asarray(info["scale"]) + np.asarray(info["offset"])
                faces = remap.reshape(-1, 3)
                if mirrored:
                    faces = faces[:, ::-1]
                parts.append((points, uv, faces, self.material(folder, info)))
        if not parts:
            raise ValueError(f"No textured geometry in {asset}")
        return parts


class Stage:
    def __init__(self):
        self.batches = defaultdict(list)

    def add(self, parts, scale=1, offset=(0, 0, 0), center=False):
        if center:
            low = np.min([points.min(axis=0) for points, *_ in parts], axis=0)
            high = np.max([points.max(axis=0) for points, *_ in parts], axis=0)
            origin = ((low[0] + high[0]) / 2, max(low[1], -0.75), low[2])
        else:
            origin = (0, 0, 0)
        for points, uv, triangles, material in parts:
            self.batches[material].append(((points - origin) * scale + offset, uv, triangles))

    def floor(self, material, width=100, near=-19, far=51, height=-.028):
        points = np.array([[-width / 2, height, near], [width / 2, height, near],
                           [width / 2, height, far], [-width / 2, height, far]])
        uv = points[:, [2, 0]] / (7.5, 8.8)
        self.add([(points, uv, np.array([[0, 2, 1], [0, 3, 2]]), material)])

    def pilings(self, parts, scale, offset, material):
        low = np.min([points.min(axis=0) for points, *_ in parts], axis=0)
        high = np.max([points.max(axis=0) for points, *_ in parts], axis=0)
        width, _, depth = (high - low) * scale
        triangles = np.array([[0, 1, 3], [1, 2, 3], [0, 4, 1], [1, 4, 5], [1, 5, 2], [2, 5, 6],
                              [2, 6, 3], [3, 6, 7], [3, 7, 0], [0, 7, 4], [4, 7, 5], [5, 7, 6]])
        for fraction in (-.34, .32):
            x = offset[0] + width * fraction
            z = offset[2] + depth * .20
            bottom, top = -3.1, offset[1] + 1.65
            points = np.array([(x + dx, y, z + dz) for y in (bottom, top)
                               for dx, dz in ((-.18, -.16), (.18, -.16), (.18, .16), (-.18, .16))])
            uv = points[:, [0, 1]] / (1.3, 2.3)
            self.add([(points, uv, triangles, material)])

    def export(self, target, name):
        document = {
            "asset": {"version": "2.0", "generator": "DD3 private expedition scene exporter"},
            "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"name": name, "mesh": 0}],
            "meshes": [{"name": name, "primitives": []}], "materials": [],
            "images": [], "textures": [], "bufferViews": [], "accessors": [],
        }
        if len(self.batches) > 128:
            raise ValueError("Too many painted material batches for this scene")
        buffer = bytearray()

        def accessor(array, component, kind, target_type, bounds=False):
            index = len(document["bufferViews"])
            data = array.tobytes()
            document["bufferViews"].append({"buffer": 0, "byteOffset": len(buffer),
                                            "byteLength": len(data), "target": target_type})
            buffer.extend(data)
            description = {"bufferView": index, "componentType": component, "count": len(array), "type": kind}
            if bounds:
                description.update(min=array.min(axis=0).tolist(), max=array.max(axis=0).tolist())
            document["accessors"].append(description)
            return index

        textures = {}
        vertices = triangles_total = 0
        for (texture, tint, clip), fragments in self.batches.items():
            if texture is not None and texture not in textures:
                leaf = "paint-" + digest(texture)[:24] + ".png"
                path = target / leaf
                if not path.exists():
                    shutil.copyfile(texture, path)
                textures[texture] = len(document["images"])
                document["images"].append({"uri": leaf})
                document["textures"].append({"source": textures[texture]})
            material = len(document["materials"])
            paint = {"baseColorFactor": [*tint, 1], "metallicFactor": 0, "roughnessFactor": 1}
            if texture is not None:
                paint["baseColorTexture"] = {"index": textures[texture]}
            document["materials"].append({
                "name": texture.stem if texture is not None else "Shroud seawater",
                "doubleSided": True, "alphaMode": "BLEND" if clip == "BLEND" else "MASK" if clip else "OPAQUE",
                "alphaCutoff": 0.4, "pbrMetallicRoughness": paint,
            })
            pos = np.concatenate([fragment[0] for fragment in fragments]).astype("<f4")
            uv = np.concatenate([fragment[1] for fragment in fragments]).astype("<f4")
            faces = []
            offset = 0
            for points, _, indices in fragments:
                faces.append(indices[:, ::-1] + offset)
                offset += len(points)
            indices = np.concatenate(faces).ravel().astype("<u4")
            pos[:, 0] *= -1
            uv[:, 1] = 1 - uv[:, 1]
            if not np.isfinite(pos).all() or not np.isfinite(uv).all():
                raise ValueError("Native mesh has non-finite coordinates")
            primitives = document["meshes"][0]["primitives"]
            primitives.append({
                "attributes": {"POSITION": accessor(pos, 5126, "VEC3", 34962, True),
                               "TEXCOORD_0": accessor(uv, 5126, "VEC2", 34962)},
                "indices": accessor(indices, 5125, "SCALAR", 34963), "material": material,
            })
            vertices += len(pos)
            triangles_total += len(indices) // 3
        if not 0 < vertices <= 600000:
            raise ValueError(f"{name} exceeds the stage vertex budget: {vertices}")
        document["buffers"] = [{"byteLength": len(buffer), "uri": name + ".bin"}]
        (target / (name + ".bin")).write_bytes(buffer)
        file = name + ".gltf"
        (target / file).write_text(json.dumps(document, separators=(",", ":")), encoding="utf-8")
        return file, {"vertices": vertices, "triangles": triangles_total, "paint_batches": len(self.batches)}


def shoreline_paint(source, water_folder, output):
    manifest = water_folder / "materials.json"
    data = json.loads(manifest.read_text(encoding="utf-8"))
    water = next(material for material in data["materials"] if material["name"] == "vfx_biome_common_water_ocean")
    source.paths.add(manifest)

    def native_mask(key):
        record = water["textures"][key]
        image = water_folder / record["file"]
        if digest(image) != record["sha256"]:
            raise ValueError(f"Reviewed water input changed: {image}")
        source.paths.add(image)
        with Image.open(image) as original:
            return np.asarray(original.convert("L").resize((512, 512), Image.Resampling.BILINEAR)) / 255

    cloud = native_mask("_CloudMaskTexture")
    foam = native_mask("_FoamTexture")
    intensity = cloud * np.roll(cloud.T, (151, 243), axis=(0, 1))
    detail = np.maximum(0, foam - .42) * 0.27
    color = np.array([25, 43, 51]) + intensity[:, :, None] * np.array([14, 24, 27]) + detail[:, :, None] * 72
    Image.fromarray(np.uint8(color.clip(0, 255)), "RGB").save(output)
    return output, (1, 1, 1), False


def region_pack(source, region, target, sea):
    settings = SETTINGS[region]
    floor = source.named_material(*settings["floor"])
    corridor = Stage()
    corridor.floor(floor, far=6.8 if region == "coast" else 66)
    if region == "coast":
        corridor.floor(sea, width=164, near=5, far=82, height=-1.15)
    walls = settings["wall"]
    exclude = ("tiling_skulls",) if region == "forest" else ()
    spacing = 10 if region == "forest" else 7
    for index, x in enumerate(range(-36, 39, spacing)):
        asset = walls[index % len(walls)]
        parts = source.geometry(asset, exclude)
        position = (x, -.03 if region != "coast" else -.50, 3.5 + 1.4 * (index % 3))
        corridor.add(parts, scale=1.35, offset=position, center=True)
        if region == "coast" and asset.startswith("exp/"):
            corridor.pilings(parts, 1.35, position, floor)
        distant = "roads/forest_tile_11" if region == "forest" and index % 2 == 0 else walls[(index + 2) % len(walls)]
        corridor.add(source.geometry(distant, exclude), scale=1.25,
                     offset=(x + 2.9, -.1, 22.0 + 2.3 * (index % 2)), center=True)
    track, metadata = corridor.export(target, "corridor")
    scenes = {track: metadata}
    manifest = {"version": 1, "region": f"dd2_{region}", "corridors": [
        {"file": track, "start": -14, "end": 14, "width": 19.2}], "rooms": []}
    for role, suffix in zip(("any", "entrance", "battle"), settings["rooms"]):
        room = Stage()
        asset = f"arenas/scenes_scenes_combat_arena_{region}_{suffix}"
        if region == "coast":
            beach = suffix in ("resist", "gaunt_chirurgeon")
            surface = source.named_material(asset, "coast_road_sand_02_combat") if beach else floor
            room.floor(surface, far=12 if beach else 6)
            room.floor(sea, width=164, near=8 if beach else 5, far=82, height=-1.15)
            kinds = ("monolith", "sandbar", "sand_dune", "grass", "candes_", "coast_rock",
                     "seaweed_", "coast_resist_node_planks") if beach else (
                     "dungeon_fork", "wood_plank", "roads_board", "roads_barnacles_sheet")
            grounded = [part for part in source.geometry(asset, only=kinds) if part[0][:, 2].min() < 16
                        and part[0][:, 1].min() <= .8]
            if not grounded:
                raise ValueError(f"No supported shoreline pieces in {asset}")
            room.add(grounded, scale=1.65, offset=(0, 0, 2.4))
            for index, x in enumerate((-19, -11, 9, 18)):
                backdrop = walls[(index + (1 if beach else 0)) % len(walls)]
                parts = source.geometry(backdrop)
                scale = 1.35 if beach else 1.7
                position = (x, -.90, 20 + 6 * (index % 2))
                room.add(parts, scale=scale, offset=position, center=True)
                if backdrop.startswith("exp/"):
                    room.pilings(parts, scale, position, floor)
        else:
            room.floor(floor)
            room.add(source.geometry(asset), scale=1.85, offset=(0, 0, 2.6))
        file, metadata = room.export(target, f"room-{role}")
        manifest["rooms"].append({"file": file, "role": role, "start": 0, "width": 19.2})
        scenes[file] = metadata
    (target / "view.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    return scenes


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kit", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--water", type=Path)
    args = parser.parse_args()
    kit = args.kit.resolve(strict=True)
    output = args.output.resolve()
    repo = Path(__file__).resolve().parents[1]
    if (repo / ".git").exists() and (output == repo or repo in output.parents):
        raise ValueError("Export game artwork to a private folder outside the repository")
    if output == kit or kit in output.parents:
        raise ValueError("Keep the native source kit immutable")
    output.mkdir(parents=True)
    source = Source(kit)
    water = args.water or kit.parent / "scenery-coast-v09" / "native-ocean"
    sea = shoreline_paint(source, water, output / "shroud-water-bake.png")
    reports = {}
    for region in SETTINGS:
        folder = output / "Expedition3D" / f"dd2_{region}"
        folder.mkdir(parents=True)
        reports[region] = region_pack(source, region, folder, sea)
        print(region, reports[region], flush=True)
    (output / "sources.json").write_text(json.dumps({
        "scenes": reports, "source_sha256": {str(path): digest(path) for path in sorted(source.paths)},
    }, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
