using System.Linq;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Ui;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// DD1's heroes who cannot keep their hands off a curio (<see cref="Crawl.Drawn"/>). The party stops, they say why, with what drives
/// them over their head, and then they do it. Nobody is asked.
/// </summary>
internal sealed partial class Driver
{
    private const float Speechless = 1.4f;   // what the banner stands for where neither game has words
    private const float Unheard = 10f;       // nobody speaks up for so long: they do it all the same
    private const float Unseen = 1f;         // a page that has not shown them at it by then never will

    private enum Yielding { Comes, Speaks, Reaches }

    private Urge _drawn;
    private Yielding _yielding;
    private float _yieldingFor;
    private Speech _excuse;

    /// <summary>A hero cannot resist the curio here. Everything else waits for them.</summary>
    internal bool Tempted => Phase == Phase.Crawling && Crawl?.Drawn != null;

    /// <summary>They have said it: the page shows them at it (<see cref="GiveIn"/>).</summary>
    internal Urge ReachesOut => Tempted && _yielding == Yielding.Reaches && _drawn == Crawl.Drawn && !UiRoot.ModalOpen ? _drawn : null;

    private void StepTemptation()
    {
        if (_drawn != Crawl.Drawn) { _drawn = Crawl.Drawn; Turn(Yielding.Comes); }
        if (_drawn == null || UiRoot.ModalOpen || !Crawl.MayGiveIn) return;
        if (!Standing.Contains(_drawn.HeroId)) { Crawl.HoldBack(); return; }
        _yieldingFor += Mathf.Min(Time.unscaledDeltaTime, .1f);
        switch (_yielding)
        {
            case Yielding.Comes when PartyStands && FadeAlpha <= 0f || _yieldingFor > RunOutPatience:
                Excuse();
                Turn(Yielding.Speaks);
                break;
            case Yielding.Speaks when _excuse == null ? _yieldingFor > Speechless : !Talk.Has(_excuse) || _yieldingFor > Unheard:
                Turn(Yielding.Reaches);
                break;
            case Yielding.Reaches when _yieldingFor > Unseen:
                GiveIn();
                break;
        }
    }

    private void Turn(Yielding to) => (_yielding, _yieldingFor) = (to, 0f);

    private void Excuse()
    {
        SelectedHeroId = _drawn.HeroId;
        string drive = _drawn.Affliction ? Dd1Stress.Name(_drawn.Id) : HamletUi.QuirkName(_drawn.Id);
        Dd1Audio.Play(_drawn.Affliction ? "/general/char/act_out_affliction" : "/general/char/act_out_quirk");
        _excuse = Talk.ActOut(_drawn.HeroId, _drawn.Occasion, drive, _drawn.Affliction);
        if (_excuse == null) Gui.Announce($"{S.Save.Estate.Hero(_drawn.HeroId)?.Name}: {drive}");
    }

    /// <summary>What came of it, or null.</summary>
    public CurioReport GiveIn()
    {
        if (Crawl?.Drawn is not { } urge) return null;
        var report = Crawl.GiveIn(out var overflow);
        Crawl.HoldBack();
        return Found(urge.HeroId, report, overflow);
    }
}
