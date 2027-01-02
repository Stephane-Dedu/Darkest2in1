using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's loading screen (loading_screen/loading_screen.layout.darkest): a wide picture of the place coming out of the
/// dark, its name on the plate at the top and a tip on the plate at the bottom. DD1's zones keep DD1's pictures and
/// tips. DD2's regions show one of their own places (<see cref="LoadingPictures"/>), and without that pack the estate
/// map's picture of them in a wide band.
/// </summary>
internal static class LoadingPage
{
    private static readonly Rect Screen = new(0, 0, Gui.W, Gui.H), Band = new(0, 172, Gui.W, 654);
    private static int _drawn = -10;

    /// <summary>A loading page is up.</summary>
    internal static bool Visible => Time.frameCount - _drawn <= 1;

    private static Texture2D Picture(string file) => Art.Dd1("loading_screen", $"loading_screen.{file}.png");

    private static object _place;
    private static float _since;

    /// <summary>The party on its way to a quest.</summary>
    internal static void SettingOut(QuestOffer quest)
    {
        Begin();
        if (quest == null)
        {
            Gui.Text(new Rect(460, 480, 1000, 70), "The party sets out...", 48, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
            return;
        }
        if (quest.MapName == PlotMap.Opening) { OldRoad(); return; }
        string zone = quest.Dungeon;
        if (!ReferenceEquals(_place, quest))
        {
            _place = quest;
            _since = Time.unscaledTime;
            Fetch(Painting(quest) != null || !ZoneBase.IsExtra(zone) ? null : Places.For(PaintedPacks.Root, zone, quest.MapSeed));
        }
        var painted = Painting(quest);
        if (painted != null) GUI.DrawTexture(Screen, painted, ScaleMode.ScaleAndCrop);
        else if (_file != null) DrawPlace(Time.unscaledTime);
        else if (ExpeditionMapArt.Region(zone) is { } region) DrawBand(region, Time.unscaledTime - _since);
        string tip = ZoneBase.IsExtra(zone) ? LoadingTips.For(zone, quest.MapSeed)
            : LoadingTips.Pick(Dd1Text.All("miscellaneous", "str_" + (quest.PlotId ?? zone) + "_tip"), quest.MapSeed)
                ?? LoadingTips.Pick(Dd1Text.All("miscellaneous", "str_" + zone + "_tip"), quest.MapSeed);
        End(Session.Current?.Zones?.ZoneName(zone), QuestText.Name(quest, id => Session.Current?.Lore?.Text(id))
            + $"  ·  {quest.DifficultyName} {quest.Size}", tip);
    }

    /// <summary>The painting of the place they will leave for is read ahead: while the player still buys his provisions, or looks at his estates.</summary>
    internal static void Expect(QuestOffer quest)
    {
        if (quest == null || Session.Current is not { } session) return;
        string file = (quest.MapName == PlotMap.Opening ? new[] { OldRoadPainting } : new[] { quest.PlotId, quest.Dungeon + "_0" })
            .Where(name => !string.IsNullOrEmpty(name))
            .Select(name => session.Dd1.PictureOf("loading_screen", $"loading_screen.{name}.png")).FirstOrDefault(File.Exists);
        if (file != null) Art.Ask(file);
    }

    private const string OldRoadPainting = "old_road";

    /// <summary>A new estate's first road, on DD1's own page for it (starting_save/persist.loading_screen.json).</summary>
    internal static void OldRoad()
    {
        Begin();
        if (Picture(OldRoadPainting) is { } road) GUI.DrawTexture(Screen, road, ScaleMode.ScaleAndCrop);
        End(Dd1Text.Get("PSN", "dungeon_name_old_road") ?? "The Old Road", null, Dd1Text.Get("PSN", "str_old_road_tip"));
    }

    /// <summary>DD1's own painting of a quest's place; DD2's regions have none.</summary>
    internal static Texture2D Painting(QuestOffer quest) =>
        quest.MapName == PlotMap.Opening ? Picture(OldRoadPainting)
        : (quest.IsPlot && quest.PlotId != null ? Picture(quest.PlotId) : null)
            ?? (ZoneBase.IsExtra(quest.Dungeon) ? null : Picture(quest.Dungeon + "_0"));

    /// <summary>The way to the Hamlet, while its scenery loads.</summary>
    internal static void Homeward(int week)
    {
        Begin();
        if (Picture("town_visit") is { } town) GUI.DrawTexture(Screen, town, ScaleMode.ScaleAndCrop);
        End("The Hamlet", null, LoadingTips.ForHamlet(week));
    }

    private static void Begin()
    {
        _drawn = Time.frameCount;
        // Wider than the canvas, so nothing shows beside it on another screen shape.
        Gui.Fill(Gui.WholeWindow, Color.black);
    }

    /// <summary>The names on DD1's plates over the picture, and the torch under them.</summary>
    private static void End(string name, string line, string tip)
    {
        if (Picture("titleoverlay") is { } plate) GUI.DrawTexture(new Rect(960 - plate.width / 2f, 36, plate.width, plate.height), plate);
        ExpeditionSkin.OutlinedHeading(new Rect(460, 52, 1000, 64), name ?? "", 46, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
        if (!string.IsNullOrEmpty(line))
            ExpeditionSkin.Text(new Rect(460, 134, 1000, 34), line, 24, ExpeditionSkin.Brass, TextAnchor.MiddleCenter);
        if (string.IsNullOrEmpty(tip)) return;
        if (Picture("tipoverlay") is { } frame) GUI.DrawTexture(new Rect(960 - frame.width / 2f, 735, frame.width, frame.height), frame);
        SpineGui.Play("fx", "torch_load", "loading", Time.unscaledTime, new Vector2(954, 930));
        ExpeditionSkin.TextFit(new Rect(676, 764, 568, 116), HamletUi.Plain(tip), 25, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
    }

    private static readonly LoadingPictures Places = new();
    private static string _file;                    // null: this quest has no picture of its own
    private static Task<PaintedPicture> _read;
    private static Texture2D _seen;
    private static float _seenAt;

    /// <summary>Reads a place's picture beside the game's own loading.</summary>
    private static void Fetch(string file)
    {
        if (_seen != null) UnityEngine.Object.Destroy(_seen);
        _seen = null;
        _file = file;
        Pictures.Drop(_read);
        _read = file == null ? null : Task.Run(() => PaintedPicture.Load(file));
    }

    /// <summary>The place comes out of the dark as soon as its picture is there, and slowly nearer.</summary>
    private static void DrawPlace(float now)
    {
        if (_seen == null && _read is { IsCompleted: true })
        {
            var read = _read;
            _read = null;
            try
            {
                _seen = Pictures.Show(read.GetAwaiter().GetResult(), "Loading page " + Path.GetFileName(_file), aniso: 1);
                _seenAt = now;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[loading page] {Path.GetFileName(_file)}: {ex.Message}");
                _file = null;
            }
        }
        if (_seen == null) return;
        float seconds = now - _seenAt, near = 1f + .07f * (1f - Mathf.Exp(-seconds / 9f)), light = Mathf.SmoothStep(0f, 1f, seconds / .7f);
        var old = GUI.color;
        GUI.color = new Color(.84f * light, .81f * light, .78f * light, 1f);
        GUI.DrawTextureWithTexCoords(Screen, _seen, new Rect(.5f - .5f / near, .5f - .5f / near, 1f / near, 1f / near));
        GUI.color = Color.black;
        GUI.DrawTexture(Screen, Darkness.Edges);
        GUI.color = old;
    }

    /// <summary>The picture swells a little while the party walks toward it, and its edges stay in the dark.</summary>
    private static void DrawBand(Texture picture, float seconds)
    {
        float grow = 1f + .06f * (1f - Mathf.Exp(-seconds / 7f));
        var old = GUI.color;
        GUI.color = new Color(.62f, .6f, .58f, 1f);
        GUI.DrawTextureWithTexCoords(Band, picture, new Rect(.5f - .5f / grow, .5f - .5f / grow, 1f / grow, 1f / grow));
        GUI.color = Color.black;
        GUI.DrawTexture(Band, Darkness.Edges);
        GUI.color = old;
    }
}
