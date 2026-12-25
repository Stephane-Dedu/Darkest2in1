using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dungeon;

public sealed class ExpeditionViewPack
{
    public const string Manifest = "view.json";
    public const int MaxManifestBytes = 32 * 1024;
    private static readonly string[] Roles = { "any", "battle", "boss", "entrance", "quiet", "treasure" };
    private readonly Scene[] _halls;
    private readonly Dictionary<string, Scene[]> _rooms;

    private ExpeditionViewPack(Scene[] halls, Scene[] rooms)
    {
        _halls = halls;
        _rooms = rooms.GroupBy(scene => scene.Role).ToDictionary(group => group.Key, group => group.ToArray());
    }

    public static ExpeditionViewPack Load(string sceneryFolder, string region)
    {
        if (string.IsNullOrWhiteSpace(sceneryFolder) || RegionalScenery.For(region) == null) return null;
        string folder = Path.Combine(sceneryFolder, "Expedition3D", region);
        var manifest = new FileInfo(Path.Combine(folder, Manifest));
        if (!manifest.Exists) return null;
        if (manifest.Length > MaxManifestBytes) throw new InvalidDataException("3D expedition manifest exceeds its size limit");
        return Parse(File.ReadAllText(manifest.FullName), region, folder);
    }

    public static ExpeditionViewPack Parse(string json, string region, string folder)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (RegionalScenery.For(region) == null || (int?)doc["version"] != 1 || (string)doc["region"] != region)
            throw new InvalidDataException("3D expedition manifest has the wrong version or region");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Scene[] Read(string key, bool hall)
        {
            var entries = doc[key] as JArray;
            if (entries == null || entries.Count == 0 || entries.Count > PrivateRoomScenery.MaxVariants)
                throw new InvalidDataException($"3D expedition manifest requires 1 to {PrivateRoomScenery.MaxVariants} {key}");
            var result = new List<Scene>(entries.Count);
            foreach (var entry in entries)
            {
                if (entry is not JObject row) throw new InvalidDataException("Invalid 3D expedition scene entry");
                string file = (string)row["file"];
                if (file == null || !file.EndsWith(".gltf", StringComparison.Ordinal) ||
                    file.Length > 70 || file.Length <= 5 ||
                    file.Take(file.Length - 5).Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-')) ||
                    !names.Add(file))
                    throw new InvalidDataException("3D scene requires a unique local glTF filename");
                string role = hall ? null : (string)row["role"];
                if (!hall && !Roles.Contains(role)) throw new InvalidDataException("Unknown 3D room role");
                float start = Coordinate(row, "start");
                float end = hall ? Coordinate(row, "end") : start;
                if (hall && end - start < 2) throw new InvalidDataException("3D corridor needs an increasing camera track");
                float width = Coordinate(row, "width");
                if (width < 12 || width > 30) throw new InvalidDataException("3D scene view width must be 12 to 30 units");
                result.Add(new Scene(Path.Combine(folder, file), role, start, end, width, hall));
            }
            return result.OrderBy(scene => scene.File, StringComparer.Ordinal).ToArray();
        }
        return new ExpeditionViewPack(Read("corridors", true), Read("rooms", false));
    }

    private static float Coordinate(JObject row, string key)
    {
        var node = row[key];
        if (node == null || node.Type is not (JTokenType.Float or JTokenType.Integer))
            throw new InvalidDataException($"3D scene needs numeric {key}");
        float value = (float)node;
        if (float.IsNaN(value) || float.IsInfinity(value) || Math.Abs(value) > 200)
            throw new InvalidDataException($"3D scene {key} is out of range");
        return value;
    }

    public Scene Hall(int seed, int corridorId) => Pick(_halls, seed ^ 0x43A91D27, corridorId);

    public Scene Room(int seed, Room room)
    {
        if (room == null || room.Id < 0) return null;
        string role = PrivateRoomScenery.Role(room);
        if (_rooms.TryGetValue(role, out var matches) ||
            role == "boss" && _rooms.TryGetValue("battle", out matches) ||
            _rooms.TryGetValue("any", out matches))
            return Pick(matches, seed, room.Id);
        return null;
    }

    private static Scene Pick(IReadOnlyList<Scene> scenes, int seed, int id)
    {
        if (id < 0 || scenes.Count == 0) return null;
        uint slot = (unchecked((uint)seed) % (uint)scenes.Count + (uint)id) % (uint)scenes.Count;
        return scenes[(int)slot];
    }

    public sealed class Scene
    {
        public readonly string File, Role;
        public readonly float Start, End, Width;
        public readonly bool IsHall;
        public float AnchorX => IsHall ? CorridorSceneryLayout.Anchor : CorridorSceneryLayout.ViewWidth * .5f;

        internal Scene(string file, string role, float start, float end, float width, bool hall)
        {
            File = file; Role = role; Start = start; End = end; Width = width; IsHall = hall;
        }

        public float ViewX(int tile, int count, bool reverse, float slide)
        {
            if (!IsHall) return Start;
            if (float.IsNaN(slide) || float.IsInfinity(slide)) slide = 0;
            return Start + (End - Start) * CorridorPanoramaLayout.ViewProgress(tile, count, reverse, slide);
        }

        // Neutral floor scale. Inspection changes the lens and eye, not the distance walked.
        public float TravelPixels(int tile, int count, bool reverse, float slide) =>
            (ViewX(tile, count, reverse, slide) - Start) * (CorridorSceneryLayout.ViewWidth / Width);
    }

    public static (float X, float Y, float Z) EyeOffset(float focus)
    {
        float ease = focus * focus * (3 - 2 * focus);
        return (.85f * ease, 4.5f - .8f * ease, -23 + 4 * ease);
    }

    /// <summary>Floor placement against the camera that rendered the scenery texture.</summary>
    public readonly struct FloorFrame
    {
        private readonly Scene _scene;
        private readonly int _count;
        private readonly bool _reverse;
        private readonly float _cameraX, _pixelsPerUnit, _rightAlongHall, _downAlongHall, _depthSlope;

        public FloorFrame(Scene scene, int count, bool reverse, float x, float focus)
        {
            _scene = scene;
            _count = count;
            _reverse = reverse;
            _cameraX = x;
            _pixelsPerUnit = CorridorSceneryLayout.ViewWidth / scene.Width;
            var eye = EyeOffset(focus);
            float horizontalSquared = eye.X * eye.X + eye.Z * eye.Z;
            float horizontalLength = (float)Math.Sqrt(horizontalSquared);
            float distanceSquared = horizontalSquared + eye.Y * eye.Y;
            _rightAlongHall = -eye.Z / horizontalLength;
            // The tilted camera's up axis projects part of the hall direction into canvas Y.
            _downAlongHall = eye.X * eye.Y / (horizontalLength * (float)Math.Sqrt(distanceSquared));
            // A point offset along the hall changes its camera-space depth when the eye turns.
            _depthSlope = -eye.X / distanceSquared;
        }

        public (float X, float FloorOffset) Project(float anchor, int tile = 0)
        {
            // Keep the authored anchor offset in world units as the camera inspects the floor.
            float delta = _scene.ViewX(tile, _count, _reverse, 0) - _cameraX;
            return ProjectParty(anchor + delta * _pixelsPerUnit);
        }

        public (float X, float FloorOffset) ProjectParty(float anchor)
        {
            float origin = _scene.AnchorX;
            float offset = (anchor - origin) / _pixelsPerUnit;
            float projected = offset * _pixelsPerUnit / (1 + offset * _depthSlope);
            return (origin + projected * _rightAlongHall, projected * _downAlongHall);
        }

        public (float X, float FloorOffset) Door(bool ahead) =>
            Project(CorridorDoorLayout.EdgeAnchor(ahead), _reverse == ahead ? 0 : _count - 1);
    }
}
