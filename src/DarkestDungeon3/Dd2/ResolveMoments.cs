using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Dd2;

/// <summary>
/// Heroes whose resolve was tested and whom nobody has seen yet. The camera goes in on them as soon as the page is free
/// (Ui/CrawlUi.CloseUp.cs), in a fight as soon as DD2 pauses for it (<see cref="ResolveStage"/>). What the test did to
/// them holds from the first moment.
/// </summary>
internal static class ResolveMoments
{
    internal sealed class Moment
    {
        internal uint Actor;
        internal HeroRecord Hero;
        internal string Trait, Line;
        internal bool Virtue;
        internal string Words => Dd1Stress.Name(Trait);
    }

    private static readonly List<Moment> Waiting = new();

    internal static void Add(ActorInstance actor, HeroRecord hero, string trait, bool virtue)
    {
        Waiting.RemoveAll(m => m.Actor == actor.ActorGuid);
        // DD1 calls the Flagellant's own affliction by another name in his lines.
        string said = Session.Current?.Lines?.Pick(hero.ClassId, virtue ? "virtued" : "afflicted", trait == "toxic" ? "berserk" : trait,
            new Rng(Time.frameCount * 31 + (int)actor.ActorGuid));
        Waiting.Add(new Moment { Actor = actor.ActorGuid, Hero = hero, Trait = trait, Virtue = virtue, Line = said });
    }

    /// <summary>The first who still lives with what the test made of them.</summary>
    internal static Moment Next
    {
        get
        {
            while (Waiting.Count > 0)
            {
                var first = Waiting[0];
                var actor = Dd2Api.Actor(first.Actor);
                if (actor != null && !Dd2Api.IsDead(first.Actor) && Dd1Stress.Trait(actor) == first.Trait) return first;
                Waiting.RemoveAt(0);
            }
            return null;
        }
    }

    internal static Moment Of(uint actor) => Waiting.FirstOrDefault(m => m.Actor == actor);

    /// <summary>The verdict falls: DD1's sound, and a line in the expedition's log.</summary>
    internal static void Fall(Moment moment)
    {
        Driver.Instance?.Say(moment.Hero.Name + ": " + moment.Words);
        Dd1Audio.Play(moment.Virtue ? "/general/char/resolve_virtue" : "/general/char/resolve_afflict");
    }

    /// <summary>It has been shown. DD1 lets its narrator speak again now.</summary>
    internal static void Seen(Moment moment)
    {
        if (!Waiting.Remove(moment)) return;
        if (moment.Trait != "toxic") Ancestor.On(moment.Virtue ? "virtue" : "afflicted", moment.Trait);
    }

    /// <summary>No page could show it: it is only said.</summary>
    internal static void OnlySay(Moment moment)
    {
        Ui.Gui.Announce(moment.Hero.Name + ": " + moment.Words, 3.5f);
        Fall(moment);
        Seen(moment);
    }

    internal static void Clear()
    {
        Waiting.Clear();
        ResolveStage.Reset();
    }
}
