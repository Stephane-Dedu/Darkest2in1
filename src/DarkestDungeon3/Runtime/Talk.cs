using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.Actor;
using Assets.Code.Combat;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Ui;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// What the heroes say on an expedition: on the road, round the fire and in DD2's fights, in DD1's balloons
/// (Ui/RoadTalk.cs). When they speak up and how often is DD1's (<see cref="HeroTalk"/>), the words are both games'
/// (<see cref="Core.Dd1.HeroLines"/>).
/// </summary>
internal static class Talk
{
    private const int Remembered = 8;
    private const float IdleApart = 20f;          // seconds between two things said for no reason
    private const float LongestHold = 10f;
    private static readonly TalkTurns Turns = new();
    private static readonly Rng Dice = new(Environment.TickCount);
    private static readonly List<string> Said = new();

    /// <summary>Who speaks, or null.</summary>
    internal static Speech Now => Turns.Now;
    internal static int Letters => Turns.Letters;
    internal static float Shown => Turns.Shown;
    internal static bool Silent => Turns.Silent;

    internal static bool Chance(float chance) => Dice.Chance(chance);

    // ---- who says what ----

    /// <summary>A hero has something to say. False: neither game has words for it.</summary>
    /// <param name="occasion">DD1's name of it (<see cref="Core.Dd1.HeroLines.Pick"/>).</param>
    /// <param name="byTrait">It depends on what their resolve made of them.</param>
    /// <param name="deed">What they do meanwhile, for the player who gave another order.</param>
    /// <param name="act">A fight waits until it has been said.</param>
    internal static bool Say(string hero, string occasion, bool byTrait = false, string deed = null, bool act = false, float patience = 4f,
        Action then = null)
    {
        var session = Session.Current;
        var record = session?.Save?.Estate?.Hero(hero);
        if (record == null || session.Lines == null || Driver.Instance?.Party == null) return false;
        var actor = Dd2Api.Actor(Driver.Instance.Party.Guid(hero));
        string trait = Dd1Stress.Trait(actor);
        // DD1 calls the Flagellant's own affliction by another name in his lines.
        string line = NewLine(record.ClassId, occasion, byTrait ? trait == "toxic" ? "berserk" : trait : null);
        if (line == null) return false;
        Turns.Ask(new Speech
        {
            Hero = hero, Occasion = occasion, Line = line, Act = act, Patience = patience, Said = then,
            Deed = deed != null && trait != null ? Dd1Stress.Name(trait) + ": " + deed : deed,
            Mood = trait == null ? SpeechMood.Plain : Dd1Stress.Afflicted(actor) ? SpeechMood.Afflicted : SpeechMood.Heroic,
        });
        return true;
    }

    /// <summary>A hero does what nobody has asked them to, and says why: before anybody else, and with what drives them over the words.
    /// Null: neither game has words for it.</summary>
    internal static Speech ActOut(string hero, string occasion, string drive, bool afflicted)
    {
        string line = Session.Current?.Save?.Estate?.Hero(hero) is { } record && Session.Current.Lines != null ? NewLine(record.ClassId, occasion, null) : null;
        if (line == null) return null;
        var speech = new Speech
        {
            Hero = hero, Occasion = occasion, Line = line, Deed = drive, Act = true, Patience = float.MaxValue,
            Mood = afflicted ? SpeechMood.Afflicted : SpeechMood.Plain,
        };
        Turns.Hurry();
        Turns.Ask(speech);
        return speech;
    }

    internal static bool Has(Speech speech) => Turns.Has(speech);

    /// <summary>A line that was not heard a moment ago, if there is one.</summary>
    private static string NewLine(string heroClass, string occasion, string trait)
    {
        string line = null;
        for (int i = 0; i < 5; i++)
        {
            line = Session.Current.Lines.Pick(heroClass, occasion, trait, Dice);
            if (line == null || !Said.Contains(line)) break;
        }
        if (line == null) return null;
        Said.Remove(line);
        Said.Add(line);
        if (Said.Count > Remembered) Said.RemoveAt(0);
        return line;
    }

    /// <summary>Any of the party, except this one.</summary>
    internal static bool Someone(string occasion, float chance = 1f, string but = null, float patience = 4f)
    {
        var others = Driver.Instance?.Standing.Where(h => h != but).ToList();
        return others is { Count: > 0 } && Dice.Chance(chance) && Say(Dice.Pick(others), occasion, patience: patience);
    }

    /// <summary>One time in four it is a friend who speaks up for them, as in DD1.</summary>
    internal static void SelfOrFriend(string hero, string occasion)
    {
        if (Dice.Chance(HeroTalk.Remark) && Someone(occasion + "_ally", but: hero)) return;
        Say(hero, occasion);
    }

    private static float _idleAt = -IdleApart;

    /// <summary>Something said on the way, for no other reason: rarely, and never twice in a short time.</summary>
    internal static void OnTheWay(string occasion, float chance)
    {
        if (Time.unscaledTime - _idleAt < IdleApart || !Turns.Silent || !Someone(occasion, chance, patience: 1.5f)) return;
        _idleAt = Time.unscaledTime;
    }

    // ---- what befalls them ----

    private sealed class Condition
    {
        internal float Life, Stress;
        internal bool AtDeathsDoor;
    }

    private static readonly Dictionary<string, Condition> Known = new();
    private static ExpeditionState _of;
    private static float _light;

    /// <summary>Every frame. Whoever fares worse than a moment ago may say so.</summary>
    internal static void Tick(Driver driver)
    {
        bool away = driver.Phase is Phase.Crawling or Phase.Fighting && driver.Crawl != null && driver.Party != null;
        var exp = away ? driver.Expedition : null;
        if (exp != _of)
        {
            Clear();
            _of = exp;
            _light = exp?.Light ?? 0f;
        }
        if (exp == null) return;
        if (!driver.Arriving) Watch(driver, exp);
        // In a fight the word is given when DD2 has shown its last step (TalkInFight).
        bool free = driver.Phase == Phase.Crawling && !driver.Arriving && RoadTalk.MayTalk(driver, exp);
        if (Turns.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f), free)) Begins();
        if (Turns.Now is { } speech)
        {
            if (Dd2Api.IsDead(driver.Party.Guid(speech.Hero))) Turns.Hurry();
            else if (Turns.Letters < speech.Line.Length) Dd1Audio.Letter();
        }
    }

    private static void Begins()
    {
        Dd1Audio.Play("/ui/shared/text_popup");
        Plugin.Log.LogInfo($"[talk] {Turns.Now.Hero}, {Turns.Now.Occasion}: {Turns.Now.Line}");
    }

    /// <summary>The party sees the place. Whoever it is far above says so.</summary>
    internal static void Arrive(Driver driver)
    {
        foreach (string hero in driver.Expedition.Party)
            if (Dd1Stress.CriesOut(Dd2Api.Actor(driver.Party.Guid(hero)))) Say(hero, "quest_too_hard", patience: 20f);
    }

    private static void Watch(Driver driver, ExpeditionState exp)
    {
        if (HeroTalk.OfTheDark(_light, exp.Light) is { } dark) Someone(dark, HeroTalk.Remark);
        _light = exp.Light;
        foreach (string hero in exp.Party)
        {
            uint guid = driver.Party.Guid(hero);
            var actor = Dd2Api.Actor(guid);
            if (actor == null || Dd2Api.IsDead(guid)) { Known.Remove(hero); continue; }
            float life = Dd2Api.HpFraction(actor), stress = ResolveStress.Dd1(actor.Stress);
            bool door = actor.GetIsStatusActive(ActorStatusType.DEATHS_DOOR);
            if (!Known.TryGetValue(hero, out var known)) Known[hero] = known = new Condition { Life = life, Stress = stress, AtDeathsDoor = door };
            if (door && !known.AtDeathsDoor) SelfOrFriend(hero, "bark_deathsdoor");
            else if (!door && HeroTalk.BadlyWounded(known.Life, life) && Dice.Chance(HeroTalk.Remark)) SelfOrFriend(hero, "bark_bigwound");
            else if (HeroTalk.StressMounts(known.Stress, stress) && Dd1Stress.Trait(actor) == null && Dice.Chance(HeroTalk.Remark)) Say(hero, "bark_increasingstress");
            (known.Life, known.Stress, known.AtDeathsDoor) = (life, stress, door);
        }
    }

    // ---- in a fight ----

    private static float _heldSince = -1f;

    /// <summary>DD2 has shown the last step of a battle and wants to go on. The heroes may speak now; true while it must wait
    /// for one of them.</summary>
    internal static bool Holds(BattleState state)
    {
        if (!Dd2Combat.InFight || state?.m_IsValidForBarkTriggersProcess != true || Turns.Silent) { _heldSince = -1f; return false; }
        if (ResolveMoments.Next == null && Turns.Tick(0f, free: true)) Begins();
        // Who is to choose a skill is not kept waiting.
        if (state == BattleState.IN_TURN_SELECT || !Turns.Holds) { _heldSince = -1f; return false; }
        if (_heldSince < 0f) _heldSince = Time.unscaledTime;
        if (Time.unscaledTime - _heldSince < LongestHold) return true;
        Clear();
        return false;
    }

    /// <summary>The camera goes in for a blow: no balloon hangs over it.</summary>
    internal static void Hush() => Turns.Hurry();

    /// <summary>The player has read it.</summary>
    internal static void Hurry() => Turns.Hurry();

    internal static void Clear()
    {
        Turns.Clear();
        Known.Clear();
        _heldSince = -1f;
    }
}
