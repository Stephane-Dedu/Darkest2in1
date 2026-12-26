using System; // woven
using System.Collections.Generic; // woven
using System.Linq; // woven
using System.Threading.Tasks; // woven
using DarkestDungeon3.Core.Expedition; // woven

namespace DarkestDungeon3.Core.Dungeon;

public sealed class SceneShelf<T> where T : class
{
    private readonly Func<ExpeditionViewPack.Scene, Task<T>> _read;
    private readonly Func<T, bool> _work;
    private readonly Func<T, long> _size;
    private readonly Action<T> _drop;
    private readonly Dictionary<ExpeditionViewPack.Scene, T> _kept = new();
    private readonly HashSet<ExpeditionViewPack.Scene> _failed = new();
    private readonly Dictionary<ExpeditionViewPack.Scene, long> _sizes = new();
    private IReadOnlyList<ExpeditionViewPack.Scene> _wanted = Array.Empty<ExpeditionViewPack.Scene>();
    private ExpeditionViewPack.Scene _busy;
    private Task<T> _reading;
    private T _making;

    private IEnumerable<ExpeditionViewPack.Scene> Fitting()
    {
        long most = _sizes.Count == 0 ? 0 : _sizes.Values.Max();
        long used = 0L;
        for (int i = 0; i < _wanted.Count; i++)
        {
            used += _sizes.TryGetValue(_wanted[i], out var size) ? size : most;
            if (i > 1 && used > Room) break;
            yield return _wanted[i];
        }
    }

    public SceneShelf(Func<ExpeditionViewPack.Scene, Task<T>> read, Func<T, bool> work, Func<T, long> size, Action<T> drop)
    {
        _read = read;
        _work = work;
        _size = size;
        _drop = drop;
    }

    public long Room { get; set; } = long.MaxValue;

    public T Get(ExpeditionViewPack.Scene scene) =>
        scene == null || !_kept.TryGetValue(scene, out var ready) ? null : ready;

    public bool Failed(ExpeditionViewPack.Scene scene) => scene != null && _failed.Contains(scene);
    public bool Stocked { get; private set; }
    public void Want(IReadOnlyList<ExpeditionViewPack.Scene> scenes) => _wanted = scenes;

    public bool Tick()
    {
        Stocked = false;
        if (_making != null)
        {
            var scene = _busy;
            bool done;
            try { done = _work(_making); }
            catch { GiveUp(scene); throw; }
            if (!done) return true;
            _kept[scene] = _making;
            _busy = null;
            _making = null;
            Trim();
            return true;
        }
        if (_reading != null)
        {
            if (!_reading.IsCompleted) return false;
            var read = _reading;
            _reading = null;
            _making = read.Status == TaskStatus.RanToCompletion ? read.Result : null;
            if (_making == null)
            {
                _ = read.Exception;
                GiveUp(_busy);
                return true;
            }
            _sizes[_busy] = _size(_making);
            return true;
        }
        _busy = Fitting().FirstOrDefault(scene2 => !_kept.ContainsKey(scene2) && !_failed.Contains(scene2));
        if (_busy == null)
        {
            Stocked = true;
            return false;
        }
        _reading = _read(_busy);
        return true;
    }

    private void GiveUp(ExpeditionViewPack.Scene scene)
    {
        if (_making != null) _drop(_making);
        _making = null;
        _busy = null;
        if (scene != null) _failed.Add(scene);
    }

    private void Trim()
    {
        long used = _kept.Keys.Sum(key => _sizes[key]);
        if (used <= Room) return;
        var fitting = new HashSet<ExpeditionViewPack.Scene>(Fitting());
        foreach (var scene in _kept.Keys.Where(item => !fitting.Contains(item)).OrderByDescending(Rank).ToList())
        {
            if (used <= Room) break;
            used -= _sizes[scene];
            _drop(_kept[scene]);
            _kept.Remove(scene);
        }
        int Rank(ExpeditionViewPack.Scene scene2)
        {
            for (int i = 0; i < _wanted.Count; i++) if (_wanted[i] == scene2) return i;
            return int.MaxValue;
        }
    }

    public void Clear()
    {
        _reading?.ContinueWith(read => 
        {
            if (read.Status == TaskStatus.RanToCompletion && read.Result != null) _drop(read.Result);
            else _ = read.Exception;
        }, TaskScheduler.Default);
        _reading = null;
        if (_making != null) _drop(_making);
        _making = null;
        _busy = null;
        foreach (var ready in _kept.Values) _drop(ready);
        _kept.Clear();
        _failed.Clear();
        _sizes.Clear();
        _wanted = Array.Empty<ExpeditionViewPack.Scene>();
        Stocked = false;
    }
}

public static class ScenePlan
{
    public static List<ExpeditionViewPack.Scene> Around(ExpeditionViewPack pack, ExpeditionState exp, bool atCamp)
    {
        var found = new List<ExpeditionViewPack.Scene>();
        if (pack == null || exp?.Map == null) return found;
        if (atCamp) Add(pack.Camp);
        var rooms = new Queue<int>();
        var seen = new HashSet<int>();
        if (!exp.InRoom) Walk(exp.CorridorId, exp.HeadingRoomId);
        else
        {
            Add(pack.Room(exp.Seed, exp.Map.Room(exp.RoomId)));
            if (exp.Map.Room(exp.RoomId).IsSecret) Walk(exp.SecretReturnCorridorId, exp.SecretReturnHeadingRoomId);
            else See(exp.RoomId);
        }
        while (rooms.Count > 0)
        {
            var room = exp.Map.Room(rooms.Dequeue());
            Add(pack.Room(exp.Seed, room));
            foreach (var id in room.CorridorIds.OrderBy(num => num == exp.CameFromCorridorId))
            {
                Add(pack.Hall(exp.Seed, id));
                See(exp.Map.Corridor(id).Other(room.Id));
            }
        }
        Add(pack.Camp);
        return found;
        void Add(ExpeditionViewPack.Scene scene)
        {
            if (scene != null && !found.Contains(scene)) found.Add(scene);
        }
        void See(int num)
        {
            if (num >= 0 && seen.Add(num)) rooms.Enqueue(num);
        }
        void Walk(int num, int towards)
        {
            if (num < 0 || num >= exp.Map.Corridors.Count) return;
            Add(pack.Hall(exp.Seed, num));
            See(towards);
            See(exp.Map.Corridor(num).Other(towards));
            foreach (var end in rooms) Add(pack.Room(exp.Seed, exp.Map.Room(end)));
        }
    }
}
