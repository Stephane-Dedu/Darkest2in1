using DarkestDungeon3.Core.Campaign;
using DarkestDungeon3.Runtime;
using UnityEngine;

namespace DarkestDungeon3.Ui;

internal sealed partial class EmbarkUi
{
    private void DrawProvisionBackdrop()
    {
        _expeditionStyle = true;
        ExpeditionSkin.Prepare();
        var bg = Prov("provision.background.png");
        if (bg != null) GUI.DrawTexture(new Rect(0, 0, Gui.W, Gui.H), bg); else Gui.Fill(new Rect(0, 0, Gui.W, Gui.H), ExpeditionSkin.Ink);
        var window = Prov("provision.character_background.png");
        if (window != null) GUI.DrawTexture(Window, window);
        var keeper = Prov("provision.character.png");
        if (keeper != null)
        {
            float k = Mathf.Min(1f, (Window.height - 4) / keeper.height);
            GUI.DrawTexture(new Rect(Window.x + 2, Window.yMax - keeper.height * k - 2, keeper.width * k, keeper.height * k), keeper);
        }
        ExpeditionSkin.Text(new Rect(Window.x + 40, Window.y + 20, 520, 60), "Provision", 46, ExpeditionSkin.Ivory, heading: true);
        var q = _quest;
        if (q != null) ExpeditionSkin.Text(new Rect(1000, 60, 860, 44), $"{S.Zones.ZoneName(q.Dungeon)} · {q.DifficultyName} · {Cap(q.Size)}", 27, ExpeditionSkin.Ivory, TextAnchor.MiddleRight, heading: true);
    }

    /// <summary>The estate's gold as DD1 counts it here: every purchase is gone from it at once, every return is back.</summary>
    private void DrawPurse()
    {
        int left = GoldLeft;
        if (Event.current.type == EventType.Repaint)
            _purse = _purse < 0f ? left : Mathf.MoveTowards(_purse, left, Mathf.Max(240f, Mathf.Abs(left - _purse) * 7f) * Time.unscaledDeltaTime);
        var pile = Art.Dd1("shared", "estate", "currency.gold.large_icon.png");
        if (pile != null) GUI.DrawTexture(new Rect(820, 920, 72, 72), pile);
        ExpeditionSkin.Text(new Rect(900, 930, 400, 48), Gui.Num(Mathf.Round(_purse), "#,0"), 38,
            left < 0 ? ExpeditionSkin.Red : Gui.Gold, TextAnchor.MiddleLeft, heading: true);
        ExpeditionSkin.Tip(new Rect(820, 920, 330, 72), ItemArt.About("gold"));
    }

    /// <summary>The price under a thing on the shelf, red when the purse can't pay it.</summary>
    private void DrawPrice(Rect r, int price, bool there)
    {
        string text = Gui.Num(price, "#,0");
        float wide = 24f + ExpeditionSkin.Width(text, 21f), x = r.center.x - wide / 2f;
        var old = GUI.color;
        if (!there) GUI.color = Gui.Dimmed(.45f);
        if (Art.Dd1("shared", "estate", "currency.gold.icon.png") is { } coin) GUI.DrawTexture(new Rect(x, r.y + 1f, 21f, 21f), coin, ScaleMode.ScaleToFit);
        GUI.color = old;
        ExpeditionSkin.Text(new Rect(x + 24f, r.y, wide, r.height), text, 21,
            !there ? ExpeditionSkin.Muted : price > GoldLeft ? ExpeditionSkin.Red : ExpeditionSkin.Ivory, TextAnchor.MiddleLeft);
    }

    private static void DrawProvisionStack(Rect r, string key, int count, bool dim = false)
    {
        ExpeditionSkin.Slot(r);
        var icon = Art.InventoryIcon(key, Mathf.Max(1, count), Mathf.Max(1, S.Content.Items.StackLimit(key)));
        var old = GUI.color;
        if (dim) GUI.color = new Color(.38f, .36f, .34f);
        if (icon != null) GUI.DrawTexture(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height - 22), icon, ScaleMode.ScaleToFit);
        GUI.color = old;
        ExpeditionSkin.Text(new Rect(r.x + 4, r.yMax - 29, r.width - 8, 26), count.ToString(), 23,
            dim ? ExpeditionSkin.Muted : ExpeditionSkin.Ivory, TextAnchor.MiddleRight);
    }
}
