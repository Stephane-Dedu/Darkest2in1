using System;
using System.Threading.Tasks;

namespace DarkestDungeon3.Core.Dungeon;

/// <summary>Keeps one background read active and only publishes the latest scene requested by the view.</summary>
public sealed class ExpeditionSceneRead<T> where T : class
{
    private readonly Func<ExpeditionViewPack.Scene, Task<T>> _read;
    private ExpeditionViewPack.Scene _wanted, _reading;
    private Task<T> _pending;

    public ExpeditionSceneRead(Func<ExpeditionViewPack.Scene, Task<T>> read) => _read = read;

    public void Request(ExpeditionViewPack.Scene scene) => _wanted = scene;

    public bool TryTake(out T content)
    {
        content = null;
        if (_pending != null)
        {
            if (!_pending.IsCompleted) return false;
            var finished = _pending;
            var scene = _reading;
            _pending = null;
            _reading = null;
            if (ReferenceEquals(scene, _wanted))
            {
                _wanted = null;
                content = finished.GetAwaiter().GetResult();
                return true;
            }
            // A superseded read can finish without being uploaded, including after the catalog is reset.
            _ = finished.Exception;
        }
        if (_wanted != null)
        {
            _reading = _wanted;
            _pending = _read(_reading);
        }
        return false;
    }
}
