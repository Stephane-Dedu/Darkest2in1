using DarkestDungeon3.Core.Dungeon;
using DarkestDungeon3.Core.Expedition;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>
/// What the party can lay hands on says so. A thing may stand behind the first hero, and in a hall full of shelves one shelf looks
/// like the next; so its name hangs over it, in front of everybody, with the key that opens it: DD1's W, or the up arrow.
/// </summary>
internal sealed partial class CrawlUi
{
    /// <summary>The key that does what a click on the thing does.</summary>
    public const string TouchKey = "W";

    private const float SignHeight = 36f, SignComes = .2f, SignAbove = 12f;

    /// <summary>A curio's page is open: the keys belong to it.</summary>
    public static bool Reading { get; private set; }

    /// <summary>Where the curio within reach is on the screen, as it was last drawn.</summary>
    private static Rect _reach;
    private static int _reachFrame = -10;
    private string _signOf;
    private float _signSince;

    /// <summary>DD1's key was pressed before a curio, or before a trap that was spotted.</summary>
    public static void Touch(bool trap) => (CurioClicked, TrapClicked) = (!trap, trap);

    private static void WithinReach(Rect area) => (_reach, _reachFrame) = (area, Time.frameCount);

    private Rect? SignAt(Crawl crawl, ExpeditionState exp, out string name)
    {
        name = null;
        if (Time.frameCount - _reachFrame > 1 || exp.Camp != null || _curioPanel != null || _pageBusy || _quest.Asking || _sheetHeroId != null
            || !crawl.CanNavigate || crawl.IsBlocked || crawl.CurioHere is not { } curio || ExpeditionViewStage.Instance?.IsCrossing(exp) == true) return null;
        name = CurioName(curio);
        float width = ExpeditionSkin.Width(name, 24, heading: true) + 62f;
        float x = Mathf.Clamp(_reach.center.x, width / 2f + 16f, 1904f - width / 2f);
        return new Rect(x - width / 2f, Mathf.Clamp(_reach.y - SignHeight - SignAbove, 236f, 560f), width, SignHeight);
    }

    /// <summary>A click on the sign is a click on the thing. It has to come before the heroes, who take theirs as soon as they are drawn.</summary>
    private void TouchSign(Crawl crawl, ExpeditionState exp)
    {
        if (Event.current.type != EventType.Repaint && SignAt(crawl, exp, out _) is { } sign && Gui.Hotspot(sign)) CurioClicked = true;
    }

    private void DrawSign(Crawl crawl, ExpeditionState exp)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (SignAt(crawl, exp, out string name) is not { } sign) { _signOf = null; return; }
        string here = CrawlInventoryInput.CurioPanelKey(crawl);
        if (_signOf != here) (_signOf, _signSince) = (here, Time.unscaledTime);
        var old = GUI.color;
        GUI.color = new Color(old.r, old.g, old.b, old.a * Mathf.Clamp01((Time.unscaledTime - _signSince) / SignComes));
        bool over = sign.Contains(Event.current.mousePosition) || _reach.Contains(Event.current.mousePosition);
        Gui.Fill(sign, new Color(0f, 0f, 0f, .78f));
        Gui.KeyCap(new Rect(sign.x + 6f, sign.y + 5f, 26f, 26f), TouchKey);
        Gui.Text(new Rect(sign.x + 38f, sign.y, sign.width - 44f, sign.height), name, 24, over ? Gui.Gold : Gui.Dd1Name, TextAnchor.MiddleCenter, heading: true);
        GUI.color = old;
    }

    /// <summary>While a curio's page is open: Enter or the space bar lays hands on it, S or the down arrow leaves it.</summary>
    private static bool Pressed(bool lay)
    {
        var e = Event.current;
        if (e.type != EventType.KeyDown || !(lay ? e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space
            : e.keyCode is KeyCode.S or KeyCode.DownArrow)) return false;
        e.Use();
        return true;
    }
}
