using System; // woven
using System.Collections.Concurrent; // woven
using System.Collections.Generic; // woven
using System.Diagnostics; // woven
using System.IO; // woven
using System.Linq; // woven
using System.Reflection; // woven
using System.Security.Cryptography; // woven
using System.Threading.Tasks; // woven
using BepInEx.Configuration; // woven
using DarkestDungeon3.Core.Dungeon; // woven
using DarkestDungeon3.Core.Expedition; // woven
using DarkestDungeon3.Core.Presentation; // woven
using DarkestDungeon3.Runtime; // woven
using DarkestDungeon3.Ui; // woven
using UnityEngine; // woven
using UnityEngine.AddressableAssets; // woven
using UnityEngine.Rendering; // woven
using UnityEngine.ResourceManagement.AsyncOperations; // woven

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
            var frames = _frames;
            bool flag = (_partyFrames.AtCamp = camp);
            bool atCamp = (frames.AtCamp = flag);
            _atCamp = atCamp;
            _roused = PaintedCamps.Attacked(exp);
        }
    }

    private void LeaveCamp()
    {
        var frames = _frames;
        bool flag = (_partyFrames.AtCamp = false);
        bool atCamp = (frames.AtCamp = flag);
        _nightfall = (_roused = (_atCamp = atCamp));
        _next = null;
    }
}
