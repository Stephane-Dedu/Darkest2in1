using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;

namespace DarkestDungeon3.Dd2;

internal sealed partial class ExpeditionViewStage
{
    private bool _roused;

    internal bool ShowsCamp(ExpeditionState exp) =>
        _atCamp && _choice != null && _choice == _catalog?.Camp && exp?.Quest?.Dungeon == _region;

    internal bool LightsCamp(ExpeditionState exp) => ShowsCamp(exp) && _geometry != null && _choice.HasLight;

    internal bool PaintsCamp(ExpeditionState exp)
    {
        if (_catalog?.Camp != null && exp?.Quest?.Dungeon == _region)
        {
            if (_atCamp) return !_plateFailed;
            return true;
        }
        return false;
    }

    internal bool CampChanging => _nightfall;

    internal static bool Seated(ExpeditionState exp)
    {
        ExpeditionViewStage view = Instance;
        if (view?._catalog?.Camp != null && !(exp?.Quest?.Dungeon != view._region))
        {
            if (view._atCamp) return !view._roused;
            return false;
        }
        return exp?.Camp != null;
    }

    internal void Rouse()
    {
        _roused = true;
        Shade = 1f;
    }

    private ExpeditionViewPack.Scene SceneHere(Driver driver, ExpeditionState exp) =>
        _catalog?.Here(exp.Seed, exp.InRoom ? driver.Crawl.CurrentRoom : null, exp.InRoom ? null
            : driver.Crawl.CurrentCorridor, _atCamp);

    private void TickCamp(Driver driver, ExpeditionState exp)
    {
        bool camp = _catalog?.Camp != null && PaintedCamps.Holds(exp);
        if (camp == _atCamp) _nightfall = false;
        else if (driver.Phase == Phase.Crawling && _geometry != null && Shade < 1f && TextureFor(exp) != null)
        {
            if (!_nightfall)
            {
                _nightfall = true;
                _next = _catalog.Here(exp.Seed, exp.InRoom ? driver.Crawl.CurrentRoom : null, exp.InRoom ? null
                    : driver.Crawl.CurrentCorridor, camp);
            }
        }
        else
        {
            _nightfall = false;
            _atCamp = _frames.AtCamp = _partyFrames.AtCamp = camp;
            _roused = PaintedCamps.Attacked(exp);
        }
    }

    private void LeaveCamp()
    {
        _nightfall = _roused = _atCamp = _frames.AtCamp = _partyFrames.AtCamp = false;
        _next = null;
    }
}
