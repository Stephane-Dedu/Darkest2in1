using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dungeon;

public sealed class ExpeditionViewPack
{
    public const string Manifest = "view.json";
    public const int MaxManifestBytes = 32 * 1024;
    /// <summary>What kind of room a place was made for. A "lair" belongs to one boss, who is met there by its name (<see cref="LairBoss.Place"/>); no other room shows it.</summary>
    private static readonly string[] Roles = { "any", "battle", "boss", "entrance", "lair", "quiet", "treasure" };
    private readonly Scene[] _halls;
    private readonly Dictionary<string, Scene[]> _rooms;
    public const float RoadFrom = -6f, RoadTo = 12f;

    public bool Painted { get; }

    private ExpeditionViewPack(Scene[] halls, Scene[] rooms, bool painted)
    {
        Painted = painted;
        _halls = halls;
        _rooms = rooms.GroupBy(scene => scene.Role).ToDictionary(group => group.Key, group => group.ToArray());
    }

    public static ExpeditionViewPack Load(string sceneryFolder, string region)
    {
        if (string.IsNullOrWhiteSpace(sceneryFolder) || RegionalScenery.For(region) == null) return null;
        return Read(Path.Combine(sceneryFolder, "Expedition3D", region), region);
    }

    public static ExpeditionViewPack LoadPainted(string packs, string region)
    {
        if (string.IsNullOrWhiteSpace(packs) || RegionalScenery.For(region) == null) return null;
        var pack = Read(Path.Combine(packs, region), region);
        if (pack != null && !pack.Painted) throw new InvalidDataException("Not a painted scenery pack");
        return pack;
    }

    public int ReadLight(string packs, string region)
    {
        string file = Path.Combine(packs, region, "light.json");
        long length = PackFiles.Length(file);
        if (length < 0) return 0;
        if (length > 524288) throw new InvalidDataException("Scene light exceeds its size limit");
        return AddLight(PackFiles.ReadAllText(file));
    }

    public int AddLight(string json)
    {
        var lights = SceneLight.Parse(json);
        int known = 0;
        foreach (var scene in _halls.Concat(_rooms.Values.SelectMany(rooms => rooms)))
        {
            if (lights.TryGetValue(Path.GetFileName(scene.File), out var light))
            {
                scene.Light = light;
                known++;
            }
        }
        return known;
    }

    private static ExpeditionViewPack Read(string folder, string region)
    {
        string manifest = Path.GetFullPath(Path.Combine(folder, Manifest));
        long length = PackFiles.Length(manifest);
        if (length < 0) return null;
        if (length > MaxManifestBytes) throw new InvalidDataException("3D expedition manifest exceeds its size limit");
        return Parse(PackFiles.ReadAllText(manifest), region, folder);
    }

    public static ExpeditionViewPack Parse(string json, string region, string folder)
    {
        var doc = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (RegionalScenery.For(region) == null || (int?)doc["version"] != 1 || (string)doc["region"] != region)
            throw new InvalidDataException("3D expedition manifest has the wrong version or region");
        var mark = doc["painted"];
        int painted = mark != null && mark.Type == JTokenType.Integer ? ((int)mark) : 0;
        int num = painted;
        if ((uint)num > 1u) throw new InvalidDataException("Unknown kind of painted scenery");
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
                if (!IsSceneFile(file) || !names.Add(file))
                    throw new InvalidDataException("3D scene requires a unique local glTF filename");
                string role = hall ? null : (string)row["role"];
                if (!hall && !Roles.Contains(role)) throw new InvalidDataException("Unknown 3D room role");
                float start = Coordinate(row, "start");
                float end = hall ? Coordinate(row, "end") : start;
                if (hall && end - start < 2) throw new InvalidDataException("3D corridor needs an increasing camera track");
                float width = Coordinate(row, "width");
                if (width < 12 || width > 30) throw new InvalidDataException("3D scene view width must be 12 to 30 units");
                float every = hall && row["every"] != null ? Coordinate(row, "every") : 0f;
                if (every < 0 || every > 12) throw new InvalidDataException("A hall without an end needs up to 12 units a square");
                result.Add(new Scene(Path.Combine(folder, file), role, start, end, width, hall, painted == 1, every, HeavenOf(row)));
            }
            return result.OrderBy(scene => scene.File, StringComparer.Ordinal).ToArray();
        }
        return new ExpeditionViewPack(Read("corridors", hall: true), Read("rooms", hall: false), painted == 1);
    }

    private static Heaven? HeavenOf(JObject row)
    {
        if (row["sky"] is not { } sky) return null;
        if (sky is not JArray { Count: 5 } n || n.Any(v => v.Type is not (JTokenType.Float or JTokenType.Integer) || Math.Abs((float)v) > 200f) || (float)n[4] is < .2f or > 5f)
            throw new InvalidDataException("What hangs in a sky needs five numbers");
        return new Heaven((float)n[0], (float)n[1], (float)n[2], (float)n[3], (float)n[4]);
    }

    /// <summary>What hangs in the sky of a hall without an end: where its middle is on the sky's own picture, how far beside the middle of the view it stands when the party
    /// sets out and when they arrive, and how many times as large it has become by then.</summary>
    public readonly struct Heaven
    {
        public readonly float X, Y, From, To, Grows;

        public Heaven(float x, float y, float from, float to, float grows)
        {
            X = x;
            Y = y;
            From = from;
            To = to;
            Grows = grows;
        }

        /// <summary>After so much of the way (0 to 1): how far beside the middle, and how large.</summary>
        public (float Beside, float Size) After(float way)
        {
            float t = Math.Max(0f, Math.Min(1f, way));
            return (From + (To - From) * t, 1f + (Grows - 1f) * t);
        }
    }

    internal static bool IsSceneFile(string file)
    {
        if (file != null && file.EndsWith(".gltf", StringComparison.Ordinal))
        {
            int length = file.Length;
            if (length > 5 && length <= 70)
            {
                return file.Take(file.Length - 5).All(c => 
                {
                    switch (c)
                    {
                        case '-':
                        case '0':
                        case '1':
                        case '2':
                        case '3':
                        case '4':
                        case '5':
                        case '6':
                        case '7':
                        case '8':
                        case '9':
                        case '_':
                        case 'a':
                        case 'b':
                        case 'c':
                        case 'd':
                        case 'e':
                        case 'f':
                        case 'g':
                        case 'h':
                        case 'i':
                        case 'j':
                        case 'k':
                        case 'l':
                        case 'm':
                        case 'n':
                        case 'o':
                        case 'p':
                        case 'q':
                        case 'r':
                        case 's':
                        case 't':
                        case 'u':
                        case 'v':
                        case 'w':
                        case 'x':
                        case 'y':
                        case 'z':
                            return true;
                        default: return false;
                    }
                });
            }
        }
        return false;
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

    public Scene Camp { get; set; }

    /// <summary>The rooms beyond the altars of the past, by boss (<see cref="PaintedPasts"/>).</summary>
    public IReadOnlyDictionary<string, Scene> Pasts { get; set; }

    public IReadOnlyList<Scene> Halls => _halls;

    /// <summary>The places a room can show, and whether each was made for another kind of room.</summary>
    internal IEnumerable<(Scene Place, bool Borrowed)> PlacesFor(Room room)
    {
        string role = PrivateRoomScenery.Role(room);
        string made = _rooms.ContainsKey(role) ? role : role == "boss" ? "battle" : "any";
        foreach (var place in Made(made)) yield return (place, false);
        if (role is "entrance" or "boss" && _rooms.ContainsKey(made)) yield break;
        foreach (string other in new[] { "any", "battle" })
            if (other != made)
                foreach (var place in Made(other)) yield return (place, true);
    }

    private Scene[] Made(string role) => _rooms.TryGetValue(role, out var places) ? places : Array.Empty<Scene>();

    /// <summary>The place in this file (without its ending), or null when the region has none of that name.</summary>
    internal Scene RoomNamed(string name) =>
        _rooms.Values.SelectMany(places => places).FirstOrDefault(place => Path.GetFileNameWithoutExtension(place.File) == name);

    private SceneCast _cast;

    /// <summary>How this region's places are dealt out over the map of an expedition. Kept for the map the party is on.</summary>
    public SceneCast Cast(ExpeditionState exp)
    {
        if (exp?.Map == null) return null;
        var boss = ZoneBase.BossOf(exp.Quest);
        return Cast(exp.Map, exp.Seed, exp.Quest?.MapName == PlotMap.Opening, boss?.Place, boss?.OldPlace);
    }

    /// <param name="lair">The place the quest's boss waits in, if it has one of its own.</param>
    /// <param name="oldLair">Where it waits when this pack does not have that place.</param>
    public SceneCast Cast(DungeonMap map, int seed, bool oldRoad = false, string lair = null, string oldLair = null)
    {
        if (map == null) return null;
        if (_cast == null || !_cast.IsFor(map, seed)) _cast = new SceneCast(this, map, seed, oldRoad, RoomNamed(lair) != null ? lair : oldLair);
        return _cast;
    }

    public sealed class Scene
    {
        public readonly string File, Role;
        public readonly float Start, End, Width;
        public readonly bool IsHall, Painted;
        /// <summary>A hall without an end stands behind itself again and again: so many units for each of its squares. 0: the place is as long as it is, however many squares
        /// the hall has.</summary>
        public readonly float Every;
        public readonly Heaven? Sky;
        internal SceneLight Light;

        public float AnchorX
        {
            get
            {
                if (!IsHall) return 960f;
                return 600f;
            }
        }

        public bool HasLight => Light != null;

        internal Scene(string file, string role, float start, float end, float width, bool hall, bool painted = false, float every = 0f, Heaven? sky = null)
        {
            Every = every;
            Sky = sky;
            Painted = painted;
            File = file;
            Role = role;
            Start = start;
            End = end;
            Width = width;
            IsHall = hall;
        }

        public float ViewX(int tile, int count, bool reverse, float slide)
        {
            if (!IsHall) return Start;
            if (float.IsNaN(slide) || float.IsInfinity(slide)) slide = 0f;
            return Start + (End - Start) * Times(count) * CorridorPanoramaLayout.ViewProgress(tile, count, reverse, slide);
        }

        /// <summary>How often the place stands there for a hall of so many squares.</summary>
        public int Times(int squares) => Every <= 0f ? 1 : Math.Max(1, (int)Math.Round(Every * CorridorPanoramaLayout.TravelSpan(squares) / (End - Start)));

        public HeroLight LightAt(float cameraX, float px, bool mirrored)
        {
            if (Light == null) return HeroLight.None;
            float x = cameraX + (px - AnchorX) * Width / 1920f, whole = End - Start;
            if (Every > 0f) x -= whole * (float)Math.Floor((x - Start) / whole);
            if (!mirrored) return Light.At(x);
            return Light.At(ExpeditionPassage.SceneryX(x, Start, End, reverse: true)).Mirrored();
        }

        public float TravelPixels(int tile, int count, bool reverse, float slide) =>
            (ViewX(tile, count, reverse, slide) - Start) * (1920f / Width);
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
