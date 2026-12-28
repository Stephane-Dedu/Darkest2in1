using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

internal static partial class Art
{
    private static readonly Reader[] Readers = Enumerable.Range(0, Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1)))
        .Select(_ => new Reader()).ToArray();

    private static readonly Queue<(string Path, long Bytes)> Asked = new();
    private static Task<List<(string Path, long Bytes)>> _listing;
    private static object _place;
    private static int _week = -1, _asked, _handed, _refused;
    private static string _screens;
    private static long _screenBytes;
    private static Stopwatch _reading;

    private sealed class Reader
    {
        public readonly List<string> Paths = new();
        public Task<List<(PngImage Image, string Error)>> Work;
        public byte[] Spare;
    }

    public static int ScreensAsked => _place != null && _listing == null ? Math.Max(1, _asked) : 0;

    public static int ScreensRead =>
        ScreensAsked != 0 ? Math.Max(0, ScreensAsked - Asked.Count - Readers.Sum(reader => reader.Paths.Count)) : 0;

    public static void PrepareHamletScreens(Estate estate)
    {
        var session = Session.Current;
        object place = ((object)estate) ?? ((object)session?.Dd1);
        int week = estate?.Week ?? 0;
        if (session == null || _listing != null || place == _place && week == _week) return;
        List(place, week, "the Hamlet's screens", () => estate != null
            ? ScreenPictures.Hamlet(session.Dd1, estate.TownEventId,
            estate.Trinkets.Concat(estate.Roster.SelectMany(hero => hero.WornTrinkets))
            .Select(id => Dd1TrinketData.Get(id)?.Id).Where(id => id != null),
            estate.Roster.Select(hero => session.Campaign.HeroUpgrades.Dd1Class(hero.ClassId)))
            : ScreenPictures.Hamlet(session.Dd1));
    }

    public static void PrepareExpeditionScreens(Estate estate, ExpeditionState expedition)
    {
        var session = Session.Current;
        if (session == null || estate == null || expedition == null || _listing != null || expedition == _place) return;
        var drawn = AsDd1DrewThem(session, expedition).ToArray();
        List(expedition, estate.Week, "the expedition's screens", delegate 
        {
            var source = expedition.Party.Select(estate.Hero).Where(hero => hero != null).ToList();
            return ScreenPictures.Expedition(session.Dd1,
                source.Select(hero => (session.Campaign.HeroUpgrades.Dd1Class(hero.ClassId), WeaponRank: hero.WeaponRank,
                ArmorRank: hero.ArmorRank)), source.SelectMany(hero => hero.CampingSkills))
                .Concat(Dd1MonsterArt.Pictures(session.Dd1, drawn));
        });
    }

    // Whom this quest shows in DD1's own drawings: the Shrieker on its perch, and whoever an altar of the past calls back.
    private static IEnumerable<string> AsDd1DrewThem(Session session, ExpeditionState expedition)
    {
        if (Shrieker.IsPerch(expedition.Quest?.PlotId)) return Shrieker.Monsters;
        return Altar.Boss(expedition.Quest) is { } old && expedition.Map is { } map && session.Content?.Battles is { } groups
            ? Dd1FoeClasses.AndWhomTheyCall(groups.OnMap(map, expedition.Quest.Dungeon, expedition.Quest.Difficulty, old.Monster)) : Enumerable.Empty<string>();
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

    private static void ReadScreens()
    {
        bool finished;
        if (_listing != null)
        {
            if (!_listing.IsCompleted) return;
            var listing = _listing;
            _listing = null;
            try
            {
                var waiting = new HashSet<string>(Asked.Select(asked => asked.Path));
                foreach (var(path, bytes) in listing.GetAwaiter().GetResult())
                {
                    if (!Cache.ContainsKey(path) && !TownImages.TryGet(path, out var _, out finished) && waiting.Add(path))
                        Asked.Enqueue((path, bytes));
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[art] " + _screens + " could not be listed: " + ex.Message); }
            _asked = Asked.Count + Readers.Sum(reader2 => reader2.Paths.Count);
        }
        if (_reading == null) return;
        switch (Driver.Instance?.Phase)
        {
            case Phase.Hamlet:
            case Phase.Crawling:
                finished = true;
                break;
            default: finished = false; break;
        }
        double most = finished ? 2 : 8;
        var spent = Stopwatch.StartNew();
        Reader[] readers = Readers;
        foreach (var reader in readers)
        {
            var work = reader.Work;
            if (work != null && work.IsCompleted && spent.Elapsed.TotalMilliseconds < most) HandOver(reader);
            if (reader.Work == null) ReadNext(reader);
        }
        if (!Readers.Any(reader2 => reader2.Work != null))
        {
            readers = Readers;
            for (int num = 0; num < readers.Length; num++) readers[num].Spare = null;
            if (_asked > 0)
            {
                Plugin.Log.LogInfo($"[art] {_screens}: {_handed} of {_asked} pictures read ahead in {_reading.Elapsed.TotalSeconds:0.0} s, {_screenBytes >> 20} MB"
                    + (_refused > 0 ? $", {_refused} left to the screens" : ""));
            }
            _reading = null;
        }
    }

    private static void ReadNext(Reader reader)
    {
        long bytes = 0L;
        while (Asked.Count > 0 && (reader.Paths.Count == 0 || bytes + Asked.Peek().Bytes <= 131072))
        {
            var next = Asked.Dequeue();
            if (!Cache.ContainsKey(next.Item1))
            {
                reader.Paths.Add(next.Item1);
                bytes += next.Item2;
            }
        }
        if (reader.Paths.Count == 0) return;
        var paths = reader.Paths.ToList();
        var spare = paths.Count == 1 ? reader.Spare : null;
        reader.Work = Task.Run(() => paths.Select(path => 
        {
            try { return ((PngImage, string))(PngImage.Decode(File.ReadAllBytes(path), topDown: false, spare), null); }
            catch (Exception ex) { return ((PngImage, string))(null, ex.Message); }
        }).ToList());
    }

    private static bool TakeEarly(string path, out Texture2D texture)
    {
        texture = null;
        var reader = Readers.FirstOrDefault(r => r.Paths.Contains(path));
        if (reader == null) return false;
        using (FrameTally.Time("pictures waited for")) HandOver(reader);
        return Cache.TryGetValue(path, out texture);
    }

    private static void HandOver(Reader reader)
    {
        var images = reader.Work.GetAwaiter().GetResult();
        for (int i = 0; i < images.Count; i++)
        {
            string path = reader.Paths[i];
            var tuple = images[i];
            var image = tuple.Item1;
            string error = tuple.Item2;
            Texture2D texture = null;
            try
            {
                if (image == null) throw new InvalidDataException(error);
                texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32,
                    mipChain: false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave, name = "DD1 " + Path.GetFileName(path) };
                texture.LoadRawTextureData(image.Rgba);
                texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
                Cache[path] = texture;
                _handed++;
                _screenBytes += (long)(image.Width * image.Height) * 4L;
                if (images.Count == 1) reader.Spare = image.Rgba;
            }
            catch (Exception ex)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                _refused++;
                Plugin.Log.LogInfo("[art] " + Path.GetFileName(path) + " is left to its screen: " + ex.Message);
            }
        }
        reader.Paths.Clear();
        reader.Work = null;
    }
}
