using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;

namespace DarkestDungeon3.Runtime;

internal sealed partial class Driver
{
    private bool _turningIn;
    private int _wentOn;

    /// <summary>The respite is over, the party talks round the fire before it sleeps.</summary>
    public bool TurningIn => _turningIn && Expedition?.Camp != null;

    /// <summary>DD1's camp ends with what the party has to say; then the night falls (<see cref="BreakCamp"/>).</summary>
    public void Rest()
    {
        if (TurningIn || !Crawl.CanContinueCamp) return;
        var party = new List<HeroTalk.Camper>();
        foreach (string hero in Standing)
        {
            var actor = Dd2Api.Actor(Party.Guid(hero));
            party.Add(new HeroTalk.Camper
            {
                Hero = hero, Life = Dd2Api.HpFraction(actor), Stress = ResolveStress.Dd1(actor.Stress),
                Affliction = Dd1Stress.Afflicted(actor) ? Dd1Stress.Trait(actor) : null,
            });
        }
        foreach (var remark in Crawl.TalkRoundTheFire(party))
            if (!Talk.Say(remark.Hero, remark.Occasion, byTrait: remark.Trait != null, patience: float.MaxValue, then: () => Crawl?.Hear(remark.Effect)))
                Crawl.Hear(remark.Effect);
        _turningIn = true;
    }

    /// <summary>What the way itself makes the heroes say, and the end of their talk at the fire.</summary>
    private void TalkOnTheWay()
    {
        if (_turningIn && (Expedition.Camp == null || Talk.Silent && Crawl.CanContinueCamp))
        {
            _turningIn = false;
            BreakCamp();
            if (Phase != Phase.Crawling || Crawl == null) return;
        }
        int way = Expedition.InRoom ? 0 : _walkVelocity > .01f ? 1 : _walkVelocity < -.01f ? -1 : 0;
        if (way == _wentOn) return;
        if (way > 0) Talk.OnTheWay("bark_startmoving", HeroTalk.OnTheWay);
        else if (way < 0) Talk.OnTheWay("bark_backingup", HeroTalk.Remark);
        else if (_wentOn > 0 && !Expedition.InRoom && Crawl.CanNavigate && !Crawl.IsBlocked && !FightComing) Talk.OnTheWay("bark_stopmoving", HeroTalk.OnTheWay);
        _wentOn = way;
    }

    /// <summary>A trap has caught a hero, a curio was opened: an afflicted friend may have something to say about it.</summary>
    private bool FriendsComment(string hero, string reaction, float patience) =>
        Party != null && Dd2Api.Actor(Party.Guid(hero ?? "")) is { } about && Dd1Stress.Others(about, reaction, patience);
}
