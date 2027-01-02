using System.Collections.Generic;
using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Campaign.Town;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

internal sealed partial class EmbarkUi
{
    private bool _expeditionStyle;
    private bool ProvisionBackButton() => ExpeditionSkin.Button(new Rect(30, 1000, 300, 60), "Back to quests", size: 26);

    private static readonly Dictionary<string, Vector2> PaintedMapSpots = new()
    {
        ["crypts"] = new(730, 230),
        ["warrens"] = new(610, 450),
        ["weald"] = new(900, 635),
        ["cove"] = new(1180, 470),
        [QuestBoard.DarkestDungeon] = new(1110, 126),
        [QuestBoard.Town] = new(1200, 690)
    };

    private string AreaName(string zone) => _expeditionStyle && zone == QuestBoard.DarkestDungeon
        ? "The Mountain" : S.Zones.ZoneName(zone);

    /// <summary>DD1's torch beside the name of a place this week's event makes a difference to.</summary>
    private static void DrawEventTorch(Rect r, string zone)
    {
        var happens = S.Hamlet.CurrentEvent;
        if (!TownEventLines.Concerns(happens, S.Hamlet.Dd1.Buffs, zone, E.Quests) || Qs("quest_select_town_event.png") is not { } torch) return;
        GUI.DrawTexture(r, torch, ScaleMode.ScaleToFit);
        if (r.Contains(Event.current.mousePosition))
            ExpeditionSkin.Tip(r, "Town event: " + string.Join("\n", new[] { HamletUi.EventTitle(happens) }.Concat(HamletUi.EventLines(happens))));
    }

    private void DrawPaintedMap(Texture2D background)
    {
        var canvas = new Rect(0, 0, Gui.W, Gui.H);
        GUI.DrawTexture(canvas, background);
        foreach (string location in CampaignRegions.Legacy)        // only these are painted over each other
            if (_mapAreas.TryGetValue(location, out string area) && ExpeditionMapArt.Overlay(area) is { } overlay)
                GUI.DrawTexture(canvas, overlay);
    }

    private static bool ExpeditionButton(Rect r, string text, bool enabled = true, int size = 28)
    {
        return ExpeditionSkin.Button(r, text, enabled, size);
    }

    private static string QuestName(QuestOffer q) => QuestText.Name(q, id => S.Lore?.Text(id));

    private void DrawPaintedQuestScroll(QuestOffer q)
    {
        DrawDossierBackdrop(q.Dungeon);
        DrawStripHeading(QuestName(q), ExpeditionSkin.Ivory);
        string words = QuestText.Description(q, id => S.Lore?.Text(id));
        if (words != null) ExpeditionSkin.TextFit(new Rect(163f, 328f, 326f, 178f), words, 24, ExpeditionSkin.Ivory);
        int camps = q.Length >= 3 ? 2 : (q.Length == 2 ? 1 : 0);
        ExpeditionSkin.Text(new Rect(196f, 517f, 140f, 37f),
            camps switch { 1 => "One camp", 0 => "No camping", _ => "Two camps" }, 22f, camps == 0 ? ExpeditionSkin.Muted
            : ExpeditionSkin.Ivory, TextAnchor.MiddleLeft);
        ExpeditionSkin.Text(new Rect(296f, 517f, 193f, 37f), Cap(q.Size) + " · " + q.DifficultyName, 21f, q.Difficulty >= 5
            ? ExpeditionSkin.Red : ExpeditionSkin.Brass, TextAnchor.MiddleRight);
        ExpeditionSkin.Tip(new Rect(150f, 517f, 180f, 37f), S.Lore?.Text("town_quest_number_of_camps" + camps)
            ?? "Firewood for the night");
        ExpeditionSkin.Text(new Rect(163f, 560f, 326f, 30f), "Goal", 26f, ExpeditionSkin.Ivory, TextAnchor.MiddleLeft,
            heading: true);
        string goal = GoalLine(q);
        ExpeditionSkin.TextFit(new Rect(163f, 591f, 326f, 52f), goal, 23, ExpeditionSkin.Ivory);
        ExpeditionSkin.Tip(new Rect(163f, 560f, 326f, 84f), goal);
        ExpeditionSkin.Text(new Rect(145f, 653f, 360f, 56f), "Rewards", 30f, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter,
            heading: true);
        DrawRewards(q);
        string who = WhoJoins(q);
        string price = q.RetreatEnds ? "To run from this fight is to go home."
            : !q.CanRetreat ? "There is no way back."
            : (q.RetreatKillCount > 0 ? "A retreat costs a hero's life." : null);
        ExpeditionSkin.TextFit(new Rect(163f, 880f, 326f, price == null ? 74 : 48), who, 21, ExpeditionSkin.Muted,
            TextAnchor.UpperCenter);
        if (price != null)
            ExpeditionSkin.Text(new Rect(163f, 930f, 326f, 28f), price, 21f, ExpeditionSkin.Red, TextAnchor.MiddleCenter);
    }

    /// <summary>The Darkest Dungeon takes only the seasoned, easy work is beneath them, and to a champion's quest anybody comes along.</summary>
    private static string WhoJoins(QuestOffer q) =>
        Homecoming.MinResolveFor(q.Difficulty) is > 0 and var least ? $"Only heroes of resolve {least} or higher dare go."
        : q.Difficulty >= 5 ? "Any hero will join, but it is work for resolve 5 and 6."
        : $"Heroes of resolve {Homecoming.MaxResolveFor(q.Difficulty)} or lower will join. The experienced scorn easy work.";

    /// <summary>What the quest pays: up to five pieces in a row, each with its amount or kind below it. More of them, as on the
    /// Shrieker's perch, stand in two rows without words.</summary>
    private static void DrawRewards(QuestOffer q)
    {
        string trophy = LairLine.TrophyOf(q);
        int pieces = Mathf.Min(q.Rewards.Count, 10), count = pieces + (trophy == null ? 0 : 1);
        bool rows = count > 5;
        int across = rows ? (count + 1) / 2 : count;
        float step = Mathf.Min(82f, 336f / (float)Mathf.Max(1, across));
        float wide = rows ? 39f : Mathf.Min(58f, step - 6f);
        int words = step < 75f ? 19 : 22;   // five words beside each other would run together
        for (int i = 0; i < count; i++)
        {
            int row = i / Mathf.Max(1, across);
            float left = 325f - step * (float)Mathf.Min(across, count - row * across) / 2f;
            var cell = new Rect(left + (float)(i % across) * step, rows ? 711f + 80f * row : 721f, step, rows ? 80f : 148f);
            var place = new Rect(cell.center.x - wide / 2f, cell.y + 1f, wide, wide * 2f);
            if (i == pieces)
            {
                Trophies.Slot(place, q, trophy);
                if (!rows) ExpeditionSkin.Text(new Rect(cell.x - 4f, 839f, step + 8f, 28f), "Trophy", words, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
                break;
            }
            var reward = q.Rewards[i];
            bool trinket = reward.Type == "trinket";
            if (!trinket)
            {
                var icon = Art.InventoryIcon(reward.Type, reward.Amount, reward.Type == "gold" ? 1750 : 99);
                if (icon is not null) GUI.DrawTexture(place, icon, ScaleMode.ScaleToFit);
            }
            else if (reward.Id != null && !LootDrop.IsTrinketRarity(reward.Id)) HeroSheet.TrinketSlot(place, reward.Id);
            else
            {
                var frame = Art.Dd1("panels", "icons_equip", "trinket", "rarity_" + reward.Id + ".png");
                if (frame is not null) GUI.DrawTexture(place, frame, ScaleMode.ScaleToFit);
                ExpeditionSkin.Text(place, "?", rows ? 28f : 40f, ExpeditionSkin.Muted, TextAnchor.MiddleCenter, heading: true);
            }
            if (!rows)
                ExpeditionSkin.Text(new Rect(cell.x - 4f, 839f, step + 8f, 28f), trinket ? "Trinket"
                    : Gui.Num(reward.Amount, "#,0"), words, ExpeditionSkin.Ivory, TextAnchor.MiddleCenter);
            if (trinket && reward.Id != null && !LootDrop.IsTrinketRarity(reward.Id))
            {
                if (cell.Contains(Event.current.mousePosition)) HeroSheet.TrinketTip(reward.Id);
            }
            else ExpeditionSkin.Tip(cell, trinket ? HamletUi.Pretty(reward.Id ?? "any") + " trinket" : $"{reward.Amount} {HamletUi.Pretty(reward.Type)}");
        }
    }

    /// <summary>A region without quests: only the head of the letter, and why there is nothing to do.</summary>
    private void DrawEmptyQuestPanel()
    {
        bool idle = _focusedZone != null && E.Quests.All(q => q.Dungeon != _focusedZone);
        DrawDossierBackdrop(_focusedZone, headOnly: idle);
        if (!idle)
        {
            DrawStripHeading("Choose your path", ExpeditionSkin.Ivory);
            ExpeditionSkin.TextFit(new Rect(163f, 328f, 326f, 178f),
                "Every mark on the map is a quest. Choose one to see what it asks, what it pays, and who would go.", 24, ExpeditionSkin.Ivory);
            ExpeditionSkin.TextFit(new Rect(163f, 722f, 326f, 146f),
                "Click heroes in the roster or drag them into the party. Right-click a hero to see their equipment.", 22,
                ExpeditionSkin.Muted, TextAnchor.MiddleCenter);
            return;
        }
        var (heading, words) = NothingThere(_focusedZone);
        DrawStripHeading(heading, ExpeditionSkin.Ivory);
        bool trophies = _focusedZone == QuestBoard.DarkestDungeon && !E.MountainOpen;
        ExpeditionSkin.TextFit(new Rect(163f, trophies ? 320f : 328f, 326f, trophies ? 118f : 178f), words, 24, ExpeditionSkin.Ivory);
        if (trophies) Trophies.Row(new Rect(163f, 444f, 326f, 72f));
    }

    private static (string Heading, string Words) NothingThere(string zone)
    {
        if (zone == QuestBoard.DarkestDungeon)
        {
            int behind = Confessions.Won(E);
            if (behind >= Confessions.All.Count) return ("Silence", "Nothing is left to be done under the mountain.");
            if (LairLine.MountainReady(E, S.Campaign, CampaignRegions.Open(E, S.Campaign)))
                return ("The way is open", "Word of what waits there comes with the next week.");
            return behind == 0 ? ("Not yet", "The mountain opens to a trophy: what the master of a region leaves to the champions who kill him.")
                : ("Another trophy", $"{(behind == 1 ? "One of its five quests is" : behind == 2 ? "Two of its five quests are" : "Three of its five quests are")} behind you. The next waits for the trophy of another region's master.");
        }
        if (CampaignRegions.IsRegion(zone) && !CampaignRegions.Unlocked(E, S.Campaign, zone))
            return ("The road is closed", $"Word of this place comes after {CampaignRegions.UnlockAfter(S.Campaign, zone)} finished quests. "
                + $"You have finished {E.QuestsCompleted}.");
        return ("No quests this week", "Nobody has brought word of this place. Look elsewhere, or come back next week.");
    }

    private static void DrawStripHeading(string text, Color colour)
    {
        int size = 33;
        while (size > 20 && ExpeditionSkin.Width(text, size, heading: true) > 340f) size--;
        ExpeditionSkin.OutlinedHeading(new Rect(145f, 270f, 360f, 42f), text, size, colour, TextAnchor.MiddleCenter);
    }

    private void DrawDossierBackdrop(string zone, bool headOnly = false)
    {
        var scroll = Qs("quest_select.questverbose_bg.png");
        var r = new Rect(125f, 132f, 400f, 843f);
        // Of the letter's 843 rows the head has 376, down to the line above the camps. The last 40 are its torn edge.
        if (scroll == null) Gui.Fill(headOnly ? new Rect(r.x, r.y, r.width, 416f) : r, ExpeditionSkin.Ink);
        else if (headOnly)
        {
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, r.width, 376f), scroll, new Rect(0f, 467f / 843f, 1f, 376f / 843f));
            GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y + 376f, r.width, 40f), scroll, new Rect(0f, 0f, 1f, 40f / 843f));
        }
        else GUI.DrawTexture(r, scroll);
        var picture = new Rect(146f, 138f, 358f, 122f);
        var region = ExpeditionMapArt.Region(zone);
        if (region is not null)
        {
            GUI.DrawTexture(picture, region, ScaleMode.ScaleAndCrop);
            for (int i = 0; i < 5; i++)
            {
                Gui.Fill(new Rect(picture.x, picture.yMax - (float)(10 * (i + 1)), picture.width, 10 * (i + 1)),
                    new Color(0f, 0f, 0f, 0.17f));
            }
            ExpeditionSkin.OutlinedHeading(new Rect(picture.x + 12f, picture.yMax - 38f, picture.width - 24f, 34f),
                AreaName(zone), 27f, ExpeditionSkin.Ivory);
        }
    }

    private void DrawQuestMarker(Rect r, QuestOffer q, bool hover)
    {
        bool selected = q == _quest;
        if (selected && Qs("quest_select_selected.png") is { } selection)
            GUI.DrawTexture(new Rect(r.x - 16, r.y - 16, r.width + 32, r.height + 32), selection);
        var ring = Qs($"quest_select_length_{(q.IsPlot ? "plot" : "generated")}_{Mathf.Clamp(q.Length, 0, 4)}.png")
            ?? Qs($"quest_select_length_generated_{Mathf.Clamp(q.Length, 0, 5)}.png");
        if (ring != null) GUI.DrawTexture(hover ? new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6) : r, ring);
        var danger = q.Difficulty >= 5 ? ExpeditionSkin.Red : q.Difficulty >= 3 ? ExpeditionSkin.Brass : ExpeditionSkin.Ivory;
        ExpeditionSkin.QuestIcon(new Rect(r.x + 17, r.y + 17, 38, 38), q.Type, danger);
        DrawPay(r, q);
        MarkTip(r, q);
    }
}
