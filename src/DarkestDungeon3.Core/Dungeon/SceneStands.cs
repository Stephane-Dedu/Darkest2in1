using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using Newtonsoft.Json.Linq;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>The objects of the art pack "props" by name: what kind each one is, and how much room it takes.</summary>
public sealed class ScenePropIndex
{
    /// <summary>Scenery is only looked at: nobody can use it, and it never changes.</summary>
    public enum Kind { Hall, Room, Block, Trap, Scenery }

    /// <summary>How far an object reaches from its foot: to the left and toward the viewer (below 0), to the right, up and
    /// away.</summary>
    public readonly struct Entry
    {
        public readonly Kind Kind;
        public readonly float Left, Right, High, Near, Far;

        public Entry(Kind kind, float left, float right, float high, float near, float far)
        {
            Kind = kind;
            Left = left;
            Right = right;
            High = high;
            Near = near;
            Far = far;
        }
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public int Count => _entries.Count;

    /// <summary>The pack in this folder, or null when there is none.</summary>
    public static ScenePropIndex Load(string folder)
    {
        string file = Path.Combine(folder, "props.json");
        return PackFiles.Exists(file) ? Parse(PackFiles.ReadAllText(file)) : null;
    }

    public static ScenePropIndex Parse(string json)
    {
        var all = JObject.Parse(json);
        if ((int?)all["version"] != 1 || all["props"] is not JObject props) throw new InvalidDataException("Not a list of objects");
        var index = new ScenePropIndex();
        foreach (var pair in props)
        {
            if (pair.Value is not JArray { Count: 6 } row || !Enum.TryParse((string)row[0], ignoreCase: true, out Kind kind)
                || Path.GetFileName(pair.Key) != pair.Key)
                throw new InvalidDataException("Bad object: " + pair.Key);
            float Size(int i)
            {
                float size = (float)row[i];
                return Math.Abs(size) <= 20f ? size : throw new InvalidDataException("Bad size: " + pair.Key);
            }
            index._entries.Add(pair.Key, new Entry(kind, Size(1), Size(2), Size(3), Size(4), Size(5)));
        }
        return index;
    }

    public bool TryGet(string name, out Entry entry)
    {
        entry = default;
        return name != null && _entries.TryGetValue(name, out entry);
    }

    private string Known(string name) => name != null && _entries.ContainsKey(name) ? name : null;

    /// <summary>The object of a curio, or of the DD1 picture it borrows.</summary>
    public string Curio(string id, string sprite) => Known(id) ?? Known(sprite);

    public string Trap(string id) => Known(id);

    /// <summary>What blocks the way: DD1 has one heap of rubble for every place, here it is made of what the region leaves
    /// lying about, in two ways where the pack has them.</summary>
    public string Obstacle(string id, string region, int pick)
    {
        string name = id switch
        {
            "rubble" => region is "warrens" or "dd2_farm" or "dd2_cave" ? "rubble-warrens" : "rubble-crypts",
            "town_rubble" => "rubble-crypts-2",   // the Old Road: barrels and planks of the brigands
            _ => id,
        };
        return (pick & 1) != 0 ? Known(name + "-2") ?? Known(name) : Known(name);
    }

    /// <summary>What a blocker made of DD2's things is called and what is said of it, where DD1's words for it no longer fit.
    /// </summary>
    public static (string Title, string Text)? BlockerWords(string name) => name switch
    {
        "rubble-crypts" => ("Wreckage", "Smashed furniture, thrown from every window, blocks the path."),
        "rubble-crypts-2" => ("Barricade", "Barrels, crates and splintered beams, piled up in despair, block the path."),
        "rubble-warrens" or "rubble-warrens-2" => ("Beast Stakes", "Sharpened stakes, sunk into a mound of dirt and flesh, bar the way."),
        "thorny_thicket" => ("Bone Cart", "An overgrown cart, heaped with the dead, blocks the path."),
        "shipwreck" => ("Wrecked Boat", "A broken boat and what is left of its cargo block the path."),
        _ => null,
    };
}

/// <summary>One object on its spot in a place, seen by a party that comes from one side.</summary>
public readonly struct SceneStand : IEquatable<SceneStand>
{
    /// <summary>The spot of a thing that belongs to the place itself.</summary>
    public const int Scenery = -2;

    public readonly ExpeditionViewPack.Scene Place;
    public readonly bool Mirrored;
    /// <summary>The square of the hall, -1 in a room, or <see cref="Scenery"/>.</summary>
    public readonly int Spot;
    public readonly string Name;
    public readonly bool Used;
    /// <summary>Where it stands: along the way the party walks, and how far behind the party's line.</summary>
    public readonly float X, Z;
    /// <summary>The place is dark: only its own light falls on it.</summary>
    public readonly bool Alone;

    public SceneStand(ExpeditionViewPack.Scene place, bool mirrored, int spot, string name, bool used, float x, float z, bool alone = false)
    {
        Alone = alone;
        Place = place;
        Mirrored = mirrored;
        Spot = spot;
        Name = name;
        Used = used;
        X = x;
        Z = z;
    }

    public SceneStand As(bool used) => new(Place, Mirrored, Spot, Name, used, X, Z);
    public SceneStand InTheDark() => new(Place, Mirrored, Spot, Name, Used, X, Z, alone: true);

    /// <summary>The place's light where it stands.</summary>
    public HeroLight Light => Place.LightAt(X, Place.AnchorX, Mirrored);

    public bool Equals(SceneStand other) => ReferenceEquals(Place, other.Place) && Mirrored == other.Mirrored
        && Spot == other.Spot && Used == other.Used && X == other.X && Z == other.Z && Alone == other.Alone && Name == other.Name;

    public override bool Equals(object obj) => obj is SceneStand other && Equals(other);

    public override int GetHashCode() =>
        ((Name?.GetHashCode() ?? 0) * 31 + X.GetHashCode()) * 31 + (Place?.GetHashCode() ?? 0) + (Used ? 1 : 0) + (Mirrored ? 2 : 0) + (Alone ? 4 : 0);
}

/// <summary>
/// Which objects stand in the place the party is in, and which it may come to see next. DD1 builds a hall with all that is
/// in it when the party enters, and so does this: nothing appears on the way.
/// </summary>
public static class SceneStands
{
    // On the screen, in points at the depth of the party's line: what blocks a hall right before the first hero, a curio a little
    // further on, clear of a broad one with a shield, a room's toward the middle of its free side. Nothing reaches further left than
    // the first hero's shoulder.
    private const float BeforeTheParty = 1040f, InTheRoom = 1180f, Shoulder = 905f, CurioFree = 965f, PointsPerUnit = 100f;

    /// <summary>Where a hall's curio stands while the party is in the middle of its square.</summary>
    public const float CurioAt = 1100f;

    // An altar of the past stands further off and further back: the old boss rises before it, and it is seen over him.
    private const float AltarAt = 1400f, AltarBehind = 1.5f;

    // The Old Road begins where the heir's coach broke down: behind the two who climbed out of it, on their left.
    private const string Coach = "old_road_coach";
    private const float CoachAt = -7.4f, CoachBehind = .9f;

    /// <summary>What stands in this place now.</summary>
    public static List<SceneStand> Here(ExpeditionState exp, SceneCast cast, ScenePropIndex props, Func<string, string> spriteOf)
    {
        var found = new List<SceneStand>();
        if (exp?.Map == null || cast == null || props == null) return found;
        if (exp.InRoom) AddRoom(found, exp, cast, props, spriteOf, exp.RoomId, unseen: false);
        else AddHall(found, exp, cast, props, spriteOf, exp.CorridorId, exp.HeadingRoomId, unseen: false);
        return found;
    }

    /// <summary>All that should be ready: what stands here, nearest first, what each of these things turns into, and what
    /// waits behind the next doors.</summary>
    public static List<SceneStand> Ahead(ExpeditionState exp, SceneCast cast, ScenePropIndex props, Func<string, string> spriteOf)
    {
        var found = Here(exp, cast, props, spriteOf);
        if (exp?.Map == null || cast == null || props == null) return found;
        if (!exp.InRoom) found = found.OrderBy(stand => Math.Abs(stand.Spot - exp.TileIndex)).ToList();
        int here = found.Count;
        if (exp.InRoom)
        {
            var room = exp.Map.Room(exp.RoomId);
            AddRoom(found, exp, cast, props, spriteOf, room.Id, unseen: true);
            foreach (int id in room.CorridorIds)
                AddHall(found, exp, cast, props, spriteOf, id, exp.Map.Corridor(id).Other(room.Id), unseen: false);
        }
        else
        {
            AddHall(found, exp, cast, props, spriteOf, exp.CorridorId, exp.HeadingRoomId, unseen: true);
            AddRoom(found, exp, cast, props, spriteOf, exp.HeadingRoomId, unseen: false);
            AddRoom(found, exp, cast, props, spriteOf, exp.Map.Corridor(exp.CorridorId).Other(exp.HeadingRoomId), unseen: false);
        }
        for (int i = 0; i < here; i++)
            if (!found[i].Used && found[i].Spot != SceneStand.Scenery) found.Add(found[i].As(used: true));
        return found.Distinct().ToList();
    }

    /// <summary>A number that changes when anything changes that <see cref="Here"/> shows.</summary>
    public static int Mark(ExpeditionState exp)
    {
        if (exp?.Map == null) return 0;
        if (exp.InRoom) return exp.RoomId * 4 + 1 + (Used(exp.Map.Room(exp.RoomId)) ? 2 : 0);
        int mark = exp.CorridorId * 31 + exp.HeadingRoomId;
        foreach (var tile in exp.Map.Corridor(exp.CorridorId).Tiles)
            mark = mark * 31 + ((int)tile.Content * 8 + (tile.Resolved ? 1 : 0) + (tile.Scouted ? 2 : 0) + (tile.Sprung ? 4 : 0));
        return mark * 4;
    }

    private static void AddRoom(List<SceneStand> into, ExpeditionState exp, SceneCast cast, ScenePropIndex props,
        Func<string, string> spriteOf, int id, bool unseen)
    {
        if (id < 0 || id >= exp.Map.Rooms.Count || unseen) return;
        var room = exp.Map.Room(id);
        var look = cast.Room(id);
        if (look.Place == null) return;
        if (exp.Quest?.MapName == PlotMap.Opening && id == exp.Map.EntranceRoomId && props.TryGet(Coach, out var coach)
            && Path.GetFileNameWithoutExtension(look.Place.File) == SceneCast.OldRoadStart)
            into.Add(new SceneStand(look.Place, look.Turned, SceneStand.Scenery, Coach, used: false, look.Place.Start + CoachAt, CoachBehind - coach.Near));
        if (room.CurioId == null || props.Curio(room.CurioId, spriteOf?.Invoke(room.CurioId)) is not { } name) return;
        bool altar = room.CurioId == Altar.CurioId;
        Add(into, props, look.Place, look.Turned, -1, name, Used(room), look.Place.Start, altar ? AltarAt : InTheRoom, altar ? AltarBehind : null);
    }

    // An altar of the past goes on standing there while the old boss does. It breaks when he falls.
    private static bool Used(Room room) => room.CurioId == Altar.CurioId ? room.Cleared : room.CurioTaken;

    private static void AddHall(List<SceneStand> into, ExpeditionState exp, SceneCast cast, ScenePropIndex props,
        Func<string, string> spriteOf, int id, int towards, bool unseen)
    {
        if (id < 0 || id >= exp.Map.Corridors.Count) return;
        var hall = exp.Map.Corridor(id);
        var look = cast.Hall(id);
        if (look.Place == null) return;
        bool reverse = towards != hall.RoomB;
        bool mirrored = (reverse && look.Place.IsHall) != look.Turned;
        for (int i = 0; i < hall.Tiles.Count; i++)
        {
            var tile = hall.Tiles[i];
            // A trap nobody has spotted is not to be seen, but it must be ready to spring.
            bool shown = tile.Content != HallContent.Trap || tile.Scouted || tile.Resolved;
            if (shown == unseen) continue;
            string name = tile.Content switch
            {
                HallContent.Curio => props.Curio(tile.ContentId, spriteOf?.Invoke(tile.ContentId)),
                HallContent.Obstacle => props.Obstacle(tile.ContentId, exp.Quest?.Dungeon, exp.Seed + id * 7 + i * 3),
                HallContent.Trap => props.Trap(tile.ContentId),
                _ => null,
            };
            if (name == null) continue;
            bool used = tile.Content == HallContent.Trap ? tile.Sprung || unseen : tile.Resolved;
            Add(into, props, look.Place, mirrored, i, name, used, look.Place.ViewX(i, hall.Tiles.Count, reverse, 0f),
                tile.Content == HallContent.Curio ? CurioAt : BeforeTheParty, free: tile.Content == HallContent.Curio ? CurioFree : Shoulder);
        }
    }

    private static void Add(List<SceneStand> into, ScenePropIndex props, ExpeditionViewPack.Scene place, bool mirrored, int spot,
        string name, bool used, float square, float point, float? behind = null, float free = Shoulder)
    {
        if (!props.TryGet(name, out var size)) return;
        point = Math.Max(point, free - size.Left * PointsPerUnit);
        // A curio stands behind the party's line, so that the heroes pass before it; what blocks the way stands across it.
        float z = size.Kind switch
        {
            ScenePropIndex.Kind.Hall => .3f - size.Near,
            ScenePropIndex.Kind.Room => (behind ?? .8f) - size.Near,
            _ => 0f,
        };
        into.Add(new SceneStand(place, mirrored, spot, name, used, square + (point - place.AnchorX) * place.Width / 1920f, z));
    }
}
