using System;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// The camera goes in on a hero who opens a curio, clears the way or works at a trap, and on whomever a trap catches, as in
/// DD1. The hero steps up to the thing and the others make room. What the player asked for is done once the camera is
/// there; a curio's scroll opens when it is back.
/// </summary>
internal sealed partial class CrawlUi
{
    private const float BackAway = .45f;       // the others stand this far behind, so that nobody walks through them
    private const float HallThing = SceneStands.CurioAt, RoomThing = 1180f, WorkNight = .5f, Straightens = .16f;
    private const float ByHand = .4f, WithATool = .25f, AtATrap = .35f;     // seconds of work
    private HandsOn _work;
    private HandsOn.Shot _place;
    private ExpeditionState _workFor;
    private Func<HandsOn.Outcome> _deed;
    private string _worker;
    private uint _workerBody;
    private int _workSpot;
    private bool _walkedIn, _workShown, _workRests;

    /// <summary>A hero goes to what stands here and does this to it. Where the camera cannot show it, it is only done.</summary>
    /// <param name="labour">How long it takes them.</param>
    private void LayHandsOn(string hero, Func<HandsOn.Outcome> deed, float labour = 0f)
    {
        if (_work != null) return;
        if (!CanShowWork(D.Expedition, hero)) deed();
        else BeginWork(D.Expedition, hero, deed, labour);
    }

    public void Investigate(string hero, string item) => LayHandsOn(hero, () => How(D.Investigate(hero, item)));

    private static HandsOn.Outcome How(CurioReport report) => report?.Category(S.Catalog.IsPositive) switch
    {
        0 => HandsOn.Outcome.Badly,
        2 => HandsOn.Outcome.Well,
        _ => HandsOn.Outcome.Idle,
    };

    public void ClearTheWay(bool byHand) => LayHandsOn(D.SelectedHeroId, () =>
    {
        D.ClearObstacle(byHand);
        ExpeditionViewStage.Instance?.Collapse(D.Expedition.TileIndex);
        return HandsOn.Outcome.Idle;
    }, byHand ? ByHand : WithATool);

    public void Disarm() => LayHandsOn(D.SelectedHeroId, () => D.DisarmTrap() ? HandsOn.Outcome.Well : HandsOn.Outcome.Sprung,
        AtATrap);

    private static bool CanShowWork(ExpeditionState exp, string hero)
    {
        var view = HallThings.PreviewCurio == null ? ExpeditionViewStage.Instance : null;
        return view != null && exp is { Camp: null } && !view.IsCrossing(exp) && view.Shade <= 0f && D.FadeAlpha <= 0f
            && view.PartyTextureFor(exp) != null && Rank(hero) >= 0 && HeroStage.Instance.HasHeroModel(D.Party.Guid(hero));
    }

    /// <summary>The road's page while the camera is with a hero at work. False: the page is the player's.</summary>
    private bool DrawWork(Crawl crawl, ExpeditionState exp)
    {
        bool repaint = Event.current.type == EventType.Repaint;
        if (_work != null && _workFor != exp) EndWork();   // the expedition was left meanwhile
        if (_work == null && repaint && D.ReachesOut is { } urge) LayHandsOn(urge.HeroId, () => How(D.GiveIn()));
        if (_work == null)
        {
            if (!repaint || D.Caught is not { } caught) return false;
            D.Caught = null;
            if (!CanShowWork(exp, caught)) return false;
            BeginWork(exp, caught, deed: null, labour: 0f);
        }
        UiRoot.ModalOpen = true;
        HurryCloseUp();
        if (!repaint) return true;
        var view = ExpeditionViewStage.Instance;
        if (view?.ClosePicture is not { } party || !StepWork(exp, view))
        {
            EndWork();
            if (D.Phase != Phase.Crawling || D.Crawl == null) return true;
            _pageBusy = true;   // a scroll that waits for its hero comes before anything else that wants the camera
            return false;
        }
        DrawShot(crawl, exp, view, party);
        if (_work.Page(_closeTime) <= 0f)
            WithScene(HeroPictureRect(view.NearShown), () => _numbers.Draw(exp, partyInScene: true, Enlarged(view.NearShown)));
        return true;
    }

    /// <summary>How much larger than on the road the scene's own picture shows the heroes while the camera is near.</summary>
    private float Enlarged(float near) => _work == null ? 1f : Mathf.Lerp(1f, _work.Size(_closeTime) * 1920f / 2880f, near);

    private void BeginWork(ExpeditionState exp, string hero, Func<HandsOn.Outcome> deed, float labour)
    {
        _workFor = exp;
        _worker = hero;
        _workerBody = D.Party.Guid(hero);
        _workSpot = exp.InRoom ? -1 : exp.TileIndex;
        _deed = deed;
        _walkedIn = deed == null;
        _place = WorkPlace(exp);
        _work = new HandsOn(_place.Size, labour);
        _workShown = _workRests = false;
        _closeTime = 0f;
        _closeFrame = Time.frameCount;
        if (_walkedIn) Strike();
        else HeroStage.Instance.Act(_workerBody, "move_forward");   // a stride toward the thing, and there they lean
    }

    /// <summary>A trap goes off under the hero's hands or feet.</summary>
    private void Strike()
    {
        _work.Turns(HandsOn.Outcome.Sprung, _closeTime);
        _workShown = true;
        HeroStage.Instance?.Act(_workerBody, "impact_small");
    }

    /// <summary>The hero shows what came of it: hurt, or glad.</summary>
    private void ShowWork()
    {
        bool hurt = _work.Result == HandsOn.Outcome.Badly;
        if (_workShown || _work.Result == HandsOn.Outcome.Idle || _closeTime < (hurt ? _work.Tells : _work.Cheers)) return;
        _workShown = true;
        if (hurt) HeroStage.Instance?.Act(_workerBody, "impact_small");
        else HeroStage.Instance?.Act(_workerBody, "actout_caster", Straightens);
    }

    /// <summary>Where hero and thing stand. The place may still glide to a halt under a party that walked into a trap.</summary>
    private HandsOn.Shot WorkPlace(ExpeditionState exp)
    {
        var (x, left, right, high) = ExpeditionViewStage.Instance?.ThingAt(_workSpot) ?? (exp.InRoom ? RoomThing : HallThing, -.6f, .6f, 1.2f);
        return _walkedIn ? HandsOn.Caught(x) : HandsOn.Beside(x, left, right, high);
    }

    /// <summary>One frame further. False: it is over.</summary>
    private bool StepWork(ExpeditionState exp, ExpeditionViewStage view)
    {
        TickCloseTime();
        if (_deed is { } deed && _closeTime >= _work.Opens)
        {
            _deed = null;
            var result = deed();
            if (D.Phase != Phase.Crawling || D.Crawl == null || D.FightComing || D.Crawl.FightWaiting) return false;
            if (result == HandsOn.Outcome.Sprung) Strike();
            else _work.Turns(result, _closeTime);
        }
        float t = _closeTime;
        if (t >= _work.Ends || Rank(_worker) < 0) return false;
        if (_walkedIn) _place = WorkPlace(exp);
        ShowWork();
        if (t >= _work.Tells) _numbers.Watch(exp);
        else _numbers.Hold(exp);   // what changed is told in its time
        if (!_workRests && t >= _work.Leaves)
        {
            _workRests = true;
            HeroStage.Instance?.Rest(_workerBody);
        }
        float near = _work.Near(t);
        StandAround(near, _work.Closer(t));
        view.CloseOn(new CloseView
        {
            Hero = _workerBody, X = _place.Middle, Lower = HandsOn.Lower, Near = near, Size = _work.Size(t), Dark = _work.Dark(t), Coloured = 1f,
            Lit = _work.Lit(t), Swell = _work.Swell(t), Spot = _workSpot,
        });
        return true;
    }

    /// <summary>The hero beside the thing, the others behind.</summary>
    private void StandAround(float near, float closer)
    {
        var stage = HeroStage.Instance;
        if (stage == null) return;
        int behind = 0;
        for (int rank = 0; rank < D.Standing.Count && rank < 4; rank++)
        {
            float own = HeroFormation.X(rank, camping: false);
            bool works = D.Standing[rank] == _worker;
            float x = works ? _place.At(closer) : _place.Behind(own, behind++);
            stage.Direct(D.Party.Guid(D.Standing[rank]), (x - own) * near, works ? 0f : BackAway * near);
        }
    }

    private void EndWork()
    {
        HeroStage.Instance?.AtEase();
        if (!_workRests) HeroStage.Instance?.Rest(_workerBody);
        ExpeditionViewStage.Instance?.CloseOn(new CloseView { Hero = _workerBody, Size = 1f, Coloured = 1f, Lit = 1f, Spot = _workSpot });
        _work = null;
        _deed = null;
        _workFor = null;
    }
}
