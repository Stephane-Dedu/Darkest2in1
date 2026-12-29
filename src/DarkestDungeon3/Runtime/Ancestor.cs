using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Code.Audio.Narration;
using Assets.Code.Library;
using Assets.Code.Locale;
using Assets.Code.Subtitles;
using Assets.Code.Subtitles.Events;
using Assets.Code.Utils;
using DarkestDungeon3.Core;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using HarmonyLib;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// The narrator, one man and one voice in both games. What he says of the Hamlet and of an expedition comes from DD1's
/// tables and recordings (<see cref="Narration"/>), what he says of DD2's regions from DD2's own
/// (<see cref="RegionNarration"/>), and one line is heard at a time. DD2 would have him talk of the road and the
/// stagecoach that wait behind our pages: there he keeps quiet. In a fight, which DD2 runs, DD2 has its say too.
/// </summary>
internal static class Ancestor
{
    /// <summary>One line: DD1's sound event, or an entry of DD2's narration.</summary>
    private sealed class Speech
    {
        public string Event;
        public NarrationEntryDefinition Entry;
        /// <summary>Said of the Hamlet or a finished quest, and out of place on an expedition.</summary>
        public bool Home;
    }

    private static readonly Rng Luck = new(Environment.TickCount);
    private static readonly List<Speech> Next = new();
    private static Speech _now;
    private static bool _ours;       // DD2's narrator is asked by us
    private static Phase _phase = Phase.Off;

    private static Session S => Session.Current;
    private static Estate Estate => S?.Save?.Estate;
    private static ExpeditionState Expedition => S?.Save?.Expedition;
    private static NarrationMgr Dd2 => SingletonMonoBehaviour<NarrationMgr>.HasInstance() ? SingletonMonoBehaviour<NarrationMgr>.Instance : null;

    private static readonly AccessTools.FieldRef<NarrationMgr, List<NarrationQueueElement>> Dd2Queue =
        AccessTools.FieldRefAccess<NarrationMgr, List<NarrationQueueElement>>("m_queue");

    private static bool Dd2Speaking => Dd2 is { } narrator && (narrator.IsPlaying || Dd2Queue(narrator)?.Count > 0);

    /// <summary>He is heard, in either game's voice.</summary>
    public static bool Speaking => Dd1Audio.VoiceSpeaking || _phase != Phase.Off && Dd2Speaking;

    /// <summary>DD2's narrator may take the word himself: anywhere but on our pages, and in a fight that DD1 has nothing to say of.</summary>
    private static bool Dd2MaySpeak => _ours || Driver.Instance is not { } driver || driver.Phase == Phase.Off
        || driver.Phase == Phase.Fighting && DarkestDungeon3.Dd2.Dd2Combat.InFight && !Dd1Audio.VoiceSpeaking && Next.Count == 0;

    // ---------------- occasions ----------------

    /// <summary>Something happens that he may have a word for, on this expedition or in the Hamlet.</summary>
    public static void On(string occasion, params string[] tags) => Dd1Line(Expedition?.Quest, occasion, tags);

    /// <summary>What he says there is what happens there: it waits for his other words.</summary>
    public static void Speak(string occasion, params string[] tags) => Dd1Line(Expedition?.Quest, occasion, tags, waits: true);

    /// <summary>The way to a quest: a boss's story, or DD2's words about the region.</summary>
    public static void SetOut(QuestOffer quest)
    {
        if (!Dd1Line(quest, "loading_screen_start", new[] { quest.Tale ?? quest.PlotId })) RegionLine(quest.Dungeon, RegionNarration.SettingOut);
    }

    /// <summary>The first sight of the place, and what the party has come to do there.</summary>
    public static void Arrive(QuestOffer quest)
    {
        // DD2 has words for some goals in a region, and DD1 for the zone it stands in for: DD2's first, then either.
        string goal = quest.Type == "inventory_activate" ? RegionNarration.Activate : quest.Type;
        var own = RegionNarration.Lines(quest.Dungeon, goal, quest.BossId);
        bool ownFirst = own.Count > 0 && (!own.Any(Estate.Narrated.ContainsKey) || Luck.Chance(.5));
        if (ownFirst && RegionLine(quest.Dungeon, goal, quest.BossId)) return;
        if (!Dd1Line(quest, "quest_start", QuestTags(quest))) RegionLine(quest.Dungeon, goal, quest.BossId);
    }

    /// <summary>A fight begins. <paramref name="lair"/>: with the quest's boss. <paramref name="visitor"/>: with one of
    /// DD1's wandering bosses. <paramref name="first"/>: the monster in front, where the boss begins as another than he ends.</summary>
    public static void Fight(QuestOffer quest, bool lair, string visitor = null, string first = null)
    {
        if (lair && Confessions.Of(quest) != null) return;      // DD2's own narrator speaks there
        if (lair && ZoneBase.IsExtra(quest.Dungeon) && quest.Tale == null) RegionLine(quest.Dungeon, RegionNarration.LairBattle, quest.BossId);
        else Dd1Line(quest, "combat_start", Names(lair ? OldBoss(quest) ?? first ?? quest.BossId : visitor), waits: visitor != null || quest.Tale != null || first != null);
    }

    /// <summary>It is won. His word on a dead boss is worth waiting for, whatever DD2 says of the last blow.</summary>
    public static void Win(QuestOffer quest, bool lair, string visitor = null)
    {
        string dead = !lair ? visitor : ZoneBase.IsExtra(quest.Dungeon) ? OldBoss(quest) : Confessions.Of(quest) != null ? null : quest.BossId;
        if (dead == null || !Dd1Line(quest, "kill_monster", Names(dead), waits: true)) Dd1Line(quest, "victory", None);
    }

    private static string[] Names(string boss) => boss == null ? None : new[] { Narration.BossClass(boss) };

    /// <summary>Whom an altar of the past calls back, as DD1's own quest for him names him; null on any other quest.</summary>
    private static string OldBoss(QuestOffer quest) => quest.Tale == null ? null : S?.Campaign?.Goals?.Plot.FirstOrDefault(p => p.Id == quest.Tale)
        ?.GoalIds.Select(id => S.Campaign.Goals.Goals.TryGetValue(id, out var goal) ? goal.MonsterClasses.FirstOrDefault() : null).FirstOrDefault(m => m != null);

    /// <summary>The results of a quest.</summary>
    public static void Judge(QuestOffer quest, bool complete)
    {
        if (!complete) Dd1Line(quest, "quest_end_not_completed", None);
        else if (!Dd1Line(quest, "quest_end_completed", QuestTags(quest))) RegionLine(quest.Dungeon, RegionNarration.Finished);
    }

    private static bool _greets;             // nobody has seen the town since the party came home or the estate was opened
    private static HomecomingReport _back;   // the quest it came home from

    /// <summary>The town is in sight. He speaks once each time.</summary>
    public static void Greet()
    {
        if (!_greets || Ui.CinematicPlayer.Active) return;
        _greets = false;
        On("town_visit_start", Estate.TownEventId, _back?.Quest?.PlotId, _back == null ? null : _back.Result == "complete" ? "successes" : "fail");
    }

    /// <summary>A hero joins the roster.</summary>
    public static void Welcome(string dd2Class)
    {
        if (RegionNarration.Newcomer(dd2Class) is { } entry) Dd2Line(entry);
        else On("recruit_hero", S.Campaign.HeroUpgrades.Dd1Class(dd2Class));
    }

    private static readonly string[] None = Array.Empty<string>();

    /// <summary>DD1 has one word for both kinds of activating.</summary>
    private static string[] QuestTags(QuestOffer quest) =>
        new[] { ZoneBase.Of(quest.Dungeon), quest.Tale ?? quest.PlotId, quest.Type == "activate" ? "inventory_activate" : quest.Type };

    // ---------------- his lines ----------------

    /// <summary>What DD1 has him say. False if that is nothing; a line that comes at a bad moment is dropped, unless it
    /// is one that waits.</summary>
    private static bool Dd1Line(QuestOffer quest, string occasion, string[] tags, bool waits = false)
    {
        if (S?.Narration == null || Estate == null || !Plugin.Dd1AudioOn.Value) return false;
        var memory = new NarrationMemory(Expedition?.Narrated, Estate.NarratedThisVisit, Estate.Narrated);
        var line = S.Narration.Pick(occasion, tags.Where(t => t != null).ToList(), quest?.Tale ?? quest?.PlotId, memory, Luck, l => l.Event == null
            || Dd1Audio.CanSay(l.Event) && RegionNarration.Suits(quest?.Dungeon, l.Event)
            && Narration.InTime(l.Event, quest?.MapName == "@opening", Estate.Week));
        if (line == null) return false;
        if (Say(new Speech { Event = line.Event }, waits || line.Waits)) memory.Said(line);
        return true;
    }

    private static bool RegionLine(string zone, string occasion, string boss = null) =>
        Estate != null && RegionNarration.Next(zone, occasion, Estate.Narrated, Luck, boss) is { } entry && Dd2Line(entry);

    private static bool Dd2Line(string entry)
    {
        var entries = SingletonMonoBehaviour<Library<string, NarrationEntryDefinition>>.Instance;
        if (Dd2 == null || !Plugin.Dd1AudioOn.Value || entries == null || !entries.GetHasLibraryKey(entry)) return false;
        Say(new Speech { Entry = entries.GetLibraryElement(entry) }, waits: true);
        Estate.Narrated[entry] = Estate.Narrated.TryGetValue(entry, out int times) ? times + 1 : 1;
        return true;
    }

    /// <summary>He says it now, or after what he is saying if it <paramref name="waits"/>. False if it is dropped.</summary>
    private static bool Say(Speech speech, bool waits)
    {
        if (!waits && (Speaking || Next.Count > 0)) return false;
        speech.Home = Driver.Instance?.Phase is Phase.Hamlet or Phase.Homecoming;
        Next.Add(speech);
        return true;
    }

    // ---------------- every frame ----------------

    public static void Update(Phase phase)
    {
        if (phase != _phase)
        {
            if (phase == Phase.Hamlet)
            {
                _greets = true;
                _back = _phase == Phase.Homecoming ? Driver.Instance.LastReport : null;
            }
            _phase = phase;
        }
        if (_now?.Event != null && !Dd1Audio.VoiceSpeaking) _now = null;
        if (phase == Phase.Off || !Plugin.Dd1AudioOn.Value)
        {
            Next.Clear();
            if (_now != null) Dd1Audio.HushVoice();
            return;
        }
        // What he still had to say of an expedition has no place at home, nor the other way round.
        bool home = phase is Phase.Hamlet or Phase.Homecoming;
        Next.RemoveAll(speech => speech.Home != home);
        if (phase is Phase.Crawling or Phase.Fighting && Driver.Instance.Arriving == false) Watch();
        if (Ui.CinematicPlayer.Active) { Dd1Audio.HushVoice(); return; }   // DD1's films have their own narration
        if (Next.Count == 0 || Speaking) return;
        _now = Next[0];
        Next.RemoveAt(0);
        Plugin.Log.LogInfo("[ancestor] " + (_now.Event ?? _now.Entry.m_id));
        if (_now.Event != null) Dd1Audio.Say(_now.Event);
        else
        {
            _ours = true;
            try { Dd2.QueueEntryImmediate(_now.Entry); }
            finally { _ours = false; }
        }
    }

    private const float RadiantLight = 76f, HalfWay = .5f, HalfWayChance = .67f;
    private static ExpeditionState _watched;
    private static float _light, _looksAgain;
    private static bool _inRoom;
    private static readonly HashSet<string> Worn = new();   // heroes who are half dead and half mad already

    /// <summary>What nobody tells him: the torch, the way through the halls, and the state of the heroes.</summary>
    private static void Watch()
    {
        var expedition = Expedition;
        if (expedition == null) return;
        bool begins = !ReferenceEquals(_watched, expedition);
        if (!begins)
        {
            // Who put it out speaks for himself.
            if (expedition.Light <= 0f && _light > 0f && Driver.Instance.Crawl?.Visitor == null) On("torchlight_out");
            else if (expedition.Light >= RadiantLight && _light < RadiantLight) On("torchlight_full");
            if (_inRoom && !expedition.InRoom) On("enter_hallway", expedition.Quest.PlotId);
        }
        _watched = expedition;
        _light = expedition.Light;
        _inRoom = expedition.InRoom;
        if (!begins && Time.unscaledTime < _looksAgain) return;
        _looksAgain = Time.unscaledTime + .5f;

        var rooms = expedition.Map.Rooms.Where(r => !r.IsSecret).ToList();
        if (!expedition.Narrated.ContainsKey(RegionNarration.Halfway) && rooms.Count(r => r.Visited) >= rooms.Count * HalfWay)
        {
            expedition.Narrated[RegionNarration.Halfway] = 1;
            if (Luck.Chance(HalfWayChance)) RegionLine(expedition.Quest.Dungeon, RegionNarration.Halfway);
        }
        if (begins) Worn.Clear();
        if (Driver.Instance.Party is not { } party) return;
        foreach (string hero in party.Alive)
        {
            float stress = ResolveStress.Dd1(DarkestDungeon3.Dd2.Dd2Api.Actor(party.Guid(hero))?.Stress ?? 0f);
            if (party.HpFraction(hero) > .5f || stress < 50f) Worn.Remove(hero);
            else if (Worn.Add(hero) && !begins) On("half_health_half_stress");
        }
    }

    // ---------------- subtitles ----------------

    private static string _dd2Text, _text;
    private static (string Event, int Part) _textOf;

    /// <summary>What he is saying, if the player wants to read it (DD2's option). In a fight DD2 writes its own lines.</summary>
    public static string Subtitle
    {
        get
        {
            if (!Speaking || !Wanted) return null;
            if (!Dd1Audio.VoiceSpeaking) return _phase == Phase.Fighting ? null : _dd2Text;
            int part = Dd1Audio.SpeechPart;
            if (_now?.Event == null || part < 0) return null;
            if (_textOf != (_now.Event, part))
            {
                _textOf = (_now.Event, part);
                _text = NarrationLine.Text(_now.Event, part, S.Lore.Text);
            }
            return _text;
        }
    }

    private static int _askedAt = -1;
    private static bool _wanted;
    private static bool Wanted
    {
        get
        {
            if (_askedAt == Time.frameCount) return _wanted;
            _askedAt = Time.frameCount;
            try { _wanted = SubtitlesUtils.ShouldSubtitleBeVisible(); }
            catch (Exception) { _wanted = true; }   // no DD2 profile yet
            return _wanted;
        }
    }

    [HarmonyPatch]
    private static class Dd2NarratorPatch
    {
        private static IEnumerable<MethodBase> TargetMethods() =>
            AccessTools.GetDeclaredMethods(typeof(NarrationMgr)).Where(m => m.Name is nameof(NarrationMgr.Queue) or nameof(NarrationMgr.QueueEntryImmediate));

        private static bool Prefix() => Dd2MaySpeak;
    }

    [HarmonyPatch(typeof(EventSubtitleStateChanged), nameof(EventSubtitleStateChanged.Trigger))]
    private static class Dd2SubtitlePatch
    {
        private static void Postfix(bool isActive, string locKey) =>
            _dd2Text = isActive && !string.IsNullOrEmpty(locKey) ? Singleton<Localization>.Instance.TryGetString(locKey) : null;
    }
}
