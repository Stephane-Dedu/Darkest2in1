using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>What the town's or an expedition's pages may show is listed and read ahead, so that no page has to wait for it.</summary>
internal static partial class Art
{
    private static readonly HashSet<string> Listed = new(StringComparer.Ordinal);      // of the last list, those that are not there yet
    private static Task<List<(string Path, long Bytes)>> _listing;
    private static object _place;
    private static int _week = -1, _asked, _handed, _refused;
    private static string _screens;
    private static long _screenBytes;
    private static Stopwatch _reading;

    public static int ScreensAsked => _place != null && _listing == null ? Math.Max(1, _asked) : 0;

    public static int ScreensRead => ScreensAsked != 0 ? Math.Max(0, ScreensAsked - Listed.Count) : 0;

    public static void PrepareHamletScreens(Estate estate)
    {
        var session = Session.Current;
        object place = ((object)estate) ?? ((object)session?.Dd1);
        int week = estate?.Week ?? 0;
        if (session == null || _listing != null || place == _place && week == _week) return;
        var heroes = OwnPictures(estate?.Roster.Concat(estate.Recruits));
        List(place, week, "the Hamlet's screens", () => estate != null
            ? ScreenPictures.Hamlet(session.Dd1, estate.TownEventId,
            estate.Trinkets.Concat(estate.Roster.SelectMany(hero => hero.WornTrinkets)).Concat(estate.WagonStock)
            .Concat(estate.Quests.SelectMany(quest => quest.Rewards).Where(reward => reward.Type == "trinket").Select(reward => reward.Id))
            .Select(id => Dd1TrinketData.Get(id)?.Id).Where(id => id != null),
            estate.Roster.Concat(estate.Recruits).Select(hero => session.Campaign.HeroUpgrades.Dd1Class(hero.ClassId)))
            .Concat(heroes)
            : ScreenPictures.Hamlet(session.Dd1));
    }

    public static void PrepareExpeditionScreens(Estate estate, ExpeditionState expedition)
    {
        var session = Session.Current;
        if (session == null || estate == null || expedition == null || _listing != null || expedition == _place) return;
        var drawn = AsDd1DrewThem(session, expedition).ToArray();
        // Whoever has a figure is not drawn as DD1 drew him: only what bursts out of him is.
        var figures = new HashSet<string>(drawn.Select(monster => Dd1Bestiary.Split(monster).Family).Where(BossFigure.Stands));
        var heroes = OwnPictures(expedition.Party.Select(estate.Hero));
        List(expedition, estate.Week, "the expedition's screens", delegate
        {
            var source = expedition.Party.Select(estate.Hero).Where(hero => hero != null).ToList();
            return ScreenPictures.Expedition(session.Dd1,
                source.Select(hero => (session.Campaign.HeroUpgrades.Dd1Class(hero.ClassId), WeaponRank: hero.WeaponRank,
                ArmorRank: hero.ArmorRank)), source.SelectMany(hero => hero.CampingSkills), session.MemoryTrinkets?.All.Select(trinket => trinket.Id))
                .Concat(heroes)
                .Concat(Dd1MonsterArt.Pictures(session.Dd1, figures.Contains, drawn)).Concat(BodyMarks.Files);
        });
    }

    // DD1's pictures of the classes that DD2 does not know, and how each of them stands on his page.
    private static List<string> OwnPictures(IEnumerable<HeroRecord> heroes)
    {
        var classes = (heroes ?? Enumerable.Empty<HeroRecord>()).Where(hero => hero != null).Select(hero => hero.ClassId).Distinct().ToList();
        return classes.SelectMany(Dd1HeroClasses.Files).Concat(classes.Select(StandingFile).Where(File.Exists)).ToList();
    }

    // Whom this quest shows in DD1's own drawings or in a figure of his own: the Shrieker on its perch, and of those whom an
    // altar of the past calls back whoever does not wear a body of DD2's.
    private static IEnumerable<string> AsDd1DrewThem(Session session, ExpeditionState expedition)
    {
        if (Shrieker.IsPerch(expedition.Quest?.PlotId)) return Shrieker.Monsters;
        if (Altar.Boss(expedition.Quest) is not { } old || expedition.Map is not { } map || session.Content?.Battles is not { } groups) return Enumerable.Empty<string>();
        bool asItWas = DrawnFoes.AsItWas(old);
        return Dd1FoeClasses.AndWhomTheyCall(groups.OnMap(map, expedition.Quest.Dungeon, expedition.Quest.Difficulty, old.Monster)).Where(monster => DrawnFoes.Stands(monster, asItWas));
    }

    private static void List(object place, int week, string name, Func<IEnumerable<string>> files)
    {
        _place = place;
        _week = week;
        _screens = name;
        _handed = (_refused = 0);
        _screenBytes = 0L;
        _reading = Stopwatch.StartNew();
        _listing = Task.Run(() => files().Select(path => (path: path, Length: new FileInfo(path).Length)).ToList());
    }

    /// <summary>Every frame: what was read in the background goes to the graphics card, for as long as the page on screen can spare.</summary>
    public static void Update()
    {
        if (_listing is { IsCompleted: true }) AskForListed();
        Reader.Tick(Driver.Instance?.Phase is Phase.Hamlet or Phase.Crawling ? 2 : 8);
        if (_reading == null || _listing != null || Listed.Count > 0) return;
        if (_asked > 0)
            Plugin.Log.LogInfo($"[art] {_screens}: {_handed} of {_asked} pictures read ahead in {_reading.Elapsed.TotalSeconds:0.0} s, {_screenBytes >> 20} MB"
                + (_refused > 0 ? $", {_refused} left to the screens" : ""));
        _reading = null;
    }

    private static void AskForListed()
    {
        var listing = _listing;
        _listing = null;
        try
        {
            foreach (var (path, bytes) in listing.GetAwaiter().GetResult())
            {
                if (Cache.ContainsKey(path)) continue;
                Listed.Add(path);
                Reader.Ask(path, bytes);
            }
        }
        catch (Exception ex) { Plugin.Log.LogWarning("[art] " + _screens + " could not be listed: " + ex.Message); }
        _asked = Listed.Count;
    }

    private static void Arrived(string path, Texture2D texture, string error)
    {
        bool page = Listed.Remove(path);
        if (texture != null)
        {
            Cache[path] = texture;
            if (!page) return;
            _handed++;
            _screenBytes += (long)texture.width * texture.height * 4L;
            return;
        }
        if (page) _refused++;
        if (File.Exists(path)) Plugin.Log.LogInfo("[art] " + Path.GetFileName(path) + " is left to its screen: " + error);
        // Nobody reads this one on the spot: he would wait for it for ever.
        if (PreparedPaths.Contains(path)) Cache[path] = OnTheSpot(path, flameMask: false);
    }
}
