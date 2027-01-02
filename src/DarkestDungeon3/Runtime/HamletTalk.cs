using System;
using System.Collections.Generic;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Presentation;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// What the heroes of the Hamlet say beside their list, and the recruits on the stagecoach's page (<see cref="RosterTalk"/>).
/// </summary>
internal static class HamletTalk
{
    private static readonly TalkTurns Turns = new();
    private static readonly Rng Dice = new(Environment.TickCount);
    private static readonly HashSet<string> Heard = new();
    private static float _next, _last = -10f;
    private static bool _coach;
    private static int _week = -1;

    /// <summary>Who speaks, or null.</summary>
    internal static Speech Now => Turns.Now;
    internal static int Letters => Turns.Letters;
    internal static float Shown => Turns.Shown;

    /// <summary>A hero answers what the player has just told them. Whoever speaks is cut short.</summary>
    internal static void Answer(HeroRecord hero, string occasion)
    {
        if (Session.Current?.Lines?.Pick(hero.ClassId, occasion, null, Dice) is not { } line) return;
        Turns.Clear();
        Say(hero, occasion, line);
    }

    /// <summary>Once for every picture of the Hamlet.</summary>
    /// <param name="speakers">The heroes on the page: the list's, or on the stagecoach's page its recruits.</param>
    /// <param name="free">Nothing covers them and nobody else is heard.</param>
    /// <param name="idle">They speak of themselves too, without being asked.</param>
    internal static void Tick(IReadOnlyList<HeroRecord> speakers, int week, bool coach, bool free, bool idle = true)
    {
        float now = Time.unscaledTime;
        if (now - _last > 1f || coach != _coach || week != _week)       // the page is new
        {
            Turns.Clear();
            Heard.Clear();
            _next = now + (coach ? RosterTalk.Recruit : Between(RosterTalk.FirstAfter, RosterTalk.FirstBy));
            (_coach, _week) = (coach, week);
        }
        _last = now;
        if (now >= _next && free && idle && Turns.Silent) Ask(speakers, now);
        if (Turns.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f), free)) Dd1Audio.Play("/ui/shared/text_popup");
        if (Turns.Now is not { } speech) return;
        if (!free) Turns.Hurry();
        else if (Turns.Letters < speech.Line.Length) Dd1Audio.Letter();
    }

    private static void Ask(IReadOnlyList<HeroRecord> speakers, float now)
    {
        _next = now + (_coach ? RosterTalk.NextRecruit : Between(RosterTalk.NextAfter, RosterTalk.NextBy));
        var lines = Session.Current?.Lines;
        if (lines == null) return;
        if (_coach)
        {
            foreach (var recruit in speakers)
            {
                if (!Heard.Add(recruit.Id)) continue;
                Say(recruit, RosterTalk.OfTheRecruit, lines.Pick(recruit.ClassId, RosterTalk.OfTheRecruit, null, Dice));
                return;
            }
            return;
        }
        foreach (var (hero, occasion) in RosterTalk.Next(speakers, Dice))
            if (lines.Pick(hero.ClassId, occasion, null, Dice) is { } line)
            {
                Say(hero, occasion, line);
                return;
            }
    }

    private static void Say(HeroRecord hero, string occasion, string line)
    {
        if (line == null) return;
        bool broken = hero.Resolve?.TraitId != null;
        Turns.Ask(new Speech
        {
            Hero = hero.Id, Occasion = occasion, Line = line,
            Mood = !broken ? SpeechMood.Plain : hero.Resolve.Virtuous ? SpeechMood.Heroic : SpeechMood.Afflicted,
        });
        Plugin.Log.LogInfo($"[talk] {hero.Id}, {occasion}: {line}");
    }

    private static float Between(float from, float to) => from + (to - from) * (float)Dice.NextDouble();
}
