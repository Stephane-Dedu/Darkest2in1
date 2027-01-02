using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Presentation;
using DarkestDungeon3.Dd2;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's results page (raid_results/*), over the place the party comes back from. First what came home, counted one tile
/// after another; then the heroes, whose resolve fills while the experience slides in and whose new quirks wait under
/// their masks until the player uncovers them. Places, times and words are DD1's own.
/// </summary>
internal sealed class ResultsUi
{
    private const float Origin = 510f;                                       // state_pos: both pages are measured from here
    private const float RowsTop = 250f, RowStep = 168f;                      // heroes_start_pos, heroes_spacing
    private const float TileWidth = 72f, TileHeight = 144f, TilePitch = 80f, FrameWidth = 533f;
    private const float ExperienceSeconds = 2f, QuirkWait = .666f, QuirkFade = .8f, WorthSeconds = 1f;
    private const float Middle = 960f, Settle = .45f;                        // the page comes up from black first
    private const float BarTop = 958f;                                       // the way on lies on a bar across the page's foot

    private bool _heroes;
    private HomecomingReport _shown;
    private HomecomingTally _tally;
    private float _opened;
    private int _landed;
    private bool _experienceHeard, _masksHeard;
    private readonly Dictionary<HeroResult, float> _uncovered = new();

    private static Session S => Session.Current;
    private static Texture2D Picture(string name) => Art.Dd1("raid_results", name + ".png");
    private static string Words(string id, string otherwise) => Dd1Text.Get("miscellaneous", "raid_results_" + id) ?? otherwise;
    private static bool Changed(HeroResult hero) => !hero.Died && hero.NewQuirks.Count + hero.LostQuirks.Count + hero.SetQuirks.Count > 0;

    public void Draw(Driver d, bool canLeave)
    {
        using var skin = CampaignPanelSkin.Scope();
        var report = d.LastReport;
        if (report != _shown) Show(report);
        Gui.Fill(Gui.WholeWindow, Color.black);
        if (report == null)
        {
            Gui.Text(new Rect(560, 480, 800, 60), "The party returns to the Hamlet", 40, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
            if (Gui.DdButton(new Rect(1630, 980, 260, 66), canLeave ? "Continue" : "Returning...", canLeave, 26)) UiRoot.Turn(d.BackToHamlet);
            return;
        }
        float seconds = Time.unscaledTime - _opened;
        DrawPlace(report.Quest);
        DrawOutcome(report);
        if (_heroes) DrawHeroes(report, seconds); else DrawSpoils(report, seconds);
        DrawWay(d, report, canLeave);
    }

    private void Show(HomecomingReport report)
    {
        _shown = report;
        _heroes = false;
        _uncovered.Clear();
        _tally = report == null ? null : new HomecomingTally(report, gem => S.Content.Items.Get(gem)?.SellPrice ?? 0);
        Restart();
        if (report != null) Dd1Audio.Play(report.Result == "complete" ? "/general/raid_screen/success" : "/general/raid_screen/fail");
    }

    private void Restart()
    {
        _opened = Time.unscaledTime + Settle;
        _landed = 0;
        _experienceHeard = _masksHeard = false;
    }

    // ---------------- the page ----------------

    /// <summary>The place the party has just left, or a painting of its region when nothing of it is kept.</summary>
    private static void DrawPlace(QuestOffer quest)
    {
        var above = new Rect(0, 0, Gui.W, BarTop + 10f);
        var seen = ExpeditionViewStage.Instance?.Farewell;
        var place = seen != null ? seen : quest == null ? null : LoadingPage.Painting(quest) ?? ExpeditionMapArt.Region(quest.Dungeon);
        if (place == null) return;
        var old = GUI.color;
        GUI.color = seen != null ? new Color(.74f, .72f, .7f) : new Color(.5f, .48f, .46f);
        GUI.DrawTexture(above, place, ScaleMode.ScaleAndCrop);
        GUI.color = new Color(0f, 0f, 0f, .8f);
        GUI.DrawTexture(above, Darkness.Edges);
        GUI.color = old;
    }

    /// <summary>So much room for the quest's name is left by the papers that hang from the seals of a won quest.</summary>
    private const float BetweenSeals = 284f;

    private static void DrawOutcome(HomecomingReport report)
    {
        var (picture, words, colour) = report.Result switch
        {
            "complete" => ("raid_results.quest_completed_background", Words("quest_result_was_completed", "Victory!"), Gui.Gold),
            "defeat" => ("raid_results.quest_not_completed_defeat_background", Words("quest_result_was_not_completed_defeat", "Defeat"), Gui.Blood),
            _ => ("raid_results.quest_not_completed_escape_background", Words("quest_result_was_not_completed_escape", "Escape"), Color.black),
        };
        if (Picture(picture) is { } page) GUI.DrawTexture(new Rect(Middle - page.width / 2f, 0, page.width, page.height), page);
        if (Art.Dd1("shared", "progression", "progression_bar.png") is { } bar) GUI.DrawTexture(new Rect(0, BarTop, bar.width, bar.height), bar);
        Gui.Text(new Rect(700, 82, 520, 64), words, 46, colour, TextAnchor.MiddleCenter, heading: true);
        if (report.Quest is not { } quest) return;
        string name = QuestText.Name(quest, id => S.Lore?.Text(id));
        string whole = $"{S.Zones.ZoneName(quest.Dungeon)}  ·  {name}";
        if (ExpeditionSkin.Width(whole, 27, heading: true) > BetweenSeals) whole = name;
        Gui.Text(new Rect(Middle - BetweenSeals / 2f, 168, BetweenSeals, 46), whole, 27, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
    }

    private void DrawWay(Driver d, HomecomingReport report, bool canLeave)
    {
        if (!_heroes)
        {
            if (!Gui.DdButton(new Rect(1630, 988, 260, 66), Words("progression_heroes", "Next"), true, 28)) return;
            Dd1Audio.Play("/general/raid_screen/hero_click");
            _heroes = true;
            Restart();
            _opened = Time.unscaledTime;
            return;
        }
        if (Gui.DdButton(new Rect(30, 988, 240, 66), "Back", true, 26))
        {
            _heroes = false;
            _landed = int.MaxValue;
            _opened = Time.unscaledTime - _tally.Seconds - WorthSeconds;
            return;
        }
        if (!Gui.DdButton(new Rect(1590, 988, 300, 66), canLeave ? Words("progression_return_to_town", "Return to Town") : "Returning...", canLeave, 26)) return;
        // Nobody leaves without having seen what became of the heroes.
        if (Uncover(report.Heroes.Where(h => Changed(h) && !_uncovered.ContainsKey(h)).ToList())) return;
        Dd1Audio.Play("/general/raid_screen/town_click");
        UiRoot.Turn(d.BackToHamlet);
    }

    private static void DrawFrames(string name, float top)
    {
        if (Picture(name) is { } frames) GUI.DrawTexture(new Rect(Middle - frames.width / 2f, top, frames.width, frames.height), frames);
    }

    // ---------------- what came home ----------------

    private void DrawSpoils(HomecomingReport report, float seconds)
    {
        DrawFrames("raid_results.items_frames", 230f);
        Gui.Text(new Rect(760, 241, 400, 42), Words("quest_inventory_title", "Quest Rewards"), 27, Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        if (report.Rewards.Count == 0) Gui.Text(new Rect(720, 330, 480, 100), "The quest was left undone.", 24, Gui.Dim, TextAnchor.MiddleCenter);
        string trophy = report.Result == "complete" ? LairLine.TrophyOf(report.Quest) : null;
        int tiles = report.Rewards.Count + (trophy == null ? 0 : 1);
        for (int i = 0; i < report.Rewards.Count; i++)
        {
            var reward = report.Rewards[i];
            ItemArt.Stack(Tile(308f, i, tiles), reward.Type == "trinket" ? "trinket:" + reward.Id : reward.Type,
                reward.Amount, S.Content.Items.StackLimit(reward.Type));
        }
        if (trophy != null)
        {
            Trophies.Slot(Tile(308f, tiles - 1, tiles), report.Quest, trophy);
            Gui.Text(new Rect(700, 460, 520, 27), S.Save.Estate.MountainOpen ? $"{HeroSheet.TrinketName(trophy)} hangs in the Hamlet now."
                : $"{HeroSheet.TrinketName(trophy)} opens the next quest of the Mountain.", 21, Gui.Gold, TextAnchor.MiddleCenter);
        }

        if (report.Stolen > 0 && trophy == null)
            Gui.Text(new Rect(700, report.Rewards.Count == 0 ? 408 : 460, 520, 27), report.Stolen == 1 ? "The Shrieker carried off a trinket."
                : $"The Shrieker carried off {report.Stolen} trinkets.", 21, Gui.Blood, TextAnchor.MiddleCenter);

        Gui.Text(new Rect(710, 489, 330, 40), Words("party_gold_inventory_title", "Collected Treasure"), 25, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        DrawRow(_tally.Treasure, 538f, seconds, "treasure_glow");
        DrawTotal(_tally.GoldAt(seconds), 488f, Art.Dd1("shared", "estate", "currency.gold.icon.png"), _tally.Treasure, seconds, 1.1f);

        Gui.Text(new Rect(710, 713, 330, 40), Words("party_heirloom_inventory_title", "Collected Heirlooms"), 25, Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        DrawRow(_tally.Heirlooms, 760f, seconds, "heirloom_glow");
        DrawTotal(_tally.HeirloomsAt(seconds), 712f, null, _tally.Heirlooms, seconds, 1.4f);

        if (Event.current.type == EventType.Repaint) Hear(seconds);
        if (seconds < _tally.Seconds && Event.current.type == EventType.MouseDown && Event.current.mousePosition.y < BarTop)
        {
            _opened = Time.unscaledTime - _tally.Seconds;   // the player has seen enough of the counting
            Event.current.Use();
        }
    }

    /// <summary>The tiles that landed since the last frame ring once.</summary>
    private void Hear(float seconds)
    {
        int treasure = _tally.Treasure.Count(t => t.Lands <= seconds), heirlooms = _tally.Heirlooms.Count(t => t.Lands <= seconds);
        if (treasure + heirlooms <= _landed) return;
        _landed = treasure + heirlooms;
        Dd1Audio.Play(heirlooms > 0 ? "/general/raid_screen/heirloom_add" : "/general/raid_screen/treasure_add");
    }

    /// <summary>Where a tile of a row lies. A long row closes up instead of leaving the frame.</summary>
    private static Rect Tile(float top, int index, int count)
    {
        float pitch = count < 2 ? 0f : Mathf.Min(TilePitch, (FrameWidth - 24f - TileWidth) / (count - 1));
        return new Rect(Middle - ((count - 1) * pitch + TileWidth) / 2f + index * pitch, top, TileWidth, TileHeight);
    }

    private static void DrawRow(List<HomecomingTally.Tile> row, float top, float seconds, string glow)
    {
        for (int i = 0; i < row.Count; i++)
        {
            float age = seconds - row[i].Lands;
            if (age < 0f) break;
            var tile = Tile(top, i, row.Count);
            SpineGui.Play("fx", "raid_results_loot_glow", glow, age, tile.center, end: SpineEnd.Vanish);
            float grow = 1f + .18f * Mathf.Pow(1f - Mathf.Clamp01(age / .18f), 2f);
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * Mathf.Clamp01(age / .1f));
            ItemArt.Stack(new Rect(tile.center.x - tile.width * grow / 2f, tile.center.y - tile.height * grow / 2f, tile.width * grow, tile.height * grow),
                row[i].Key, row[i].Amount, S.Content.Items.StackLimit(row[i].Key));
            GUI.color = old;
        }
        // Over every tile, not only the ones before it.
        for (int i = 0; i < row.Count; i++)
        {
            float rise = (seconds - row[i].Lands) / WorthSeconds;
            if (row[i].Worth <= 0 || rise is < 0f or >= 1f) continue;
            var tile = Tile(top, i, row.Count);
            var colour = ExpeditionSkin.Brass;
            colour.a = Mathf.Clamp01((1f - rise) * 3f);
            ExpeditionSkin.OutlinedHeading(new Rect(tile.x - 40f, top + 36f - 60f * rise, tile.width + 80f, 36f), "+" + Gui.Num(row[i].Worth, "#,0"), 26, colour, TextAnchor.MiddleCenter);
        }
    }

    private static void DrawTotal(int total, float top, Texture2D icon, List<HomecomingTally.Tile> row, float seconds, float pulse)
    {
        float since = row.Where(t => t.Lands <= seconds).Select(t => seconds - t.Lands).DefaultIfEmpty(1f).Min();
        float size = 28f * (1f + (pulse - 1f) * Mathf.Clamp01(1f - since / .2f));
        string words = Gui.Num(total, "#,0");
        Gui.Text(new Rect(1050, top, 160, 42), words, size, Gui.Gold, TextAnchor.MiddleRight, heading: true);
        if (icon != null) GUI.DrawTexture(new Rect(1202f - ExpeditionSkin.Width(words, 28f, heading: true) - 34f, top + 8f, 26, 26), icon, ScaleMode.ScaleToFit);
    }

    // ---------------- the heroes ----------------

    private void DrawHeroes(HomecomingReport report, float seconds)
    {
        DrawFrames("raid_results.heroes_frames", RowsTop);
        for (int i = 0; i < report.Heroes.Count && i < 4; i++) DrawHero(report.Heroes[i], RowsTop + RowStep * i, seconds);
        if (Event.current.type != EventType.Repaint) return;
        if (!_experienceHeard && report.Heroes.Any(h => h.XpGained > 0)) { _experienceHeard = true; Dd1Audio.Play("/general/raid_screen/resolve_in"); }
        if (!_masksHeard && seconds >= ExperienceSeconds && report.Heroes.Any(Changed)) { _masksHeard = true; Dd1Audio.Play("/general/raid_screen/mask_flash"); }
    }

    private void DrawHero(HeroResult hero, float y, float seconds)
    {
        const float x = Origin + 130f;
        var portrait = new Rect(x + 5f, y + 64f, 85f, 85f);
        var old = GUI.color;
        if (hero.Died) GUI.color = new Color(.4f, .4f, .4f);
        if (Art.HeroIcon(hero.ClassId) is { } face) Art.DrawSprite(portrait, face);
        GUI.color = old;
        if (hero.Died && Picture("deadhero_portrait") is { } skull) GUI.DrawTexture(portrait, skull);

        Gui.Text(new Rect(x, y + 13f, 300f, 38f), hero.Name, 27, hero.Died ? Gui.Dim : Gui.Dd1Name, TextAnchor.MiddleLeft, heading: true);
        float beside = Mathf.Min(300f, ExpeditionSkin.Width(hero.Name, 27, heading: true)) + 14f;
        Gui.Text(new Rect(x + beside, y + 16f, 300f - beside + 60f, 36f), HamletUi.Pretty(hero.ClassId), 20, Gui.Dd1Class, TextAnchor.MiddleLeft);

        var stain = new Rect(743f, y + 60f, 420f, 90f);
        if (hero.Died)
        {
            Gui.Text(stain, $"Did not return: {hero.Cause}.", 23, Gui.Blood, TextAnchor.MiddleCenter);
            return;
        }
        if (hero.XpGained > 0)
        {
            // Slides out from under the line's left end into its place (raid_results_heroes_xptext_xoffset).
            float left = 1f - Mathf.Clamp01(seconds / ExperienceSeconds);
            GUI.BeginGroup(new Rect(985f, y + 12f, 176f, 38f));
            Gui.Text(new Rect(-175f * left * left * left, 3f, 176f, 36f),
                Dd1Format.Fill(Words("hero_resolve_from_quest", "+%d Resolve XP"), hero.XpGained), 21, Gui.Dd1Text, TextAnchor.MiddleRight);
            GUI.EndGroup();
        }
        DrawResolve(new Vector2(x + 562f, y + 7f), hero, seconds);
        DrawStress(new Rect(x + 540f, y + 118f, 106f, 14f), hero.Stress);
        DrawQuirks(hero, stain, seconds);
    }

    /// <summary>DD1's resolve badge (shared/resolve_level_bar): the level in its gem, and the way to the next in the tube below it.</summary>
    private static void DrawResolve(Vector2 at, HeroResult hero, float seconds)
    {
        var (level, full) = HomecomingTally.ResolveAt(S.Campaign.HeroResolveThresholds, hero, seconds / ExperienceSeconds);
        var tube = new Rect(at.x + 22f, at.y + 44f, 16f, 40f);
        Gui.Fill(tube, new Color(.05f, .05f, .05f));
        Gui.Fill(new Rect(tube.x, tube.yMax - tube.height * full, tube.width, tube.height * full), new Color(.74f, .62f, .30f));
        if (Art.Dd1("shared", "resolve_level_bar", "resolve_level_bar_mask.png") is { } mask) GUI.DrawTexture(new Rect(at.x + 12f, at.y + 28f, mask.width, mask.height), mask);
        if (level > hero.ResolveBefore) SpineGui.Play("fx", "raid_results_resolve_pulse", "pulse", seconds, at + new Vector2(30f, 32f));
        if (Art.Dd1("shared", "resolve_level_bar", $"resolve_level_bar_number_background_lvl{Mathf.Clamp(level, 0, 6)}.png") is { } gem)
            GUI.DrawTexture(new Rect(at.x - 3f, at.y, gem.width, gem.height), gem);
        ExpeditionSkin.OutlinedHeading(new Rect(at.x - 3f, at.y - 1f, 64f, 64f), level.ToString(), 32, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
    }

    private static void DrawStress(Rect row, float stress)
    {
        var full = Art.Overlay("stress_pip_full.png");
        var empty = Art.Overlay("stress_pip_empty.png");
        for (int i = 0; i < 10; i++)
            if ((i < stress ? full : empty) is { } pip) GUI.DrawTexture(new Rect(row.x + 3f + i * 10f, row.y, 9f, row.height), pip, ScaleMode.ScaleToFit);
        if (row.Contains(Event.current.mousePosition)) Gui.Tip($"Stress {Core.Expedition.ResolveStress.Dd1(stress):0.#}/200");
    }

    /// <summary>The masks light up over new quirks; a click parts them and the quirks come out of the light.</summary>
    private void DrawQuirks(HeroResult hero, Rect stain, float seconds)
    {
        if (_uncovered.TryGetValue(hero, out float when))
        {
            float age = Time.unscaledTime - when;
            SpineGui.Play("fx", "raid_results_quirk_reveal", "reveal", age, stain.center, end: SpineEnd.Stay);
            WriteQuirks(hero, stain, Mathf.Clamp01((age - QuirkWait) / QuirkFade));
            return;
        }
        if (!Changed(hero))
        {
            Gui.Fill(new Rect(stain.x + 3f, stain.y + 3f, stain.width - 6f, stain.height - 6f), new Color(0f, 0f, 0f, .6f));   // nothing new: no mask, and the field rests
            return;
        }
        bool lit = seconds >= ExperienceSeconds;
        SpineGui.Play("fx", "raid_results_quirk_reveal", lit ? "active_loop" : "disabled_loop", seconds, stain.center);
        if (!lit) return;
        if (stain.Contains(Event.current.mousePosition)) Gui.Tip("Uncover " + hero.Name + "'s new quirks");
        if (Gui.Hotspot(stain)) Uncover(new List<HeroResult> { hero });
    }

    private bool Uncover(List<HeroResult> heroes)
    {
        if (heroes.Count == 0) return false;
        foreach (var hero in heroes) _uncovered[hero] = Time.unscaledTime;
        Dd1Audio.Play("/general/raid_screen/quirk_click");
        return true;
    }

    private static void WriteQuirks(HeroResult hero, Rect stain, float alpha)
    {
        if (alpha <= 0f) return;
        var lines = hero.NewQuirks.Select(q => (Quirk: q, Text: HamletUi.QuirkName(q), Colour: S.Catalog.IsPositive(q) ? Gui.Gold : Gui.Blood))
            .Concat(hero.SetQuirks.Select(q => (Quirk: q, Text: HamletUi.QuirkName(q) + " (locked)", Colour: Gui.Blood)))
            .Concat(hero.LostQuirks.Select(q => (Quirk: q, Text: $"No longer {HamletUi.QuirkName(q)}", Colour: Gui.Dim))).Take(4).ToList();
        float step = Mathf.Min(30f, stain.height / Mathf.Max(1, lines.Count)), top = stain.center.y - lines.Count * step / 2f;
        for (int i = 0; i < lines.Count; i++)
        {
            var colour = lines[i].Colour;
            colour.a = alpha;
            var line = new Rect(stain.center.x - 142f, top + i * step, 284f, step);   // between the parted masks
            Gui.Text(line, lines[i].Text, 24, colour, TextAnchor.MiddleCenter, heading: true);
            if (alpha >= .5f && line.Contains(Event.current.mousePosition)) HamletUi.QuirkTip(lines[i].Quirk, anchor: line);
        }
    }
}
