using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// What the party can lay hands on says so. A thing may stand behind the first hero, and in a hall full of shelves one shelf looks
/// like the next; so its name hangs over it, in front of everybody, with the key that opens it: DD1's W, or the up arrow.
/// </summary>
internal sealed class ReachSign
{
    /// <summary>The key that does what a click on the thing does.</summary>
    public const string TouchKey = "W";

    private const float Height = 36f, Comes = .2f, Above = 12f;

    private string _of;
    private float _since;

    private static Rect? At(Crawl crawl, ExpeditionState exp, bool free, out string name)
    {
        name = null;
        if (!free || Time.frameCount - HallThings.ReachFrame > 1 || exp.Camp != null || !crawl.CanNavigate || crawl.IsBlocked || crawl.CurioHere is not { } curio || ExpeditionViewStage.Instance?.IsCrossing(exp) == true) return null;
        name = RoadScrolls.CurioName(curio);
        float width = ExpeditionSkin.Width(name, 24, heading: true) + 62f;
        float x = Mathf.Clamp(HallThings.Reach.center.x, width / 2f + 16f, 1904f - width / 2f);
        return RoadTalk.ClearOf(new Rect(x - width / 2f, Mathf.Clamp(HallThings.Reach.y - Height - Above, 236f, 560f), width, Height));
    }

    /// <summary>A click on the sign is a click on the thing. It has to come before the heroes, who take theirs as soon as they are drawn.</summary>
    public void Touch(Crawl crawl, ExpeditionState exp, bool free)
    {
        if (Event.current.type != EventType.Repaint && At(crawl, exp, free, out _) is { } sign && Gui.Hotspot(sign)) HallThings.CurioClicked = true;
    }

    public void Draw(Crawl crawl, ExpeditionState exp, bool free)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (At(crawl, exp, free, out string name) is not { } sign) { _of = null; return; }
        string here = CrawlInventoryInput.CurioPanelKey(crawl);
        if (_of != here) (_of, _since) = (here, Time.unscaledTime);
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * Mathf.Clamp01((Time.unscaledTime - _since) / Comes));
        bool over = sign.Contains(Event.current.mousePosition) || HallThings.Reach.Contains(Event.current.mousePosition);
        Gui.Fill(sign, new Color(0f, 0f, 0f, .78f));
        Gui.KeyCap(new Rect(sign.x + 6f, sign.y + 5f, 26f, 26f), TouchKey);
        Gui.Text(new Rect(sign.x + 38f, sign.y, sign.width - 44f, sign.height), name, 24, over ? Gui.Gold : Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        GUI.color = old;
    }

}
