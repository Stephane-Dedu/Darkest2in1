using System.Linq;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>What the four regions' masters leave at their strongest, in DD2's own pictures. They open the Mountain.</summary>
internal static class Trophies
{
    private static Session S => Session.Current;
    private static Estate E => S.Save.Estate;

    /// <summary>A trophy among a quest's rewards, on DD1's ground for one.</summary>
    public static void Slot(Rect r, QuestOffer quest, string trophy)
    {
        if (Art.Dd1("panels", "icons_equip", "trinket", "rarity_trophy.png") is { } slot) GUI.DrawTexture(r, slot, ScaleMode.ScaleToFit);
        HeroSheet.TrinketIcon(r, trophy);
        ExpeditionSkin.Tip(r, $"{HeroSheet.TrinketName(trophy)}\nThe trophy of the {QuestText.Boss(quest.BossId)}." + (E.MountainOpen ? "" : " It opens the next quest of the Mountain."));
    }

    /// <summary>All four side by side: those the campaign has, and the shadows of those it lacks.</summary>
    public static void Row(Rect r)
    {
        var won = LairLine.Trophies(E);
        var masters = LairLine.Masters().ToList();
        float step = r.width / Mathf.Max(1, masters.Count);
        for (int i = 0; i < masters.Count; i++)
        {
            var (zone, master) = masters[i];
            var place = new Rect(r.x + step * i + (step - r.height) / 2f, r.y, r.height, r.height);
            bool has = won.Any(t => t.Zone == zone);
            var colour = GUI.color;
            if (!has) GUI.color = colour * new Color(.27f, .25f, .27f, .9f);
            HeroSheet.TrinketIcon(place, master.Trophy);
            GUI.color = colour;
            string whose = $"{QuestText.Boss(master.Key)}, {S.Zones.ZoneName(zone)}";
            ExpeditionSkin.Tip(place, has ? $"{HeroSheet.TrinketName(master.Trophy)}\nTrophy of the {whose}"
                : $"Still with the {whose}\nOnly champions can take it. Word comes at the region's level {master.ZoneLevel(3)}.");
        }
    }
}
