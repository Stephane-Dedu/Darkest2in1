using System;
using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// DD1's round buttons at the bottom right, the same on every page of the estate: the trinkets at x 1800, the others
/// 110 apart to its left (shared/estate, button_navigation).
/// </summary>
internal static class EstateButtons
{
    private const float First = 1800f, Apart = 110f, Row = 1003f, Size = 113f;

    public static void Trinkets(Estate estate) =>
        Draw(0, Art.Dd1("campaign", "town", "realm_inventory", "realm_inventory.icon.png"), $"Trinkets ({estate.Trinkets.Count})", HeroSheet.RealmOpen, () =>
        {
            HeroSheet.RealmOpen = !HeroSheet.RealmOpen;
            Dd1Audio.Play(HeroSheet.RealmOpen ? "/ui/town/trinket_open" : "/ui/town/trinket_close");
        });

    public static void Draw(int place, Texture2D icon, string name, bool selected, Action click)
    {
        float middle = First - place * Apart;
        var r = new Rect(middle - Size / 2f, Row - Size / 2f, Size, Size);
        bool hover = r.Contains(Event.current.mousePosition);
        if (selected || hover) r.y -= 5;   // DD1's "selected hop"
        if (selected && Art.Dd1("campaign", "town", "estate_summary", "estate_summary.selected_overlay.png") is { } light)
            GUI.DrawTexture(new Rect(r.x + 5, r.y - 13, 103, 139), light);
        if (icon != null) GUI.DrawTexture(r, icon); else Gui.Fill(r, new Color(.15f, .12f, .09f));
        if (hover) Gui.Text(new Rect(middle - 120, r.y - 30, 240, 26), name, 18, Gui.Dd1Text, TextAnchor.MiddleCenter);
        if (Gui.Hotspot(r)) click();
    }
}
